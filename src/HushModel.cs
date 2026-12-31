using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DrewOrbit;

// Hush (Apache-2.0, https://huggingface.co/weya-ai/hush) is published as three ONNX parts that forget everything between two
// calls. This joins them in memory into one that hands its memory out and takes it back. The weights stay as they are.
// The archive comes from Hush's own page, see speech-models.txt. GODVIEW doesn't carry it, and works without it.
internal static class HushModel
{
    internal const string File="hush-a55d932c.tar.gz";
    const string Sha256="45632CCAA82B71BB743D6CAA7C78E983FE2F2790A3AF7F6EC48E6ED7BA085DF6";
    const int Memories=5,Width=256;
    static readonly string[] order=["enc","erb_dec","df_dec"];
    static readonly HashSet<string> shared=["feat_erb","feat_spec","emb","e0","e1","e2","e3","c0","m","coefs"];

    /// <summary>The joined model. Throws when the file is not exactly the published one.</summary>
    internal static byte[] Load(string file)
    {
        var archive=System.IO.File.ReadAllBytes(file);
        if(Convert.ToHexString(SHA256.HashData(archive))!=Sha256)throw new InvalidDataException("Hush archive checksum mismatch.");
        var parts=new Dictionary<string,byte[]>();
        using var tar=new TarReader(new GZipStream(new MemoryStream(archive),CompressionMode.Decompress));
        while(tar.GetNextEntry() is {} entry){
            string name=Path.GetFileNameWithoutExtension(entry.Name);
            if(entry.DataStream==null || !entry.Name.EndsWith(".onnx",StringComparison.Ordinal) || !order.Contains(name))continue;
            using var copy=new MemoryStream();entry.DataStream.CopyTo(copy);parts[name]=copy.ToArray();
        }
        return Join(order.Select(p=>(p,parts[p])));
    }

    // ---- Only as much of the ONNX file format as this needs. A message is a list of numbered fields.
    readonly record struct Field(int Number,ulong Value,ReadOnlyMemory<byte> Data,bool Bytes)
    {
        internal string Text=>Encoding.UTF8.GetString(Data.Span);
    }
    static ulong Number(ReadOnlySpan<byte> b,ref int at)
    {
        ulong n=0;
        for(int shift=0;shift<64;shift+=7){byte v=b[at++];n|=(ulong)(v&127)<<shift;if(v<128)return n;}
        throw new InvalidDataException("Hush model is damaged.");
    }
    static List<Field> Read(ReadOnlyMemory<byte> message)
    {
        var all=new List<Field>();var b=message.Span;
        for(int at=0;at<b.Length;){
            ulong key=Number(b,ref at);int kind=(int)(key&7),number=(int)(key>>3);
            if(kind==0){all.Add(new(number,Number(b,ref at),default,false));continue;}
            int size=kind switch{2=>checked((int)Number(b,ref at)),5=>4,1=>8,_=>throw new InvalidDataException("Hush model is damaged.")};
            if(kind!=2)throw new InvalidDataException("Hush model has an unknown part.");
            all.Add(new(number,0,message.Slice(at,size),true));at+=size;
        }
        return all;
    }
    sealed class Writer
    {
        readonly MemoryStream to=new();
        void Raw(ulong n){while(n>127){to.WriteByte((byte)(n|128));n>>=7;}to.WriteByte((byte)n);}
        internal Writer Put(int number,ulong value){Raw((ulong)number<<3);Raw(value);return this;}
        internal Writer Put(int number,ReadOnlySpan<byte> data){Raw((ulong)number<<3|2);Raw((ulong)data.Length);to.Write(data);return this;}
        internal Writer Put(int number,string text)=>Put(number,Encoding.UTF8.GetBytes(text));
        internal Writer Put(Field f)=>f.Bytes?Put(f.Number,f.Data.Span):Put(f.Number,f.Value);
        internal byte[] Done()=>to.ToArray();
    }
    // Fields: node 1 input, 2 output, 3 name, 4 kind, 5 setting. Graph 1 node, 2 name, 5 weights, 11 input, 12 output. Weights 8 name.
    sealed record Node(string Name,string Kind,string[] In,string[] Out,List<Field> Rest);
    static byte[] Join(IEnumerable<(string Name,byte[] Model)> parts)
    {
        var nodes=new List<Node>();var weights=new List<(string Name,List<Field> Fields)>();int memory=0;
        foreach(var (part,model) in parts){
            string Renamed(string n)=>n=="" || shared.Contains(n)?n:part+"/"+n;
            var graph=Read(Read(model).Single(f=>f.Number==7).Data);
            foreach(var f in graph.Where(f=>f.Number==5)){
                var tensor=Read(f.Data);
                weights.Add((Renamed(tensor.Single(t=>t.Number==8).Text),tensor.Where(t=>t.Number!=8).ToList()));
            }
            var read=graph.Where(f=>f.Number==1).Select(f=>{
                var n=Read(f.Data);string[] All(int number)=>n.Where(x=>x.Number==number).Select(x=>x.Text).ToArray();
                return new Node(All(3).FirstOrDefault("") ,All(4).Single(),All(1),All(2),n.Where(x=>x.Number>4).ToList());
            }).ToArray();
            // The sound before each block comes in with the block, so nothing has to be filled up.
            var filled=read.Where(n=>n.Kind=="Pad").ToDictionary(n=>n.Out[0],n=>n.In[0]);
            foreach(var n in read.Where(n=>n.Kind!="Pad")){
                var into=n.In.Select(i=>Renamed(filled.GetValueOrDefault(i,i))).ToArray();var from=n.Out.Select(Renamed).ToArray();
                if(n.Kind=="GRU"){into[5]="before"+memory;from[1]="after"+memory;memory++;}
                nodes.Add(n with{Name=part+"/"+n.Name,In=into,Out=from});
            }
        }
        if(memory!=Memories)throw new InvalidDataException("Hush model is not the expected one.");
        var along=new Field(5,0,new Writer().Put(1,"axis").Put(3,0UL).Put(20,2UL).Done(),true); // Along the first direction.
        var names=Enumerable.Range(0,memory);
        nodes.Insert(0,new("split","Split",["memory"],names.Select(i=>"before"+i).ToArray(),[along]));
        nodes.Add(new("join","Concat",names.Select(i=>"after"+i).ToArray(),["memory_after"],[along]));
        // What nobody uses is left out.
        var used=new HashSet<string>{"m","coefs","memory_after"};var live=new List<Node>();
        foreach(var n in Enumerable.Reverse(nodes))if(n.Out.Any(used.Contains)){live.Add(n);used.UnionWith(n.In);}
        live.Reverse();
        var made=new Writer();
        foreach(var n in live){
            var w=new Writer();
            foreach(string i in n.In)w.Put(1,i);foreach(string o in n.Out)w.Put(2,o);
            w.Put(3,n.Name).Put(4,n.Kind);foreach(var f in n.Rest)w.Put(f);
            made.Put(1,w.Done());
        }
        made.Put(2,"hush");
        foreach(var (name,rest) in weights.Where(x=>used.Contains(x.Name))){
            var w=new Writer();foreach(var f in rest)w.Put(f);
            made.Put(5,w.Put(8,name).Done());
        }
        // A name and a shape. A word is a length that changes.
        static byte[] Shaped(string name,params object[] shape)
        {
            var sizes=new Writer();
            foreach(object s in shape)sizes.Put(1,(s is int n?new Writer().Put(1,(ulong)n):new Writer().Put(2,(string)s)).Done());
            return new Writer().Put(1,name).Put(2,new Writer().Put(1,new Writer().Put(1,1UL).Put(2,sizes.Done()).Done()).Done()).Done();
        }
        made.Put(11,Shaped("feat_erb",1,1,"F",32)).Put(11,Shaped("feat_spec",1,2,"F",64)).Put(11,Shaped("memory",memory,1,Width));
        made.Put(12,Shaped("m",1,1,"S",32)).Put(12,Shaped("coefs",1,"S",64,10)).Put(12,Shaped("memory_after",memory,1,Width));
        return new Writer().Put(1,8UL).Put(2,"hush, joined").Put(7,made.Done()).Put(8,new Writer().Put(1,"").Put(2,14UL).Done()).Done();
    }
}
