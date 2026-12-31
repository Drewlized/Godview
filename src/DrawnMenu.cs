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
        MenuAnswer DrawnFollow(int step,nint[] there)
        {
            string inside=drawn==""?"menu":drawn+" menu";
            for(;;step++){
                string said=ask.Steps[step];bool last=step==ask.Steps.Length-1;
                nint menu=Popups().Except(there).OrderByDescending(w=>Area(w).Width*Area(w).Height).FirstOrDefault();
                DrawnLabel[] seen=[];int place=-1;
                for(int i=0;i<3 && menu!=0 && place<0;i++){
                    if(i>0 && ct.WaitHandle.WaitOne(200))ct.ThrowIfCancellationRequested();
                    Ready();seen=DrawnLabel.Join(Seen(Area(menu),ct));
                    place=MenuRequest.Choose(said,seen.Select(s=>s.Text).ToArray(),false);
                    if(place==-2)break;
                }
                Trace?.Invoke($"menu drawn step {step} “{said}”: {(place<0?"-":seen[place].Text)} · {AutomationClass(menu)} · {string.Join(", ",seen.Take(60).Select(s=>s.Text))}");
                if(place<0){
                    Close();
                    return new(place==-2?$"I see more than one “{said}” in that menu, so I chose nothing.":seen.Length==0?$"I opened the {inside}, but couldn’t read it.":$"I can’t see “{said}” in the {inside}, so I chose nothing.");
                }
                string name=Clean(Regex.Replace(seen[place].Text,@"(?:\s*(?:…|\.{2,}))$",""),60);
                // A drawn entry doesn't say whether it opens a further menu, so whatever lasts is asked about at every step.
                bool cut=!last && MenuNeedsYes(seen[place].Text,"");
                if(last && ask.On!=null){Close();return new($"I see “{name}”, but it doesn’t say whether it’s on, so I left it alone.");}
                if(MenuHold(seen[place].Text,name,agreed,thing,was) is {} held){Close();return held;}
                there=Popups();
                // A click on an entry that has just opened its menu under the mouse closes that menu again.
                if(!last){
                    Ready();if(!wire.Send(Centre(seen[place]),null,false))throw Error("Windows blocked that action.");
                    hand=Centre(seen[place]);
                    if(Appears(there,16))continue;
                }
                Press(null!,false,Centre(seen[place]));
                if(cut && !Appears(there))return Told($"Chose “{name}” and stopped there. The rest is yours.");
                if(cut)continue;
                if(!last){
                    if(!Appears(there)){Close();return new($"“{name}” didn’t open, so I chose nothing.");}
                    continue;
                }
                // An entry that is turned off leaves its menu open.
                for(int i=0;i<25 && IsWindowVisible(menu);i++)if(ct.WaitHandle.WaitOne(60))ct.ThrowIfCancellationRequested();
                if(IsWindowVisible(menu)){Close();return new($"I clicked “{name}”, but it didn’t do anything. It may be turned off right now.");}
                return Told($"Chose “{name}”{(drawn==""?"":$" in the {inside}")}.",Regex.IsMatch(seen[place].Text,@"(?:…|\.{2,})$"));
            }
        }
    }
}
