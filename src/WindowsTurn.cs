using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Everyday Windows requests. Popup.Run asks once per turn; null means "not mine, carry on".</summary>
public partial class Popup
{
    // One open question at a time. Run takes it at the start of every turn, whatever
    // that turn says, so a later "yes" to something else can never approve it.
    sealed record WindowsOpen(WindowsControl? Ask);
    WindowsControl? windowsAsk;
    long windowsOpenUntil;
    bool WindowsWaiting=>Now<windowsOpenUntil && windowsAsk!=null;
    partial void TakeBackWindowsTurn()=>ForgetWindowsTurn();
    partial void AnswerWindowsTurn(string words,ref string prior)
    {
        if(WindowsWaiting && WindowsControl.YesNo(words)==false)prior="";
    }
    WindowsOpen TakeWindowsTurn()
    {
        var open=Now<windowsOpenUntil?new WindowsOpen(windowsAsk):new(null);
        windowsAsk=null;
        return open;
    }
    // "Stop" and "cancel" drop an open question.
    void ForgetWindowsTurn(){windowsAsk=null;}

    async Task<string?> WindowsTurn(string q,IntPtr target,WindowsOpen open,CancellationToken token)
    {
        if(open.Ask is {} pending && WindowsControl.YesNo(Actions.CommandText(q)) is bool agreed)
            return agreed?await RunWindowsControl(pending,target,token):"Okay. Nothing was changed.";
        // Existing routes press the real update button and answer microphone checks.
        if(Desktop.UpdateCheck(q) || Intent.MicCheck(q))return null;
        string cmd=Actions.CommandText(q);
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
