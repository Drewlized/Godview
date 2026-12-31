using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

public static partial class Desktop
{
    // Some programs draw their menus and give Windows no names for them, such as GIMP. The words are read from the picture then.
    sealed partial class MenuTrip
    {
        static DrawnLabel[] Seen(Rectangle area,System.Threading.CancellationToken ct)
        {
            area=Rectangle.Intersect(area,System.Windows.Forms.SystemInformation.VirtualScreen);
            if(area.Width<8 || area.Height<8)return [];
            using var picture=new Bitmap(area.Width*2,area.Height*2,PixelFormat.Format32bppRgb);
            using(var raw=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb)){
                HiddenCover.Settle();
                using(var g=Graphics.FromImage(raw))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
                // Menu letters are small. Twice the size is read far better.
                using var big=Graphics.FromImage(picture);
                big.InterpolationMode=InterpolationMode.HighQualityBicubic;big.PixelOffsetMode=PixelOffsetMode.Half;
                big.DrawImage(raw,new Rectangle(0,0,picture.Width,picture.Height),new Rectangle(0,0,raw.Width,raw.Height),GraphicsUnit.Pixel);
            }
            var words=new List<DetailReader.Word>();
            DetailReader.Read(picture,"",ct,observations:words).GetAwaiter().GetResult();
            return words.Select(w=>new DrawnLabel(w.Text,new(area.Left+w.Bounds.Left/2,area.Top+w.Bounds.Top/2,w.Bounds.Width/2,w.Bounds.Height/2))).ToArray();
        }
        static Rectangle Area(nint w)=>WalkRect(w,out var r)?Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom):Rectangle.Empty;
        static Point Centre(DrawnLabel w)=>new((int)(w.Box.Left+w.Box.Width/2),(int)(w.Box.Top+w.Box.Height/2));

        /// <summary>The place of a menu name that is only drawn. A program that names its menus is never read this way.</summary>
        DrawnLabel? DrawnBar()
        {
            if(page || ask.Point!=null || ask.Steps[0].StartsWith('@') || ask.Steps.Length<2 || first.Any(p=>p.Kind=="MenuItem" && p.Name!="System"))return null;
            var top=Area(h);top.Height=Math.Min(top.Height,(int)(130*GetDpiForWindow(h)/96.0));
            var words=Seen(top,ct);
            Trace?.Invoke("menu bar as drawn: "+string.Join(", ",words.Take(40).Select(w=>w.Text)));
            return DrawnLabel.InBar(ask.Steps[0],words);
        }
        MenuAnswer DrawnRoot(DrawnLabel at)
        {
            var there=Popups();opened=true;drawn=MenuTitle(MenuRequest.Label(at.Text));
            Press(null!,false,Centre(at));
            if(!Appears(there))return new($"I clicked “{drawn}”, but no menu came up.");
            return DrawnFollow(1,there);
        }
        string drawn="";
        bool Appears(nint[] there,int tries=30){
            for(int i=0;i<tries;i++){
                if(Popups().Except(there).Any()){if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();return true;}
                Ready();if(ct.WaitHandle.WaitOne(50))ct.ThrowIfCancellationRequested();
            }
            return false;
        }
        /// <summary>The program in Windows' own list by the words on the screen. Null when it isn't there exactly once. "Always" is never pressed.</summary>
        MenuAnswer? PickDrawn(nint window,uint who,string said,Action still)
        {
            DrawnLabel? One(string name){
                still();
                var seen=DrawnLabel.Join(Seen(Area(window),ct));
                Trace?.Invoke($"menu programs as drawn {Area(window)}: "+string.Join(", ",seen.Take(40).Select(s=>s.Text)));
                return seen.Where(s=>MenuRequest.Fits(name,s.Text)==3).ToArray() is [var only]?only:null;
            }
            bool Click(DrawnLabel at){
                var to=Centre(at);still();
                bool There()=>TopAt(to) is var top && top!=0 && GetWindowThreadProcessId(top,out uint own)!=0 && own==who;
                if(!There() || !wire.Send(to,null,false))return false;
                hand=to;wire.Wait(60);still();
                if(!There() || !wire.Send(null,true,false))return false;
                wire.Wait(35);wire.Send(null,false,false);return true;
            }
            if(One(said) is not {} app || !Click(app))return null;
            string name=Clean(app.Text,60);
            for(int i=0;i<4;i++){
                if(ct.WaitHandle.WaitOne(250))ct.ThrowIfCancellationRequested();
                if(!IsWindowVisible(window))return new($"Opened it with {name}.");
                if(One("just once") is {} once && Click(once))return new($"Opened it with {name}, just this once.");
            }
            return new($"I picked “{name}” in Windows’ list of programs. The list is still open.");
        }
        MenuAnswer DrawnFollow(int step,nint[] there)
        {
            string inside=drawn==""?"menu":drawn+" menu";
            for(;;step++){
                string said=ask.Steps[step];bool last=step==ask.Steps.Length-1;
                nint menu=Popups().Except(there).OrderByDescending(w=>Area(w).Width*Area(w).Height).FirstOrDefault();
                DrawnLabel[] seen=[];int place=-1;
                for(int i=0;i<3 && menu!=0 && place<0;i++){
                    if(i>0 && ct.WaitHandle.WaitOne(200))ct.ThrowIfCancellationRequested();
                    Ready();seen=[..DrawnLabel.Join(Seen(Area(menu),ct)).Select(s=>s with{Text=DrawnLabel.Degrees(s.Text)})];
                    place=MenuRequest.Choose(said,seen.Select(s=>s.Text).ToArray(),false);
                    if(place==-2)break;
                }
                Trace?.Invoke($"menu drawn step {step} “{said}”: {(place<0?"-":seen[place].Text)} · {AutomationClass(menu)} · {string.Join(", ",seen.Take(60).Select(s=>s.Text))}");
                if(place<0){
                    Close();
                    return new(place==-2?$"I see more than one “{said}” in that menu, so I chose nothing.":seen.Length==0?$"I opened the {inside}, but couldn’t read it.":$"I can’t see “{said}” in the {inside}, so I chose nothing.");
                }
                string name=Clean(Regex.Replace(seen[place].Text,@"(?:\s*(?:…|\.{2,}))$",""),60);
                // A drawn entry doesn't say whether it opens a further menu, so what the mouse alone doesn't open is asked about at every step.
                bool cut=!last && MenuNeedsYes(seen[place].Text,"",ask);
                if(last && ask.On!=null){Close();return new($"I see “{name}”, but it doesn’t say whether it’s on, so I left it alone.");}
                there=Popups();
                // A click on an entry that has just opened its menu under the mouse closes that menu again.
                if(!last){
                    Ready();if(!wire.Send(Centre(seen[place]),null,false))throw Error("Windows blocked that action.");
                    hand=Centre(seen[place]);
                    if(Appears(there,16))continue;
                }
                if(MenuHold(seen[place].Text,name,agreed,thing,was,"",ask.Point==null && ask.Near==""?ask.Steps[0]:"",Name(h),ask,last?"":ask.Steps[^1]) is {} held){Close();return held;}
                Press(null!,false,Centre(seen[place]));
                if(cut && !Appears(there))return Told($"Chose “{name}” and stopped there. The rest is yours.");
                if(cut)continue;
                if(!last){
                    if(!Appears(there)){Close();return new($"“{name}” didn’t open, so I chose nothing.");}
                    continue;
                }
                // An entry that is turned off leaves its menu open.
                for(int i=0;i<25 && IsWindowVisible(menu);i++){
                    if(ct.WaitHandle.WaitOne(60))ct.ThrowIfCancellationRequested();
                    // "Blur" is a menu of its own. What is in it is said, because nobody chose one of them.
                    if(Popups().Except(there).OrderByDescending(w=>Area(w).Width*Area(w).Height).FirstOrDefault() is nint more && more!=0 && IsWindowVisible(menu)){
                        if(ct.WaitHandle.WaitOne(250))ct.ThrowIfCancellationRequested();
                        string[] has=[..DrawnLabel.Join(Seen(Area(more),ct)).Select(s=>Clean(Regex.Replace(s.Text,@"(?:\s*(?:…|\.{2,}))$",""),40)).Where(s=>s.Length>2 && !Regex.IsMatch(s,@"^(?:Shift|Ctrl|Alt|F\d)")).Take(6)];
                        Close();return new(has.Length==0?$"“{name}” is a menu of its own. Say what you want in it.":$"“{name}” is a menu of its own. It has {string.Join(", ",has)}. Say which one.");
                    }
                    // GIMP doesn't count a click that comes in the first moment after the menu opened. The menu still being there says so.
                    if(i==14 && IsWindowVisible(menu))Press(null!,false,Centre(seen[place]));
                }
                if(IsWindowVisible(menu)){Close();return new($"I clicked “{name}”, but it didn’t do anything. It may be turned off right now.");}
                return Told($"Chose “{name}”{(drawn==""?"":$" in the {inside}")}.",Regex.IsMatch(seen[place].Text,@"(?:…|\.{2,})$"));
            }
        }
    }
}
