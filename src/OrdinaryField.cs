using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace DrewOrbit;

// The person chose on 2026-12-30 that words they dictated go into ordinary boxes without a
// question. Typing never presses Enter, and anything secret, paid or run as a command still asks.
public static partial class Desktop
{
    static readonly Regex Protected=new(@"\b(?:pass ?(?:word|code|phrase|key)s?|pin|otp|one.time|2fa|mfa|verification|authenticat\w*|auth|security|secret|token|api key|private key|recovery|seed phrase|card|credit|debit|cvv|cvc|expir\w*|payment|pay|amount|bank|iban|bic|swift|routing|sort code|account (?:number|no)|social security|ssn|tax|passport|licen[cs]e|national id|insurance|address bar|address and search|url|command|terminal|console|shell|prompt|run|execute|script|registry|contrase[ñn]a|clave|tarjeta|senha|cart[ãa]o|mot de passe|carte|passwort|kennwort|karte|konto\w*|wachtwoord|parola|carta|has[łl]o|karta|heslo|[şs]ifre|kart|l[öo]senord|adgangskode|passord|salasana)\b|парол|карт|密码|密碼|パスワード|暗証|カード|비밀번호|카드|पासवर्ड|ಪಾಸ್‌ವರ್ಡ್|كلمة المرور|بطاقة|סיסמה|รหัสผ่าน|κωδικ",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex Hosts=new(@"^(?:cmd|conhost|openconsole|windowsterminal|wt|powershell|powershell_ise|pwsh|bash|wsl|mintty|putty|kitty|alacritty|wezterm-gui|regedit|mmc|taskmgr|explorer|searchhost|searchapp|startmenuexperiencehost|consent|credentialuibroker|1password|bitwarden|keepass\w*|lastpass|dashlane|mstsc)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    /// <param name="named">Everything the app says about the box: its name, help text and identifier.</param>
    internal static bool OrdinaryField(string process,string name,string named,string value)
    {
        if(Hosts.IsMatch(process))return false;
        // A box without a name could be anything, except the page of a word processor.
        if(string.IsNullOrWhiteSpace(name) && process is not ("winword" or "wordpad" or "notepad"))return false;
        if(NamesSecret(named))return false;
        if(string.IsNullOrWhiteSpace(value))return false;
        // Long numbers are often cards or accounts.
        return value.Count(char.IsDigit)<9 && !Regex.IsMatch(value,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]");
    }
    /// <summary>"Password2", "userPIN1", and names with signs in them that nobody sees. What is typed is never changed.</summary>
    internal static bool NamesSecret(string named)
    {
        string text;
        try{text=Regex.Replace(named,@"[\p{Cf}\u034F\u115F\u1160\uFE00-\uFE0F]","").Normalize(System.Text.NormalizationForm.FormKC);}
        catch(System.ArgumentException){return true;} // Broken text says nothing about the box.
        text=Regex.Replace(text,@"[_\-]+"," ");
        if(Protected.IsMatch(text) || Regex.IsMatch(text,@"pass(?:word|code|phrase|key)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return true;
        return Protected.IsMatch(Regex.Replace(text,@"(?<=\p{Ll})(?=\p{Lu})|(?<=\p{L})(?=\p{Nd})|(?<=\p{Nd})(?=\p{L})|(?<=\p{Lu})(?=\p{Lu}\p{Ll})"," "));
    }
    // The words themselves, not a piece of a longer word.
    internal static bool SaidWhole(string goal,string value)=>
        Regex.IsMatch(goal,@"(?<![\p{L}\p{N}])"+Regex.Escape(value.Trim())+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool OrdinaryField(uint pid,AutomationElement field,string value)
    {
        var kind=field.Current.ControlType;
        if(kind!=ControlType.Edit && kind!=ControlType.Document)return false;
        if(field.TryGetCurrentPattern(ValuePattern.Pattern,out var pattern)){
            if(((ValuePattern)pattern).Current.IsReadOnly)return false;
        }else if(kind!=ControlType.Edit && ProcessName(pid) is not ("winword" or "wordpad"))return false;
        // Typing over selected text would delete it.
        if(HasSelection(field)==true)return false;
        string name=field.Current.Name??"";
        return OrdinaryField(ProcessName(pid),name,name+" "+field.Current.HelpText+" "+field.Current.AutomationId,value);
    }
}
