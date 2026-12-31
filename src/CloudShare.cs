using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>Words that never go to the online AI, whichever switch is on.</summary>
internal static class OnlineShare
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // No sentence around it is looked for. The word alone is enough, because there are too many ways to say one's password.
    // Accents are gone when this is asked. The first two groups also count inside a longer word ("Bankpasswort", "wifi_password").
    static readonly Regex Named=new(
        @"pass[ _-]?(?:word|code|phrase|key|wd)|pa?s{1,2}w(?:or|ro|o|r)?r?d|passwort|kennwort|zugangsdaten|zugangscode|geheimzahl|losungswort|wachtwoord|losenord|passord|adgangskode|contrasen|mots? de passe|palavra[ -]passe|parola d.ordine|salasana|jelszo|mat khau"+
        @"|парол|κωδικ|パスワード|暗証番号|密码|密碼|口令|비밀번호|암호|पासवर्ड|كلمة (?:ال)?(?:مرور|سر)|סיסמ"+
        @"|\b(?:clave|senha|parola|sifre\w*|hasl[oa]|hesl[oa]|codice segreto|pw|pwd|pins?|p[. ]i[. ]n|cvv2?|cvc2?|otp|2fa|mfa|ssn|iban)\b"+
        @"|\b(?:log|sign)[ -]?(?:in|on)s?\b|\bcredentials?\b|\buser ?(?:name|id)s?\b|\brecovery\b|\bseed (?:phrase|words?)\b|\bsecrets?\b|\b(?:access|auth\w*|bearer|security) tokens?\b|\bmaiden name\b|\bsecurity (?:question|answer|word)s?\b"+
        @"|\b(?:combination|combo)\b(?=.*\b(?:lock|locker|safe|vault|gate|door|bike|suitcase|briefcase)\b)|\b(?:lock|locker|safe|vault|gate|door|bike|suitcase|briefcase)\b.*\b(?:combination|combo)\b|\b(?:my|our) (?:\w+ ){0,3}(?:combination|combo|pass|key) (?:is|was|will be)\b"+
        @"|\b(?:api|access|secret|private|encryption|security|wi[ -]?fi|wlan|network|router|product|licen[cs]e|activation|bitlocker|wallet|ssh|master|serial)[ -]?(?:keys?|numbers?)\b"+
        @"|\b(?:credit|debit|bank|visa|master|amex)[ -]?cards?\b|\bsocial security\b|\b(?:account|routing|card|passport|licen[cs]e|insurance|customer|member|id) (?:numbers?|no|nr)\b",Options);
    static readonly Regex Code=new(@"\b(?:codes?|kode|kodes|codigos?|codici|codice|\w+codes?)\b",Options);
    const string Digit="(?:zero|oh|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|(?:thir|four|fif|six|seven|eigh|nine)teen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred|double|triple)";
    static readonly Regex WithCode=new(@"\d|\b"+Digit+@"[ -]+"+Digit+@"\b|\b(?:my|our|his|her|their|mein|meine|mi|mon|mio|meu|mijn) (?:\w+ ){0,4}\w*(?:code|kode|codigo|codice)|\b(?:door|gate|alarm|entry|access|unlock|lock|safe|garage|security|verification|backup|invite|gift|voucher|sms|authenticator|login|locker|building) codes?\b|\bcodes? (?:is|was|are|to|for) (?!(?:do|make|write|build|a|an|this|that)\b)",Options);
    internal static bool Secret(string text){
        if(PrivateText.Details(text) || PrivateText.IsKey(text) || Desktop.NamesOwnSecret(text))return true;
        // "Contraseña" and signs that can't be seen inside a word.
        string plain=string.Concat(text.Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format))).Replace('ł','l').Replace('ı','i').Normalize(NormalizationForm.FormC);
        plain=Regex.Replace(plain,@"\s+"," ");
        return Named.IsMatch(plain) || Named.IsMatch(text) || Code.IsMatch(plain) && WithCode.IsMatch(plain);
    }
    /// <summary>After a question about a password the next one can be just the password: "and what about bluebird?"</summary>
    internal const long AfterMs=120000;
}

// What a window shows leaves this PC only with the second switch in Models, and only when this says so. No clear answer means no.
public static partial class Desktop
{
    static readonly BoundedReader sharing=new();
    /// <param name="target">The window in the picture, not whichever is in front by now.</param>
    /// <param name="all">Every screen is in the picture, so every window counts, not only the one in front.</param>
    internal static async Task<bool> MayLeave(IntPtr target,bool all,CancellationToken token){
        if(!all && (target==IntPtr.Zero || IsIconic(target)))return false;
        IntPtr front=OwnFront()?IntPtr.Zero:Front();
        var windows=(all?Windows():[target,front]).Where(h=>h!=IntPtr.Zero && !IsIconic(h)).Distinct().ToArray();
        if(windows.Length==0)return false;
        foreach(var h in windows){
            // Password managers, sign-in windows, terminals and administrator programs.
            if(!JobAllowed(h))return false;
            if(await Task.Run(()=>JobPrivateWindow(h,token),token)==true)return false;
            if(await sharing.TryRead(_=>HasPassword(h)?"yes":"no",TimeSpan.FromMilliseconds(1500),token)!="no")return false;
        }
        token.ThrowIfCancellationRequested();
        return true;
    }
    static bool HasPassword(IntPtr h){
        try{
            return AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new AndCondition(
                new PropertyCondition(AutomationElement.IsPasswordProperty,true),new PropertyCondition(AutomationElement.IsOffscreenProperty,false)))!=null;
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException or UnauthorizedAccessException or Win32Exception){
            Debug.WriteLine(e.GetType().Name);return true;
        }
    }
}
