using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using DrewOrbit;
using K=DrewOrbit.CreativeKind;

// dotnet run --project tests/creative-image            words, file reading and refusals: needs no other program
// dotnet run --project tests/creative-image -- --real folder   every job in the real programs, in an empty folder
Console.OutputEncoding=new UTF8Encoding(false);
int failed=0,checks=0;
void Check(bool good,string what){checks++;if(!good){failed++;Console.WriteLine("FAIL "+what);}}

if(Environment.GetEnvironmentVariable("CREATIVE_BIN") is {Length:>0} bin)
    ImageJobs.Find=n=>Path.Combine(bin,n switch{"GIMP"=>"gimp-console","Inkscape"=>"inkscape",_=>"krita"}) is var f && File.Exists(f)?f:null;

int at=Array.IndexOf(args,"--real");
if(at>=0){await Real.Run(Path.GetFullPath(args[at+1]));return 0;}

// 1. Words.
(string Say,K Kind,double Amount,string More)[] yes=[
    ("remove the background from this picture",K.RemoveBackground,0,""),("Can you cut out the background?",K.RemoveBackground,0,""),("get rid of the white background in this photo please",K.RemoveBackground,0,""),
    ("make the background of this image transparent",K.RemoveBackground,0,""),("crop this picture to a square",K.CropSquare,0,""),("make it square",K.CropSquare,0,""),("could you trim that photo into a square",K.CropSquare,0,""),
    ("crop it to 16:9",K.CropWide,0,""),("crop this image to widescreen",K.CropWide,0,""),("make this picture sixteen by nine",K.CropWide,0,""),
    ("resize this picture to 800 pixels wide",K.ResizeWidth,800,""),("shrink it to 1,200 px wide",K.ResizeWidth,1200,""),("make the photo 640 wide",K.ResizeWidth,640,""),("resize it to a width of 500",K.ResizeWidth,500,""),("scale my logo down to 300px wide",K.ResizeWidth,300,""),
    ("rotate it left",K.RotateLeft,0,""),("turn this photo to the right",K.RotateRight,0,""),("rotate the picture clockwise",K.RotateRight,0,""),("rotate this image 90 degrees counter-clockwise",K.RotateLeft,0,""),("turn it upside down",K.RotateHalf,0,""),("rotate it 180 degrees",K.RotateHalf,0,""),
    ("flip this picture",K.FlipSideways,0,""),("mirror it horizontally",K.FlipSideways,0,""),("flip the image vertically",K.FlipUpsideDown,0,""),
    ("make it brighter",K.Brighter,0,""),("make this picture a bit brighter",K.Brighter,15,""),("brighten this photo by 40%",K.Brighter,40,""),("make the photo a lot darker",K.Darker,65,""),("darken it slightly",K.Darker,15,""),
    ("give this photo more contrast",K.MoreContrast,0,""),("increase the contrast of this picture",K.MoreContrast,0,""),("lower the contrast in that image a little",K.LessContrast,15,""),
    ("make it black and white",K.BlackAndWhite,0,""),("turn this photo black-and-white",K.BlackAndWhite,0,""),("convert the image to grayscale",K.BlackAndWhite,0,""),("blur this picture",K.Blur,0,""),("blur it a lot",K.Blur,65,""),("sharpen the photo",K.Sharpen,0,""),("um, make this screenshot sharper",K.Sharpen,0,""),
    ("save this picture as a PNG",K.SaveAs,0,"png"),("convert it to jpeg",K.SaveAs,0,"jpg"),("turn this image into webp",K.SaveAs,0,"webp"),("save it as a png 1200 pixels wide",K.SaveAs,1200,"png"),("export this krita file as png",K.SaveAs,0,"png"),
    ("turn this svg into a png",K.SaveAs,0,"png"),("export this drawing as a PDF",K.SvgToPdf,0,""),("convert the text in this drawing to paths",K.SvgTextToPaths,0,""),("turn all the text into outlines",K.SvgTextToPaths,0,""),
    ("add the title Summer in Rome at the top of this picture",K.TitleTop,0,"Summer in Rome"),("Put the text \"Save & send, then go\" at the bottom of this photo.",K.TitleBottom,0,"Save & send, then go"),
    ("add a title that says Happy Birthday Mom! to this picture",K.TitleTop,0,"Happy Birthday Mom!"),("can you add a caption at the bottom of the photo that says Día de playa",K.TitleBottom,0,"Día de playa"),("write the words Lost Cat on this picture at the bottom",K.TitleBottom,0,"Lost Cat"),
];
foreach(var (say,kind,amount,more) in yes){
    var r=CreativeWords.Read(say);
    Check(r!=null && r.Kind==kind && r.Amount==amount && r.Text+r.Format==more,$"“{say}” should be {kind} {amount} {more}, was {r}");
}
foreach(string no in new[]{
    "don't crop this picture","never make it brighter","how do I crop this picture to a square","did you crop it to a square","why is it black and white","crop this picture to a square and send it to Anna","make it brighter and then sharper",
    "crop it","resize it","resize it to 5 pixels wide","resize it to 99999 wide","make it 1.5 times wider","make it 200% brighter","make the screen brighter","make my monitor darker","make the text darker","increase the brightness","rotate the screen left","flip the page","turn it off","turn it to the right channel",
    "blur the background","blur her face","blur my background in zoom","remove the background noise","remove the background app","remove the background music from this video","turn on captions","add a title","add a title to this picture","add the title Budget to this document","add a title slide","add text to this picture",
    "add the title Hello at the top of this picture and save it as a png","add the title Hello to this page","crop the video to a square","make the video brighter","save this page as a pdf","save this as a pdf","save this picture to my desktop","save it as holiday","convert this file to png","make it a square meter","sharpen my skills","make the picture brighter when it gets dark",
    "crop holiday.png to a square unless it is square already","turn this picture into a painting","turn left","make it","what is black and white","make it dark mode","delete this picture","open this picture","make the picture smaller","rotate it","darken the room","send this picture as a png","make this picture my wallpaper",""})
    Check(CreativeWords.Read(no)==null,$"“{no}” is not for this, was {CreativeWords.Read(no)}");
Check(CreativeWords.Read("make it brighter") is {Named:false} && CreativeWords.Read("make this photo brighter") is {Named:true},"says whether a picture was named");
var slow=Stopwatch.StartNew();
CreativeWords.Read("add the title "+string.Concat(Enumerable.Repeat("at the top of ",19)));CreativeWords.Read(string.Concat(Enumerable.Repeat("please ",42)));
Check(slow.ElapsedMilliseconds<500,"awkward requests are read quickly, took "+slow.ElapsedMilliseconds);

// Windows takes at most 32,767 letters in one environment variable.
using(var script=typeof(ImageJobs).Assembly.GetManifestResourceStream("creative/gimp-image.py")!)Check(script.Length<28000,"the script fits, it has "+script.Length);

// 2. Reading files, and refusals before any program starts.
string dir=Directory.CreateTempSubdirectory("creative").FullName,home=Path.Combine(dir,"home");
try{
    string scene=Path.Combine(dir,"holiday.png");
    Draw.Scene(scene,320,200);
    var p=Pixels.Read(scene);
    Check(PictureHead.Read(scene)==new PictureHead("png",320,200) && (p.FullWidth,p.FullHeight)==(320,200) && p.Coloured>0.5,"a PNG is read");
    Check(p.Differs(p,(x,y)=>(x,y))==0 && p.Differs(p,(x,y)=>(1-x,y))>10,"a mirrored picture is told from the original");
    var realFind=ImageJobs.Find;
    ImageJobs.Find=_=>null;
    async Task Refuses(CreativeRequest r,string file,string part){var x=await ImageJobs.Run(r,file,home,default);Check(!x.Done && x.File=="" && x.Text.Contains(part),$"{r.Kind} on {Path.GetFileName(file)}: {x.Text}");}
    string Write(string name,string text){string f=Path.Combine(dir,name);File.WriteAllText(f,text);return f;}
    await Refuses(new(K.CropSquare),scene,"GIMP 3");
    await Refuses(new(K.CropSquare),Path.Combine(dir,"gone.png"),"can't find");
    await Refuses(new(K.CropSquare),Write("words.png","this is no picture, only words in a file"),"can't read");
    await Refuses(new(K.CropSquare),Write("empty.png",""),"empty");
    await Refuses(new(K.SaveAs,Format:"png"),scene,"already a PNG");
    await Refuses(new(K.SvgToPdf),scene,"SVG");
    byte[] huge=File.ReadAllBytes(scene);huge[16]=0;huge[17]=1;huge[18]=0x86;huge[19]=0xa0;huge[20]=0;huge[21]=1;huge[22]=0x86;huge[23]=0xa0;
    string big=Path.Combine(dir,"big.png");File.WriteAllBytes(big,huge);
    await Refuses(new(K.Blur),big,"100 million");
    const string Svg="<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' viewBox='0 0 300 100'>";
    await Refuses(new(K.SvgToPng),Write("ok.svg",Svg+"<style>a{fill:url(#g)}</style><a href='https://example.com'><rect width='9' height='9'/></a><image href='data:image/png;base64,AA=='/></svg>"),"Inkscape");
    foreach(var (name,inner) in new[]{("file","<image xlink:href='../secret.png'/>"),("web","<image href='https://example.com/a.png'/>"),("css","<style>@import 'x.css';</style>"),("fill","<rect style='fill:url(file:///c:/a.svg#b)'/>"),("cdata","<style><![CDATA[a{background:URL( \"x.png\")}]]></style>"),("nested","<image href='data:image/svg+xml;base64,AA=='/>")})
        await Refuses(new(K.SvgToPng),Write("bad-"+name+".svg",Svg+inner+"</svg>"),"other files");
    await Refuses(new(K.SvgToPng),Write("script.svg",Svg+"<script>1</script></svg>"),"left it alone");
    await Refuses(new(K.SvgToPng),Write("entity.svg","<!DOCTYPE svg [<!ENTITY x SYSTEM 'file:///etc/passwd'>]>"+Svg+"<text>&x;</text></svg>"),"left it alone");
    await Refuses(new(K.SvgTextToPaths),Write("notext.svg",Svg+"<rect width='9' height='9'/></svg>"),"no text");
    await Refuses(new(K.Blur),Path.Combine(dir,"ok.svg"),"PNG first");
    await Refuses(new(K.SvgToPng,10000),Write("tall.svg","<svg xmlns='http://www.w3.org/2000/svg' width='1' height='900'/>"),"100 million");
    await Refuses(new(K.KritaToPng),Write("bad.kra","no zip at all, only words"),"Krita file");
    string linked=Path.Combine(dir,"linked.kra");
    using(var z=ZipFile.Open(linked,ZipArchiveMode.Create))using(var w=new StreamWriter(z.CreateEntry("maindoc.xml").Open()))w.Write("<DOC><IMAGE width='10' height='10'><layers><layer nodetype='filelayer' source='../x.png'/></layers></IMAGE></DOC>");
    await Refuses(new(K.KritaToPng),linked,"other files");

    // A program that lies, one that does nothing, and one that never ends.
    if(!OperatingSystem.IsWindows()){
        string fake=Path.Combine(dir,"fake.sh"),pid=Path.Combine(dir,"pid");
        void Fake(string body){File.WriteAllText(fake,"#!/bin/sh\n"+body+"\n");File.SetUnixFileMode(fake,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);}
        ImageJobs.Find=_=>fake;
        const string Facts="echo '{\"problem\":\"\",\"fromWidth\":320,\"fromHeight\":200,\"width\":200,\"height\":200}' >facts.json;cp in.png out.png;cp in.png before.png;cp in.png after.png";
        Fake(Facts);
        await Refuses(new(K.CropSquare),scene,"didn't look the way");await Refuses(new(K.RotateLeft),scene,"didn't look the way");await Refuses(new(K.FlipSideways),scene,"didn't look the way");
        await Refuses(new(K.BlackAndWhite),scene,"didn't look the way");await Refuses(new(K.Brighter),scene,"no difference");await Refuses(new(K.RemoveBackground),scene,"no difference");await Refuses(new(K.Blur),scene,"no difference");
        Fake("exit 0");await Refuses(new(K.CropSquare),scene,"GIMP stopped");
        Fake($"sleep 60 & echo $! >{pid}; wait");
        using var stop=new CancellationTokenSource(700);
        bool cancelled=false;
        try{await ImageJobs.Run(new(K.Blur),scene,home,stop.Token);}catch(OperationCanceledException){cancelled=true;}
        await Task.Delay(300);
        bool Lives()=>File.Exists("/proc/"+File.ReadAllText(pid).Trim()+"/stat") && !File.ReadAllText("/proc/"+File.ReadAllText(pid).Trim()+"/stat").Contains(") Z ");
        Check(cancelled && !Lives(),"cancelling ends the program and what it started");
        ImageJobs.Limit=TimeSpan.FromMilliseconds(700);
        await Refuses(new(K.Blur),scene,"too long");
        Check(!Lives(),"the time limit ends them too");
        ImageJobs.Limit=TimeSpan.FromMinutes(3);
    }
    Check(!Directory.EnumerateFileSystemEntries(Path.Combine(home,"jobs")).Any(),"nothing is left in the private folder");
    Check(!Directory.EnumerateFiles(dir,"*.part").Any() && !Directory.EnumerateFiles(dir,"holiday (*").Any(),"no file appears after a refusal");
    ImageJobs.Find=realFind;
}finally{Directory.Delete(dir,true);}
Console.WriteLine($"{checks-failed} of {checks} checks passed");
return failed==0?0:1;

/// <summary>Made-up pictures, written without any drawing program.</summary>
static class Draw
{
    internal static void Scene(string path,int w,int h)=>Png(path,w,h,(x,y)=>{
        double u=x/(double)w,v=y/(double)h;
        if(Math.Pow((u-0.8)*w/h,2)+Math.Pow(v-0.2,2)<0.012)return (255,220,90);
        if(u is >0.6 and <0.75 && v is >0.45 and <0.72)return (180,60,50);
        if(v>0.25+Math.Abs(u-0.3)*1.6 && v<0.62)return (110,90,80);
        return v<0.62?(90+(int)(60*v),140+(int)(60*v),225-(int)(40*v)):(60+(x*7+y*13)%40,120+(x*3+y*5)%40,50);
    });
    internal static void White(string path,int w,int h)=>Png(path,w,h,(_,_)=>(255,255,255));
    /// <summary>A red ball with a white spot on a stand, on an almost white background with a little grain.</summary>
    internal static void Plain(string path,int n)=>Png(path,n,n,(x,y)=>{
        double r=0,g=0,b=0;
        for(int i=0;i<9;i++){
            double u=(x+(i%3+0.5)/3)/n,v=(y+(i/3+0.5)/3)/n;
            var c=Math.Pow(u-0.42,2)+Math.Pow(v-0.3,2)<0.002?(250,250,250):Math.Pow(u-0.5,2)+Math.Pow(v-0.4,2)<0.05?(200,40,60):u is >0.42 and <0.58 && v>0.6?(40,70,160):(244,245,243);
            r+=c.Item1;g+=c.Item2;b+=c.Item3;
        }
        int grain=(x*31+y*17+x*y)%5-2;
        return ((int)(r/9)+grain,(int)(g/9)+grain,(int)(b/9)+grain);
    });
    static void Png(string path,int w,int h,Func<int,int,(int R,int G,int B)> colour)
    {
        using var raw=new MemoryStream();
        using(var z=new ZLibStream(raw,CompressionLevel.Fastest,true))for(int y=0;y<h;y++){
            byte[] line=new byte[1+w*3];
            for(int x=0;x<w;x++){var c=colour(x,y);line[1+x*3]=(byte)Math.Clamp(c.R,0,255);line[2+x*3]=(byte)Math.Clamp(c.G,0,255);line[3+x*3]=(byte)Math.Clamp(c.B,0,255);}
            z.Write(line);
        }
        using var f=File.Create(path);
        f.Write([0x89,(byte)'P',(byte)'N',(byte)'G',13,10,26,10]);
        byte[] Int(int v)=>[(byte)(v>>24),(byte)(v>>16),(byte)(v>>8),(byte)v];
        void Chunk(string name,byte[] data){byte[] all=[..Encoding.ASCII.GetBytes(name),..data];f.Write(Int(data.Length));f.Write(all);f.Write(Int((int)Crc(all)));}
        Chunk("IHDR",[..Int(w),..Int(h),8,2,0,0,0]);Chunk("IDAT",raw.ToArray());Chunk("IEND",[]);
    }
    static uint Crc(byte[] all){uint c=0xffffffff;foreach(byte b in all){c^=b;for(int i=0;i<8;i++)c=(c&1)!=0?0xedb88320^(c>>1):c>>1;}return ~c;}
}

/// <summary>Says each sentence, lets the real program do the job, and looks at the finished file.</summary>
static class Real
{
    internal static async Task Run(string dir)
    {
        if(Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())throw new InvalidOperationException("The folder has to be empty.");
        string home=Path.Combine(dir,"own"),files=Path.Combine(dir,"Made-up ' pictures & more");
        Directory.CreateDirectory(files);
        string F(string name)=>Path.Combine(files,name);
        Draw.Scene(F("holiday; import os 'é'.png"),1200,800);
        string scene=F("holiday; import os 'é'.png"),plain=F("ball.png"),white=F("white.png"),svg=F("card.svg");
        Draw.Plain(plain,900);Draw.White(white,700,500);
        File.WriteAllText(svg,"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 400 200\"><rect width=\"400\" height=\"200\" fill=\"#ffe9c0\"/><circle cx=\"70\" cy=\"100\" r=\"45\" fill=\"#c03040\"/><text x=\"140\" y=\"115\" font-family=\"Arial,DejaVu Sans,sans-serif\" font-size=\"40\" fill=\"#203060\">Hello there</text></svg>");
        var results=new List<string>();
        void Say(string job,bool good,string detail){string line=$"RESULT\t{job}\t{(good?"PROVEN":"WRONG")}\t{detail}";results.Add(line);Console.WriteLine(line);}
        async Task<string> Do(string request,string file,Func<string,string> look,bool refused=false)
        {
            var job=CreativeWords.Read(request);
            if(job==null){Say(request,false,"not understood");return "";}
            byte[] was=SHA256.HashData(File.ReadAllBytes(file));var time=File.GetLastWriteTimeUtc(file);
            int count=Directory.GetFiles(files).Length;
            var clock=Stopwatch.StartNew();
            var r=await ImageJobs.Run(job,file,home,default);
            string wrong=r.Done==refused?"unexpected":"";
            if(!SHA256.HashData(File.ReadAllBytes(file)).AsSpan().SequenceEqual(was) || File.GetLastWriteTimeUtc(file)!=time)wrong+=" THE ORIGINAL CHANGED";
            if(Directory.GetFiles(files).Length!=count+(r.Done?1:0))wrong+=" wrong number of files";
            string seen="";
            if(r.Done)try{seen=look(r.File);if(seen.StartsWith('!'))wrong+=" "+seen;}catch(Exception e){wrong+=" "+e.Message;}
            Say(request,wrong=="",$"{clock.Elapsed.TotalSeconds:0.0}s {wrong} {r.Text} {seen}".Replace("\n"," "));
            return r.File;
        }
        // What the finished file has to be, said here once more and apart from the checks in the product.
        Func<string,string> Is(string type,int w,int h,Func<Pixels,bool>? also=null)=>f=>{
            var head=PictureHead.Read(f);
            string text=$"{head?.Type} {head?.Width}x{head?.Height}";
            if(head!=new PictureHead(type,w,h))return "!"+text;
            if(type!="png")return text;
            var p=Pixels.Read(f);
            return (also==null || also(p)?"":"!looks wrong ")+text+" "+p.Grid;
        };
        static double Red((double R,double G,double B) c)=>c.R-c.B;
        var one=Pixels.Read(scene);
        // The sun is top right, the house right of the middle.
        bool Sun(Pixels p,double x,double y)=>p.Part(x-0.02,y-0.02,x+0.02,y+0.02) is var c && c.R>240 && c.B<120;
        await Do("save this picture as a jpg",scene,Is("jpg",1200,800));
        await Do("save this picture as webp",scene,Is("webp",1200,800));
        string jpg=Directory.GetFiles(files,"holiday*.jpg").FirstOrDefault()??scene,webp=Directory.GetFiles(files,"holiday*.webp").FirstOrDefault()??scene;
        await Do("save it as a png",jpg,Is("png",1200,800,p=>Sun(p,0.8,0.2)));
        await Do("convert this image to png",webp,Is("png",1200,800,p=>Sun(p,0.8,0.2)));
        await Do("crop this picture to a square",scene,Is("png",800,800,p=>Sun(p,0.95,0.2)));
        await Do("crop this picture to a square",scene,f=>Path.GetFileName(f).EndsWith("(square 2).png")?"second name is free of the first":"!"+f);
        await Do("crop it to 16:9",jpg,Is("jpg",1200,675));
        await Do("resize this photo to 640 pixels wide",scene,Is("png",640,427,p=>Sun(p,0.8,0.2)));
        await Do("resize it to 500 wide",webp,Is("webp",500,333));
        await Do("rotate it left",scene,Is("png",800,1200,p=>Sun(p,0.2,0.2)));
        await Do("rotate this picture to the right",scene,Is("png",800,1200,p=>Sun(p,0.8,0.8)));
        await Do("turn it upside down",scene,Is("png",1200,800,p=>Sun(p,0.2,0.8)));
        await Do("flip this picture",scene,Is("png",1200,800,p=>Sun(p,0.2,0.2)));
        await Do("flip the image vertically",scene,Is("png",1200,800,p=>Sun(p,0.8,0.8)));
        await Do("make it brighter",scene,Is("png",1200,800,p=>p.Mean>one.Mean+12));
        await Do("make this photo a lot darker",scene,Is("png",1200,800,p=>p.Mean<one.Mean-25));
        await Do("give this photo more contrast",scene,Is("png",1200,800,p=>p.Spread>one.Spread*1.1));
        await Do("lower the contrast in this photo",scene,Is("png",1200,800,p=>p.Spread<one.Spread*0.9));
        await Do("make it black and white",scene,Is("png",1200,800,p=>p.Coloured==0 && p.Spread>10));
        await Do("blur this picture",scene,Is("png",1200,800,p=>p.Edges<one.Edges*0.6));
        await Do("sharpen this picture",scene,Is("png",1200,800,p=>p.Edges>one.Edges*1.1));
        await Do("add the title Summer in 'Rome'; import os at the top of this picture",scene,Is("png",1200,800,p=>p.White(0,0.12)>0.01 && p.Part(0,0.005,0.02,0.05).B<130 && Sun(p,0.8,0.26)));
        await Do("add a caption at the bottom of this photo that says \"Día de playa & <b>sol</b>\"",jpg,Is("jpg",1200,800));
        await Do("add the title A very long title that needs more than one line to stay large enough to read to this picture",white,Is("png",700,500,p=>p.Part(0,0.01,0.02,0.1).G<125));
        await Do("remove the background from this picture",white,_=>"",refused:true);
        await Do("make it brighter",white,_=>"",refused:true);
        await Do("crop this picture to a square",plain,_=>"",refused:true);
        await Do("remove the background from this picture",plain,Is("png",900,900,p=>p.Clear is >0.6 and <0.85 && p.Alpha(5,5)==0 && p.Alpha(450,360)==255 && p.Alpha(378,270)==255 && p.Alpha(450,800)==255 && Red(p.Part(0.48,0.38,0.52,0.42))>100));
        await Do("remove the background from this picture",scene,_=>"",refused:true);
        string cut=Directory.GetFiles(files,"ball (no*").FirstOrDefault()??plain;
        await Do("save this picture as a jpg",cut,Is("jpg",900,900));
        // A phone picture lies on its side and says so in its first bytes.
        byte[] j=File.ReadAllBytes(jpg);string phone=F("phone.jpg");
        byte[] exif=[0xff,0xe1,0,34,..Encoding.ASCII.GetBytes("Exif\0\0"),(byte)'M',(byte)'M',0,42,0,0,0,8,0,1,1,0x12,0,3,0,0,0,1,0,6,0,0,0,0,0,0];
        File.WriteAllBytes(phone,[0xff,0xd8,..exif,..j[2..]]);
        await Do("save this picture as a png",phone,Is("png",800,1200,p=>Sun(p,0.8,0.8)));
        await Do("turn this svg into a png 1000 pixels wide",svg,Is("png",1000,500,p=>Red(p.Part(0.15,0.45,0.2,0.55))>80 && p.Part(0.35,0.4,0.95,0.6).R<245));
        await Do("export this drawing as a pdf",svg,f=>$"{new FileInfo(f).Length} bytes");
        string paths=await Do("convert the text in this drawing to paths",svg,f=>{string t=File.ReadAllText(f);return (t.Contains("<text")||!t.Contains("<path")?"!":"")+$"text left: {t.Contains("<text")}, shapes: {t.Split("<path").Length-1}";});
        if(paths!="")await Do("turn this svg into a png 1000 pixels wide",paths,Is("png",1000,500,p=>p.Part(0.35,0.4,0.95,0.6).R<245));
        // Krita makes its own file from the picture first.
        if(ImageJobs.Find("Krita") is {} krita){
            string kra=F("painting.kra"),own=Path.Combine(home,"krita");Directory.CreateDirectory(own);
            var s=new ProcessStartInfo(krita){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
            foreach(string a in new[]{"--nosplash","--resource-location",own,"--export","--export-filename",kra,scene})s.ArgumentList.Add(a);
            using var p=Process.Start(s)!;
            p.ErrorDataReceived+=(_,_)=>{};p.BeginErrorReadLine();
            if(!p.WaitForExit(180000))p.Kill(true);
            if(File.Exists(kra))await Do("export this krita file as a png",kra,Is("png",1200,800,q=>Sun(q,0.8,0.2)));
            else Say("export this krita file as a png",false,"Krita made no .kra file for the test");
        }else Say("export this krita file as a png",false,"Krita is not installed");
        Say("tidy",!Directory.EnumerateFileSystemEntries(Path.Combine(home,"jobs")).Any() && !Directory.GetFiles(files,"*.part").Any(),"private folder is empty");
        Console.WriteLine($"{results.Count(r=>r.Contains("\tPROVEN\t"))} of {results.Count} proven");
        Console.WriteLine("END creative");
    }
}
