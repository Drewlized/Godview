using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
namespace DrewOrbit;

// A short drawn example: the words come in, then what happens. Nothing here touches the real screen.
internal sealed class WhatsNewPreview:FrameworkElement{
    const double W=340,H=112,Words=1.3,Total=3.9;
    static readonly Typeface face=new(new FontFamily("Segoe UI Variable Text, Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    readonly DispatcherTimer timer=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(33)};
    NewThing? thing;long began;double at=Total;
    internal Color Accent=Color.FromRgb(0x77,0xE6,0xF6);
    internal bool Playing=>timer.IsEnabled;
    internal event Action? Ended;
    internal WhatsNewPreview(){
        Width=W;Height=H;ClipToBounds=true;SnapsToDevicePixels=true;
        timer.Tick+=(_,_)=>{
            at=Math.Min(Total,(Environment.TickCount64-began)/1000d);InvalidateVisual();
            if(at>=Total){timer.Stop();Ended?.Invoke();}
        };
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)Stop();};
    }
    /// <summary>Without movement it shows the finished picture.</summary>
    internal void Play(NewThing what,bool still){
        thing=what;began=Environment.TickCount64;at=still?Total:0;
        timer.Stop();if(!still)timer.Start();else Ended?.Invoke();
        InvalidateVisual();
    }
    internal void Stop(){if(!timer.IsEnabled)return;timer.Stop();at=Total;InvalidateVisual();Ended?.Invoke();}
    /// <summary>For pictures in tests.</summary>
    internal void Freeze(NewThing what,double part){thing=what;timer.Stop();at=part*Total;InvalidateVisual();}

    static double Ease(double t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
    static double Mix(double a,double b,double t)=>a+(b-a)*t;
    static Rect Mix(Rect a,Rect b,double t)=>new(Mix(a.X,b.X,t),Mix(a.Y,b.Y,t),Mix(a.Width,b.Width,t),Mix(a.Height,b.Height,t));
    static SolidColorBrush Ink(Color c,double alpha=1){var b=new SolidColorBrush(Color.FromArgb((byte)(255*Math.Clamp(alpha,0,1)),c.R,c.G,c.B));b.Freeze();return b;}
    FormattedText Text(string s,double size,Brush brush,double room){
        var t=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=Math.Max(8,room),MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
        return t;
    }
    protected override void OnRender(DrawingContext g){
        g.DrawRoundedRectangle(Brushes.Black,new Pen(Ink(Colors.White,.11),1),new Rect(.5,.5,W-1,H-1),10,10);
        if(thing is not {} it)return;
        // What happens starts once the words are complete.
        double p=(at-Words)/(Total-Words);
        switch(it.Scene){
            case "grow":Window(g,Mix(new Rect(112,24,96,44),new(18,8,304,72),Ease(p*1.8)),it.Shows,1);break;
            case "move":
                Window(g,Mix(new Rect(24,18,104,52),new(212,18,104,52),Ease(p*1.6)),it.Shows,1);
                Pointer(g,new(Mix(84,272,Ease(p*1.6)),48));break;
            case "file":Files(g,it.Shows,p);break;
            case "undo":Files(g,"",p,back:true);break;
            case "click":Press(g,it.Shows,p,true);break;
            case "stop":Press(g,it.Shows,p,false);break;
            case "timer":Timer(g,it.Shows,p);break;
            case "several":Several(g,it.Shows.Split('|'),p);break;
            default:Answer(g,it.Shows==""?it.Does:it.Shows,p);break;
        }
        Bar(g,it.Say);
    }
    // The words as the small bar shows them, one after the other and never changing again.
    void Bar(DrawingContext g,string say){
        var words=say.Split(' ');int n=Math.Clamp((int)Math.Ceiling(at/(Words*.85)*words.Length),0,words.Length);
        if(n==0)return;
        var whole=Text(say,11,Brushes.White,W-60);
        double w=whole.WidthIncludingTrailingWhitespace+30,x=(W-w)/2,y=H-26;
        g.DrawRoundedRectangle(Ink(Color.FromRgb(8,9,12)),new Pen(Ink(Colors.White,.2),1),new Rect(x,y,w,20),10,10);
        g.DrawEllipse(Ink(n==words.Length?Color.FromRgb(0x7C,0xF2,0x9B):Accent),null,new(x+11,y+10),2.6,2.6);
        g.DrawText(Text(string.Join(' ',words[..n]),11,Ink(Color.FromRgb(0xEC,0xF6,0xFF)),W-60),new(x+19,y+2.5));
    }
    void Window(DrawingContext g,Rect r,string name,double alpha){
        g.DrawRoundedRectangle(Ink(Color.FromRgb(20,23,29),alpha),new Pen(Ink(Colors.White,.26*alpha),1),r,6,6);
        for(int i=0;i<3;i++)g.DrawEllipse(Ink(Colors.White,.34*alpha),null,new(r.Right-9-i*8,r.Y+8),2,2);
        if(name!="")g.DrawText(Text(name,10,Ink(Colors.White,.85*alpha),r.Width-44),new(r.X+8,r.Y+1.5));
        for(int i=0;i<3 && r.Y+24+i*10<r.Bottom-4;i++)g.DrawRoundedRectangle(Ink(Colors.White,.13*alpha),null,new Rect(r.X+8,r.Y+21+i*10,(r.Width-16)*(i==2?.55:.9),3.5),1.7,1.7);
    }
    void Pointer(DrawingContext g,Point p){
        g.DrawEllipse(Ink(Accent,.25),null,p,9,9);g.DrawEllipse(Ink(Accent),new Pen(Brushes.Black,1),p,4,4);
    }
    void Files(DrawingContext g,string name,double p,bool back=false){
        for(int i=0;i<4;i++){
            bool mine=i==(back?1:2);double x=34+i*72,y=16;
            if(mine && !back && p<=0)continue;
            double alpha=mine && !back?Ease(p*2.4):back && mine?1:.42;
            if(mine && back){ // It lies somewhere else and goes back to its place.
                double t=Ease((p-.1)*1.7);x=Mix(268,x,t);y=Mix(30,y,t);
            }else if(back && i==3)continue;
            bool folder=!mine || !name.Contains('.');
            var body=Ink(mine?Accent:Colors.White,mine?alpha:alpha*.6);
            if(folder){g.DrawRoundedRectangle(body,null,new Rect(x,y,18,8),3,3);g.DrawRoundedRectangle(body,null,new Rect(x,y+4,44,28),4,4);}
            else{g.DrawRoundedRectangle(body,null,new Rect(x+8,y-2,28,35),3,3);for(int k=0;k<3;k++)g.DrawRectangle(Ink(Colors.Black,.5*alpha),null,new Rect(x+13,y+8+k*7,18,2));}
            if(mine && name!=""){var t=Text(name,10,Ink(Colors.White,alpha),84);g.DrawText(t,new(x+22-t.WidthIncludingTrailingWhitespace/2,y+36));}
        }
    }
    void Press(DrawingContext g,string name,double p,bool presses){
        Window(g,new(60,8,220,72),"",1);
        var button=new Rect(176,48,88,22);double way=Ease(p*(presses?2:1.5));
        bool lit=presses && p>.5;
        var pen=new Pen(Ink(lit?Accent:Colors.White,lit?1:.3),lit?1.8:1);
        g.DrawRoundedRectangle(Ink(lit?Accent:Colors.White,lit?.28:.1),pen,button,5,5);
        var t=Text(name,10.5,Ink(Colors.White,.95),80);g.DrawText(t,new(button.X+(button.Width-t.WidthIncludingTrailingWhitespace)/2,button.Y+3.5));
        if(p<=0)return;
        // Taken back: it stops halfway and nothing is pressed.
        double end=presses?1:.45,done=Math.Min(way,end);Point from=new(84,30),to=new(220,60);
        Point On(double k)=>new(Mix(from.X,to.X,k),Mix(from.Y,to.Y,k)-14*Math.Sin(Math.PI*k));
        if(done<end)for(int i=1;i<=4;i++)if(done-i*.07>0)g.DrawEllipse(Ink(Accent,.5-.1*i),null,On(done-i*.07),2.4,2.4);
        double fade=presses?1:1-Ease((p-.45)*3);
        if(fade>0){g.PushOpacity(fade);Pointer(g,On(done));g.Pop();}
        if(!presses && p>.6){var s=Text("Nothing was clicked",10,Ink(Colors.White,.75*Ease((p-.6)*4)),120);g.DrawText(s,new(72,54));}
    }
    void Timer(DrawingContext g,string from,double p){
        var c=new Point(W/2,43);double k=Math.Clamp(p,0,1);
        g.DrawEllipse(null,new Pen(Ink(Colors.White,.14),4),c,32,32);
        double a=(1-k*.3)*359.9*Math.PI/180;
        var arc=new StreamGeometry();
        using(var o=arc.Open()){o.BeginFigure(new(c.X,c.Y-32),false,false);o.ArcTo(new(c.X+32*Math.Sin(a),c.Y-32*Math.Cos(a)),new(32,32),0,a>Math.PI,SweepDirection.Clockwise,true,false);}
        arc.Freeze();
        if(p>0)g.DrawGeometry(null,new Pen(Ink(Accent),4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},arc);
        int left=300;if(from.Split(':') is [var m,var s] && int.TryParse(m,out int mm) && int.TryParse(s,out int ss))left=mm*60+ss;
        left=Math.Max(0,left-(int)(k*3));
        var t=Text($"{left/60}:{left%60:00}",16,Ink(Colors.White,p>0?1:.35),70);g.DrawText(t,new(c.X-t.WidthIncludingTrailingWhitespace/2,c.Y-11));
    }
    void Several(DrawingContext g,string[] steps,double p){
        int n=Math.Min(3,steps.Length);double top=44-n*13;
        for(int i=0;i<n;i++){
            double y=top+i*26,done=Ease((p-.12-i*.3)*5);
            g.DrawRoundedRectangle(Ink(Colors.White,.07+.05*done),null,new Rect(84,y,172,22),6,6);
            g.DrawEllipse(Ink(Accent,done),new Pen(Ink(Colors.White,.35),1),new(98,y+11),6,6);
            if(done>.5){var tick=new Pen(Brushes.Black,1.8);g.DrawLine(tick,new(95,y+11),new(97.2,y+13.4));g.DrawLine(tick,new(97.2,y+13.4),new(101,y+8.4));}
            g.DrawText(Text(steps[i],11,Ink(Colors.White,.5+.5*done),140),new(112,y+3));
        }
    }
    void Answer(DrawingContext g,string words,double p){
        if(p<=0)return;
        int n=Math.Clamp((int)(p*1.5*words.Length),0,words.Length);
        var full=Text(words,13,Brushes.White,W-60);double x=(W-Math.Min(W-60,full.WidthIncludingTrailingWhitespace))/2+6,y=32;
        var part=Text(words[..n],13,Ink(Colors.White),W-60);
        g.DrawText(part,new(x,y));
        double end=x+Math.Min(W-60,part.WidthIncludingTrailingWhitespace)+9;
        double fade=1-Ease((p-.8)*5);
        g.DrawEllipse(null,new Pen(Ink(Accent,fade),2),new(end,y+10),5,5);
    }
}
