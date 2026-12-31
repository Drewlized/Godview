using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// Many programs have one button that turns something on and off, and its name tells what a press does now: "Enable shuffle" while shuffle
/// is off, "Disable shuffle" while it is on. So "put this playlist on shuffle" is the one, and with the other it is so already.
/// A shortcut for the same thing would switch it off half of the time.
/// </summary>
/// <param name="Wanted">Names of the button that does it.</param>
/// <param name="Already">Names of the same button when nothing is left to do.</param>
/// <param name="What">For the answer: "Shuffle".</param>
/// <param name="Switch">A switch with one name that shows its own state, such as "Mute 'Mic/Aux'".</param>
internal sealed record SwitchPair(string[] Wanted,string[] Already,string What,bool On,bool Switch=false,string Thing="",bool Mic=false)
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Tune=@"(?:(?:the|this|that|my|these|those|all) )?(?:(?:current|whole|entire) )?(?:song|songs|track|tracks|tune|music|playlist|album|queue|list|mix|it|this|that)",
        Kept=@"(?:(?:to|in|into|on|among|from) (?:the |my )?(?:liked songs?|liked|likes|favou?rites?|favou?rite songs?|library|saved songs?|collection))";
    static readonly Regex Before=new(@"^(?:(?:hey|hi|ok|okay|so|now|and|please|just|(?:can|could|would|will) you|i (?:want|need|would like|'d like)(?: you)? to|i'd like(?: you)? to|help me(?: to)?|let's|go ahead and|try to)[, ]+)+",Opt),
        After=new(@"(?:[, ]+(?:please|now|right now|for me|thanks|thank you|again|real quick|(?:in|on|with) (?:the |my )?(?:spotify|discord|obs|obs studio|steam|vlc)(?: app)?))+$",Opt),
        Talk=new(@"[?""“”\n:;@/\\]|\b(?:not|don't|dont|never|without|except|instead|unless|if|when|until|but|then|after|before|and|or|because|why|how|should|did|was|were|said|says)\b",Opt),
        // "Mute the channel" never means a microphone.
        MicWords=new(@"^(?:mic|mike|microphone|mic aux|mic/aux|aux)$",Opt);

    internal static SwitchPair? Read(string text)
    {
        if(text.Length is <6 or >90)return null;
        string q=text.Replace('\u2019','\'').Trim().TrimEnd('.','!');
        q=After.Replace(Before.Replace(q,""),"").Trim();
        if(Talk.IsMatch(q))return null;
        Match m;
        bool Is(string pattern)=>(m=Regex.Match(q,"^(?:"+pattern+")$",Opt)).Success;
        if(Is($@"(?:save|like|heart|favou?rite|add|keep|put) (?:this|the|that) (?:(?:current|whole) )?(?<k>song|track|tune|album|playlist|one)(?: {Kept})?|(?:add|save|put) (?:this|it) {Kept}") && !Regex.IsMatch(q,@"^(?:keep|put|add) (?:this|the|that) (?:\w+ )?(?:song|track|tune|album|playlist|one)$",Opt))return Saved(true);
        if(Is($@"(?:unlike|unsave|unfavou?rite) (?:this|the|that)(?: (?:song|track|tune|album|playlist|one))?|(?:remove|take) (?:this|the|that|it)(?: (?:song|track|tune|album|playlist|one))? {Kept}"))return Saved(false);
        // Shuffle and repeat. "Repeat that" alone is said to a person.
        if(Is($@"(?:put|play|set|have|keep|start) {Tune} (?:on|to|in) (?<w>shuffle|repeat|loop)(?: mode)?|(?:turn|switch|put) (?:on (?<w>shuffle|repeat|loop(?:ing)?)|(?<w>shuffle|repeat|loop(?:ing)?) on)|(?<w>shuffle|repeat|loop) {Tune}|(?:enable|activate|start|use) (?<w>shuffle|shuffling|repeat|repeating|loop|looping)(?: mode)?|(?:play|put) {Tune} (?:in|into) (?:a )?(?<w>random) order") && !Regex.IsMatch(q,"^(?:repeat|loop) (?:it|this|that)$",Opt))return Named(Word(m.Groups["w"].Value),true);
        if(Is($@"(?:turn|switch) (?:off (?<w>shuffle|repeat|loop(?:ing)?)|(?<w>shuffle|repeat|loop(?:ing)?) off)|(?:stop|disable|deactivate|end) (?<w>shuffle|shuffling|repeat|repeating|loop|looping)(?: {Tune})?|take {Tune} off (?<w>shuffle|repeat|loop)"))return Named(Word(m.Groups["w"].Value),false);
        // "Hide the member list". What is shown has to be named, and "show me" can be a search.
        if(Is(@"(?<v>show|hide|unhide) (?:the |my )?(?<n>[a-z][a-z -]{2,38} (?:list|panel|view|bar|sidebar|side bar|menu|column|controls|lyrics|chat|preview|grid|toolbar|timeline|dock|buttons))")){
            string n=m.Groups["n"].Value.ToLowerInvariant();bool on=!m.Groups["v"].Value.Equals("hide",StringComparison.OrdinalIgnoreCase);
            return new(on?["show "+n,"unhide "+n]:["hide "+n],on?["hide "+n]:["show "+n,"unhide "+n],"The "+n,on,Thing:n);
        }
        // A mixer has one switch for each sound, named after it.
        if(Is(@"(?<v>mute|unmute|silence) (?:the |my )?(?<n>[a-z][a-z0-9 /-]{1,30}?)(?: (?:source|channel|track))?")){
            string n=m.Groups["n"].Value.ToLowerInvariant().Replace("-"," ");bool on=!m.Groups["v"].Value.Equals("unmute",StringComparison.OrdinalIgnoreCase);
            bool mic=MicWords.IsMatch(n);
            string[] all=mic?["mute 'mic/aux'","mute 'mic'","mute 'microphone'","mute","mute mic","mute my mic","mute microphone","mute my microphone"]:n is "desktop" or "desktop sound" or "desktop audio" or "pc audio" or "computer sound"?["mute 'desktop audio'"]:["mute '"+n+"'"];
            return new(all,[],"",on,true,mic?"mic":n,mic);
        }
        return null;
    }
    static string Word(string w)=>w.ToLowerInvariant() switch{"shuffling" or "random"=>"shuffle","repeating"=>"repeat","looping"=>"loop",var x=>x};
    static SwitchPair Named(string w,bool on)
    {
        string[] all=w is "repeat" or "loop"?["repeat","loop"]:[w];
        string[] Turn(params string[] verbs)=>all.SelectMany(a=>verbs.Select(v=>v+" "+a)).ToArray();
        string[] up=Turn("enable","turn on"),down=Turn("disable","turn off");
        // Repeating everything is on, and the next press would repeat one song.
        if(all.Length>1)down=[..down,"enable repeat one"];
        return new(on?up:down.Where(n=>n!="enable repeat one").ToArray(),on?down:up,w=="shuffle"?"Shuffle":"Repeat",on,Thing:w);
    }
    static SwitchPair Saved(bool on)
    {
        string[] places=["liked songs","your liked songs","favorites","your favorites","favourites","library","your library"];
        var add=places.SelectMany(p=>new[]{"add to "+p,"save to "+p}).ToArray();var take=places.Select(p=>"remove from "+p).ToArray();
        return new(on?add:take,on?take:add,"",on);
    }
    /// <summary>
    /// "Enable" alone can be anything, so the shared rules ask about every such button. Here the thing itself is known, and the same button
    /// takes it back. The microphone of a mixer shows its state too. Saving something for good is still asked about.
    /// </summary>
    internal bool Harmless=>Thing!="" && !Desktop.LastingEffect(Thing) && Desktop.PointsTo(Thing) is var risk && (risk=="" || Switch && risk=="a device");
    internal SwitchPair NamesTheMic()=>this with{Wanted=Wanted.Where(n=>n.Contains("mic",StringComparison.Ordinal)).ToArray()};
    internal string So=>What!=""?What+" is already "+(What.StartsWith("The ",StringComparison.Ordinal)?On?"showing.":"hidden.":On?"on.":"off."):On?"That is already saved.":"That isn’t saved, so there is nothing to remove.";
}

/// <summary>"Mute this channel", "mute Anna": another thing than your own microphone, whose button in a call is only called Mute.</summary>
internal static class MuteMixup
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Other=new(@"\b(?:un)?mut(?:e|es|ed|ing)\b(?<x>.*)$",Opt),
        // What still leaves it open or means the button itself: "mute it", "mute, please", "mute and deafen", "mute while I eat".
        Nobody=new(@"^(?:(?:it|this|that|button|switch|off|on|my|the|audio|sound|please|now|again|quickly|here|too|thanks|thank you|right away|real quick|discord|teams|zoom|webex|skype|slack|obs)\b ?)*(?:(?:and|or|then|so|because|when|while|if|until|till|for|in|on|before|after|during|but)\b.*)?$",Opt),
        Self=new(@"\b(?:me|myself|mic|mike|microphone)\b",Opt);
    /// <summary>Programs with a switch of their own for the microphone. The one of Windows silences it for all of them, and for GODVIEW.</summary>
    internal static bool HasOwnMic(string process)=>Talks.IsMatch(process) || process=="obs64";
    static readonly Regex Talks=new(@"^(?:discord\w*|teams|ms-teams|zoom|webex\w*|slack|skype|teamspeak\w*|mumble|telegram|whatsapp[\w.]*)$",Opt);
    /// <summary>Messengers, where chats can be muted as well.</summary>
    internal static bool ForChats(string process)=>Regex.IsMatch(process,@"^(?:slack|skype|telegram|whatsapp[\w.]*)$",Opt);
    /// <summary>What was to be muted, when this button would silence the person's own microphone instead. Null when they fit.</summary>
    internal static string? Of(string asked,string process,string label)
    {
        if(!Talks.IsMatch(process) || !Regex.IsMatch(Desktop.PlainName(label),@"^(?:un)?mute(?: (?:my )?(?:mic|microphone|myself|me|audio))?$",Opt))return null;
        if(Other.Match(Regex.Replace(asked,@"\bfor me\b","",Opt)) is not {Success:true} m || Self.IsMatch(m.Groups["x"].Value))return null;
        // "Mute Anna": whatever isn't the person or the microphone is somebody or something else. No list of names could hold them all.
        string x=Regex.Replace(m.Groups["x"].Value,@"[^\p{L}\p{N}'’]+"," ").Trim();
        if(Nobody.IsMatch(x))return null;
        x=Regex.Replace(x,@"^(?:(?:the|this|that|a|an|my|our|all) )+","",Opt);
        x=Regex.Replace(x,@" (?:please|now|for|in|on|and|then|while|until|from|here)\b.*$","",Opt);
        return x is ""?null:x;
    }
}

public partial class Popup
{
    /// <summary>Null when it is no such request, or this program shows no such button. Then nothing was pressed.</summary>
    async Task<string?> SwitchTurn(string q,IntPtr target,CancellationToken token,int traceId)
    {
        if(target==0 || SwitchPair.Read(q) is not {} pair || Desktop.Browser(target))return null;
        if(pair.Mic && !await Task.Run(()=>MuteMixup.HasOwnMic(Desktop.ProcessOf(target)),token))return null; // "Mute" can silence the player there.
        // In a messenger a plain "Mute" can belong to the chat and its notifications.
        if(pair.Mic && await Task.Run(()=>MuteMixup.ForChats(Desktop.ProcessOf(target)),token))pair=pair.NamesTheMic();
        if(pair.Switch)return await PressNamed(q,target,token,traceId,new NamedPress(pair.Wanted,pair.On,""),pair.Harmless);
        async Task<Desktop.NamedControl?> See(string[] names){
            try{return await Task.Run(()=>Desktop.FindNamed(target,new NamedPress(names,null,""),token),token).WaitAsync(TimeSpan.FromMilliseconds(900),token);}
            catch(TimeoutException){return null;}
        }
        // Several of them stand beside several songs. Which one was meant is not in the words.
        if(await See(pair.Wanted) is {} wanted){
            if(wanted.Many)return null;
            Flow(traceId,"switch by the button's name");
            return await PressNamed(q,target,token,traceId,new NamedPress([Desktop.PlainName(wanted.Label)],null,""),pair.Harmless);
        }
        return await See(pair.Already) is {Many:false}?pair.So:null;
    }

    /// <summary>One press that reaches other people or stays. The question names the button, and only a yes presses it.</summary>
    async Task<string?> AskedPress(string q,Skill skill,IntPtr target,string app,CancellationToken token,int traceId)
    {
        var step=skill.Steps[0];
        Desktop.NamedControl? found,other=null;
        try{
            (found,other)=await Task.Run(()=>{
                var f=Desktop.FindNamed(target,new NamedPress(step.Name!,null,""),token);
                return (f,f==null && step.Then?.See is {Length:>0} see?Desktop.FindNamed(target,new NamedPress(see,null,""),token):null);
            },token).WaitAsync(TimeSpan.FromMilliseconds(1200),token);
        }catch(TimeoutException){return null;}
        if(found==null)return other is {Many:false}?$"{app} shows “{other.Label}”, so there is nothing to do.":null;
        string name=Desktop.PlainName(found.Label);
        if(found.Many || !Desktop.WholeName("click "+name,found.Label))return null;
        Flow(traceId,"asked press "+skill.Id);
        bool free=found.Plain; // The shared rules know this very button, such as "Start Recording" in OBS.
        if(!free)await Object(q,new(SecondCheck.Look.Ask,"Press “"+found.Label+"” in "+app+"?","Press","name"),true,token,traceId);
        Attach(2);
        return await Operate("click "+name,target,token,traceId,name,agreed:free?null:found);
    }
}
