using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// "Take a picture of this window and save it on the desktop", and "copy it" or "put it into the mail" right after it. Every
/// picture of the screen that is saved goes through here: private windows and password boxes give a clear no, no file is
/// replaced, and "undo that" takes a saved one away again. Nothing is ever sent.
/// </summary>
public partial class Popup
{
    // Only in memory, and only where the file is. Turns: how many requests came after it.
    sealed record TakenPicture(string Path,SystemJob Job,IntPtr From,long At);
    TakenPicture? taken;int takenTurns;
    const string TookNothing=" I took nothing.";

    async Task<string> PictureJob(SystemJob job,IntPtr target,CancellationToken token)
    {
        var keep=job.Keep??new(job.What=="copy");
        // The folder first. A picture that can't go where it was wanted isn't taken.
        if(await Task.Run(()=>Desktop.PictureFolder(keep.Folder),token) is not {} folder)return NoFolder(keep.Folder)+TookNothing;
        // Titles come from other programs.
        windowsPrivate=true;
        Point? mouse=Desktop.CursorAt(out var at)?at:null;
        switch(job.Action){
            case "area":return await PartPicture(job,keep,folder,target,token);
            case "screen":
                bool all=job.What=="all";
                return await PictureSaved(job,keep,folder,0,all?"all your screens":job.What.StartsWith("on ",StringComparison.Ordinal)?"that screen":"the screen",
                    await Snap(true,target,()=>Desktop.ScreenPicture(all?"":job.What,target,all,token),()=>Desktop.ScreenArea(all?"":job.What,target,all),token));
            case "named":
                var cards=await Task.Run(Desktop.WindowCards,token).WaitAsync(TimeSpan.FromSeconds(4),token);
                var found=WindowChoice.Find(job.What,cards,null,target).Cards;
                if(found.Length==0)return $"I don’t see “{AttachWords.Place(job.What)}” among the open windows."+TookNothing;
                return found.Length==1?await WindowPicture(found[0],"",next:token):AskWindow(found,(card,next)=>WindowPicture(card,"",next));
            default:
                if(target==0 || await Task.Run(()=>Desktop.WindowCardOf(target),token) is not {} front)return "Click the window you mean first, then ask again.";
                return await WindowPicture(front,job.Action=="part"?job.What:"",token);
        }
        async Task<string> WindowPicture(WindowCard card,string part,CancellationToken next)
        {
            windowsPrivate=true;
            if(card.Minimized)return card.App+" is minimized. Open the window, then ask again."+TookNothing;
            string title=AttachWords.Place(card.Title),what=title==""?card.App:"“"+title+"”";
            return await PictureSaved(job,keep,folder,card.Handle,part==""?what:$"the {part} in {what}",await Snap(false,card.Handle,()=>Desktop.WindowPicture(card.Handle,part,mouse,next),null,next),part);
        }
    }
    static string NoFolder(string folder)=>$"I don’t see one folder called “{folder.TrimStart('/')}” on your desktop or in Documents, Downloads or Pictures.";

    // Looks at what is in the picture before it is taken, and again when a window changed meanwhile.
    async Task<(ShotMedia? Media,string No)> Snap(bool screen,IntPtr window,Func<ShotMedia> take,Func<Rectangle>? area,CancellationToken token)
    {
        Task<WindowCard[]> Seen()=>Task.Run(()=>area==null?Desktop.WindowCardOf(window) is {} one?new[]{one}:[]:PictureWords.In(area(),Desktop.SeenWindows()),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        State(2,"Taking a picture");
        using var view=await ClearView.Begin(this,window,token);
        var before=await Seen();
        if(await Refused(before,screen,token) is {} no)return (null,no);
        await TaskCheckpoint(token);
        var media=await Task.Run(take,token).WaitAsync(TimeSpan.FromSeconds(12),token);
        try{
            var changed=(await Seen()).Where(c=>!before.Any(b=>b.Unchanged(c))).ToArray();
            if(await Refused(changed,screen,token) is {} late){media.Dispose();return (null,late);}
            return (media,"");
        }catch{media.Dispose();throw;}
    }
    static async Task<string?> Refused(WindowCard[] cards,bool screen,CancellationToken token)
    {
        foreach(var card in cards)
            if(PictureWords.No(await Desktop.HiddenIn(card,screen,token),card.App,screen) is {} no)return no;
        return null;
    }
    // What each window that can be seen somewhere hides. One that went away or shows something else by now gives no clear answer.
    static async Task<Dictionary<WindowCard,PictureWords.Hide>> AllHidden(PictureWords.Seen[] seen,CancellationToken token)
    {
        var all=new Dictionary<WindowCard,PictureWords.Hide>();
        foreach(var card in PictureWords.In(Desktop.ScreenArea("",0,true),seen)){
            var hides=await Desktop.HiddenIn(card,true,token);
            all[card]=hides==PictureWords.Hide.None && !await Task.Run(()=>Desktop.WindowCardOf(card.Handle) is {} still && (still==card || still.Unchanged(card)),token)?PictureWords.Hide.Late:hides;
        }
        return all;
    }
    async Task<string> PartPicture(SystemJob job,ShotKeep keep,string folder,IntPtr target,CancellationToken token)
    {
        var seen=await Task.Run(Desktop.SeenWindows,token).WaitAsync(TimeSpan.FromSeconds(4),token);
        var (screens,place)=await Uncovered(target,token,()=>Desktop.AllScreens(token));
        using(screens){
            // Asked now and not after the drag: what is in the picture may close or change while the person drags.
            var answers=await AllHidden(seen,token);
            Caption("Drag over the part you want.");
            if(await AreaPick.Pick(screens,place,token) is not {} part)return "Okay. I didn’t take a picture.";
            var there=part;there.Offset(place.Location);
            State(2,"Taking a picture");
            if(PictureWords.In(there,seen).Select(c=>PictureWords.No(answers[c],c.App,true)).FirstOrDefault(n=>n!=null) is {} no)return no;
            // It was always copied as well, because that is what a part is mostly wanted for.
            return await PictureSaved(job,keep with{Copy=keep.Copy || keep is {Folder:"",Name:""}},folder,0,"that part",(await Task.Run(()=>Desktop.CutPart(screens,part),token),""));
        }
    }
    async Task<string> PictureSaved(SystemJob job,ShotKeep keep,string folder,IntPtr from,string what,(ShotMedia? Media,string No) shot,string part="")
    {
        if(shot.Media is not {} media)return shot.No;
        string path;bool whole=media.Whole;
        using(media)path=await Task.Run(()=>Desktop.KeepShot(media,folder,keep.Name));
        Saved(path);taken=new(path,job,from,Now);takenTurns=0;
        if(part!="" && whole)what=what[(what.IndexOf(" in ",StringComparison.Ordinal)+4)..];
        string answer=keep.Copy?CopyPicture(path)?$"I copied a picture of {what}. It’s also {PlaceOf(path,keep.Name)}.":$"I took a picture of {what}. It’s {PlaceOf(path,keep.Name)}, but the clipboard didn’t take it.":
            $"I took a picture of {what}. It’s {PlaceOf(path,keep.Name)}.";
        return answer+(part!="" && whole?$" I couldn’t tell which part is the {part}, so it’s the whole window.":"");
    }
    static void Saved(string path)=>UndoLog.Add(new("copy","saved the picture “"+Path.GetFileName(path)+"”",null,path,After:UndoLog.Stamp(path)));
    // "On your desktop as “April bill.png”". A name is only said when the person gave one.
    static string PlaceOf(string path,string asked)
    {
        string where=Desktop.PicturePlace(Path.GetDirectoryName(path)!);
        if(asked=="")return where;
        string name=Path.GetFileName(path);
        return where+$" as “{name}”"+(Path.GetFileNameWithoutExtension(name)==PictureWords.FileName(asked)?"":", because that name was taken");
    }

    // ---- Right after it ----
    // Null means the words belong to another route.
    async Task<string?> AfterPicture(string q,IntPtr target,CancellationToken token)
    {
        if(taken is not {} last || PictureWords.After(Actions.CommandText(q)) is not {Length:>0} asked)return null;
        if(!PictureWords.Fresh(asked[0].By,takenTurns,TimeSpan.FromMilliseconds(Now-last.At)))return null;
        bool again=asked[0].Kind==ShotNext.Do.Again;
        if(!again && !await Task.Run(()=>File.Exists(last.Path),token)){
            // Taken away with "undo that", or by the person. "It" is something else then.
            if(asked[0].By==ShotNext.Said.It)return null;
            return "That picture isn’t there any more.";
        }
        if(asked.All(a=>a.Kind==ShotNext.Do.Where))return $"The picture is {Desktop.PicturePlace(Path.GetDirectoryName(last.Path)!)}, as “{Path.GetFileName(last.Path)}”.";
        if(Navigate.IsChecked!=true)await Review(q,again?"Take another picture?":"Do this with the picture I took?","Continue",token);
        await TaskCheckpoint(token);RequireReadyToDispatch();
        if(again)return await PictureJob(last.Job.Action=="named"?last.Job with{Action="window"}:last.Job,last.From!=0?last.From:target,token);
        var said=new List<string>();
        foreach(var next in asked){
            var (done,answer)=await PictureNext(next,target,token);
            said.Add(answer);
            if(!done)break;
        }
        return string.Join(" ",said);
    }
    async Task<(bool Done,string Said)> PictureNext(ShotNext next,IntPtr target,CancellationToken token)
    {
        string path=taken!.Path,now;
        void Keep(string at){taken=taken! with{Path=at,At=Now};takenTurns=0;}
        switch(next.Kind){
            case ShotNext.Do.Copy:
                bool copied=CopyPicture(path);Keep(path);
                return (copied,copied?"I copied the picture.":"The clipboard didn’t take the picture. Another program is using it.");
            case ShotNext.Do.Save:
                if(await Task.Run(()=>Desktop.PictureFolder(next.Folder),token) is not {} folder)return (false,NoFolder(next.Folder)+" I saved nothing there.");
                if(next.Name=="" && string.Equals(Path.GetDirectoryName(path),folder,StringComparison.OrdinalIgnoreCase)){Keep(path);return (true,$"The picture is already {PlaceOf(path,"")}.");}
                now=await Task.Run(()=>Desktop.CopyPictureTo(path,folder,next.Name),token);
                Saved(now);Keep(now);
                return (true,$"I saved the picture {PlaceOf(now,next.Name)}.");
            case ShotNext.Do.Name:
                now=await Task.Run(()=>Desktop.NamePicture(path,next.Name),token);
                UndoLog.Add(new("move",$"renamed the picture to “{Path.GetFileName(now)}”",path,now,After:UndoLog.Stamp(now)));Keep(now);
                return (true,$"I named the picture “{Path.GetFileName(now)}”.");
            default:return (false,await AttachPicture(next,path,target,token));
        }
    }
    async Task<string> AttachPicture(ShotNext next,string path,IntPtr target,CancellationToken token)
    {
        windowsPrivate=true;
        var cards=await Task.Run(Desktop.WindowCards,token).WaitAsync(TimeSpan.FromSeconds(4),token);
        var to=ShotWindows.Goal(next.Into,cards,target);
        if(to.Length==0)return "I don’t see the window it belongs in. Open it, then ask again. The picture is still there.";
        return to.Length==1?await Offer(to[0],token):AskWindow(to,Offer);
        // The same question as for every other file. Only a yes attaches it, and nothing is sent.
        async Task<string> Offer(WindowCard card,CancellationToken ct)
        {
            windowsPrivate=true;
            var into=await Task.Run(()=>Desktop.PlaceOf(card.Handle),ct).WaitAsync(TimeSpan.FromSeconds(4),ct);
            var file=await Task.Run(()=>new FileInfo(path),ct);
            var kind=new FileRequest(false,"picture",[],"",null,null,"",false,"",true);
            var list=new FileList(kind,new([new FoundFile(path,file.CreationTime,file.LastWriteTime)],"",true),0,false);
            Ask(new(null,0,null,false,Attach:new(list,new(kind,"",next.Send),into)),90);
            return $"Should I attach the picture to “{AttachWords.Place(into.Title)}”? I won’t send it.";
        }
    }
}

public static partial class Desktop
{
    static readonly BoundedReader pictureBoxes=new();
    /// <summary>Whether this window may be in a picture that is saved. No clear answer is a no.</summary>
    internal static async Task<PictureWords.Hide> HiddenIn(WindowCard card,bool screen,CancellationToken token)
    {
        if(SecretWords.Vault(card.Process,card.Title))return PictureWords.Hide.Vault;
        // Windows itself leaves such a window out of a picture of the whole screen.
        if(card.Hidden)return screen?PictureWords.Hide.None:PictureWords.Hide.Covered;
        switch(await SourceEyes.Private(card,token)){
            case PrivateWindow.Answer.Private:return PictureWords.Hide.Private;
            case PrivateWindow.Answer.Unsure:return PictureWords.Hide.Unsure;
        }
        // A program that runs as administrator doesn't tell what is in it. The person asked for this picture, and it stays on this PC.
        if(!card.Readable)return PictureWords.Hide.None;
        return await pictureBoxes.TryRead(stop=>ShowsPassword(card.Handle,stop)?"yes":"no",TimeSpan.FromMilliseconds(2500),token) switch{
            "yes"=>PictureWords.Hide.Password,"no"=>PictureWords.Hide.None,_=>PictureWords.Hide.Late};
    }
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int PictureStyle(IntPtr h,int index);
    /// <summary>The windows on the screens, the front one first. Covers: nothing behind it can be seen through it.</summary>
    internal static PictureWords.Seen[] SeenWindows()
    {
        var all=new List<IntPtr>();
        EnumWindows((h,_)=>{if(Candidate(h) && !IsIconic(h))all.Add(h);return all.Count<400;},IntPtr.Zero);
        // Layered windows can be see-through, such as the overlays of games. What is behind them counts as seen.
        return all.Select(h=>{
            try{return Shown(h,(PictureStyle(h,-20)&0x80020)==0);}
            catch(InvalidOperationException){return default;} // It closed.
        }).ToArray();
    }
    // A window without a title is asked like any other. Only one that is see-through and has no title is an overlay.
    static PictureWords.Seen Shown(IntPtr h,bool covers)=>new(covers || Name(h).Length>0?WindowCardOf(h):null,DrawnArea(h),covers);
    internal static Rectangle ScreenArea(string words,IntPtr h,bool all)
    {
        var layout=Monitors();
        return all?layout.Select(m=>m.Bounds).Aggregate(Rectangle.Union):
            (SelectMonitor(words,layout,null)??(h!=0 && Viewable(h)?Dominant(layout,Bounds(h)):null)??layout.First(m=>m.Primary)).Bounds;
    }
    internal static ShotMedia ScreenPicture(string words,IntPtr h,bool all,CancellationToken ct)
    {
        var layout=Monitors();var picture=Copied(ScreenArea(words,h,all),ct);
        if(layout.SequenceEqual(Monitors()))return Media(picture,true);
        picture.Dispose();throw Error("Displays changed. Ask again.");
    }
    static Bitmap Copied(Rectangle area,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        HiddenCover.Settle();
        var picture=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb);
        try{using var g=Graphics.FromImage(picture);g.CopyFromScreen(area.Location,Point.Empty,area.Size);return picture;}
        catch{picture.Dispose();throw;}
    }
    static ShotMedia Media(Bitmap picture,bool whole)
    {
        try{using var stream=new MemoryStream();picture.Save(stream,ImageFormat.Png);return new(stream.ToArray(),".png",picture,whole);}
        catch{picture.Dispose();throw;}
    }
    internal static ShotMedia CutPart(Bitmap screens,Rectangle part)=>Media(screens.Clone(part,PixelFormat.Format24bppRgb),false);
    /// <summary>As it is on the screen while nothing is in front of it, and the window's own picture otherwise. Never with another window in it.</summary>
    internal static ShotMedia WindowPicture(IntPtr h,string part,Point? mouse,CancellationToken ct)
    {
        var area=DrawnArea(h);
        if(part=="" && GetForegroundWindow()==h && Operator.Uncovered(h,area) && System.Windows.Forms.SystemInformation.VirtualScreen.Contains(area)){
            var picture=Copied(area,ct);
            // Something may have come in front during the copy.
            if(Operator.Uncovered(h,area) && DrawnArea(h)==area)return Media(picture,true);
            picture.Dispose();
        }
        return TakePicture(h,part,mouse,ct);
    }

    static (string Key,string Path,string Said)[] PicturePlaces()=>[
        ("desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"on your desktop"),
        ("documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"in Documents"),
        ("downloads",PcFiles.Downloads(),"in Downloads"),
        ("pictures",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"in Pictures")];
    /// <summary>"" is GODVIEW's own folder. "/school" is the one folder with that name in the usual places. Null: there is none, or more than one.</summary>
    internal static string? PictureFolder(string wanted)
    {
        if(wanted=="")return Path.GetDirectoryName(PictureFile("Screenshot"));
        var places=PicturePlaces();
        if(wanted[0]!='/')return places.FirstOrDefault(p=>p.Key==wanted).Path is {Length:>0} known && Directory.Exists(known)?known:null;
        string name=FileRequest.Fold(wanted[1..]);
        var found=places.Where(p=>p.Path!="" && Directory.Exists(p.Path)).SelectMany(p=>new DirectoryInfo(p.Path).EnumerateDirectories("*",new EnumerationOptions{IgnoreInaccessible=true}))
            .Where(d=>FileRequest.Fold(d.Name)==name).Select(d=>d.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        return found.Length==1?found[0]:null;
    }
    internal static string PicturePlace(string folder)
    {
        bool Same(string a)=>string.Equals(a.TrimEnd('\\','/'),folder.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase);
        if(PicturePlaces().FirstOrDefault(p=>p.Path!="" && Same(p.Path)).Said is {} said)return said;
        return Same(Path.GetDirectoryName(PictureFile("Screenshot"))!)?$"in Pictures, in the {Edition.Pictures} folder":$"in the folder “{Path.GetFileName(folder.TrimEnd('\\','/'))}”";
    }
    // Tries one free name after the other. Make has to fail when a file is there, so that nothing is ever replaced.
    static string MakeFree(string folder,string name,string ending,Action<string> make)
    {
        foreach(string free in PictureWords.Free(name)){
            string path=Path.Combine(folder,free+ending);
            if(File.Exists(path) || Directory.Exists(path))continue;
            try{make(path);return path;}
            catch(IOException) when(File.Exists(path)){} // It appeared at this moment.
        }
        throw Error("I couldn’t find a free name for the picture.");
    }
    internal static string CopyPictureTo(string path,string folder,string name)=>
        MakeFree(folder,PictureWords.FileName(name) is {Length:>0} said?said:Path.GetFileNameWithoutExtension(path),Path.GetExtension(path),to=>File.Copy(path,to,false));
    internal static string NamePicture(string path,string name)
    {
        string said=PictureWords.FileName(name);
        if(said=="")throw Error("Windows doesn’t allow that name.");
        return string.Equals(said,Path.GetFileNameWithoutExtension(path),StringComparison.Ordinal)?path:
            MakeFree(Path.GetDirectoryName(path)!,said,Path.GetExtension(path),to=>File.Move(path,to,false));
    }
}
