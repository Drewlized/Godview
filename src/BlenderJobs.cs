using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Small jobs on one Blender file with Blender itself, without its window. Scripts inside the file never run and the file is only read.</summary>
internal static class BlenderJobs
{
    /// <summary>The Blender program. Only the tests set it.</summary>
    internal static string? BlenderProgram{get;set;}
    const long MostBytes=4L<<30;

    /// <summary>A 3D title has no file to stand beside, so it needs a folder.</summary>
    internal static async Task<VideoResult> Run(VideoRequest job,string? file,string? folder=null,CancellationToken stop=default)
    {
        if(!VideoJobs.On)return new(false,"Creative jobs are switched off.");
        try{return await Task.Run(()=>Work(job,file,folder,stop),stop).ConfigureAwait(false);}
        catch(OperationCanceledException){return new(false,"I stopped. Your Blender file is unchanged.");}
        catch(VideoTrouble e){return new(false,e.Message);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or System.ComponentModel.Win32Exception){return new(false,"That didn't work. Your Blender file is unchanged.");}
    }

    static async Task<VideoResult> Work(VideoRequest job,string? file,string? folder,CancellationToken stop)
    {
        string kind=job.Kind switch{VideoKind.BlendPicture=>"picture",VideoKind.BlendTurntable=>"turntable",VideoKind.BlendTitle=>"title",VideoKind.BlendExport when job.Format is "glb" or "stl" or "obj"=>job.Format,_=>throw new VideoTrouble("That is not a job for Blender.")};
        if((job.Width,job.Height)!=(0,0)&&(job.Width is <16 or >8192||job.Height is <16 or >8192)||kind=="turntable"&&job.Amount is not (>=1 and <=20)||kind=="title"&&!VideoJobs.PlainText(job.Text))throw new VideoTrouble("I can't do that with Blender.");
        string blender=Blender()??throw new VideoTrouble("Blender isn't installed. I need it for this.");
        using var hold=kind=="title"?null:VideoJobs.Hold(file??"","Blender file",MostBytes);
        if(kind=="title"&&(folder==null||!Path.IsPathFullyQualified(folder)||folder.StartsWith(@"\\",StringComparison.Ordinal)||!Directory.Exists(folder)))throw new VideoTrouble("I need a folder on this computer for the picture.");
        // Blender fetches what a file links to as soon as it opens it, also from another computer.
        if(hold!=null&&NetworkPath(hold,stop))throw new VideoTrouble("This Blender file uses files from another computer, so I didn't open it.");
        using var work=new VideoFolder();
        string script=work.At("blender-job.py");
        using(var from=typeof(BlenderJobs).Assembly.GetManifestResourceStream("creative/blender-job.py")??throw new VideoTrouble("A part of GODVIEW is missing."))
        using(var to=new FileStream(script,FileMode.CreateNew))from.CopyTo(to);
        string source=kind=="title"?Path.Combine(folder!,TitleName(job.Text)):file!;
        // The quick renderer needs a graphics card. Without one Blender's other renderer does it, slower.
        string[] engines=kind is "glb" or "stl" or "obj"?[""]:kind=="picture"?["","CYCLES"]:["EEVEE","CYCLES"];
        foreach(string engine in engines){
            foreach(string old in new[]{"answer.json","out.png","out.mp4"})File.Delete(work.At(old));
            if(Directory.Exists(work.At("turn")))Directory.Delete(work.At("turn"),true);
            await File.WriteAllTextAsync(work.At("job.json"),JsonSerializer.Serialize(new{kind,engine,file=file??"",text=job.Text,seconds=job.Amount,width=job.Width,height=job.Height}),stop);
            bool last=engine==engines[^1];
            try{
                await VideoJobs.Tool(blender,["--background","--factory-startup","--disable-autoexec","--python-exit-code","1","--python",script],work,TimeSpan.FromMinutes(kind=="turntable"?60:kind=="title"?10:30),stop,start=>{
                    start.Environment["GODVIEW_JOB"]=work.At("job.json");
                    start.Environment["PYTHONDONTWRITEBYTECODE"]="1";
                    foreach(string part in new[]{"CONFIG","SCRIPTS","EXTENSIONS","DATAFILES"})start.Environment["BLENDER_USER_"+part]=Directory.CreateDirectory(work.At("user/"+part)).FullName;
                });
            }catch(VideoTrouble e)when(!last&&!e.Message.StartsWith("This took",StringComparison.Ordinal)){continue;}
            if(!File.Exists(work.At("answer.json")))if(last)throw new VideoTrouble("Blender couldn't do this. Your file is unchanged.");else continue;
            using var answer=JsonDocument.Parse(await File.ReadAllTextAsync(work.At("answer.json"),stop));
            var said=answer.RootElement;
            if(!said.GetProperty("ok").GetBoolean())throw new VideoTrouble(said.GetProperty("why").GetString() switch{"camera"=>"This Blender file has no camera, so there is nothing to take a picture with.","empty"=>"There is nothing to see in this Blender file.","open"=>"Blender can't open this file.","letters"=>"Blender's letters don't have everything in that title. Try it with plain letters.","old"=>"This Blender is too old for me. I need version 4 or newer.",_=>"Blender couldn't do this. Your file is unchanged."});
            string also=engine=="CYCLES"?" I used Blender's slower renderer because the quick one didn't work here.":"";
            int Told(string name)=>said.GetProperty(name).GetInt32();
            if(kind is "picture" or "title"){
                bool title=kind=="title";
                var look=File.Exists(work.At("out.png"))?VideoPng.Look(work.At("out.png")):null;
                var (width,height)=title?job.Width==0?(1920,1080):(job.Width,job.Height):(Told("width"),Told("height"));
                if(look==null||look.Width!=width||look.Height!=height||title&&(look.Clear<.2||look.Solid<.002)){if(last)throw new VideoTrouble("The picture didn't come out right, so I threw it away.");continue;}
                return new(true,(title?"I made the 3D title with a clear background.":$"I made a picture of {width} by {height}. Your Blender file is unchanged.")+also,VideoJobs.Finish(work.At("out.png"),source,title?"":"picture",".png"));
            }
            if(kind=="turntable"){
                if(!File.Exists(work.At("out.mp4"))||Mp4Seconds(work.At("out.mp4")) is not double seconds||Math.Abs(seconds-Told("frames")/24d)>.1){if(last)throw new VideoTrouble("The video didn't come out right, so I threw it away.");continue;}
                return new(true,$"I made a turning video of {VideoJobs.Say(seconds)}. Your Blender file is unchanged."+also,VideoJobs.Finish(work.At("out.mp4"),source,"turning",".mp4"));
            }
            string made=work.At("out."+kind);
            int count=Told("triangles");
            if(count==0||!File.Exists(made)||!Model(made,kind,count))throw new VideoTrouble("The exported file didn't pass my check, so I threw it away.");
            return new(true,$"I exported it as {kind.ToUpperInvariant()}. Your Blender file is unchanged."+(kind=="glb"?"":" Colours don't go into this kind of file."),VideoJobs.Finish(made,source,"","."+kind));
        }
        throw new VideoTrouble("Blender couldn't do this. Your file is unchanged.");
    }

    static string TitleName(string text)
    {
        string name=Regex.Replace(Regex.Replace(text,@"[^\p{L}\p{N} _-]"," ")," +"," ").Trim();
        return (name.Length>40?name[..40].Trim():name)+" title";
    }

    // GLB: whole, version 2, with shapes. STL: as many triangles as Blender counted. OBJ: faces that add up to them.
    static bool Model(string path,string kind,int triangles)
    {
        long length=new FileInfo(path).Length;
        if(kind=="obj"){
            long seen=0;
            foreach(string line in File.ReadLines(path))if(line.StartsWith("f ",StringComparison.Ordinal))seen+=line.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length-3;
            return seen==triangles;
        }
        using var file=File.OpenRead(path);
        var head=new byte[kind=="stl"?84:20];
        if(file.ReadAtLeast(head,head.Length,false)<head.Length)return false;
        if(kind=="stl")return BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(80))==triangles&&length==84+50L*triangles;
        int size=BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(12));
        if(BinaryPrimitives.ReadUInt32LittleEndian(head)!=0x46546C67||BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(4))!=2||BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(8))!=length||size<=0||size>length-20||size>256<<20)return false;
        var text=new byte[size];file.ReadExactly(text);
        using var json=JsonDocument.Parse(text);
        long points=0;
        if(!json.RootElement.TryGetProperty("meshes",out var meshes)||!json.RootElement.TryGetProperty("accessors",out var lists))return false;
        foreach(var part in meshes.EnumerateArray().SelectMany(m=>m.GetProperty("primitives").EnumerateArray()))if(part.TryGetProperty("indices",out var at))points+=lists[at.GetInt32()].GetProperty("count").GetInt64();
        // One shape can be used by several objects, so there may be fewer than Blender counted.
        return points>0&&points%3==0&&points/3<=triangles;
    }

    /// <summary>The length in the head of an MP4 file.</summary>
    static double? Mp4Seconds(string path)
    {
        using var file=File.OpenRead(path);
        var head=new byte[8];
        long end=file.Length;
        while(file.Position+8<=end){
            long start=file.Position;file.ReadExactly(head);
            long size=BinaryPrimitives.ReadUInt32BigEndian(head);string name=Encoding.ASCII.GetString(head,4,4);
            if(size==1){file.ReadExactly(head);size=BinaryPrimitives.ReadInt64BigEndian(head);}
            if(size<8||start+size>end)return null;
            if(name=="moov"){end=start+size;continue;}
            if(name=="mvhd"){
                var body=new byte[32];file.ReadExactly(body);
                double scale=BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(body[0]==1?20:12)),length=body[0]==1?BinaryPrimitives.ReadUInt64BigEndian(body.AsSpan(24)):BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(16));
                return scale>0?length/scale:null;
            }
            file.Position=start+size;
        }
        return null;
    }

    /// <summary>True when a path in the file starts with \\computer\. A file that can't be unpacked counts too.</summary>
    internal static bool NetworkPath(Stream file,CancellationToken stop)
    {
        file.Position=0;
        var head=new byte[4];int got=file.ReadAtLeast(head,4,false);file.Position=0;
        if(got<4)return false;
        // Blender writes its files plain, or packed with zstd or gzip.
        Stream open=BinaryPrimitives.ReadUInt32LittleEndian(head)==0xFD2FB528?new SharpCompress.Compressors.ZStandard.DecompressionStream(file,1<<16,true,true):head[0]==0x1F&&head[1]==0x8B?new GZipStream(file,CompressionMode.Decompress,true):file;
        const int Tail=80;
        var piece=new byte[1<<20];int kept=0;long total=0;
        try{
            for(;;){
                stop.ThrowIfCancellationRequested();
                int n=open.Read(piece,kept,piece.Length-kept),have=kept+n;
                if((total+=n)>64L<<30)return true;
                for(int i=0;i<have-4&&(n==0||i<have-Tail);i++){
                    // "//" is Blender's own sign for "beside this file".
                    if(piece[i] is not ((byte)'\\' or (byte)'/')||piece[i+1] is not ((byte)'\\' or (byte)'/')||piece[i]=='/'&&piece[i+1]=='/'||i>0&&piece[i-1]!=0)continue;
                    int j=i+2;
                    while(j<have&&j<i+Tail-2&&(char.IsAsciiLetterOrDigit((char)piece[j])||piece[j] is (byte)'.' or (byte)'-' or (byte)'_' or (byte)'?' or (byte)'@' or (byte)'$' or (byte)':'or >127))j++;
                    if(j>i+2&&j<have&&piece[j] is (byte)'\\' or (byte)'/')return true;
                }
                if(n==0)return false;
                kept=Math.Min(Tail,have);
                Array.Copy(piece,have-kept,piece,0,kept);
            }
        }catch(Exception e)when(e is InvalidDataException or EndOfStreamException or SharpCompress.Compressors.ZStandard.ZstdException){return true;}
        finally{if(open!=file)open.Dispose();file.Position=0;}
    }

    internal static bool Ready=>Blender()!=null;
    static string? Blender()
    {
        if(BlenderProgram!=null)return File.Exists(BlenderProgram)?BlenderProgram:null;
        if(!OperatingSystem.IsWindows())return null;
        var found=new List<(Version,string)>();
        foreach(string root in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Blender Foundation"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Blender Foundation")})
            if(Directory.Exists(root))foreach(string folder in Directory.GetDirectories(root,"Blender*"))
                if(File.Exists(Path.Combine(folder,"blender.exe")))found.Add((Version.TryParse(Path.GetFileName(folder).Replace("Blender","").Trim(),out var v)?v:new(0,0),Path.Combine(folder,"blender.exe")));
        return found.OrderByDescending(f=>f.Item1).Select(f=>f.Item2).FirstOrDefault();
    }
}
