using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>How the assistant's own arrow travels. The real mouse is only watched, never moved.</summary>
internal enum PointerPace{Slow,Normal,Fast,Instant}

/// <summary>
/// One trip of the arrow. Points are physical pixels. Time follows the visible length of the path, so the
/// arrow does not change speed when it crosses to a display with different scaling. Pure code.
/// </summary>
internal sealed class PointerGlide
{
    readonly Point[] points;
    readonly double[] lengths;
    readonly Func<Point,Point> place;
    /// <summary>Milliseconds from the start to the target.</summary>
    internal double Duration{get;}
    /// <summary>A short rest on the target before the action, so the eye arrives first.</summary>
    internal double Rest{get;}

    /// <param name="place">Moves a point that is between displays onto the nearest one.</param>
    /// <param name="scale">The scaling of the display under a point, where 1 is 100%.</param>
    internal PointerGlide(Point start,Point end,PointerPace pace,Func<Point,Point> place,Func<Point,double> scale){
        this.place=place;
        double dx=(double)end.X-start.X,dy=(double)end.Y-start.Y,distance=Math.Sqrt(dx*dx+dy*dy);
        int steps=(int)Math.Clamp(distance/4,1,2048);
        points=new Point[steps+1];lengths=new double[steps+1];
        points[0]=place(start);points[steps]=end;
        for(int i=1;i<=steps;i++){
            if(i<steps)points[i]=place(new((int)Math.Round(start.X+dx*i/steps),(int)Math.Round(start.Y+dy*i/steps)));
            // A gap between displays is skipped in one step. It must not hold the arrow at the edge.
            double step=Math.Min(Length(points[i-1],points[i]),2*distance/steps);
            lengths[i]=lengths[i-1]+step/Math.Max(.5,scale(points[i]));
        }
        if(distance<2 || pace==PointerPace.Instant)return;
        double normal=Math.Min(120+26*Math.Sqrt(lengths[steps]),1200);
        Duration=normal*(pace switch{PointerPace.Slow=>1.9,PointerPace.Fast=>.4,_=>1});
        Rest=pace switch{PointerPace.Slow=>150,PointerPace.Fast=>0,_=>100};
    }
    static double Length(Point a,Point b)=>Math.Sqrt(Math.Pow((double)b.X-a.X,2)+Math.Pow((double)b.Y-a.Y,2));

    /// <summary>Where the arrow is after this many milliseconds. It starts and ends gently.</summary>
    internal Point At(double elapsed){
        if(elapsed>=Duration)return points[^1];
        double t=Math.Max(0,elapsed/Duration),want=t*t*(3-2*t)*lengths[^1];
        int i=Array.BinarySearch(lengths,want);
        if(i>=0)return points[i];
        i=Math.Clamp(~i,1,points.Length-1);
        double part=(want-lengths[i-1])/(lengths[i]-lengths[i-1]);
        Point a=points[i-1],b=points[i];
        return place(new((int)Math.Round(a.X+part*((double)b.X-a.X)),(int)Math.Round(a.Y+part*((double)b.Y-a.Y))));
    }

    /// <summary>
    /// Notices the person's mouse and keys during a trip. The arrow is a separate drawing, so it can't change
    /// what this reads. A key that was already down only counts once it is pressed again.
    /// </summary>
    internal sealed class Watch(Point start,bool held)
    {
        bool before=held;
        /// <summary>The reason to stop, or null to go on.</summary>
        internal string? Check(Point? cursor,bool held){
            if(cursor is not {} now)return "I couldn’t check for a takeover. I stopped.";
            // The same small tolerance as everywhere else: a resting hand is not a takeover. Always from the start.
            if(Math.Abs((long)now.X-start.X)>3 || Math.Abs((long)now.Y-start.Y)>3)return "You moved the mouse. I stopped.";
            if(held && !before)return "You pressed a key or button. I stopped.";
            before=held;
            return null;
        }
    }
}

/// <summary>"Move the mouse slower", "set the pointer speed to fast". The person's own mouse speed stays a Windows setting.</summary>
internal static class PointerPaceRequest
{
    internal const string Things="(?:the |your |its |this |that )?(?:godviews? |orbits? |assistants? )?(?:mouse|cursor|pointer|arrow)(?: (?:pointer|cursor|arrow))?";
    const string Go="(?: (?:to|at|on|in|back|go|move|glide|slide|be|speed|movement|motion))*";
    const string Slow="slow|slowly",Normal="normal|normally|medium|default|regular",Fast="fast|quick|quickly",Instant="instant|instantly|immediate|immediately|snap|jump|teleport";
    const string Level="(?:the |a )?(?:really |very |super )?(?<level>"+Slow+"|"+Normal+"|"+Fast+"|"+Instant+")(?: (?:speed|mode))?";
    const string More="(?:(?:a lot|much|even|way|far) )?(?<more>slower|less fast|faster|quicker|snappier|more snappy|less slow)";
    static readonly Regex[] Forms=new[]{
        $"^(?:set|change|switch|put|make|turn|keep|get|have) {Things}{Go} (?:{Level}|{More})$",
        $"^(?:you )?(?:move|glide|slide) {Things} (?:{Level}|{More})$",
        $"^{Things} (?:speed|movement|motion){Go} {Level}$",
        $"^(?:use|set|give me) (?:an? |the )?(?:{Level}|{More}) (?:mouse|cursor|pointer)(?: (?:speed|movement|motion))?$",
        $"^(?<more>slow) (?:down {Things}|{Things} down)$",
        $"^(?<more>speed) (?:up {Things}|{Things} up)$",
        $"^(?<more>slow|speed) (?:down|up) {Things} (?:speed|movement|motion)$",
        $"^(?<more>lower|reduce|decrease|raise|increase) {Things} speed$",
        $"^(?:you (?:still )?(?:move|are moving) {Things}|{Things}(?: (?:speed|is|still|just|moves|goes|moving|going))+) (?:(?:way|much|a bit|a little) )?too (?<too>fast|quick|quickly|slow|slowly)$",
        $"^(?:dont|do not|stop) (?:move|glide|slide|moving|gliding|sliding) {Things} (?:so|that|too) (?<too>fast|quick|quickly)$",
    }.Select(x=>new Regex(x,RegexOptions.CultureInvariant)).ToArray();

    /// <summary>The pace to use from now on, or null when the words are about something else.</summary>
    internal static PointerPace? Read(string text,PointerPace now){
        if(text.Length>90 || text.IndexOfAny(['"','“','”'])>=0 || WindowsControl.OnlyAsks(text))return null;
        string q=WindowsSettings.RequestWords(text);
        q=WindowsSettings.RequestWords(Regex.Replace(q,"^(?:(?:hey|ok|okay|now|so|and|godview|orbit|can you|could you|would you|will you|you can|go ahead and) )+",""));
        foreach(var form in Forms){
            var m=form.Match(q);if(!m.Success)continue;
            if(m.Groups["level"] is {Success:true} level)
                return Is(level,Slow)?PointerPace.Slow:Is(level,Normal)?PointerPace.Normal:Is(level,Fast)?PointerPace.Fast:PointerPace.Instant;
            bool slower=m.Groups["too"].Success?m.Groups["too"].Value is "fast" or "quick" or "quickly":
                m.Groups["more"].Value is "slower" or "less fast" or "slow" or "lower" or "reduce" or "decrease";
            return (PointerPace)Math.Clamp((int)now+(slower?-1:1),(int)PointerPace.Slow,(int)PointerPace.Instant);
        }
        return null;
    }
    static bool Is(Group word,string list)=>list.Split('|').Contains(word.Value);

    /// <summary>The saved choice wins. Without one, an arrow that Windows or the person asked to keep still does not glide.</summary>
    internal static PointerPace Effective(PointerPace? chosen,double oldSpeed,bool reduced)=>
        chosen??(reduced?PointerPace.Instant:oldSpeed>=1.5?PointerPace.Fast:oldSpeed<=.75?PointerPace.Slow:PointerPace.Normal);
    internal static PointerPace? Saved(string? name)=>Enum.TryParse<PointerPace>(name,true,out var pace) && Enum.IsDefined(pace)?pace:null;
    internal static string Reply(PointerPace before,PointerPace after)=>before==after
        ?after switch{PointerPace.Slow=>"My pointer is already at its slowest.",PointerPace.Instant=>"My pointer already jumps straight to its target.",
            PointerPace.Fast=>"My pointer is already set to fast.",_=>"My pointer is already set to normal."}
        :(after switch{PointerPace.Slow=>"My pointer now glides slowly.",PointerPace.Normal=>"My pointer now glides at normal speed.",
            PointerPace.Fast=>"My pointer now glides fast.",_=>"My pointer now jumps straight to its target."})+" Your own mouse is unchanged.";
}
