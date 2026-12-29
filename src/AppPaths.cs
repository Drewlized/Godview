using System;
using System.IO;

namespace DrewOrbit;

internal static class AppPaths
{
    static string? isolatedLocalDataRoot;

    internal static string LocalDataRoot => isolatedLocalDataRoot ??
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    // The Windows acceptance harness sets this before touching any app type with persisted state.
    internal static void UseIsolatedLocalDataRoot(string root)
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
            throw new ArgumentException("The isolated local data root must be an absolute path.", nameof(root));
        isolatedLocalDataRoot = Path.GetFullPath(root);
    }
}
