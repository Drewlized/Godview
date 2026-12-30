using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>One thing on screen that fits the words. Near: how close the name is, 4 is exact. Lasting: it can send, buy, delete or close. Leads: where a link goes. Group and Row: the words around it.</summary>
internal sealed record Candidate(string Name,string Kind,Rectangle Box,int Near=4,bool Lasting=false,string Leads="",string Group="",string Row="",bool InFront=false,bool Focused=false);
/// <summary>What is known besides the words: the pointer, the last thing that was used, and the window.</summary>
internal sealed record ChoiceClues(string Words,Point? Pointer,Rectangle? LastUsed,Rectangle Window,double Scale=1);
/// <summary>Order: best first. Sure: the first one is clearly meant. Otherwise Question names it, for a yes or no.</summary>
internal sealed record Picked(int[] Order,bool Sure,string Question);

/// <summary>
/// Chooses between things with the same or a similar name, so the person isn't asked for a number.
/// A choice that could send, buy, delete or close something is never a guess: it is always asked by name.
/// </summary>
internal static class BestChoice
{
    const int Clear=3;
    internal static Picked Pick(IReadOnlyList<Candidate> all,ChoiceClues clues)
    {
        if(all.Count==0)return new([],false,"");
        // One thing is often listed twice: a card and the link in it, or two links to one page.
        var kept=new List<int>();
        foreach(int i in Enumerable.Range(0,all.Count).OrderByDescending(i=>Kind(all[i],clues.Words))
            .ThenByDescending(i=>all.Any(o=>o!=all[i] && Area(o.Box)>Area(all[i].Box) && o.Box.Contains(all[i].Box))).ThenBy(i=>all[i].Box.Top).ThenBy(i=>i))
            if(!kept.Any(k=>Same(all[k],all[i])))kept.Add(i);
        var score=kept.ToDictionary(i=>i,i=>Score(i,kept,all,clues));
        // The keyboard focus only says which one to ask about first. Windows puts it on a button by itself, so it never decides
        // between two equal ones.
        var order=kept.OrderByDescending(i=>score[i]+(all[i].Focused?1:0)).ThenBy(i=>all[i].Box.Top/12).ThenBy(i=>all[i].Box.Left).ToArray();
        if(order.Length==1)return new(order,true,Question(order[0],order,all,clues));
        bool sure=score[order[0]]-order.Skip(1).Max(i=>score[i])>=Clear && !order.Any(i=>all[i].Lasting);
        return new(order,sure,Question(order[0],order,all,clues));
    }
    static long Area(Rectangle r)=>(long)r.Width*r.Height;
    static bool Same(Candidate a,Candidate b)
    {
        // Two buttons can do different things, so only links that go to one place are the same.
        if(a.Leads.Length>0 && b.Leads.Length>0)return a.Leads==b.Leads;
        if(a.Name!=b.Name)return false;
        var both=Rectangle.Intersect(a.Box,b.Box);
        long small=Math.Min(Area(a.Box),Area(b.Box));
        // Same name, and nearly the same place.
        return small>0 && Area(both)>=small*7/10 && Area(both)*3>=Math.Max(Area(a.Box),Area(b.Box));
    }
    static int Kind(Candidate c,string words)
    {
        string kind=c.Kind;
        if(kind=="Text")return -3; // A caption, not the control.
        if(Regex.IsMatch(words,@"(?i)\b(?:type|write|enter|fill|field|box)\b") && kind is "Edit" or "ComboBox")return 6;
        if(Regex.IsMatch(words,@"(?i)\btab\b") && kind=="TabItem")return 6;
        if(Regex.IsMatch(words,@"(?i)\b(?:click|press|tap|hit|push)\b") || !Regex.IsMatch(words,@"(?i)\b(?:open|go to|select|choose|pick)\b"))
            return kind is "Button" or "MenuItem" or "Hyperlink" or "TabItem"?3:kind is "CheckBox" or "RadioButton" or "ComboBox" or "Edit"?2:0;
        return kind is "Hyperlink" or "MenuItem" or "TabItem" or "Button" or "ListItem" or "TreeItem" or "DataItem"?3:0;
    }
    static double Score(int at,List<int> kept,IReadOnlyList<Candidate> all,ChoiceClues clues)
    {
        var c=all[at];
        double score=c.Near*3+(c.Near==4?1:0)+Kind(c,clues.Words);
        // "Save" fits "Save file" better than "Save a copy to the cloud".
        if(c.Near<4)score+=Math.Min(2,2.0*NameLength(clues.Words)/Math.Max(1,c.Name.Length));
        if(c.InFront)score+=5; // An open menu or a dialog is what the person looks at.
        // Of two open dialogs, the one with the keyboard focus is on top. Inside one dialog it says nothing.
        if(c.InFront && c.Focused && c.Group.Length>0 && !kept.Any(i=>i!=at && all[i].InFront && all[i].Group==c.Group))score+=3;
        if(clues.Pointer is {} p)score+=Closest(at,kept,all,p,clues.Scale,6,3,90);
        if(clues.LastUsed is {} last){
            var centre=new Point(last.Left+last.Width/2,last.Top+last.Height/2);
            // "Click Edit" after something was used in that row means the Edit in the same row.
            bool Row(int i)=>Math.Abs(all[i].Box.Top+all[i].Box.Height/2-centre.Y)<=Math.Max(14*clues.Scale,Math.Max(all[i].Box.Height,last.Height)/2.0);
            if(Row(at) && kept.Count(Row)==1)score+=3;
            else if(!kept.Any(Row))score+=Closest(at,kept,all,centre,clues.Scale,3,3,140);
        }
        return score;
    }
    static int NameLength(string words)=>Math.Max(1,Regex.Replace(words,@"(?i)^(?:please |can you |just )*(?:click|press|tap|hit|open|select|choose|pick|go to)(?: on)? (?:the )?","").Length);
    // Points only count when one candidate is clearly nearer than all the others.
    static double Closest(int at,List<int> kept,IReadOnlyList<Candidate> all,Point p,double scale,double inside,double near,double reach)
    {
        double Gap(int i){
            var r=all[i].Box;
            double x=Math.Max(0,Math.Max(r.Left-p.X,p.X-r.Right)),y=Math.Max(0,Math.Max(r.Top-p.Y,p.Y-r.Bottom));
            return Math.Sqrt(x*x+y*y);
        }
        double mine=Gap(at),next=kept.Where(i=>i!=at).Select(Gap).DefaultIfEmpty(double.MaxValue).Min();
        if(mine==0)return next>0?inside:0;
        return mine<=reach*scale && next>=mine*2.5 && next-mine>=40*scale?near:0;
    }

    // ---- The question ----

    static readonly Dictionary<string,string> nouns=new(){["Button"]="button",["Hyperlink"]="link",["TabItem"]="tab",["MenuItem"]="menu item",["Edit"]="field",["ComboBox"]="list",["CheckBox"]="checkbox",["RadioButton"]="option",["Image"]="picture"};
    internal static string Short(string name,int most=48)
    {
        name=Regex.Replace(name,@"\s+"," ").Trim().Trim('“','”','"');
        return name.Length<=most?name:name[..(most-1)].TrimEnd()+"…";
    }
    internal static string Question(int at,int[] order,IReadOnlyList<Candidate> all,ChoiceClues clues)
    {
        var c=all[at];
        string name=Short(c.Name),noun=nouns.GetValueOrDefault(c.Kind,"");
        var others=order.Where(i=>i!=at).Select(i=>all[i]).ToArray();
        string the=name.Length>0?"“"+name+"”":noun.Length>0?"the "+noun:"this one";
        if(others.All(o=>!Short(o.Name).Equals(name,StringComparison.OrdinalIgnoreCase)) && name.Length>0)return the+"?";
        var twins=others.Where(o=>Short(o.Name).Equals(name,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(noun.Length>0 && twins.All(o=>o.Kind!=c.Kind))return "The "+the+" "+noun+"?";
        if(c.Group.Length>0 && twins.All(o=>!o.Group.Equals(c.Group,StringComparison.OrdinalIgnoreCase)))return "The "+the+" in "+Inside(c.Group)+"?";
        if(c.Row.Length>0 && twins.All(o=>!o.Row.Equals(c.Row,StringComparison.OrdinalIgnoreCase)))return "The "+the+" next to “"+Short(c.Row,40)+"”?";
        return "The "+the+" "+Place(c.Box,twins.Select(t=>t.Box).ToArray(),clues)+"?";
    }
    static string Inside(string group)=>group.ToLowerInvariant() is "toolbar" or "menu" or "dialog" or "status bar" or "sidebar"?"the "+group.ToLowerInvariant():"“"+Short(group,40)+"”";
    static string Place(Rectangle box,Rectangle[] twins,ChoiceClues clues)
    {
        int X(Rectangle r)=>r.Left+r.Width/2;
        int Y(Rectangle r)=>r.Top+r.Height/2;
        double gap=18*clues.Scale;
        if(twins.All(t=>Y(t)-Y(box)>gap))return "at the top";
        if(twins.All(t=>Y(box)-Y(t)>gap))return "at the bottom";
        if(twins.All(t=>X(t)-X(box)>gap))return "on the left";
        if(twins.All(t=>X(box)-X(t)>gap))return "on the right";
        int above=twins.Count(t=>Y(box)-Y(t)>gap);
        string[] order=["first","second","third","fourth","fifth","sixth","seventh","eighth"];
        if(twins.All(t=>Math.Abs(Y(t)-Y(box))>gap))return above<order.Length?"that is "+order[above]+" from the top":"with the arrow";
        return "with the arrow";
    }

    // ---- The answer ----

    static readonly Regex undone=new(@"^(?:save(?: (?:as|all|file|changes|draft|copy|a copy|now))?|download(?: (?:now|all|file))?|cancel|apply|ok(?:ay)?|share|copy|export|print)$",RegexOptions.CultureInvariant);
    /// <summary>These ask before they are used, but a wrong one does no harm. So the clearly best one may be offered.</summary>
    internal static bool Harmless(string label)=>undone.IsMatch(Regex.Replace(label.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim());

    internal enum Reply{None,Yes,No,Other}
    static readonly Regex yes=new(@"^(?:yes|yeah|yep|yup|ya|sure|correct|right|exactly|perfect|okay|ok|that one|that s (?:it|the one|right)|this one|do it|go ahead|click it)(?! click)(?: (?:yes|yeah|please|that one|that s it|that s the one|do it|go ahead|click it|click that|the one|one|right|thanks|exactly))*$",RegexOptions.CultureInvariant);
    static readonly Regex other=new(@"^(?:(?:no|nope|nah) )?(?:the |try the |i (?:mean|meant|want) the |click the |not that one the )?other(?: one)?(?: please)?$",RegexOptions.CultureInvariant);
    static readonly Regex no=new(@"^(?:no|nope|nah|wrong|not that|next one|another one|wrong one)(?: (?:no|not that|not that one|that one|one|wrong|the wrong one|next|next one))*$",RegexOptions.CultureInvariant);
    /// <summary>The answer to the open question: yes, no, the other one, or one named by its place.</summary>
    internal static (Reply Reply,int? Named) Read(string words,int[] order,int at,Candidate[] all,ChoiceClues clues)
    {
        var reply=Answer(words);var named=Named(words,order,all);
        // "The Save on the left?" and "right": the side is meant, not a yes. "Yes, right" is still a yes.
        bool side=Regex.IsMatch(Question(order[at],order[at..],all,clues),@" on the (?:left|right)\?$") && !Regex.IsMatch(words,@"(?i)^\W*(?:yes|yeah|yep|yup)\W+right\W*$");
        return named!=null && (side || reply==Reply.None)?(Reply.None,named):(reply,null);
    }
    /// <summary>A short answer to the question. Anything longer is a request of its own.</summary>
    internal static Reply Answer(string words)
    {
        string said=Regex.Replace(words.ToLowerInvariant().Replace("’"," ").Replace("'"," "),@"[^\p{L}\p{N}]+"," ").Trim();
        said=Regex.Replace(said,@"^(?:(?:um+|uh+|hey|orbit|godview|oh|well) )+","");
        return said.Length is 0 or >48?Reply.None:other.IsMatch(said)?Reply.Other:yes.IsMatch(said)?Reply.Yes:no.IsMatch(said)?Reply.No:Reply.None;
    }
    /// <summary>"The top one", "the one in the toolbar", "the left one": names one of the others.</summary>
    internal static int? Named(string words,int[] order,IReadOnlyList<Candidate> all)
    {
        string said=Regex.Replace(words.ToLowerInvariant().Replace("’"," ").Replace("'"," "),@"[^\p{L}\p{N}]+"," ").Trim();
        if(said.Length>70 || order.Length<2)return null;
        // Only these words may stand around a place. "Don't click the left one" or "delete the left one" is a request of its own.
        bool the=Regex.IsMatch(said,@"\bthe\b"),opens=Regex.IsMatch(said,@"\bopen\b");
        string noun=Regex.Match(said,@"\b(?:button|link)\b").Value;
        said=Regex.Replace(said,@"^(?:(?:no|nope|yes|yeah|um+|uh+|i mean|i meant|i want|it s|not that one|click|open) )*(?:the )?","");
        said=Regex.Replace(said,@" (?:please|thanks)$","");
        // "Open the first link" is a request of its own, and a link is no answer when the question is about buttons.
        if(noun.Length>0 && (opens || order.Any(i=>all[i].Kind!=(noun=="link"?"Hyperlink":"Button"))))return null;
        int? Only(Func<Rectangle,int> edge){
            var ranked=order.OrderBy(i=>edge(all[i].Box)).ToArray();
            return Math.Abs(edge(all[ranked[0]].Box)-edge(all[ranked[1]].Box))>10?ranked[0]:null;
        }
        var match=Regex.Match(said,@"^(?:(?:one|button|link) )?(?:(?:on|at) the )?(top|upper|first|bottom|lower|last|left|right)(?: (?:one|button|link|side))?$");
        if(match.Success)
            return match.Groups[1].Value switch{"top" or "upper" or "first"=>Only(r=>r.Top),"bottom" or "lower" or "last"=>Only(r=>-r.Bottom),"left"=>Only(r=>r.Left),_=>Only(r=>-r.Right)};
        string Plain(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
        match=Regex.Match(said,@"^(?:one |button |link )?(?:in|next to|beside|from|for) (?:the )?(?<at>.+?)(?: one)?$|^(?<at>.+) one$");
        if(!match.Success || match.Groups["at"].Value is not {Length:>2} at)return null;
        // "Delete one" is a request, even beside a row called "Delete old mail".
        if(!the && match.Groups["at"].Value is var bare && all.Where((_,i)=>order.Contains(i)).All(c=>Plain(c.Group)!=bare && Plain(c.Row)!=bare || Desktop.LastingEffect(bare)) && !Regex.IsMatch(said,@"^one "))return null;
        // The whole name of the place, or its first words.
        var hits=order.Where(i=>new[]{all[i].Group,all[i].Row}.Any(t=>(Plain(t)+" ").StartsWith(at+" ",StringComparison.Ordinal))).ToArray();
        return hits.Length==1?hits[0]:null;
    }
}
