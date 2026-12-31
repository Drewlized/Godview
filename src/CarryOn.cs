using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>
/// Requests that carry on with what is already there: the search that stands typed in a search field, and the
/// video or music that is loaded. They are known by what every one of their words means, not by whole sentences.
/// One word outside the list, a name or a "don't", and they are something else.
/// </summary>
internal static class CarryOn
{
    static readonly HashSet<string> Filler=Set("please just now ok okay so and then go ahead can could would will you we i want need to for me it that this the a on alright right yeah yes hey uh um lets let us thanks again already real quick");
    static readonly HashSet<string> SendWords=Set("enter submit search return find look up send go do run key button icon bar box magnifying glass magnifier symbol sign hit press push click tap pressed start results show get in here there with");
    static readonly HashSet<string> SendSure=Set("enter submit search return magnifier magnifying");
    static readonly HashSet<string> Things=Set("video videos vid movie film clip show episode stream youtube song music track tune playback player podcast audio sound trailer");
    static readonly HashSet<string> PlayWords=Set("play unpause resume continue playing keep start going back up put make get hit press click tap push button icon key from where left off was were watching of in my our current same");
    static readonly HashSet<string> PauseWords=Set("pause stop freeze halt hold playing put second sec moment minute bit while hit press click tap push button icon key my our current from of in");
    static HashSet<string> Set(string words)=>words.Split(' ').ToHashSet(StringComparer.Ordinal);
    static string[] Words(string text)=>Regex.Replace(Regex.Replace(Regex.Replace(text.ToLowerInvariant(),@"['’]",""),@"\b(?:un[ -]pause|un pose)\b","unpause"),@"[^\p{L}\p{N}]+"," ").Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);

    /// <summary>"Submit", "ok search it", "hit the search button". Sure: the words can only mean sending. Otherwise ("go", "do it") they count only right after GODVIEW typed a search.</summary>
    internal static (bool Sends,bool Sure) Send(string text)
    {
        var words=Words(text);
        if(words.Length is 0 or >10 || !words.All(w=>Filler.Contains(w) || SendWords.Contains(w)))return default;
        // "Go to the search bar" and "click the search box" ask for the cursor. "Go back up" has nothing to send.
        if(words.Any(w=>w is "bar" or "box") || words.Contains("up") && !words.Contains("look"))return default;
        // "Show me", "start" and "click on that" don't say it.
        bool sure=words.Any(SendSure.Contains),weak=words.Any(w=>w is "go" or "send" or "do" or "run" or "find" or "look");
        return (sure || weak,sure);
    }
    /// <summary>"Running shoes on this website": where to search is no part of what to search.</summary>
    internal static string WithoutPage(string term)=>Regex.Replace(term,@"(?i)(?<=\S) (?:on|in) (?:(?:this|the) (?:web ?site|site|web ?page|page)|this (?:shop|store))$","");
    internal static bool Just(long typed,long asked,long now)=>asked>0 && typed>=asked && now-typed<120000;
    /// <summary>"Type lofi beats in the search bar", with or without "and press enter".</summary>
    internal static (string Text,bool Send)? TypedIn(string text)
    {
        var m=Regex.Match(Actions.CommandText(text).Trim(),@"(?i)^(?:type|write|put|enter|insert|fill in|paste in)(?: in| out)? (?<t>.{1,150}?) (?:in|into|on|inside|at)(?: to)? (?:the |this |that |its |your )?(?:(?:page|site|website|web page|youtube|wikipedia|google)(?:['’]?s)? )?search (?:bar|box|field|input)(?: (?:on|of|at) (?:this|the|that) (?:page|site|website|top))?(?:[, ]+(?:and |then )*(?<then>.+?))?[.!?]*$");
        if(!m.Success)return null;
        string said=SpokenRepair.Unquote(m.Groups["t"].Value.Trim(' ',','));
        if(said=="" || Regex.IsMatch(said,@"(?i)^(?:it|this|that|something|anything|here)$|\b(?:password|passcode|pin code|secret|token)\b|[\p{Cc}\p{Cf}]"))return null;
        string then=m.Groups["then"].Value;
        return then==""?(said,false):Send(then).Sends?(said,true):null;
    }
    /// <summary>"play" or "pause" for what is loaded, or null. "Play it" and "play this" can mean the thing at the mouse, so they are not Sure.</summary>
    internal static (string Action,bool Sure)? Player(string text)
    {
        var words=Words(text);
        if(words.Length is 0 or >14)return null;
        bool thing=words.Any(Things.Contains);
        bool Only(HashSet<string> set)=>words.All(w=>Filler.Contains(w) || Things.Contains(w) || set.Contains(w));
        bool Has(params string[] any)=>words.Any(any.Contains);
        string joined=" "+string.Join(' ',words)+" ";
        // "Play a song" and "play music" ask for something new.
        if(Regex.IsMatch(joined,@" a (?:"+string.Join('|',Things)+") ") || Regex.IsMatch(joined,@"^ (?:\w+ )*(?:play|start) (?:music|songs|videos|audio|podcast) $"))return null;
        if(Only(PauseWords) && (Has("pause") || thing && Has("stop","freeze","halt","hold") || joined.Contains(" stop playing ")))
            return ("pause",true);
        if(!Only(PlayWords) || !Has("play","unpause","resume","playing") && !(thing && Has("continue","start","going","back")))return null;
        // "Play the song", "play a video": which one is not said when nothing is loaded. The caller looks at that.
        return ("play",Has("unpause","resume","continue","playing","back","again") || !Has("it","this","that"));
    }
    /// <summary>"Play the video in full screen", "make it full screen and play it": the same request without its full screen, or null. Full screen alone is another request.</summary>
    internal static string? InFull(string text)
    {
        string q=string.Join(' ',Words(text));
        var full=Regex.Match(q,@"\b(?:(?:make|put|get|turn) (?:it|this|that) |go |fill(?:ing)? )?(?:(?:in|into|to|on|across|over) )?(?:the |a )?(?:full ?screen|(?:whole|entire) screen|(?<=fill(?:ing)? (?:the )?)screen)(?: mode| view)?\b");
        if(!full.Success)return null;
        string rest=Regex.Replace(q.Remove(full.Index,full.Length),@"\bwatch\b","play");
        return !Regex.IsMatch(rest,@"\b(?:was|were)\b") && Player(rest) is {Action:"play"}?rest.Trim():null;
    }
    /// <param name="filled">Whether the video fills the screen now. Null when the page has no button for it.</param>
    internal static string SaidInFull(string played,bool? filled)=>
        filled==true?played=="Playing." || played==Desktop.AlreadyPlaying?"Playing in full screen.":played+" The page is in full screen.":
        played+(filled==null?" I found no full screen button for it.":" I pressed full screen once, but it didn’t change.");
}

public static partial class Desktop
{
    internal sealed record TypedSearch(nint Window,int[] Field,string Text,long At);
    /// <summary>The search GODVIEW typed last. In memory only.</summary>
    internal static volatile TypedSearch? LastTyped;
    static void NoteTyped(nint h,AutomationElement field,string text){
        try{LastTyped=new(h,field.GetRuntimeId(),text,Environment.TickCount64);}catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){LastTyped=null;}
    }
    static bool SearchLike(AutomationElement e){
        var c=e.Current;
        return (c.ControlType==ControlType.Edit || c.ControlType==ControlType.ComboBox) && UsableText(e) &&
            (SearchName(c.Name) || SearchField(c.Name??"") || Regex.IsMatch((c.Name??"")+" "+c.AutomationId+" "+c.HelpText+" "+c.LocalizedControlType,
                @"(?i)\b(?:search|find|query|buscar|rechercher|suchen)\b|searchbox|searchinput|search[-_]?(?:field|query|text|input)"));
    }
    /// <summary>The search field with words in it: the one with the cursor, or the only one, when GODVIEW just typed a search there.</summary>
    static AutomationElement? WaitingSearch(nint h){
        try{
            if(AutomationElement.FocusedElement is {} focused && InWindow(h,focused)){
                if(SearchLike(focused) && Val(focused).Trim().Length>0)return focused;
                // "Submit" with the cursor in a form or a comment is about that. A search left at the top of the page must not take it.
                if(focused.Current.ControlType==ControlType.Edit || focused.Current.ControlType==ControlType.ComboBox)return null;
            }
            if(LastTyped is not {} own || own.Window!=h || Environment.TickCount64-own.At>=120000)return null;
            var root=Browser(h)?(AutomationElement?)WebPage(h):AutomationElement.FromHandle(h);
            var fields=Controls(root!,ControlType.Edit,ControlType.ComboBox).Where(e=>SearchLike(e) && Val(e).Trim().Length>0).Take(4).ToArray();
            var edits=fields.Where(e=>e.Current.ControlType==ControlType.Edit).ToArray();
            if(edits.Length>0)fields=edits;
            return fields.Length==1?fields[0]:null;
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
    }
    // What the window shows, as far as a search changes it. Nothing of it is kept.
    static string SearchView(nint h){
        try{
            string page=Browser(h)?Val(WebPage(h)):"";
            var root=Browser(h)?WebPage(h):AutomationElement.FromHandle(h);
            var names=root.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.DataItem))).Count;
            return Name(h)+"\n"+page+"\n"+names;
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return "";}
    }
    /// <summary>Sends the search that stands in the field. Null when no such field is there, so the words mean something else.</summary>
    internal static string? SendSearch(nint h,bool sure,CancellationToken ct,Action guard){
        if(h==0 || !Viewable(h))return null;
        Focus(h);
        var field=WaitingSearch(h);
        if(field==null)return null;
        var typed=LastTyped;string text=Val(field);
        bool ours=typed!=null && typed.Window==h && Environment.TickCount64-typed.At<120000 && typed.Text==text;
        if(!sure && !ours)return null;
        var id=field.GetRuntimeId();
        bool Same()=>InWindow(h,field) && field.GetRuntimeId().SequenceEqual(id) && UsableText(field) && Val(field)==text;
        if(!ExactFocus(field)){
            guard();ct.ThrowIfCancellationRequested();field.SetFocus();
            for(int i=0;i<12 && !ExactFocus(field);i++)if(ct.WaitHandle.WaitOne(40))ct.ThrowIfCancellationRequested();
            if(!ExactFocus(field))return "The search is still typed, but the cursor didn’t go back into its field.";
        }
        string before=SearchView(h);
        bool Changed(int tries){
            for(int i=0;i<tries;i++){
                if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();
                string now=SearchView(h);
                if(now!="" && now!=before)return true;
            }
            return false;
        }
        guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
        if(!Same() || !ExactFocus(field))throw Error("The search field changed.");
        Send(Key(13),Key(13,2));LastTyped=null;
        if(Changed(20))return "Searched.";
        // Some pages only listen to their button. The same words are still there, so it was not sent yet.
        try{
            if(Browser(h) && Same() && SubmitNear(WebPage(h),field) is {} button){
                guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
                before=SearchView(h);Press(button);
                if(Changed(20))return "Searched.";
            }
        }catch(ElementNotAvailableException){return "Searched.";}
        return "I sent the search, but I see no change on the page.";
    }
}

public partial class Popup
{
    long askedTick;
    /// <summary>The request just before this one typed a search in this window. One more request in between, and "look it up" is about that.</summary>
    bool TypedJust(nint target)
    {
        bool just=Desktop.LastTyped is {} typed && typed.Window==target && CarryOn.Just(typed.At,askedTick,Environment.TickCount64);
        askedTick=Environment.TickCount64;return just;
    }
    /// <summary>Null when the request doesn't carry on with something that is there.</summary>
    async Task<string?> CarryOnTurn(string q,nint target,CancellationToken token,int traceId)
    {
        if(target==0 || Navigate.IsChecked!=true || Intent.IsDiscussion(q))return null;
        if(CarryOn.TypedIn(q) is {} typing && Desktop.Browser(target) && !Sensitive(typing.Text)){
            await TaskCheckpoint(token);
            return await Uncovered(target,token,()=>Desktop.InPage(target,typing.Text,token,typing.Send,RequireReadyToDispatch));
        }
        var send=CarryOn.Send(q);
        if(send.Sends){
            await TaskCheckpoint(token);
            var idle=Desktop.Measure();
            var sent=await Uncovered(target,token,()=>Desktop.SendSearch(target,send.Sure,token,()=>{idle.RequireUnchanged();RequireReadyToDispatch();})??"");
            if(sent!=""){Flow(traceId,"search sent on");return sent;}
        }
        if(await PlayerJobTurn(q,target,token,traceId) is string job)return job;
        string? inFull=Desktop.Browser(target)?CarryOn.InFull(q):null;
        if(CarryOn.Player(inFull??q) is {} player){
            // What plays in the window in front comes first, whatever the page calls its button and also in full screen.
            var (app,title)=await Task.Run(()=>(Desktop.PlayerApp(target),target==0?"":Desktop.Name(target)),token);
            // "Play this" on a list of videos is the one at the mouse.
            if(!player.Sure && Desktop.VideoWindow(target))return null;
            await TaskCheckpoint(token);
            var (done,shows)=await WindowsWork.InFront(app,title,player.Action,()=>Desktop.PressShown(target,player.Action,token,RequireReadyToDispatch),token);
            string way="player ";
            if(done==null){
                // Another tab can be the one that Windows lists. The page in front comes before it.
                bool playing=app!="" && await WindowsWork.Plays(app,token);
                await TaskCheckpoint(token);
                var idle=Desktop.Measure();
                done=await Uncovered(target,token,()=>Desktop.PressPlayer(target,player.Action,token,()=>{idle.RequireUnchanged();RequireReadyToDispatch();},()=>idle=Desktop.Measure(),playing)??"");
                way="player button ";
                // The page stands still, so "pause" means what is heard from somewhere else.
                if(done=="" || done==Desktop.AlreadyPaused && !await WindowsWork.Silent("pause",token))done=null;
            }
            if(inFull!=null){
                // Only the video in front can go to full screen, and only once it plays.
                if(done==null)return null;
                Flow(traceId,way+player.Action);
                if(!done.StartsWith("Playing",StringComparison.Ordinal) && done!=Desktop.AlreadyPlaying)return done;
                await TaskCheckpoint(token);
                bool? filled=await Uncovered(target,token,()=>Desktop.FillWithPlayer(target,token,RequireReadyToDispatch));
                Flow(traceId,"player full screen "+(filled==true?"on":filled==false?"unchanged":"without a button"));
                return CarryOn.SaidInFull(done,filled);
            }
            if(done==null && app!=""){done=WindowsDevices.Elsewhere(await WindowsWork.Loaded(app,player.Action,token),app,shows);way="player in another tab ";}
            // Nothing in front plays. Music or a film in another program is meant then. "Play the video" never starts music.
            if(done==null && player.Sure && (player.Action=="pause" || !Regex.IsMatch(q,@"(?i)\b(?:videos?|vid|movie|film|clip|episode|trailer|youtube)\b")) && !await WindowsWork.Silent(player.Action,token)){done=await WindowsWork.Media(new("media",player.Action),token);way="player elsewhere ";}
            if(done!=null){Flow(traceId,way+player.Action);return done;}
        }
        return null;
    }
}
