using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

/// <summary>
/// What belongs to whom. It learns pairs that the window shows side by side, such as a name with a thing under it, keeps
/// them when they are gone, and takes changes that a voice asks for. It only ever answers with one of the buttons on
/// screen, and with none when it isn't sure.
/// </summary>
internal sealed class PairMemory
{
    /// <summary>The first word is what was shown. The others are what a voice said about it later, newest last.</summary>
    readonly Dictionary<string,(string Shown,List<string> Now)> pairs=new();
    readonly List<(long From,long To,string[] Names)> called=new();
    HashSet<(string,string)> onBoard=[];
    internal Action<string>? Note;
    internal int Count=>pairs.Count;

    static List<LiveControl> Texts(IReadOnlyList<LiveControl> items){
        var press=items.Where(i=>i.Pressable).Select(i=>i.Place).ToList();
        var texts=new List<LiveControl>();
        foreach(var t in items){
            if(t.Kind!="Text" || t.Name.Trim()=="")continue;
            var middle=new Point(t.Place.X+t.Place.Width/2,t.Place.Y+t.Place.Height/2);
            // The writing on a button is the button. A heading and the words in it are one text.
            if(press.Any(p=>p.Contains(middle)) || texts.Any(o=>o.Name.Trim()==t.Name.Trim() && o.Place.IntersectsWith(t.Place)))continue;
            texts.Add(t);
        }
        return texts;
    }
    /// <summary>Texts right under each other, in at least two columns that are laid out alike.</summary>
    static List<(LiveControl Name,LiveControl Thing)> Shown(List<LiveControl> texts){
        static int Middle(LiveControl t)=>t.Place.X+t.Place.Width/2;
        var free=texts.OrderBy(t=>t.Place.Y).ToList();var found=new List<(LiveControl Name,LiveControl Thing)>();
        while(free.Count>0){
            var top=free[0];free.RemoveAt(0);
            var under=free.FirstOrDefault(t=>t.Place.Y>=top.Place.Bottom-2 && Math.Abs(Middle(t)-Middle(top))<=6 && t.Place.Y-top.Place.Bottom<=6*Math.Max(top.Place.Height,12));
            if(under==null)continue;
            free.Remove(under);found.Add((top,under));
        }
        return found.Where(p=>found.Count(o=>Math.Abs((o.Thing.Place.Y-o.Name.Place.Y)-(p.Thing.Place.Y-p.Name.Place.Y))<=3
            && Math.Abs(o.Name.Place.Height-p.Name.Place.Height)<=3 && Math.Abs(o.Name.Place.Y-p.Name.Place.Y)<=3 && Math.Abs(Middle(o.Name)-Middle(p.Name))>20)>=1).ToList();
    }
    /// <summary>Takes in what the window lists now. True when it shows pairs.</summary>
    internal bool Look(IReadOnlyList<LiveControl> items,long at){
        var texts=Texts(items);var shown=Shown(texts);
        foreach(var (name,thing) in shown){
            string key=SpokenOrder.Plain(name.Name),value=thing.Name.Trim();
            // A pair that is still up is no news. A voice may have changed it meanwhile.
            if(key=="" || onBoard.Contains((key,value)))continue;
            pairs[key]=(value,[value]);Note?.Invoke($"{key} has {value}");
        }
        onBoard=shown.Select(p=>(SpokenOrder.Plain(p.Name.Name),p.Thing.Name.Trim())).ToHashSet();
        var paired=shown.SelectMany(p=>new[]{p.Name,p.Thing}).ToHashSet();
        var now=texts.Where(t=>!paired.Contains(t)).SelectMany(t=>Named(t.Name)).Distinct().Order().ToArray();
        if(called.Count>0 && called[^1].Names.SequenceEqual(now))called[^1]=called[^1] with{To=at};
        else called.Add((at,at,now));
        if(called.Count>200)called.RemoveRange(0,100);
        return shown.Count>0;
    }
    IEnumerable<string> Named(string text){
        string words=" "+SpokenOrder.Plain(text)+" ";
        return pairs.Keys.Where(k=>words.Contains(" "+k+" ",StringComparison.Ordinal));
    }
    // "Don't change it" changes nothing. A remark about something else has no thing in it that can be chosen later.
    static readonly Regex Refused=new(@"\b(?:don t|do not|dont|never|nobody|no one|without|if|unless)\b");
    static readonly Regex Swapped=new(@"\b(?:swap|swaps|swapped|switch|switched|exchange|trade|traded|change places|other way (?:a)?round)\b");
    static readonly Regex Restored=new(@"\b(?:original(?:ly)?|restore|restored|undo|back to (?:the )?(?:first|old|earlier|previous)|(?:change|put|switch|turn) (?:it|that|mine|them|this) back|as (?:it was )?before)\b");
    /// <summary>A whole sentence from the PC's sound. It can only change what belongs to a name that is known already.</summary>
    internal void Heard(LiveWords words){
        string said=SpokenOrder.Plain(words.Text);
        if(!words.Final || Refused.IsMatch(said))return;
        // Whoever is named in the sentence, or else whoever the window named while the voice spoke.
        var who=Named(said).ToArray();
        if(who.Length==0)who=called.Where(c=>c.Names.Length>0 && c.To>=words.Began-300 && c.From<=words.Began+1200)
            .OrderBy(c=>Math.Min(c.To,words.Began+1200)-Math.Max(c.From,words.Began-300)).LastOrDefault().Names??[];
        if(who.Length==2 && Swapped.IsMatch(said)){
            (pairs[who[0]],pairs[who[1]])=(pairs[who[0]] with{Now=pairs[who[1]].Now},pairs[who[1]] with{Now=pairs[who[0]].Now});
            Note?.Invoke($"{who[0]} and {who[1]} swapped");
        }
        else if(Restored.IsMatch(said)){
            foreach(string w in who)pairs[w]=pairs[w] with{Now=[pairs[w].Shown]};
            if(who.Length>0)Note?.Invoke($"{string.Join(" and ",who)} back to the first one");
        }
        else if(who.Length==1){pairs[who[0]].Now.Add(said);Note?.Invoke($"{who[0]} may have changed: {said}");}
    }
    /// <summary>The button that fits what the window shows now, and what it fits. Null when none does, or more than one.</summary>
    internal (LiveControl Button,string For)? Choose(IReadOnlyList<LiveControl> items){
        var texts=Texts(items);
        if(Shown(texts).Count>0 && !items.Any(i=>i.Pressable && i.Enabled))return null;
        // A window's own buttons, such as Minimize and Close, can be a group too. Only one group may have the answer.
        var hits=Groups(items).Select(g=>Choose(texts,g)).Where(h=>h!=null).DistinctBy(h=>h!.Value.Button).ToList();
        return hits.Count==1?hits[0]:null;
    }
    (LiveControl Button,string For)? Choose(List<LiveControl> texts,List<LiveControl> options){
        // One known name is on screen: what belongs to it?
        var asked=texts.Select(t=>SpokenOrder.Plain(t.Name)).Where(pairs.ContainsKey).Distinct().ToList();
        if(asked.Count==1)
            for(int i=pairs[asked[0]].Now.Count-1;i>=0;i--)
                if(Fits(options,pairs[asked[0]].Now[i],i==0) is {} hit)return (hit,asked[0]);
        // A sign that also stands on exactly one of the buttons.
        var signs=texts.SelectMany(t=>options.Where(o=>o.Name.Trim()==t.Name.Trim())).ToList();
        return signs.Count==1?(signs[0],signs[0].Name.Trim()):null;
    }
    /// <summary>Several buttons of about one size that can be pressed.</summary>
    static IEnumerable<List<LiveControl>> Groups(IReadOnlyList<LiveControl> items){
        var all=items.Where(i=>i.Pressable && i.Enabled && i.Name.Trim()!="" && i.Place.Width>=24 && i.Place.Height>=24).ToList();
        return all.Select(a=>all.Where(b=>Math.Abs(a.Place.Height-b.Place.Height)<=6 && Math.Abs(a.Place.Width-b.Place.Width)<=Math.Max(a.Place.Width,b.Place.Width)*2/5).ToList())
            .Where(g=>g.Count>1 && g.Select(o=>o.Name.Trim()).Distinct().Count()==g.Count);
    }
    static LiveControl? Fits(List<LiveControl> options,string value,bool shown){
        string words=SpokenOrder.Plain(value);
        var same=options.Where(o=>shown?o.Name.Trim()==value || words!="" && SpokenOrder.Plain(o.Name)==words:false).ToList();
        if(same.Count==1)return same[0];
        if(words=="" || shown)return null;
        // In a sentence the last thing named counts. A long word may be written with one letter wrong.
        var said=words.Split(' ');(int At,LiveControl Option)? best=null;bool twice=false;
        foreach(var o in options){
            var name=SpokenOrder.Plain(o.Name).Split(' ');if(name[0]=="")continue;
            for(int i=said.Length-name.Length;i>=0;i--){
                if(!name.Select((n,k)=>Close(said[i+k],n)).All(x=>x))continue;
                if(best==null || i>best.Value.At){best=(i,o);twice=false;}else if(i==best.Value.At)twice=true;
                break;
            }
        }
        return twice?null:best?.Option;
        static bool Close(string a,string b)=>a==b || a==b+"s" || b==a+"s" || b.Length>=5 && a.Length>=4 && SpokenOrder.Distance(a,b)<=1;
    }
}
internal sealed partial class LiveLoop
{
    /// <summary>Presses the button that fits the sign on screen, or what belongs to the name on screen.</summary>
    sealed class MatchSkill(LiveLoop loop):LiveSkill(loop)
    {
        readonly PairMemory memory=new(){Note=loop.note};
        long read=-1,pressedAt=-1;string pressed="";
        internal override void Heard(LiveWords words)=>memory.Heard(words);
        internal override void See(LiveFrame frame,CancellationToken token){
            var now=Loop.listed;
            if(now.At<=read || now.At<=pressedAt+20)return;
            read=now.At;
            if(memory.Look(now.Items,now.At))Loop.useful=Loop.Now;
            var choice=memory.Choose(now.Items);
            // After a press it waits until the window has moved on. If nothing happened for long, the press was lost.
            if(choice is not {} c){pressed="";return;}
            if(c.For==pressed && Loop.Now-pressedAt<1500)return;
            Loop.note?.Invoke($"for {c.For}");
            if(Loop.Click(c.Button,token)){pressed=c.For;pressedAt=Loop.Now;}
        }
    }
}
