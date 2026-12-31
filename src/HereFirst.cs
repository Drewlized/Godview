using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>
/// "Next page", "open the issues tab", "take me to the programming language": what the window in front shows comes before small talk,
/// browser tabs and directions. This only decides the way. The ordinary way for a click then finds the control, with every check it has.
/// </summary>
internal static class HereFirst
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    /// <param name="Name">What was named, without the verb and without "tab" or "section".</param>
    /// <param name="Turn">"next" or "previous" for a step through pages, otherwise "".</param>
    /// <param name="Does">What the named tool should do, when another control name says the same: "zoom in".</param>
    internal sealed record Wish(string Name,string Turn="",string Does="");

    // Steps through what a page shows. Songs, videos, browser tabs, windows and desktops have their own routes.
    static readonly Regex Turning=new(@"^(?:(?:please|now|just|okay|ok|and) )*(?:(?:go|jump|skip|move|turn|flip|take me|get me|bring me)(?: (?:on|over))? to |(?:open|show(?: me)?|see|click(?: on)?|press) )?(?:the )?(?<t>next|previous|prev) (?<w>(?:\w+ )?(?:page|topic|chapter|section|article|lesson|post|story|result|results|image|picture|photo|slide|step|unit|part|entry|question|item|product|week|month|day|year))(?: (?:please|now|here|for me))*$",Options);

    // "Zoom in on the map with the plus button", "go back one page of books with the previous button": the control is named as the tool.
    static readonly Regex Tool=new(@"^(?<act>.+?) (?:with|using|via|by (?:using|pressing|clicking|tapping|hitting)) (?:the |a |an |that |this )?(?<tool>(?:[\w+\-]+ ){1,4}?)(?:button|icon|link|control|sign|symbol)(?: (?:please|now|for me|on (?:this|the) (?:page|map|site)|here))*$",Options);
    static readonly Regex Zoom=new(@"^(?:(?:please|now|just|okay|ok|and|can you|could you) )*zoom (?<way>in|out)(?: (?:a bit|a little|more|further))? (?:on|of|in) (?:the|this|that) (?!(?:page|screen|text|window|browser|site|website|whole|tab|font)\b)[\w ]{2,30}?(?: (?:a bit|a little|more|please|now|for me))*$",Options);
    static readonly Regex Paging=new(@"^(?:(?:please|now|just|okay|ok|and|can you|could you) )*(?:go|move|flip|turn) (?<t>back|forward|forwards|ahead) (?:one |a |1 )?page (?:of|in|on) (?:the |these |those |my )?(?!(?:browser|tab|window|history)\b)[\w ]{2,30}?(?: (?:please|now|for me))*$",Options);

    /// <summary>A control of the page named as the tool, or a zoom or a step through something on the page. The browser's own zoom and "back" are for the words without that.</summary>
    internal static Wish? Part(string q)
    {
        if(q.Length>120 || q.Contains('?') || Intent.IsDiscussion(q) || Operator.Sequence(q) || Asked.Of(q)==Asked.Kind.Told)return null;
        string said=Regex.Replace(Actions.CommandText(q),@"[^\p{L}\p{N}]+"," ").Trim();
        if(Tool.Match(said) is {Success:true} t && !Regex.IsMatch(t.Groups["tool"].Value,@"\b(?:mouse|keyboard|power|volume|side|key|left|right|middle|browser|not|don|without)\b",Options)){
            string tool=t.Groups["tool"].Value.Trim().ToLowerInvariant(),act=t.Groups["act"].Value;
            return new(tool,"",Regex.Match(act,@"\bzoom (in|out)\b",Options) is {Success:true} z?"zoom "+z.Groups[1].Value.ToLowerInvariant():"");
        }
        if(Zoom.Match(said) is {Success:true} m)return new("zoom "+m.Groups["way"].Value.ToLowerInvariant());
        return Paging.Match(said) is {Success:true} p?new("page",p.Groups["t"].Value.StartsWith("b",StringComparison.OrdinalIgnoreCase)?"previous":"next"):null;
    }
    /// <summary>The control has just the name that was said, or the name of what it was said to do.</summary>
    internal static bool Exactly(Wish wish,string kind,string label)=>Fits(wish,kind,label)==2 || wish.Does!="" && Fits(new(wish.Does),kind,label)==2;

    /// <summary>What these words could name in the window. Null for talk, for several steps and for everything else.</summary>
    internal static Wish? Read(string q)
    {
        if(q.Length>120 || q.Contains('?') || Intent.IsDiscussion(q) || Operator.Sequence(q) || Asked.Of(q)==Asked.Kind.Told)return null;
        string said=Regex.Replace(Actions.CommandText(q),@"[^\p{L}\p{N}]+"," ").Trim();
        if(Part(q) is {} part)return part;
        if(Turning.Match(said) is {Success:true} m)return new(m.Groups["w"].Value.ToLowerInvariant(),m.Groups["t"].Value.StartsWith("n",StringComparison.OrdinalIgnoreCase)?"next":"previous");
        return Desktop.NamedView(q) is {Length:>=3} name?new(name):null;
    }

    /// <summary>How well a control fits: 2 it has that name, 1 the name is a clear part of its own, 0 it is something else.</summary>
    internal static int Fits(Wish wish,string kind,string label)
    {
        if(kind is not ("Hyperlink" or "Button" or "TabItem" or "MenuItem" or "TreeItem") || label.Length is 0 or >120)return 0;
        string words=Regex.Replace(label.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
        if(wish.Turn!=""){
            string turn=wish.Turn=="next"?"next":"(?:previous|prev)";
            // "Next", "Next page", "Next: Installing" and "Go to next page". "Next day delivery" is a page of a shop.
            if(Regex.IsMatch(words,$"^(?:(?:go to|show|see) )?(?:the )?{turn}(?: {Regex.Escape(wish.Name)})?$"))return 2;
            return Regex.IsMatch(label.Trim(),$@"^{turn}(?: {Regex.Escape(wish.Name)})?\s*[:\u2192\u203a\u00bb>|\u2013-]",Options) || !Regex.IsMatch(wish.Name,"\\b(?:day|week|month|year|item|product)$") && Regex.IsMatch(words,$"^{turn} {Regex.Escape(wish.Name)}\\b") && words.Split(' ').Length<=8?1:0;
        }
        // "The main page" is heard as the page "main", and the link may be called "Main page".
        if(Desktop.PlaceNamed(label,wish.Name) || Regex.IsMatch(words,$"^{Regex.Escape(wish.Name)} (?:section|page|view|area|screen|panel|menu|tab)$"))return 2;
        // "Python (programming language)" for "the programming language". One word alone is in too many names.
        return wish.Name.Contains(' ') && !QuickPlaces.Known(wish.Name) && words.Split(' ').Length<=wish.Name.Split(' ').Length+2 &&
            (words.StartsWith(wish.Name+" ",StringComparison.Ordinal) || words.EndsWith(" "+wish.Name,StringComparison.Ordinal))?1:0;
    }

    /// <summary>Whether the window has what was named. For a tab, one of the browser's own with exactly that title is what was meant, unless the page shows a real tab with it.</summary>
    internal static bool Here(Wish wish,bool tab,IEnumerable<(string Kind,string Label)> page,IEnumerable<string> strip)
    {
        var hits=page.Select(c=>(c.Kind,Fit:Exactly(wish,c.Kind,c.Label)?2:Fits(wish,c.Kind,c.Label))).Where(c=>c.Fit>0).ToArray();
        if(!tab)return hits.Length>0;
        return hits.Any(c=>c.Fit==2 && c.Kind=="TabItem") || hits.Any(c=>c.Fit==2) && !strip.Any(t=>Desktop.PlaceNamed(Desktop.TabName(t),wish.Name));
    }
}

public static partial class Desktop
{
    /// <summary>Whether the window in front shows what these words name. It only looks.</summary>
    internal static bool ShownHere(IntPtr h,HereFirst.Wish wish,bool tab,CancellationToken token)
    {
        if(h==IntPtr.Zero)return false;
        try{
            Inspect(h,token);
            var view=RequireView(h);
            var strip=new List<string>();var page=new List<(string,string)>();
            bool browser=Browser(h);
            var doc=browser && view.Items.Any(i=>i.Kind=="TabItem")?Controls(AutomationElement.FromHandle(h),ControlType.Document).FirstOrDefault(x=>!x.Current.IsOffscreen)?.Current.BoundingRectangle:null;
            foreach(var i in view.Items){
                // The browser's own tabs stand beside the page, never in it.
                if(browser && i.Kind=="TabItem" && (doc is not {} d || !d.Contains(new System.Windows.Point(i.Rect.Left+i.Rect.Width/2,i.Rect.Top+i.Rect.Height/2))))strip.Add(i.Label);
                else page.Add((i.Kind,Named(i)));
            }
            return HereFirst.Here(wish,tab,page,strip);
        }
        catch(OperationCanceledException){throw;}
        catch(Exception){return false;} // A window that can't be read changes nothing about the way.
    }
}

public partial class Popup
{
    /// <summary>The answer when the window in front has what was named. Null: the request goes on as before.</summary>
    string partShown=""; // The request that names a part of the page in front, while it is carried out. No skill of the browser takes it.
    async Task<string?> HereTurn(string q,HereFirst.Wish? wish,bool tab,IntPtr target,CancellationToken token,int traceId)
    {
        if(wish==null || target==0 || Navigate.IsChecked!=true || Desktop.Destination(q)!=null)return null;
        var looking=Task.Run(()=>Desktop.ShownHere(target,wish,tab,token),token);
        bool here;
        try{here=await looking.WaitAsync(TimeSpan.FromMilliseconds(1500),token);}
        catch(TimeoutException){return null;}
        // A page is turned at its end, which can be out of view. That is still no small talk.
        bool part=HereFirst.Part(q)!=null;
        if(!here && !(wish.Turn!="" && !part && await Task.Run(()=>Desktop.Browser(target),token)))return null;
        Flow(traceId,"the window in front has it");
        Attach(2);
        if(here && part)partShown=q;
        try{return await Operate(q,target,token,traceId);}
        finally{partShown="";}
    }
}
