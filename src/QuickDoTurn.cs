using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    // Common everyday requests that rules understand whole. Everything else keeps its existing route.
    static readonly ListStore lists=new(Path.Combine(Folder,"lists.bin"));

    async Task<string?> QuickDoTurn(string q,string cmd,IntPtr target,CancellationToken token)
    {
        if(ListAsk.Read(cmd) is {} ask && await ListTurn(q,ask,token) is string said)return said;
        if(QuickPc.Read(cmd) is {} pc)return pc.Trash && await Task.Run(()=>Desktop.OwnTrash(target),token)?null:await PcTurn(q,pc,target,token);
        if(QuickPage.Read(cmd,DateTime.Now) is not {} page)return null;
        // With Outlook open, "check my email" and "open my calendar" mean Outlook. Another route knows it.
        if(page.Name is "Gmail" or "your calendar" && await Task.Run(Desktop.OutlookOpen,token))return null;
        // "Directions to the nearest bank" and "tweet @example ..." hold no private detail. Anything else that may be private
        // keeps its usual route: with automatic actions on, a question here would only end in a refusal.
        bool harmless=QuickPage.Harmless(page.Name,q);
        if(Navigate.IsChecked==true && Sensitive(q) && !harmless)return null;
        return await PageTurn(q,page,token,harmless);
    }
    async Task<string?> ListTurn(string q,ListAsk ask,CancellationToken token)
    {
        // Lists are the person's own. Their words stay out of what later requests are told.
        try{
            if(!await Task.Run(()=>lists.Ours(ask),token))return null;
            windowsPrivate=true;
            Task<string> Run(CancellationToken ct){ct.ThrowIfCancellationRequested();windowsPrivate=true;return Task.Run(()=>lists.Do(ask),ct);}
            string? sure=await Task.Run(()=>lists.Question(ask),token);
            return sure==null?await Run(token):await Everyday(q,sure,sure,ask.Kind==ListAsk.Do.Clear?"Delete":"Start",Run,token);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or CryptographicException or InvalidDataException or System.Text.Json.JsonException){return DiskFull(e)?"Your disk is full, so I couldn’t save that. Your lists are as they were.":"I couldn’t read your lists, so I changed nothing.";}
    }
    async Task<string> PcTurn(string q,QuickPc pc,IntPtr target,CancellationToken token)
    {
        try{
            switch(pc.Kind){
                case "chance":return pc.Roll(PcFacts.Next);
                case "fact":
                    windowsPrivate=true;
                    return pc.Value=="volume"?windows.Sound():await Task.Run(()=>PcFacts.Read(pc.Value,target,token),token).WaitAsync(TimeSpan.FromSeconds(4),token);
                case "half":
                    return await Everyday(q,null,$"Put the window on the {pc.Value} half?","Move",async ct=>{await TaskCheckpoint(ct);RequireReadyToDispatch();return await Task.Run(()=>Desktop.HalfWindow(target,pc.Value=="left",ct),ct);},token);
                // Netflix's test page. It starts by itself and shows one number.
                case "speed":return await PageTurn(q,new("https://fast.com/","fast.com","The speed test is running in your browser."),token);
                case "tool":
                    return await Everyday(q,null,$"Open {pc.Value}?","Open",async ct=>{await TaskCheckpoint(ct);RequireReadyToDispatch();PcFacts.Open(pc.Value);
                        return pc.Low==0?$"Opening {pc.Value}.":pc.Value=="Snipping Tool"?"Opening Snipping Tool. Choose the camera, then New, to record.":"Opening the Recycle Bin. Emptying can’t be undone, so “Empty Recycle Bin” at the top is yours to press.";},token);
            }
            bool? now=PcFacts.Dark();
            if(pc.Value=="read")return now is bool d?d?"Yes, dark mode is on.":"No, Windows uses light mode.":"Windows didn’t tell me which mode is on.";
            bool dark=pc.Value=="dark";
            if(now==dark)return dark?"Dark mode is on already.":"Light mode is on already.";
            return await Everyday(q,null,$"Switch Windows to {pc.Value} mode?","Switch",async ct=>{
                await TaskCheckpoint(ct);RequireReadyToDispatch();
                await Task.Run(()=>PcFacts.SetDark(dark),ct);
                return PcFacts.Dark()==dark?$"Windows is in {pc.Value} mode now.":"Windows didn’t change its mode.";
            },token);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException or Win32Exception or TimeoutException or InvalidOperationException or System.Runtime.InteropServices.COMException or System.Net.NetworkInformation.NetworkInformationException){return pc.Kind=="fact"?"Windows didn’t tell me that.":"Windows didn’t do that.";}
    }
    /// <summary>The model's answer was left out because it can't know a price, a rate or a travel time. Then a search page opens instead, never with a question.</summary>
    async Task<string> OrLookUp(string q,string answer,CancellationToken token)
    {
        if(check || !AnswerPage.Missing(q,answer,brain.Replaced) || Navigate.IsChecked!=true || Sensitive(q) || AnswerPage.For(q,askedOverSound) is not {} page)return answer;
        token.ThrowIfCancellationRequested();
        return await PageTurn(q,page,token);
    }
    async Task<string> PageTurn(string q,QuickPage page,CancellationToken token,bool harmless=false)
    {
        if(Navigate.IsChecked!=true || Sensitive(q) && !harmless)await Review(q,$"Open {page.Name}?","Open",token);
        await TaskCheckpoint(token);RequireReadyToDispatch();
        State(2,"Opening "+page.Name);
        Desktop.OpenPage(page.Url);
        return page.Say;
    }
}

public static partial class Desktop
{
    /// <summary>A browser or a mail program is in front, so "the trash" is the one of the page or of the mail. When nobody can tell, it counts as one.</summary>
    internal static bool OwnTrash(IntPtr h)
    {
        if(h==0)return false;
        try{return GetWindowThreadProcessId(h,out uint pid)==0 || TrashOf(ProcessName(pid));}catch(Exception e) when(e is ArgumentException or InvalidOperationException or Win32Exception){return true;}
    }
    internal static bool TrashOf(string program)=>program.ToLowerInvariant() is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "opera_gx" or "vivaldi" or "arc" or "zen" or "librewolf" or "waterfox" or "duckduckgo" or "chromium" or "iexplore" or
        "outlook" or "olk" or "hxoutlook" or "hxmail" or "thunderbird" or "betterbird" or "mailbird" or "emclient" or "postbox" or "spark" or "proton mail" or "googledrivefs";
    internal static bool OutlookOpen()=>Windows().Any(h=>Name(h).EndsWith("Outlook",StringComparison.OrdinalIgnoreCase));
    internal static void OpenPage(string url)
    {
        if(!QuickPage.Allowed(url))throw new InvalidOperationException("That is not a known page.");
        using var p=Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    }
}
