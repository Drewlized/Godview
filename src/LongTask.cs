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

    sealed class Step(string text,string act,string before){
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
    /// <summary>The picture of the window before the last step. Only kept in memory for telling whether something changed.</summary>
    internal string? Picture;
    /// <summary>Automatic actions are on, so a step that is not allowed ends the job. When they are off, the person is asked about each step.</summary>
    internal bool Automatic;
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
    internal void Did(string act,string text)=>steps.Add(new(text,act,view));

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
        if(judged.Length>=Still && judged[^Still..].All(s=>s.Changed==false))
            return $"The last {Still} steps changed nothing I could see. Please check the window.";
        if(act!="scroll" && steps.Any(s=>s.Text==text && s.Before==view && view is not ("" or Unread)))
            return "I was back at the same screen, about to do the same thing again.";
        if(steps.Count>=Short && judged.TakeLast(Short).Count(s=>s.Changed==true)<Short/2)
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

    /// <summary>The steps so far, for the planner. A step that showed no result says so.</summary>
    internal List<string> Log(){
        var log=steps.Select(s=>s.Text+(s.Changed==false && s.Act!="type" && on?" (nothing visible changed)":"")).ToList();
        if(doubt.Length>0)log.Add("Check of the whole job: not finished yet. "+doubt);
        return log;
    }
    /// <summary>A long job is asked once more whether all of it is done. After the second doubt it ends, and says so.</summary>
    internal bool Doubt(string evidence){doubt=evidence.Trim();return ++doubts<2;}
    internal bool NeedsProof=>on && steps.Count>Short;
    internal string Title=>!on?$"Control   /   {steps.Count+1} of {Short}":steps.Count<Short?$"Control   /   step {steps.Count+1}":$"Long job   /   step {steps.Count+1} of at most {Most}";
    internal string Looking=>steps.Count==0?"":steps.Count<Short?"Checking the result…":$"{steps.Count} steps done. Checking the result…";
}
