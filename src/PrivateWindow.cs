using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// The one place that decides whether a browser window is private. Chrome and
// Brave don't say so in the title of the window, so the title alone is never
// enough to call a window normal. No proof means Unsure, and Unsure isn't read.
internal static class PrivateWindow
{
    internal enum Answer{Normal,Private,Unsure}
    // Roots: names of the browser's own top element, which Chromium marks.
    // Profile: name of the button that shows the profile or "Incognito".
    // Group: the taskbar group of the window. Null means it couldn't be read.
    internal sealed record Signs(string[] Roots,string Profile,string? Group);
    internal static readonly Signs None=new([],"",null);

    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static bool Chromium(string process)=>process is "chrome" or "chromium" or "msedge" or "brave";
    internal static bool Applies(string process,string kind)=>Chromium(process) || process is "firefox" or "vivaldi" or "opera" or "opera_gx" or
        "librewolf" or "waterfox" or "zen" or "floorp" or "palemoon" or "tor" or "arc" or "duckduckgo" or "iexplore" or "thorium" or "iridium" or "yandex" or "browser" or "comet" or "dia" ||
        kind=="MozillaWindowClass" && process!="thunderbird";

    // Chromium's own words, in each language it ships with. They support the
    // checks below, which also work for a word that isn't here.
    static readonly string[] words=["incognito","inprivate","private","tor","guest","inkognito","incógnito","incògnit","inkognitó","инкогнито","anonym","anonymní","anonimno","anonimni",
        "modo anônimo","anônima","navegação anónima","navigation privée","анонімн","без архивирања","ανώνυμη","samaran","gizli","ẩn danh","fiche","シークレット","시크릿","无痕","無痕",
        "ማንነት","المتخفي","ছদ্মবেশী","ناشناس","છૂપ","סתר","אנונימי","פרטית","गुप्त","ಅದೃಶ್ಯ","ಅಜ್ಞಾತ","മാറാട്ടം","അദൃശ്യ","மறைநிலை","అజ్ఞాత","ไม่ระบุตัวตน","پوشیدگی","privat","privé","privado","privada","プライベート"];
    static string Clean(string? text)=>Regex.Replace(Regex.Replace(text??"",@"\p{C}+",""),@"\s+"," ").Trim().Normalize();
    // Short Latin words must stand alone: "tor" isn't in "Victor".
    static bool Marked(string text)=>words.Any(w=>w[0]<0x250?Regex.IsMatch(text,@"(?<!\p{L})"+Regex.Escape(w),Options) && (w is not ("tor" or "guest") || Regex.IsMatch(text,@"(?<!\p{L})"+w+@"(?!\p{L})",Options)):
        text.Contains(w,StringComparison.OrdinalIgnoreCase));
    static string Last(string title)=>Regex.Split(title,@" [-–—] ")[^1].Trim();

    internal static Answer Judge(string process,string title,Signs signs){
        title=Clean(title);
        if(title.Length==0)return Answer.Unsure;
        if(Chromium(process))return Chromes(title,signs);
        return process=="firefox"?Firefox(title,signs):Marked(Last(title))?Answer.Private:Answer.Unsure;
    }
    static Answer Chromes(string title,Signs signs){
        var names=signs.Roots.Select(Clean).Where(n=>n.Length>0).ToArray();
        // Edge writes its mark before its own name.
        if(names.Append(title).Any(n=>n.Contains("[InPrivate]",StringComparison.OrdinalIgnoreCase)) || Marked(Clean(signs.Profile)) || Bracketed(title))return Answer.Private;
        // "Page - Google Chrome (Incognito)": brackets after the browser's name, in
        // any language. "Page - Google Chrome - Drew" is a second profile.
        string app=Last(title);
        bool proof=false;
        foreach(var name in names){
            int at=name.LastIndexOf(app,StringComparison.Ordinal);
            if(at<0)return Answer.Unsure;
            string rest=name[(at+app.Length)..].TrimStart(' ','“','”','"','»','«');
            if(rest.Length==0){proof=true;continue;}
            if(rest[0] is '(' or '（' || Marked(rest))return Answer.Private;
            if(rest[0] is not ('-' or '–' or '—'))return Answer.Unsure;
            proof=true;
        }
        return proof?Answer.Normal:Answer.Unsure;
    }
    static bool Bracketed(string title)=>Regex.Match(title,@"(?:Chrome|Chromium|Edge|Brave)(?: \w+)? ?[(（](?<w>[^()（）]+)[)）]$",Options) is {Success:true} m && Marked(m.Groups["w"].Value);
    static Answer Firefox(string title,Signs signs){
        if(signs.Group?.EndsWith(";PrivateBrowsingAUMID",StringComparison.OrdinalIgnoreCase)==true)return Answer.Private;
        // A normal window ends with the plain name. Private ones add words to it.
        if(Last(title) is "Mozilla Firefox" or "Firefox Developer Edition" or "Firefox Nightly")return signs.Group==null?Answer.Unsure:Answer.Normal;
        return Marked(Last(title))?Answer.Private:Answer.Unsure;
    }
    internal static string? Refusal(string app,Answer answer)=>answer switch{
        Answer.Private=>"That is a private browsing window. I don’t read those in the background.",
        Answer.Unsure=>"I can’t tell whether that "+app+" window is private, so I don’t read it in the background. Bring it to the front and ask again.",
        _=>null};
}
