using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Everyday Windows requests. Popup.Run asks once per turn; null means "not mine, carry on".</summary>
public partial class Popup
{
    IWindowsHardware windows=new WindowsHardware();
    WindowsDevices? windowsDevices;
    WindowsDevices WindowsWork=>windowsDevices??=new(windows);

    // One open question at a time. Run takes it at the start of every turn, whatever
    // that turn says, so a later "yes" to something else can never approve it.
    // Click: the reply came while another app played sound, so it can't approve by itself.
    sealed record WindowsOpen(WindowsPlan? Ask,IntPtr Window,WindowsSettings.Page[]? Pages,bool Fix,NamedAsk? Named=null,FileList? Files=null,EverydayAsk? Each=null,bool CloseWhat=false,bool Click=false,DirectAsk? Direct=null,OwnQuestion? Own=null,AttachAsk? Attach=null,ShotAsk? Shot=null,JobOpen? Job=null);
    static readonly WindowsOpen nothingOpen=new(null,0,null,false);
    WindowsOpen windowsOpen=nothingOpen;
    long windowsAskedAt,windowsOpenUntil,windowsFixUntil;
    WindowsFix? windowsFix;
    // Titles and process names are data from other programs. Keep them out of the next model request.
    bool windowsPrivate;
    partial void AnswerWindowsTurn(string words,ref string prior)
    {
        if(windowsOpen!=nothingOpen && Now<windowsOpenUntil && (WindowsControl.YesNo(words)==false || windowsOpen.Files?.Choose(words).Kind>FileList.Reply.None))prior="";
        AnswerPick(words,ref prior);
    }
    // The question about the best guess, in ChooseControl.cs.
    partial void AnswerPick(string words,ref string prior);
    partial void DropPick(long spokenAt);
    // A reply spoken before the question was asked can't be its answer.
    partial void DropLateWindowsAnswer(long spokenAt){
        if(spokenAt<=windowsAskedAt)windowsOpen=nothingOpen;
        if(spokenAt<=heardOpen?.Asked)heardOpen=null;
        DropPick(spokenAt);
    }
    partial void DropWindowsQuestion(){windowsOpen=nothingOpen;heardOpen=null;DropPick(0);DropWaitingParts();DropOwn(true);DropWindowPick(false);}
    // The question about one of the settings, in OwnSettingsTurn.cs. Its card goes too, unless the answer is being read.
    partial void DropOwn(bool card);
    partial void DropWaitingParts();
    // The numbered question about windows, in WindowPick.cs. Next: a new turn began, and only that turn may answer it.
    partial void DropWindowPick(bool next);
    /// <summary>"Yes, and close Chrome": keeps the second request until the first is through. False when nothing can keep it.</summary>
    bool KeepRest(string first,string more){bool kept=false;KeepForAfter(first,more,ref kept);return kept;}
    partial void KeepForAfter(string first,string more,ref bool kept);
    bool WindowsQuestionOpen=>windowsOpen!=nothingOpen && Now<windowsOpenUntil;
    // The request behind the open question, so "yeah, close it" can be told apart from a new request.
    string windowsRequest="",askedAbout="";
    void Ask(WindowsOpen open,int seconds){DropWindowPick(false);windowsOpen=open;askedAbout=windowsRequest;windowsAskedAt=Now;windowsOpenUntil=Now+seconds*1000;}
    WindowsOpen TakeWindowsTurn()
    {
        var open=Now<windowsOpenUntil?windowsOpen:nothingOpen;
        DownloadTalk.Turn();DropOwn(open.Own==null);windowsOpen=nothingOpen;windowsPrivate=false;DropWindowPick(true);
        return open;
    }
    // "Stop" and "cancel" drop an open question and close the list.
    partial void DropParts();
    void ForgetWindowsTurn(){DropParts();DropWindowsQuestion();windowsFix=null;}

    // "Yeah, close it" after "Close Spotify?" is a yes to that question, never a request to close the window in front.
    string ReplyTo(WindowsOpen open,string cmd)=>
        open.Named is {} n?HeardRequest.Agrees(cmd,n.Question)?"yes":cmd:
        open.Ask is {} plan?HeardRequest.Agrees(cmd,askedAbout,plan.Controls.Length+(plan.Page==null?0:1)==1?plan.Summary:"")?"yes":cmd:
        // Stricter, because one of the files can be named in the reply. The question itself holds other people's words.
        open.Direct is {YesNo:true} direct?DirectYes.Refuses(cmd)?"no":DirectYes.Agrees(cmd,direct.Asked,direct.Button,direct.Sends)?"yes":cmd:
        // "Press “Send”?" is also answered with "press it" and "send it". "Leave it" is a no, also when the button is "Leave".
        open.Each is {Once:true} once?HeardRequest.OnlyDeclines(cmd)?"no":WindowsControl.YesNo(cmd)!=false && HeardRequest.Agrees(cmd,askedAbout,once.Question,once.Name)?"yes":cmd:
        // "Undo it" is a yes too, because that is all that may be left of "yeah, undo it".
        open.Window==undoQuestion.Window?UndoRequest.Reply(cmd):
        open.Attach is {} attach && HeardRequest.Agrees(cmd,attach.Question)?"yes":
        open.Shot is {} shot && HeardRequest.Agrees(cmd,shot.Question)?"yes":
        open.Each is {} each && (HeardRequest.Agrees(cmd,askedAbout) || each.Back!=null && HeardRequest.Keeps(cmd))?"yes":cmd;

    partial void HideAsked(); // The arrow of an answered question, in PressAsk.cs.
    async Task<string?> WindowsTurn(string q,IntPtr target,WindowsOpen open,CancellationToken token)
    {
        // "Yes, and close Chrome" is a yes and a request of its own.
        if(open.Direct is {YesNo:true,Sends:false} && DirectYes.AndThen(q) is {} more){
            var before=DirectTurns.Log.Last;
            string asked=askedAbout;
            string? first=await WindowsTurn("yes",target,open,token);
            if(first==null)return first;
            if(WindowsQuestionOpen)return KeepRest(asked,more)?first:$"{first} I left “{more}” alone for now.";
            if(DirectTurns.Log.Last is {Complete:false} tried && !ReferenceEquals(tried,before))return $"{first} I left “{more}” alone, because that didn’t all work.";
            if(await WindowsTurn(more,target,nothingOpen with{Click=open.Click},token) is {} rest)return first+" "+rest;
            return KeepRest(asked,more)?first:$"{first} I left “{more}” alone for now.";
        }
        string cmd=ReplyTo(open,Actions.CommandText(q));
        // "Okay" only repeats the question. It is still about the same request.
        windowsRequest=open!=nothingOpen && WindowsControl.Unclear(cmd)?askedAbout:q;
        // "That's enough" ends an open question. It is no remark for the AI model.
        if(open!=nothingOpen && StopRequest.Enough(cmd)){windowsFix=null;return "Okay. Nothing was changed.";}
        // "Yes, and send it" attaches it, and the answer says that nothing was sent. "Send it" alone would send the mail without the file.
        if((open.Attach!=null || open.Shot!=null) && AttachRequest.SendsToo(cmd) is bool only){
            bool told=open.Attach?.Request.Send ?? open.Shot!.Request.Send;
            open=open with{Attach=open.Attach is {} a?a with{Request=a.Request with{Send=true}}:null,Shot=open.Shot is {} s?s with{Request=s.Request with{Send=true}}:null};
            if(only && !told){
                if(open.Shot is {} again){ShowShot(again);}
                Ask(open,90);windowsPrivate=true;
                return "It isn’t attached yet. Should I attach it first?";
            }
            cmd="yes";
        }
        long after=Now-windowsAskedAt;bool clicked=false;
        // The one click rule. It runs before any question reads its answer, so a new
        // kind of question is covered without doing anything.
        if(open.Click && ClickFirst(open,cmd) is var (what,button)){
            await Review(q,what,button,token,true);
            open=open with{Click=false};clicked=true;
        }
        if(jobTurn && await JobAnswer(q,open.Job,token) is string about)return about;
        if(open.Ask is {} pending){
            // "Okay" or "sure" may only mean that the question was heard. Ask it again.
            if(WindowsControl.Unclear(cmd)){Ask(open,45);return pending.Warning;}
            if(WindowsControl.YesNo(cmd) is bool agreed){
                if(!agreed)return "Okay. Nothing was changed.";
                await AllowWindowsStep(q,pending.Summary,pending.Button,token);
                return await RunWindowsPlan(pending,open.Window,token);
            }
        }
        if(open.Named is {} named){
            if(WindowsControl.Unclear(cmd)){Ask(open,45);return named.Question;}
            if(WindowsControl.YesNo(cmd) is bool close){
                if(!close)return "Okay. I left it open.";
                return await RunNamedWindow(named,token);
            }
        }
        // Asked once and never again: a yes, or it is left alone.
        if(open.Each is {Once:true} once){
            HideAsked();
            var answer=clicked?WindowsControl.OneReply.Yes:WindowsControl.ReadOnce(cmd,after,open.Click);
            if(answer==WindowsControl.OneReply.Yes)return await once.Run(token);
            if(answer!=WindowsControl.OneReply.Other)return answer==WindowsControl.OneReply.No?"Okay. I left it alone.":"I wasn’t sure, so I left it alone.";
        }
        else if(open.Each is {} each){
            if(WindowsControl.Unclear(cmd)){Ask(open,45);return each.Question;}
            if(WindowsControl.YesNo(cmd) is bool agreed){
                if(!agreed && each.Back is {} back)return back();
                // "No" means the wrong task was guessed. "Not now", "skip it" and "no thanks" mean that nothing should happen.
                if(!agreed)return each.No!=null && WindowsSettings.Words(cmd) is "no" or "nope" or "nah"?await each.No(token):"Okay. I left it alone.";
                return await each.Run(token);
            }
        }
        if(open.CloseWhat && await CloseReply(q,cmd,target,token,open.Click) is string closing)return closing;
        if(await ShotTurn(q,cmd,target,open,token) is string shot)return shot;
        if(await PaperTurn(q,cmd,open.Click,token) is string paper)return paper;
        if(await AttachTurn(q,cmd,target,open,token) is string attached)return attached;
        if(open.Files is {} list && await FileReply(q,cmd,list,token,open.Click) is string reply)return reply;
        // "Open Excel" instead of a file from the list is a request of its own, so the rest of the sentence isn't done.
        if(open.Files!=null)DropParts();
        if(await UndoReply(q,cmd,open,token) is string undone)return undone;
        if(await PapersTurn(q,target,token) is string papers)return papers;
        if(JobPlan.Counts(q) && await PlanTurn(q,target,token,0) is string numbered)return numbered;
        if(await DirectTurn(q,cmd,target,open,token) is string direct)return direct;
        if(await ScrollPlaceTurn(q,target,token) is string place)return place;
        if(await EverydayTurn(q,target,token) is string everyday)return everyday;
        if(FileRequest.Read(q,Desktop.Browser(target),DateTime.Now) is {} wanted){
            // "Find the newest file in Reports, make a copy and call it final": opening it would be less than half of that.
            if(JobPlan.GoesOn(q) && await PlanTurn(q,target,token,0) is string plainly)return plainly;
            return await FilesTurn(q,wanted,token);
        }
        if(open.Pages is {} pages && WindowsSettings.Choose(cmd,pages) is {} chosen){
            await AllowWindowsStep(q,"Open "+chosen.Title+" in Settings?","Open",token);
            windows.OpenPage(chosen.Uri);
            return WindowsSettings.Opening(new(chosen,false,true));
        }
        // Existing routes press the real update button and answer microphone checks.
        if(Intent.MicCheck(q))return null;
        if(Desktop.UpdateCheck(q)){
            if(Desktop.InSettings(target) || WindowsSettings.Words(cmd).StartsWith("click ") || WindowsSettings.Words(cmd).StartsWith("press "))return null;
            await AllowWindowsStep(q,"Open Windows Update in Settings?","Open",token);
            windows.OpenPage("ms-settings:windowsupdate");
            return "Opening Windows Update. Say “check for updates” again there, and I’ll press the button.";
        }
        if(windowsFix is {} fix && Now<windowsFixUntil){
            // Straight after a step, short replies such as "next" or "yes" belong to it.
            // After any other request, only its full name brings the list back, and
            // a step that asks first is asked again.
            bool approves=fix.Asking && WindowsProblems.Read(cmd,true)==WindowsProblems.Answer.Yes;
            if(open.Fix && fix.Reply(cmd) is {} turn)return await RunFixTurn(q,fix,turn,"",token,open.Click && approves);
            if(!open.Fix && WindowsSettings.Words(cmd) is ("next step" or "continue the fix" or "continue fixing" or "next fix"))return await RunFixTurn(q,fix,fix.Resume(),"",token);
        }
        if(WindowsProblems.Match(cmd) is {} problem)return await StartWindowsFix(q,problem,token);
        bool browser=Desktop.Browser(target);
        if(WindowsSettings.Parse(cmd,browser) is {} settings){
            // An installed app with the same name keeps its own route.
            if(!settings.Named && await Task.Run(()=>Apps.AppRequest(cmd),token).WaitAsync(TimeSpan.FromSeconds(3),token)!=null)return null;
            await AllowWindowsStep(q,"Open "+settings.Page.Title+" in Settings?","Open",token);
            if(!await PageSeen(settings.Page.Title,token))return "You’re using the page that is open, so I didn’t open "+settings.Page.Title+".";
            windows.OpenPage(settings.Page.Uri);PageShown();
            return WindowsSettings.Opening(settings);
        }
        if(WindowsSettings.Several(cmd,browser) is {} several){
            // Opening a page changes nothing, so the first one opens and the rest wait for their name.
            if(!System.Text.RegularExpressions.Regex.IsMatch(cmd,@"\bor\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return await ShowPages(q,several,token);
            await AllowWindowsStep(q,"Open "+several[0].Title+" in Settings?","Open",token);
            windows.OpenPage(several[0].Uri);
            Ask(new(null,0,several[1..],false),45);
            return WindowsSettings.Opening(new(several[0],false,true))+" "+string.Join(" and ",several[1..].Select(p=>p.Title))+(several.Length>2?" have their own pages":" has its own page")+". Say “"+several[1].Title+"” to go there.";
        }
        if(WindowsControl.Parse(cmd,Actions.SpokenNumber) is {} control){
            // "Bluetooth on?" asks about the state. "Can you turn it on?" is a request.
            if(control.Action!="read" && WindowsControl.OnlyAsks(q))return null;
            // The YouTube route knows its own player. Use Windows media controls elsewhere.
            // "Make it darker" with a picture open means the picture.
            if(control.Kind=="brightness" && WindowsControl.Bare(cmd) && Desktop.MakesTitles(target))return null;
            if(control.Kind=="media" && control.Scope=="" && control.Action!="replay" && VideoContext(target))return null;
            return await OfferWindowsPlan(q,WindowsPlan.Of([control],null),target,token);
        }
        if(WindowsPlan.Parse(cmd,browser,Actions.SpokenNumber) is not {} plan)return await NamedWindowTurn(q,target,token) ?? await WindowsWordsTurn(q,target,token);
        if(plan.Changes && WindowsControl.OnlyAsks(q))return null;
        return await OfferWindowsPlan(q,plan,target,token);
    }
    // What a click must confirm before this reply may count, or null when the reply does nothing by itself.
    // Files, CloseWhat and Fix know only later whether the reply was an answer, so they pass Click on.
    // A kind of question that is not named here needs a click for everything except a plain no.
    static (string What,string Button)? ClickFirst(WindowsOpen open,string cmd)
    {
        if(open==nothingOpen with{Click=true} || WindowsControl.YesNo(cmd)==false)return null;
        if(open.Direct is {} files)return DirectClick(files,cmd);
        if(open.Attach is {} attach)return AttachRequest.Yes(cmd) || WindowsControl.YesNo(cmd)==true && !WindowsControl.Unclear(cmd)?(attach.Question,"Attach"):null;
        if(open.Shot is {} shot)return ShotRequest.Yes(cmd)?(shot.Question,"Attach"):null;
        if(open.Files!=null || open.CloseWhat || open.Fix || open.Pages!=null || open.Each is {OnlyWords:true})return null;
        (string,string)? known=open.Ask is {} plan?(plan.Summary,plan.Button):open.Named is {} named?(named.Question,"Continue"):open.Each is {} each?(each.Question,"Continue"):open.Window==undoQuestion.Window?("Undo my last job?","Undo"):null;
        if(known==null)return ("Is this your answer? “"+cmd+"”","Continue");
        return WindowsControl.YesNo(cmd)==true && !WindowsControl.Unclear(cmd)?known:null;
    }
    // The model named an entry and WindowsIntent checked it against the person's words.
    // From here it is the same plan, with the same questions, as a fixed phrase.
    async Task<string> WindowsChoice(string accepted,string q,IntPtr target,CancellationToken token,int traceId)
    {
        if(accepted==WindowsIntent.Wait)return WindowsIntent.WaitReply;
        var (plan,problem)=WindowsIntent.Read(accepted);
        if(problem!=null)return await StartWindowsFix(q,problem,token);
        if(plan!.Page==null && plan.Controls is [{Kind:"media",Action:not "read"} song] && VideoContext(target))
            return await Playback(new VideoGoal(song.Action=="play"?"resume":song.Action),q,target,null,token);
        bool site=plan.Page is {} page && Desktop.Browser(target) && WindowsSettings.MayMeanWebsite(page.Page,q);
        string? done=site?null:await OfferWindowsPlan(q,plan,target,token);
        if(done!=null)return done;
        // A website's own page, or a player Windows can't reach: use the visible controls.
        Attach(2);
        return await Operate(q,target,token,traceId);
    }
    async Task<string> StartWindowsFix(string q,WindowsProblems.Problem problem,CancellationToken token)
    {
        State(2,"Checking");
        string facts=await WindowsFacts(problem.Read,token);
        token.ThrowIfCancellationRequested();
        windowsFix=new(problem);
        return await RunFixTurn(q,windowsFix,windowsFix.Start(),facts,token);
    }
    async Task<string?> OfferWindowsPlan(string q,WindowsPlan plan,IntPtr target,CancellationToken token)
    {
        if(plan.Question!=null)return plan.Question;
        if(plan.Warning is string warning && Navigate.IsChecked==true){
            Ask(new(plan,target,null,false),45);
            return warning;
        }
        if(plan.Changes && Navigate.IsChecked!=true)await Review(q,plan.Warning??plan.Summary,plan.Button,token);
        return await RunWindowsPlan(plan,target,token);
    }
    // Null only when a single music request found no player, so another route can try.
    async Task<string?> RunWindowsPlan(WindowsPlan plan,IntPtr target,CancellationToken token)
    {
        bool several=plan.Controls.Length+(plan.Page==null?0:1)>1;
        var results=new List<string>();
        foreach(var control in plan.Controls){
            string? result;
            try{result=await RunWindowsControl(control,target,token);}
            // One failure must not hide what already changed.
            catch(Exception ex) when(several && !token.IsCancellationRequested && ex is not InputTakeoverException){result=control.Summary.TrimEnd('?')+" didn’t work: "+ex.Message;}
            if(result==null && !several)return null;
            results.Add(result??"No music app is offering controls right now.");
        }
        if(plan.Page is {} page){
            await TaskCheckpoint(token);
            RequireReadyToDispatch();
            State(2,"Acting");
            if(plan.Next is {} next)results.Add(await ShowPages("",[page.Page,next],token)+(page.Changes?" I haven’t changed anything. The controls are on those pages.":""));
            else{windows.OpenPage(page.Page.Uri);results.Add(WindowsSettings.Opening(page));}
        }
        return string.Join(" ",results);
    }
    async Task<string> RunFixTurn(string q,WindowsFix fix,FixTurn turn,string facts,CancellationToken token,bool click=false)
    {
        string result="";
        if(turn.Run is {} step){
            // Only three things ever run here: open a listed Settings page, unmute, or restart a radio.
            // Closing apps, deleting files and administrator work always stay with the person.
            if(step.Page!=null){
                await AllowWindowsStep(q,"Open this Settings page?\n\n"+step.Do,"Open",token,click);
                windows.OpenPage(step.Page);
            }
            else if(step.Act!=null){
                await AllowWindowsStep(q,step.Do+" "+step.Warn,"Continue",token,click);
                result=step.Act switch{
                    "unmute"=>Unmute(),
                    "wifi-restart"=>await WindowsWork.RestartRadio(true,token),
                    "bluetooth-restart"=>await WindowsWork.RestartRadio(false,token),
                    _=>throw new InvalidOperationException("Unknown fix.")};
            }
        }
        token.ThrowIfCancellationRequested();
        if(turn.Ended)windowsFix=null;
        else{Ask(new(null,0,null,true),3*60);windowsFixUntil=Now+20*60000;}
        string text=string.Join(" ",new[]{facts,result,turn.Text}.Where(x=>x!=""));
        return text!=""?text+(turn.Run?.Act!=null?" Does it work now?":""):fix.Problem.Done;
    }
    string Unmute()
    {
        if(!windows.Sound().Contains("muted",StringComparison.Ordinal))return "The sound wasn’t muted.";
        windows.Unmute();
        return windows.Sound().Contains("muted",StringComparison.Ordinal)?"The sound is still muted.":"The sound was muted. I turned it back on.";
    }
    async Task<string> WindowsFacts(string[] reads,CancellationToken token)
    {
        var facts=new List<string>();
        foreach(string read in reads){
            try{
                if(read=="memory")windowsPrivate=true;
                facts.Add(read switch{
                    "volume"=>windows.Sound(),
                    "wifi" or "bluetooth"=>await WindowsWork.ReadRadio(read=="wifi",token),
                    "space"=>FreeSpace(),
                    "memory"=>await Task.Run(TopMemory,token),
                    _=>""});
            }
            // A missing reading must not stop the person from getting the steps.
            catch(Exception ex) when(ex is COMException or IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception){}
        }
        return string.Join(" ",facts.Where(x=>x!=""));
    }
    static string FreeSpace()
    {
        var drive=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        const double gb=1024d*1024*1024;
        return $"The Windows drive has {drive.AvailableFreeSpace/gb:F0} GB free of {drive.TotalSize/gb:F0} GB.";
    }
    static string TopMemory()
    {
        var use=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        foreach(var process in Process.GetProcesses())
            using(process)
                try{use[process.ProcessName]=use.GetValueOrDefault(process.ProcessName)+process.WorkingSet64;}
                catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){}
        var top=use.OrderByDescending(x=>x.Value).Take(3).Select(x=>$"{WindowsHardware.Plain(x.Key)} ({x.Value/(1024d*1024*1024):F1} GB)");
        return "Using the most memory: "+string.Join(", ",top)+".";
    }
    // "Skip two songs". A player needs a moment before the next one counts.
    async Task<string?> MediaTimes(WindowsControl control,CancellationToken token)
    {
        string? said=await WindowsWork.Media(control,token);
        for(int i=1;i<control.Amount && control.Action=="next" && said!=null;i++){
            await Task.Delay(700,token);RequireReadyToDispatch();
            said=await WindowsWork.Media(control,token);
        }
        return said;
    }
    async Task<string?> RunWindowsControl(WindowsControl control,IntPtr target,CancellationToken token)
    {
        await TaskCheckpoint(token);
        RequireReadyToDispatch();
        State(2,"Acting");
        if(control.Kind=="media")windowsPrivate=true;
        return control.Kind switch{
            "wifi" or "bluetooth" when control.Action=="restart"=>await WindowsWork.RestartRadio(control.Kind=="wifi",token),
            "media"=>await MediaTimes(control,token),
            "brightness"=>await Task.Run(()=>WindowsWork.Brightness(control,target,token),token),
            _=>control.Action=="read"?await WindowsWork.ReadRadio(control.Kind=="wifi",token)
                :await WindowsWork.SetRadio(control.Kind=="wifi",control.Action=="on",token)};
    }
    // With automatic actions off, every action needs the button, also after a spoken yes.
    async Task AllowWindowsStep(string q,string question,string button,CancellationToken token,bool click=false)
    {
        if(click || Navigate.IsChecked!=true)await Review(q,question,button,token,click);
        await TaskCheckpoint(token);
        RequireReadyToDispatch();
        State(2,"Acting");
    }
}
