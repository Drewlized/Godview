using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace DrewOrbit;

/// <summary>What a picture file really is, from its first bytes and not from its name.</summary>
internal sealed record PictureHead(string Type,int Width,int Height,bool Moves=false)
{
    internal static PictureHead? Read(string path)
    {
        using var s=File.OpenRead(path);
        try{return Read(s);}
        catch(Exception e) when(e is EndOfStreamException or OverflowException or ArgumentException){return null;}
    }
    static PictureHead? Read(Stream s)
    {
        byte[] b=new byte[32];
        s.ReadExactly(b.AsSpan(0,26));
        if(b.AsSpan(0,8).SequenceEqual((byte[])[0x89,(byte)'P',(byte)'N',(byte)'G',13,10,26,10])){
            int w=BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(16)),h=BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(20));
            bool moves=false;
            s.Position=33;
            for(int i=0;i<200 && s.Position<s.Length;i++){
                s.ReadExactly(b.AsSpan(0,8));
                string name=Encoding.ASCII.GetString(b,4,4);
                if(name=="acTL")moves=true;
                if(name=="IDAT")break;
                s.Position+=BinaryPrimitives.ReadUInt32BigEndian(b)+4L;
            }
            return Good("png",w,h,moves);
        }
        if(b[0]==0xff && b[1]==0xd8){
            s.Position=2;
            for(int i=0;i<2000;i++){
                int c=s.ReadByte();
                if(c<0)return null;
                if(c!=0xff)continue;
                while(c==0xff)c=s.ReadByte();
                if(c is 0 or 1 or >=0xd0 and <=0xd8)continue;
                if(c is 0xd9 or 0xda or -1)return null;
                s.ReadExactly(b.AsSpan(0,7));
                if(c is >=0xc0 and <=0xcf and not (0xc4 or 0xc8 or 0xcc))
                    return Good("jpg",BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(5)),BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(3)));
                s.Position+=BinaryPrimitives.ReadUInt16BigEndian(b)-7;
            }
            return null;
        }
        string start=Encoding.Latin1.GetString(b,0,16);
        if(start.StartsWith("RIFF",StringComparison.Ordinal) && start[8..12]=="WEBP"){
            s.ReadExactly(b.AsSpan(26,4));
            return start[12..16] switch{
                "VP8X"=>Good("webp",1+(b[24]|b[25]<<8|b[26]<<16),1+(b[27]|b[28]<<8|b[29]<<16),(b[20]&2)!=0),
                "VP8L"=>Good("webp",1+((b[21]|b[22]<<8)&0x3fff),1+((b[22]>>6|b[23]<<2|b[24]<<10)&0x3fff)),
                "VP8 "=>Good("webp",(b[26]|b[27]<<8)&0x3fff,(b[28]|b[29]<<8)&0x3fff),_=>null};
        }
        if(start.StartsWith("GIF8",StringComparison.Ordinal))return Good("gif",b[6]|b[7]<<8,b[8]|b[9]<<8);
        if(start.StartsWith("BM",StringComparison.Ordinal) && BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(14))>=40)
            return Good("bmp",BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(18)),Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(22))));
        return null;
    }
    static PictureHead? Good(string type,int w,int h,bool moves=false)=>w>0 && h>0?new(type,w,h,moves):null;
}

/// <summary>
/// Our own look at a finished PNG, so that success never rests on what the drawing program says about itself.
/// Large pictures are thinned to about a thousand points a side while reading.
/// </summary>
internal sealed class Pixels
{
    internal int Width{get;private init;}
    internal int Height{get;private init;}
    internal int FullWidth{get;private init;}
    internal int FullHeight{get;private init;}
    byte[] rgba=[];

    internal static Pixels Read(string path)
    {
        using var s=new BinaryReader(File.OpenRead(path));
        byte[] head=s.ReadBytes(8);
        if(head.Length<8 || head[1]!='P')throw new InvalidDataException("Not a PNG.");
        int w=0,h=0,depth=0,type=0;
        byte[] palette=[],clear=[];
        using var packed=new MemoryStream();
        while(true){
            int size=BinaryPrimitives.ReadInt32BigEndian(s.ReadBytes(4));
            string name=Encoding.ASCII.GetString(s.ReadBytes(4));
            if(size<0 || size>s.BaseStream.Length)throw new InvalidDataException("Damaged PNG.");
            byte[] data=s.ReadBytes(size);
            if(data.Length!=size || s.ReadBytes(4).Length!=4)throw new InvalidDataException("The PNG ends early.");
            if(name=="IHDR"){
                w=BinaryPrimitives.ReadInt32BigEndian(data);h=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(4));depth=data[8];type=data[9];
                if(w<1 || h<1 || depth is not (8 or 16) || data[12]!=0)throw new InvalidDataException("A kind of PNG that isn't read here.");
            }else if(name=="PLTE")palette=data;
            else if(name=="tRNS")clear=data;
            else if(name=="IDAT")packed.Write(data);
            else if(name=="IEND")break;
        }
        int channels=type switch{0=>1,2=>3,3=>1,4=>2,6=>4,_=>throw new InvalidDataException("Unknown PNG colours.")},bytes=depth/8,each=channels*bytes;
        int step=Math.Max(1,(Math.Max(w,h)+1023)/1024),tw=(w+step-1)/step,th=(h+step-1)/step;
        byte[] line=new byte[checked(w*each)],last=new byte[line.Length],to=new byte[tw*th*4];
        packed.Position=0;
        using var open=new ZLibStream(packed,CompressionMode.Decompress);
        for(int y=0;y<h;y++){
            int filter=open.ReadByte();
            open.ReadExactly(line);
            for(int i=0;i<line.Length;i++){
                int a=i>=each?line[i-each]:0,b=last[i],c=i>=each?last[i-each]:0;
                line[i]+=(byte)(filter switch{0=>0,1=>a,2=>b,3=>(a+b)/2,4=>Paeth(a,b,c),_=>throw new InvalidDataException("Damaged PNG.")});
            }
            if(y%step==0)for(int x=0;x<w;x+=step){
                int f=x*each,t=(y/step*tw+x/step)*4;
                (to[t],to[t+1],to[t+2],to[t+3])=type switch{
                    0=>(line[f],line[f],line[f],(byte)255),
                    2=>(line[f],line[f+bytes],line[f+2*bytes],(byte)255),
                    3=>(palette[line[f]*3],palette[line[f]*3+1],palette[line[f]*3+2],line[f]<clear.Length?clear[line[f]]:(byte)255),
                    4=>(line[f],line[f],line[f],line[f+bytes]),
                    _=>(line[f],line[f+bytes],line[f+2*bytes],line[f+3*bytes])};
            }
            (line,last)=(last,line);
        }
        return new(){Width=tw,Height=th,FullWidth=w,FullHeight=h,rgba=to};
    }
    static int Paeth(int a,int b,int c){int p=a+b-c,x=Math.Abs(p-a),y=Math.Abs(p-b),z=Math.Abs(p-c);return x<=y && x<=z?a:y<=z?b:c;}

    internal int Alpha(int x,int y)=>rgba[(y*Width+x)*4+3];
    /// <summary>The colour as it looks on white paper.</summary>
    internal double Seen(int x,int y,int c){int i=(y*Width+x)*4;double a=rgba[i+3]/255.0;return rgba[i+c]*a+255*(1-a);}
    double Light(int x,int y)=>0.299*Seen(x,y,0)+0.587*Seen(x,y,1)+0.114*Seen(x,y,2);

    /// <summary>The average colour of a part of the picture, given in shares from 0 to 1.</summary>
    internal (double R,double G,double B) Part(double left,double top,double right,double bottom)
    {
        int x0=Math.Clamp((int)(left*Width),0,Width-1),x1=Math.Clamp((int)Math.Ceiling(right*Width),x0+1,Width),y0=Math.Clamp((int)(top*Height),0,Height-1),y1=Math.Clamp((int)Math.Ceiling(bottom*Height),y0+1,Height);
        double r=0,g=0,b=0;
        for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){r+=Seen(x,y,0);g+=Seen(x,y,1);b+=Seen(x,y,2);}
        double n=(x1-x0)*(double)(y1-y0);
        return (r/n,g/n,b/n);
    }
    internal double Mean{get{double t=0;for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)t+=Light(x,y);return t/Width/Height;}}
    internal double Spread{get{double m=Mean,t=0;for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)t+=Math.Pow(Light(x,y)-m,2);return Math.Sqrt(t/Width/Height);}}
    /// <summary>How strongly neighbouring points differ: down after a blur, up after sharpening.</summary>
    internal double Edges{get{double t=0;for(int y=1;y<Height;y++)for(int x=1;x<Width;x++)t+=Math.Pow(Light(x,y)-Light(x-1,y),2)+Math.Pow(Light(x,y)-Light(x,y-1),2);return t/Width/Height;}}
    internal double Clear{get{int n=0;for(int i=3;i<rgba.Length;i+=4)if(rgba[i]<16)n++;return n*4.0/rgba.Length;}}
    /// <summary>The share of points that have a real colour, so are not grey.</summary>
    internal double Coloured{get{int n=0;for(int i=0;i<rgba.Length;i+=4)if(rgba[i+3]>16 && Math.Max(rgba[i],Math.Max(rgba[i+1],rgba[i+2]))-Math.Min(rgba[i],Math.Min(rgba[i+1],rgba[i+2]))>10)n++;return n*4.0/rgba.Length;}}
    /// <summary>The share of nearly white points in a strip across the picture.</summary>
    internal double White(double top,double bottom){int n=0,all=0;for(int y=(int)(top*Height);y<Math.Min(Height,bottom*Height);y++)for(int x=0;x<Width;x++){all++;if(Light(x,y)>235)n++;}return all==0?0:n/(double)all;}

    /// <summary>The average difference (0 to 255) from another picture. "from" says where each point came from.</summary>
    internal double Differs(Pixels before,Func<double,double,(double X,double Y)> from,double top=0,double bottom=1)
    {
        const int N=40;
        double total=0;int count=0;
        for(int j=0;j<N;j++)for(int i=0;i<N;i++){
            double y0=j/(double)N,y1=(j+1)/(double)N;
            if(y0<top || y1>bottom)continue;
            var a=Part(i/(double)N,y0,(i+1)/(double)N,y1);
            var (px,py)=from(i/(double)N,y0);var (qx,qy)=from((i+1)/(double)N,y1);
            var b=before.Part(Math.Min(px,qx),Math.Min(py,qy),Math.Max(px,qx),Math.Max(py,qy));
            total+=(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B))/3;count++;
        }
        return count==0?255:total/count;
    }
    /// <summary>A small summary in numbers: the average colours of a 4 by 4 grid.</summary>
    internal string Grid=>string.Join(" / ",Enumerable.Range(0,4).Select(y=>string.Join(" ",Enumerable.Range(0,4).Select(x=>{var (r,g,b)=Part(x/4.0,y/4.0,(x+1)/4.0,(y+1)/4.0);return $"{(int)r:x2}{(int)g:x2}{(int)b:x2}";}))));
}
