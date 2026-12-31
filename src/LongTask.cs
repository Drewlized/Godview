using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Off unless ORBIT_LONGER_JOBS is 1. Off means that dragging, double-click, right-click by name, drawing and jobs of more than
/// eight steps are not there, and everything runs as before.
/// </summary>
internal static class LongerJobs
{
    internal static bool On {get;set;}=Environment.GetEnvironmentVariable("ORBIT_LONGER_JOBS")=="1";
}

/// <summary>
/// Keeps count for one job. A job may pass eight steps only while its steps visibly change something.
/// It ends by itself when it circles, stands still, runs long or reaches the last step. Pure code.
/// Approvals, stop and takeover checks are not here and stay as they are for every step.
/// </summary>
internal sealed class LongTask(Func<long>? clock=null,bool? longer=null)
{
    /// <summary>Up to here a job runs as it always did. Past it, the job has to earn each step.</summary>
    internal const int Short=8;
    internal const int Most=40;
    /// <summary>Steps in a row that may change nothing visible.</summary>
    internal const int Still=3;
    internal const long LongestMs=10*60_000;

    sealed class Step(string text,string act,string before,nint window){
        internal readonly nint Window=window;
        internal readonly string Text=text,Act=act,Before=before;
        internal bool? Changed;
    }
    readonly List<Step> steps=new();
    readonly Func<long> now=clock??(()=>Environment.TickCount64);
    readonly long started=(clock??(()=>Environment.TickCount64))();
    // Known steps always count this way. They have a switch of their own.
    readonly bool on=longer??LongerJobs.On;
    long waited;
    string view="";
    int doubts;
    string doubt="";

    internal int Count=>steps.Count;
    /// <summary>The list or menu that the last press opened, when the request still has a choice to make there.</summary>
    internal string Opened{get;set;}="";
    /// <summary>What the window showed before a list was opened for a choice (<see cref="TwoPress"/>).</summary>
    internal string[] Unlisted=[];
    /// <summary>The picture of the window before the last step. Only kept in memory for telling whether something changed.</summary>
    internal string? Picture;
    /// <summary>Automatic actions are on, so a step that is not allowed ends the job. When they are off, the person is asked about each step.</summary>
    internal bool Automatic;
    /// <summary>What was pressed so far, when a job may take the next named control by itself.</summary>
    internal List<string>? Taken;
    /// <summary>Whether the last step visibly changed something. Null until the next look.</summary>
    internal bool? Changed=>steps.LastOrDefault()?.Changed;
    internal long Now=>now();
    /// <summary>Waiting for the person's approval is not working time.</summary>
    internal void Waited(long since)=>waited+=Math.Max(0,now()-since);

    /// <summary>What can be seen, reduced to a short mark. A running clock on the screen is not a change.</summary>
    internal static string Mark(string tree,string? picture,string facts=""){
        // Only the window itself. Titles of other windows change on their own.
        var own=tree.Split('\n').Select(l=>l.TrimEnd('\r')).Where(l=>Regex.IsMatch(l,@"^(?:\d+ |Text\b|Target: |A dialog )")).Concat(facts.Split('\n'));
        string text=Regex.Replace(string.Join("\n",own),@"\b\d{1,2}:\d{2}(?::\d{2})?\b","t");
        // An unreadable window proves nothing, neither progress nor that nothing happened.
        if(tree.Contains("\nSome controls unavailable."))return Unread;
        string still=Regex.Replace(text,@" \[(?:focused|selected)\]|(?:\s*\|?\s*)\b\d+ items? selected[^|\n]*","");
        // A drawing or a game lists almost no controls, so there the picture counts.
        if(picture!=null && Regex.Matches(text,@"(?m)^\d+ ").Count<3){text+="\n"+picture;still+="\n"+picture;}
        static string Short(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
        return Short(text)+"|"+Short(still);
    }
    const string Unread="unread";
    // A drag also selects the row it presses, and that alone moved nothing.
    static string Part(string mark,string act)=>act=="drag"?mark[(mark.IndexOf('|')+1)..]:mark;
    /// <summary>A new look at the window. It judges the step before it.</summary>
    internal void Saw(string mark){
        view=mark;
        if(steps.LastOrDefault() is {Changed:null} last)last.Changed=mark==Unread || last.Before==Unread?null:Part(last.Before,last.Act)!=Part(mark,last.Act);
    }
    /// <summary>A second look after a step that seemed to change nothing. A slow page answers late.</summary>
    internal bool Late(string mark){
        if(mark!=Unread && steps.LastOrDefault() is {Changed:false} last && Part(last.Before,last.Act)!=Part(mark,last.Act)){last.Changed=true;view=mark;}
        return Changed!=false;
    }
    internal void Did(string act,string text){told="";steps.Add(new(text,act,view,shownIn));}

    /// <summary>Why the next step may not be taken, or null.</summary>
    internal string? Refuse(string act,string text){
        if(!on && steps.Count>=Short)return "Stopped at eight steps. Review the result before continuing.";
        if(Refusal(act,text) is not {} why)return null;
        return $"I stopped after {Steps(steps.Count)}. {why}";
    }
    string? Refusal(string act,string text){
        if(!on)return null;
        if(steps.Count>=Most)return "That is the most I do for one job, so it can’t run on forever. Tell me what is left and I’ll go on from here.";
        if(now()-started-waited>=LongestMs)return "This job took ten minutes, so I paused it. Tell me what is left and I’ll go on from here.";
        // Typing is often not visible to this check. The app's own checks cover it.
        var judged=steps.Where(s=>s.Act!="type" && s.Changed!=null).ToArray();
        bool relooked=lookedAt==steps.Count; // One step more after a second look, or no other way could ever be tried.
        if(!relooked && judged.Length>=Still && judged[^Still..].All(s=>s.Changed==false))
            return $"The last {Still} steps changed nothing I could see. Please check the window.";
        if(act!="scroll" && steps.Any(s=>s.Text==text && s.Before==view && view is not ("" or Unread)))
            return "I was back at the same screen, about to do the same thing again.";
        if(!relooked && steps.Count>=Short && judged.TakeLast(Short).Count(s=>s.Changed==true)<Short/2)
            return "Too few of those steps changed anything, so I didn’t go on.";
        return null;
    }
    /// <summary>The model failed in the middle of a job. Nothing of it is tried again, so the person hears how far it came.</summary>
    internal static string Unfinished(IReadOnlyList<string> steps,string why){
        const int Told=3;
        return (steps.Count==1?"I did one step: ":steps.Count<=Told?$"I did {steps.Count} steps: ":$"I did {steps.Count} steps. The last ones: ")+
            string.Join("; ",steps.TakeLast(Told).Select(s=>s.TrimEnd('.')))+". The rest isn’t done. "+why;
    }
    static string Steps(int n)=>n==1?"one step":n+" steps";

    /// <summary>
    /// Going on in a list, for example Next or the Down key, needs the same step twice in a row. Only steps that move
    /// the view may repeat, and only after the last one did move it. Enter, typing and every other button never repeat.
    /// </summary>
    internal bool MayRepeat(string act,string value,string text){
        if(act=="scroll")return true;
        if(steps.LastOrDefault() is not {} last || last.Text!=text)return true;
        if(last.Changed!=true || !on)return false;
        if(act=="key")return value.ToLowerInvariant() is "tab" or "shift+tab" or "up" or "down" or "left" or "right" or "pageup" or "pagedown";
        return act=="click" && Regex.IsMatch(text,@"^Click (?:Button|Hyperlink|MenuItem) “(?:next|next page|next month|next day|next week|next item|next photo|next slide|previous|previous page|previous month|older|newer|show more|load more|see more|zoom in|zoom out)” in ",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }

    int looks,lookedAt=-1;
    /// <summary>A step failed. The job may look again and try one other way, three times in all and never twice at the same point.</summary>
    /// <summary>The last step sent, bought or deleted something, or asked "are you sure?". What comes after it is the person's to say.</summary>
    internal bool Lasted{get;private set;}
    const string yes=@"(?:yes|ok|okay|sure|continue|proceed|confirm|agree|accept|allow|replace|overwrite|do(?:n['’]t| not) save|delete|remove)\b";
    /// <summary>A button that says yes to a question.</summary>
    internal static bool SaysYes(string label)=>Regex.IsMatch(label,@"^\W*"+yes,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    string[] answers=[],answersBefore=[];nint shownIn,lastedIn;
    /// <summary>What the window offers now. A new "Yes" or "OK" after a step that lasts belongs to its question.</summary>
    internal void Shown(string tree,nint window){
        shownIn=window;
        answers=tree.Contains("\nSome controls unavailable.")?["?"]:tree.Split('\n').Where(l=>l.StartsWith("A dialog is visible",StringComparison.Ordinal) || Regex.IsMatch(l,@"^\d+ (?:Button|Hyperlink|SplitButton)\W+"+yes,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).Select(l=>Regex.Replace(l.Trim(),@"^\d+ | \[[^\]]*\]","")).ToArray();
        if(Lasted && Asking)lastedIn=window;
    }
    bool Asking=>answers.Except(answersBefore).Any();
    /// <summary>
    /// After each step. A step that lasts is remembered until an ordinary step was taken in that window and its question is gone.
    /// A scroll, a key or another window in front answers nothing.
    /// </summary>
    internal void Stepped(string act,bool lasts,nint window,Func<nint,bool> there){
        if(lasts){if(!Lasted){answersBefore=answers;lastedIn=window;}Lasted=true;return;}
        if(!Lasted || act is "scroll" or "key" or "switch" or "open")return;
        if(there(lastedIn) && (window!=lastedIn || shownIn!=window || Asking))return;
        Lasted=false;
    }
    internal bool CanTry=>on && !Lasted && looks<3 && lookedAt!=steps.Count && steps.Count<Most && now()-started-waited<LongestMs;
    internal bool TryAnother(string why){
        if(!CanTry)return false;
        looks++;lookedAt=steps.Count;told=why+" Look at the window again. If another control, a menu, a tab, a scroll or a key gets to the same result, choose that. Never go around a question, a warning or a sign-in. If there is no other way, choose stop and say in one sentence what is missing.";
        return true;
    }
    /// <summary>A question to the person, or a place where GODVIEW has to stop, is no failed step.</summary>
    internal static bool MayLookAgain(string why)=>!Regex.IsMatch(why,@"\?|\b(?:password|passcode|pin|code|sign(?:ed)?[ -]?in|log(?:ged)?[ -]?in|captcha|robot|pay(?:ment)?|card|buy|purchase|order|check ?out|send|submit|delete|permission|approv\w*|sent|posted|publish\w*|submitted|bought|paid|deleted|removed|booked|ordered|cancel\w*|allow\w*|confirm\w*|admin\w*|private|secure|security|warning|ambiguous|which)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>The end of a job that did not work out, in plain words: what is missing, that it looked twice, and how far it got.</summary>
    internal string Plainly(string why){
        why=why.Trim();
        if(!on)return why;
        string text=why.Length==0?"I couldn’t finish this.":Regex.IsMatch(why,"[.!?…]$")?why:why+".";
        if(lookedAt==steps.Count)text+=" I looked again for another way and found none.";
        return text+(steps.Count==0?" Nothing was changed.":$" {char.ToUpper(Steps(steps.Count)[0])+Steps(steps.Count)[1..]} {(steps.Count==1?"was":"were")} done before that. The last one: {steps[^1].Text}");
    }
    string told="";
    /// <summary>Something the planner has to know about a step that was not taken.</summary>
    internal void Tell(string text)=>told=text;
    /// <summary>What was pressed in this job, each once.</summary>
    readonly HashSet<string> once=[];
    /// <summary>True the first time only.</summary>
    internal bool Once(string what)=>once.Add(what);
    internal string Pressed=>string.Join(", ",steps.Where(s=>s.Act=="click").Select(s=>Regex.Match(s.Text,"“(.*?)”").Value).Where(s=>s!="").Distinct());
    /// <summary>The steps so far, for the planner. A step that showed no result says so.</summary>
    internal List<string> Log(){
        var log=steps.Select(s=>s.Text+(s.Changed==false && s.Act!="type" && on?" (nothing visible changed)":"")).ToList();
        if(told.Length>0)log.Add(told);
        if(doubt.Length>0)log.Add("Check of the whole job: not finished yet. "+doubt);
        return log;
    }
    /// <summary>The steps that were made in this window. Of the others only how many there were.</summary>
    internal List<string> LogOf(nint window){
        var log=steps.Where(s=>s.Window==window).Select(s=>s.Text+(s.Changed==false && s.Act!="type"?" (nothing visible changed)":"")).ToList();
        if(steps.Count-log.Count is >0 and var others)log.Insert(0,$"{others} earlier {(others==1?"step":"steps")} in other windows, done.");
        return log;
    }
    /// <summary>A long job is asked once more whether all of it is done. After the second doubt it ends, and says so.</summary>
    internal bool Doubt(string evidence){doubt=evidence.Trim();return ++doubts<2;}
    /// <summary>The person said yes to the ordinary steps of this job. Never covers sending, buying, deleting or a private box.</summary>
    internal bool Allowed{get;set;}
    internal bool Saved{get;set;}
    IntPtr start;
    readonly HashSet<IntPtr> own=new(),sources=new();
    readonly HashSet<string> apps=new(StringComparer.OrdinalIgnoreCase);
    bool document; // This job opened or typed in a document of its own.
    /// <summary>The window in front when the job began.</summary>
    internal void Began(IntPtr window,string app){if(start==0){start=window;Allow(app);}}
    internal bool Start(IntPtr window)=>start!=0 && start==window;
    /// <summary>The job opened this window or typed in it.</summary>
    internal void Worked(IntPtr window,string app,bool saves){own.Add(window);document|=saves;Allow(app);}
    /// <summary>Another tab came to the front there, so it can show another document of the person now.</summary>
    internal void Turned(IntPtr window){own.Remove(window);if(start==window)start=-1;}
    /// <summary>Only the document that this job worked in. The one in front at the start counts until the job has its own.</summary>
    internal bool MaySave(IntPtr window)=>own.Contains(window) || !document && Start(window);
    internal void Allow(string app){if(app!="")apps.Add(app);}
    internal bool Knows(string app)=>apps.Contains(app);
    static readonly Regex plainWords=new("^(?:a|an|the|of|in|on|at|for|to|and|or|with)$",RegexOptions.CultureInvariant);
    static IEnumerable<string> Spoken(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]+").Select(m=>m.Value);
    /// <summary>Whether a text holds a word that the request doesn't.</summary>
    internal static bool Unsaid(string value,string goal){
        var said=Spoken(goal).ToHashSet();
        return Spoken(value).Any(w=>!said.Contains(w) && !plainWords.IsMatch(w));
    }
    /// <summary>Text the person didn't say, after another window was read. It may come from there.</summary>
    internal bool Brought(string value,string goal,IntPtr window)=>sources.Any(s=>s!=window) && Unsaid(value,goal);
    readonly List<(IntPtr Window,string Title,string Text)> windows=new();
    /// <summary>What a window of this job showed last, so that a name found there can be used in the next one. Buttons and IDs are left out.</summary>
    internal void Read(IntPtr window,string title,string tree,Func<string,string>? clean=null,string goal=""){
        var lines=tree.Split('\n').Select(l=>Regex.Replace(l.TrimEnd('\r'),@"^\d+ (?=[A-Z])","")).Where(l=>Regex.IsMatch(l,@"^(?:Text|Document|Edit|DataItem|ListItem|Hyperlink|Header\w*|Custom|Group)\b") && l.Length>7);
        string text=string.Join("\n",lines.Distinct());
        if(clean!=null)text=clean(text); // Orders inside a page are no facts.
        numbers+=" "+Digits(text);if(numbers.Length>20000)numbers=numbers[^20000..];
        if(text.Length>1800){
            // The lines near a word of the request first, so that a long page doesn't hide the one line that counts.
            var words=Regex.Matches(goal,@"\p{L}[\p{L}\p{N}]{3,}").Select(m=>m.Value).Where(w=>!Regex.IsMatch(w,"^(?:this|that|then|page|open|find|write|look|with|from|there|notepad|save|name|number)$",RegexOptions.IgnoreCase)).ToArray();
            var all=text.Split('\n');var near=new SortedSet<int>();
            for(int i=0;i<all.Length;i++)if(words.Any(w=>all[i].Contains(w,StringComparison.OrdinalIgnoreCase)))for(int j=Math.Max(0,i-2);j<=Math.Min(all.Length-1,i+4);j++)near.Add(j);
            string kept=string.Join("\n",near.Select(i=>all[i]));
            text=(kept.Length>0?kept+"\n":"")+text;text=text[..Math.Min(text.Length,1800)];
        }
        windows.RemoveAll(w=>w.Window==window);
        if(text.Length>0){windows.Add((window,title,text));sources.Add(window);}
        if(windows.Count>4)windows.RemoveAt(0);
    }
    string numbers="";
    /// <summary>Lines of the other windows that hold a number, for a model that made one up.</summary>
    internal string Numbered(IntPtr window)=>string.Join(" / ",windows.Where(w=>w.Window!=window).SelectMany(w=>{
        // In a table the name stands a few cells before its number.
        var all=w.Text.Split('\n').Select(l=>Regex.Replace(l,@"^\w+(?: \[[^\]]*\])?:? ","")).ToArray();
        return all.Select((l,i)=>Regex.IsMatch(Digits(l),@"\d{3}")?string.Join(", ",all[Math.Max(0,i-2)..(i+1)]):"");
    }).Where(l=>l!="").Distinct().Take(8));
    internal bool Corrected{get;set;}
    // "555 0142" and "555-0142" are the same number.
    static string Digits(string text)=>Regex.Replace(text,@"(?<=\d)[ .,\-\u00a0\u202f](?=\d)","");
    /// <summary>A number of three digits or more that no window of this job showed and nobody said. A small model makes them up.</summary>
    internal string? Unseen(string value,string goal){
        string known=numbers+" "+Digits(goal);
        return Regex.Matches(value,@"\d(?:[ .,\-\u00a0\u202f]?\d)+").Select(m=>m.Value).FirstOrDefault(n=>Digits(n) is {Length:>2} d && !known.Contains(d,StringComparison.Ordinal));
    }
    /// <summary>Text of a window that the person named, read before the job begins.</summary>
    internal List<string> Notes{get;}=new();
    /// <summary>The other windows of this job, the newest last. Null when there is none.</summary>
    internal string? Earlier(IntPtr window){
        var other=windows.Where(w=>w.Window!=window).TakeLast(2).Select(w=>$"[{w.Title}]\n{w.Text}").ToArray();
        return on && other.Length>0?string.Join("\n\n",other):null;
    }
    internal bool NeedsProof=>on && steps.Count>Short;
    internal string Title=>!on?$"Control   /   {steps.Count+1} of {Short}":steps.Count<Short?$"Control   /   step {steps.Count+1}":$"Long job   /   step {steps.Count+1} of at most {Most}";
    internal string Looking=>steps.Count==0?"":steps.Count<Short?"Checking the result…":$"{steps.Count} steps done. Checking the result…";
}
