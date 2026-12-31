using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>"Save it as a PDF on my desktop" and "make a folder called Trips on my desktop" need their last words. Elsewhere those only mean this PC.</summary>
internal static class OnMyDesktop
{
    internal static bool Matters(string cmd)=>Regex.IsMatch(cmd,@"^(?:(?:save|export|convert|store|print|turn|put)\b.*\bpdf\b|(?:make|create|save|export) (?:me )?(?:a |an )?pdf\b|(?:make|create|add)(?: me)? (?:a |an )?(?:new |empty )*folder\b|(?:put|move|drag|drop|send|throw|place|stick|toss|transfer|save|unzip|extract|unpack)\b).* on my desktop$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
}
