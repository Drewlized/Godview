using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Everyday Windows requests. Popup.Run asks once per turn; null means "not mine, carry on".</summary>
public partial class Popup
{
    async Task<string?> WindowsTurn(string q,IntPtr target,CancellationToken token)
    {
        // Existing routes press the real update button and answer microphone checks.
        if(Desktop.UpdateCheck(q) || Intent.MicCheck(q))return null;
        string cmd=Actions.CommandText(q);
        if(WindowsSettings.Parse(cmd,Desktop.Browser(target)) is {} settings){
            await AllowWindowsStep(q,"Open "+settings.Page.Title+" in Settings?","Open",token);
            OpenSettingsPage(settings.Page.Uri);
            return WindowsSettings.Opening(settings);
        }
        return null;
    }
    // With automatic actions off, every action still needs the button.
    async Task AllowWindowsStep(string q,string question,string button,CancellationToken token)
    {
        if(Navigate.IsChecked!=true)await Review(q,question,button,token);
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
