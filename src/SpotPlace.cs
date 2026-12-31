using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;
// "The star next to Report": the words that are there say which of several is meant.
internal static partial class SmallIcon{
    internal readonly record struct Place(string What,string Where,string Words){
        public override string ToString()=>$"{What} {Where} {Words}";
    }
    internal static Place? Placed(string goal){
        var m=Regex.Match(goal.Trim(),@"(?i)\b(?:click|press|tap|hit|select|choose|pick)(?: on)?(?: the| that| this)? ([^,;:.!?]{2,60}?) (next to|beside|(?:to the )?(?:right|left) of|under|below|above) (?:the (?:words? |text )?)?[“""']?([^“”""?!]{2,60}?)[”""']?(?: please| for me)?[.!?]*$");
        if(!m.Success || Regex.IsMatch(goal,@"(?i)\b(?:then|and|or|except|don['’]?t|not|without)\b"))return null;
        string where=m.Groups[2].Value.ToLowerInvariant();
        if(where is "right of" or "left of")where="to the "+where;
        return new(m.Groups[1].Value,where,m.Groups[3].Value.Trim());
    }
    // "The one next to Report" after "there is more than one star icon here".
    static (string What,nint Window,long At) several;
    internal static void Remember(string what,nint window,long now)=>several=(what,window,now);
    internal static Place? Meant(Place place,nint window,long now)=>
        !Regex.IsMatch(place.What,@"(?i)^(?:other |right )?(?:one|icon|button|it|that)$")?place:
        several.What!=null && several.Window==window && now-several.At<120_000?place with {What=several.What}:null;
    static string Plain(string s)=>new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    // Every place in the window with these words, one after another on a line.
    internal static List<RectangleF> Anchors(IReadOnlyList<(string Text,RectangleF Box)> words,string phrase){
        var want=phrase.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(Plain).Where(w=>w!="").ToArray();var found=new List<RectangleF>();
        if(want.Length==0)return found;
        foreach(var first in words.Where(w=>Plain(w.Text)==want[0])){
            var box=first.Box;var last=first.Box;bool all=true;
            foreach(string next in want[1..]){
                var line=last;
                var more=words.Where(w=>w.Box.Left>=line.Right-3 && w.Box.Left-line.Right<line.Height*1.5 && w.Box.Top<line.Bottom-line.Height/3 && w.Box.Bottom>line.Top+line.Height/3).OrderBy(w=>w.Box.Left).Take(1).ToArray();
                if(more.Length==0 || Plain(more[0].Text)!=next){all=false;break;}
                last=more[0].Box;box=RectangleF.Union(box,last);
            }
            if(all)found.Add(box);
        }
        return found;
    }
    // The strip beside those words, as high as one row, so that the rows above and below stay out.
    internal static Rectangle Strip(Size window,RectangleF words,string where){
        float high=Math.Max(36,words.Height*1.9f),middle=words.Top+words.Height/2,far=Math.Max(300,window.Width*.2f);
        var strip=where switch{
            "to the right of"=>RectangleF.FromLTRB(words.Right,middle-high/2,words.Right+far,middle+high/2),
            "to the left of"=>RectangleF.FromLTRB(words.Left-far,middle-high/2,words.Left,middle+high/2),
            "under" or "below"=>RectangleF.FromLTRB(words.Left-40,words.Bottom,words.Right+40,words.Bottom+Math.Max(90,words.Height*4)),
            "above"=>RectangleF.FromLTRB(words.Left-40,words.Top-Math.Max(90,words.Height*4),words.Right+40,words.Top),
            _=>RectangleF.FromLTRB(words.Left-far,middle-high/2,words.Right+far,middle+high/2)
        };
        return Rectangle.Intersect(Rectangle.Round(strip),new(Point.Empty,window));
    }
    static double Gap(RectangleF a,RectangleF b)=>Math.Max(Math.Max(a.Left-b.Right,b.Left-a.Right),Math.Max(a.Top-b.Bottom,b.Top-a.Bottom));
    // The nearest to the words. When another is about as near, such as one on each side, it isn't clear.
    internal static (Rectangle Box,bool Clear) Nearest(RectangleF words,IEnumerable<Rectangle> boxes){
        var near=boxes.OrderBy(b=>Gap(words,b)).ToArray();
        return (near[0],near.Length==1 || Gap(words,near[1])>Math.Max(12,Gap(words,near[0]))*1.5+4);
    }
}
