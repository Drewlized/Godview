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
    /// <param name="Loose">The word after "next" is none of the usual ones, so only a control that fits makes it a request about the page.</param>
    internal sealed record Wish(string Name,string Turn="",string Does="",bool Loose=false);

    // Steps through what a page shows. Songs, videos, browser tabs, windows and desktops have their own routes.
    static readonly Regex Turning=new(@"^(?:(?:please|now|just|okay|ok|and|more) )*(?:(?:go|jump|skip|move|turn|flip|take me|get me|bring me)(?: (?:on|over))? to |(?:open|show(?: me)?|see|click(?: on)?|press) )?(?:the )?(?<t>next|previous|prev) (?<w>(?:\w+ )?(?:page|topic|chapter|section|article|lesson|post|story|result|results|image|picture|photo|slide|step|unit|part|entry|question|item|product|week|month|day|year))(?: of (?:the |these |those |my )?\w+(?: \w+)?)?(?: (?:please|now|here|for me))*$",Options);

    // Any other thing a page can show one after another: a comic, a recipe, a listing. With a verb, because "next time" is no request.
    static readonly Regex TurningAny=new(@"^(?:(?:please|now|just|okay|ok|and) )*(?:go|jump|skip|move|turn|flip|take me|get me|bring me|show(?: me)?|open|see|click(?: on)?|press)(?: (?:on|over|back))?(?: to)? the (?<t>next|previous|prev) (?!(?:song|track|video|clip|episode|movie|film|tab|window|desktop|app|program|display|screen|monitor|time|one|thing|call|meeting|line|word|paragraph)s?\b)(?<w>\w+)(?: (?:please|now|here|for me))*$",Options);
    // "The book called A Light in the Attic" names it by what comes after. Files, folders and programs have their own ways.
    static readonly Regex Called=new(@"^(?!(?:\w+ )?(?:file|folder|app|application|program|document|window|note|playlist|song|video)\b)(?:\w+ ){1,3}(?:called|named|titled|labell?ed|that says|that reads) (?=\S)",Options);
    // A box that came up over the page. "Close the window" alone is the window.
    static readonly Regex Dismissing=new(@"^(?:(?:please|now|just|okay|ok|and|can you|could you|would you) )*(?:close|dismiss|hide|shut|exit|remove|get rid of|x out(?: of)?|click away)(?: out of)? (?:the|this|that|these|those|my|all the)? ?(?:(?:\w+ ){0,2}(?:pop ?ups?|overlay|modal|dialog(?:ue)?(?: box)?|banner|lightbox)|(?:\w+ ){0,2}(?:window|box|thing|message|notice|ad|panel|card|screen)(?: (?:that|which))?(?: (?:just|has|had))* (?:came|come|popped|showed|shown|opened|appeared|jumped)(?: up)?)(?: (?:with|using|by) (?:the )?(?:little |small )?(?:x|cross|close button|x button)(?: (?:in|at|on) the \w+(?: \w+)?)?| (?:on|over|in front of) (?:the|this) (?:page|site|website))?(?: (?:please|now|for me))*$",Options);
    /// <summary>The words say that something of the page is meant. Without them GODVIEW's own answers come before a name that nobody sees.</summary>
    internal static bool OfPage(string q)=>Regex.IsMatch(Actions.CommandText(q),@"\b(?:(?:web ?)?page|site|website|article|section|heading|chapter|link|button)\b",Options);
    /// <summary>"Close the window that came up", "get rid of this pop-up": a box over the page, not the window of the browser.</summary>
    internal static bool Dismisses(string q)=>q.Length<=120 && !Intent.IsDiscussion(q) && Dismissing.IsMatch(Regex.Replace(Actions.CommandText(q),@"[^\p{L}\p{N}]+"," ").Trim());
    /// <summary>A button that only puts such a box away. "Close account" is none.</summary>
    internal static bool PutsAway(string kind,string label)=>kind is "Button" or "Hyperlink" && Regex.IsMatch(label.Trim(),@"^(?:close|dismiss|no,? thanks|no thank you|not now|maybe later|skip|x|×|✕|✖|(?:close|dismiss|hide) (?:this |the )?(?:dialog|modal|pop-?up|message|banner|window|overlay|notification|ad|box|panel))$",Options);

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
        if(TurningAny.Match(said) is {Success:true} any)return new(any.Groups["w"].Value.ToLowerInvariant(),any.Groups["t"].Value.StartsWith("n",StringComparison.OrdinalIgnoreCase)?"next":"previous",Loose:true);
        if(Desktop.NamedView(q) is not {Length:>=3} name)return null;
        return Called.Replace(name,"") is {Length:>=3} called?new(called):new(name);
    }

    /// <summary>The request opens something by its name, and this program or website is called something else: Paint for "open small tent".
    /// What only describes a program ("something to draw with", "my mail app") still gets its question.</summary>
    internal static bool Stranger(string asked,string app)=>Desktop.NamedView(asked) is {Length:>2} name &&
        !Regex.IsMatch(name,@"\b(?:something|anything|things?|programs?|apps?|applications?|software|tools?|editors?|players?|browsers?|viewers?|websites?|sites?|e?mails?|inbox|spreadsheets?|documents?|presentations?|slides|notes?|calendars?|music|cameras?|chats?|messages?|photos?|pictures?|drawings?)\b",Options) &&
        !Alike(name,app) && SecondCheck.Examine(asked,new("open",app)).Why=="untraced";
    // One word can be a short or an older name ("insta", "twitter"), and a misheard name still sounds like it: "fort night".
    static bool Alike(string name,string app)
    {
        string a=Regex.Replace(name.ToLowerInvariant(),@"[^\p{L}\p{N}]",""),b=Regex.Replace(app.ToLowerInvariant(),@"[^\p{L}\p{N}]","");
        if(!name.Trim().Contains(' ') || a.Length==0 || b.Length==0)return true;
        return SecondCheck.Distance(a,b)*2<=Math.Max(a.Length,b.Length);
    }

    internal static bool OfTime(string name)=>Regex.IsMatch(name,@"\b(?:day|week|month|year)$",Options);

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
        return wish.Name.Contains(' ') && !QuickPlaces.Known(wish.Name) && words.Split(' ').Length-wish.Name.Split(' ').Length is var more &&
            (more<=6 && words.StartsWith(wish.Name+" ",StringComparison.Ordinal) || more<=2 && words.EndsWith(" "+wish.Name,StringComparison.Ordinal))?1:0; // A product: "Small Tent, green, for two people".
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
    internal static bool ShownHere(IntPtr h,HereFirst.Wish wish,bool tab,CancellationToken token,string q="")
    {
        if(h==IntPtr.Zero)return false;
        try{
            Inspect(h,token);
            var view=RequireView(h);
            var strip=new List<string>();var page=new List<(string,string)>();
            bool browser=Browser(h);
            var doc=browser && view.Items.Any(i=>i.Kind=="TabItem")?VisiblePage(AutomationElement.FromHandle(h))?.Current.BoundingRectangle:null;
            foreach(var i in view.Items){
                // The browser's own tabs stand beside the page, never in it.
                if(browser && i.Kind=="TabItem" && (doc is not {} d || !d.Contains(new System.Windows.Point(i.Rect.Left+i.Rect.Width/2,i.Rect.Top+i.Rect.Height/2))))strip.Add(i.Label);
                else page.Add((i.Kind,Named(i)));
            }
            // Exactly that name further down the page counts as well. It is brought into view later.
            return HereFirst.Here(wish,tab,page,strip) || q!="" && !tab && browser && OutOfView(h,q,token) is {Best:9};
        }
        catch(OperationCanceledException){throw;}
        catch(Exception){return false;} // A window that can't be read changes nothing about the way.
    }
}

public static partial class Desktop
{
    /// <summary>Whether the page has a button that puts a box away. It only looks.</summary>
    internal static bool CanPutAway(IntPtr h,CancellationToken token)
    {
        if(!Browser(h))return false;
        try{Inspect(h,token);var view=RequireView(h);return view.Items.Take(view.InPage).Any(i=>HereFirst.PutsAway(i.Kind,Named(i)));}
        catch(OperationCanceledException){throw;}
        catch(Exception){return false;}
    }
}

public partial class Popup
{
    /// <summary>"Close the window that came up" and "submit it" when nothing else knew what to do: the page in front has the button. Null: on as before.</summary>
    async Task<string?> PageButtonTurn(string q,IntPtr target,CancellationToken token,int traceId)
    {
        if(target==0 || Navigate.IsChecked!=true || !PickControl.Possible(q))return null;
        bool here=HereFirst.Dismisses(q)?await Task.Run(()=>Desktop.CanPutAway(target,token),token):CarryOn.Send(q).Sure && await Task.Run(()=>Desktop.Browser(target),token);
        if(!here)return null;
        Flow(traceId,"a button of the page in front");
        Attach(2);
        return await Operate(q,target,token,traceId);
    }
    /// <summary>The answer when the window in front has what was named. Null: the request goes on as before.</summary>
    string partShown=""; // The request that names a part of the page in front, while it is carried out. No skill of the browser takes it.
    async Task<string?> HereTurn(string q,HereFirst.Wish? wish,bool tab,IntPtr target,CancellationToken token,int traceId,bool far=false)
    {
        if(wish==null || target==0 || Navigate.IsChecked!=true || Desktop.Destination(q)!=null)return null;
        var looking=Task.Run(()=>Desktop.ShownHere(target,wish,tab,token,far || HereFirst.OfPage(q)?q:""),token);
        bool here;
        try{here=await looking.WaitAsync(TimeSpan.FromMilliseconds(1500),token);}
        catch(TimeoutException){return null;}
        // A page is turned at its end, which can be out of view. That is still no small talk.
        bool part=HereFirst.Part(q)!=null;
        // "Next week" can be the person's own calendar, so a day, a week, a month or a year has to be there.
        if(!here && !(wish.Turn!="" && !HereFirst.OfTime(wish.Name) && !part && !wish.Loose && await Task.Run(()=>Desktop.Browser(target),token)))return null;
        Flow(traceId,"the window in front has it");
        Attach(2);
        if(here && part)partShown=q;
        try{return await Operate(q,target,token,traceId);}
        finally{partShown="";}
    }
}
