using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>Known steps for the task that is running now. The planner may use them as a hint. Its rules and today's questions stay the same.</summary>
internal static class SkillHint
{
    static readonly AsyncLocal<string?> current=new();
    internal static string Text=>current.Value??"";
    internal static bool Has=>current.Value!=null;
    internal static void Set(Skill? skill)=>current.Value=skill==null?null:"\nHow this is normally done in "+skill.AppName+": "+skill.How+" Follow it only while the current controls agree.";
    /// <summary>After "no" to the question about a task. The planner still does what was asked for first.</summary>
    internal static void Refused(Skill skill)=>current.Value="\nThe user was asked whether they mean “"+skill.Do+"” and said no. Do not do that. Do only what the request says.";
    internal static void Near(Skill[] skills)=>current.Value=skills.Length==0?null:
        "\nHow related tasks are normally done in this app. Ignore it unless it is what the user wants: "+string.Join(" ",skills.Select(s=>s.Do+": "+s.How));
}

public static partial class Desktop
{
    /// <summary>The address of the page in front, only to know which website it is. "" when there is none.</summary>
    internal static string PageAddress(IntPtr h){
        try{return Browser(h)?Val(WebPage(h)):"";}
        catch(Exception e) when(e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException or TimeoutException){return "";}
    }
    internal static string[] SkillPlace(IntPtr h){
        if(h==0)return [];
        try{return SkillApps.InFront(ProcessOf(h),Name(h),PageAddress(h));}
        catch(Exception e) when(e is InvalidOperationException or ArgumentException or COMException){return [];}
    }
    /// <summary>Asked again right before every input. Only for a website does the address matter, and reading that takes time.</summary>
    internal static bool SkillStill(IntPtr h,string app){
        if(SkillApps.Find(app)?.Site!=null)return SkillPlace(h).Contains(app);
        try{return h!=0 && SkillApps.InFront(ProcessOf(h),Name(h),"").Contains(app);}
        catch(Exception e) when(e is InvalidOperationException or ArgumentException or COMException){return false;}
    }
    /// <summary>Open windows of an app. A website counts only when it is the tab that shows.</summary>
    internal static IntPtr[] SkillWindows(string app)=>Windows().Where(h=>SkillPlace(h).Contains(app)).Take(3).ToArray();
}

/// <summary>Requests that a skill knows. A null answer means that none does.</summary>
public partial class Popup
{
    /// <summary>
    /// Carries out the steps and says how it went. Null hands the task to the planner, which gets the steps as a hint:
    /// a name that this version of the app does not have is no reason to give up. Not after input whose result is unknown.
    /// </summary>
    async Task<string?> CarrySkill(string goal,IntPtr window,string app,KnownStep[] steps,CancellationToken token,int traceId,bool only=false)
    {
        var r=await RunKnown(goal,window,steps,token,traceId,h=>Desktop.SkillStill(h,app),only);
        // A button such as "Start Recording" is never pressed by known steps. The planner may, after the question that it asks today.
        bool own=steps[^1].Do==KnownDo.Yours;
        // The words about the last press may still be on their way to the window. The answer comes after them.
        await Dispatcher.InvokeAsync(()=>{});
        if(r.Why==FastWhy.None && !r.Checked && steps.All(s=>s.Do==KnownDo.Key))return "I used the shortcut for that.";
        return !r.Sent && (r.Why is FastWhy.NotFound or FastWhy.Ambiguous || r.Why==FastWhy.Person && !own)?null:r.Text;
    }

    async Task<string?> SkillHow(string q,IntPtr target,CancellationToken token)
    {
        if(!Desktop.FastDesk.SkillsOn || !SkillFinder.Asking(q))return null;
        string[] front;
        try{front=await Task.Run(()=>Desktop.SkillPlace(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
        catch(TimeoutException){return null;}
        return SkillFinder.Find(q,front) is {Mode:SkillMode.Explain} found && SkillBook.Ready(found.Skill,found.Mode)?SkillReply.Explain(found.Skill,SkillApps.Find(found.App)!.Name):null;
    }
    async Task<string?> SkillTurn(string q,IntPtr target,CancellationToken token,int traceId)
    {
        // The words alone rule out nearly every other request, so the window is not even looked at.
        if(!Desktop.FastDesk.SkillsOn || !SkillFinder.Possible(q))return null;
        string[] front;
        try{front=await Task.Run(()=>Desktop.SkillPlace(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
        catch(TimeoutException){return null;}
        // Looked for among all of them, so that a request for an unproven one is not taken for its neighbour.
        if(SkillFinder.Find(q,front) is not {} found)return null;
        var skill=found.Skill;
        bool ready=SkillBook.Ready(skill,found.Mode),here=front.Contains(found.App);
        // Never tried in the real program: only what the shared rules call harmless, or one press after a question.
        bool one=!ready && here && OnePress.May(skill,found.Mode) && OnePress.Whole(q,skill);
        var untried=ready || one?Untried.Way.Before:Untried.Of(skill,found.Mode,q);
        // A website can sell and send behind any name, and its keys can be the browser's own.
        if(untried!=Untried.Way.Before && skill.Go=="" && await Task.Run(()=>Desktop.Browser(target),token))untried=Untried.Way.Before;
        if(!ready && !one && (untried==Untried.Way.Before || !here && skill.Go==""))return null;
        // The person decides in Settings whether their mouse may be borrowed.
        if(skill.UsesMouse && !LongerJobs.On && found.Mode!=SkillMode.Explain)return null;
        string app=SkillApps.Find(found.App)!.Name;
        Flow(traceId,"skill "+skill.Id);
        if(found.Mode==SkillMode.Explain)return SkillReply.Explain(skill,app);
        // "Don't ..." and stories about a task were sorted out before. A last look costs nothing.
        if(Intent.IsDiscussion(q))return null;
        if(untried==Untried.Way.Ask && skill.Go=="")return await AskedPress(q,skill,target,app,token,traceId);
        if(!ready && skill.Go==""){
            if(KnownSteps.Fill(skill.Steps,found.Values) is not {} press)return null;
            if(Navigate.IsChecked!=true)await Review(q,skill.Do+" in "+app+"?","Continue",token);
            string? went=await CarrySkill(q,target,found.App,press,token,traceId,true);
            return went=="I used the shortcut for that." && Untried.BothWays(skill)?"I used the shortcut that shows it and hides it again.":went;
        }
        return await Everyday(q,found.Mode==SkillMode.Maybe || untried==Untried.Way.Ask?SkillReply.Suggest(skill,app):null,skill.Do+" in "+app+"?","Continue",
            ct=>DoSkill(q,found,front.Contains(found.App)?target:IntPtr.Zero,ct,traceId),token);
    }
    async Task<string> DoSkill(string q,SkillFound found,IntPtr window,CancellationToken token,int traceId)
    {
        var skill=found.Skill;
        var app=SkillApps.Find(found.App)!;
        string go=SkillApps.Address(skill.Go,found.Values);
        var steps=skill.Steps.Length==0?[]:KnownSteps.Fill(skill.Steps,found.Values);
        if(steps==null)return "I couldn’t use those words for this. Say it a little differently.";
        if(go!="" && found.Values.Values.Any(SkillFinder.Private))return "That looks private, so I left it out of a web address. Nothing was opened.";
        if(go!=""){
            var known=WindowsSettings.Pages.Value.FirstOrDefault(p=>p.Uri==go);
            if(!SkillApps.Allowed(go,_=>known!=null))return "I don’t open that page.";
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
            if(known!=null)windows.OpenPage(known.Uri);
            else using(Process.Start(new ProcessStartInfo(go){UseShellExecute=true})){}
            window=await SkillWindow(app.Id,12000,token);
            if(window==0)return $"I opened the page for “{skill.Do}”, but I can’t see it yet.";
            if(steps.Length==0)return SkillReply.Opened(skill);
        }else if(window==0){
            var open=await Task.Run(()=>Desktop.SkillWindows(app.Id),token);
            // A meeting has its own window beside the app's main one.
            if(open.Length>1 && skill.Needs.Contains("meeting",StringComparison.Ordinal) && open.Where(h=>Desktop.Name(h).Contains("Meeting",StringComparison.OrdinalIgnoreCase)).ToArray() is {Length:1} meeting)open=meeting;
            if(open.Length>1)return $"{app.Name} has more than one window. Click the one to use, then ask again.";
            if(open.Length==0 && skill.Needs!="")return $"This needs {skill.Needs} in {app.Name}. Get that ready, then ask again.";
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
            if(open.Length==1)await Task.Run(()=>Desktop.Focus(open[0]),token);
            else if(app.Launch!="" && await Task.Run(()=>Apps.Has(app.Launch),token))await Task.Run(()=>Apps.Open(app.Launch),token);
            else if(app.Home!="")using(Process.Start(new ProcessStartInfo(app.Home){UseShellExecute=true})){}
            else return $"I couldn’t find {app.Name} on this PC.";
            window=await SkillWindow(app.Id,15000,token);
            if(window==0)return $"{app.Name} didn’t come to the front. Open it, then ask again.";
        }
        previous=window;
        // Steps that never ran in the real program go through the planner: it looks before each one, with these steps as a hint.
        if(skill.Proven && await CarrySkill(q,window,app.Id,steps,token,traceId) is {} carried)return carried;
        // The planner does it one step at a time, looks before each one and asks what it asks today.
        Attach(2);
        SkillHint.Set(skill);
        try{return await Operate(q,window,token,traceId);}
        finally{SkillHint.Set(null);}
    }
    /// <summary>
    /// The local model reads a request that no phrase fits. Only the engine on this PC is asked, and only from Operate,
    /// so conversation never waits for it. Null when nothing was picked.
    /// </summary>
    async Task<SkillPicked?> PickSkill(string goal,IntPtr h,CancellationToken token,int traceId)
    {
        if(!Desktop.FastDesk.SkillsOn || check || !SkillPick.Worth || !SkillPick.Possible(goal))return null;
        // The words already say what to press, draw, fill in or do in turn. The planner needs no skill for that.
        if(Desktop.AtPointer(goal) || Desktop.DirectLabel(goal)!="" || DraftEvidence.IsDraft(goal) || Operator.Sequence(goal) || Intent.IsDiscussion(goal))return null;
        if(MouseWords.Read(Actions.CommandText(goal))!=null)return null; // "Drag the photo to Trip" is done with the mouse.
        if(partShown!="" && partShown==goal)return null; // The page in front shows the button that was named.
        string[] front;
        try{front=await Task.Run(()=>Desktop.SkillPlace(h),token).WaitAsync(TimeSpan.FromSeconds(2),token);}
        catch(TimeoutException){return null;}
        Thinking(true);
        try{
            var picked=await SkillPick.Pick(goal,front,brain.FastPick,
                // GODVIEW itself may be in front when the request was typed. Then the window before it still counts.
                async ()=>await Task.Run(()=>Desktop.Target(h)==h && Desktop.SkillPlace(h).SequenceEqual(front),token),token,skills:SkillBook.Everything?null:SkillPick.Usable());
            SkillPick.Timed(picked.No);
            Flow(traceId,"skill pick "+picked.No+" "+picked.Skill?.Id);
            return picked;
        }finally{Thinking(false);}
    }
    /// <summary>
    /// Asks about the picked task. The steps are only in the part that runs after the yes. Any other request drops the
    /// question (TakeWindowsTurn), a reply from before it does not count (DropLateWindowsAnswer), and it ends after 45 seconds.
    /// </summary>
    async Task<string> OfferSkill(string goal,SkillPicked picked,IntPtr h,CancellationToken token,int traceId)
    {
        var skill=picked.Skill!;
        var app=SkillApps.Find(picked.App)!;
        bool gentle=SkillPick.Gentle(skill);
        string? question=gentle?null:SkillReply.Offer(skill,app.Name);
        var found=new SkillFound(skill,gentle?SkillMode.Do:SkillMode.Maybe,picked.App,new Dictionary<string,string>());
        return await Everyday(goal,question,question??skill.Do+" in "+app.Name+"?","Continue",async ct=>{
            bool here=await Task.Run(()=>Desktop.SkillPlace(h).Contains(picked.App),ct);
            // Another page may have come into the same window since. RunKnown also checks that the window is in front.
            if(!here && picked.App!="settings")return $"{app.Name} is no longer in that window, so I changed nothing.";
            return await DoSkill(goal,found,here?h:IntPtr.Zero,ct,traceId);
        },token,async ct=>{
            Attach(2);
            SkillHint.Refused(skill);
            try{return await Operate(goal,h,ct,traceId);}
            finally{SkillHint.Set(null);}
        });
    }
    // A request in unusual words finds no skill. The planner still learns how such things are done here.
    static async Task<Skill[]> NearSkills(string goal,IntPtr h,CancellationToken token)
    {
        if(!SkillBook.Everything)return [];
        try{return await Task.Run(()=>SkillFinder.Likely(goal,Desktop.SkillPlace(h)),token).WaitAsync(TimeSpan.FromSeconds(2),token);}
        catch(TimeoutException){return [];}
    }
    static async Task<IntPtr> SkillWindow(string app,int ms,CancellationToken token)
    {
        for(var clock=Stopwatch.StartNew();clock.ElapsedMilliseconds<ms;await Task.Delay(200,token)){
            var h=await Task.Run(()=>Desktop.Target(0),token);
            if(h!=0 && (await Task.Run(()=>Desktop.SkillPlace(h),token)).Contains(app))return h;
        }
        return IntPtr.Zero;
    }
}
