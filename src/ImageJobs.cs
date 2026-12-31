using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace DrewOrbit;

/// <summary>How a creative job went. File is the new file, or "" when none was made.</summary>
internal sealed record CreativeResult(bool Done,string Text,string File="");

/// <summary>
/// Carries out one job on one picture with GIMP, Inkscape or Krita, without showing them. The programs, their arguments
/// and the script are fixed here. What was said reaches GIMP only as JSON in an environment variable, and the file is
/// worked on as a copy with a plain name in a private folder. The original is only read. The result is always a new file.
/// </summary>
internal static class ImageJobs
{
    internal static bool On=>Environment.GetEnvironmentVariable("ORBIT_CREATIVE")!="0";
    internal const long LargestFile=200L*1024*1024,LargestPicture=100_000_000;
    internal static TimeSpan Limit=TimeSpan.FromMinutes(3);
    static readonly SemaphoreSlim one=new(1,1);

    /// <summary>Whether a chosen file is of a kind that these jobs work on.</summary>
    internal static bool Takes(string file)=>Path.GetExtension(file).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".jpe" or ".jfif" or ".webp" or ".gif" or ".bmp" or ".svg" or ".kra";

    sealed class Stop(string text):Exception(text);

    // Tests set this. Otherwise only the usual places of the makers' own installers count, never the search path.
    internal static Func<string,string?> Find=name=>{
        string[] roots=[Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")];
        (string Folder,string File)[] places=name switch{
            "GIMP"=>[("GIMP 3/bin","gimp-console-3*.exe"),("GIMP 3/bin","gimp-console.exe")],
            "Inkscape"=>[("Inkscape/bin","inkscape.com"),("Inkscape/bin","inkscape.exe")],
            _=>[("Krita (x64)/bin","krita.com"),("Krita (x64)/bin","krita.exe"),("Krita/bin","krita.exe")]};
        foreach(string root in roots.Where(r=>r!=""))foreach(var (folder,file) in places){
            string at=Path.Combine(root,folder.Replace('/',Path.DirectorySeparatorChar));
            if(Directory.Exists(at) && Directory.EnumerateFiles(at,file).OrderBy(f=>f.Length).ThenByDescending(f=>f,StringComparer.OrdinalIgnoreCase).FirstOrDefault() is {} found)return found;
        }
        return null;
    };

    /// <summary>"home" is a folder of our own in the person's app data. It keeps an empty GIMP profile, so their settings and plug-ins play no part.</summary>
    internal static async Task<CreativeResult> Run(CreativeRequest job,string file,string home,CancellationToken token)
    {
        string work="";
        await one.WaitAsync(token);
        try{
            file=Path.GetFullPath(file);
            var info=new FileInfo(file);
            if(!info.Exists)throw new Stop("I can't find that picture any more.");
            if(info.Length>LargestFile)throw new Stop("That file is larger than 200 MB, which is too large for me.");
            if(info.Length==0)throw new Stop("That file is empty.");
            string jobs=Path.Combine(home,"jobs");
            Directory.CreateDirectory(jobs);
            foreach(string old in Directory.GetDirectories(jobs).Where(d=>Directory.GetCreationTimeUtc(d)<DateTime.UtcNow.AddDays(-1)))Clear(old);
            work=Path.Combine(jobs,Guid.NewGuid().ToString("N"));
            if(OperatingSystem.IsWindows())Directory.CreateDirectory(work);else Directory.CreateDirectory(work,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            string copy=Path.Combine(work,"copy");
            await using(var from=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            await using(var to=new FileStream(copy,FileMode.CreateNew))await from.CopyToAsync(to,token);

            var made=Path.GetExtension(file).ToLowerInvariant() switch{
                ".svg"=>await Drawing(job,work,copy,home,token),
                ".kra"=>await Painting(job,work,copy,home,token),
                _=>await Picture(job,work,copy,home,token)};
            token.ThrowIfCancellationRequested();
            string saved=await Place(Path.Combine(work,made.File),file,made.Label,Path.GetExtension(made.File),token);
            return new(true,$"{made.Text} It's a new file next to the original: “{Path.GetFileName(saved)}”.{made.Note}",saved);
        }
        catch(Stop e){return new(false,e.Message);}
        catch(TimeoutException){return new(false,"That took too long, so I stopped it. Nothing was changed.");}
        catch(Exception e) when(e is UnauthorizedAccessException or IOException or InvalidDataException or JsonException or XmlException or KeyNotFoundException or InvalidOperationException or Win32Exception or ArgumentException or NotSupportedException or OverflowException or IndexOutOfRangeException){
            return new(false,(e is UnauthorizedAccessException?"Windows didn't let me read the picture or save next to it.":"I couldn't finish that picture.")+" The original is as it was.");
        }
        finally{if(work!="")Clear(work);one.Release();}
    }

    sealed record Made(string File,string Label,string Text,string Note="");
    static string Program(string name)=>Find(name) ?? throw new Stop(name=="GIMP"?"I need GIMP 3 for that, and it isn't installed on this computer.":$"I need {name} for that, and it isn't installed on this computer.");

    // ---- Pictures: GIMP ----

    static readonly Lazy<string> Script=new(()=>{
        using var s=typeof(ImageJobs).Assembly.GetManifestResourceStream("creative/gimp-image.py") ?? throw new InvalidOperationException("The picture script is missing.");
        using var r=new StreamReader(s);
        return r.ReadToEnd().Replace("\r","");
    });

    static async Task<Made> Picture(CreativeRequest job,string work,string copy,string home,CancellationToken token)
    {
        if(job.Kind is CreativeKind.SvgToPng or CreativeKind.SvgTextToPaths or CreativeKind.SvgToPdf)throw new Stop("That works on SVG drawings, and this is an ordinary picture.");
        if(job.Kind==CreativeKind.KritaToPng)throw new Stop("That works on Krita files, and this isn't one.");
        // "Save it as a PNG 800 pixels wide" is a new size in another format.
        if(job is {Kind:CreativeKind.SaveAs,Amount:>0})job=job with{Kind=CreativeKind.ResizeWidth};
        var head=PictureHead.Read(copy) ?? throw new Stop("I can't read that as a picture. I can work with PNG, JPG, WebP, GIF and BMP.");
        if((long)head.Width*head.Height>LargestPicture)throw new Stop("That picture has more than 100 million pixels, which is too large for me.");
        if(head.Moves)throw new Stop("That's a moving picture. I only change still ones.");
        string to=job.Format is "png" or "jpg" or "webp"?job.Format:head.Type is "jpg" or "webp"?head.Type:"png";
        // JPG can't be transparent.
        if(job.Kind==CreativeKind.RemoveBackground && to=="jpg")to="png";
        if(job.Kind==CreativeKind.SaveAs && to==head.Type)throw new Stop($"That picture is already a {Said(to)}.");
        File.Move(copy,Path.Combine(work,"in."+head.Type));
        string profile=Path.Combine(home,"gimp");
        Directory.CreateDirectory(profile);
        string said=await Start(Program("GIMP"),["-i","-d","--batch-interpreter=python-fu-eval","-b","import os;exec(os.environ['GODVIEW_SCRIPT'])","--quit"],work,new(){
            ["GIMP3_DIRECTORY"]=profile,["GODVIEW_SCRIPT"]=Script.Value,
            ["GODVIEW_JOB"]=JsonSerializer.Serialize(new{folder=work,kind=job.Kind.ToString(),amount=job.Amount,text=job.Text,source=head.Type,format=to})},token);
        string facts=Path.Combine(work,"facts.json");
        if(!File.Exists(facts))throw new Stop(said.Contains("python-fu-eval",StringComparison.Ordinal)?"GIMP is installed without its Python part, which I need for this. GIMP's installer can add it.":"GIMP stopped before the picture was finished. The original is as it was.");
        using var doc=JsonDocument.Parse(await File.ReadAllTextAsync(facts,token));
        var f=doc.RootElement;
        switch(f.GetProperty("problem").GetString()){
            case "":break;
            case "uneven":throw new Stop("The background of this picture isn't even enough. I can only take out a plain one, such as a white wall or one flat colour, so I left it alone.");
            case "already":throw new Stop("The background of this picture is already transparent.");
            case "frames":throw new Stop("That file holds more than one picture. I only change single ones.");
            case "small":throw new Stop("That picture is too small for this.");
            case "large":throw new Stop("The result would have more than 100 million pixels, which is too large for me.");
            default:throw new Stop("GIMP couldn't finish that picture. The original is as it was.");
        }
        int N(string name)=>f.GetProperty(name).GetInt32();
        int w=N("fromWidth"),h=N("fromHeight");
        string file="out."+to,path=Path.Combine(work,file);
        var end=File.Exists(path)?PictureHead.Read(path):null;
        var before=await Task.Run(()=>Pixels.Read(Path.Combine(work,"before.png")),token);
        // A PNG is looked at itself. For JPG and WebP it is the finished file as read back.
        var after=await Task.Run(()=>Pixels.Read(to=="png"?path:Path.Combine(work,"after.png")),token);
        if(!((w,h)==(head.Width,head.Height) || (h,w)==(head.Width,head.Height)) || end==null || end.Type!=to)throw new Stop(Unsure);
        double band=job.Kind is CreativeKind.TitleTop or CreativeKind.TitleBottom?f.GetProperty("bandTall").GetDouble():0;
        if(Wrong(job,w,h,end,before,after,band) is {} wrong)throw new Stop(wrong);

        string note=to=="jpg" && before.Clear>0.001?" A JPG can't be see-through, so those parts are white now.":"";
        return job.Kind switch{
            CreativeKind.RemoveBackground=>new(file,"no background","I took out the plain background, so it's transparent now."," Have a look at the edges, and at parts that had the same colour as the background."),
            CreativeKind.CropSquare=>new(file,"square",$"I cropped it to a square from the middle, {end.Width} by {end.Height} pixels.",note),
            CreativeKind.CropWide=>new(file,"16x9",$"I cropped it to 16 by 9 from the middle, {end.Width} by {end.Height} pixels.",note),
            CreativeKind.ResizeWidth=>new(file,end.Width+" wide",$"It's {end.Width} by {end.Height} pixels now.",(end.Width>w?" That is larger than the original, so it won't look any sharper.":"")+note),
            CreativeKind.RotateLeft=>new(file,"turned left","I turned it to the left.",note),
            CreativeKind.RotateRight=>new(file,"turned right","I turned it to the right.",note),
            CreativeKind.RotateHalf=>new(file,"turned round","I turned it upside down.",note),
            CreativeKind.FlipSideways=>new(file,"mirrored","I mirrored it from left to right.",note),
            CreativeKind.FlipUpsideDown=>new(file,"flipped","I flipped it from top to bottom.",note),
            CreativeKind.Brighter=>new(file,"brighter","I made it brighter.",note),
            CreativeKind.Darker=>new(file,"darker","I made it darker.",note),
            CreativeKind.MoreContrast=>new(file,"more contrast","I gave it more contrast.",note),
            CreativeKind.LessContrast=>new(file,"less contrast","I gave it less contrast.",note),
            CreativeKind.BlackAndWhite=>new(file,"black and white","I made it black and white.",note),
            CreativeKind.Blur=>new(file,"blurred","I blurred it.",note),
            CreativeKind.Sharpen=>new(file,"sharper","I sharpened it.",note),
            CreativeKind.TitleTop=>new(file,"title",$"I put “{job.Text}” at the top.",note),
            CreativeKind.TitleBottom=>new(file,"title",$"I put “{job.Text}” at the bottom.",note),
            _=>new(file,"",$"I saved it as a {Said(to)}.",note)};
    }
    static string Said(string type)=>type switch{"jpg"=>"JPG","webp"=>"WebP",_=>"PNG"};
    const string Unsure="The finished picture didn't look the way it should, so I didn't keep it. The original is as it was.",
        Same="That made no difference that anyone could see on this picture, so I didn't keep it.";

    /// <summary>Compares the finished picture with the original. Null when it shows what was asked for.</summary>
    internal static string? Wrong(CreativeRequest job,int w,int h,PictureHead end,Pixels before,Pixels after,double band)
    {
        static (double,double) Straight(double x,double y)=>(x,y);
        const double Near=10;
        bool Size(int width,int height)=>end.Width==width && end.Height==height;
        bool Close(double a,double b,double by)=>Math.Abs(a-b)<=by;
        if(!Close(after.Width/(double)after.Height,end.Width/(double)end.Height,0.02*end.Width/end.Height+2.0*end.Width/end.Height/Math.Min(after.Width,after.Height)))return Unsure;
        switch(job.Kind){
            case CreativeKind.CropSquare or CreativeKind.CropWide:
                var (a,b)=job.Kind==CreativeKind.CropSquare?(1,1):(16,9);
                int cw=(int)Math.Min(w,(long)h*a/b),ch=(int)Math.Min(h,(long)w*b/a);
                if(!Size(cw,ch))return Unsure;
                if((cw,ch)==(w,h))return "That picture already has this shape.";
                double left=(w-cw)/2/(double)w,top=(h-ch)/2/(double)h;
                return after.Differs(before,(x,y)=>(left+x*cw/w,top+y*ch/h))<Near?null:Unsure;
            case CreativeKind.ResizeWidth:
                if(end.Width!=(int)job.Amount || !Close(end.Height,(double)h*end.Width/w,1))return Unsure;
                if(end.Width==w && job.Format=="")return $"That picture is already {w} pixels wide.";
                return after.Differs(before,Straight)<Near?null:Unsure;
            case CreativeKind.RotateLeft:return Size(h,w) && after.Differs(before,(x,y)=>(1-y,x))<Near?null:Unsure;
            case CreativeKind.RotateRight:return Size(h,w) && after.Differs(before,(x,y)=>(y,1-x))<Near?null:Unsure;
            case CreativeKind.RotateHalf:return Size(w,h) && after.Differs(before,(x,y)=>(1-x,1-y))<Near?null:Unsure;
            case CreativeKind.FlipSideways:return Size(w,h) && after.Differs(before,(x,y)=>(1-x,y))<Near?null:Unsure;
            case CreativeKind.FlipUpsideDown:return Size(w,h) && after.Differs(before,(x,y)=>(x,1-y))<Near?null:Unsure;
        }
        if(!Size(w,h) || (after.Width,after.Height)!=(before.Width,before.Height) && before.FullWidth==w)return Unsure;
        switch(job.Kind){
            case CreativeKind.SaveAs:return after.Differs(before,Straight)<Near?null:Unsure;
            case CreativeKind.Brighter:return after.Mean>before.Mean+1?null:Same;
            case CreativeKind.Darker:return after.Mean<before.Mean-1?null:Same;
            case CreativeKind.MoreContrast:return after.Spread>before.Spread+0.5?null:Same;
            case CreativeKind.LessContrast:return after.Spread<before.Spread-0.5?null:Same;
            case CreativeKind.BlackAndWhite:return before.Coloured<0.0005?"That picture is already black and white.":after.Coloured<0.0005?null:Unsure;
            case CreativeKind.Blur:return after.Differs(before,Straight)>=Near*2?Unsure:after.Edges<before.Edges*0.97?null:Same;
            case CreativeKind.Sharpen:return after.Differs(before,Straight)>=Near*2?Unsure:after.Edges>before.Edges*1.02?null:Same;
            case CreativeKind.RemoveBackground:
                double gone=after.Clear-before.Clear;
                return gone<0.02?Same:after.Clear>0.985?"Almost the whole picture has the colour of the background, so nothing would be left. I didn't keep it.":null;
            case CreativeKind.TitleTop or CreativeKind.TitleBottom:
                bool up=job.Kind==CreativeKind.TitleTop;
                if(band is <=0.01 or >0.5)return Unsure;
                double white=up?after.White(0,band):after.White(1-band,1);
                foreach(double x in new[]{0,0.98}){
                    var (r,g,bl)=up?after.Part(x,0,x+0.02,band*0.9):after.Part(x,1-band*0.9,x+0.02,1);
                    if(0.299*r+0.587*g+0.114*bl>125)return Unsure;
                }
                // White letters are on the dark band, and the rest of the picture is untouched.
                return white is >0.004 and <0.6 && after.Differs(before,Straight,up?band+0.03:0,up?1:1-band-0.03)<Near?null:Unsure;
        }
        return Unsure;
    }

    // ---- SVG drawings: Inkscape ----

    static async Task<Made> Drawing(CreativeRequest job,string work,string copy,string home,CancellationToken token)
    {
        if(job.Kind==CreativeKind.SaveAs && job.Format=="png" || job.Kind==CreativeKind.ResizeWidth)job=job with{Kind=CreativeKind.SvgToPng};
        if(job.Kind is not (CreativeKind.SvgToPng or CreativeKind.SvgToPdf or CreativeKind.SvgTextToPaths))
            throw new Stop("That's an SVG drawing. I can turn it into a PNG or a PDF, or turn its text into shapes. Ask for the PNG first, then I can change that.");
        var (shape,words)=await Task.Run(()=>Look(copy),token);
        if(job.Kind==CreativeKind.SvgTextToPaths && words==0)throw new Stop("There's no text in that drawing.");
        int width=job.Amount>0?(int)job.Amount:1600;
        if(job.Kind==CreativeKind.SvgToPng && (double)width*width/shape>LargestPicture)throw new Stop("The result would have more than 100 million pixels, which is too large for me.");
        string source=Path.Combine(work,"in.svg");
        File.Move(copy,source);
        string file=job.Kind switch{CreativeKind.SvgToPng=>"out.png",CreativeKind.SvgToPdf=>"out.pdf",_=>"out.svg"},path=Path.Combine(work,file);
        string[] how=job.Kind switch{
            CreativeKind.SvgToPng=>["--export-type=png","--export-area-page","--export-width="+width],
            CreativeKind.SvgToPdf=>["--export-type=pdf","--export-area-page"],
            _=>["--export-type=svg","--export-plain-svg","--export-text-to-path"]};
        string profile=Path.Combine(home,"inkscape");
        Directory.CreateDirectory(profile);
        await Start(Program("Inkscape"),[..how,"--export-filename="+path,source],work,new(){["INKSCAPE_PROFILE_DIR"]=profile},token);
        if(!File.Exists(path))throw new Stop("Inkscape couldn't finish that drawing. The original is as it was.");
        if(job.Kind==CreativeKind.SvgToPng){
            var p=await Task.Run(()=>Pixels.Read(path),token);
            if(p.FullWidth!=width)throw new Stop(Unsure);
            if(p.Clear>0.9999)throw new Stop("The finished picture was empty, so I didn't keep it. The drawing may lie outside its page.");
            return new(file,width+" wide",$"I made a PNG of it, {p.FullWidth} by {p.FullHeight} pixels.");
        }
        if(job.Kind==CreativeKind.SvgToPdf){
            byte[] pdf=await File.ReadAllBytesAsync(path,token);
            string text=Encoding.Latin1.GetString(pdf);
            if(!text.StartsWith("%PDF-",StringComparison.Ordinal) || !text.TrimEnd().EndsWith("%%EOF",StringComparison.Ordinal) || pdf.Length<500)throw new Stop(Unsure);
            return new(file,"","I made a PDF of it.");
        }
        var (_,left)=await Task.Run(()=>Look(path),token);
        if(left>0)throw new Stop("Some of the text stayed text, so I didn't keep it. The original is as it was.");
        return new(file,"text as shapes","I turned the text into shapes, so it looks the same on every computer."," The words can't be typed over in the new file.");
    }

    /// <summary>
    /// Reads a drawing before Inkscape does. A drawing that calls for other files or for the web is refused:
    /// it could pull in private pictures. Gives width divided by height, and the number of letters in text.
    /// </summary>
    internal static (double Shape,int Letters) Look(string path)
    {
        static bool Outside(string s)=>Regex.IsMatch(Regex.Replace(s,@"/\*.*?\*/","",RegexOptions.Singleline),@"@import|\\|url\(\s*[""']?\s*(?!#|data:image/(?:png|jpe?g|gif|webp);)",RegexOptions.IgnoreCase);
        const string Other="That drawing uses other files or web addresses, so I left it alone.";
        // Text macros in the head of a drawing could name other files, whatever the encoding.
        if(Encoding.Latin1.GetString(File.ReadAllBytes(path)).Replace("\0","").Contains("<!ENTITY",StringComparison.OrdinalIgnoreCase))throw new Stop("That drawing holds parts that I don't open, such as a script, so I left it alone.");
        double wide=0,tall=0;int letters=0,text=0;bool root=false,style=false;
        using var r=XmlReader.Create(path,new(){DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=LargestFile});
        try{
            while(r.Read()){
                if(r.NodeType==XmlNodeType.ProcessingInstruction && r.Name=="xml-stylesheet")throw new Stop(Other);
                if(r.NodeType is XmlNodeType.Text or XmlNodeType.CDATA){
                    if(style && Outside(r.Value))throw new Stop(Other);
                    if(text>0)letters+=r.Value.Count(c=>!char.IsWhiteSpace(c));
                }
                if(r.NodeType==XmlNodeType.EndElement){if(r.LocalName is "text" or "flowRoot")text--;style=false;continue;}
                if(r.NodeType!=XmlNodeType.Element)continue;
                string name=r.LocalName;
                if(!root){
                    if(name!="svg")throw new Stop("I can't read that as an SVG drawing.");
                    root=true;
                    var box=(r.GetAttribute("viewBox")??"").Split([' ',',','\n','\t'],StringSplitOptions.RemoveEmptyEntries).Select(v=>Number(v)).ToArray();
                    if(box.Length==4)(wide,tall)=(box[2],box[3]);
                    var (aw,ah)=(r.GetAttribute("width")??"",r.GetAttribute("height")??"");
                    // Different units on the two sides are rare. Then the box decides.
                    if(Unit(aw)==Unit(ah) && Unit(aw)!="%" && Number(aw)>0 && Number(ah)>0)(wide,tall)=(Number(aw),Number(ah));
                }
                if(name is "foreignObject" or "script" || r.NamespaceURI.Contains("XInclude",StringComparison.Ordinal))throw new Stop("That drawing holds parts that I don't open, such as a script, so I left it alone.");
                bool empty=r.IsEmptyElement;
                while(r.MoveToNextAttribute()){
                    if(r.LocalName is "href" or "src" && name!="a" && !Regex.IsMatch(r.Value,@"^\s*(?:#|data:image/(?:png|jpe?g|gif|webp);|$)",RegexOptions.IgnoreCase))throw new Stop(Other);
                    if(r.LocalName!="href" && r.Value.Contains("url",StringComparison.OrdinalIgnoreCase) && Outside(r.Value))throw new Stop(Other);
                    if(r.LocalName=="absref")throw new Stop(Other);
                }
                if(!empty){if(name is "text" or "flowRoot")text++;style=name=="style";}
            }
        }catch(XmlException){throw new Stop("I can't read that as an SVG drawing.");}
        if(!root)throw new Stop("I can't read that as an SVG drawing.");
        return (wide>0 && tall>0?wide/tall:1,letters);
    }
    static double Number(string s)=>double.TryParse(Regex.Match(s,@"^\s*[\d.]+(?:e[+-]?\d+)?").Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double v)?v:0;
    static string Unit(string s)=>Regex.Match(s.Trim(),@"[a-z%]*$").Value is var u && u=="px"?"":u;

    // ---- Krita paintings ----

    static async Task<Made> Painting(CreativeRequest job,string work,string copy,string home,CancellationToken token)
    {
        if(!(job.Kind==CreativeKind.KritaToPng || job is {Kind:CreativeKind.SaveAs,Format:"png",Amount:0}))
            throw new Stop("That's a Krita file. I can turn it into a PNG. Ask for that first, then I can change the PNG.");
        int w=0,h=0;
        try{
            using var zip=ZipFile.OpenRead(copy);
            var main=zip.GetEntry("maindoc.xml") ?? throw new Stop("I can't read that as a Krita file.");
            if(main.Length>50_000_000 || zip.Entries.Sum(e=>e.Length)>4L*1024*1024*1024)throw new Stop("That Krita file is too large for me.");
            using var r=XmlReader.Create(main.Open(),new(){DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=50_000_000});
            while(r.Read()){
                if(r.NodeType!=XmlNodeType.Element)continue;
                if(r.LocalName=="IMAGE"){w=(int)Number(r.GetAttribute("width")??"");h=(int)Number(r.GetAttribute("height")??"");}
                // A layer that is another file on the computer would pull that file into the result.
                if((r.GetAttribute("nodetype")??"") is "filelayer")throw new Stop("That painting uses other files, so I left it alone.");
            }
        }catch(Exception e) when(e is InvalidDataException or XmlException){throw new Stop("I can't read that as a Krita file.");}
        if(w<1 || h<1)throw new Stop("I can't read that as a Krita file.");
        if((long)w*h>LargestPicture)throw new Stop("That painting has more than 100 million pixels, which is too large for me.");
        string source=Path.Combine(work,"in.kra"),path=Path.Combine(work,"out.png"),own=Path.Combine(home,"krita");
        File.Move(copy,source);
        Directory.CreateDirectory(own);
        await Start(Program("Krita"),["--nosplash","--resource-location",own,"--export","--export-filename",path,source],work,new(),token);
        if(!File.Exists(path))throw new Stop("Krita couldn't finish that painting. The original is as it was.");
        var p=await Task.Run(()=>Pixels.Read(path),token);
        if((p.FullWidth,p.FullHeight)!=(w,h))throw new Stop(Unsure);
        if(p.Clear>0.9999)throw new Stop("The finished picture was empty, so I didn't keep it.");
        return new("out.png","",$"I made a PNG of the painting, {w} by {h} pixels.");
    }

    // ---- Shared ----

    static readonly string[] Dropped=["PYTHONPATH","PYTHONHOME","PYTHONSTARTUP","PYTHONINSPECT","GIMP3_DIRECTORY","GIMP3_PLUGINDIR","GIMP3_SYSCONFDIR","GIMP3_DATADIR","GEGL_PATH","BABL_PATH","GI_TYPELIB_PATH","GTK_PATH","GTK_MODULES","GIO_EXTRA_MODULES","INKSCAPE_DATADIR","INKSCAPE_PROFILE_DIR","QT_PLUGIN_PATH","KRITA_PLUGIN_PATH","GODVIEW_JOB","GODVIEW_SCRIPT"];

    static async Task<string> Start(string program,string[] arguments,string folder,Dictionary<string,string> settings,CancellationToken token)
    {
        var start=new ProcessStartInfo(program){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string a in arguments)start.ArgumentList.Add(a);
        foreach(string d in Dropped)start.Environment.Remove(d);
        foreach(var (name,value) in settings)start.Environment[name]=value;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(Limit);
        using var p=Process.Start(start) ?? throw new Stop("The program didn't start.");
        if(OperatingSystem.IsWindows())EngineJob.Bind(p);
        var said=new StringBuilder();
        void Keep(object _,DataReceivedEventArgs e){if(e.Data!=null)lock(said)if(said.Length<20000)said.AppendLine(e.Data);}
        p.OutputDataReceived+=Keep;p.ErrorDataReceived+=Keep;
        p.BeginOutputReadLine();p.BeginErrorReadLine();
        try{
            p.StandardInput.Close();
            await p.WaitForExitAsync(limit.Token);
        }catch(OperationCanceledException){
            // Only the program that was started here, with what it started itself.
            try{p.Kill(entireProcessTree:true);}catch(Exception e) when(e is InvalidOperationException or Win32Exception or AggregateException){}
            try{await p.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));}catch(TimeoutException){}
            token.ThrowIfCancellationRequested();
            throw new TimeoutException();
        }
        lock(said)return said.ToString();
    }

    /// <summary>"holiday (square).png" next to the original. A name that is taken gets a number. Nothing is ever replaced.</summary>
    static async Task<string> Place(string made,string original,string label,string type,CancellationToken token)
    {
        string folder=Path.GetDirectoryName(original)!,name=Path.GetFileNameWithoutExtension(original),part=Path.Combine(folder,".godview-"+Guid.NewGuid().ToString("N")+".part");
        try{
            await using(var from=File.OpenRead(made))await using(var to=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None)){await from.CopyToAsync(to,token);to.Flush(true);}
            for(int i=1;i<1000;i++){
                string extra=string.Join(' ',new[]{label,i==1?"":i.ToString()}.Where(x=>x!="")),path=Path.Combine(folder,name+(extra==""?"":$" ({extra})")+type);
                if(File.Exists(path) || Directory.Exists(path))continue;
                try{File.Move(part,path,false);return path;}
                catch(IOException) when(File.Exists(path)){}
            }
            throw new Stop("There are too many files with that name already.");
        }finally{try{File.Delete(part);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}}
    }

    static void Clear(string folder)
    {
        for(int i=0;i<5;i++){
            try{Directory.Delete(folder,true);return;}
            catch(DirectoryNotFoundException){return;}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){Thread.Sleep(200);}
        }
    }
}
