using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What people say while numbers stand on the controls: "show numbers", "seven", "right click twelve", "more numbers". Pure code.</summary>
internal static class NumberWords
{
    const string Polite="(?:(?:hey|ok|okay|so|now|and|then|please|just|yes|yeah|alright|um|uh|god ?view|orbit|lets|let us|(?:can|could|would|will) you|i (?:want|need|would like|d like|will take|ll take|choose|pick|said|mean|meant)(?: to)?|(?:it s|its|it is|that s|thats|that is|go with|do|take|try|make it)) )*";
    const string After="(?: (?:please|now|thanks|thank you|then|for me|again))*";
    static string Plain(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant(),@"['’]"," "),@"[^\p{L}\p{N}#%]+"," ").Trim();
    static bool Is(string text,string pattern)=>text.Length<=90 && Regex.IsMatch(Plain(text),"^"+Polite+"(?:"+pattern+")"+After+"$",RegexOptions.CultureInvariant);
    const string Things="(?:buttons?|links?|controls?|options|items|icons|things|everything|every (?:button|link|control|thing)|all (?:of )?(?:them|it|the (?:buttons|links|controls|options|icons))|it all|them|screen|page|window|the (?:screen|page|window|buttons|links|controls|options|icons)|(?:my|this) (?:screen|page|window)|these|this)";

    /// <summary>"Show numbers", "number everything", "put a number on every button".</summary>
    internal static bool Asks(string text)=>
        Is(text,"(?:(?:show|display|put up|give me|show me|turn on|bring up|bring back|open|see|get|add) (?:me )?(?:the |some |all |all the |those |little )?)?(?:numbers?|number labels|numbered (?:controls|buttons|labels|links)|number (?:overlay|mode))(?: (?:back|on|up|everywhere|(?:on|over|for|next to|to) "+Things+"))?") && !Is(text,"number|a number|(?:give me|open|see|get|add|display|show|show me) (?:the )?number") ||
        Is(text,"bring (?:the |those |these )?numbers (?:back|up)|number (?:all )?(?:the |all |these )?"+Things+"|(?:put|show|place|stick) (?:the |some |little |a )?numbers? (?:on|over|next to) (?:the )?"+Things+"|label (?:the |all |all the |these )?(?:buttons|controls|links|options|everything)(?: with numbers)?|what (?:are|can i (?:click|press)) (?:the numbers|by number)");
    internal static bool Hides(string text)=>Is(text,"(?:hide|clear|remove|dismiss|close|drop|lose|kill|get rid of|turn off|take off|take away|no more) (?:the |all |all the |those |these )?numbers?|(?:hide|turn|take|put) (?:the |those |these )?numbers (?:off|away|down)|numbers (?:off|away)|(?:i m |we re )?done with (?:the )?numbers");
    /// <summary>1 for the next page of numbers, -1 for the one before, 0 for anything else.</summary>
    internal static int Turns(string text)=>Is(text,"(?:(?:show |give )?(?:me )?(?:the )?(?:more|next|other|further)(?: numbers)?|(?:the )?next page|(?:show |give )?(?:me )?(?:the )?rest(?: of (?:the numbers|them))?|not there|none of (?:them|these|those))")?1:
        Is(text,"(?:show )?(?:me )?(?:the )?previous(?: numbers| page)?|(?:the )?numbers before|(?:the )?(?:first|last) numbers|back to the (?:first|last) numbers|go back to the numbers before")?-1:0;

    static readonly string[] ordinals="first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|eleventh|twelfth|thirteenth|fourteenth|fifteenth|sixteenth|seventeenth|eighteenth|nineteenth|twentieth".Split('|');
    /// <summary>"Twenty one", "21", "a hundred and five". Only a whole number.</summary>
    internal static int? Value(string words)
    {
        words=words.Trim();
        if(Regex.Match(words,@"^(?:a|one) hundred(?: (?:and )?(?<rest>.+))?$") is {Success:true} m)
            return !m.Groups["rest"].Success?100:Value(m.Groups["rest"].Value) is >0 and <100 and var rest?100+rest:null;
        if(!Regex.IsMatch(words,@"^(?:\d{1,3}|[a-z]+(?: [a-z]+)?)$"))return null;
        return Actions.SpokenNumber(words) is >=1 and <=999 and var n?n:null;
    }
    /// <summary>The number that was picked and what to do with it: "click", "double" or "right". The whole sentence must say only that.</summary>
    internal static (int Number,string Act)? Pick(string text)
    {
        if(text.Length>60 || text.IndexOfAny(['%',':','/','+','=','$','€','£'])>=0 || Regex.IsMatch(text,@"(?i)\bper ?cent\b") || Regex.IsMatch(text,@"\d[.,]\d|[-−]\d"))return null;
        var m=Regex.Match(Plain(text),"^"+Polite+@"(?:(?<double>double ?(?:click|tap))|(?<right>(?:right|write) ?click)|click|select|tap|choose|pick|press|hit|push|go to|go for|use|open|check|tick|activate|focus)?(?: on)?(?: ?(?<the>the )?(?<word>number|option|button|link|item|label|#) ?| ?(?<the>the )| )?(?<n>.+?)(?: (?:button|link))?"+After+"$",RegexOptions.CultureInvariant);
        if(!m.Success)return null;
        string words=m.Groups["n"].Value.Trim(),act=m.Groups["double"].Success?"double":m.Groups["right"].Success?"right":"click";
        int? n=m.Groups["the"].Success && m.Groups["word"].Value=="" && words=="one"?null:Value(words); // "The one" is no number.
        // After "number" these can only be what they sound like. Alone they are little words, and nothing is pressed for them.
        if(n==null && m.Groups["word"].Value is "number")n=words switch{"to" or "too"=>2,"for" or "fore"=>4,"ate"=>8,"won"=>1,"sex" or "sicks"=>6,"tree"=>3,"tin"=>10,_=>null};
        // "The seventh one", never "a second" or "first".
        if(n==null && Regex.IsMatch(Plain(text),@"\bthe \w+ (?:one|button|link)\b") && Array.IndexOf(ordinals,Regex.Replace(words,"^the | one$","")) is >=0 and var at)n=at+1;
        return n is {} number?(number,act):null;
    }
    /// <summary>Words that belong to the numbers while they are shown.</summary>
    internal static bool Board(string text)=>Hides(text) || Turns(text)!=0 || Pick(text)!=null;

    /// <summary>What gets a number, as places in the list. The picture inside a button is no second thing to press, nor is a frame that is as large as its link.</summary>
    internal static List<int> Worth(IReadOnlyList<(string Kind,Rectangle Box)> all)
    {
        static int Rank(string kind)=>kind switch{"Image"=>0,"ListItem" or "TreeItem"=>1,_=>2};
        static long Size(Rectangle r)=>(long)r.Width*r.Height;
        var keep=new List<int>();
        for(int i=0;i<all.Count;i++){
            var (kind,box)=all[i];bool drop=false;
            for(int j=0;j<all.Count && !drop;j++){
                if(i==j)continue;
                var (other,around)=all[j];
                var both=Rectangle.Intersect(box,around);
                bool same=Size(both)*100>=85*Math.Max(Size(box),Size(around));
                drop=same && (Rank(other)>Rank(kind) || Rank(other)==Rank(kind) && j<i) ||
                    kind=="Image" && Rank(other)>0 && Size(both)*100>=90*Size(box) && Size(around)<=Size(box)*12;
            }
            if(!drop)keep.Add(i);
        }
        return keep;
    }
    /// <summary>Where the numbers stand: at a corner of their control, never on each other, inside the window.</summary>
    internal static Rectangle[] Spots(Rectangle area,IReadOnlyList<Rectangle> controls,Func<int,Size> size)
    {
        var used=new List<Rectangle>();var spots=new Rectangle[controls.Count];
        for(int i=0;i<controls.Count;i++){
            var r=controls[i];var s=size(i);int w=s.Width,h=s.Height;
            Rectangle At(int x,int y)=>new(Math.Clamp(x,area.Left,Math.Max(area.Left,area.Right-w)),Math.Clamp(y,area.Top,Math.Max(area.Top,area.Bottom-h)),w,h);
            int cx=r.Left+(r.Width-w)/2,cy=r.Top+(r.Height-h)/2;
            Rectangle[] tries=[At(r.Left-w/2,r.Top-h/2),At(r.Left-w/2,r.Bottom-h/2),At(r.Right-w/2,r.Top-h/2),At(r.Right-w/2,r.Bottom-h/2),At(r.Left-w,cy),At(r.Right,cy),At(cx,r.Top-h),At(cx,r.Bottom),At(cx,cy)];
            // One that hides the middle of another control would look like that one's number.
            long Cost(Rectangle at,int k)=>used.Any(u=>u.IntersectsWith(at))?1000000:k+controls.Where((c,j)=>j!=i).Sum(c=>{var over=Rectangle.Intersect(at,c);return over.IsEmpty || c.Contains(r)?0L:200L*over.Width*over.Height/Math.Max(1,w*h);});
            var best=tries.Select((at,k)=>(At:at,Cost:Cost(at,k))).MinBy(x=>x.Cost);
            if(best.Cost>=1000000)
                for(int ring=1;ring<=12 && best.Cost>=1000000;ring++)
                    for(int dx=-ring;dx<=ring && best.Cost>=1000000;dx++)
                        foreach(int dy in Math.Abs(dx)==ring?Enumerable.Range(-ring,2*ring+1):[-ring,ring])
                            if(At(tries[0].X+dx*(w/2+1),tries[0].Y+dy*(h/2+1)) is var free && !used.Any(u=>u.IntersectsWith(free))){best=(free,0);break;}
            used.Add(best.At);spots[i]=best.At;
        }
        return spots;
    }
}
