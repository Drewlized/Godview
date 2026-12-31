using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>"Close this" for any app, and the unclear "shut it down". Nothing here can shut down or restart Windows.</summary>
internal static class CloseRequest
{
    internal const string What="What should I close? Say its name, such as “Word”, or “this window”. I never shut down Windows.";
    internal const string Power="I don’t shut down or restart Windows, sign out, or put the PC to sleep. Use Start, then Power.";
    static string Ask(string text)=>Regex.Replace(WindowsSettings.RequestWords(text),"^(?:(?:can|could|would|will) you|go ahead and|ok|okay|now|orbit|godview) (?:please |just )?","");
    internal static bool Unclear(string text)=>text.Length<60 && Regex.IsMatch(Ask(text),"^(?:shut|power) (?:it|this|that|this thing|everything) (?:all )?down$|^shut down(?: (?:it|this|that))?$|^shut (?:it|this|that) off$|^power (?:it|this|that) (?:down|off)$");
    internal static bool WantsPower(string text)
    {
        const string pc="(?:the |my |this )?(?:windows|pc|computer|laptop|machine|system)";
        return text.Length<80 && Regex.IsMatch(Ask(text),$"^(?:shut ?down|power (?:off|down)|turn off|switch off|restart|reboot|hibernate|log ?(?:out|off)(?: of)?|sign out(?: of)?) {pc}$|^(?:shut|turn|switch|power) {pc} (?:down|off)$|^(?:reboot|hibernate)$|^(?:put|send) {pc} to sleep$|^(?:sleep|suspend) {pc}$|^make {pc} (?:go to )?sleep$");
    }
    // Windows this app already closes on request, without asking.
    internal static bool Known(string process)=>process is "explorer" or "notepad" or "mspaint" or "calculatorapp" or "calculator" or "microsoft.photos" or "spotify" or "steam" or "vlc" or
        "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi" or "systemsettings";
    // Apps that lose nothing, or ask about unsaved work themselves. Not here: tabs, calls, uploads, recordings and running jobs.
    internal static bool Safe(string process)=>process is "winword" or "excel" or "powerpnt" or "notepad" or "notepad++" or "mspaint" or
        "calculatorapp" or "calculator" or "microsoft.photos" or "spotify" or "systemsettings";
    /// <summary>Two unclear yeses while a video plays may close it. A recording, a call, a game or a running job may not.</summary>
    internal static bool LosesNothing(string process)=>Safe(process) || Known(process);
    /// <summary>The name given in answer to "what should I close?".</summary>
    internal static string? Answer(string text)
    {
        string q=Regex.Replace(Ask(text),"^(?:close|shut|quit|exit|i mean|i meant|just) (?:down )?","");
        q=Regex.Replace(q," (?:down|please)$","");
        return q.Length is >1 and <40 && q.Split(' ').Length<=4?q:null;
    }
}
public static partial class Desktop
{
    /// <summary>The window in front, when it is an app that asks before closing.</summary>
    internal static FoundWindow? FrontToClose(nint h)
    {
        if(h==0 || !Candidate(h))return null;
        uint pid=CheckToClose(h);string process=ProcessName(pid);
        return CloseRequest.Known(process) || IsSettings(process,Name(h))?null:new(h,pid,AutomationClass(h),AppLabel(process,Name(h),pid),1,false);
    }
}
public partial class Popup
{
    async Task<string?> CloseTurn(string q,IntPtr target,CancellationToken token)
    {
        if(CloseRequest.WantsPower(q))return CloseRequest.Power;
        if(CloseRequest.Unclear(q)){Ask(new(null,0,null,false,CloseWhat:true),45);return CloseRequest.What;}
        if(Intent.IsDiscussion(q) || Desktop.CloseGoal(Actions.CommandText(q).ToLowerInvariant()) is not ("it" or "this" or "that" or "window" or "app"))return null;
        if(await Task.Run(()=>Desktop.FrontToClose(target),token).WaitAsync(TimeSpan.FromSeconds(4),token) is not {} window)return null;
        string program=Desktop.ReadWindow(window.Handle)?.Program??"";
        if(AgreedTo(q,program))return await RunNamedWindow(new(new("close",window.Name,Sure:true),window,""),token);
        var ask=new NamedAsk(new("close",window.Name),window,Desktop.CloseQuestion(window.Name,1,false)){Program=program};
        if(Navigate.IsChecked!=true)await Review(q,ask.Question,"Continue",token);
        else{Ask(new(null,0,null,false,ask),45);return ask.Question;}
        return await RunNamedWindow(ask,token);
    }
    // The reply to "what should I close?" names one app or this window. Anything else is a new request.
    async Task<string?> CloseReply(string q,string cmd,IntPtr target,CancellationToken token,bool click)
    {
        if(WindowsControl.YesNo(cmd)==false)return "Okay. I closed nothing.";
        if(WindowsControl.Unclear(cmd) || WindowsControl.YesNo(cmd)==true){Ask(new(null,0,null,false,CloseWhat:true),45);return CloseRequest.What;}
        if(CloseRequest.Answer(q) is not {} name)return null;
        if(name is "this" or "this window" or "the window" or "this app" or "the app"){
            if(click)await Review(q,"Close this window?","Close",token,true);
            if(await CloseTurn("close this window",target,token) is string asked)return asked;
            await TaskCheckpoint(token);State(2,"Acting");
            return await Task.Run(()=>Desktop.CloseRequested(target,"window",token),token);
        }
        return await NamedWindowTurn("close "+name,target,token,click);
    }
}
