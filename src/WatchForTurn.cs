using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Dispatcher-owned. A watch exists only after an explicit request and only in memory. It looks only while its row
// in the small list of waiting things can be seen, and it only tells, shows or opens. The rules are in WatchFor.cs.
public partial class Popup{
    sealed class WatchRun(WatchAsk ask,WaitingItem row,DateTimeOffset started){
        internal readonly WatchAsk Ask=ask;
        internal readonly DateTimeOffset Started=started;
        internal WaitingItem Row=row;
        internal WatchPlace? Place;
        internal Func<CancellationToken,WatchNews?> Look=_=>null;
        internal volatile WatchNews? Seen; // Kept here, so a look that took too long is not lost.
        internal WatchNews? News;  // It happened. Showing or opening waits until the person's hands are still.
        internal volatile bool MissedRead; // The last look failed. One that worked later makes up for it.
        internal long Next,End;    // On the computer’s own count, which nobody can set back.
    }
    internal static Func<DateTimeOffset> WatchClock=()=>DateTimeOffset.UtcNow; // The tests have their own.
    const int WatchForMost=5;
    static readonly TimeSpan WatchForPatience=TimeSpan.FromMinutes(5);
    internal const int WatchStillMs=2000;
    readonly List<WatchRun> watchFor=new();
    readonly BoundedReader watchForReader=new();
    IWatchEyes watchEyes=new WatchEyes();
    SteadyClock? watchForClock;
    bool watchForBusy;

    // What the small list shows. Watches come after what waits for a time.
    IReadOnlyList<WaitingItem> WaitingRows=>watchFor.Count==0?waiting.Items:[..waiting.Items,..watchFor.Select(w=>w.Row)];
    bool WatchSignInSight=>waitBoard?.IsVisible==true;

    // Null means "not about a watch".
    async Task<string?> WatchForTurn(string q,IntPtr target,WindowsOpen asked,CancellationToken token){
        // The words of an action that is due now are no new request.
        if(dueAct!=null)return null;
        string text=Actions.CommandText(q);
        // Switched off, only a clear request gets an answer. Everything else goes on as if this didn’t exist.
        if(!NewParts.Watch)return !Intent.IsDiscussion(q) && ScreenWatchRequest.Parse(q).Request==null && WatchAsk.Read(text).Ask!=null?WatchForOff:null;
        // "Never mind" is the answer to an open question first.
        if(WatchCommand.Read(text) is {} command && !(WatchCommand.Halts(text) && asked with{Click=false}!=nothingOpen))return WatchForCommand(command);
        var (ask,problem)=WatchAsk.Read(text);
        if(ask==null || Intent.IsDiscussion(q))return Intent.IsDiscussion(q)?null:problem;
        // A video or another voice in the room can say such words. While something else plays, it begins with a click.
        if(asked.Click)await Review(q,$"Watch for {ask.Thing} and {ask.Promise}?","Start watching",token,true);
        // Asked for again, such as with another ending: the new one counts.
        var same=watchFor.FirstOrDefault(w=>w.Ask.Kind==ask.Kind && w.Ask.Who==ask.Who && w.Ask.App==ask.App && w.Ask.What==ask.What && w.Ask.Value?.What==ask.Value?.What && w.Ask.Value?.Subject==ask.Value?.Subject);
        if(watchFor.Count-(same==null?0:1)>=WatchForMost)return "I’m already watching for five things. Say “stop watching” first.";
        if(ask.Then==WatchThen.Open && await ReadDelayed(ask.Open,token) is not {Question:null})
            return $"I don’t know how to {ask.Open} by myself, so I’m not watching. I can open an app, a site, a folder or a Settings page.";
        var now=WatchClock();
        var run=new WatchRun(ask,WatchRow(ask.Row,now,now+ask.For),now);
        string note="",where="that window";
        (WatchPlace? Place,WindowSight? First,string Problem) found=default;
        if(ask.Kind!=WatchKind.Download){
            found=await Task.Run(()=>watchEyes.Find(ask,target,token),token).WaitAsync(TimeSpan.FromSeconds(12),token);
            // "Tell me when it's finished" with nothing running in front: a download that runs is meant.
            if(found.Place==null && ask is {Kind:WatchKind.Progress,What:"",App:""} && await Task.Run(()=>watchEyes.Downloads(null),token).WaitAsync(TimeSpan.FromSeconds(8),token) is {} files && files.Any(f=>DownloadWatch.Partial(f.Name))){
                ask=ask with{Kind=WatchKind.Download};
                run=new WatchRun(ask,WatchRow(ask.Row,now,now+ask.For),now);
                same=watchFor.FirstOrDefault(w=>w.Ask.Kind==ask.Kind && w.Ask.Who=="" && w.Ask.What=="");
            }
        }
        if(ask.Kind==WatchKind.Download){
            where="your Downloads folder";
            var state=new DownloadWatch();
            HashSet<string>? known=null;
            var first=await Task.Run(()=>watchEyes.Downloads(null),token).WaitAsync(TimeSpan.FromSeconds(8),token);
            if(first==null)return "I can’t read your Downloads folder, so I’m not watching.";
            state.Look(first,watchEyes.Where);
            known=first.Select(f=>f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            run.Look=_=>{
                if(watchEyes.Downloads(known) is {} files)return state.Look(files,watchEyes.Where);
                run.MissedRead=true;
                return null;
            };
            note=!state.Begun?" None is running now, so I’ll wait for the next one.":state.Count>1?$" {state.Count} are running, and I’ll wait for all of them.":
                ask.What.Length>0?$" I can’t tell by its name whether it is the {ask.What} one.":"";
        }else{
            var (place,first,why)=found;
            // Somebody can write anywhere, so every window that shows a number of new messages in its title counts.
            TitlesWatch? titles=null;
            if(ask.Anyone){
                titles=new();titles.Look(await Task.Run(()=>watchEyes.Titles(token),token).WaitAsync(TimeSpan.FromSeconds(12),token));
                where=place==null?"the titles of your open windows":"the chat in front and the titles of your other windows";
                note=" An app that shows no number of new messages in its title can’t tell me.";
            }
            if(titles!=null && place==null)run.Look=stop=>titles.Look(watchEyes.Titles(stop));
            else if(place==null || first==null)return why+" I’m not watching.";
            else if(ask.Kind==WatchKind.Value){
                if(first.Number is not {} number)return "I can’t read that number, so I’m not watching.";
                var state=new ValueWatch(ask.Value!,number);
                if(state.Not is {} already)return already+" I’m not watching.";
                run.Look=stop=>{
                    var sight=watchEyes.Look(place,ask,stop);
                    if(sight is {Open:true,Number:null})run.MissedRead=true;
                    return state.Look(sight);
                };
                note=ask.Value!.Words?"":$" It is {number.Shown} now.";
                if(place.Page!="")note+=" I don’t reload the page, so I notice it only when the page itself changes.";
            }else if(ask.Kind==WatchKind.Reply){
                var state=new ReplyWatch(ask.Who);state.Look(first);
                run.Look=stop=>state.Look(watchEyes.Look(place,ask,stop)) ?? titles?.Look(watchEyes.Titles(stop).Where(t=>t.Window!=place.Window).ToArray());
            }else{
                var state=new ProgressWatch(ask.Thing);
                if(first.Bar>=99.95 || WatchTitle.Percent(first.Title)==100)return "The progress there is already at its end, so there is nothing to watch.";
                state.Look(first);
                run.Look=stop=>state.Look(watchEyes.Look(place,ask,stop));
                if(!state.Began)note=" I see no progress there yet, so I’ll wait for it to begin.";
            }
            run.Place=place;
        }
        token.ThrowIfCancellationRequested();
        if(same!=null)watchFor.Remove(same);
        run.Next=Now+WatchStillMs;run.End=Now+(long)ask.For.TotalMilliseconds;watchFor.Add(run);
        // No sign, no watch. A sentence with a comma was looked at as several requests first, and the list hides while that thinks.
        if(mode==2)State(0);
        try{ShowWaiting();}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        if(!WatchSignInSight){
            watchFor.Remove(run);ShowWaiting();
            return "I can’t show the sign that says I’m watching, so I’m not watching.";
        }
        if(watchForClock==null){
            watchForClock=new(async()=>await WatchForTick());
            Closed+=(_,_)=>StopWatchFor();
        }
        watchForClock.Start();
        return $"I’m watching for {ask.Thing} and will {ask.Promise}. I look only at {where}, for up to {WatchAsk.Long(ask.For)}{(ask.Shortened?", which is the most I do":"")}.{note}"+
            (Navigate.IsChecked!=true && ask.Then!=WatchThen.Tell?" I’ll ask you before I do it.":"")+" Say “stop watching” or press its cross to end it.";
    }
    const string WatchForOff="I can do that once “Watch for something” is on. It is in Settings.";
    static WaitingItem WatchRow(string text,DateTimeOffset now,DateTimeOffset until)=>new(Guid.NewGuid(),DelayKind.Action,text,now,until);

    string? WatchForCommand(WatchCommand command){
        // Nothing of this kind: the watch for words on the screen, or the model, answers.
        if(watchFor.Count==0)return null;
        if(command.Action=="list")
            return "I’m watching for "+string.Join(", ",watchFor.Select(w=>$"{w.Ask.Thing} (for {WaitingList.Long(w.Row.Due-WatchClock())} more)"))+
                (watches.Count>0?", and for words on the screen":"")+". Say “stop watching” to end.";
        var gone=watchFor.Where(w=>command.Means(w.Ask)).ToArray();
        if(gone.Length==0)return null;
        foreach(var run in gone)watchFor.Remove(run);
        // A bare "stop watching" means everything.
        if(command.Kind==null)StopWatches();
        WatchForChanged();
        return "I stopped watching for "+string.Join(", ",gone.Select(w=>w.Ask.Thing))+".";
    }
    void WatchForChanged(){if(watchFor.Count==0)watchForClock?.Stop();ShowWaiting();}
    void StopWatchFor(){if(watchFor.Count==0)return;watchFor.Clear();WatchForChanged();}
    // A plain "stop" or "never mind", when nothing else is running or waiting for it.
    string? StopWatchForWords(string words){
        if(watchFor.Count==0 || !(StopRequest.Is(words) || WatchCommand.Halts(words)))return null;
        return WatchForCommand(new("stop"));
    }
    // The cross on its row.
    bool DropWatchFor(WaitingItem item){
        if(watchFor.FirstOrDefault(w=>w.Row.Id==item.Id) is not {} run)return false;
        watchFor.Remove(run);WatchForChanged();
        if(session==null && IsVisible)Caption($"I stopped watching for {run.Ask.Thing}.");
        return true;
    }

    // By the time of day, and by the computer's own count: a clock that is set back makes no watch longer.
    bool WatchOver(WatchRun run)=>WatchClock()>=run.Row.Due || Now>=run.End;
    // The end doesn't wait for a look that takes long.
    void EndOverdueWatches(){
        foreach(var run in watchFor.Where(WatchOver).ToArray())
            WatchForEnd(run,run.News==null?$"I stopped watching for {run.Ask.Thing} after {WatchAsk.Long(run.Ask.For)}. "+(run.MissedRead?"I couldn’t look at it at the end, so it may have happened.":"I didn’t see it happen."):
                run.Ask.Then==WatchThen.Show?"You were busy, so I didn’t show it.":"You were busy, so I opened nothing.");
    }
    async Task WatchForTick(){
        EndOverdueWatches();
        if(watchForBusy)return;
        watchForBusy=true;
        try{
            ShowWaiting();
            foreach(var run in watchFor.ToArray()){
                if(!watchFor.Contains(run))continue;
                if(WatchOver(run)){EndOverdueWatches();continue;}
                if(run.News is {} due){
                    if(!WatchHandsStill)continue;
                    watchFor.Remove(run);WatchForChanged();
                    await WatchForDo(run,due);
                    return; // One thing at a time.
                }
                // Not a look without the sign in sight. A running task hides it for a moment.
                if(Now<run.Next || !WatchSignInSight)continue;
                long from=Now;
                run.MissedRead=false;
                if(run.Seen==null)try{
                    if(await watchForReader.TryRead(stop=>{if(run.Look(stop) is {} seen)run.Seen=seen;return run;},TimeSpan.FromSeconds(5),CancellationToken.None)==null)
                        run.MissedRead=true;
                }catch(Exception){run.MissedRead=true;} // Retry until expiry, without announcing each failure.
                // No timer tick is guaranteed while the provider is answering.
                // A late result must never extend an expired watch into an action.
                if(!watchFor.Contains(run))continue;
                // Telling it late is still true and changes nothing.
                if(WatchOver(run) && !(run.Seen!=null && run.Ask.Then==WatchThen.Tell)){run.MissedRead|=run.Seen!=null;EndOverdueWatches();continue;}
                // A heavy window is looked at less often.
                run.Next=Now+Math.Clamp((Now-from)*6,WatchStillMs,15000);
                if(run.Seen is not {} news)continue;
                // "Open it" after this news means that file.
                if(news.Sure && run.Ask.Kind==WatchKind.Download && news.Path.Length>0)DownloadTalk.About(Path.IsPathFullyQualified(news.Path)?news.Path:Path.Combine(watchEyes.DownloadsFolder,news.Path));
                if(!news.Sure || run.Ask.Then==WatchThen.Tell){WatchForEnd(run,news.Text+(news.Sure || run.Ask.Then==WatchThen.Tell?"":run.Ask.Then==WatchThen.Show?" So I didn’t show it.":" So I opened nothing."));continue;}
                TellWaiting(news.Text);
                var now=WatchClock();
                run.News=news;run.End=Now+(long)WatchForPatience.TotalMilliseconds;run.Row=WatchRow(run.Ask.Then==WatchThen.Show?"Showing it when you pause":"Opening it when you pause",now,now+WatchForPatience);
                ShowWaiting();
            }
        }finally{watchForBusy=false;}
    }
    void WatchForEnd(WatchRun run,string text){
        watchFor.Remove(run);WatchForChanged();
        TellWaiting(text);Chime(System.Media.SystemSounds.Asterisk);
    }
    // Showing or opening never lands in the middle of the person's own work.
    bool WatchHandsStill{
        get{
            if(!FreeForWaiting || !QuietTime.Opens(Occasion,true))return false;
            try{return unchecked((uint)Environment.TickCount-Desktop.Measure().At)>=WatchStillMs;}
            catch(InputTakeoverException){return false;}
        }
    }
    async Task WatchForDo(WatchRun run,WatchNews news){
        string words;DelayedAct? act;
        if(run.Ask.Then==WatchThen.Open){
            words=run.Ask.Open;
            try{act=await ReadDelayed(words,CancellationToken.None);}catch(Exception){act=null;}
            if(act is not {Question:null}){TellWaiting($"I can’t {words} now. Nothing was opened.");return;}
        }else{
            words=run.Ask.Then==WatchThen.Show?"show what I was waiting for":"open what I was waiting for";
            act=new(null,async(_,_,token)=>{
                RequireReadyToDispatch();State(2,"Opening");
                return await Task.Run(()=>WatchForOpen(run,news,token),token).WaitAsync(TimeSpan.FromSeconds(12),token);
            });
        }
        if(Navigate.IsChecked==true){
            // It may have become busy while that was read.
            if(!FreeForWaiting){TellWaiting("You were busy, so I left it.");return;}
            RunWaiting(words,act);return;
        }
        // With automatic actions off, the person decides. The question is kept where the click rule sees it.
        string question=news.Text+(run.Ask.Then==WatchThen.Show?" Should I show it?":" Should I open it now?");
        Ask(new(null,0,null,false,Each:new(question,async token=>{
            if(act.Do==null)return AfterThisTurn(words,token);
            await AllowWindowsStep(words,question,"Continue",token);
            return await act.Do(words,Desktop.Target(previous),token);
        })),120);
        TellWaiting(question);
    }
    // Off the window's own thread.
    string WatchForOpen(WatchRun run,WatchNews news,CancellationToken token){
        // The window that was watched, and never another one that has its number now.
        if(run.Ask.Then==WatchThen.Show && run.Place is {} place)return watchEyes.Show(place)?"Here it is.":"That window isn’t there any more.";
        string? file;
        if(run.Ask.Kind==WatchKind.Download)file=news.Path.Length==0?null:Path.IsPathFullyQualified(news.Path)?news.Path:Path.Combine(watchEyes.DownloadsFolder,news.Path);
        else{
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);limit.CancelAfter(TimeSpan.FromSeconds(6));
            file=watchEyes.Newest(run.Started.UtcDateTime,limit.Token);
            token.ThrowIfCancellationRequested();
            if(file==null)return "I don’t know where it was saved, so I opened nothing. I looked for a new picture, video or sound in your own folders.";
        }
        if(run.Ask.Then==WatchThen.File){
            if(file==null)return "There is more than one file, so I opened none of them.";
            return watchEyes.OpenFile(file) ?? "Opening it.";
        }
        string folder=file==null?watchEyes.DownloadsFolder:Path.GetDirectoryName(file)!;
        return watchEyes.OpenFolder(folder) ?? (run.Ask.Kind==WatchKind.Download?"Here’s the folder.":"Here’s the folder with the newest file.");
    }
}
