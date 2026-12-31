using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
internal static partial class SmallIcon{
    // Only a plain request to click one thing. Everything that changes something for good keeps its own way.
    internal static string Named(string goal){
        // What stands beside the words is asked for, not the words.
        if(Placed(goal) is {} place)return Desktop.Sensitive(place.What) || Desktop.LastingEffect(place.What)?"":place.What;
        string named=Desktop.DirectLabel(goal);
        if(named.Length is <2 or >60 || Lasting(named))return "";
        var said=Regex.Match(goal,@"(?i)\b(?:click|press|tap|hit|select|choose|pick)(?: on)?(?: the| that| this)? (.{2,70}?)(?: please| for me)?[.!?]*$");
        return said.Success && said.Groups[1].Value.Contains(named,StringComparison.OrdinalIgnoreCase)?said.Groups[1].Value:named;
    }
    static bool Lasting(string named)=>(Desktop.Sensitive(named) || Desktop.LastingEffect(named)) && !ByLook(named);
    internal static SeenControl[] Listed(SeenControls seen,string named)=>seen.Items.Where(c=>c.Kind!="Text" && c.Name.Trim().Length>0 && !WindowButtons.NotMeant(named,c.Name,c.WindowOwn)).ToArray();
    /// <summary>Which of these names is meant. Null when there are none or too many.</summary>
    internal static string? NamesQuestion(SeenControl[] list,string named){
        string names=string.Join("\n",list.Select((c,i)=>$"{i+1} {c.Kind} {c.Name.ReplaceLineEndings(" ")}"));
        return list.Length is >0 and <=400 && names.Length<=9000?Pick(names,named):null;
    }
    static readonly Size Part=new(320,180),Icon=new(32,32);
    // Steps that don't need each other run at the same time. A test switches it off to compare.
    internal static bool Together=true;
    // Words is the look for the same name in the text of the window. It goes first: the mouse rests nowhere before it has ended.
    internal static async Task<Proposal?> Find(Brain brain,IntPtr h,string goal,string picture,SeenControls seen,CancellationToken token,Task<Proposal?>? words=null){
        // "In the toolbar" says where. The icon is what comes before it.
        (goal,string bar)=BarRequest.InWindow(goal);
        string named=Named(goal);
        if(named=="")return null;
        try{
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);limit.CancelAfter(TimeSpan.FromSeconds(45));
            async Task Alone(){if(words!=null && await words.WaitAsync(limit.Token)!=null)throw new OperationCanceledException();}
            if(Placed(goal) is {} said)return Meant(said,h,Environment.TickCount64) is {} place?await Beside(brain,h,place,picture,limit.Token):
                new("stop",$"Which icon do you mean {said.Where} {said.Words}? Say what it shows, such as “the star {said.Where} {said.Words}”.",0,0);
            // Icons need a picture. Everything with a name is settled without one, in a fraction of the time.
            var list=Listed(seen,named);
            // One picture for every look, so they all show the same moment.
            string full="";
            Task<(List<Rectangle>,Size,string)> Copied()=>Task.Run(()=>{full=Operator.Capture(h,true);var sheet=Sheet(full);
                // Only the icons in that part of the window, when there are any.
                if(bar!="" && sheet.Icons.Where(i=>Thousandths(sheet.Window,i) is var (x,y) && BarRequest.Inside(bar,x,y)).ToList() is {Count:>0} there)sheet=Sheet(full,-1,there);
                Took.Note("sheet of icons made");return sheet;},limit.Token);
            var ahead=Together?Copied():null;_=ahead?.ContinueWith(t=>t.Exception,TaskScheduler.Default);
            if(NamesQuestion(list,named) is {} asked && int.TryParse(await AskOnce(brain,asked,null,PickGrammar,6,limit.Token,PickRules),out int n) && n<=list.Length)
                return new Proposal("click",list[n-1].Id.ToString(),0,0){View=seen.View,Seen=list[n-1].Name.Trim()};
            Took.Note("names compared");
            var sheet=await (ahead??Copied());
            var search=await Search(brain,h,goal,named,full,picture,limit.Token,sheet);
            Took.Note("icon found or not");
            if(search.Control!="")return new Proposal("click",search.Control,0,0);
            if(search.Best is not {} found){
                // The program may say itself what it is.
                await Alone();
                foreach(var one in search.Tried){
                    string hint=await Desktop.Hint(h,one.At.X,one.At.Y,limit.Token);
                    // With more words in it than the name, the person hears them and decides. What the picture showed counts too.
                    if(hint!="" && Related(named,hint))return new Proposal("click","",one.At.X,one.At.Y){Image=full,Seen=named,Calls=hint,
                        Sure=BarRequest.Inside(bar,one.At.X,one.At.Y) && Names(named,hint) && Harmless(named,hint) && !Risky(one.Shows) && (await Twins(brain,full,one.At,named,limit.Token)).Count==0};
                }
                // What it looks like is easily taken for what was asked, such as a monitor for a TV. That is worth one question.
                if(search.Tried.Where(t=>t.Maybe).Cast<Seen?>().FirstOrDefault() is {} like)return new Proposal("click","",like.At.X,like.At.Y){Image=full,Seen=named};
                // The model pointed at it and then called it something else, such as a ruler it took for a loaf of bread. When a second
                // check agrees with the first look, that is worth a question too. It is never pressed without one.
                if(search.First is {} first && await Agrees(brain,full,first,named,search.Twice,limit.Token)){
                    Took.Note("second check agreed");
                    return new Proposal("click","",first.At.X,first.At.Y){Image=full,Seen=named};
                }
                var near=search.Tried.FirstOrDefault(t=>t.Shows!="");
                return new("stop",near.Shows is {Length:>0} shows?Unsure(named,shows):$"I can’t see the {named} {(search.Tried.Count>0?"clearly ":"")}in this window.",0,0);
            }
            // The words around it are needed next. Reading them doesn't have to wait for the last look.
            if(Together)_=Task.Run(()=>Desktop.ReadAhead(full,found.At.X,found.At.Y,token),token).ContinueWith(t=>t.Exception,TaskScheduler.Default);
            // So does the arrow. It only shows where, and it stays away when the words in the window won.
            if(Together)_=Task.Run(async()=>{await Alone();Desktop.LeadPointer(h,found.At.X,found.At.Y,token);},token).ContinueWith(t=>t.Exception,TaskScheduler.Default);
            bool sure=Harmless(named,found.Shows) && BarRequest.Inside(bar,found.At.X,found.At.Y);
            // The same drawing elsewhere, such as on every row, or another icon that fits as well. Then the person decides.
            bool several=(await Twins(brain,full,found.At,named,limit.Token)).Count>0 || sure && await Another(brain,full,picture,search.Icons,found,named,limit.Token);
            await Alone();Took.Note("second one looked for");
            if(several)Remember(named,h,Environment.TickCount64);
            // The picture that was judged goes along, so that the click can tell when the spot has changed since.
            return new Proposal("click","",found.At.X,found.At.Y){Image=full,Seen=named,Sure=sure && !several,Several=several};
        }catch(Exception)when(!token.IsCancellationRequested){return null;}
    }
    readonly record struct Seen((int X,int Y) At,string Shows,bool Fits,bool Maybe);
    // Best is what was asked for, when it was found. Tried are the spots that didn't convince.
    // First is the first guess on the sheet when its name didn't fit, and Twice says that the look at the whole window led to it again.
    sealed record Searched(Seen? Best,List<Seen> Tried,List<Rectangle> Icons,string Control="",Seen? First=null,bool Twice=false);
    static async Task<bool> Agrees(Brain brain,string full,Seen first,string named,bool twice,CancellationToken token){
        // Seen as a trash can or a paper plane, it is not offered as something else. A quick yes would delete or send.
        if(first.Shows=="" || Costly(first.Shows) || Lasting(first.Shows) || Lasting(Bare(first.Shows)))return false;
        string icon=(await Task.Run(()=>Alone(full,first.At),token)).Picture;
        // On 78 wrong spots "yes" alone was wrong 15 times. With one more sign it was wrong 6 times, and it kept 27 of 41 right ones.
        if(await AskOnce(brain,IsIt(named),icon,YesNo,2,token)!="yes")return false;
        return twice || await AskOnce(brain,Better(named,first.Shows),icon,FirstOrSecond,2,token)=="1" ||
            await AskOnce(brain,Better(first.Shows,named),icon,FirstOrSecond,2,token)=="2";
    }
    static async Task<Searched> Search(Brain brain,IntPtr h,string goal,string named,string full,string shown,CancellationToken token,(List<Rectangle>,Size,string)? made=null){
        var tried=new List<Seen>();var no=new HashSet<int>();Seen? first=null;int guess=-1;bool twice=false;
        // All small icons side by side and enlarged. That is a much smaller picture than the window, and the model finds more in it.
        var (icons,window,sheet)=made??await Task.Run(()=>Sheet(full),token);
        // When the closer look says that it is something else, the sheet is shown once more without that icon. The right one
        // is often the next guess, and that is quicker than looking through the whole window.
        for(int turn=0;turn<2 && sheet!="";turn++){
            if(await Look(brain,sheet,named,token) is not {} on || Under(on,icons.Count) is not (>=0 and var number) || no.Contains(number))break;
            var at=Thousandths(window,icons[number]);
            if(goal!="" && await Task.Run(()=>Desktop.GroundPoint(h,at.X,at.Y,goal),token) is {Length:>0} id)return new(null,tried,icons,id);
            var (shows,fits,maybe,middle)=await Fits(brain,full,at,named,token);
            var seen=new Seen(middle,shows,fits,maybe);tried.Add(seen);
            if(fits)return new(seen,tried,icons);
            no.Add(number);
            if(turn==0){first=seen;guess=number;}
            // Something like it is worth a question, and with nothing else on the sheet there is no second guess.
            if(maybe || shows=="" || icons.Count<2)break;
            if(turn==0)sheet=(await Task.Run(()=>Sheet(full,number,icons),token)).Picture;
        }
        var (_,views)=await Task.Run(()=>Views(full,shown),token);
        foreach(var (part,picture) in views){
            if(await Look(brain,picture,named,token) is not {} far)continue;
            var at=SpotFinder.Whole(window,part,far);
            if(guess>=0 && Rectangle.Inflate(icons[guess],3,3).Contains(Middle(window,at)))twice=true;
            // The same icon again. It has already been named and wasn't it. Looking closer never changed that in the tests.
            if(Together && no.Any(n=>Rectangle.Inflate(icons[n],2,2).Contains(Middle(window,at))))continue;
            // A control under that spot that has the name after all needs no second look and no question.
            if(goal!="" && await Task.Run(()=>Desktop.GroundPoint(h,at.X,at.Y,goal),token) is {Length:>0} id)return new(null,tried,icons,id);
            // Neighbouring icons are easily mixed up in a picture of the whole window. Enlarged, they aren't.
            var (near,close,_)=await Task.Run(()=>Enlarge(full,at,Part,2),token);
            if(await Look(brain,close,named,token) is not {} closer)continue;
            var (shows,fits,maybe,middle)=await Fits(brain,full,Whole(window,near,closer),named,token);
            var here=new Seen(middle,shows,fits,maybe);
            if(fits)return new(here,tried,icons);
            if(!tried.Any(t=>!Apart(window,t.At,middle)))tried.Add(here);
        }
        return new(null,tried,icons,"",first,twice);
    }
    static async Task<bool> Another(Brain brain,string full,string shown,List<Rectangle> icons,Seen found,string named,CancellationToken token){
        var window=await Task.Run(()=>{using var bytes=new MemoryStream(Convert.FromBase64String(full));using var all=new Bitmap(bytes);return all.Size;},token);
        int number=icons.FindIndex(i=>Rectangle.Inflate(i,2,2).Contains(Middle(window,found.At)));
        (int X,int Y) other;
        // Nothing else is on the sheet, so there is no second one to look for.
        if(Together && number==0 && icons.Count==1)return false;
        if(number>=0){
            var (_,_,sheet)=await Task.Run(()=>Sheet(full,number,icons),token);
            if(await Look(brain,sheet,named,token) is not {} on || Under(on,icons.Count) is var next && (next<0 || next==number))return false;
            other=Thousandths(window,icons[next]);
        }else{
            // Not on the sheet: the same picture of the window with that one painted over.
            var (_,views)=await Task.Run(()=>Views(full,shown),token);
            var (part,picture)=views.First(v=>v.Item1.Contains(Middle(window,found.At)));
            if(await Look(brain,await Task.Run(()=>Without(full,part,picture,found.At),token),named,token) is not {} far)return false;
            other=SpotFinder.Whole(window,part,far);
        }
        return Apart(window,found.At,other) && (await Fits(brain,full,other,named,token)).Fits;
    }
    static (List<Rectangle> Icons,Size Window,string Picture) Sheet(string full,int without=-1,List<Rectangle>? known=null){
        using var bytes=new MemoryStream(Convert.FromBase64String(full));using var all=new Bitmap(bytes);
        var icons=known ?? Icons(Points(all));
        if(icons.Count==0)return (icons,all.Size,"");
        var size=SheetSize(icons.Count);
        using var sheet=new Bitmap(size.Width,size.Height,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(sheet)){
            g.Clear(Color.Gray);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
            for(int i=0;i<icons.Count;i++)if(i!=without)g.DrawImage(all,OnSheet(i,icons[i]),Rectangle.Inflate(icons[i],2,2),GraphicsUnit.Pixel);
        }
        using var stream=new MemoryStream();sheet.Save(stream,ImageFormat.Jpeg);
        return (icons,all.Size,Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length)));
    }
    static bool Harmless(string named,string shows)=>
        !Costly(named) && !Desktop.Sensitive(named) && !Risky(shows) && SameDetail(named,shows);
    static bool Risky(string shows)=>Costly(shows) || Desktop.LastingEffect(shows) || Desktop.LastingEffect(Bare(shows));
    // Other places with the same drawing. One that is only nearly the same counts when the model gives it the name too.
    static async Task<List<Rectangle>> Twins(Brain brain,string full,(int X,int Y) at,string named,CancellationToken token,Rectangle within=default){
        var (all,window)=await Task.Run(()=>{
            using var bytes=new MemoryStream(Convert.FromBase64String(full));using var picture=new Bitmap(bytes);
            var p=Points(picture);
            var found=Copies(p,Drawn(p,new((int)((p.Width-1)*at.X/1000d),(int)((p.Height-1)*at.Y/1000d))));
            return (within.IsEmpty?found:found.Where(f=>within.Contains(f.Box)).ToList(),picture.Size);
        },token);
        var same=all.Where(f=>f.Same>=Alike).Select(f=>f.Box).ToList();
        if(same.Count==0 || !within.IsEmpty)foreach(var (box,_) in all.Where(f=>f.Same<Alike).Take(3)){
            if(!(await Fits(brain,full,Thousandths(window,box),named,token)).Fits)continue;
            same.Add(box);if(within.IsEmpty)break;
        }
        return same;
    }
    static Point Middle(Size window,(int X,int Y) at)=>new((int)((window.Width-1)*at.X/1000d),(int)((window.Height-1)*at.Y/1000d));
    static Rectangle Small(Size window,(int X,int Y) at){var p=Middle(window,at);return new(p.X-8,p.Y-8,16,16);}
    static (int X,int Y) Thousandths(Size window,Rectangle box)=>
        ((int)Math.Round((box.X+box.Width/2d)*1000/Math.Max(1,window.Width-1)),(int)Math.Round((box.Y+box.Height/2d)*1000/Math.Max(1,window.Height-1)));
    internal static Pixels Points(Bitmap picture){
        var data=picture.LockBits(new(Point.Empty,picture.Size),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try{
            var points=new byte[picture.Width*picture.Height*3];
            for(int y=0;y<picture.Height;y++)System.Runtime.InteropServices.Marshal.Copy(data.Scan0+y*data.Stride,points,y*picture.Width*3,picture.Width*3);
            return new(points,picture.Width,picture.Height);
        }finally{picture.UnlockBits(data);}
    }
    // The person said what it stands beside. The words are read, and only the strip beside them is looked at.
    static async Task<Proposal?> Beside(Brain brain,IntPtr h,Place place,string shown,CancellationToken token){
        string full=await Task.Run(()=>Operator.Capture(h,true),token);
        var words=new List<DetailReader.Word>();Size window;
        using(var bytes=new MemoryStream(Convert.FromBase64String(full)))using(var picture=new Bitmap(bytes)){
            window=picture.Size;await DetailReader.Read(picture,"",token,false,words);
        }
        var anchors=Anchors(words.Select(w=>(w.Text,w.Bounds)).ToArray(),place.Words);
        if(anchors.Count!=1)return new("stop",anchors.Count==0?$"I can’t see “{place.Words}” in this window.":$"I see “{place.Words}” in more than one place. Point at the one you want and say “click this”.",0,0);
        var strip=Strip(window,anchors[0],place.Where);
        var none=new Proposal("stop",$"I can’t find the {place} for sure, so I didn’t click.",0,0);
        if(strip.Width<12 || strip.Height<12)return none;
        // One that looks like it is found best in the whole window. Its copies are compared point by point, and only those in the strip count.
        string shows="";var boxes=new List<Rectangle>();
        if((await Search(brain,h,"",place.What,full,shown,token)) is {Best:{} best}){
            shows=best.Shows;
            if(strip.Contains(Middle(window,best.At)))boxes.Add(Small(window,best.At));
            boxes.AddRange(await Twins(brain,full,best.At,place.What,token,strip));
        }
        // Otherwise the strip alone, enlarged.
        if(boxes.Count==0){
            if(await Look(brain,await Task.Run(()=>Enlarge(full,strip),token),place.What,token) is not {} seen)return none;
            (shows,bool fits,_,var middle)=await Fits(brain,full,Whole(window,strip,seen),place.What,token);
            if(!fits || !strip.Contains(Middle(window,middle)))return none;
            boxes.Add(Small(window,middle));
            boxes.AddRange(await Twins(brain,full,middle,place.What,token,strip));
        }
        var (box,clear)=Nearest(anchors[0],boxes);
        var at=Thousandths(window,box);
        return new Proposal("click","",at.X,at.Y){Image=full,Seen=place.ToString(),Sure=clear && Harmless(place.What,shows),Several=!clear};
    }
    static string Enlarge(string picture,Rectangle part){
        using var bytes=new MemoryStream(Convert.FromBase64String(picture));using var all=new Bitmap(bytes);
        return Enlarge(all,part,Math.Clamp(1280/part.Width,1,3));
    }
    static string Enlarge(Bitmap all,Rectangle part,int times){
        using var big=new Bitmap(part.Width*times,part.Height*times,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(big)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(all,new Rectangle(Point.Empty,big.Size),part,GraphicsUnit.Pixel);
        }
        using var stream=new MemoryStream();big.Save(stream,ImageFormat.Jpeg);
        return Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length));
    }
    // Where in this picture is it? From 0 to 1000 both ways, or nothing when it isn't there.
    internal static async Task<(int X,int Y)?> Look(Brain brain,string picture,string named,CancellationToken token)=>
        Read(await AskOnce(brain,Ask(named),picture,Grammar,40,token));
    // The icon alone is named without saying what was asked for. Only then are the two names compared.
    // The model points a few pixels off now and then, so the middle of what is drawn there counts.
    static async Task<(string Shows,bool Fits,bool Maybe,(int X,int Y) At)> Fits(Brain brain,string full,(int X,int Y) at,string named,CancellationToken token){
        var (icon,middle)=await Task.Run(()=>Alone(full,at),token);
        string shows=(await AskOnce(brain,Shows,icon,"",12,token)).Trim();
        // The words decide. In the tests they were wrong 1 time in 25, and the model's own yes 2 times in 9. So that yes is only good for a question.
        bool fits=Related(named,shows);
        return (shows,fits,!fits && shows.Length>0 && (Resembles(named,shows) || SameDetail(named,shows) && await AskOnce(brain,Same(shows,named),null,YesNo,2,token)=="yes"),middle);
    }
    static (string Picture,(int X,int Y) At) Alone(string full,(int X,int Y) at){
        using var bytes=new MemoryStream(Convert.FromBase64String(full));using var all=new Bitmap(bytes);
        var box=Drawn(Points(all),new((int)((all.Width-1)*at.X/1000d),(int)((all.Height-1)*at.Y/1000d)));
        if(!box.IsEmpty)at=Thousandths(all.Size,box);
        int side=box.IsEmpty?Icon.Width:Math.Max(24,Math.Max(box.Width,box.Height)+8);
        return (Enlarge(all,Around(all.Size,at,new(side,side)),256/side),at);
    }
    // A window up to one picture wide is shown whole, as captured for the planner. A wider one is shown in parts at full size.
    static (Size Window,(Rectangle Part,string Picture)[]) Views(string full,string picture){
        using var bytes=new MemoryStream(Convert.FromBase64String(full));using var all=new Bitmap(bytes);
        var parts=SpotFinder.Parts(all.Width,all.Height);
        return (all.Size,parts.Length<2?[(new(Point.Empty,all.Size),picture)]:parts.Select(p=>(p,SpotFinder.Cut(all,p))).ToArray());
    }
    static bool Apart(Size window,(int X,int Y) a,(int X,int Y) b)=>
        Math.Max(Math.Abs(a.X-b.X)*window.Width,Math.Abs(a.Y-b.Y)*window.Height)>Icon.Width*1000*3/4;
    static string Without(string full,Rectangle part,string shown,(int X,int Y) at){
        using var whole=new MemoryStream(Convert.FromBase64String(full));using var window=new Bitmap(whole);
        using var bytes=new MemoryStream(Convert.FromBase64String(shown));using var all=new Bitmap(bytes);
        var hide=Around(window.Size,at,Icon);
        var colour=window.GetPixel(hide.X,hide.Y);
        // The shown picture can be smaller than the part it shows.
        double sx=(double)all.Width/part.Width,sy=(double)all.Height/part.Height;
        using(var g=Graphics.FromImage(all))
        using(var brush=new SolidBrush(colour))g.FillRectangle(brush,(float)((hide.X-part.X)*sx),(float)((hide.Y-part.Y)*sy),(float)(hide.Width*sx),(float)(hide.Height*sy));
        using var stream=new MemoryStream();all.Save(stream,ImageFormat.Jpeg);
        return Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length));
    }
    static (Rectangle Part,string Picture,Size Window) Enlarge(string picture,(int X,int Y) at,Size around,int times){
        using var bytes=new MemoryStream(Convert.FromBase64String(picture));using var all=new Bitmap(bytes);
        var part=Around(all.Size,at,around);
        return (part,Enlarge(all,part,times),all.Size);
    }
}
