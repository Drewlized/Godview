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
    // One open question at a time. Run takes it at the start of every turn, whatever
    // that turn says, so a later "yes" to something else can never approve it.
    sealed record WindowsOpen(WindowsControl? Ask,bool Fix);
    WindowsControl? windowsAsk;
    WindowsFix? windowsFix;
    bool windowsFixOpen;
    long windowsOpenUntil,windowsFixUntil;
    bool WindowsWaiting=>Now<windowsOpenUntil && (windowsAsk!=null || windowsFixOpen);
    partial void TakeBackWindowsTurn()=>ForgetWindowsTurn();
    partial void AnswerWindowsTurn(string words,ref string prior)
    {
        if(WindowsWaiting && WindowsControl.YesNo(words)==false)prior="";
    }
    WindowsOpen TakeWindowsTurn()
    {
        var open=Now<windowsOpenUntil?new WindowsOpen(windowsAsk,windowsFixOpen):new(null,false);
        windowsAsk=null;windowsFixOpen=false;
        return open;
    }
    // "Stop" and "cancel" drop an open question and close the list.
    void ForgetWindowsTurn(){windowsAsk=null;windowsFix=null;windowsFixOpen=false;}

    async Task<string?> WindowsTurn(string q,IntPtr target,WindowsOpen open,CancellationToken token)
    {
        if(open.Ask is {} pending && WindowsControl.YesNo(Actions.CommandText(q)) is bool agreed)
            return agreed?await RunWindowsControl(pending,target,token):"Okay. Nothing was changed.";
        // Existing routes press the real update button and answer microphone checks.
        if(Desktop.UpdateCheck(q) || Intent.MicCheck(q))return null;
        string cmd=Actions.CommandText(q);
        if(windowsFix is {} fix && Now<windowsFixUntil){
            // Straight after a step, short replies such as "next" or "yes" belong to it.
            // After any other request, only its full name brings the list back, and
            // a step that asks first is asked again.
            if(open.Fix && fix.Reply(cmd) is {} turn)return await RunFixTurn(q,fix,turn,"",target,token);
            if(!open.Fix && WindowsSettings.Words(cmd) is ("next step" or "continue the fix" or "continue fixing" or "next fix"))return await RunFixTurn(q,fix,fix.Resume(),"",target,token);
        }
        if(WindowsProblems.Match(cmd) is {} problem){
            State(2,"Checking");
            string facts=await WindowsFacts(problem.Read,token);
            token.ThrowIfCancellationRequested();
            windowsFix=new(problem);
            return await RunFixTurn(q,windowsFix,windowsFix.Start(),facts,target,token);
        }
        if(WindowsSettings.Parse(cmd,Desktop.Browser(target)) is {} settings){
            await AllowWindowsStep(q,"Open "+settings.Page.Title+" in Settings?","Open",token);
            OpenSettingsPage(settings.Page.Uri);
            return WindowsSettings.Opening(settings);
        }
        if(WindowsControl.Parse(cmd,Actions.SpokenNumber) is {} control){
            // The YouTube route knows its own player. Use Windows media controls elsewhere.
            if(control.Kind=="media" && control.Scope=="" && VideoContext(target))return null;
            if(control.Warning is string warning && Navigate.IsChecked==true){
                windowsAsk=control;windowsOpenUntil=Now+45000;
                return warning;
            }
            if(control.Action!="read" && Navigate.IsChecked!=true)await Review(q,control.Warning??control.Summary,control.Button,token);
            return await RunWindowsControl(control,target,token);
        }
        return null;
    }
    async Task<string> RunFixTurn(string q,WindowsFix fix,FixTurn turn,string facts,IntPtr target,CancellationToken token)
    {
        string result="";
        if(turn.Run is {} step){
            // Only three things ever run here: open a listed Settings page, unmute, or restart a radio.
            // Closing apps, deleting files and administrator work always stay with the person.
            if(step.Page!=null){
                await AllowWindowsStep(q,"Open this Settings page?\n\n"+step.Do,"Open",token,step.AsksFirst);
                OpenSettingsPage(step.Page);
            }
            else if(step.Act!=null){
                await AllowWindowsStep(q,"Turn the sound back on if it is muted?","Continue",token,step.AsksFirst);
                result=step.Act switch{
                    "unmute"=>Unmute(),
                    "wifi-restart"=>await WindowsDevices.RestartRadio(true,token),
                    "bluetooth-restart"=>await WindowsDevices.RestartRadio(false,token),
                    _=>throw new InvalidOperationException("Unknown fix.")};
            }
        }
        if(turn.Ended)windowsFix=null;
        else{windowsFixOpen=true;windowsOpenUntil=Now+3*60000;windowsFixUntil=Now+20*60000;}
        string text=string.Join(" ",new[]{facts,result,turn.Text}.Where(x=>x!=""));
        return text!=""?text+(turn.Run?.AsksFirst==true && turn.Run.Act!=null?" Does it work now?":""):fix.Problem.Done;
    }
    static string Unmute()
    {
        if(!Actions.Volume.Read().Text.Contains("muted",StringComparison.Ordinal))return "";
        Actions.Volume.Apply("unmute",0);
        return Actions.Volume.Read().Text.Contains("muted",StringComparison.Ordinal)?"The sound is still muted.":"The sound was muted. I turned it back on.";
    }
    static async Task<string> WindowsFacts(string[] reads,CancellationToken token)
    {
        var facts=new List<string>();
        foreach(string read in reads){
            try{
                facts.Add(read switch{
                    "volume"=>Actions.Volume.Read().Text,
                    "wifi" or "bluetooth"=>await WindowsDevices.ReadRadio(read=="wifi",token),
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
        var top=use.OrderByDescending(x=>x.Value).Take(3).Select(x=>$"{WindowsDevices.Plain(x.Key)} ({x.Value/(1024d*1024*1024):F1} GB)");
        return "Using the most memory: "+string.Join(", ",top)+".";
    }
    async Task<string?> RunWindowsControl(WindowsControl control,IntPtr target,CancellationToken token)
    {
        await TaskCheckpoint(token);
        RequireReadyToDispatch();
        State(2,"Acting");
        return control.Kind switch{
            "media"=>await WindowsDevices.Media(control,token),
            "brightness"=>await Task.Run(()=>WindowsDevices.Brightness(control,target,token),token),
            _=>control.Action=="read"?await WindowsDevices.ReadRadio(control.Kind=="wifi",token)
                :await WindowsDevices.SetRadio(control.Kind=="wifi",control.Action=="on",token)};
    }
    // With automatic actions off, an action needs the button unless the person just agreed to it.
    async Task AllowWindowsStep(string q,string question,string button,CancellationToken token,bool agreed=false)
    {
        if(!agreed && Navigate.IsChecked!=true)await Review(q,question,button,token);
        await TaskCheckpoint(token);
        RequireReadyToDispatch();
        State(2,"Acting");
    }
    static void OpenSettingsPage(string uri)
    {
        // Only addresses from the built-in list reach the shell.
        if(!Array.Exists(WindowsSettings.Pages.Value,p=>p.Uri==uri))throw new InvalidOperationException("That is not a known Settings page.");
        using var process=Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
    }
}
