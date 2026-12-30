using System;
using System.IO;

namespace DrewOrbit;

internal static class AppPaths
{
    static string? isolatedLocalDataRoot;

    internal static string LocalDataRoot => isolatedLocalDataRoot ??
#if GODVIEW_LOCAL
        Path.Combine(AppContext.BaseDirectory,"LocalProfile");
#else
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#endif

    // The Windows acceptance harness sets this before touching any app type with persisted state.
    internal static void UseIsolatedLocalDataRoot(string root)
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
            throw new ArgumentException("The isolated local data root must be an absolute path.", nameof(root));
        isolatedLocalDataRoot = Path.GetFullPath(root);
        home = null;
    }

    // Everything Godview keeps on this PC. Until OldName has carried it over, that is still the folder with the old name.
    static OldName? home;
    internal static OldName Home => home ??= new(LocalDataRoot);
    internal static string Data(string file) => Path.Combine(Home.Folder, file);
    internal static string Audio => Home.Audio;
    internal static string Models => Home.Models;
}
