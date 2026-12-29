# Build a nested test adapter from the exact SearchWiki method. Never edit Wiki.cs.
$source = Get-Content artifacts/browser/Wiki.cs -Raw
$start = $source.IndexOf('internal static string SearchWiki(')
$end = $source.LastIndexOf('}')
if ($start -lt 0 -or $end -le $start) { throw 'Review SearchWiki fixture binding' }
$method = $source.Substring($start, $end - $start)
if (!$method.TrimEnd().EndsWith('}') -or !$method.Contains('WikiDoc(h)')) { throw 'Review method boundaries' }
@"
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop {
    internal static class WikiProbe {
        internal static string Origin = "";
        internal static Action? AfterValidation;
        static AutomationElement? WikiDoc(IntPtr h) {
            var doc = WebPage(h);
            return Origin.Length > 0 && Val(doc).StartsWith(Origin + "/", StringComparison.Ordinal) ? doc : null;
        }
        static void RequireFocus(IntPtr h) {
            Desktop.RequireFocus(h);
            AfterValidation?.Invoke();
        }
        $method
    }
}
"@ | Set-Content artifacts/browser/WikiProbe.cs -Encoding utf8
