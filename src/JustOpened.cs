using System.Collections.Generic;
using System.Linq;
namespace DrewOrbit;

// "Open Chrome." "No, Edge." The first app may be open by the time it is corrected. Only the window that
// the first request added is closed again, and only when there is exactly one. A window that was there before
// is never closed, and an app that asks about unsaved work still asks.
internal static class JustOpened{
    internal const int Lifetime=15000;
    /// <param name="before">Every window that was open when the request was given.</param>
    /// <param name="now">The windows of the app that are open now.</param>
    /// <param name="reused">Opening this app brings an open window forward and adds none.</param>
    internal static nint? Added(IReadOnlySet<nint> before,IReadOnlyCollection<nint> now,bool reused){
        if(reused && now.Any(before.Contains))return null;
        var added=now.Where(h=>!before.Contains(h)).Take(2).ToArray();
        return added.Length==1?added[0]:null;
    }
    // These start a new window each time. Every other app comes forward when it is already open.
    internal static bool Reuses(string app)=>app is not ("File Explorer" or "Notepad" or "Calculator" or "Paint");
}
