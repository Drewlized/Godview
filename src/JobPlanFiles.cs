using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>One plain step out of a loose request. Only the fields that its kind needs are filled.</summary>
internal sealed record PlainStep(string Do)
{
    internal string Name{get;init;}="";      // of the new file, folder or copy
    internal string Place{get;init;}="";     // desktop or documents
    internal string Text{get;init;}="";      // of a note, a line or a sign
    internal string From{get;init;}="";      // replace this
    internal string To{get;init;}="";        // with that, or where files go
    internal bool ButTitle{get;init;}        // the first line stays
    internal string First{get;init;}="";     // window titles
    internal string Second{get;init;}="";
    internal string Keep{get;init;}="";      // first, second or both
    internal string Action{get;init;}="";    // move, copy or rename
    internal string Which{get;init;}="";
    internal string In{get;init;}="";
    internal int Turn{get;init;}
    internal bool Mirror{get;init;}
    internal int Percent{get;init;}=100;
    internal string Format{get;init;}="";
    internal string Color{get;init;}="";
    internal bool Bigger{get;init;}
    internal (string Box,string Value)[] Fields{get;init;}=[];
    internal string[] Titles{get;init;}=[]; // windows that stay
}

/// <summary>Carries out the plain steps that make or carry files. It never replaces a file, and everything it makes can be put back.</summary>
internal sealed class PlainFiles(IExplorer explorer,nint front,string goal,DateTime now)
{
    static readonly string[] known=["desktop","downloads","documents","pictures","videos","music","onedrive"];
    /// <summary>The newest file that was made, for showing it.</summary>
    internal string Made{get;private set;}="";
    /// <summary>How many files the last step is about.</summary>
    internal int Count{get;private set;}
    /// <summary>A folder that isn't open in front looks like one that is, so the file jobs need no window for it.</summary>
    sealed class Opened(IExplorer inner,string folder,nint window,bool bin=false):IExplorer
    {
        readonly ExplorerView view=new(window,folder,Path.GetFileName(folder),[]);
        public ExplorerView[] Views()=>[view];
        public string[] Order(ExplorerView v)=>Directory.EnumerateFileSystemEntries(folder).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        public string? Sort(ExplorerView v,string column,bool down)=>"I can’t sort that folder here.";
        public string? Show(ExplorerView v,string how)=>"I can’t change that view here.";
        public void Mark(ExplorerView v,string path,bool on,bool clear){}
        public void Clear(ExplorerView v){}
        public string Recycle(string path)=>bin?inner.Recycle(path):throw new InvalidOperationException("this step never deletes");
        public string? Place(string name)=>inner.Place(name);
        public string? OpenFolder(string path)=>inner.OpenFolder(path);
        public string? OpenFile(string path)=>inner.OpenFile(path);
    }
    static string Bare(string name)=>FileRequest.Fold(Regex.Replace(name.Trim(),@"^(?:(?:the|my|this|in|from|folder) )+| (?:folder|directory)$","",RegexOptions.IgnoreCase));
    static string? Known(string words)=>known.FirstOrDefault(k=>Regex.IsMatch(words.Replace("one drive","onedrive",StringComparison.OrdinalIgnoreCase),$@"\b(?:{k}|{k.TrimEnd('s')})\b",RegexOptions.IgnoreCase));
    /// <summary>The one folder with this name in the main places, or one step below them.</summary>
    internal string[] Named(string name)
    {
        string want=Bare(name);if(want=="")return [];
        var places=known.Select(explorer.Place).OfType<string>().Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(explorer.Views().FirstOrDefault(v=>v.Window==front) is {Folder:not ""} here)places=[here.Folder,..places];
        IEnumerable<string> Inside(string folder){try{return Directory.EnumerateDirectories(folder,"*",new EnumerationOptions{IgnoreInaccessible=true}).Take(500).ToArray();}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return [];}}
        var near=places.SelectMany(Inside).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var found=near.Where(d=>Bare(Path.GetFileName(d))==want).ToArray();
        return found.Length>0?found:near.Take(200).SelectMany(Inside).Where(d=>Bare(Path.GetFileName(d))==want).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray();
    }
    (string? Folder,string Why) Where(string said)
    {
        var here=explorer.Views().FirstOrDefault(v=>v.Window==front);
        // The place has to be in the person's own words. "Here" is the folder in front.
        if(Bare(said) is not ("" or "here") && Regex.IsMatch(goal,@"\b"+Regex.Escape(Bare(said))+@"\b",RegexOptions.IgnoreCase) && !known.Contains(Bare(said))){
            var fits=Named(said);
            if(here!=null && Bare(Path.GetFileName(here.Folder))==Bare(said))return (here.Folder,"");
            return fits.Length==1?(fits[0],""):(null,fits.Length==0?$"I can’t find a folder called “{said}”.":$"There is more than one folder called “{said}”. Open the one you mean, then ask again.");
        }
        if(here is {Folder:not ""})return (here.Folder,"");
        // "Move the PDFs to the desktop": that is where they go, not where they are.
        string? place=Known(said)??Known(Regex.Replace(goal,@"\b(?:to|onto|into|on) (?:my |the )?(?:desktop|downloads|documents|pictures|photos|videos|music|one ?drive)\b","",RegexOptions.IgnoreCase));
        if(place!=null && explorer.Place(place) is {} path && Directory.Exists(path))return (path,"");
        return (null,"I can’t tell which folder you mean. Open it, then ask again.");
    }

    static string Free(string folder,string name,string ending)
    {
        string path=Path.Combine(folder,name+ending);
        for(int i=2;File.Exists(path) || Directory.Exists(path);i++)path=Path.Combine(folder,$"{name} {i}{ending}");
        return path;
    }
    static string Good(string name,string otherwise)
    {
        name=Regex.Replace(name,"[\\\\/:*?\"<>|\\p{Cc}\\p{Cf}]"," ");name=Regex.Replace(name,@"\s+"," ").Trim(' ','.');if(name.Length>60)name=name[..60].Trim();
        return Desktop.GoodFileName(name)?name:otherwise;
    }
    /// <summary>A name of its own for the unfinished file. "Movie.mp4.part" can be a download of the person.</summary>
    internal static string Half(string path)=>path+"."+Guid.NewGuid().ToString("N")[..8]+".part";
    /// <summary>Puts these bytes in the place of the file's. When Windows refuses, nothing is left lying beside it.</summary>
    internal static void Swap(string file,byte[] now)
    {
        string half=Half(file);
        try{File.WriteAllBytes(half,now);File.Replace(half,file,null);}
        catch{try{File.Delete(half);}catch(Exception x)when(x is IOException or UnauthorizedAccessException){}throw;}
    }
    /// <summary>One new file. It is written beside its name first, so nobody ever sees half of it.</summary>
    DirectStep Make(string path,Action<string> write,string from,string kind,Func<string,string> tell)=>new(){Summary="Make “"+Path.GetFileName(path)+"”?",Button="Make it",Run=gate=>{
        var run=new JobRun("make "+Path.GetFileName(path),gate);string name=Path.GetFileName(path);
        if(run.Next(name)){
            string half=Half(path);
            try{
                if(ExplorerJobs.Barred(Path.GetDirectoryName(path)!) is {} barred)throw new IOException(barred);
                write(half);File.Move(half,path,false);
                run.Done(name,new JobChange(kind,from,path));Made=path;
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ExternalException or ArgumentException){
                try{File.Delete(half);}catch(Exception x)when(x is IOException or UnauthorizedAccessException){}
                run.Failed(name,"Windows did not let me save it");
            }
        }
        return (run.Report(r=>r.Complete?tell(path):r.Stopped?$"I stopped before I made “{name}”.":$"I couldn’t make “{name}”, because Windows did not let me save it there."),run.Reason);
    }};
    static string Place(string path)=>Path.GetFileName(Path.GetDirectoryName(path)) is {Length:>0} p?p:"that folder";
    internal DirectStep Note(string name,string place,string text)
    {
        if(explorer.Place(place) is not {} folder || !Directory.Exists(folder))return DirectStep.Say($"I can’t find your {place} folder.");
        return Make(Free(folder,Good(name,"Note"),".txt"),half=>File.WriteAllText(half,text.Replace("\n","\r\n")+"\r\n",new UTF8Encoding(false)),"","made",p=>$"I made “{Path.GetFileNameWithoutExtension(p)}” in {Place(p)}.");
    }

    /// <summary>One line more in a note that isn't open. Null when the words fit no single note.</summary>
    internal (string? File,string Why) Closed(string name)
    {
        string want=Regex.Replace(Bare(name),@"\b(?:notes?|file|list)\b","").Trim();if(want=="")want=Bare(name);
        IEnumerable<string> Texts(string folder){try{return Directory.EnumerateFiles(folder,"*",new EnumerationOptions{IgnoreInaccessible=true}).Where(f=>Path.GetExtension(f).ToLowerInvariant() is ".txt" or ".md").Take(2000).ToArray();}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return [];}}
        var places=new[]{"desktop","documents","downloads"}.Select(explorer.Place).OfType<string>().Where(Directory.Exists).ToList();
        if(explorer.Views().FirstOrDefault(v=>v.Window==front) is {Folder:not ""} here)places.Insert(0,here.Folder);
        var all=places.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(Texts).ToArray();
        string Stem(string f)=>Bare(Path.GetFileNameWithoutExtension(f));
        var fits=all.Where(f=>Stem(f)==Bare(name) || Stem(f)==want).ToArray();
        if(fits.Length==0)fits=all.Where(f=>Regex.IsMatch(Stem(f),@"(?<!\p{L})"+Regex.Escape(want)+@"(?!\p{L})")).ToArray();
        return fits.Length==1?(fits[0],""):(null,fits.Length==0?$"I can’t find a note called “{name}” on your desktop, in Documents or in Downloads.":$"There is more than one note called “{name}”. Open the one you mean, then ask again.");
    }
    /// <summary>Writes one line at the end and keeps everything else byte by byte. Gives back what undoes it.</summary>
    internal static Func<string?> Append(string file,string line)
    {
        byte[] was=File.ReadAllBytes(file);
        var code=was is [0xFF,0xFE,..]?new UnicodeEncoding(false,false):was is [0xFE,0xFF,..]?new UnicodeEncoding(true,false):(Encoding)new UTF8Encoding(false,true);
        string text;
        try{text=code.GetString(was);}catch(DecoderFallbackException){code=Encoding.Latin1;text=code.GetString(was);if(line.Any(c=>c>255))throw new IOException("other letters than the note can hold");}
        if(text.Contains('\0'))throw new IOException("its letters are stored in a way I don't know");
        string end=text.Contains("\r\n") || !text.Contains('\n')?"\r\n":"\n";
        byte[] more=code.GetBytes((text=="" || text.EndsWith('\n')?"":end)+line.Replace("\n",end)+(text.EndsWith('\n') || text==""?end:"")),now=[..was,..more];
        Swap(file,now);
        return ()=>{
            if(!File.Exists(file) || !File.ReadAllBytes(file).AsSpan().SequenceEqual(now))return "the note was changed after that";
            Swap(file,was);return null;
        };
    }
    internal DirectStep Cut(PlainStep s,string title)
    {
        if(Shown(title) is not {} file)return DirectStep.Say("I can’t tell which file that picture is. Open it from its folder, then ask again.");
        Rectangle? area;string why;
        try{using var was=new Bitmap(file);if((long)was.Width*was.Height>100_000_000)return DirectStep.Say("This picture is too large for that.");area=JobPicture.Find(was.Width,was.Height,was.GetPixel,s.Color,out why);}
        catch(Exception e)when(e is IOException or ArgumentException or ExternalException){return DirectStep.Say("I can’t read that picture.");}
        if(area is not {} part)return DirectStep.Say(why);
        string what=Regex.Replace(s.Text,"^(?:the|a|an) ","",RegexOptions.IgnoreCase),name=Good(s.Name!=""?s.Name:what!=""?what:Path.GetFileNameWithoutExtension(file)+" part","Part");
        return Make(Free(Path.GetDirectoryName(file)!,char.ToUpper(name[0])+name[1..],".png"),half=>{
            using var was=new Bitmap(file);using var made=new Bitmap(part.Width,part.Height,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(made))g.DrawImage(was,new Rectangle(0,0,part.Width,part.Height),part,GraphicsUnit.Pixel);
            Write(made,half,".png");
        },file,"made",p=>$"I saved {(what==""?"that part":"the "+what)} as {ExplorerJobs.Show(p)} in {Place(p)}, {part.Width} by {part.Height}. {ExplorerJobs.Show(file)} is as it was.");
    }

    internal DirectStep Carry(PlainStep s)
    {
        string which=s.Which;
        // "The invoices from November": a name that says it is stronger than the day a file was last changed.
        string month=Regex.Match(which,@"\b(?:january|february|march|april|may|june|july|august|september|october|november|december)\b",RegexOptions.IgnoreCase).Value;
        if(month!="" && Where(s.In).Folder is {} look && Directory.EnumerateFiles(look).Take(5000).Any(f=>Regex.IsMatch(Path.GetFileName(f),@"(?<!\p{L})"+month+@"(?!\p{L})",RegexOptions.IgnoreCase)))
            which=Regex.Replace(Regex.Replace(which,@"\b(?:from|of|in|for|dated)?\s*(?:\b(?:the month of )?)"+month+@"\b"," ",RegexOptions.IgnoreCase),@"\s+"," ").Trim()+" with "+month.ToLowerInvariant();
        var set=ExplorerRequest.Set(which,now);
        // "All invoices" is no kind of file. It is a word in the names, or the name of the folder they are in.
        if(set==null && Regex.Match(which,@"^(?:all )?(?:the |my )?(?<what>\p{L}{3,}?)s?(?: with (?<month>\p{L}+))?$",RegexOptions.IgnoreCase) is {Success:true} word && Where(s.In).Folder is {} inside && Regex.IsMatch(goal,@"\b"+word.Groups["what"].Value,RegexOptions.IgnoreCase)){
            string what=word.Groups["what"].Value;bool names=Directory.EnumerateFiles(inside).Take(5000).Any(f=>FileRequest.Has(Path.GetFileName(f),what));
            if(names || Path.GetFileName(inside).Contains(what,StringComparison.OrdinalIgnoreCase) && word.Groups["month"].Success)
                set=new("all"){Terms=[..new[]{names?what:"",word.Groups["month"].Value}.Where(t=>t!="")]};
        }
        if(set==null)return DirectStep.Say($"I can’t tell which files “{s.Which}” means.");
        var (folder,why)=Where(set.Place!=""?set.Place:s.In);
        if(folder==null)return DirectStep.Say(why);
        set=set with{Place=""};
        // "The newest file" is one file, whatever else is there. A folder isn't meant.
        const nint window=-7;var at=new Opened(explorer,folder,window,s.Action=="recycle");var jobs=new ExplorerJobs(at,window);
        string[] Fits(){
            try{return ExplorerJobs.Match(set,new DirectoryInfo(folder).EnumerateFileSystemInfos("*",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System}).Where(i=>i is FileInfo || set.Kind=="folder").Select(i=>i.FullName).Order(StringComparer.OrdinalIgnoreCase).ToArray(),null).Paths;}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){return [];}
        }
        if(set.Which=="selected"){
            // "These" are the marked files, or all of them when nothing is marked.
            var marked=explorer.Views().FirstOrDefault(v=>v.Folder.Equals(folder,StringComparison.OrdinalIgnoreCase))?.Selected??[];
            if(marked.Length>0){jobs=new ExplorerJobs(explorer,front);at=null!;}
            else set=new("all");
        }
        // "Taken in 2025" needs a day of the picture itself. The day of the file says when it was copied.
        if(set.Taken && at!=null){
            var open=ExplorerJobs.Match(set with{From=null,To=null,Taken=false},Directory.EnumerateFiles(folder).Take(5000).ToArray(),null).Paths.Where(f=>Conditions.Day(f)==null).ToArray();
            if(open.Length>0)return DirectStep.Say($"{ExplorerJobs.Show(open[0])}{(open.Length>1?$" and {open.Length-1} more":"")} {(open.Length>1?"don’t":"doesn’t")} say when {(open.Length>1?"they were":"it was")} taken, so I moved nothing.");
        }
        var files=at==null?[]:Fits();Count=at==null?explorer.Views().First(v=>v.Folder.Equals(folder,StringComparison.OrdinalIgnoreCase)).Selected.Length:files.Length;
        if(at!=null && files.Length==0)return DirectStep.Say($"Nothing in “{Path.GetFileName(folder)}” fits “{s.Which}”. Nothing was changed.");
        if(s.Action=="recycle"){
            // The one that was meant, by name, after a question. Never a list.
            if(files.Length!=1)return DirectStep.Say($"{files.Length} files fit that. Which one do you mean?");
            string size=ExplorerJobs.Bytes(new FileInfo(files[0]).Length);
            var step=jobs.Prepare(new FileJob(FileVerb.Recycle){Items=set with{One=true}});
            return step.Question==null?step:step with{Question=$"{ExplorerJobs.Show(files[0])} is the {set.Order} one, {size}. Move it to the Recycle Bin?"};
        }
        // An earlier zip file with the same words in its name isn't packed again.
        if(s.Action=="zip" && set.Which=="all" && set.Kind=="" && set.Except==null && !Regex.IsMatch(goal,@"\bzips\b|\bzip files\b|\barchives\b",RegexOptions.IgnoreCase))set=set with{Except=ExplorerRequest.Set("all zip files",now)};
        if(s.Action=="zip")return jobs.Prepare(new FileJob(FileVerb.Zip){Items=set,Names=[s.Name!=""?Path.GetFileNameWithoutExtension(Path.GetFileName(Free(folder,Good(s.Name,"Files"),".zip"))):Path.GetFileNameWithoutExtension(Free(folder,"Files",".zip"))],Sure=true});
        string to=Bare(s.To);
        // "Find the newest file in reports, make a copy": the copy stays in reports.
        if(s.Action=="copy" && s.Name!="" && to!="" && !to.StartsWith("new") && Where(s.To).Folder is {} there && there.Equals(folder,StringComparison.OrdinalIgnoreCase))to="same";
        if(s.Action=="rename" || s.Action=="copy" && s.Name!="" && files.Length==1 && to is "" or "same" or "same folder" or "here" && s.Name!=""){
            const string spoken="one two three four five six seven eight nine ten eleven twelve";
            string stem=Regex.Replace(s.Name,@"\s*(?:\d+|\b(?:"+spoken.Replace(' ','|')+@"))$","",RegexOptions.IgnoreCase);
            // "Holiday one, two, three" is written the way it was said, as far as such words are common.
            bool letters=files.Length<=12 && Regex.IsMatch(goal,@"\b"+Regex.Escape(stem)+@" one\b",RegexOptions.IgnoreCase);
            if(s.Action=="rename" && s.Keep!="" && set.Order=="" && files.Length>1)set=set with{Order=s.Keep,Take=files.Length};
            if(stem=="")return DirectStep.Say("Which name should they get?");
            if(s.Action=="copy"){
                if(files.Length!=1)return DirectStep.Say($"{files.Length} files fit that, and only one can get the name “{s.Name}”. Which one do you mean?");
                string ending=Path.GetExtension(files[0]),name=s.Name.EndsWith(ending,StringComparison.OrdinalIgnoreCase)?s.Name[..^ending.Length]:s.Name;
                if(ExplorerRequest.BadName(name) is {} bad)return DirectStep.Say(bad);
                return Make(Free(folder,name,ending),half=>File.Copy(files[0],half,false),files[0],"copy",p=>$"I copied {ExplorerJobs.Show(files[0])} as {ExplorerJobs.Show(p)} in {Place(p)}.");
            }
            if(at==null)return DirectStep.Say("Say the new names for the marked files, such as “name them trip 1 and trip 2”.");
            if(files.Length==1)return jobs.Prepare(new FileJob(FileVerb.Rename){Items=set with{One=true},Names=[s.Name],Sure=true});
            return jobs.Prepare(new FileJob(FileVerb.Name){Items=set,Names=[..Enumerable.Range(1,files.Length).Select(i=>letters?$"{stem} {spoken.Split(' ')[i-1]}":$"{stem} {i}")],Sure=true});
        }
        string dest=Known(to)??(to is "" or "new" or "new folder" or "same folder"?"@new:"+Good(s.Name,"Files"):Named(s.To).Length>0?s.To:"@new:"+Good(s.Name!=""?s.Name:s.To,"Files"));
        return jobs.Prepare(new FileJob(s.Action=="copy"?FileVerb.Copy:FileVerb.Move){Items=set,Dest=dest,Sure=true,SureDest=true});
    }

    /// <summary>The picture that is open in front, by its name in the title. Null when it isn't clear which file that is.</summary>
    internal string? Shown(string title)
    {
        // Windows hides the ending of most files, and then the title of Paint has none either: "boat - Paint".
        string[] endings=["png","jpg","jpeg","bmp","gif","tif","tiff"];
        var name=Regex.Match(title,@"^\*?(?<n>.+?\.(?:png|jpe?g|bmp|gif|tiff?))\b",RegexOptions.IgnoreCase);
        if(!name.Success)name=Regex.Match(title,@"^\*?(?<n>[^\\/:*?""<>|]+?) (?:- |‎- |– )(?:Paint|Photos)$",RegexOptions.IgnoreCase);
        if(!name.Success || name.Groups["n"].Value is "Untitled")return null;
        string said=name.Groups["n"].Value;string[] names=endings.Any(e=>said.EndsWith("."+e,StringComparison.OrdinalIgnoreCase))?[said]:[..endings.Select(e=>said+"."+e)];
        var folders=known.Select(explorer.Place).OfType<string>().Where(Directory.Exists).ToList();
        folders.AddRange(folders.ToArray().SelectMany(f=>{try{return Directory.EnumerateDirectories(f,"*",new EnumerationOptions{IgnoreInaccessible=true}).Take(200).ToArray();}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return [];}}));
        var hits=folders.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(f=>names.Select(n=>Path.Combine(f,n))).Where(File.Exists).ToArray();
        return hits.Length==1?hits[0]:null;
    }
    internal DirectStep Picture(PlainStep s,string title)
    {
        if(Shown(title) is not {} file)return DirectStep.Say("I can’t tell which file that picture is. Open it from its folder, then ask again.");
        string ending=s.Format==""?Path.GetExtension(file).ToLowerInvariant():"."+s.Format,size="";
        if(ending is not (".png" or ".jpg" or ".jpeg" or ".bmp"))ending=".png";
        return Make(Free(Path.GetDirectoryName(file)!,s.Name!="" && !s.Name.Equals(Path.GetFileNameWithoutExtension(file),StringComparison.OrdinalIgnoreCase)?Good(s.Name,"Picture"):Path.GetFileNameWithoutExtension(file),ending),half=>{
            using var was=new Bitmap(file);
            // A phone stores a photo lying down and notes how to turn it.
            if(was.PropertyIdList.Contains(274) && was.GetPropertyItem(274)?.Value is [var way,..])was.RotateFlip(way switch{2=>RotateFlipType.RotateNoneFlipX,3=>RotateFlipType.Rotate180FlipNone,4=>RotateFlipType.Rotate180FlipX,5=>RotateFlipType.Rotate90FlipX,6=>RotateFlipType.Rotate90FlipNone,7=>RotateFlipType.Rotate270FlipX,8=>RotateFlipType.Rotate270FlipNone,_=>RotateFlipType.RotateNoneFlipNone});
            was.RotateFlip(s.Turn switch{90=>RotateFlipType.Rotate90FlipNone,180=>RotateFlipType.Rotate180FlipNone,270=>RotateFlipType.Rotate270FlipNone,_=>RotateFlipType.RotateNoneFlipNone});
            if(s.Mirror)was.RotateFlip(RotateFlipType.RotateNoneFlipX);
            int w=Math.Max(1,(int)Math.Round(was.Width*s.Percent/100.0)),h=Math.Max(1,(int)Math.Round(was.Height*s.Percent/100.0));
            if((long)w*h>200_000_000)throw new ArgumentException("too large");
            using var made=new Bitmap(w,h,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(made)){
                if(ending is ".jpg" or ".jpeg" or ".bmp")g.Clear(Color.White);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                using var edge=new ImageAttributes();edge.SetWrapMode(WrapMode.TileFlipXY); // No soft rim.
                g.DrawImage(was,new Rectangle(0,0,w,h),0,0,was.Width,was.Height,GraphicsUnit.Pixel,edge);
            }
            Write(made,half,ending);size=$"{w} by {h}";
        },file,"made",p=>$"I saved the changed picture as {ExplorerJobs.Show(p)} in {Place(p)}, {size}. {ExplorerJobs.Show(file)} is as it was.");
    }
    static void Write(Bitmap made,string path,string ending)
    {
        if(ending is not (".jpg" or ".jpeg")){made.Save(path,ending==".bmp"?ImageFormat.Bmp:ImageFormat.Png);return;}
        using var how=new EncoderParameters(1);how.Param[0]=new(System.Drawing.Imaging.Encoder.Quality,92L);
        made.Save(path,ImageCodecInfo.GetImageEncoders().First(c=>c.FormatID==ImageFormat.Jpeg.Guid),how);
    }
    internal DirectStep Sign(PlainStep s)
    {
        if(explorer.Place("pictures") is not {} folder || !Directory.Exists(folder))return DirectStep.Say("I can’t find your Pictures folder.");
        // Only a color that the person named.
        var named=Regex.Matches(s.Color+" "+goal,@"\b[a-z]+\b",RegexOptions.IgnoreCase).Select(m=>Color.FromName(m.Value)).FirstOrDefault(c=>c.IsKnownColor && !c.IsSystemColor && c.A==255);
        var ink=named.IsEmpty || named.A==0?Color.Black:named;
        var paper=ink.GetBrightness()>.62?Color.Black:Color.White;
        string words=char.ToUpper(s.Text[0])+s.Text[1..];
        return Make(Free(folder,Good(s.Name!=""?s.Name:words,"Sign"),".png"),half=>{
            const int w=2200,h=1700; // A sheet of paper, lying down.
            using var made=new Bitmap(w,h);made.SetResolution(200,200);
            using(var g=Graphics.FromImage(made)){
                g.Clear(paper);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.SmoothingMode=SmoothingMode.HighQuality;
                using var middle=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.None};
                float low=20,high=900;
                bool Fits(float size){
                    using var font=new Font("Arial",size,FontStyle.Bold,GraphicsUnit.Pixel);
                    var box=g.MeasureString(words,font,w-200,middle);
                    return box.Height<=h-200 && words.Split([' ','\n']).All(x=>g.MeasureString(x,font).Width<=w-200);
                }
                for(int i=0;i<14;i++){float mid=(low+high)/2;if(Fits(mid))low=mid;else high=mid;}
                using var type=new Font("Arial",low,FontStyle.Bold,GraphicsUnit.Pixel);using var brush=new SolidBrush(ink);
                g.DrawString(words,type,brush,new RectangleF(100,100,w-200,h-200),middle);
            }
            made.Save(half,ImageFormat.Png);
        },"","made",p=>$"I made the sign and saved it as {ExplorerJobs.Show(p)} in {Place(p)}.");
    }
}
