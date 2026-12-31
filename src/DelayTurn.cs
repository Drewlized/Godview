using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Dispatcher-owned. Timers, reminders and actions that wait. An action is kept as the person's own words and is
// read again when its time comes, with the windows and settings of that moment. Windows' own alarms and
// scheduled tasks are never read or changed.
public partial class Popup
{
    /// <summary>An action that may wait. A question means that it needs a yes. Without Do, the normal route runs it.</summary>
    sealed record DelayedAct(string? Question,Func<string,IntPtr,CancellationToken,Task<string>>? Do,bool Front=false);
    // Would open a window, and a game or film fills the screen. It waits, and is told as missed when that lasts too long.
    readonly HashSet<Guid> heldBack=[];
    readonly WaitingList waiting=new();
    readonly WaitingStore waitingFile=new(Path.Combine(Folder,"waiting.bin"),
        data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),
        data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
    SteadyClock? waitClock; // A window timer can wait behind other work, and a reminder would come late.
    WaitingBoard? waitBoard;
    Forms.ToolStripMenuItem? waitMenu;
    (string Text,DelayedAct Act)? dueAct;
    bool startingWait;
    int soundSwitches;

    void SetupWaiting()
    {
        SetupNewParts();
        waitClock=new(()=>WaitTick());
        Closed+=(_,_)=>{waitClock?.Stop();waitBoard?.Close();waitBoard=null;};
        try{waiting.Load(waitingFile.Load());}
        catch(Exception ex) when(StorageProblem(ex)){TellWaiting("I couldn’t read the timers and reminders from before the restart. Please set them again.");}
        LoadWhenever();
        KeepWaiting.IsChecked=waitingFile.Enabled;
        KeepWaiting.Click+=(_,_)=>KeepAfterRestart(KeepWaiting.IsChecked==true);
        WaitingChanged();
    }
    string KeepAfterRestart(bool keep)
    {
        string answer;
        try{
            if(keep)waitingFile.TurnOn(waiting.Items);else waitingFile.TurnOff();
            answer=keep?"Timers, reminders and waiting actions now survive a restart of Godview. They are encrypted on this PC. Godview has to be running when the time comes."
                :"Timers, reminders and waiting actions now end when Godview closes. The saved list is deleted.";
            SaveWhenever();
        }catch(Exception ex) when(StorageProblem(ex)){answer="I couldn’t change that setting. Nothing was changed.";}
        KeepWaiting.IsChecked=waitingFile.Enabled;
        return answer;
    }
    void WaitingChanged()
    {
        try{waitingFile.Save(waiting.Items);}
        catch(Exception ex) when(StorageProblem(ex)){Caption("I couldn’t save what is waiting. It still works until Godview closes.");}
        if(waiting.Any)waitClock?.Start();else waitClock?.Stop();
        ShowWaiting();ShowWaitingMenu();
    }
    void ShowWaitingMenu()
    {
        if(tray?.ContextMenuStrip is not {} menu)return;
        if(waitMenu==null)menu.Items.Insert(0,waitMenu=new("Waiting"));
        foreach(var old in waitMenu.DropDownItems.Cast<Forms.ToolStripItem>().ToArray())old.Dispose();
        waitMenu.DropDownItems.Clear();
        // An ampersand would underline the next letter.
        foreach(var item in waiting.Items)waitMenu.DropDownItems.Add("Cancel “"+item.Title.Replace("&","&&")+"”",null,(_,_)=>DropWaiting(item));
        waitMenu.Visible=waiting.Any;
    }
    void ShowWaiting()
    {
        if(WaitingRows is {Count:0}){waitBoard?.Hide();return;}
        // The list must not lie over a control that a running task looks for.
        if(session!=null && mode==2){waitBoard?.Hide();return;}
        waitBoard??=new(DropWaiting,ApproveWaiting){Beside=()=>[OwnPlaces.Read(panel),mini?null:OwnPlaces.Read(this)]};
        waitBoard.Update(WaitingRows,DateTimeOffset.UtcNow);
    }
    void DropWaiting(WaitingItem item)
    {
        if(DropWatchFor(item) || !waiting.Remove(item))return;
        if(Asks(item))DropWindowsQuestion();
        WaitingChanged();
        if(session==null && IsVisible)Caption(item.State==WaitingState.Ringing?"Okay.":$"Cancelled “{item.Title}”.");
    }
    // The button on the list. It is the same yes as a spoken one.
    void ApproveWaiting(WaitingItem item)
    {
        if(item.State!=WaitingState.Asking || !waiting.Has(item)){
            TellWaiting("That isn’t waiting any more. Nothing was changed.");return;
        }
        if(session!=null || modal || Options.IsVisible){Caption("Finish what is open first, then press it again.");return;}
        DropWindowsQuestion();
        RunWaiting(item.Text,new(null,(q,_,token)=>RunAsked(item,q,token)));
    }
    bool Asks(WaitingItem item)=>item.State==WaitingState.Asking && windowsOpen.Each?.Question==item.Question;
    bool QuestionOpen=>windowsOpen!=nothingOpen && Now<windowsOpenUntil || pendingChoice is {Expired:false};
    // Never start in the middle of a task, a sentence, an open question or the person's own typing.
    bool FreeForWaiting
    {
        get{
            if(!loaded || modal || standby || routine!=null || session!=null || startingWait || mode is not (0 or 1) || Options.IsVisible || heard!="" || speakerPending!=0 ||
               pendingTurns.Count>0 || pausedTask!=null || possibleStop!=null || QuestionOpen)return false;
            try{return unchecked((uint)Environment.TickCount-Desktop.Measure().At)>=1000 && !Desktop.InputHeld();}
            catch(InputTakeoverException){return false;}
        }
    }
    void WaitTick()
    {
        var now=DateTimeOffset.UtcNow;
        bool changed=soundSwitches!=Actions.Volume.Switches && waiting.DropSoundBack();soundSwitches=Actions.Volume.Switches;
        foreach(var item in waiting.Items){
            var step=WaitingList.Next(item,now,FreeForWaiting);
            if(step==WaitingStep.Ring){
                item.State=WaitingState.Ringing;item.Since=now;changed=true;
                string late=now-item.Due>TimeSpan.FromMinutes(2)?" It was due "+Clock(item.Due)+".":"";
                TellWaiting((item.Kind==DelayKind.Timer?item.Text is "" or "Alarm"?"Time’s up.":$"Time’s up: {item.Text}.":item.Text==""?"This is your reminder.":"Reminder: "+item.Text)+late);
            }
            else if(step==WaitingStep.Missed){
                bool asked=item.State==WaitingState.Asking;
                if(Asks(item))DropWindowsQuestion();
                waiting.Remove(item);changed=true;
                TellWaiting(asked?$"I didn’t do “{item.Title}”, because there was no answer.":$"I didn’t do “{item.Title}”. It was due {Clock(item.Due)}, and the PC was asleep, locked or busy then.");
            }
            else if(step==WaitingStep.Run && heldBack.Contains(item.Id) && !QuietTime.Opens(Occasion,true))continue;
            else if(step==WaitingStep.Run){StartWaiting(item);break;}
            if(item.State==WaitingState.Ringing && item.Sounds<5 && (now-item.Since).TotalSeconds>=item.Sounds*4){item.Sounds++;Chime(System.Media.SystemSounds.Exclamation);}
        }
        if(changed)WaitingChanged();else ShowWaiting();
    }
    static string Clock(DateTimeOffset due)=>WaitingList.Clock(due,DateTimeOffset.UtcNow,TimeZoneInfo.Local,CultureInfo.CurrentCulture);
    void TellWaiting(string message)
    {
        if(IsVisible && session==null && !modal)Caption(message);
        // A watch must not read this message back from the screen.
        watchQuiet=DateTimeOffset.UtcNow+TimeSpan.FromSeconds(12);
        // What rings or asks also stays in the list in the corner.
        Announce(message,IsVisible && session==null && !modal || waiting.Items.Any(i=>i.State!=WaitingState.Waiting));
    }

    async void StartWaiting(WaitingItem item)
    {
        startingWait=true;
        DelayedAct? act=null;
        try{act=GoingBack(item) is {} back?await back():await ReadDelayed(item.Text,CancellationToken.None);}
        catch(Exception){}
        finally{startingWait=false;}
        // It may have been cancelled, or something else may have started, while this looked.
        if(!waiting.Has(item) || !FreeForWaiting)return;
        // Somebody chose another level since then. That one stays.
        if(ReferenceEquals(act,LeftAlone)){waiting.Remove(item);held.RemoveAll(h=>h.Item==item);WaitingChanged();return;}
        if(act!=null && !QuietTime.Opens(Occasion,act.Front)){heldBack.RemoveWhere(id=>waiting.Items.All(i=>i.Id!=id));heldBack.Add(item.Id);return;}
        heldBack.Remove(item.Id);
        if(act==null){
            waiting.Remove(item);WaitingChanged();
            TellWaiting($"It’s time for “{item.Title}”, but that isn’t available now. Nothing was changed.");return;
        }
        if(act.Question!=null || Navigate.IsChecked!=true){
            item.State=WaitingState.Asking;item.Since=DateTimeOffset.UtcNow;
            item.Question=$"It’s time for “{item.Title}”. "+(act.Question??"Should I do it now?");
            Ask(new(null,0,null,false,Each:new(item.Question,token=>RunAsked(item,item.Text,token))),180);
            WaitingChanged();TellWaiting(item.Question);
            Chime(System.Media.SystemSounds.Asterisk);return;
        }
        waiting.Remove(item);WaitingChanged();
        if(!IsVisible)TellWaiting($"It’s time: {item.Title}.");
        RunWaiting(item.Text,act);
    }
    // The normal way for any request, so stopping, taking over and every check work as always.
    void RunWaiting(string text,DelayedAct act)
    {
        dueAct=(text,act);
        Run(text);
        // Run takes it as soon as it begins. What is left here never began.
        if(dueAct==null)return;
        dueAct=null;TellWaiting($"I couldn’t start “{text}”. Nothing was changed.");
    }
    async Task<string> RunAsked(WaitingItem item,string q,CancellationToken token)
    {
        if(!waiting.Remove(item))return "That is no longer waiting. Nothing was changed.";
        WaitingChanged();
        var act=await ReadDelayed(item.Text,token);
        token.ThrowIfCancellationRequested();
        if(act==null)return "That isn’t available now. Nothing was changed.";
        if(act.Do==null)return AfterThisTurn(item.Text,token);
        // With automatic actions off, the button is still needed.
        await AllowWindowsStep(q,act.Question??item.Title+"?","Continue",token);
        return await act.Do(q,Desktop.Target(previous),token);
    }
    // The only actions that may wait: each is easy to undo, and a fixed rule knows it. Read twice: when it is
    // asked for, and again when its time comes.
    async Task<DelayedAct?> ReadDelayed(string text,CancellationToken token)
    {
        string q=SpokenSites.Normalize(Desktop.FluentAction(text)),cmd=Actions.CommandText(q).TrimEnd('.','?','!');
        // The "not" in "do not disturb" is part of its name.
        if(SystemJob.Read(cmd) is {Kind:SystemJob.Do.Quiet,Reads:false} quiet)return new(null,(said,target,ct)=>RunSystem(quiet,said,target,ct));
        if(Intent.IsDiscussion(q) || Sensitive(q) || WindowsControl.OnlyAsks(q))return null;
        if(DesktopRequest.Read(q) is bool show)return new(null,(_,_,ct)=>windows.ShowDesktop(show,ct),true);
        if(VolumeRequest.Read(q) is {} volume){
            int now=Actions.Volume.Current();
            return new(volume.Question(now),(_,_,_)=>{Actions.Volume.Apply(null,volume.Target(Actions.Volume.Current()));return Task.FromResult(Actions.Volume.Read().Text);});
        }
        if(SoundRequest.Resolve(q)!=null)return new(null,null);
        // "Night light at nine" turns it on.
        if(SystemJob.NightLight(q) is {} night)return new(null,async(_,target,ct)=>await RunSystem(night,q,target,ct));
        if(VideoGoal.Read(q,true) is {Mode:"pause" or "resume",Terms:""} video && Regex.IsMatch(cmd,@"(?i)\b(?:video|movie|clip)\b"))
            return new(null,async(said,target,ct)=>VideoContext(target)?await Playback(video,said,target,null,ct):"There is no video in front now. Nothing was changed.");
        var control=WindowsControl.Parse(cmd,Actions.SpokenNumber);
        var plan=control!=null?WindowsPlan.Of([control],null):WindowsPlan.Parse(cmd,false,Actions.SpokenNumber);
        if(plan!=null){
            if(plan.Question!=null || !plan.Changes)return null;
            return new(plan.Warning,async(said,target,ct)=>{
                if(plan.Page==null && plan.Controls is [{Kind:"media",Scope:"",Action:not "replay"} song] && VideoContext(target))
                    return await Playback(new VideoGoal(song.Action=="play"?"resume":song.Action),said,target,null,ct);
                return await RunWindowsPlan(plan,target,ct)??"No music app is offering controls right now. Nothing was changed.";
            },plan.Page!=null);
        }
        if(WindowsSettings.Parse(cmd,false) is {} page)return new(null,(_,_,_)=>{windows.OpenPage(page.Page.Uri);return Task.FromResult(WindowsSettings.Opening(page));},true);
        if(Regex.IsMatch(cmd,@"(?i)^(?:open|show) (?:the |my )?(?:downloads|documents|pictures|music|videos|desktop|file explorer|google chrome|chrome)(?: folder)?$") || Desktop.Destination(cmd)!=null)return new(null,null,true);
        string? app=await Task.Run(()=>Apps.AppRequest(cmd),token).WaitAsync(TimeSpan.FromSeconds(3),token);
        return app==null || app=="G-Helper" || Apps.NeedsReview(app) && !Apps.NamedLaunch(app,cmd)?null:new(null,null,true);
    }

    async Task<string?> DelayTurn(string q,IntPtr target,WindowsOpen open,CancellationToken token,(string Text,DelayedAct Act)? dueNow=null)
    {
        waitBoard?.Hide();
        if(dueNow is {} due){
            if(due.Act.Do==null)return null;
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
            return await due.Act.Do(q,target,token);
        }
        // "No" to a waiting action ends it.
        if(open.Each is {} each && waiting.Items.FirstOrDefault(i=>i.State==WaitingState.Asking && i.Question==each.Question) is {} asked && WindowsControl.YesNo(Actions.CommandText(q))==false){
            waiting.Remove(asked);WaitingChanged();return $"Okay. I won’t do “{asked.Title}”.";
        }
        var now=DateTimeOffset.UtcNow;
        if(DelayCommand.Read(q) is {} command)return CommandWaiting(command,now,q);
        if(DelayRequest.MuteUntil(q,now,TimeZoneInfo.Local) is {} back && Navigate.IsChecked==true && Actions.Plan("mute",target,out var mute)!=null && mute!=null){
            if(waiting.Full)return Many();
            await TaskCheckpoint(token);RequireReadyToDispatch();mute();
            // A new length replaces the old one.
            waiting.DropSoundBack();soundSwitches=Actions.Volume.Switches;
            waiting.Add(new(DelayKind.SoundBack,"unmute",back),now);WaitingChanged();
            return $"Muted. The sound comes back {Clock(back)}, or say “unmute”.";
        }
        if(DelayRequest.While(q,now,TimeZoneInfo.Local) is {} hold && await HoldTurn(q,hold.What,hold.Due,target,token) is string holding)return holding;
        var (wanted,problem)=DelayRequest.Read(q,now,TimeZoneInfo.Local);
        // "The volume was at 30 this morning" ends in a time too, but asks for nothing.
        if(wanted?.Kind is not (DelayKind.Timer or DelayKind.Reminder) && Told.Only(q))return null;
        if(wanted==null)return problem;
        string when=Clock(wanted.Due);
        if(wanted.Kind==DelayKind.Action){
            var act=await ReadDelayed(wanted.Text,token);
            if(act==null){
                if(!Regex.IsMatch(Actions.CommandText(wanted.Text),@"(?i)^"+GuardedAction+@"\b"))return null;
                // "Add a paragraph saying we start tomorrow at 5". The time belongs to the text.
                if(EndsInText(Actions.CommandText(q),target))return null;
                return $"I can’t do “{wanted.Text}” later by myself, so I changed nothing. I can wait with music, sound, brightness, the desktop, or opening an app, site, folder or Settings page. For the rest, say “remind me” with the time.";
            }
            if(waiting.Full)return Many();
            var item=waiting.Add(wanted,now);WaitingChanged();
            return $"I’ll do “{item.Title}” {when}, {WaitingList.Long(wanted.Due-now)} from now. "+
                (act.Question!=null || Navigate.IsChecked!=true?"I’ll ask you before I do it. ":"")+"Say “cancel that” to stop it.";
        }
        if(waiting.Full)return Many();
        var added=waiting.Add(wanted,now);WaitingChanged();
        return (wanted.Kind==DelayKind.Timer?wanted.Text=="Alarm"?$"I’ll ring {when}.":$"{(wanted.Text==""?"Timer":"“"+wanted.Text+"” timer")} set for {WaitingList.Long(wanted.Due-now)}. It rings {when}.":
            $"I’ll remind you {when}"+(wanted.Text==""?".":$": “{wanted.Text}”."))+
            (waitingFile.Enabled && !WaitingStore.Kept(added)?" It looks like there is a password or a code in it, so I don’t save it. It ends when Godview closes.":"")+
            (wanted.Due-now>TimeSpan.FromHours(2)?" Godview has to be running then, and the PC awake.":"");
        string Many()=>$"{WaitingList.Most} things are already waiting. Cancel one first.";
    }
    string? CommandWaiting(DelayCommand command,DateTimeOffset now,string q)
    {
        if(command.Action is "keep" or "forget")return KeepAfterRestart(command.Action=="keep");
        if(command.Action=="list" && !waiting.Any)return "Nothing is waiting. Say “wake me up at seven” or “set a timer for ten minutes”.";
        if(command.Action=="list")return waiting.Text(now,TimeZoneInfo.Local,CultureInfo.CurrentCulture);
        // Without anything waiting, "stop the timer" can be about the page in front.
        if(!waiting.Any)return Regex.IsMatch(q,@"(?i)\b(?:alarms?|reminders?)\b")?"Nothing is waiting, so there is nothing to cancel.":null;
        var found=waiting.Named(command,now,TimeZoneInfo.Local);
        if(found.Length==0)return "I have nothing like that waiting.\n"+waiting.Text(now,TimeZoneInfo.Local,CultureInfo.CurrentCulture);
        if(command.Action=="cancel" && found.Length>1)
            return "Which one? "+string.Join(", ",found.Select(i=>$"“{i.Title}” in {WaitingList.Left(i.Due-now)}"))+". You can also say “cancel all timers”, or press the cross beside it.";
        foreach(var item in found)waiting.Remove(item);
        WaitingChanged();
        return "Cancelled "+string.Join(", ",found.Select(i=>$"“{i.Title}”"))+".";
    }

    /// <summary>True when "stop" already has something else to stop: a task, a review, or another question.</summary>
    bool StopIsForSomethingElse=>session!=null && mode is 2 or 4 || pausedTask!=null || QuestionOpen && !waiting.Items.Any(Asks);
    void StopSaid(string words)=>StopSaid(words,StopIsForSomethingElse);
    void StopSaid(string words,bool other)
    {
        DropThinking();
        string? note=null;
        string plain=WindowsSettings.Words(Actions.CommandText(words));
        if(!other && waiting.Any && Regex.IsMatch(plain,"^(?:stop|stop it|stop that|stop now|cancel|cancel that|never mind|nevermind)$")){
            var gone=waiting.Stop(plain.StartsWith("stop"),DateTimeOffset.UtcNow);
            if(gone.Length>0)WaitingChanged();
            note=(gone.Length>0?"Stopped "+string.Join(", ",gone.Select(i=>$"“{i.Title}”"))+". ":"")+
                (waiting.Any?"Still waiting: "+string.Join(", ",waiting.Items.Select(i=>$"“{i.Title}”"))+". Name one to cancel it, or press its cross.":"");
        }
        if(!other && StopWatchForWords(words) is string ended)note=(note is null or ""?"":note.Trim()+" ")+ended;
        bool listened=Live,parts=PartsStopped()!=null; // Then what was not done is said, and that stays.
        Cancel(this,new());
        if(note!=null)Thread(words,note.Trim());
        else if(listened && !Live && !parts)Caption("Stopped. Press the microphone to talk again.");
    }
}
