using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;
// "Take me to the sports section", "show me next month": the whole request is the name of one control in this window.
// The small model finds the right kind of step and then often gives the number of the control beside it.
public static partial class Desktop {
    /// <summary>The name in a request that asks to see one named place and nothing else, or "".</summary>
    internal static string NamedView(string goal){
        if(Intent.IsDiscussion(goal) || Operator.Sequence(goal) || DirectLabel(goal).Length>0)return "";
        var m=Regex.Match(Words(Actions.CommandText(goal)),
            @"^(?:please |now |just |okay |let s )*(?:open(?: up)?|show(?: me)?|let me see|(?:go|jump|head|switch|change|move|get me|take me|bring me)(?: over| back)? to|go into|bring up|pull up|view)"+
            @" (?:the |my |our )?(.+?)(?: (?:section|page|tab|view|area|screen|panel|menu))?(?: (?:in|on) (?:here|this (?:page|site|website|app|window)))?(?: (?:please|now|for me|again))*$");
        if(!m.Success)return "";
        string name=m.Groups[1].Value;
        return name.Length is <2 or >60 || Regex.IsMatch(name,@"\b(?:then|not|don t|without|except|instead|it|this|that|these|those|one|first|second|last|all)\b")?"":ControlName(name);
    }
    // The list prints where a control is, and its state, after the name in square brackets.
    internal static bool FindField(string shown)=>SearchField(Regex.Replace(shown,@"\s*\[[^\]]*\]","").Trim());
    internal static bool NamedIn(string goal,string label)=>Mentions(goal,ControlName(label));
    internal static string SpokenName(string words)=>ControlName(words);
    internal static bool PlaceNamed(string label,string name)=>ExactName(name,label);
    /// <summary>What the person is told was clicked, or "that" when the request used other words than the button.</summary>
    internal static string AskedLabel(string goal)=>DirectLabel(goal) is {Length:>0} label?label:NamedView(goal) is {Length:>0} place?place:"that";
    internal static bool FitsRequest(string goal,string label)=>SaidFit(goal,ControlName(label));
    internal static bool SaidFit(string goal,string name)=>name is "zoom to fit" or "fit to window" or "fit to page" or "fit to screen" &&
        name.Split(' ').All(w=>w=="to" || Mentions(goal,w));

    // Links whose name is an action on something, not a place to look at.
    static readonly Regex ActingLink=new(@"\b(?:add|create|new|write|compose|book|reserve|rate|review|return|renew|register|report|claim|start|edit|change|update|move|like|follow|apply|request|print|leave|enroll|complete|dismiss|copy|share|invite|mail|checkout|purchase|pay)\b");
    // The same when the name begins with it: "End membership", "Refund tickets", "Archive messages". A question is better than such a press.
    static readonly Regex ActingStart=new(@"^(?:end|pause|resume|continue|upgrade|downgrade|switch|swap|set|vote|bid|mark|archive|unarchive|message|refund|exchange|export|import|deploy|play|hide|shuffle|make|skip|snooze|reschedule|reorder|repeat|use|wake|resend|extend|convert|watch|rerun|run|launch|activate|boost|promote|pin|unpin|feature|assign|rent|hire|gift|tip|sponsor|unfollow|follow|dispute|escalate|flag|stream|pick|choose|select|build|test|generate|transfer|combine|split|duplicate|rename|replace|fix|repair|finish|stop|give|get|try|take|keep|put|ask|tell|email|text|ping|notify|rebook|check in|check out|opt)\b(?! (?:history|centre|center|board|lists?|guide|policy|rates?|results?)\b)|\b(?:public|private|as default)$");
    static readonly string[] Plain=["show","view","open","page","more","your","this","that","from","with","what","home","here","list","item","items","last","next","first","find","search","click","tab"];
    static string[] Telling(string text)=>Words(WithoutPlace(text)).Split(' ').Where(w=>w.Length>=5 && !Plain.Contains(w)).ToArray();
    static bool SameWord(string a,string b){
        var (stem,longer)=a.Length<=b.Length?(a,b):(b,a);
        // "Documentary" and "Documentaries".
        if(stem.Length>3 && stem[^1]=='y' && longer==stem[..^1]+"ies")return true;
        return longer==stem || longer.StartsWith(stem,StringComparison.Ordinal) && longer[stem.Length..] is "s" or "es" or "ed" or "ing" or "er" or "ers";
    }
    // The ways a list is ordered, in the words of a page and in the words of a person.
    static readonly (string Way,Regex Words)[] Orders=[
        ("cheap",new(@"\b(?:low(?:est)?|small(?:est)?) (?:to high|to large|first|price\w*|cost\w*)\b|\bprices? (?:low\w*|ascending|asc)\b|\bcheap(?:est|er)?\b|\blowest$")),
        ("dear",new(@"\bhigh(?:est)? (?:to low|first|price\w*|cost\w*)\b|\bprices? (?:high\w*|descending|desc)\b|\b(?:most )?expensive\b|\bhighest$")),
        ("rated",new(@"\b(?:ratings?|rated|reviews?|stars)\b")),("new",new(@"\b(?:newest|latest|most recent|recent|new arrivals)\b")),("old",new(@"\boldest\b")),
        ("liked",new(@"\b(?:popular|popularity|best ?sell\w*|most viewed|most sold)\b"))];
    static string Order(string text){
        string words=Words(text);
        var found=Orders.Where(o=>o.Words.IsMatch(words)).ToArray();
        return found.Length==1?found[0].Way:"";
    }
    /// <summary>"Sort them by lowest price" chooses "Price: low to high". Only an order in a list, and only the same way round.</summary>
    internal static bool SortChoice(string kind,string label,string goal)=>
        kind is "ListItem" or "MenuItem" or "RadioButton" or "Hyperlink" or "TabItem" or "Button" && label.Length<=40 && !LastingEffect(label) && !Intent.IsDiscussion(goal) &&
        !Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t|instead)\b") && Regex.IsMatch(Words(goal),@"\b(?:sort\w*|order(?:ed)?(?: \w+){0,4} by|arrange|rank\w*)\b") &&
        // "Best rated headphones 2026" is a title. An order has nothing but its own words.
        Regex.IsMatch(Words(label),@"^(?:(?:sort|by|price|prices|cost|low|lowest|high|highest|to|first|ascending|descending|asc|desc|cheapest|most|expensive|avg|average|customer|user|rating|ratings|rated|top|best|review|reviews|stars|newest|latest|recent|new|arrivals|oldest|popular|popularity|selling|sellers|sold|viewed|date|added|listed) ?)+$") &&
        Order(label) is {Length:>0} way && way==Order(goal);
    /// <summary>"Only show the ones with free shipping" ticks the filter "Free shipping". A filter that is on already is left alone by the caller.</summary>
    internal static bool FilterTick(string kind,string label,string goal)=>kind=="CheckBox" && !Intent.IsDiscussion(goal) && PlainTick(label,goal) && Mentions(goal,ControlName(label)) &&
        Regex.IsMatch(Words(goal),@"\b(?:(?:only|just) (?:show|see|list|the|want|those|things|items|ones)|(?:show|see|list|want)(?: me)? (?:only|just)|filter\w*|narrow|limit)\b");
    /// <summary>"Open the first result", "open the top story": the highest link on the page that is a title, not a menu word.</summary>
    internal static bool FirstAsked(string goal,string label,string[] links)=>
        !Intent.IsDiscussion(goal) && !Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t|instead)\b") && !LastingEffect(label) &&
        // A headline may say "new" or "report" somewhere. A command starts with its verb.
        !ActingLink.IsMatch(Words(label).Split(' ')[0]) &&
        Regex.IsMatch(Words(goal),@"\b(?:open|click|show|read|go to|play|watch|visit|see)\b.*\b(?:first|top) (?:search )?(?:result|story|article|headline|link|product|item|video|post|one|hit)\b") &&
        links.FirstOrDefault(l=>Words(l).Split(' ').Length>=4)==label;
    /// <summary>A link on the way to what was asked: "Track package" for "show me the tracking for the last one".
    /// Only a link, a tab or a row of a list that opens something, and only when no other control in the window shares that word.</summary>
    internal static bool OnTheWay(string kind,string label,string goal,string[] others){
        if(kind is not ("Hyperlink" or "TabItem" or "ListItem") || label.Length>(kind=="ListItem"?120:50) || LastingEffect(label) || UnclearCommand(kind,label) || ActingLink.IsMatch(Words(label)) || kind!="ListItem" && ActingStart.IsMatch(Words(label)) &&
            !(Words(label).Split(' ')[0] is "play" or "shuffle" or "continue" or "hide" && Mentions(goal,Words(label).Split(' ')[0])))return false;
        if(Intent.IsDiscussion(goal) || Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t|cancel|instead)\b"))return false;
        if(CalledOther(goal,label))return false;
        var asked=Telling(goal);
        return Telling(label).Any(w=>asked.Any(a=>SameWord(a,w)) && !others.Any(o=>Telling(o).Any(t=>SameWord(t,w))));
    }
}
internal static partial class Operator {
    /// <summary>"Find the word warranty" with a page number box and one find box in view: the find box is meant.</summary>
    internal static Match? FindBox(string goal,MatchCollection edits){
        if(!Regex.IsMatch(goal,@"(?i)\b(?:find|search|look (?:up|for)|filter)\b"))return null;
        var boxes=edits.Where(e=>Desktop.FindField(e.Groups[2].Value)).ToArray();
        return boxes.Length==1?boxes[0]:null;
    }
    /// <summary>The model presses the same button again. When one control that the person named has not been pressed yet, that is the next step.</summary>
    internal static Proposal? NamedLeft(string goal,SeenControl[] controls,System.Collections.Generic.List<string> steps){
        if(Intent.IsDiscussion(goal))return null;
        var left=controls.Where(c=>c.Kind is "Button" or "TabItem" or "MenuItem" or "Hyperlink" or "ListItem" && !c.Selected && c.Name.Length>=3 && Desktop.NamedIn(goal,c.Name) &&
            // "Go forward two months" is not the browser's own Forward.
            !Regex.IsMatch(c.Name,@"(?i)^(?:back|forward|reload|refresh|home|new tab|close|minimi[sz]e|maximi[sz]e|restore)\b") &&
            !steps.Any(s=>s.Contains("“"+c.Name+"”")) && Desktop.OrdinaryClick(c.Kind,c.Name,goal)).ToArray();
        return left.Length==1?new("click",left[0].Id.ToString(),0,0):null;
    }
    /// <summary>The model chose a control that may not be pressed. When exactly one other control fits the request's own words, it is the one beside it.</summary>
    internal static Proposal? Beside(string goal,SeenControl[] controls,System.Collections.Generic.List<string> steps){
        if(Desktop.DirectLabel(goal).Length>0)return null;
        if(NamedLeft(goal,controls,steps) is {} named)return named;
        var fits=controls.Where(c=>!c.Selected && !steps.Any(s=>s.Contains("“"+c.Name+"”")) && Desktop.OnTheWay(c.Kind,c.Name,goal,controls.Where(o=>o!=c).Select(o=>o.Name).ToArray())).ToArray();
        if(fits.Length==1)return new("click",fits[0].Id.ToString(),0,0);
        // The model gave a number beside the right one, or a menu word: "Live map" for "are there any earlier trains". The one
        // name whose every telling word was said is meant. Whether it may be pressed or asks first is still decided after this.
        var said=controls.Where(c=>!c.Selected && !WindowRisk.Harmful(c.Kind=="CheckBox"?"Button":c.Kind,c.Name) && !steps.Any(s=>s.Contains("“"+c.Name+"”")) && Desktop.AllSaid(goal,c.Name) &&
            Desktop.PickFits(c.Kind,c.Name,goal,false,null,controls.Where(o=>o!=c && o.Kind is not ("Edit" or "Document" or "Text")).Select(o=>o.Name).ToArray())).ToArray();
        return said.Length==1?new("click",said[0].Id.ToString(),0,0):null;
    }
    /// <summary>
    /// The model often plans one more press after the work is done. Before that press is refused, or made a second time,
    /// look whether everything asked for is already there. Never when the person named that control, or when it does
    /// something lasting: then it is a real open step, and "done" would be a wrong report.
    /// </summary>
    internal static bool MayBeFinished(string goal,System.Collections.Generic.List<string> steps,string step,bool allowed){
        // The same press counts as one, also when the window has another title by now.
        static string Press(string text)=>Regex.Replace(text,@"(?<=”) in [^”]*$","");
        bool Again()=>steps.Any(s=>Press(s)==Press(step));
        if(steps.Count==0 || allowed && !Again() || Desktop.LastingEffect(step))return false;
        // An Enter that may not be pressed is often the sending itself.
        if(!Again() && step.StartsWith("Press enter",StringComparison.OrdinalIgnoreCase))return false;
        var label=Regex.Match(step,@"“(.*?)”(?: in |$)");
        return !(label.Success && !Again() && Desktop.NamedIn(goal,label.Groups[1].Value));
    }
    /// <summary>The same press once more, because a number of times was asked for and it was not reached yet.</summary>
    internal static bool OnceMore(string goal,System.Collections.Generic.List<string> steps,string step)=>
        Desktop.Times(goal) is >1 and var times && Name(step) is {Length:>0} name && Desktop.AllSaid(goal,name) && !Desktop.Opposite(goal,name) && steps.Count(s=>Name(s)==name)<times;
    /// <summary>What was asked for is this one press, and it was made as often as was said.</summary>
    internal static bool PressedAsAsked(string goal,System.Collections.Generic.List<string> steps)=>steps.Count>0 && !Sequence(goal) && Name(steps[^1]) is {Length:>0} name &&
        (Desktop.WholePick(goal,name) || Desktop.Times(goal) is >1 and var times && Desktop.AllSaid(goal,name) && steps.Count(s=>Name(s)==name)>=times);
    static string Name(string step)=>Regex.Match(step,@"^Click \w+ “(.*?)”(?: in |$)").Groups[1].Value;
    /// <summary>The last step typed what the person wants to find, and no Enter came after it.</summary>
    internal static bool StartsSearch(string goal,System.Collections.Generic.List<string> steps)=>steps.Count>1 &&
        Regex.Match(steps[^1],@"^Type “(.+)” in ") is {Success:true} typed && Regex.Match(steps[^2],@"^Click (?:Edit|ComboBox) “(.+)” in ") is {Success:true} box &&
        Desktop.SearchRequested(box.Groups[1].Value,typed.Groups[1].Value,goal);
    internal const string AlreadyDone="The last action above is done and has worked. Do not choose it again. Choose the next part of the request that is still missing.";
    /// <summary>The view without the control that was just pressed, so that the model can't choose it a third time.</summary>
    internal static string Without(string view,string id)=>Regex.Replace(view,@"(?m)^"+Regex.Escape(id.TrimStart('#'))+@" .*(?:\r?\n|$)","");
    static System.Collections.Generic.List<string> Noted(System.Collections.Generic.List<string> steps,string? note)=>note==null?steps:[..steps,note];
    /// <summary>The first step without the model, when exactly one control carries the whole name that was asked for.</summary>
    internal static Proposal? NamedStep(string goal,SeenControl[] controls){
        if(Intent.IsDiscussion(goal) || Sequence(goal))return null;
        string name=Desktop.NamedView(goal);
        // "Make the page fit the window" names "Fit to window" in other words.
        var found=controls.Where(c=>name.Length>0?Desktop.PlaceNamed(c.Name,name):Desktop.FitsRequest(goal,c.Name)).ToArray();
        return found.Length==1 && !found[0].Selected && found[0].Kind is "Button" or "TabItem" or "MenuItem" or "Hyperlink" or "TreeItem" &&
            Desktop.OrdinaryClick(found[0].Kind,found[0].Name,goal)?new("click",found[0].Id.ToString(),0,0):null;
    }
}
