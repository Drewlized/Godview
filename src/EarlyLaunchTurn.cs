using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    (string App,string Said,IntPtr Before,long At)? early;
    void ConsiderEarly(string words,CancellationToken token)
    {
        // A sentence that ended without a request, such as an echo, must not block the next one.
        if(early is {} old && Now-old.At>20000)early=null;
        if(early!=null || !EarlyAllowed(words))return;
        if(StartEarly(words,false,token) || !Regex.IsMatch(words,@"(?i)\b(?:open|launch|start|bring up|pull up)\b"))return;
        int id=phrase;
        _=Later();
        async Task Later()
        {
            try{await Task.Delay(EarlyLaunch.Settle,token);}catch(OperationCanceledException){return;}
            if(id==phrase && heard==words && early==null && EarlyAllowed(words))StartEarly(words,true,token);
        }
    }
    // Both immediate and delayed guesses need quiet. Recheck on the worker
    // because playback can start while the launch is waiting to run.
    bool EarlyQuiet()=>!voice.RecentOutput && !PlaybackWindow() && !OtherSound.Unsettled && !OtherSound.Uncertain && !OtherSound.Within(2000);
    bool EarlyAllowed(string words)=>Live && !check && !fieldMode && !standby && mode==1 && session==null && consent==null && pendingChoice==null &&
        pausedTask==null && possibleStop==null && numberBoard==null && attach==0 && Navigate.IsChecked==true && !SpeakerFilter.Enabled && !IsEcho(words) && EarlyQuiet();
    bool StartEarly(string words,bool settled,CancellationToken token)
    {
        if(token.IsCancellationRequested || !Apps.CatalogReady || EarlyLaunch.App(words,settled,Apps.EarlyName,Apps.LongerName) is not {} found)return false;
        string app=found.App;
        early=(app,found.Said,Desktop.Target(previous),Now);
        Flow(phrase,"app opened early");
        Caption("Opening "+app);
        _=Task.Run(()=>{if(!token.IsCancellationRequested && EarlyQuiet())Apps.OpenEarly(app);});
        return true;
    }
    // Called once with the finished request, or null when it was withdrawn or stopped.
    partial void SettleEarly(string? finished)
    {
        if(early is not {} started)return;
        early=null;
        if(finished!=null && EarlyLaunch.Kept(finished,started.App,started.Said))return;
        Apps.ForgetEarly();
        // Give the earlier window back, so the new request acts where the person was working.
        if(started.Before!=IntPtr.Zero && Desktop.ReturnTo(started.Before))previous=started.Before;
        Flow(phrase,"early app left open");
        Caption("I had already opened "+started.App+". I left it open.");
    }
}

public static partial class Desktop
{
    // Best effort. Windows may refuse, and then the new request asks which window to use.
    internal static bool ReturnTo(IntPtr h)
    {
        try{
            if(!Viewable(h))return false;
            SetForegroundWindow(h);
            return System.Threading.SpinWait.SpinUntil(()=>GetForegroundWindow()==h,300);
        }catch(InvalidOperationException){return false;}
    }
}
