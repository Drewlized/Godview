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

    internal static bool Isolated=>isolatedLocalDataRoot!=null;

    // The Windows acceptance harness sets this before touching any app type with persisted state.
    internal static void UseIsolatedLocalDataRoot(string root)
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
            throw new ArgumentException("The isolated local data root must be an absolute path.", nameof(root));
        isolatedLocalDataRoot = Path.GetFullPath(root);
    }
}
