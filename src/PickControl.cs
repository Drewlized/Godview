using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// The one way for a click that no control answers to by name. The local model gets everything that can be pressed in the
/// window, with name, kind and place, and answers with a number. Then it judges that one control alone. It can't name
/// anything that isn't there, and it presses nothing.
/// </summary>
internal static class PickControl
{
    /// <summary>A small model finds its way in a list of this size. A longer list is asked in parts, and the best of them once more.</summary>
    internal const int Part=60,Most=300,LimitMs=4000,TellMs=1500;
    internal const string Instructions=
        "You match a spoken request to one control that is visible in the window in front. People use their own words, describe a picture or say what they want to happen, and rarely know the control's name.\n"+
        "First work out what should be open, visible or different afterwards. Then answer with the number of the one control that does it or opens the place for it. Mind object, direction and amount. The name can say more than the person does. A control that opens the list, menu or page for the wish counts too: \"Theme\" for darker colors, \"Sort\" for another order.\n"+
        "People also name the drawing on a button: a question mark is help, a gear settings, a bell notifications, three lines or dots the menu, a house or the logo the home page, a thumb or heart like, a magnifying glass search, a head or face the account, a cart the shopping cart.\n"+
        "Answer 0 when no control does it. Also answer 0 for talk and for a request about another program.";
    internal const string CheckInstructions=
        "You check a control that a program picked for a spoken request. The person sees nothing before it is pressed, so a wrong control is worse than none.\n"+
        "Think what this control does in this window. Then compare the action and the object with the request.\n"+
        "Answer \"does\" when a person who looks at this window would press this very control for the request and the wish is done with it, even if the words are very different. Going to a page, a tab or a panel is done when it opens.\n"+
        "Answer \"opens\" when it only opens the list or the menu where the person still has to choose: \"Choose language\" for Spanish.\n"+
        "Answer \"no\" when it only comes near: another object, the opposite, or when it only shares a word with the request.";
    internal const string CheckGrammar="root ::= \"does\" | \"opens\" | \"no\"\n";

    internal sealed record Thing(int Id,string Name,string Kind,string Place);
    /// <summary>Sure: the same control was chosen from the list read forwards and backwards. Otherwise it is only good enough for a question.</summary>
    internal sealed record Found(Thing Thing,bool More,bool Sure);

    static string Role(string kind)=>kind switch{"Hyperlink"=>"link","TabItem"=>"tab","Edit" or "Document"=>"text field","ComboBox"=>"list to choose from","CheckBox"=>"check box","RadioButton"=>"option","MenuItem"=>"menu item","Slider"=>"slider","Image"=>"picture","ListItem" or "TreeItem"=>"item",_=>"button"};
    internal static string Line(Thing t)=>$"{t.Name} ({Role(t.Kind)}, {t.Place})";
    internal static string List(string title,IReadOnlyList<Thing> things)
    {
        var text=new StringBuilder(Instructions).Append("\n\nControls in “").Append(title).Append("”:\n0. none of these");
        for(int i=0;i<things.Count;i++)text.Append('\n').Append(i+1).Append(". ").Append(Line(things[i]));
        return text.ToString();
    }

    /// <summary>Whether these words can ask for one press. Talk, words to type and a "don't" never get here.</summary>
    internal static bool Possible(string goal)
    {
        string q=Regex.Replace(Actions.CommandText(goal).ToLowerInvariant().Replace('\u2019','\''),@"\s+"," ").Trim(' ','.','!',',','?');
        // "Two times" is counted by the planner.
        return q.Length is >=4 and <=160 && Desktop.Times(goal)==0 && q.Contains(' ') && !Intent.IsDiscussion(goal) && !PrivateText.Mentions(goal) &&
            !Regex.IsMatch(q,@"\b(?:never|without|except|avoid|not|don't|dont|instead of)\b|https?:|^(?:type|write|say|tell|reply|scroll|drag|double[- ]click|right[- ]click)\b|^(?:what|why|who|when|how many|how much is|how do)\b.*\?$");
    }

    /// <summary>A list to choose from only opens, unless opening it was all that was asked for.</summary>
    internal static bool OpensOnly(string kind,string goal)=>kind=="ComboBox" && !Regex.IsMatch(goal,@"(?i)^\W*(?:(?:please|can you|could you|now|just) )*(?:open|expand|show(?: me)?|click(?: on)?|press|tap)\b.{0,40}\b(?:list|menu|drop ?down|options|choices|box)\W*$");
    /// <summary>The words speak of the browser or the window itself, not of what the page shows.</summary>
    internal static bool AboutWindow(string goal)=>goal=="" || !HereFirst.Dismisses(goal) && Regex.IsMatch(goal,@"(?i)\b(?:window|tabs?|browser|chrome|edge|firefox|reload|refresh|go back|go forward|minimi[sz]e|maximi[sz]e|restore|extensions?|bookmark|side panel)\b");

    /// <summary>What changes something that belongs to the person. It needs that word in the request, or one short question.</summary>
    static readonly Regex Alters=new(@"\b(?:add|create|new|join|subscribe|unsubscribe|follow|unfollow|like|dislike|rate|star|favou?rite|bookmark|save|invite|accept|reject|agree|allow|block|apply|enable|disable|turn|toggle|mark|pin|unpin|mute|unmute|archive|report|share|upload|import|connect|disconnect|install|download|update|start|stop|run|edit|rename|move|submit|request|reply|comment|vote|log ?out|sign ?out)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // The same for a short name of a button or a link. In a long name, such as the title of an article, these words change nothing.
    static readonly Regex AltersShort=new(@"\b(?:wipe|erase|forget)\b|\b(?:give|grant|set|make|lock|unlock|sync|pull|push|commit|clean|optimi[sz]e|repair|fix|scan|defragment|schedule|assign|complete|finish|done|resolve|release|decline|deny|deposit|convert|swap|sell|trade|claim|tip|boost|broadcast|print|hide|unhide|dismiss|snooze|skip|sleep|answer|ring|wave|leave|spam|junk|not interested|get|1[- ]click|activate|deactivate|switch|change|copy to|send|post|call|clear|reset|close|exit|end|cancel|undo|fork|compress|encrypt|decrypt|restore|revert|merge|transfer|detach|eject|quit|kill|launch|place|use)\b(?! (?:history|notes|log|preview|dates?|settings|options|information|info|details)\b)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // They don't tell which change it is.
    static readonly Regex Weak=new(@"^(?:new|turn|toggle|report|set|make|get|give|change|switch)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // Words beside the action that name nothing else.
    static readonly HashSet<string> Plain=new("please could would want need just this that these here there with button icon click press page site file document video song music picture image window screen tab post article again little small symbol sign thing right left bottom corner upper lower your mine them into onto next beside above below have hit came popped showed appeared opened that which thing popup dialog message banner cross".Split(' '));
    internal static bool SaysChange(string goal,string name)
    {
        var words=Alters.Matches(name).Select(m=>m.Value).ToList();
        if(name.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length<=4)words.AddRange(AltersShort.Matches(name).Select(m=>m.Value));
        if(words.Count==0)return true;
        string said=" "+Regex.Replace(goal.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ")+" ";
        // "Mute a channel" is more than a button that only says "Mute": it could be the person's own microphone. Then it is asked.
        if(Regex.IsMatch(name.Trim(),@"^\p{L}+$") && said.Split(' ').Any(w=>w.Length>=4 && !w.StartsWith(name.Trim().ToLowerInvariant(),StringComparison.Ordinal) && !Plain.Contains(w)))return false;
        // Every action in the name has to be in the request: "Save and subscribe" is more than "save".
        var strong=words.Where(w=>!Weak.IsMatch(w)).ToList();
        if(strong.Count==0){
            // "Turn off notifications" for "turn on notifications" is the opposite, and "Make default" says nothing by "make" alone.
            return Regex.Matches(name.ToLowerInvariant(),@"[\p{L}\p{N}]+").All(w=>said.Contains(" "+w.Value+" ",StringComparison.Ordinal));
        }
        return strong.All(w=>said.Contains(" "+Regex.Replace(w.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ")+" ",StringComparison.Ordinal));
    }

    /// <summary>The control that was meant, or null when none is, the model is unsure or it takes too long.</summary>
    internal static async Task<Found?> Pick(string request,string title,string opened,IReadOnlyList<Thing> things,Func<string,string,string,int,CancellationToken,Task<string>> ask,CancellationToken token,int limitMs=LimitMs)
    {
        var list=things.Where(t=>t.Name.Trim().Length>0 && t.Name!=opened).Take(Most).ToArray();
        if(list.Length==0)return null;
        string wish=SkillPick.Tidy(request)+(opened==""?"":$"\nAlready pressed: {opened}. It is open now. Pick what comes next.");
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);
        end.CancelAfter(limitMs);
        async Task<Thing?> One(IReadOnlyList<Thing> from)=>
            SkillPick.Read(await ask(List(title,from),wish,SkillPick.Grammar(from.Count),4,end.Token).WaitAsync(end.Token),from.Count) is int n and >0?from[n-1]:null;
        // Agrees: only whether this one wins again still matters. Its own part of the list goes first, and when it doesn't win
        // there, it can't win at all. So the other parts of a long page aren't read for nothing.
        async Task<Thing?> Best(Thing[] all,Thing? agrees=null)
        {
            var parts=all.Chunk(Part).ToArray();var hits=new Thing?[parts.Length];
            int own=agrees==null?-1:Array.FindIndex(parts,p=>p.Contains(agrees));
            if(own>=0 && (hits[own]=await One(parts[own]))!=agrees)return null;
            for(int i=0;i<parts.Length;i++)if(i!=own)hits[i]=await One(parts[i]);
            var found=hits.OfType<Thing>().ToList();
            return found.Count switch{0=>null,1=>found[0],_=>await One(found)};
        }
        async Task<string> Judge(Thing? t)=>t==null?"no":(await ask(CheckInstructions,$"Window: {title}\nRequest: {wish}\nControl: {Line(t)}",CheckGrammar,4,end.Token).WaitAsync(end.Token)).Trim();
        Found? half=null;
        try{
            // A guess depends on where a name stands in the list, a real match doesn't. Tried with the 4B model on 55 requests
            // it had not seen: agreeing was right 30 of 31 times, disagreeing about half the time.
            var one=await Best(list);string first=await Judge(one);
            if(first is "does" or "opens")half=new(one!,first=="opens",false);
            var two=await Best(list.Reverse().ToArray(),half==null?null:one);
            if(one!=null && one==two)return half==null?null:half with{Sure=true};
            if(half!=null)return half;
            string second=await Judge(two);
            return second is "does" or "opens"?new(two!,second=="opens",false):null;
        }
        catch(OperationCanceledException)when(!token.IsCancellationRequested){return half;} // Too slow for the second look, so only a question.
        catch(Exception)when(!token.IsCancellationRequested){return null;} // No local model: the ordinary way says so.
    }
}

public static partial class Desktop
{
    /// <summary>Everything in the list that can be pressed, for the model. Nothing private is in it, and nothing that sends, buys or deletes.</summary>
    internal static PickControl.Thing[] Pressable(IntPtr h,string goal="")=>Pressable(RequireView(h),goal);
    static PickControl.Thing[] Pressable(View view,string goal)
    {
        var seen=new HashSet<(string,string)>();var all=new List<PickControl.Thing>();string named=goal==""?"":DirectLabel(goal);
        for(int n=0;n<view.Items.Count;n++){
            var i=view.Items[n];
            // A list to choose from often has no name. What it shows now tells which one it is.
            if(i.Kind=="ComboBox" && Shown(i).Length==0 && Clean(AddressOf(i.Element),72) is {Length:>0} shows && !Sensitive(shows))i.Caption=shows;
            string name=Clean(Shown(i),72);
            if(view.InPage>0 && n>=view.InPage && !PickControl.AboutWindow(goal) && PageRule.Frame.IsMatch(name))continue; // Close, Reload and Back of the browser are no answer to words about the page.
            if(named!="" && WindowButtons.NotMeant(named,name,view.WindowOwn.Contains(n+1)))continue;
            if(!Clickable(i.Kind) && i.Kind!="Image" || name.Length==0 || Sensitive(name) || !seen.Add((i.Kind,name)))continue;
            double x=(i.Rect.Left+i.Rect.Width/2-view.Bounds.Left)/Math.Max(1,view.Bounds.Width),y=(i.Rect.Top+i.Rect.Height/2-view.Bounds.Top)/Math.Max(1,view.Bounds.Height);
            all.Add(new(n+1,name,i.Kind,(y<.25?"top":y>.75?"bottom":"middle")+" "+(x<1/3.0?"left":x>2/3.0?"right":"center")));
        }
        return all.ToArray();
    }
    /// <summary>Makes the picked control the named one of this request. Two that look the same become one question.</summary>
    internal static string Take(IntPtr h,string goal,PickControl.Thing thing,bool sure)
    {
        var view=RequireView(h);
        if(thing.Id<1 || thing.Id>view.Items.Count)return "";
        var item=view.Items[thing.Id-1];
        // The Close of the browser is no twin of the one on the page.
        bool page=thing.Id<=view.InPage;
        var same=view.Items.Where((i,n)=>i.Kind==item.Kind && Clean(Shown(i),72)==thing.Name && n<view.InPage==page).ToArray();
        if(same.Length>1 && same.Select(Leads).Distinct().Count()==1 && Leads(item)!="")same=[item]; // The same page twice.
        if(same.Length>1){
            if(Settle(view,goal,same,out _) is not {} one)return "";
            item=one;
        }
        if(!Unchanged(item))return "";
        // Only a sure one counts as the named control. The other one is asked about.
        if(sure){view.Named=item;view.NamedGoal=goal;}
        view.Reference=null;
        view.RankedPeers=[];view.TwinItems=[];view.TwinBounds=[];
        return (view.Items.IndexOf(item)+1).ToString();
    }
    /// <summary>The shared rules for risky names decide first, never the model: a name on them always asks. A control picked by meaning goes without a question when it only shows, opens or goes somewhere, or when the request says the change itself.</summary>
    internal static bool PressPicked(IntPtr h,string value,string goal)
    {
        try{
            var view=RequireView(h);
            if(ResolveItem(h,value,0,0) is not {} item || view.Named!=item || view.NamedGoal!=goal || !Unchanged(item) || Target(h)!=h && !FrontIsMenuOf(h))return false;
            string name=Shown(item);
            if(Guarded(item) || LastingEffect(name) || LastingEffect(Named(item)) || UnclearCommand(item.Kind,name) || Binds(item.Kind,name) || FormatsDisk(item.Kind,name) || Sensitive(name) || name.Length>90)return false;
            // The one rule for "is anything at stake": a harmful name, or an act beside money, an account or other people.
            if(WindowRisk.Harmful(item.Kind,name) || AtStake(view,item) || Opposite(goal,name))return false;
            bool toggles=item.Kind is "CheckBox" or "RadioButton" || item.Element.TryGetCurrentPattern(System.Windows.Automation.TogglePattern.Pattern,out _);
            bool says=SaidControl.Says(goal,name); // The words mean this very control, and a press can be put back.
            if(toggles && says && Toggled(item)?.On is false)return true;
            if(toggles)return Regex.IsMatch(goal,@"(?i)\b(?:tick|untick|check|uncheck|turn|switch|enable|disable|select|choose|pick|show|hide)\b") && PickControl.SaysChange(goal,name);
            if(!says && WindowRisk.Unsaid(name,goal))return false;
            return item.Kind is "Button" or "MenuItem" or "TabItem" or "Hyperlink" or "ListItem" or "TreeItem" or "ComboBox" or "Edit" && (says || PickControl.SaysChange(goal,name));
        }catch(Exception e)when(e is System.Windows.Automation.ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return false;}
    }
    /// <summary>"Turn on captions" when they are on: a press would do the opposite. Empty when a press is right.</summary>
    internal static string AlreadySo(IntPtr h,string value,string goal)
    {
        try{
            int way=Direction(goal);
            if(way==0 || ResolveItem(h,value,0,0) is not {} item || Toggled(item)?.On is not {} on || on!=(way>0) ||
               Regex.IsMatch(Words(Shown(item)),"^(?:hide|disable)"))return "";
            return "“"+BestChoice.Short(Shown(item),44)+"” is already "+(on?"on.":"off.");
        }catch(Exception e)when(e is System.Windows.Automation.ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return "";}
    }
    /// <summary>Where the control lies in the picture of its window, from 0 to 1000.</summary>
    internal static System.Drawing.Point PlaceOf(IntPtr h,string value)
    {
        try{
            var view=RequireView(h);
            if(ResolveItem(h,value,0,0) is not {} i)return default;
            return new((int)(1000*(i.Rect.Left+i.Rect.Width/2-view.Bounds.Left)/Math.Max(1,view.Bounds.Width)),(int)(1000*(i.Rect.Top+i.Rect.Height/2-view.Bounds.Top)/Math.Max(1,view.Bounds.Height)));
        }catch(InvalidOperationException){return default;}
    }
    /// <summary>The person said yes to one control. Nothing else is chosen for that request.</summary>
    internal static bool AnsweredFor(IntPtr h,string goal)=>decided is {} choice && choice.Window==h && choice.Goal==goal;
    internal static bool Doubtful=>doubt!=null;
    /// <summary>The answer only says that nothing has that name. So the meaning may still find it.</summary>
    internal static bool OnlyUnnamed(string reason)=>doubt==null && (NothingBeside(reason) || Regex.IsMatch(reason,@"(?i)could ?n.?t find|could not verify a visible link with that title"));
}
