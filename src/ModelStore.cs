using System;
using System.IO;

namespace DrewOrbit;

internal static class ModelStore
{
    internal static string Root=>Path.Combine(AppPaths.LocalDataRoot,"Drew Orbit","Models");
    internal static string ManagedVoiceRoot=>Path.Combine(Root,"voice");
    internal static string ManagedEngineRoot=>Path.Combine(Root,"engine");
    internal static string ManagedRuntimeRoot=>Path.Combine(ManagedEngineRoot,"runtime-b13805");
    static string LegacyVoiceRoot=>Path.Combine(AppContext.BaseDirectory,"voice");
    static string LegacyEngineRoot=>Path.Combine(AppContext.BaseDirectory,"engine");

    // Model files live in per-user writable storage. Existing development and
    // test installs beside the executable remain readable until they are moved.
    internal static string VoiceAsset(string relative)
    {
        string managed=Path.Combine(ManagedVoiceRoot,relative);
        return File.Exists(managed)||Directory.Exists(managed)?managed:Path.Combine(LegacyVoiceRoot,relative);
    }
    internal static bool VoiceExists(string relative)=>File.Exists(VoiceAsset(relative));
    internal static string EngineFile(string relative)
    {
        string managed=Path.Combine(ManagedEngineRoot,relative);
        return File.Exists(managed)?managed:Path.Combine(LegacyEngineRoot,relative);
    }
    internal static bool EngineExists(string relative)=>File.Exists(EngineFile(relative));
    internal static string EngineRuntimeDirectory=>
        ModelInstaller.ManagedRuntimePresent()?ManagedRuntimeRoot:
        File.Exists(Path.Combine(LegacyEngineRoot,"llama-server.exe"))?LegacyEngineRoot:ManagedEngineRoot;
    internal static bool LegacyRuntimePresent=>File.Exists(Path.Combine(LegacyEngineRoot,"llama-server.exe"));
}
