using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Microsoft.Win32.SafeHandles;

namespace DrewOrbit;

// What may be watched. Signing in, paying, passwords, private windows and protected apps never are.
internal static class WatchPages{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal static string Plain(string? text)=>Regex.Replace(text??"",@"[^\p{L}\p{M}\p{N}]+"," ").Trim().ToLowerInvariant();
    static readonly Regex PrivateHost=new(@"(?:^|\.)(?:bitwarden|1password|lastpass|dashlane|keepersecurity|nordpass|roboform|passbolt|enpass|zoho-?vault|digid|itsme|"+
        @"chase|wellsfargo|citi|citibank|capitalone|usbank|americanexpress|schwab|fidelity|vanguard|robinhood|coinbase|binance|kraken|revolut|n26|wise|monzo|starling|barclays|hsbc|lloyds|natwest|halifax|santander|bbva|caixabank|sparkasse|comdirect|"+
        @"ing|rabo|abnamro|snsbank|triodos|bunq|knab|venmo|paypal|klarna|adyen|mollie|ideal)\.[a-z.]+$|(?:^|[.-])(?:pass|passwords|vault|wallet|pay|bankieren)\.|bank(?:ing|ieren)?\.[a-z.]+$|^(?:my)?bank\w*\.|^cash\.app$",Options);
    static readonly Regex PrivatePath=new(@"(?i)/(?:gp/(?:buy|css)|ap|buy|kassa|afrekenen|kasse|caisse|pagamento|place-?order|inloggen|aanmelden|anmelden|connexion|iniciar-?sesion|session|sessions/new|passwords?|passkeys?|vault|(?:settings|account)/(?:tokens|security|password|billing|payments?|keys|recover\w*)|(?:[^/]+/)*(?:pay|betalen|bezahlen|pagar|payer|register|logon|logon\.\w+|einloggen))(?:$|[/._?-])");
    // A browser's own pages: only the ones about passwords and payment, and every page of an add-on.
    static bool PrivateInside(string? url)=>Regex.IsMatch(url??"",@"(?i)^(?:[a-z]+-extension:|(?:chrome|edge|brave|opera|vivaldi|about|firefox):.*(?:password|passkey|autofill|payment|address|login|wallet|credential))");
    internal static bool PrivatePage(string? url)=>PrivateInside(url) || Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" &&
        (PrivateHost.IsMatch(uri.Host) || PrivatePath.IsMatch(uri.AbsolutePath)) || PrivateWords(url);
    static bool PrivateWords(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" &&
        Regex.IsMatch(uri.Host+uri.AbsolutePath,@"(?i)^(?:accounts?|login|signin|auth|sso|id|idp|pay|payments?|checkout|secure\d*|banking|online-?banking)\.|(?:^|[/._-])(?:log-?in|sign-?in|sign-?up|signon|auth(?:enticate|orize)?|oauth2?|sso|2fa|mfa|otp|password|checkout|payments?|billing|wallet)(?:$|[/._-])|\bpaypal\.|\bstripe\.com|\bklarna\.");
}

public static partial class Desktop{
    // Start, search and the taskbar only lead to an app. The app that follows is what counts.
    static bool WatchShell(string process)=>process is "searchhost" or "searchapp" or "startmenuexperiencehost" or "shellexperiencehost" or "textinputhost" or "lockapp";
    // Several store apps share one process, so their window title tells them apart.
    internal static (string App,string Name)? WatchApp(IntPtr h){
        if(!Candidate(h))return null;
        GetWindowThreadProcessId(h,out uint pid);
        try{
            string process=ProcessName(pid);
            if(WatchShell(process))return null;
            if(process=="applicationframehost"){
                string title=Regex.Split(Name(h),@" [-–—] ")[^1].Trim();
                return title.Length is 0 or >40?null:("store:"+title.ToLowerInvariant(),title);
            }
            return (process,process=="explorer"?"File Explorer":Program(pid));
        }catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return null;}
    }
    // Terminals, password managers, system prompts and administrator apps are refused here
    // for the same reasons as everywhere else.
    internal static bool WatchAllowed(IntPtr h){try{Check(h);return true;}catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return false;}}
    // Null is not a browser. No clear answer counts as private.
    internal static bool? WatchPrivateWindow(IntPtr h,CancellationToken token){
        GetWindowThreadProcessId(h,out uint pid);
        var kind=new StringBuilder(200);GetClassName(h,kind,kind.Capacity);
        string process;
        try{process=ProcessName(pid);}catch(Exception e) when(e is ArgumentException or InvalidOperationException){return true;}
        if(!PrivateWindow.Applies(process,kind.ToString()))return null;
        return PrivateCheck(h,process,kind.ToString(),Name(h),token).GetAwaiter().GetResult()!=PrivateWindow.Answer.Normal;
    }
    // The whole address, only to decide whether it may be watched. "" when there is none.
    internal static string WatchPageAddress(IntPtr h){
        try{return Browser(h)?Val(WebPage(h)):"";}
        catch(Exception e) when(e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException or TimeoutException){return "";}
    }
    internal static bool WatchGone(Exception e)=>e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException or System.ComponentModel.Win32Exception;
    // The File Explorer window that shows this folder, or 0. Asked on a thread of the kind that File Explorer needs.
    internal static IntPtr WatchFolderWindow(string folder){
        IntPtr found=0;
        var asker=new Thread(()=>{
            try{
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;
                foreach(dynamic? window in shell.Windows()){
                    try{
                        if(window==null)continue;
                        var h=(IntPtr)Convert.ToInt64(window.HWND);
                        if(AutomationClass(h)=="CabinetWClass" && string.Equals(((string)window.Document.Folder.Self.Path).TrimEnd('\\'),folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)){found=h;return;}
                    }catch(Exception e) when(e is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or UnauthorizedAccessException or ArgumentException or NotImplementedException){} // It closed, or it is no folder.
                }
            }catch(Exception){} // A window that is still being made can't answer yet.
        }){IsBackground=true,Name="Watched folder"};
        asker.SetApartmentState(ApartmentState.STA);asker.Start();
        return asker.Join(2000)?found:0;
    }
}

// The number that Windows gives a file. It stays the same when the file gets another name, so a finished download is recognised.
internal sealed class FileNumbers{
    // The three times are pairs of 4 bytes, so nothing is left empty before them.
    [StructLayout(LayoutKind.Sequential,Pack=4)] struct Info{public uint Attributes;public long Created,Used,Written;public uint Volume,SizeHigh,SizeLow,Links,High,Low;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint how,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetFileInformationByHandle(SafeFileHandle file,out Info info);
    [StructLayout(LayoutKind.Sequential)] struct Wanted{public uint Size,Kind;public long Id,More;}
    [DllImport("kernel32.dll",SetLastError=true)] static extern SafeFileHandle OpenFileById(SafeFileHandle volume,ref Wanted id,uint access,uint share,IntPtr security,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint GetFinalPathNameByHandleW(SafeFileHandle file,StringBuilder path,uint size,uint flags);
    // Opened for a moment only, and for nothing but its number or place.
    static SafeFileHandle Open(string path)=>CreateFileW(path,0x80,7,0,3,0x02000000,0);
    public string? Id(string path){
        if(!PcFiles.Local(path))return null;
        using var h=Open(path);
        return !h.IsInvalid && GetFileInformationByHandle(h,out var i)?Path.GetPathRoot(path)+"|"+(((ulong)i.High<<32)|i.Low):null;
    }
    public string? Where(string id){
        int at=id.IndexOf('|');
        using var root=Open(id[..at]);
        if(root.IsInvalid)return null;
        var wanted=new Wanted{Size=(uint)Marshal.SizeOf<Wanted>(),Id=(long)ulong.Parse(id[(at+1)..])};
        using var h=OpenFileById(root,ref wanted,0x80,7,0,0x02000000);
        if(h.IsInvalid)return null;
        var b=new StringBuilder(1024);
        uint n=GetFinalPathNameByHandleW(h,b,1024,0);
        if(n is 0 or >=1024)return null;
        string path=b.ToString();
        return path.StartsWith(@"\\?\",StringComparison.Ordinal)?path[4..]:path;
    }
}
