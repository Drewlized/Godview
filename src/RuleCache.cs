using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Every request passes about two thousand small text rules. .NET keeps only the last 15 ready and prepares the others
/// again each time, which took most of the time of a request that needs no model.
/// </summary>
internal static class RuleCache
{
    [ModuleInitializer] internal static void Keep()=>Regex.CacheSize=4000;
}
