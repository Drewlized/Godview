using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop{
    /// <summary>Which of these apps has a window now, also a minimized one. Only the owner of a window is looked at, never what is in it.</summary>
    internal static HashSet<string> AppsThere(IEnumerable<string> apps){
        var open=Windows();var there=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string app in apps)if(open.Any(h=>BelongsTo(h,app)))there.Add(app);
        return there;
    }
}

// Dispatcher-owned. A rule exists only after an explicit request. It can do only what may also wait for a time:
// things that a fixed rule knows and that are easy to undo. What needs a yes asks for it every single time.
public partial class Popup{
    internal const int WheneverMost=10,WheneverActs=4;
    const int WheneverGapMs=10000,WheneverPatienceMs=300000;
    readonly List<WheneverRule> whenever=new();
    readonly List<(WheneverRule Rule,string Act,string Path,long Until)> wheneverDue=new();
    readonly HashSet<string> wheneverFront=new(StringComparer.Ordinal); // Acts that were seen to open a window.
    readonly Dictionary<string,WheneverApp> wheneverApps=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Guid,long> wheneverDone=new();
    readonly BoundedReader wheneverReader=new();
    WheneverStore? wheneverFile;
    SteadyClock? wheneverClock;
    DownloadWatch? wheneverDownloads;
    HashSet<string>? wheneverFiles;
    long wheneverMade=-1,wheneverFolder;
    bool wheneverBusy;
    // The tests have their own.
    internal static Func<IEnumerable<string>,HashSet<string>> WheneverSight=Desktop.AppsThere;

    void LoadWhenever(){
        wheneverFile=new(Path.Combine(Folder,"every-time.bin"),
            data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
        try{if(waitingFile.Enabled)whenever.AddRange(wheneverFile.Load());}
        catch(Exception ex) when(StorageProblem(ex)){TellWaiting("I couldn’t read what I should do every time. Please tell me again.");}
        Closed+=(_,_)=>wheneverClock?.Stop();
        if(whenever.Count>0)WatchWhenever();
    }
    // False when it could not be kept. It then counts only until Godview closes.
    bool SaveWhenever(){
        try{wheneverFile?.Save(whenever,waitingFile.Enabled);return true;}
        catch(Exception ex) when(StorageProblem(ex)){return false;}
    }
    void WatchWhenever(){(wheneverClock??=new(async()=>await WheneverTick())).Start();}

    // Null means "not about something that happens every time".
    async Task<string?> WheneverTurn(string q,WindowsOpen asked,CancellationToken token){
        string text=Actions.CommandText(q);
        if(Intent.IsDiscussion(q) && WheneverCommand.Read(text)==null)return null;
        if(WheneverCommand.Read(text) is {} command){
            // "Should I attach it?" – "don't do that" is the answer to that question, and no rule goes for it.
            if(command is {Action:"last",Name:""} && asked with{Click=false}!=nothingOpen)return null;
            return CommandWhenever(command);
        }
        // After any other request, "don't do that" is about the other request.
        wheneverMade=-1;
        if(WheneverAsk.Read(text) is not {} ask)return null;
        // One thing first: "set the volume to 30 and a half" is not two.
        var acts=new List<string>();bool asks=false;
        foreach(string act in await Known(ask.Act)?[ask.Act]:WheneverAsk.Parts(ask.Act)){
            if(WheneverAsk.IsTell(act)){acts.Add(WheneverRule.Tell);continue;}
            if(!await Known(act)){
                // Not an order that anyone would give, such as "every time I open it, play around with it". The usual way answers.
                if(!Regex.IsMatch(act,@"(?i)^"+GuardedAction+@"\b") && !WheneverAsk.Orders(act))return null;
                if(Regex.Match(act,@"(?i)^(?:open(?: up)?|launch|start) (?:the |my )?(?<name>[^,]{2,60})$") is {Success:true} m)
                    return $"I don’t know what “{m.Groups["name"].Value}” is on this PC, so I set nothing up. I can open an app, a site, a folder or a Settings page.";
                return $"I can’t “{act}” by myself every time, so I set nothing up. I can change the sound, the brightness, the music or the desktop, and open an app, a site, a folder or a Settings page. Anything that sends, deletes or buys always needs you.";
            }
            acts.Add(act);
        }
        if(acts.Count==0)return null;
        if(ask.Kind is not {} kind)return WheneverAsk.OnlyThese;
        if(acts.Count>WheneverActs)return $"I can do up to {WheneverActs} things each time. Tell me fewer, so I set nothing up.";
        string app="";
        if(kind!=WheneverKind.Download){
            app=await Task.Run(()=>Apps.CanonicalName(ask.App),token).WaitAsync(TimeSpan.FromSeconds(5),token) is string own?AppNames.WithoutVersion(own):"";
            // Not in the list of apps, but open now.
            if(app=="" && await Task.Run(()=>WheneverSight([ask.App]).Count>0,token).WaitAsync(TimeSpan.FromSeconds(5),token))app=ask.App;
            if(app=="")return $"I don’t know an app called “{ask.App}” on this PC, so I set nothing up.";
            if(kind==WheneverKind.Closes && acts.Any(a=>Apps.AppRequest(a) is string again && AppNames.SameProgram(app,again)))return $"Then {app} could never stay closed, so I set nothing up.";
        }
        var rule=new WheneverRule(Guid.NewGuid(),kind,app,acts.ToArray());
        // A video or another voice in the room can say such words. While something else plays, it begins with a click.
        if(asked.Click)await Review(q,$"From now on, {rule.Title}?","Do it every time",token,true);
        // Told again: the new words count.
        var same=whenever.FirstOrDefault(r=>r.Same(rule));
        if(same==null && whenever.Count>=WheneverMost)return $"I already do {WheneverMost} things every time. Say “what do you do every time” and stop one first.";
        token.ThrowIfCancellationRequested();
        if(same!=null)DropWhenever(same);
        whenever.Add(rule);wheneverMade=Now;
        if(kind==WheneverKind.Download){
            wheneverDownloads=null;
            if(!await LookAtDownloads(token)){whenever.Remove(rule);return "I can’t read your Downloads folder, so I set nothing up.";}
        }else{wheneverApps.Remove(app);await LookAtApps(token);}
        bool kept=SaveWhenever() && waitingFile.Enabled && WheneverStore.Kept(rule);
        WatchWhenever();
        return $"Okay. From now on, {rule.Title}. "+(same!=null?"That replaces what I did before. ":"")+(asks || Navigate.IsChecked!=true && acts.Any(a=>a!=WheneverRule.Tell)?"I’ll ask you first each time. ":"")+
            (kind==WheneverKind.Download?"For that I look at the names in your Downloads folder. ":"")+(kept?"":"It lasts until Godview closes. ")+"Say “stop doing that every time” to end it.";

        async Task<bool> Known(string act){
            if(WheneverAsk.IsTell(act))return true;
            if(ask.Kind==WheneverKind.Download && DownloadAct(act) is {} end){asks|=end==WatchThen.File;return true;}
            var read=await ReadDelayed(act,token);
            asks|=read?.Question!=null;
            return read!=null;
        }
    }
    static WatchThen? DownloadAct(string act)=>WatchAsk.Ending(act,WatchKind.Download) is {Do:WatchThen.Folder or WatchThen.File} then?then.Do:null;

    string? CommandWhenever(WheneverCommand command){
        if(command.Action=="list")return whenever.Count==0?"Nothing. Say “every time I open Spotify, set the volume to 30”, for example.":
            string.Join("\n",whenever.Select(r=>char.ToUpperInvariant(r.Title[0])+r.Title[1..]+"."));
        if(whenever.Count==0)return null; // Then these words are about something else.
        var gone=command.Action=="last"?
            // "Stop doing that" alone is about this only right after it was set up or done.
            command.Name=="sure" || wheneverMade>=0 && Now-wheneverMade<120000?whenever.TakeLast(1).ToArray():[]:
            whenever.Where(command.Means).ToArray();
        if(gone.Length==0)return null;
        foreach(var rule in gone)DropWhenever(rule);
        bool saved=SaveWhenever();
        if(whenever.Count==0)wheneverClock?.Stop();
        return "Okay. I no longer do this: "+string.Join("; ",gone.Select(r=>r.Title))+"."+(saved?"":" I couldn’t change the saved list, so it may come back after a restart.");
    }
    void DropWhenever(WheneverRule rule){
        whenever.Remove(rule);wheneverDue.RemoveAll(d=>d.Rule.Id==rule.Id);wheneverDone.Remove(rule.Id);
        if(!whenever.Any(r=>r.App.Equals(rule.App,StringComparison.OrdinalIgnoreCase)))wheneverApps.Remove(rule.App);
        if(rule.Kind==WheneverKind.Download)wheneverDownloads=null;
    }

    async Task WheneverTick(){
        if(wheneverBusy)return;
        wheneverBusy=true;
        try{
            if(whenever.Count==0){wheneverClock?.Stop();return;}
            if(whenever.Any(r=>r.App!=""))await LookAtApps(CancellationToken.None);
            if(Now>=wheneverFolder && whenever.Any(r=>r.Kind==WheneverKind.Download)){wheneverFolder=Now+WatchStillMs;await LookAtDownloads(CancellationToken.None);}
            // Late is worse than never: the moment is over.
            foreach(var late in wheneverDue.Where(d=>Now>=d.Until).ToArray()){
                wheneverDue.Remove(late);TellWaiting($"{late.Rule.Happened}, but you were busy, so I didn’t {late.Act}.");
            }
            // One thing at a time, and never in the middle of a task, a sentence or the person's own typing.
            if(wheneverDue.Count==0 || !FreeForWaiting)return;
            // What would open a window waits while a game or film fills the screen.
            int next=wheneverDue.FindIndex(d=>QuietTime.Opens(Occasion,wheneverFront.Contains(d.Act)));
            if(next<0)return;
            var due=wheneverDue[next];wheneverDue.RemoveAt(next);
            await DoWhenever(due.Rule,due.Act,due.Path,due.Until);
        }catch(Exception e) when(e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or TimeoutException){} // That was no look, and says nothing.
        finally{wheneverBusy=false;}
    }
    async Task LookAtApps(CancellationToken token){
        string[] apps=whenever.Where(r=>r.App!="").Select(r=>r.App).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(await wheneverReader.TryRead(_=>WheneverSight(apps),TimeSpan.FromSeconds(4),token) is not {} there)return;
        foreach(string app in apps){
            if(!wheneverApps.TryGetValue(app,out var state))wheneverApps[app]=state=new();
            if(state.Look(there.Contains(app)) is {} what)Happened(r=>r.Kind==what && r.App.Equals(app,StringComparison.OrdinalIgnoreCase),"");
        }
    }
    async Task<bool> LookAtDownloads(CancellationToken token){
        var known=wheneverFiles;
        var files=await Task.Run(()=>watchEyes.Downloads(wheneverDownloads==null?null:known),token).WaitAsync(TimeSpan.FromSeconds(8),token);
        if(files==null)return false;
        if(wheneverDownloads==null){
            wheneverDownloads=new();wheneverFiles=files.Select(f=>f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            wheneverDownloads.Look(files,watchEyes.Where);return true;
        }
        if(wheneverDownloads.Look(files,watchEyes.Where) is not {} news)return true;
        wheneverDownloads=null;await LookAtDownloads(token); // From here on it waits for the next one.
        if(news.Sure)Happened(r=>r.Kind==WheneverKind.Download,news.Path);
        return true;
    }
    void Happened(Func<WheneverRule,bool> which,string path){
        foreach(var rule in whenever.Where(which).ToArray()){
            // An app that keeps restarting must not keep this going.
            if(wheneverDone.TryGetValue(rule.Id,out long last) && Now-last<WheneverGapMs)continue;
            wheneverDone[rule.Id]=Now;
            foreach(string act in rule.Acts){
                if(act==WheneverRule.Tell){TellWaiting(rule.Happened+".");Chime(System.Media.SystemSounds.Asterisk);}
                else wheneverDue.Add((rule,act,path,Now+WheneverPatienceMs));
            }
        }
    }
    async Task DoWhenever(WheneverRule rule,string words,string path,long until){
        DelayedAct? act=null;
        if(rule.Kind==WheneverKind.Download && DownloadAct(words) is {} then){
            var now=WatchClock();
            var run=new WatchRun(new(WatchKind.Download,"","","",then,"",WatchAsk.Usual,false),WatchRow("",now,now),now);
            // A page can start a download by itself, so no file opens before somebody has seen its name.
            act=new(then==WatchThen.File?$"Open “{(path==""?"it":Path.GetFileName(path))}”?":null,async(_,_,token)=>{
                RequireReadyToDispatch();State(2,"Opening");
                return await Task.Run(()=>WatchForOpen(run,new(WatchEnd.Done,"",path),token),token).WaitAsync(TimeSpan.FromSeconds(12),token);
            },true);
        }else try{act=await ReadDelayed(words,CancellationToken.None);}catch(Exception){}
        if(act==null){TellWaiting($"{rule.Happened}, but I can’t {words} now. Nothing was changed.");return;}
        // It may have been stopped, or something else may have started, while that was read.
        if(!whenever.Contains(rule))return;
        if(!QuietTime.Opens(Occasion,act.Front)){wheneverFront.Add(words);wheneverDue.Add((rule,words,path,until));return;}
        if(!FreeForWaiting){wheneverDue.Insert(0,(rule,words,path,Now+WheneverPatienceMs));return;}
        if(act.Question==null && Navigate.IsChecked==true){
            if(!IsVisible)TellWaiting($"{rule.Happened}: {words}.");
            RunWaiting(words,act);return;
        }
        // The question is kept where the click rule sees it, and it comes back every time.
        string question=$"{rule.Happened}. "+(act.Question??$"Should I {words}?");
        Ask(new(null,0,null,false,Each:new(question,async token=>{
            if(act.Do==null)return AfterThisTurn(words,token);
            await AllowWindowsStep(words,question,"Continue",token);
            return await act.Do(words,Desktop.Target(previous),token);
        })),120);
        TellWaiting(question);
    }
}
