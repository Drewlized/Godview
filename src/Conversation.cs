using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What was opened, moved, changed and searched in the last two minutes, and on which screen.
/// It turns "it", "there", "again", "the other one" and half sentences into a whole request.
/// Kept in memory only. It never acts: the whole request goes through the same checks and questions as any other.</summary>
internal sealed partial class Conversation
{
    internal const int Lasts=120_000;   // Older things are not guessed at.
    long recalled;                      // When "what did you just do?" was answered with the last step.
    internal const int UndoLasts=45_000;// "Undo that" soon means the person's own typing again.

    internal sealed class Thing{
        internal string Name="";internal nint Window;internal uint Process;internal string Class="";
        internal string? Site;internal bool Browser;internal long Time;
        internal bool Is(Desktop.WindowFact f)=>f.Handle==Window && f.Process==Process && f.Class==Class;
        internal void Bind(Desktop.WindowFact f){Window=f.Handle;Process=f.Process;Class=f.Class;Browser=f.Browser;}
    }
    /// <param name="Kind">open, site, search, find, newtab, maximize, minimize, restore, show, move, close, closetab,
    /// scroll, zoom, tab, back, volume, mute, brightness, wifi, bluetooth, key, type or other</param>
    /// <param name="Way">The direction or state: down, up, on, off and so on.</param>
    /// <param name="Done">False while a question waits, and when the answer was no.</param>
    internal sealed record Step(string Kind,string Request,long Time,Thing? Thing=null,string Way="",bool Done=true,
        int From=0,int To=0,bool WasMin=false,bool WasMax=false,int? Level=null,string Term="",string Where="",System.Drawing.Rectangle Was=default,
        bool Brief=false); // Brief: only the last two minutes, never the last hour.
    /// <summary>The PC as it is now. Tests hand in a pretend one.</summary>
    internal sealed record Pc(long Now,Desktop.WindowFact? Front,Func<nint,Desktop.WindowFact?> Read,Func<string,Desktop.WindowFact?> Find,
        Func<string,string?> App,Func<string,string?> Site,Func<string,bool> Screen,int Screens,
        Func<nint,string?>? Title=null,bool Answer=false);
    /// <summary>A whole request, windows to change, or a reply. Exactly one of the last two is set, or neither.</summary>
    internal sealed record Follow(string Request,Desktop.NamedWindow[]? Windows=null,string? Reply=null,PointedFile? File=null,(string Where,string Term)? Find=null);

    readonly System.Threading.Lock gate=new();
    readonly List<Thing> things=[];  // Last one first.
    readonly List<Step> steps=[];    // Last one first.
    nint frontBefore,frontAfter;     // The window in front around the last step that was about a window. 0 is not known yet.
    const nint Nothing=-1;           // No window was in front then, so any window in front now came later.
    nint page;                       // The window in front after the last step of any kind.
    string choosing="";string[] offered=[];long choosingUntil; // "Notepad or Word?" was asked for this change.

    bool aside;                      // The last thing was an answer, not a step.
    string question="";long questionTime; // The last question somebody asked GODVIEW, for "search that".
    /// <param name="asked">A question in the person's own words. Nothing private is handed in.</param>
    internal const string Kept="?";   // It had private words, so only that it was asked is known.
    internal void Answer(string asked="",long now=0){lock(gate){aside=true;missed="";question=asked;questionTime=now;}}
    /// <summary>These words need the request before them, so a part of a longer sentence with them is read like a sentence of its own.</summary>
    internal static bool Leans(string part)=>Regex.IsMatch(part,@"(?i)\b(?:it|that|them|there|both|other|again)\b");
    /// <summary>"Come on, open Notepad" without the push. A name such as "Come On Eileen" stays.</summary>
    internal static string Urged(string q)=>Regex.Match(q,@"(?i)^(?:(?:okay|ok|oh|hey|yeah|alright|all right|so|and)[,\s]+)*(?:(?:come on|one (?:more|last|other) thing|by the way|before i forget)[,.!:\s]+)+(?=(?:(?:just|please|now|can you|could you)[,\s]+)*(?:open|close|launch|start|go|show|put|make|move|turn|set|mute|unmute|minimi[sz]e|maximi[sz]e|scroll|search|play|pause|click|type|bring|switch)\b)") is {Length:>0} push?q[push.Length..]:q;
    /// <summary>A change to "it" that is clear by itself: "put it on the second screen", "bring it back".</summary>
    internal static bool Part(string part)=>Regex.IsMatch(part,@"(?i)^(?:(?:put|move|send|bring|get|throw|drag) (?:it|that|that one|this)(?: over)? (?:to|on|onto) (?:the |my )?(?:\w+ ){0,2}(?:screen|monitor|display)(?: (?:one|two|three|four|\d))?|(?:put|move|bring|send) (?:it|that) back|make (?:it|that)(?: (?:a (?:bit|little)|much))? (?:bigger|larger|smaller|full ?screen)|(?:hide|enlarge|expand) (?:it|that))$");
    /// <summary>After "stop" no question is open.</summary>
    internal void DropChoice(){lock(gate)choosing="";}
    internal void Clear(){lock(gate){things.Clear();steps.Clear();past.Clear();kept.Clear();told=null;working=null;question="";missed="";recalled=0;frontBefore=frontAfter=page=0;choosing="";}}
    /// <summary>How much a name was part of the last two minutes: 1 for the last thing, 0 for something not mentioned.</summary>
    internal double Weight(string name)=>Weight(name,Environment.TickCount64);
    internal double Weight(string name,long now)
    {
        lock(gate){
        int at=things.FindIndex(t=>Same(t.Name,name) || t.Site!=null && Same(t.Site,name));
        if(at<0 || now-things[at].Time is <0 or >=Lasts)return 0;
        return (1-(now-things[at].Time)/(double)Lasts)/(1+at*0.5);
        }
    }
    static bool Same(string a,string b)=>Plain(a)==Plain(b);
    static string Plain(string s)=>Regex.Replace(s.ToLowerInvariant(),@"^(?:google|microsoft) (?=chrome|edge|word|excel|powerpoint)|[^\p{L}\p{N}]","");

    // ---- What happened -------------------------------------------------------------------------------------------

    internal void Add(Step step,nint before,nint after){lock(gate)Put(step,before,after);}
    /// <summary>When something was last done here, 0 for never.</summary>
    internal long LastDid{get{lock(gate)return steps.FirstOrDefault(s=>s.Kind!="other" && s.Done)?.Time??0;}}
    void Put(Step step,nint before,nint after)
    {
        steps.Insert(0,step);if(steps.Count>12)steps.RemoveAt(12);missed="";
        Keep(step);
        page=after;choosing="";aside=false;question="";
        if(step.Thing is not {} t)return;
        // Scrolling or the volume says nothing about which window "it" is.
        // An app was opened, but its window isn't there yet: whatever is in front later came since. After a minimize or
        // a close Windows brings the next window forward by itself a moment later, so then it stays unknown.
        frontBefore=before;frontAfter=after==0 && !(step.Kind is "minimize" or "close")?Nothing:after;
        things.RemoveAll(x=>ReferenceEquals(x,t) || t.Window!=0 && x.Window==t.Window || t.Window==0 && x.Window==0 && Same(x.Name,t.Name));
        t.Time=step.Time;
        if(!(step.Kind=="close" && step.Done))things.Insert(0,t);
        if(things.Count>8)things.RemoveAt(8);
    }
    /// <summary>The window that is in front now, whenever that changes. An app that was opened shows its window a moment after
    /// the answer. From then on a window that was there before is one the person went back to.</summary>
    internal void Saw(nint front,Func<nint,Desktop.WindowFact?> read)
    {
        Thing? t;
        lock(gate){if(front==0 || things.Count==0 || frontAfter==front || steps.Find(s=>s.Thing!=null)?.Kind is not ("open" or "show" or "restore"))return;t=things[0];}
        if(t.Site!=null || read(front) is not {} f)return;
        // Some apps show a small start window first, and close it when their real one is there.
        nint was=t.Window;bool next=was==0 || was!=front && f.Process==t.Process && !(read(was) is {} old && t.Is(old));
        if(!(next?Same(f.App,t.Name):t.Is(f)))return;
        lock(gate)if(things.Count>0 && ReferenceEquals(things[0],t) && t.Window==was){if(next)t.Bind(f);frontAfter=front;}
    }
    // The window in front that was scrolled, clicked or typed in last.
    (Desktop.WindowFact Window,long Time)? working;
    internal void Worked(Desktop.WindowFact window,long now){lock(gate)working=(window,now);}
    bool WorkedIn(Desktop.WindowFact f,Pc pc)=>working is {} w && w.Window.Handle==f.Handle && w.Window.Process==f.Process && pc.Now-w.Time is >=0 and <Lasts && (things.Count==0 || things[0].Is(f)); // Scrolling in another window doesn't make it the one that was just opened.
    /// <summary>The open question got its answer.</summary>
    internal void Answered(bool done,long now,nint before,nint after)
    {
        lock(gate){
            if(steps.Count==0 || steps[0].Done)return;
            var s=steps[0] with{Done=done,Time=now};past.Remove(steps[0]);steps.RemoveAt(0);
            Put(s,before,after);
        }
    }
    /// <summary>A step stopped or failed, so "again" must not repeat the one before it.</summary>
    internal void Lost(long now){lock(gate){steps.Insert(0,new("other","",now));missed="";}}
    string missed="";long missedTime; // The app or window that the last request named and that wasn't there.
    /// <summary>A request about this app or window failed. "It" in the next words is that one, so nothing else is changed for them.</summary>
    internal void Missed(string name,long now){lock(gate){steps.Insert(0,new("other","",now));missed=name;missedTime=now;}}
    // The whole sentence is about a window: "make it bold" and "send it to Anna" are something else.
    static readonly Regex ToIt=new(@"^(?:(?:please|just|now|then|and|ok|okay) )*(?:(?:(?:close|quit|exit|shut|minimi[sz]e|hide|maximi[sz]e|restore|get rid of|bring back|bring up|switch to|go (?:back )?to|full ?screen|enlarge|shrink) (?:it|that|them|that one|that window|that app)(?: (?:down|again|back|up))?|(?:make|get) (?:it|that|that one|that window) (?:bigger|larger|smaller|(?:a )?full ?screen|full size|go away)|(?:put|move|send|throw|drag|shift|bring|get) (?:it|that|them|that one|that window|that app) (?:back|over|over there|away|up|to the (?:front|back)|(?:over )?(?:to|on|onto) (?:the |my )?(?:(?:far )?(?:left|right|top|bottom)(?: (?:side|half|corner))?|(?:(?:left|right|other|next|main|first|second|third|big|small) )?(?:screen|monitor|display|side)(?: (?:\d|one|two|three))?)))|(?<undo>undo (?:it|that)|reverse (?:it|that)|take that back))(?: (?:please|now|again|for me|thanks))*$",RegexOptions.CultureInvariant);
    Follow? AfterMiss(string s,Pc pc)
    {
        if(missed=="" || pc.Now-missedTime is <0 or >=Lasts || ToIt.Match(s) is not {Success:true} m)return null;
        return new(s,Reply:m.Groups["undo"].Success?"The last step didn’t work, so there is nothing to undo.":"That didn’t work with "+missed+", so which window do you mean now?");
    }
    /// <summary>The site that was opened in this window, while its tab is the one in front.</summary>
    internal string OpenSite(nint window)
    {
        lock(gate)return things.FirstOrDefault() is {Site:{} site} t && (t.Window==window || t.Window==0) && steps.FirstOrDefault(x=>x.Kind is not ("scroll" or "zoom" or "maximize" or "move")) is {Kind:"site"} last && last.Where==site?site:"";
    }
    /// <summary>"Keep scrolling" is the step before it once more.</summary>
    internal Step[]? Same(long now)=>steps.Count>0 && steps[0].Kind=="scroll"?[steps[0] with{Time=now}]:null;
    internal Thing Known(Desktop.WindowFact f,string? name=null,string? site=null)
    {
        var t=things.FirstOrDefault(x=>x.Is(f))??new Thing{Name=name??f.App};
        t.Bind(f);if(site!=null){t.Site=site;t.Name=site;}
        return t;
    }

    // ---- What is meant -------------------------------------------------------------------------------------------

    const string It=@"(?<ref>it|that|this|them|that one|this one|(?:that|this|the) (?:window|app|program)|the other(?: one| window| app)?|the first(?: one| window| app)?|the last(?: one| window| app)?|both(?: of them| windows)?|them both|both)";
    const string Fine=@"(?: (?:a (?:little|bit|little bit|lot)|much|even|way))?";
    const string Verbs=@"^(?:open|launch|start|close|quit|exit|go|take|bring|show|scroll|click|press|tap|select|type|write|turn|set|make|mute|unmute|play|pause|stop|search|find|look|google|move|put|send|minimi[sz]e|maximi[sz]e|restore|zoom|read|tell|ask|call|buy|order|pay|delete|remove|copy|paste|save|undo|do|let|get|give|help|check|remind|wait|explain|say|try|switch|lock|play|cancel|post|share|book)\b";
    const string Talk=@"\b(?:i|i m|you|he|she|we|they|is|are|was|were|s|what|why|how|when|who|where|which|it|that|this|me|thanks|thank|okay|yes|no|but|if|because|day|time|thing|things|problem|idea|course|fine|good|great|nice|cool|better|enough|everything|nothing)\b";

    static bool Is(string s,string pattern)=>Regex.IsMatch(s,"^(?:"+pattern+")$");
    static string Words(string q)=>Regex.Replace(Regex.Replace(q.ToLowerInvariant().Replace('’','\''),@"(\d)\s*%","$1 percent").Replace("wi-fi","wifi"),@"[^\p{L}\p{N}]+"," ").Trim();

    // Takes off "okay, now … please". What is left is linked to the last request when a joining word was there.
    static string Core(string q,out bool linked)
    {
        string s=Words(q);linked=false;
        s=Regex.Replace(s,@"^i m (?:done|finished) with (?:it|that|this) (?:so |now |please )?(?=\S)","");
        for(int i=0;i<8;i++){
            var m=Regex.Match(s,@"^(?:(?:thanks|thank you)|(?<link>and then|and|also|then|now|no no|no|nope|actually|instead|oops|sorry|wait|hold on|hang on|never mind|i meant|i mean|not (?:that|this|it|there|here)(?: one)?|(?:(?:that s|it s|this is) (?:the )?|the )wrong(?: one| app| window| screen)?|(?:that s )?not (?:what i (?:meant|wanted|said)|the right one))|okay|ok|so|um+|uh+|please|well|alright|all right|oh|hey|just|great|good|perfect|cool|(?:can|could|would|will) you|go ahead and|let s|i want you to|i want to|come on|yeah|yep|like|you know|hmm+|all right|i said|(?:i|we) (?:still )?need(?:ed)? (?:it|that|this)(?: (?:one|though|still|now))*|(?:i|he|she|we|they) can t (?:see|read|hear)(?: (?:it|that|this|anything|well))*) (?=\S)");
            if(!m.Success)break;
            linked|=m.Groups["link"].Success;s=s[m.Length..];
        }
        // "The second one, I mean the second screen": what comes after counts, when nothing was asked for before it.
        if(Regex.Match(s,@"^(?<first>.{1,40}?) i mean(?:t)? (?=\S)") is {Success:true} meant && !Regex.IsMatch(meant.Groups["first"].Value,Verbs)){linked=true;s=s[meant.Length..];}
        // "That's the wrong one, I want Word."
        if(linked)s=Regex.Replace(s,@"^i (?:want|wanted|need|needed) (?=\S+(?: \S+)?$)","");
        for(int i=0;i<4;i++){
            var m=Regex.Match(s,@"(?<=\S) (?:(?<link>too|also|as well|instead)|please|for me|thanks|thank you|right now|now|real quick|you know|come on|okay|ok|all right|alright|i said|(?:so (?:that )?)?(?:i|you|he|she|we|they|everybody|everyone|people) (?:can|can t|could|cannot) (?:see|read|hear)(?: (?:it|that|this|anything|better|everything))*|(?<link>after all|was right|was better|was fine))$");
            if(!m.Success)break;
            linked|=m.Groups["link"].Success;s=s[..m.Index];
        }
        // "Make it bigger, no, smaller."
        s=Regex.Replace(s,"^(make (?:it|that|this) )(?:bigger|larger|smaller|full ?screen) (?:no |wait )+(?=(?:bigger|larger|smaller|full ?screen|normal)$)","$1");
        // "The other screen would be better."
        s=Regex.Replace(s,"(?<=(?:screen|monitor|display)) (?:would be|is|s|might be) (?:better|nicer|best|good)$","");
        return s;
    }
    /// <summary>A cheap look at the words alone, so an ordinary request costs nothing.</summary>
    internal bool Worth(string q)=>q.Length<=90 && q.IndexOfAny(['"','“','”','\n'])<0 && Words(q).Count(c=>c==' ')<12;

    /// <summary>Null means the words stand on their own, or the memory does not say what they mean.</summary>
    /// <param name="only">Only tells whether the words are clear. It asks nothing.</param>
    internal Follow? Resolve(string q,Pc pc,bool only=false){lock(gate)return Meaning(q,pc,only);}
    internal bool Asks(string q)=>Is(Words(q),@"what (?:did you just do|just happened)");
    Follow? Meaning(string q,Pc pc,bool only)
    {
        Fade(pc.Now);
        // Only the very next words can answer "Which one?", and only with a name that was offered.
        string asked=choosing;if(!only)choosing="";
        if(asked!="" && pc.Now<choosingUntil && offered.FirstOrDefault(x=>Same(x,Regex.Replace(Core(q,out _),"^the ",""))) is {} picked)return Named(asked,picked,pc,said:true);
        if(Asks(q) && steps.Count+things.Count==0)return new(q,Reply:"I haven’t done anything in the last few minutes.");
        if(!Worth(q))return null;
        if(Exchange(q,pc) is {} other)return other;
        string s=Core(q,out bool linked);
        if(Regex.IsMatch(s,@"\b(?:don t|do not|dont|never|not|won t|unless|except|without|if)\b"))return null;
        var last=steps.FirstOrDefault();
        if(AfterMiss(s,pc) is {} failed)return failed;
        if(OfQuestion(s,pc) is {} about)return about;
        if(Clear(q,s,last,pc,only) is {} clear)return clear;
        var follow=Asked(s,last,pc);
        if(follow!=null || q.TrimEnd().EndsWith('?') && !linked && !Is(s,@"(?:what|how) about .+") && Regex.IsMatch(s,"^(?:is|are|was|were|does|do|did|why|when|who|where|which|what|how)\\b"))return follow;
        var first=Regex.Match(Words(q),@"^(?:(?:okay|ok|so|well|oh|um|uh) )*(?<link>and|also|now|then)\b");
        joined=first.Groups["link"].Value;
        wishes=Regex.IsMatch(Words(q),@"\b(?:i|we) (?:d like|would like|want|need|have|wish) to go\b");
        corrected=Is(Words(q),@"(?:no no?|no) .+|.+ instead(?: please)?");
        if(last==null && things.Count==0)return Earlier(s,linked,last,pc)??About(s,pc)??Tied(q);
        return Next(s,linked,last,pc)??Repeat(s,last,pc)??Undo(s,linked,last,pc)??Window(s,linked,last,pc)??Screen(s,linked,last,pc)??Return(s,pc)??Other(s,last,pc)??
            Lookup(s,pc)??Open(s,last,pc)??Earlier(s,linked,last,pc)??Swap(s,linked,pc)??About(s,pc)??Tied(q);
    }
    /// <summary>Drops what is too old.</summary>
    internal void Fade(long now)
    {
        lock(gate){
            steps.RemoveAll(x=>now-x.Time is <0 or >=Lasts);
            things.RemoveAll(x=>now-x.Time is <0 or >=Lasts);
            FadeEarlier(now);
        }
    }

    bool corrected;   // "No, dogs" and "dogs instead".
    string joined=""; // The word that ties a request to the one before it, when it starts with one.
    static string Gone(Thing t)=>t.Name+(t.Window==0?" is still opening.":" isn’t open anymore.");
    // "What did you just do?" and "where is it?" are answered from the record. No AI model guesses.
    Follow? Asked(string s,Step? last,Pc pc)
    {
        var did=Regex.Match(s,@"^what (?:did you (?:just )?(?<do>do|open|close|change|move|minimi[sz]e|maximi[sz]e|turn (?:on|off)|search(?: for)?)|was that|just happened|did you do just now)$");
        if(did.Success){
            string d=did.Groups["do"].Value;
            var step=steps.FirstOrDefault(x=>x.Kind!="other" && (d switch{
                "open"=>x.Kind is "open" or "site" or "newtab","close"=>x.Kind is "close" or "closetab","move"=>x.Kind=="move",
                "change"=>x.Kind is not ("open" or "site" or "search" or "find"),""or"do"=>true,
                _=>d.StartsWith("min")?x.Kind=="minimize":d.StartsWith("max")?x.Kind=="maximize":d.StartsWith("turn")?x.Way is "on" or "off":x.Kind is "search" or "find"}));
            if(step==null)return last?.Kind=="other"?null:new(s,Reply:"Nothing like that in the last few minutes.");
            // Something later was done without a record, so this would be the wrong answer.
            if(d is "" or "do" && last!.Kind=="other")return null;
            // Hearing what was done and then "undo that" is one thought, however long the answer took.
            if(ReferenceEquals(step,last))recalled=pc.Now;
            return new(s,Reply:Tell(step));
        }
        bool screen=Is(s,@"(?:what|which) (?:screen|monitor|display) is (?:it|that)(?: on)?|(?:what|which) (?:screen|monitor|display) did (?:it|that) go to");
        if(!screen && !Is(s,@"where (?:is|s|did|has) (?:it|that)(?: go| gone)?"))return null;
        if(last is {Kind:"close",Done:true})return new(s,Reply:"I closed "+last.Thing!.Name+".");
        if(things.Count==0)return null;
        if(Subject(pc) is not {} it)return new(s,Reply:Gone(things[0]));
        return new(s,Reply:it.Now.App+(it.Now.Min?" is minimized.":" is on screen "+it.Now.Screen+"."));
    }
    static string Tell(Step x)
    {
        string name=x.Thing?.Name??"the window";
        if(!x.Done)return "You asked me to "+Lower(x.Request)+". That isn’t done.";
        return x.Kind switch{
            "open"=>"I opened "+name+".","site"=>"I opened "+name+".","newtab"=>"I opened a new tab.","closetab"=>"I closed a tab.",
            "maximize"=>"I made "+name+" fill the screen.","minimize"=>"I minimized "+name+".","restore"=>"I brought "+name+" back to its normal size.",
            "show"=>"I brought "+name+" to the front.","close"=>"I closed "+name+".",
            "move"=>"I moved "+name+" to screen "+x.To+".","search"=>"I searched "+x.Where+" for “"+x.Term+"”.","find"=>"I searched this page for “"+x.Term+"”.",
            "volume"=>x.Level is int v?$"I set the volume to {v}%.":"I turned the volume "+x.Way+".","mute"=>x.Way=="on"?"I turned the sound back on.":"I muted the sound.",
            "brightness"=>x.Level is int b?$"I set the brightness to {b}%.":"I turned the brightness "+x.Way+".",
            "wifi"=>"I turned Wi-Fi "+x.Way+".","bluetooth"=>"I turned Bluetooth "+x.Way+".",
            "scroll"=>"I scrolled "+x.Way+".","zoom"=>"I zoomed "+x.Way+".","tab"=>"I went to the "+x.Way+" tab.","back"=>"I went "+x.Way+" one page.",
            "type"=>"I typed what you said.",_=>"I did this: "+Lower(x.Request)+"."};
    }
    static string Lower(string s)=>s.Length>1 && char.IsUpper(s[0]) && !char.IsUpper(s[1]) && s[1]!='\''?char.ToLowerInvariant(s[0])+s[1..]:s;

    // The window the last request was about. When another window came to the front since, the person is looking at that one.
    (Desktop.WindowFact Now,Thing? Thing)? Subject(Pc pc)
    {
        var front=pc.Front;
        if(things.Count==0)return front==null?null:(front,null);
        if(front!=null && WorkedIn(front,pc))return (front,Known(front));
        var t=things[0];
        if(t.Window==0 && Seek(t,pc) is not {})return front!=null && front.Handle!=frontBefore && front.Handle!=frontAfter?(front,null):null;
        var fact=pc.Read(t.Window);
        if(fact==null || !t.Is(fact))return null; // It closed. Never use another window in its place.
        if(front?.Handle==t.Window)frontAfter=t.Window;
        if(front==null || front.Handle==t.Window)return (fact,t);
        if(frontAfter==0 || frontAfter==t.Window && steps.FirstOrDefault()?.Kind=="minimize"){frontAfter=front.Handle;return (fact,t);}
        return front.Handle==frontAfter?(fact,t):(front,null);
    }
    // A launched app shows its window a moment later. A page opens in whichever browser is in front.
    static Desktop.WindowFact? Seek(Thing t,Pc pc)
    {
        Desktop.WindowFact? Named(string name)=>pc.Front is {} f && Same(f.App,name)?f:pc.Find(name);
        // Every page of Settings is in the one window that is named only "Settings". A program such as "Java settings" goes first.
        var found=t.Site!=null?pc.Front is {Browser:true} b?b:null:Named(t.Name)??(t.Name.EndsWith(" settings",StringComparison.OrdinalIgnoreCase)?Named("Settings"):null);
        if(found!=null)t.Bind(found);
        return found;
    }

    // Closing asks nothing when the window is from the last requests, is in front right now, and nothing can be lost.
    Desktop.NamedWindow Aim(string kind,Desktop.WindowFact f,Pc pc,string? display=null)=>new(kind,f.App,display,f.Handle,
        kind=="close" && pc.Front?.Handle==f.Handle && !f.Min && CloseRequest.Safe(f.Program) && (things.Any(t=>t.Is(f)) || WorkedIn(f,pc)));
    internal static string Place(string display)=>display.StartsWith("display ")?display:"the "+display;
    static string Say(Desktop.NamedWindow w)=>w.Kind=="move"?"move "+w.App+" to "+Place(w.Display!):w.Kind=="show"?"bring "+w.App+" to the front":w.Kind+" "+w.App;
    Follow Change(string kind,Desktop.WindowFact f,Pc pc,string? display=null){var w=Aim(kind,f,pc,display);return new(Say(w),[w]);}
    static Follow Unsure(Follow f)=>f with{Windows=[..f.Windows!.Select(w=>w with{Sure=false})]};
    Follow Named(string kind,string app,Pc pc,string? display=null,bool said=false)
    {
        if(things.FirstOrDefault(t=>Same(t.Name,app) && t.Window!=0) is {} t && pc.Read(t.Window) is {} f && t.Is(f)){
            var known=Change(kind,f,pc,display);
            // The name was the answer to "Which one?", so it isn't asked again.
            return said?known with{Windows=[known.Windows![0] with{Sure=kind=="close" && CloseRequest.Safe(f.Program)}]}:Unsure(known);
        }
        var w=new Desktop.NamedWindow(kind,app.ToLowerInvariant(),display);return new(Say(w with{App=app}),[w]);
    }
    List<Desktop.WindowFact> Alive(Pc pc)
    {
        var list=new List<Desktop.WindowFact>();
        foreach(var t in things){
            if(t.Window==0)Seek(t,pc);
            if(t.Window!=0 && pc.Read(t.Window) is {} f && t.Is(f) && list.All(x=>x.Handle!=f.Handle))list.Add(f);
        }
        return list;
    }
    static string Either(IEnumerable<Desktop.WindowFact> list)=>string.Join(" or ",list.Select(f=>f.App).Distinct());

    // Which windows a word such as "it", "the other one" or "both" stands for.
    (Desktop.WindowFact[] Windows,string? Reply)? Pick(string word,string kind,Pc pc)
    {
        if(word is "") return null;
        // After a search, "show me the first one" is about the results.
        if((word.StartsWith("the first") || word.StartsWith("the last")) && steps.FirstOrDefault(x=>x.Kind is not ("scroll" or "zoom"))?.Kind is "search" or "find")return null;
        if(word.StartsWith("the other") || word.StartsWith("the first") || word.StartsWith("the last") || word.StartsWith("both") || word is "them" or "them both"){
            var all=Alive(pc);
            if(word.StartsWith("both") || word is "them" or "them both")
                return all.Count<2?([],"I only remember "+(all.Count==1?all[0].App+".":"no windows from the last few minutes.")):
                    all.Count>2 && word!="them"?([],"I remember more than two. Which two do you mean?"):
                    kind=="close"?([],"I close one window at a time. Say “close "+all[0].App+"” or “close "+all[1].App+"”."):([..all],null);
            if(word.StartsWith("the last") && all.Count>0)return ([all[0]],null);
            if(word.StartsWith("the first") && all.Count>1)return ([all[^1]],null);
            var now=Subject(pc)?.Now.Handle;
            // After a close, the other one is whichever is left.
            var others=all.Where(f=>f.Handle!=now || steps.FirstOrDefault() is {Kind:"close",Done:true}).ToArray();
            if(others.Length==1)return ([others[0]],null);
            if(others.Length==0 && Before(pc,now??pc.Front?.Handle??0) is {} earlier)return ([earlier],null);
            // Nothing else is remembered. After a close, the window that is left in front is the other one.
            if(others.Length==0 && steps.FirstOrDefault() is {Kind:"close",Done:true} shut && pc.Front is {Min:false} left && !Same(left.App,shut.Thing?.Name??""))return ([left],null);
            if(others.Length==0)return ([],"I don’t know of another window right now.");
            choosing=kind;offered=[..others.Select(f=>f.App).Distinct()];choosingUntil=pc.Now+45_000;
            return ([],"Which one do you mean, "+Either(others)+"?");
        }
        if(Subject(pc) is {} it)return ([it.Now],null);
        // "This window" is the one that the person looks at. A page that is still on its way doesn't change that.
        if(things.Count>0 && things[0].Window==0 && pc.Front!=null && Regex.IsMatch(word,"^this (?:window|app|program)$"))return null;
        return things.Count>0?([],Gone(things[0])):null;
    }

    // "Again", "more", "too far", "a bit higher" and "make it 40" go on with the last change.
    Follow? Repeat(string s,Step? last,Pc pc)
    {
        if(last==null)return null;
        bool amount=last.Kind is "scroll" or "zoom" or "volume" or "brightness";
        bool again=Is(s,@"again|(?:do|repeat) (?:it|that|this|the same|the same thing)(?: once| one time)?(?: more| again)?|do it one more time|repeat|(?:one|once) more(?: time)?|another(?: one)?|same again|same thing again");
        string down=last.Kind is "volume" or "brightness" && Is(s,"(?:a (?:little|bit|little bit)|even|much|way|slightly)? ?less")?Turn(last.Kind,"down"):"";
        if(down!="")return new(down);
        bool more=amount && Is(s,@"more|"+@"(?:some|even|a (?:little|bit|little bit|(?:whole )?lot)|a little|much|lots?|way) (?:more|further|farther)|keep going|keep (?:on )?(?:scrolling|zooming)|go on|further|farther|carry on|bit more|little more");
        // Scrolling, zooming and tabs belong to the page that was in front.
        bool here=pc.Front==null || pc.Front.Handle==page || page==0;
        if(last.Kind is "scroll" or "zoom" or "tab" or "back" or "newtab" or "closetab" or "find" or "key" && !here)return again || more?new(s,Reply:"Another window is in front now, so I left it alone."):null;
        if(last.Kind=="tab" && Regex.Match(s,"^(?:the |go )?(?<w>next|previous|back)(?: one)?$") is {Success:true} near)return new(Turn("tab",near.Groups["w"].Value=="next"?"next":"previous"));
        if(again || more){
            // After an answer, "again" is about the answer.
            if(last.Kind=="other" || aside && !more)return null;
            // "Do it" and "another one" are too vague to close one more tab.
            if(last.Kind=="closetab" && !Is(s,@"again|(?:one|once) more(?: time)?|do (?:it|that) (?:again|one more time|once more)"))return null;
            if(last.Kind=="type")return new(s,Reply:"I typed that once already. I don’t repeat typing by myself.");
            if(last.Kind is "volume" or "brightness" && more){
                var size=HowMuch.Take(s).Size;
                // After "a bit darker", "more" goes on in the same direction and by the same amount.
                if(last.Way is "up" or "down" && size!=HowMuch.Size.Plain)return new(Turn(last.Kind,last.Way)+HowMuch.Words(size));
                if(last.Level!=null)return new(Turn(last.Kind,"up")+HowMuch.Words(size));
            }
            if(last.Kind=="close")return Named("close",last.Thing!.Name,pc);
            if(last.Kind is "maximize" or "minimize" or "restore" or "show" or "move" && last.Thing is {} t)return Named(last.Kind,t.Name,pc,last.Kind=="move"?"display "+last.To:null);
            return new(last.Request);
        }
        if(Is(s,@"(?:that s |it s )?(?:way |a (?:bit|little) )?too (?:much|far|high|low|big|small|bright|dark|loud|quiet)|(?:the )?(?:other|opposite|wrong) way(?: around)?") && Is(last.Way,"up|down|left|right|in|out|next|previous|back|forward")){
            string way=Regex.Match(s,"loud|bright|big|high|quiet|dark|small|low").Value switch{"loud" or "bright" or "high"=>"down","big"=>"out","quiet" or "dark" or "low"=>"up","small"=>"in",_=>Against(last.Way)};
            if((way is "in" or "out")!=(last.Kind=="zoom"))return last.Kind=="zoom"?new(Turn("zoom",Against(last.Way))):null;
            return new(Turn(last.Kind,way));
        }
        if(last is {Kind:"maximize",Done:true,Thing:{} large} && Is(s,"(?:that s |it s )?(?:way |much |a (?:bit|little) )?too (?:big|large|much)") && pc.Read(large.Window) is {Max:true} wide && large.Is(wide))return Change("restore",wide,pc);
        if(amount && last.Way=="" && Regex.Match(s,"^(?:that s |it s )?(?:way |much |a (?:bit|little) )?too (loud|high|bright|quiet|low|dark)$") is {Success:true} strong)
            return new(Turn(last.Kind,strong.Groups[1].Value is "loud" or "high" or "bright"?"down":"up"));
        if(amount){
            var to=Regex.Match(s,"^(?:"+(last.Kind is "scroll" or "zoom"?"go |"+last.Kind+" ":"turn it ")+@"|make it |put it )?(?:back |a (?:bit|little|little bit|lot) |much |even |way |slightly |just a bit |bit )*(?<w>up|down|higher|lower|louder|quieter|softer|brighter|darker|dimmer|bigger|larger|smaller|in|out)(?: a (?:bit|little|little bit|lot)| again| more| slightly)*$");
            string? way=to.Success?(last.Kind,to.Groups["w"].Value) switch{
                ("scroll","up" or "higher")=>"up",("scroll","down" or "lower")=>"down",
                ("zoom","in" or "bigger" or "larger")=>"in",("zoom","out" or "smaller")=>"out",
                ("volume","up" or "higher" or "louder")=>"up",("volume","down" or "lower" or "quieter" or "softer")=>"down",
                ("brightness","up" or "higher" or "brighter")=>"up",("brightness","down" or "lower" or "darker" or "dimmer")=>"down",_=>null}:null;
            if(way!=null)return new(Turn(last.Kind,way)+(last.Kind is "volume" or "brightness"?HowMuch.Words(HowMuch.Take(s).Size):""));
            // "Half", "all the way up", "make it max".
            if(last.Kind is "volume" or "brightness" && HowMuch.Level(Regex.Replace(s,"^(?:(?:make|set|put|turn|change) (?:it|that) )?(?:back )?(?:(?:up|down) )?(?:to |at )?","")) is int word)return new("set the "+last.Kind+" to "+(word==100?"max":word==0?"minimum":"half"));
            var level=Regex.Match(s,@"^(?:(?:that s |it s )?(?:way |much |a (?:bit|little) )?too (?:loud|quiet|high|low|bright|dark|much) )?(?:(?:make|set|put|turn|change) (?:it|that)(?: up| down)? ?)?(?:go )?(?:back )?(?:to |at )?(?<n>\d{1,3}|[a-z]+(?: [a-z]+)?)(?: percent)?$");
            if(level.Success && last.Kind is "volume" or "brightness" && Number(level.Groups["n"].Value) is int n && (s.Contains(' ') || last.Level!=null))
                return new("set the "+last.Kind+" to "+n);
        }
        var power=Regex.Match(s,@"^(?:(?:turn|switch) (?:it|that|them) )?(?:back )?(?<to>on|off)(?: again)?$");
        if(power.Success && last.Kind is "wifi" or "bluetooth" or "mute"){
            string to=power.Groups["to"].Value;
            return new(last.Kind=="mute"?to=="on"?"unmute":"mute":Turn(last.Kind,to));
        }
        return null;
    }
    static int? Number(string word)=>int.TryParse(word,out int n)?n is >=0 and <=100?n:null:Actions.SpokenNumber(word) is >=0 and <=100 and int spoken?spoken:null;
    static string Against(string way)=>way switch{"up"=>"down","down"=>"up","left"=>"right","right"=>"left","in"=>"out","out"=>"in","next"=>"previous","previous"=>"next","other"=>"other","back"=>"forward","on"=>"off","off"=>"on",_=>"back"};
    static string Turn(string kind,string way)=>kind switch{"scroll"=>"scroll "+way,"zoom"=>"zoom "+way,"tab"=>way+" tab","back"=>"go "+way,"wifi"=>"turn "+way+" Wi-Fi","bluetooth"=>"turn "+way+" Bluetooth",
        _=>"turn the "+kind+" "+way};

    // "Undo that" takes back what this app did. Typing, pages and older things keep the usual undo.
    Follow? Undo(string s,bool linked,Step? last,Pc pc)
    {
        bool undo=Is(s,@"undo(?: (?:it|that|this))?|reverse (?:it|that)|take that back|(?:change|switch|turn) (?:it|that) back");
        bool back=Is(s,@"(?:put|move|bring|send|get|take|open|show) (?:me )?(?:it|that|that one|that window) (?:back(?: up)?|up again|again)(?: (?:to )?(?:where|how|the way) it was)?(?: before| again)?|(?:bring|get) back (?:it|that)|reopen (?:it|that)");
        if(Is(s,"(?:put|move|bring|send|get) (?:them|both|them both|both of them) back(?: again)?"))return BothBack(s,pc);
        // Out of the windows that are away now.
        if(Regex.Match(s,"^(?:bring|get|put) (?:back (?<x>the (?:other|first|last)(?: one| window| app)?)|(?<x>the (?:other|first|last)(?: one| window| app)?) back)(?: up| again)?$") is {Success:true} which){
            var away=Alive(pc).Where(f=>f.Min).ToArray();string w=which.Groups["x"].Value;
            if(away.Length==0)return null;
            if(away.Length==1 || w.StartsWith("the last"))return Change("restore",away[0],pc);
            if(w.StartsWith("the first") || away.Length==2)return Change("restore",away[^1],pc);
            choosing="restore";offered=[..away.Select(f=>f.App).Distinct()];choosingUntil=pc.Now+45_000;
            return new(s,Reply:"Which one do you mean, "+Either(away)+"?");
        }
        if(Regex.Match(s,"^(?:bring|get|put) (?:back (?<x>.+)|(?<x>.+) back)(?: up| again)?$") is {Success:true} named && pc.App(named.Groups["x"].Value) is {} app)return Back(app,pc);
        if(last==null || !(undo || back || s=="go back" && (last.Kind=="tab" || corrected && last.Kind=="move" && pc.Front?.Browser!=true) || s=="back" && joined!="" && last.Kind=="move"))return null;
        // "Show it again" after a minimize in between still means that window.
        if(back && last.Kind is not ("minimize" or "maximize" or "move" or "close") && Subject(pc) is {Thing:not null,Now:{Min:true} low})return Change("restore",low,pc);
        // "Move it back" takes back the move, also when its size was changed since.
        if(last.Kind is "maximize" or "restore" && Is(s,"(?:move|send) (?:it|that) back(?: again)?") && steps.FirstOrDefault(x=>x.Kind=="move" && x.Done && ReferenceEquals(x.Thing,last.Thing)) is {} moved)last=moved;
        // "No, undo that" right after typing.
        if(undo && linked && last.Kind=="type")return new("undo that");
        if(!last.Done || last.Kind is "other" or "key" or "type" or "search" or "find" or "site" or "newtab" or "closetab" or "back" || undo && (recalled>last.Time?pc.Now-recalled>=Lasts:pc.Now-last.Time>=UndoLasts))return null;
        if(last.Kind=="close")return last.Thing!.Site!=null?null:new("open "+last.Thing.Name);
        if(last.Kind=="open")return s!="undo" && undo && Subject(pc) is {Thing:not null} opened?Unsure(Change("close",opened.Now,pc)):back && Is(s,@"open .+")?new("open "+last.Thing!.Name):null;
        if(last.Kind is "maximize" or "minimize" or "restore" or "move" or "show"){
            var t=last.Thing!;
            if(pc.Read(t.Window) is not {} f || !t.Is(f))return new(s,Reply:t.Name+" isn’t open anymore.");
            return last.Kind switch{
                "minimize"=>Change("restore",f,pc),"maximize"=>last.WasMin?Change("minimize",f,pc):Change("restore",f,pc),
                "restore"=>Change(last.WasMin?"minimize":"maximize",f,pc),
                "move" when !last.Was.IsEmpty && last.From>0 && last.From<=pc.Screens=>Back(f,last,pc),
                "move"=>last.From>0 && last.From<=pc.Screens?Change("move",f,pc,"display "+last.From):new(s,Reply:"The screen it was on isn’t connected now."),
                _=>null};
        }
        if(back && !Regex.IsMatch(s,"^(?:put|turn) "))return null;
        if(last.Kind is "volume" or "brightness" && last.Level!=null)return last.From>0?new("set the "+last.Kind+" to "+last.From):null;
        if(last.Kind=="mute")return new(last.Way=="off"?"unmute":"mute");
        return new(Turn(last.Kind,Against(last.Way)));
    }

    // Back to the exact place it was dragged away from.
    Follow Back(Desktop.WindowFact f,Step x,Pc pc)
    {
        var back=Change("move",f,pc,"display "+x.From);
        return back with{Windows=[back.Windows![0] with{At=new(x.Was.X+x.Was.Width/2,x.Was.Y+x.Was.Height/2)}]};
    }
    /// <summary>The window "it" stands for now.</summary>
    /// <param name="mine">Only a window from the last requests, not just the one in front.</param>
    internal Desktop.WindowFact? Current(Pc pc,bool mine=false){lock(gate){Fade(pc.Now);return mine && things.Count==0?null:Subject(pc)?.Now;}}
    // "Bring Spotify back" depends on what happened to Spotify.
    Follow? Back(string app,Pc pc)
    {
        var step=steps.FirstOrDefault(x=>x.Done && x.Thing!=null && Same(x.Thing.Name,app) && x.Kind is "minimize" or "close" or "move");
        if(step?.Kind=="close")return new("open "+app);
        if(step==null || pc.Read(step.Thing!.Window) is not {} f || !step.Thing.Is(f))return null;
        if(f.Min)return Change("restore",f,pc);
        return step.Kind=="move" && step.From>0 && step.From<=pc.Screens?Change("move",f,pc,"display "+step.From):null;
    }
    // The last two steps were the same kind of change to two windows. Take back exactly those.
    Follow? BothBack(string s,Pc pc)
    {
        var two=steps.Take(2).ToArray();
        if(two.Length<2 || two[0].Kind!=two[1].Kind || two.Any(x=>!x.Done || x.Thing==null) || two[0].Kind is not ("minimize" or "maximize" or "move"))return null;
        var windows=new List<Desktop.NamedWindow>();
        foreach(var x in two){
            if(pc.Read(x.Thing!.Window) is not {} f || !x.Thing.Is(f))return new(s,Reply:x.Thing.Name+" isn’t open anymore.");
            if(x.Kind=="move" && (x.From<1 || x.From>pc.Screens))return new(s,Reply:"The screen it was on isn’t connected now.");
            windows.Add(Aim(x.Kind=="move"?"move":"restore",f,pc,x.Kind=="move"?"display "+x.From:null));
        }
        return new(string.Join(" and ",windows.Select(Say)),[..windows]);
    }

    // "Make it bigger", "hide it", "close the first one", "put that one on the other screen".
    Follow? Window(string s,bool linked,Step? last,Pc pc)
    {
        string kind="",word="",display="";bool size=false;
        Match m;
        if((m=Regex.Match(s,"^(?:make|get|blow) "+It+Fine+@" (?<to>bigger|larger|huge|big|as big as possible|full ?screen|full size|up|maximi[sz]ed|fill the screen)(?: again)?$")).Success && !(m.Groups["to"].Value=="up" && !s.StartsWith("blow"))){kind="maximize";size=m.Groups["to"].Value is "bigger" or "larger" or "big";}
        else if((m=Regex.Match(s,"^(?:maximi[sz]e|expand|enlarge|full ?screen) "+It+"(?: there| again)?$")).Success || (m=Regex.Match(s,"^fill the (?:whole )?screen with "+It+"$")).Success)kind="maximize";
        else if((m=Regex.Match(s,"^make "+It+Fine+@" (?<to>smaller|normal(?: size)?|normal again|small)(?: again)?$")).Success){kind="restore";size=true;}
        else if((m=Regex.Match(s,"^(?:restore|unmaximi[sz]e|unminimi[sz]e) "+It+"$")).Success || (m=Regex.Match(s,"^put "+It+" back to normal$")).Success)kind="restore";
        else if((m=Regex.Match(s,"^(?:minimi[sz]e|hide) "+It+"(?: again)?$")).Success || (m=Regex.Match(s,"^(?:get|move|put) "+It+" (?:out of (?:the|my) way|away|down)$")).Success)kind="minimize";
        else if((m=Regex.Match(s,"^(?:close|quit|exit|shut) "+It+"(?: again| down)?$")).Success || (m=Regex.Match(s,"^get rid of "+It+"$")).Success)kind="close";
        else if((m=Regex.Match(s,"^(?:bring|get|pull) "+It+" (?:back )?(?:to the front|forward|up)$")).Success || (m=Regex.Match(s,"^(?:show(?: me)?|focus(?: on)?|"+Going+@"(?: back)?(?: over)? to) "+It+"(?: again)?$")).Success)kind="show";
        else if((m=Regex.Match(s,"^(?:move|put|send|bring|throw|drag|shift|get) "+It+@"(?: over| back)? (?:to|onto|on|over to) (?:the |my )?(?<at>.+)$")).Success && pc.Screen(m.Groups["at"].Value)){kind="move";display=m.Groups["at"].Value;}
        else if((m=Regex.Match(s,"^(?:move|put|send|bring|throw|drag|shift|open) (?:"+It+@"|(?<app>.+?))(?: over)? there$")).Success)return There(m.Groups["ref"].Value,m.Groups["app"].Value,pc);
        else if((m=Regex.Match(s,"^(?:move|send|throw) "+It+" (?:over|across)$")).Success){kind="move";display="other display";}
        else if((m=Regex.Match(s,"^(?:a (?:bit|little) |much |even )?(?<to>bigger|larger|smaller|full ?screen)(?: again)?$")).Success && last?.Kind is "open" or "site" or "show" or "move" or "restore" or "maximize"){kind=m.Groups["to"].Value=="smaller"?"restore":"maximize";size=true;}
        else return null;
        word=m.Groups["ref"].Success?m.Groups["ref"].Value:"it";
        if(last==null && things.Count==0)return null;
        bool plain=word is "it" or "that" or "this" or "that one" or "this one" || (word.EndsWith("window") || word.EndsWith("app")) && !Regex.IsMatch(word,"^the (?:other|first|last)");
        if(plain){
            // Just after a close, "close it" is most likely the same request heard twice.
            if(things.Count==0 && last is {Kind:"close",Done:true,Thing:{Site:null} shut} && kind=="minimize" && word is ("it" or "that" or "that one") && pc.Now-last.Time<30_000)return new("open "+shut.Name); // "Wait no, minimize it instead": it comes back.
            // "It" was a tab a moment ago. No program is closed for a tab.
            if(kind=="close" && steps.FirstOrDefault(x=>x.Kind is not ("scroll" or "zoom")) is {Kind:"tab" or "newtab" or "closetab"} && (Subject(pc)?.Now??pc.Front) is {Browser:false} program)
                return new(s,Reply:"Do you mean the tab or "+program.App+"? Say “close the tab” or “close "+program.App+"”.");
            // "This window" a moment later is the next one the person looks at.
            if(things.Count==0 && word.StartsWith("this ") && pc.Front!=null && last is {Kind:"close"} && pc.Now-last.Time>3000)return null;
            if(things.Count==0 && last is {Kind:"close",Done:true})return new(s,Reply:kind=="close"?last.Thing!.Name+" is already closed.":last.Thing!.Name+" is closed now.");
            if(things.Count==0)return null;
            if(Subject(pc) is not {} it){
                // "This window" is the one the person looks at, whatever was done before. It needs no memory.
                if(word is "this window" or "this app" or "this program" && pc.Front!=null)return null;
                return new(s,Reply:Gone(things[0]));
            }
            bool front=pc.Front?.Handle==it.Now.Handle;
            // In a browser "bigger" is the page, unless the window itself was just opened or moved.
            if(size && front && it.Now.Browser && last?.Kind!="maximize" && (kind=="restore" || it.Now.Max || last?.Kind is not ("open" or "site" or "show" or "move" or "restore")))
                return new(kind=="maximize"?"zoom in":"zoom out");
            // A page is one tab. The window with every other tab stays.
            if(kind=="close" && front && it.Now.Browser && (it.Thing==null || it.Thing.Site!=null))return new("close it");
            if(kind=="show" && it.Now.Min)kind="restore";
            var change=Change(kind,it.Now,pc,display==""?null:display);
            // Just moved to the other screen, and still the last thing that was done: "it" is clear without being in front.
            // "This" is the window the person looks at, so it never skips the question for another one.
            if(kind=="close" && !word.StartsWith("this") && last is {Kind:"move",Done:true} && ReferenceEquals(last.Thing,it.Thing) && pc.Now-last.Time<30_000 && !it.Now.Min && CloseRequest.Safe(it.Now.Program))
                return change with{Windows=[change.Windows![0] with{Sure=true}]};
            // Another window came to the front since. It may be the one, so its name is asked.
            return it.Thing==null?Unsure(change):change;
        }
        if(Pick(word,kind,pc) is not {} pick)return null;
        if(pick.Reply!=null)return new(s,Reply:pick.Reply);
        var windows=pick.Windows.Select(f=>Aim(kind=="show" && f.Min?"restore":kind,f,pc,display==""?null:display)).ToArray();
        return new(string.Join(" and ",windows.Select(Say)),windows);
    }
    Follow? There(string word,string app,Pc pc)
    {
        int to=steps.FirstOrDefault(x=>x.Kind=="move")?.To??0;
        if(to==0)return null;
        if(to>pc.Screens)return new("there",Reply:"That screen isn’t connected now.");
        if(app!="")return pc.App(app) is {} name?Named("move",name,pc,"display "+to):null;
        if(Pick(word,"move",pc) is not {} pick)return null;
        return pick.Reply!=null?new("there",Reply:pick.Reply):Change("move",pick.Windows[0],pc,"display "+to);
    }
    // "No, the second monitor" and "on the other screen" move the thing the last request was about.
    Follow? Screen(string s,bool linked,Step? last,Pc pc)
    {
        var m=Regex.Match(s,@"^(?:(?:on|to|onto|in) )?(?:the |my )?(?<at>(?:[a-z0-9]+ ){0,2}(?:screen|monitor|display)(?: (?:number )?[a-z0-9]+)?)$");
        bool other=last?.Kind=="move" && Is(s,"(?:no )?(?:on |to )?the other(?: one)?");
        if(!other && !(m.Success && pc.Screen(m.Groups["at"].Value)) || last==null || things.Count==0)return null;
        if(last.Kind is not ("open" or "site" or "search" or "show" or "move" or "maximize" or "restore" or "minimize"))return null;
        if(Subject(pc) is not {} it)return new(s,Reply:Gone(things[0]));
        return Change("move",it.Now,pc,other?"other display":m.Groups["at"].Value);
    }
    const string Going="(?:go|switch|jump|hop|pop|head|flip|swap|get|take me|bring me|get me)";
    // "Go back to Notepad", "back to YouTube".
    Follow? Return(string s,Pc pc)
    {
        // Right after a change of tabs, "the other one" is the tab from before.
        if(steps.FirstOrDefault() is {Kind:"tab"} tab && (pc.Front==null || page==0 || pc.Front.Handle==page) && Is(s,"(?:go |switch )?back to the (?:other|last)(?: one)?"))return new(Turn("tab",Against(tab.Way)));
        if(Is(s,"switch back|go back to the (?:other|last) (?:one|window|app)|back to the other(?: one)?"))return Bring(pc);
        var m=Regex.Match(s,"^(?:"+Going+" )?back (?:over )?to (?:the |my )?(?<x>.+)$");
        if(!m.Success)return null;
        string x=m.Groups["x"].Value;
        if(things.Any(t=>t.Site!=null && Same(t.Site,x)) || steps.Any(p=>p.Kind=="site" && Same(p.Where,x)))return new("go to "+pc.Site(x));
        return things.Any(t=>Same(t.Name,x)) || steps.Any(p=>p.Thing!=null && Same(p.Thing.Name,x))?pc.App(x) is {} app?Named("show",app,pc):null:null;
    }
    Follow? Other(string s,Step? last,Pc pc)=>Is(s,"(?:no )?(?:the|that) other (?:one|window|app)|the other")?last is {Kind:"tab"}?new(Turn("tab",Against(last.Way))):last is {Kind:"scroll" or "find" or "other"}?null:Bring(pc,last is {Kind:"close" or "maximize" or "minimize"} l?l.Kind:"show"):null;
    Follow? Bring(Pc pc,string kind="show")
    {
        if(Pick("the other one",kind,pc) is not {} pick)return null;
        return pick.Reply!=null?new("the other one",Reply:pick.Reply):Unsure(Change(kind=="show" && pick.Windows[0].Min?"restore":kind,pick.Windows[0],pc));
    }

    static string? Engine(string? site)=>site?.Replace(" ","").ToLowerInvariant() switch{"youtube"=>"YouTube","google"=>"Google",_=>null};
    static string Search(string where,string term)=>where==""?"search for "+term:"search "+where+" for "+term;
    // "Search for that on YouTube", "look it up on Google", "search for cats there".
    Follow? Lookup(string s,Pc pc)
    {
        var found=steps.FirstOrDefault(x=>x.Kind is "search" or "find");
        var m=Regex.Match(s,@"^(?:(?:search|look)(?: for| up)?|google|find) (?:it|that|this|the same(?: thing)?)(?: up)?(?: (?:on|in|with) (?<at>.+))?$");
        if(m.Success){
            string? at=m.Groups["at"].Success?Engine(pc.Site(m.Groups["at"].Value)):s.StartsWith("google")?"Google":null;
            return found!=null && at!=null?new(Search(at,found.Term)):null;
        }
        m=Regex.Match(s,@"^search (?:it|that|this|there) for (?<x>.+)$");
        if(!m.Success)m=Regex.Match(s,@"^(?:search|look)(?: for| up)? (?<x>.+) there$");
        return m.Success && steps.FirstOrDefault(x=>x.Kind is "site" or "search") is {} site && Engine(site.Where) is {} where && !Regex.IsMatch(m.Groups["x"].Value,Talk)?new(Search(where,m.Groups["x"].Value)):null;
    }
    // "Open it again", "go there again", "open YouTube in it".
    Follow? Open(string s,Step? last,Pc pc)
    {
        if(last==null)return null;
        if(Is(s,@"(?:open|launch|start|run) (?:it|that|that one)(?: again| back up)?|(?:go|take me) (?:there|to it) again")){
            bool again=s.EndsWith("again") || s.EndsWith("up");
            if(last.Kind=="close" && last.Done && last.Thing!.Site==null)return new("open "+last.Thing.Name);
            if(last.Kind=="minimize" && pc.Read(last.Thing!.Window) is {} f && last.Thing.Is(f))return Change("restore",f,pc);
            if(again && last.Kind is "site" or "open")return new(last.Request);
            if(again && last.Kind=="closetab" && last.Where!="")return new("go to "+last.Where);
            return null;
        }
        var m=Regex.Match(s,@"^(?:open|go to|show) (?<x>.+) (?:in|on) (?:it|that|there)$");
        return m.Success && things.FirstOrDefault() is {} t && (t.Browser || Subject(pc)?.Now.Browser==true) && pc.Site(m.Groups["x"].Value) is {} site?new("go to "+site):null;
    }
    // "And Spotify", "Word too", "same for Word", "what about dogs", "on YouTube".
    const string Private=@"\b(?:my|your|our|us|him|her|his|them|their|tonight|tomorrow|today|yesterday|later|morning|evening|dinner|lunch|breakfast|mom|mum|dad|kids|home|password|gmail|email|mail|message|work|meeting|please|go|come|away|want|need|let|stop|wi ?fi|bluetooth|tab|volume|sound|louder|quieter|softer|brighter|darker|higher|lower|bigger|smaller|faster|slower|on|off|up|down|back)\b";
    const string Tasks=@"^(?:lower|raise|refresh|reload|compose|dim|brighten|log|sign|start|begin|record|create|add|draw|copy|cut|paste|print|download|upload|install|update|enable|disable|connect|disconnect|pair|eject|empty|rename|reply|forward|translate|summari[sz]e|clear|clean|reset|restart|shut|skip|rewind|next|previous|page|change|adjust|increase|decrease|reduce|boost|run|test|fix|sort|filter|fill|submit|answer|listen|watch|follow|unfollow|like|join|leave|eat|drink|sleep|come|keep|hold|pick|drop|drag|swipe|expand|collapse|highlight|mark|attach|insert|replace|format|edit|review|schedule|book|plan|dictate|count|measure|calculate|convert|define|spell|pronounce)\b";
    Follow? Swap(string s,bool linked,Pc pc)
    {
        var form=Regex.Match(s,@"^(?:(?:do )?(?:the )?same(?: thing)?(?: again)?|do (?:it|that|this)(?: again)?) (?:with|for|to|on|in) (?<x>.+)$");
        bool about=false,instead=corrected;
        if(!form.Success){form=Regex.Match(s,@"^(?:what|how) about (?<x>.+)$");about=form.Success;}
        if(!form.Success)form=Regex.Match(s,linked?@"^(?:try |use |with |for |on |in |to )?(?<x>.+)$":@"^(?:on|try) (?<x>.+)$");
        // A bare name right after a request is the other half of a correction: "maximize Word" … "Notepad".
        if(!form.Success && (pc.App(s)!=null || pc.Site(s)!=null))form=Regex.Match(s,"^(?<x>.+)$");
        if(!form.Success)return null;
        string x=Regex.Replace(form.Groups["x"].Value,"^(?:the|my) ","");
        if(x.Split(' ').Length>6 || Engine(pc.Site(x))==null && Regex.IsMatch(x,Verbs))return null;
        // A scroll in between does not change the subject.
        var last=steps.FirstOrDefault(p=>p.Kind is not ("scroll" or "zoom"));
        if(last==null || last.Kind is "other" || corrected && Is(x,"(?:not )?"+Size))return null;
        string? site=pc.Site(x),app=pc.App(x);
        switch(last.Kind){
            // "Now Spotify" after a close is more likely a new wish.
            case "close" when joined is "now" or "then":return null;
            case "maximize" or "minimize" or "restore" or "show" or "close":return app==null?null:Named(last.Kind,app,pc);
            case "move":return app==null?null:last.To>pc.Screens?new(s,Reply:"That screen isn’t connected now."):Named("move",app,pc,"display "+last.To);
            case "open":return app!=null?new("open "+app):site!=null?new("go to "+site):null;
            case "site":return site!=null?new("go to "+site):app!=null?new("open "+app):null;
            case "wifi" or "bluetooth":return x is "wifi" or "wi fi"?new(Turn("wifi",last.Way)):x=="bluetooth"?new(Turn("bluetooth",last.Way)):null;
            case "search" or "find":
                if(Engine(site) is {} at)return new(Search(at,last.Term));
                // "No, tomorrow's game" after "tonight's game" keeps a word of the search.
                string whole=x.Replace(" s ","'s ");
                if(corrected && site==null && app==null && x.Split(' ').Length<=4 && !Regex.IsMatch(whole.Replace("'s",""),Talk) && !Regex.IsMatch(x,Tasks) && whole.Split(' ').Intersect(last.Term.ToLowerInvariant().Split(' ')).Any(w=>w.Length>3))return new(Search(last.Where,whole));
                // Words that go to a website must clearly be about the search. A new request or talk in the room never is.
                if(site!=null || app!=null || Regex.IsMatch(x,Talk) || Regex.IsMatch(x,Private) || Regex.IsMatch(x,Tasks))return null;
                // "Do the same for Orlando" after flights to Miami.
                if(Regex.IsMatch(s,"^(?:do |(?:the )?same )")){
                    string at2=Joined(last.Term,x,true);return Topic(x,pc)?at2!=x?new(Search(last.Where,at2)):MaySearch(last.Where,x):null;
                }
                bool alike=x.EndsWith(" ones") || x.Split(' ').Intersect(Words(last.Term).Split(' ')).Any(w=>w.Length>3);
                if(!about && !instead && !(linked && alike))
                    return joined is "now" or "and" && Topic(x,pc) && pc.Now-last.Time<=45_000 && pc.Front!=null && pc.Front.Handle==page?MaySearch(last.Where,Joined(last.Term,x,false)):null;
                // "No, the front door" is said to somebody else more often than to a search.
                if(!alike && (!Topic(x,pc) || corrected && !about && form.Groups["x"].Value.StartsWith("the ")))return null;
                // Another subject, such as "what about dogs", counts only right after the search and with its page still in front.
                if(!alike && corrected && Topic(x,pc) && pc.Now-last.Time>45_000 && pc.Front!=null && pc.Front.Handle==page)return MaySearch(last.Where,x);
                if(!alike && (pc.Now-last.Time>45_000 || pc.Front!=null && page!=0 && pc.Front.Handle!=page))return null;
                if(x.EndsWith(" ones") && last.Term.Contains(' '))x=x[..^4]+last.Term.Split(' ')[^1];
                return new(Search(last.Kind=="find"?"":last.Where,x));
            default:return null;
        }
    }
}
