using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>The app's own list of words that need care, read from its source, because that file needs Windows.</summary>
public static partial class Desktop
{
    static readonly Regex words=FromSource();
    internal static bool Sensitive(string text)=>words.IsMatch(text);
    static Regex FromSource([CallerFilePath] string here=""){
        string source=File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!,"../../src/Desktop.cs"));
        var found=Regex.Match(source,"internal static bool Sensitive\\(string text\\)=>Regex\\.IsMatch\\(text,\\s*@\"([^\"]+)\"\\);");
        return found.Success?new(found.Groups[1].Value):throw new InvalidOperationException("The rule wasn't found in Desktop.cs.");
    }
}
