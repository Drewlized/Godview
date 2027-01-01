using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop{
    // Discovery runs on a worker. InstalledIcon requires exactly one installed
    // entry; user-installed programs also need a code-defined app identity.
    static string? FocusLaunchName(string name){
        if(string.IsNullOrWhiteSpace(name) || name.Length>90 ||
            !Regex.IsMatch(name,@"\A[\p{L}\p{N}][\p{L}\p{N} +&'-]*\z"))return null;
        string exact=name.Trim();
        var known=SkillApps.All.FirstOrDefault(a=>a.Launch.Length>0 &&
            Regex.IsMatch(exact,@"\A(?:"+a.Said+@")\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant));
        string? installed=Apps.InstalledIcon(known?.Launch??exact);
        if(installed==null)return null;
        if(!Apps.NeedsReview(installed))return installed;
        return known!=null && installed.Equals(known.Launch,StringComparison.OrdinalIgnoreCase) &&
            Apps.NamedLaunch(installed,known.Launch)?installed:null;
    }
    internal static bool KnownFocusApp(string name)=>FocusLaunchName(name)!=null;

    internal static Task<string?> OpenFocusApp(string name,CancellationToken token)=>
        Task.Run<string?>(async ()=>{
            if(focusScope.Value!=0)return null;
            token.ThrowIfCancellationRequested();
            var start=Measure();
            string? installed=FocusLaunchName(name);
            if(installed==null)return null;
            await ReadyForRequest(token).ConfigureAwait(false);
            if(SHQueryUserNotificationState(out int state)!=0 || state is 1 or 2 or 3 or 4 ||
               FullScreens(Monitors().Select(m=>m.Bounds).ToArray()).Length!=0)
                return "I left the full-screen app in front.";
            start.RequireUnchanged();
            token.ThrowIfCancellationRequested();
            Apps.Open(installed);
            return $"Opening {installed}.";
        },token);
}
