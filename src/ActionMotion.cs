using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// What Godview is doing right now, for the display only. Nothing waits for it.
// Point and Area are screen pixels. Area is the thing itself, when it is known.
internal enum ActionKind{Glide,DragStart,DragMove,DragEnd,Type}
internal readonly record struct ActionNote(ActionKind Kind,Point At,Rectangle? Area=null){
    internal static Rectangle? Box(System.Windows.Rect? area)=>area is {IsEmpty:false} r && double.IsFinite(r.X+r.Y+r.Width+r.Height) && r.Width is >=1 and <1e6 && r.Height is >=1 and <1e6?
        Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom)):null;
}

// The dots that follow Godview's pointer, like the tail of the floating reply. They
// catch up by themselves when the pointer rests. Nothing here draws or knows about Windows.
internal sealed class ActionTrail{
    internal const double Size=5.6;     // Radius of the biggest dot. Pixels on a display at 100%.
    internal const double Body=8;       // From the tip of the arrow to its middle.
    internal const double Near=11;      // Closer than this a dot is hidden behind the arrow.
    const double Pause=250;             // After a longer pause it is a new way.
    internal static int Count=>ReplyStyle.Trail.Tail;
    internal static double Radius(int i)=>Size*(1-i/(Count+1d));
    internal static double Alpha(int i)=>(1-i/(Count+1d))*.55;
    readonly List<(PointF At,double Time)> way=[];
    internal void Add(PointF at,double now){
        if(way.Count>0 && now-way[^1].Time>Pause)way.Clear();
        way.Add((at,now));
        // One point before the oldest dot is enough.
        while(way.Count>2 && way[1].Time<now-Count*ReplyStyle.TailStep)way.RemoveAt(0);
    }
    internal void Clear()=>way.Clear();
    PointF Was(double time){
        if(time>=way[^1].Time)return way[^1].At;
        for(int i=way.Count-1;i>0;i--)if(way[i-1].Time<=time){
            var (a,b)=(way[i-1],way[i]);float k=b.Time<=a.Time?1:(float)((time-a.Time)/(b.Time-a.Time));
            return new(a.At.X+(b.At.X-a.At.X)*k,a.At.Y+(b.At.Y-a.At.Y)*k);
        }
        return way[0].At;
    }
    // Middle of dot i, from 1 to Count, or null when it does not show. clear is what the dots stay off.
    internal PointF? Dot(int i,double now,double scale,Rectangle? clear){
        if(way.Count==0)return null;
        var was=Was(now-i*ReplyStyle.TailStep);var tip=way[^1].At;
        double dx=was.X-tip.X,dy=was.Y-tip.Y,near=Near*scale;
        if(dx*dx+dy*dy<near*near)return null;
        var middle=new PointF((float)(was.X+Body*scale),(float)(was.Y+Body*scale));
        float r=(float)(Radius(i)*scale)+1;
        return clear is {} c && RectangleF.Inflate(c,r,r).Contains(middle)?null:middle;
    }
    internal bool Over(double now)=>way.Count==0 || now-way[^1].Time>Count*ReplyStyle.TailStep;
}

// A line close around the thing, never over it. It comes, stays a moment and fades.
internal static class ActionLight{
    internal const double Appear=120,Hold=380,Fade=260,Ends=Appear+Hold+Fade;
    internal const double Gap=3,Line=2.4,Edge=1.2,Glow=5;   // Pixels on a display at 100%.
    internal static double Alpha(double t,bool still)=>t<0 || t>=Ends?0:still?1:
        t<Appear?ReplyMotion.Out(t/Appear):t<Appear+Hold?1:1-ReplyMotion.Ease((t-Appear-Hold)/Fade);
    // Nothing changes until this time, so the timer can sleep.
    internal static double Next(double t,bool still)=>still?Ends:t<Appear?t+15:t<Appear+Hold?Appear+Hold:t+15;
    internal static int Room(double scale)=>(int)Math.Ceiling((Gap+2*Edge+Line+Glow)*scale);
    // A very big thing has no useful outline, and a very small one gets a bit more room.
    internal static Rectangle? Around(Rectangle thing,Rectangle display,double scale){
        if(!thing.IntersectsWith(display))return null;
        if(thing.Width<=0 || thing.Height<=0 || (long)thing.Width*thing.Height*4>(long)display.Width*display.Height)return null;
        int least=(int)(14*scale),x=Math.Max(0,(least-thing.Width+1)/2),y=Math.Max(0,(least-thing.Height+1)/2);
        return Rectangle.Inflate(thing,x,y);
    }
    internal static bool Same(Rectangle a,Rectangle b)=>Math.Abs(a.X-b.X)<=4 && Math.Abs(a.Y-b.Y)<=4 && Math.Abs(a.Width-b.Width)<=4 && Math.Abs(a.Height-b.Height)<=4;
}

// The step of a longer job in a few words. Typed text and private names are never in them.
internal static class ActionWords{
    const int Longest=26;
    internal static string Step(string act,string value,string description,Func<string,bool> secret){
        switch(act){
            case "scroll":return value is "up" or "down" or "left" or "right"?"Scrolling "+value:"Scrolling";
            case "type":return "Typing";
            case "key":return Key(value) is {} key?"Pressing "+key:"Pressing a key";
            case "open":return Named("Opening",value,"Opening an app",secret);
            case "switch":return "Changing the window";
            case "drag":return "Dragging";
            case "double":case "double-click":return Named("Opening",Label(description),"Opening it",secret);
            case "right":case "right-click":return "Opening its menu";
            case "click":return Named("Pressing",Label(description),"Clicking",secret);
            default:return "";
        }
    }
    static string? Key(string value)=>value.ToLowerInvariant() switch{
        "enter"=>"Enter","tab" or "shift+tab"=>"Tab","esc" or "escape"=>"Esc","space"=>"Space","backspace"=>"Backspace","delete"=>"Delete","home"=>"Home","end"=>"End",
        "pageup"=>"Page Up","pagedown"=>"Page Down","left" or "right" or "up" or "down"=>"an arrow key",_=>null};
    static string Label(string description)=>Regex.Match(description,"“([^”]*)”") is {Success:true} m?m.Groups[1].Value:"";
    static string Named(string verb,string name,string plain,Func<string,bool> secret){
        name=Regex.Replace(name,@"[\p{C}\s]+"," ").Trim();
        // An address, a number or a mail address says more than the step needs.
        if(name.Length==0 || secret(name) || Regex.IsMatch(name,@"[@\\/]|\d{4}|https?:"))return plain;
        if(name.Length>Longest){
            int cut=name.LastIndexOf(' ',Longest);
            name=name[..(cut>=10?cut:Longest)].TrimEnd(' ',',','.','-','·','|')+"…";
        }
        return verb+" "+name;
    }
}
