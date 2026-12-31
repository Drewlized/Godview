using System.Text.RegularExpressions;
namespace DrewOrbit;
// The same rule as in WholeJobSteps.cs, which needs Windows.
static class Desktop{internal static bool GoodFileName(string name)=>name.Length is >0 and <=100 && name.Trim()==name && !name.EndsWith('.') && !Regex.IsMatch(name,@"[\\/:*?""<>|\p{Cc}\p{Cf}]") && !Regex.IsMatch(name,@"\.(?:exe|com|bat|cmd|ps1|psm1|vbs|vbe|js|jse|wsf|wsh|hta|scr|pif|reg|lnk|url|msi|msix|dll|cpl|jar|inf)$",RegexOptions.IgnoreCase) && !Regex.IsMatch(name,@"^(?:con|prn|aux|nul|com\d|lpt\d)(?:\.|$)",RegexOptions.IgnoreCase);}
static class DirectTurns{internal static Func<string,string?>? StampOf=null;}
