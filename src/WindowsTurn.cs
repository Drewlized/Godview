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
    sealed record WindowsOpen(WindowsControl? Ask,IntPtr Window,WindowsSettings.Page[]? Pages,bool Fix);
    static readonly WindowsOpen nothingOpen=new(null,0,null,false);
    WindowsOpen windowsOpen=nothingOpen;
    long windowsAskedAt,windowsOpenUntil,windowsFixUntil;
    WindowsFix? windowsFix;
    // Titles and process names are data from other programs. Keep them out of the next model request.
    bool windowsPrivate;
    partial void AnswerWindowsTurn(string words,ref string prior)
    {
        if(windowsOpen!=nothingOpen && Now<windowsOpenUntil && WindowsControl.YesNo(words)==false)prior="";
        // "No, the other one" answers the question about the best guess.
        if(PickOpen && (BestChoice.Answer(words)!=BestChoice.Reply.None || BestChoice.Named(words,pick!.Order,pick.Things)!=null))prior="";
    }
    // A reply spoken before the question was asked can't be its answer.
    partial void DropLateWindowsAnswer(long spokenAt){
        if(spokenAt<=windowsAskedAt)windowsOpen=nothingOpen;
        if(spokenAt<=heardOpen?.Asked)heardOpen=null;
        if(spokenAt<=pick?.Asked)pick=null;
    }
    partial void DropWindowsQuestion(){windowsOpen=nothingOpen;heardOpen=null;pick=null;}
    void Ask(WindowsOpen open,int seconds){windowsOpen=open;windowsAskedAt=Now;windowsOpenUntil=Now+seconds*1000;}
    WindowsOpen TakeWindowsTurn()
    {
        var open=Now<windowsOpenUntil?windowsOpen:nothingOpen;
        windowsOpen=nothingOpen;windowsPrivate=false;
        return open;
    }
    // "Stop" and "cancel" drop an open question and close the list.
    void ForgetWindowsTurn(){DropWindowsQuestion();windowsFix=null;}

    async Task<string?> WindowsTurn(string q,IntPtr target,WindowsOpen open,CancellationToken token)
    {
        string cmd=Actions.CommandText(q);
        if(open.Ask is {} pending){
            if(WindowsControl.YesNo(cmd) is bool agreed){
                if(!agreed)return "Okay. Nothing was changed.";
                await AllowWindowsStep(q,pending.Summary,pending.Button,token);
                return await RunWindowsControl(pending,open.Window,token);
            }
            // "Okay" can only mean that the question was heard. Ask it again.
            if(WindowsControl.Heard(cmd)){Ask(open,45);return pending.Warning;}
        }
        if(open.Pages is {} pages && WindowsSettings.Choose(cmd,pages) is {} chosen){
            await AllowWindowsStep(q,"Open "+chosen.Title+" in Settings?","Open",token);
            windows.OpenPage(chosen.Uri);
            return WindowsSettings.Opening(new(chosen,false,true));
        }
        // Existing routes press the real update button and answer microphone checks.
        if(Desktop.UpdateCheck(q) || Intent.MicCheck(q))return null;
        if(windowsFix is {} fix && Now<windowsFixUntil){
            // Straight after a step, short replies such as "next" or "yes" belong to it.
            // After any other request, only its full name brings the list back, and
            // a step that asks first is asked again.
            if(open.Fix && fix.Reply(cmd) is {} turn)return await RunFixTurn(q,fix,turn,"",token);
            if(!open.Fix && WindowsSettings.Words(cmd) is ("next step" or "continue the fix" or "continue fixing" or "next fix"))return await RunFixTurn(q,fix,fix.Resume(),"",token);
        }
        if(WindowsProblems.Match(cmd) is {} problem){
            State(2,"Checking");
            string facts=await WindowsFacts(problem.Read,token);
            token.ThrowIfCancellationRequested();
            windowsFix=new(problem);
            return await RunFixTurn(q,windowsFix,windowsFix.Start(),facts,token);
        }
        bool browser=Desktop.Browser(target);
        if(WindowsSettings.Parse(cmd,browser) is {} settings){
            // An installed app with the same name keeps its own route.
            if(!settings.Named && await Task.Run(()=>Apps.AppRequest(cmd),token).WaitAsync(TimeSpan.FromSeconds(3),token)!=null)return null;
            await AllowWindowsStep(q,"Open "+settings.Page.Title+" in Settings?","Open",token);
            windows.OpenPage(settings.Page.Uri);
            return WindowsSettings.Opening(settings);
        }
        if(WindowsSettings.Several(cmd,browser) is {} several){
            // Opening a page changes nothing, so the first one opens and the rest wait for their name.
            await AllowWindowsStep(q,"Open "+several[0].Title+" in Settings?","Open",token);
            windows.OpenPage(several[0].Uri);
            Ask(new(null,0,several[1..],false),45);
            return WindowsSettings.Opening(new(several[0],false,true))+" "+string.Join(" and ",several[1..].Select(p=>p.Title))+(several.Length>2?" have their own pages":" has its own page")+". Say “"+several[1].Title+"” to go there.";
        }
        if(WindowsControl.Parse(cmd,Actions.SpokenNumber) is {} control){
            // "Bluetooth on?" asks about the state. "Can you turn it on?" is a request.
            if(control.Action!="read" && WindowsControl.OnlyAsks(q))return null;
            // The YouTube route knows its own player. Use Windows media controls elsewhere.
            if(control.Kind=="media" && control.Scope=="" && VideoContext(target))return null;
            if(control.Warning is string warning && Navigate.IsChecked==true){
                Ask(new(control,target,null,false),45);
                return warning;
            }
            if(control.Action!="read" && Navigate.IsChecked!=true)await Review(q,control.Warning??control.Summary,control.Button,token);
            return await RunWindowsControl(control,target,token);
        }
        return null;
    }
    async Task<string> RunFixTurn(string q,WindowsFix fix,FixTurn turn,string facts,CancellationToken token)
    {
        string result="";
        if(turn.Run is {} step){
            // Only three things ever run here: open a listed Settings page, unmute, or restart a radio.
            // Closing apps, deleting files and administrator work always stay with the person.
            if(step.Page!=null){
                await AllowWindowsStep(q,"Open this Settings page?\n\n"+step.Do,"Open",token);
                windows.OpenPage(step.Page);
            }
            else if(step.Act!=null){
                await AllowWindowsStep(q,step.Do+" "+step.Warn,"Continue",token);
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
    async Task<string?> RunWindowsControl(WindowsControl control,IntPtr target,CancellationToken token)
    {
        await TaskCheckpoint(token);
        RequireReadyToDispatch();
        State(2,"Acting");
        if(control.Kind=="media")windowsPrivate=true;
        return control.Kind switch{
            "media"=>await WindowsWork.Media(control,token),
            "brightness"=>await Task.Run(()=>WindowsWork.Brightness(control,target,token),token),
            _=>control.Action=="read"?await WindowsWork.ReadRadio(control.Kind=="wifi",token)
                :await WindowsWork.SetRadio(control.Kind=="wifi",control.Action=="on",token)};
    }
    // With automatic actions off, every action needs the button, also after a spoken yes.
    async Task AllowWindowsStep(string q,string question,string button,CancellationToken token)
    {
        if(Navigate.IsChecked!=true)await Review(q,question,button,token);
        await TaskCheckpoint(token);
        RequireReadyToDispatch();
        State(2,"Acting");
    }
}
