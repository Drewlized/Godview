using System;
using System.Drawing;
using System.Linq;
using Forms=System.Windows.Forms;
namespace DrewOrbit;
internal sealed class FollowCaption:LabelSurface{
    internal static Point FixedOrigin(Rectangle area,Size size,double scale)=>new(
        area.Left+(area.Width-size.Width)/2,Math.Max(area.Top,area.Bottom-size.Height-(int)Math.Round(32*scale)));
    internal static string Short(string words,int state){
        words=System.Text.RegularExpressions.Regex.Replace(words,@"\s+"," ").Trim();
        if(words.Length<=86)return words;
        if(state==1)return "…"+words[^82..];
        int i=words.LastIndexOf(' ',82);
        return words[..(i>=48?i:82)]+"…";
    }
    readonly CaptionPlace place=new();
    (string Words,int State,nint Window)? last;
    // The displays or the taskbar changed: the same words, where they belong now.
    internal void Again(Rectangle? keepClear){
        if(!Visible || last is not {} l)return;
        Hide();Present(l.Words,l.State,l.Window,keepClear);
    }
    internal void Present(string words,int state,nint window,Rectangle? keepClear=null){
        last=(words,state,window);
        var screens=Forms.Screen.AllScreens;
        string name=place.Choose(window==0?null:Forms.Screen.FromHandle(window).DeviceName,
            Forms.Screen.PrimaryScreen?.DeviceName??"",screens.Select(s=>s.DeviceName).ToArray(),Visible,state);
        var area=screens.FirstOrDefault(s=>s.DeviceName==name) is {} on?DockArea.At(new(on.Bounds.Left+on.Bounds.Width/2,on.Bounds.Top+on.Bounds.Height/2))?.Work??on.WorkingArea:Rectangle.Empty;
        if(area.Width<150 || area.Height<110)throw new InvalidOperationException();
        if(FullScreen.Hidden(area,Quiet)){Hide();return;}
        string text=Short(words,state);
        double scale=ScaleAt(area);
        using var image=Render(text,(int)Math.Round(18*scale),Color.White,false,Math.Min((int)(510*scale),area.Width-20),state);
        if(image.Height>area.Height-24)return;
        area.Inflate(-10,-10);
        var at=FixedOrigin(area,image.Size,scale);
        // Above an answer that is being written there, or not at all.
        if(keepClear is {} answer && answer.IntersectsWith(new(at,image.Size))){
            at.Y=answer.Top-image.Height-(int)(8*scale);
            if(at.Y<area.Top){Hide();return;}
        }
        ShowLayer(image,at,5200,false,area);
    }
    internal static void Draw(Graphics g,int w,int mode,string text){
        using var image=Render(text,18,Color.White,false,w,mode);
        g.DrawImageUnscaled(image,0,0);
    }
}
public partial class Popup{
    FollowCaption? floatingWords;
    readonly CaptionPacer captionPace=new();
    System.Windows.Threading.DispatcherTimer? captionTimer;
    void FollowWords(string text){
        if(text.Length==0)return;
        if(!CaptionsAllowed){captionPace.Clear();return;}
        int wait=captionPace.Offer(text,mode,Now);
        if(wait==0){ShowWords(text,mode);return;}
        if(captionTimer==null){
            captionTimer=new(System.Windows.Threading.DispatcherPriority.Normal);
            captionTimer.Tick+=(_,_)=>{
                captionTimer.Stop();
                if(!CaptionsAllowed){captionPace.Clear();return;}
                // Keep the state from when the words arrived. It decides which end is cut.
                if(captionPace.Due(Now) is {} next)ShowWords(next.Text,next.State);
            };
        }
        if(!captionTimer.IsEnabled){captionTimer.Interval=TimeSpan.FromMilliseconds(wait+10);captionTimer.Start();}
    }
    bool CaptionsAllowed=>Live && !check && !standby && mode!=4 && IsVisible && !modal;
    void ShowWords(string text,int state){
        // Words that are only heard change nothing yet. They can come from a TV. The answer
        // ends when a request is accepted, or on stop.
        if(state!=1 && FloatReply(text))return;
        if(!mini)return; // The open window shows them itself.
        try{(floatingWords??=new FollowCaption()).Present(text,state,Desktop.Target(previous),floating?.Where);}
        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException){
            floatingWords?.Dispose();floatingWords=null;Flow(phrase,"floating caption unavailable");
        }
    }
}


