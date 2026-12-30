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
internal static partial class Spot{
    // Only a plain request to click one thing. Everything that changes something for good keeps its own way.
    internal static string Named(string goal){
        // What stands beside the words is asked for, not the words.
        if(Placed(goal) is {} place)return Desktop.Sensitive(place.What) || Desktop.LastingEffect(place.What)?"":place.What;
        string named=Desktop.DirectLabel(goal);
        if(named.Length is <2 or >60 || Desktop.Sensitive(named) || Desktop.LastingEffect(named))return "";
        var said=Regex.Match(goal,@"(?i)\b(?:click|press|tap|hit|select|choose|pick)(?: on)?(?: the| that| this)? (.{2,70}?)(?: please| for me)?[.!?]*$");
        return said.Success && said.Groups[1].Value.Contains(named,StringComparison.OrdinalIgnoreCase)?said.Groups[1].Value:named;
    }
    static readonly Size Part=new(320,180),Icon=new(32,32);
    internal static async Task<Proposal?> Find(Brain brain,IntPtr h,string goal,string picture,SeenControls seen,CancellationToken token){
        string named=Named(goal);
        if(named=="" || brain.Online!=null)return null;
        try{
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);limit.CancelAfter(TimeSpan.FromSeconds(45));
            if(Placed(goal) is {} said)return Meant(said,h,Environment.TickCount64) is {} place?await Beside(brain,h,place,picture,limit.Token):
                new("stop",$"Which icon do you mean {said.Where} {said.Words}? Say what it shows, such as “the star {said.Where} {said.Words}”.",0,0);
            // Icons need a picture. Everything with a name is settled without one, in a fraction of the time.
            var list=seen.Items.Where(c=>c.Kind!="Text" && c.Name.Trim().Length>0).ToArray();
            string names=string.Join("\n",list.Select((c,i)=>$"{i+1} {c.Kind} {c.Name.ReplaceLineEndings(" ")}"));
            if(list.Length is >0 and <=400 && names.Length<=9000 && int.TryParse(await brain.Short(Pick(names,named),null,PickGrammar,6,limit.Token,PickRules),out int n) && n<=list.Length)
                return new Proposal("click",list[n-1].Id.ToString(),0,0){View=seen.View,Seen=list[n-1].Name.Trim()};
            // One picture for every look, so they all show the same moment.
            string full=await Task.Run(()=>Operator.Capture(h,true),limit.Token);
            var (size,views)=await Task.Run(()=>Views(full,picture),limit.Token);
            (int X,int Y)? found=null;string unsure="";bool seenAny=false,sure=false,several=false;
            foreach(var (part,shown) in views){
                if(await Look(brain,shown,named,limit.Token) is not {} at)continue;
                seenAny=true;at=SpotFinder.Whole(size,part,at);
                // Another place that fits as well, such as a star on every row: then the person decides.
                if(found is {} one){
                    if(Apart(size,one,at) && (await Fits(brain,full,at,named,limit.Token)).Fits){several=true;sure=false;}
                    if(!sure)break;
                    continue;
                }
                // A control under that spot that has the name after all needs no second look and no question.
                if(await Task.Run(()=>Desktop.GroundPoint(h,at.X,at.Y,goal),limit.Token) is {Length:>0} id)return new Proposal("click",id,0,0);
                // Neighbouring icons are easily mixed up in a picture of the whole window. Enlarged, they aren't.
                var (near,close,_)=await Task.Run(()=>Enlarge(full,at,Part,2),limit.Token);
                if(await Look(brain,close,named,limit.Token) is not {} closer)continue;
                at=Whole(size,near,closer);
                // Where the two names didn't fit, the spot was wrong 35 of 40 times in the tests. A question about it would only waste a moment.
                var (shows,fits,middle)=await Fits(brain,full,at,named,limit.Token);
                if(!fits){if(unsure=="")unsure=Unsure(named,shows);continue;}
                found=at=middle;sure=Harmless(named,shows);
                // The same drawing elsewhere, such as on every row.
                if(await Twins(brain,full,at,named,limit.Token) is {Count:>0}){several=true;sure=false;}
                if(!sure)break;
                // The same picture with that one painted over.
                if(await Look(brain,await Task.Run(()=>Without(full,part,shown,at),limit.Token),named,limit.Token) is {} other){
                    other=SpotFinder.Whole(size,part,other);
                    if(Apart(size,at,other) && (await Fits(brain,full,other,named,limit.Token)).Fits){several=true;sure=false;break;}
                }
            }
            // The picture that was judged goes along, so that the click can tell when the spot has changed since.
            if(several)Remember(named,h,Environment.TickCount64);
            if(found is {} spot)return new Proposal("click","",spot.X,spot.Y){Image=full,Seen=named,Sure=sure,Several=several};
            return new("stop",unsure!=""?unsure:$"I can’t see the {named} {(seenAny?"clearly ":"")}in this window.",0,0);
        }catch(Exception)when(!token.IsCancellationRequested){return null;}
    }
    static bool Harmless(string named,string shows)=>
        !Costly(named) && !Costly(shows) && !Desktop.LastingEffect(shows) && !Desktop.LastingEffect(Bare(shows)) && SameDetail(named,shows);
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
    static Pixels Points(Bitmap picture){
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
        var (_,views)=await Task.Run(()=>Views(full,shown),token);
        foreach(var (part,picture) in views){
            if(await Look(brain,picture,place.What,token) is not {} far)continue;
            var (near,close,_)=await Task.Run(()=>Enlarge(full,SpotFinder.Whole(window,part,far),Part,2),token);
            if(await Look(brain,close,place.What,token) is not {} closer)continue;
            var (named,fits,middle)=await Fits(brain,full,Whole(window,near,closer),place.What,token);
            if(!fits)continue;
            shows=named;
            if(strip.Contains(Middle(window,middle)))boxes.Add(Small(window,middle));
            boxes.AddRange(await Twins(brain,full,middle,place.What,token,strip));
            if(boxes.Count>0)break;
        }
        // Otherwise the strip alone, enlarged.
        if(boxes.Count==0){
            if(await Look(brain,await Task.Run(()=>Enlarge(full,strip),token),place.What,token) is not {} seen)return none;
            (shows,bool fits,var middle)=await Fits(brain,full,Whole(window,strip,seen),place.What,token);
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
        Read(await brain.Short(Ask(named),picture,Grammar,40,token));
    // The icon alone is named without saying what was asked for. Only then are the two names compared.
    // The model points a few pixels off now and then, so the middle of what is drawn there counts.
    static async Task<(string Shows,bool Fits,(int X,int Y) At)> Fits(Brain brain,string full,(int X,int Y) at,string named,CancellationToken token){
        var (icon,middle)=await Task.Run(()=>Alone(full,at),token);
        string shows=(await brain.Short(Shows,icon,"",12,token)).Trim();
        return (shows,shows.Length>0 && await brain.Short(Same(shows,named),null,YesNo,2,token)=="yes",middle);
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
