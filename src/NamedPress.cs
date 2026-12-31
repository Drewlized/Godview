using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>"Start recording", "use the eraser" or "turn on studio mode": a request that may be nothing but the name of a visible control.</summary>
/// <param name="Names">What the control may be called, most literal first.</param>
/// <param name="On">Whether it must end up on or off. Null when that was not said.</param>
/// <param name="Verb">The first word when it asks for the control, such as "use". Empty when only the name was said.</param>
/// <param name="Place">"Go to the community": a place that a page may have as a link.</param>
internal sealed record NamedPress(string[] Names,bool? On,string Verb,bool Place=false)
{
    const string Polite=@"(?i)(?:[,. ]+(?:please|for me|now|right now|thanks|thank you))+$";
    // Talk, answers and questions. A dialog's "Yes" is never pressed because somebody said yes.
    const string Talk=@"^(?:(?:yes|yeah|yep|no|nope|ok|okay|sure|fine|right|correct|good|great|nice|cool|perfect|awesome|thanks|thank you|hello|hi|hey|bye|goodbye|sorry|stop|cancel|undo|redo|help|again|what|wait|never ?mind|done|continue|next one|like|system)$|(?:what|who|whom|whose|why|how|when|where|which|is|are|was|were|am|do|does|did|can|could|should|would|will|have|has|had|i|i'm|you|we|he|she|they|it|it's|its|that|that's|this|these|those|there|my|if|because|maybe)\b)";
    internal static NamedPress? Read(string q)
    {
        if(q.Length>90 || q.Contains('?') || Intent.IsDiscussion(q) || Intent.MicCheck(q) || q.IndexOfAny(['"','“','”','\n','@','/','\\'])>=0)return null;
        string said=Regex.Replace(Actions.CommandText(q).Trim(' ','.','!',','),Polite,"").Trim().ToLowerInvariant().Replace('’','\'');
        if(said.Length is <2 or >60 || said.Split(' ').Length>7 || Regex.IsMatch(said,Talk) ||
           Regex.IsMatch(said,@"[,;:]|\b(?:and|then|or|but|not|don't|never|without|except|instead|if|when|because)\b") || PrivateText.Mentions(said))return null;
        var state=Regex.Match(said,@"^(?:(?:turn|switch|put) (?<way>on|off) (?:the |my )?(?<name>.+)|(?:turn|switch) (?:the |my )?(?<name>.+?) (?:back )?(?<way>on|off)|(?<way>enable|disable) (?:the |my )?(?<name>.+))$");
        if(state.Success)
            return Name(state.Groups["name"].Value)?new([state.Groups["name"].Value],state.Groups["way"].Value is "on" or "enable",""):null;
        // "Loop this song" names Loop. "Repeat that" is said to a person, so the thing must be named.
        var tune=Regex.Match(said,@"^(?:(?<name>loop|repeat|shuffle) (?:the |this |my )(?:current )?(?:song|track|music|playlist|album|video|file|queue)|(?<name>loop) it)$");
        if(tune.Success)return new([tune.Groups["name"].Value],null,"");
        // "Put this playlist on shuffle". The button may say what it would do next: "Enable shuffle".
        var mode=Regex.Match(said,@"^(?:put|set|play) (?:the |this |my )(?:current )?(?:song|track|music|playlist|album|video|queue) (?:on|to|in) (?<name>loop|repeat|shuffle)$");
        if(mode.Success){string m=mode.Groups["name"].Value;return new([m,"enable "+m,"turn on "+m,"disable "+m,"turn off "+m,"enable "+m+" one"],true,"");}
        var verb=Regex.Match(said,@"^(?<verb>open|show|bring up|go to|switch to|choose|pick|select|use|grab|get|take)(?: up)? (?:the |my )?(?<name>.+)$");
        if(!verb.Success)return Name(said)?new([said],null,""):null;
        string name=verb.Groups["name"].Value;
        return Name(name)?new([said,name],null,verb.Groups["verb"].Value,verb.Groups["verb"].Value is "go to" or "switch to" && Regex.IsMatch(said,"^(?:go|switch) to (?:the|my) ")):null;
    }
    // "It" and "this one" name nothing, and one letter is too little.
    static bool Name(string name)=>name.Length>1 && !Regex.IsMatch(name,@"^(?:it|this|that|them|these|those|one|me|all|everything|something|anything)(?: |$)");

    /// <summary>May a control of this kind be what was meant?</summary>
    internal bool Fits(string kind,bool browser)=>browser && Place?kind is "Hyperlink" or "TabItem" or "Button" or "MenuItem":On!=null?kind is "Button" or "CheckBox" or "MenuItem" or "RadioButton":
        // A page is full of everyday words, and there "open cats" is far more often a search.
        !browser && (kind is "Button" or "MenuItem" or "TabItem" ||
            kind is "CheckBox" or "RadioButton" && Verb is "" or "choose" or "pick" or "select" ||
            // Choosing a row only marks it, so "open" must not count as done there. Said alone, a row's words are talk.
            kind is "ListItem" or "TreeItem" && Verb is "go to" or "switch to" or "choose" or "pick" or "select" ||
            kind=="ComboBox" && Verb is "open" or "show");

    /// <summary>"Add this to my wishlist" is the button "Add to your wishlist". Only a request that says what to do, with everything in it that the button says.</summary>
    internal string? Whole=>On==null && Regex.IsMatch(Names[0],@"^(?:add|save|put|share|follow|report|move|pin|watch|view|show|see|find|manage|create|make|start|leave|join|clear|write|mark|upload|download|copy|edit|change|set) ") &&
        Names[0].Split(' ').Length>2 && Bare(Names[0]) is var bare && bare.Split(' ').Length>1?bare:null;
    static string Bare(string name)=>Regex.Replace(Regex.Replace(Desktop.PlainName(name),@"\b(?:this|that|it|these|the|a|an|my|your|me)\b"," ")," +"," ").Trim();
    /// <summary>The places of the controls with the wanted name. More than one means it must be asked.</summary>
    internal static int[] Find(NamedPress ask,IReadOnlyList<(string Kind,string Label)> seen,bool browser)
    {
        if(ask.Whole is {} whole){
            var same=Enumerable.Range(0,seen.Count).Where(i=>seen[i].Kind is "Button" or "MenuItem" or "Hyperlink" or "CheckBox" && Bare(seen[i].Label)==whole).ToArray();
            if(same.Length>0)return same;
        }
        foreach(string name in ask.Names){
            var hits=Enumerable.Range(0,seen.Count).Where(i=>ask.Fits(seen[i].Kind,browser) && Desktop.CalledExactly(name,seen[i].Label)).ToArray();
            if(hits.Length>0)return hits;
        }
        return [];
    }

    // Other people see or hear these programs, so recording there is not only the person's own business.
    static bool WithPeople(string process)=>Regex.IsMatch(process,@"(?i)teams|zoom|webex|slack|discord|skype|lync|meet|whatsapp|telegram|signal|viber|ringcentral|gotomeeting|jitsi|messenger|facetime|teamspeak|mumble|anydesk|teamviewer");
    const string Tune="^(?:enable |disable |turn on |turn off )?(?:shuffle|repeat|loop)$";
    /// <summary>"Enable shuffle" means that it is off now. Null when the name doesn't say.</summary>
    internal static bool? Tells(string label)=>Desktop.PlainName(label)=="enable repeat one"?true:Regex.Match(Desktop.PlainName(label),Tune) is not {Success:true} m?null:
        m.Value.StartsWith("enable ",StringComparison.Ordinal) || m.Value.StartsWith("turn on ",StringComparison.Ordinal)?false:m.Value.Contains(' ')?true:null;
    const string Recording=@"^(?:start|stop|pause|resume|unpause) (?:(?:screen|audio|video|voice|sound) )?(?:recording|replay buffer)$";
    /// <summary>A named command that can be taken back or only opens something, in a program on this PC that no one else is watching.</summary>
    internal static bool Reversible(string kind,string label,string goal,bool toggle,string process,bool web)
    {
        // Changes only what plays next, on a page as well, and the same button changes it back.
        if(kind=="Button" && Desktop.WholeName(goal,label) && Regex.IsMatch(Desktop.PlainName(label),Tune))return true;
        if(web || kind is not ("Button" or "MenuItem" or "RadioButton" or "CheckBox") || !Desktop.WholeName(goal,label) ||
           process is "applicationframehost" or "systemsettings" or "securityhealthhost" or "explorer")return false;
        string name=Desktop.PlainName(label);
        // The recording is kept when it stops, and nothing leaves the PC. Streaming, a call and a virtual camera reach others.
        if(Regex.IsMatch(name,Recording))return kind is "Button" or "MenuItem" && !WithPeople(process);
        if(Desktop.LastingEffect(label) || Desktop.UnclearCommand(kind,label) || WithPeople(process))return false;
        if(ToolButton(name,Desktop.DirectLabel(goal)))return true;
        if(kind=="Button" && Regex.IsMatch(name,@"^(?:properties|info|loop|repeat|repeat (?:one|all)|shuffle)$"))return true;
        // "Add" can also buy, invite or publish. It counts where a window follows, or where it is known to be harmless.
        if(kind=="Button" && name is ("add" or "new"))return Regex.IsMatch(label.Trim(),@"(?:…|\.\.\.)$") || process is "7zfm" or "obs64" or "notepad++";
        // A switch that shows its state is turned back the same way.
        return toggle && kind is "Button" or "MenuItem" && Desktop.PlainTick(label,goal);
    }
    // Choosing a drawing tool changes nothing yet. Some of their names are also commands, such as
    // "Move", and those count only when the word tool is there.
    static bool ToolButton(string name,string said)
    {
        string bare=Regex.Replace(name," tool$","");
        return Regex.IsMatch(bare,@"^(?:pencil|(?:paint ?|air ?)?brush|eraser|fill with colou?r|bucket fill|paint bucket|flood fill|colou?r picker|eye ?dropper|magnifier|lasso|magic wand|fuzzy select|smudge|highlighter|clone stamp)$") ||
            (bare!=name || said.EndsWith(" tool",StringComparison.Ordinal)) &&
            Regex.IsMatch(bare,@"^(?:pen|ink|text|type|fill|gradient|zoom|hand|pan|move|crop|blur|line|curve|shape|rectangle|ellipse|circle|polygon|pointer|marker|measure|path|heal|(?:(?:rectangle|rectangular|ellipse|elliptical|free|lasso|quick|by colou?r|object) )?select(?:ion)?)$");
    }
    /// <summary>"Eraser tool" is the button Eraser, and the fill tool is often called after its bucket.</summary>
    internal static bool ToolNamed(string said,string label)
    {
        if(!said.EndsWith(" tool",StringComparison.Ordinal))return false;
        string tool=said[..^5],name=Regex.Replace(label," tool$","");
        return tool.Length>1 && (name==tool || tool is "fill" or "bucket" or "paint bucket" && name is "fill with color" or "fill with colour" or "bucket fill" or "paint bucket" or "flood fill");
    }
    /// <summary>Unlisted names get a question. What pays, deletes, sends or signs in is left to the stricter route.</summary>
    internal static bool Askable(string kind,string label)=>
        !Desktop.LastingEffect(label) && !Desktop.UnclearCommand(kind,label) ||
        Regex.IsMatch(Desktop.PlainName(label),Recording+@"|^(?:record|mute|unmute|(?:start|stop) (?:streaming|virtual camera))$");
}
public static partial class Desktop
{
    internal static string PlainName(string label)=>ControlName(label);
    static string NoArticles(string name)=>Regex.Replace(name,@"\b(?:the|a|an|my) (?=\S)","");
    internal static bool CalledExactly(string said,string label)
    {
        said=Words(said);string name=ControlName(label);
        return !TooShort(said) && !TooShort(name) && (ExactName(said,label) || ExactName(ControlName(said),label) || NoArticles(said)==NoArticles(name) || NamedPress.ToolNamed(said,name));
    }
    /// <summary>True when the control asked for by name has exactly that whole name.</summary>
    internal static bool WholeName(string goal,string label)=>!SaidNot(goal) && DirectLabel(goal) is {Length:>1} said && CalledExactly(said,label);

    internal sealed record NamedControl(string Label,string Kind,AutomationElement Element,bool? On,bool Many,bool Plain);
    static bool? IsOn(AutomationElement a,string kind)
    {
        if(kind=="RadioButton")return a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s) && ((SelectionItemPattern)s).Current.IsSelected?true:null;
        if(!a.TryGetCurrentPattern(TogglePattern.Pattern,out var t))return null;
        return ((TogglePattern)t).Current.ToggleState switch{ToggleState.On=>true,ToggleState.Off=>false,_=>null};
    }
    /// <summary>One quick look at the names in a window. It presses nothing.</summary>
    internal static NamedControl? FindNamed(IntPtr h,NamedPress ask,CancellationToken token)
    {
        try{
            string process=ProcessName(Check(h));
            bool browser=Browser(h);
            if(process=="explorer" || IsIconic(h) || browser && ask.On==null && !ask.Place && ask.Whole==null)return null;
            var kinds=new[]{ControlType.Button,ControlType.MenuItem,ControlType.TabItem,ControlType.CheckBox,ControlType.RadioButton,ControlType.ListItem,ControlType.TreeItem,ControlType.ComboBox,ControlType.Hyperlink}
                .Where(k=>ask.Fits(KindOf(k),browser) || ask.Whole!=null && KindOf(k) is "Button" or "MenuItem" or "Hyperlink" or "CheckBox").Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray();
            var cache=new CacheRequest();
            cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ControlTypeProperty);
            AutomationElement[] all;
            using(cache.Activate())
                all=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                    new PropertyCondition(AutomationElement.IsEnabledProperty,true),new OrCondition(kinds))).Cast<AutomationElement>().ToArray();
            if(ask.Fits("MenuItem",browser) && ClassicMenuItems(h,cache) is {Count:>0} open)
                all=[..all.Where(a=>!open.Any(o=>Automation.Compare(a,o))),..open];
            token.ThrowIfCancellationRequested();
            var hits=NamedPress.Find(ask,all.Select(a=>(KindOf(a.Cached.ControlType),Clean(a.Cached.Name??"",300))).ToArray(),browser);
            if(hits.Length==0)return null;
            // The same link at the top and at the bottom of a page.
            if(hits.Length>1 && hits.All(i=>all[i].Cached.ControlType==ControlType.Hyperlink) && hits.Select(i=>Val(all[i])).Distinct().ToArray() is {Length:1} one && one[0]!="")hits=hits[..1];
            var found=all[hits[0]];
            string label=Clean(found.Cached.Name??"",300),kind=KindOf(found.Cached.ControlType),goal="click "+ControlName(label);
            bool toggle=found.TryGetCurrentPattern(TogglePattern.Pattern,out _);
            bool plain=OrdinaryClick(kind,label,goal,false,toggle) || kind=="CheckBox" && !browser && !PageApp(h) && PlainTick(label,goal) ||
                ClosedMenu(new(found,kind,label,default),goal) || NamedPress.Reversible(kind,label,goal,toggle,process,browser || PageApp(h));
            return new(label,kind,found,IsOn(found,kind)??NamedPress.Tells(label),hits.Length>1,plain);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException){return null;}
    }
    static string KindOf(ControlType type)=>type.ProgrammaticName.Replace("ControlType.","");
    /// <summary>What the control says about itself after it was pressed.</summary>
    internal static (string Name,bool? On) SettledState(NamedControl control,bool? wanted,CancellationToken token)
    {
        string name=control.Label;bool? on=control.On;
        for(int i=0;i<20;i++){
            try{name=Clean(control.Element.Current.Name??"",300);on=IsOn(control.Element,control.Kind)??NamedPress.Tells(name);}
            catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return (control.Label,null);}
            if(wanted!=null?on==wanted:name!=control.Label)break;
            if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
        }
        return (name,on);
    }
    /// <summary>The control that was asked about is still the one about to be pressed.</summary>
    internal static bool SameNamed(IntPtr h,string value,string goal,NamedControl asked)
    {
        try{
            var view=RequireView(h);
            return ResolveItem(h,value,0,0) is {} item && ReferenceEquals(view.Named,item) && view.NamedGoal==goal && Automation.Compare(item.Element,asked.Element) && Unchanged(item);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException){return false;}
    }
}
public partial class Popup
{
    /// <summary>Null when nothing visible has exactly that name, so the request goes on as before.</summary>
    async Task<string?> PressNamed(string q,IntPtr target,CancellationToken token,int traceId)
    {
        if(target==0 || NamedPress.Read(q) is not {} ask || Desktop.Destination(q)!=null)return null;
        Desktop.NamedControl? found;
        // A window that answers slowly is left to the next route.
        try{found=await Task.Run(()=>Desktop.FindNamed(target,ask,token),token).WaitAsync(TimeSpan.FromMilliseconds(700),token);}
        catch(TimeoutException){return null;}
        if(found==null)return null;
        Flow(traceId,"named control");
        string shown="“"+(found.Label.Length>60?found.Label[..59]+"…":found.Label)+"”";
        // “Enable shuffle” is what the button would do. What is on or off is shuffle.
        string mode=ask.On!=null && NamedPress.Tells(found.Label)!=null && Regex.Match(found.Label,"(?i)shuffle|repeat|loop") is {Success:true} m?char.ToUpperInvariant(m.Value[0])+m.Value[1..].ToLowerInvariant():shown;
        if(found.Many)return "I see more than one "+shown+" here. Say “show numbers” to choose.";
        if(ask.On is bool on){
            if(found.On==on)return mode+" is already "+(on?"on.":"off.");
            // Pressing a switch without knowing its state could do the opposite.
            if(found.On==null && !(on && found.Kind=="RadioButton"))return "I see "+shown+", but the program doesn’t say whether it’s on, so I left it alone.";
        }
        string name=Desktop.PlainName(found.Label);
        if(!found.Plain && !NamedPress.Askable(found.Kind,found.Label) || !Desktop.WholeName("click "+name,found.Label) || Desktop.NamedLink("click "+name)!="")return null;
        if(!found.Plain)await Object(q,new(SecondCheck.Look.Ask,"Press "+shown+"?","Press","name"),true,token,traceId);
        Attach(2);
        string answer=await Operate(q,target,token,traceId,name,agreed:found.Plain?null:found);
        if(!answer.StartsWith("Clicked ",StringComparison.Ordinal))return answer;
        bool recording=Regex.IsMatch(name,@"^(?:start|stop|pause|resume|unpause) .*recording$");
        if(ask.On==null && !recording)return answer;
        // "No sources. Start recording anyway?" The program waits for the person.
        if(answer.Contains("A message came up"))return answer;
        var now=await Task.Run(()=>Desktop.SettledState(found,ask.On,token),token);
        if(ask.On is bool wanted)return now.On==wanted?mode+" is "+(wanted?"on.":"off."):"I pressed "+shown+", but couldn’t confirm that it’s "+(wanted?"on.":"off.");
        return now.Name!=found.Label && now.Name.Length>0?"Pressed "+shown+". The button now says “"+now.Name+"”.":"I pressed "+shown+", but the button didn’t change, so please check it.";
    }
}
