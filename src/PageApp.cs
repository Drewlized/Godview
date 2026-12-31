using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>Discord, Spotify, Teams and many others are web pages inside an app window. A switch there can change something online.</summary>
    internal static bool PageApp(IntPtr h){
        if(h==0 || Browser(h))return false;
        static bool Page(IntPtr w)=>AutomationClass(w) is var name && (name.StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal) || name=="Chrome_RenderWidgetHostHWND");
        bool found=Page(h);
        if(!found)EnumChildWindows(h,(child,_)=>!(found=Page(child) && IsWindowVisible(child)),IntPtr.Zero);
        return found;
    }
    delegate bool ChildWindow(IntPtr h,IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,ChildWindow each,IntPtr state);

    /// <summary>"Typed." only when the words are in the field with the cursor.</summary>
    internal static string TypedLine(string text,System.Threading.CancellationToken token)
    {
        string? shown=null;
        for(int i=0;i<8;i++){
            try{
                var a=AutomationElement.FocusedElement;
                if(a==null || a.Current.IsPassword)break;
                shown=a.TryGetCurrentPattern(ValuePattern.Pattern,out var p)?((ValuePattern)p).Current.Value:null;
                if(shown!=null && shown.Contains(text,StringComparison.Ordinal))return "Typed.";
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
            if(token.WaitHandle.WaitOne(40))token.ThrowIfCancellationRequested();
        }
        return shown==null?"I typed it.":"I typed it, but I can’t see all of it in the field.";
    }
    // Passwords and payment details stay with the person.
    static readonly Regex PrivateWords=new(@"\b(?:pass ?(?:word|code|phrase|key)s?|pin|otp|one.time|2fa|mfa|verification|authenticat\w*|auth|security|secret|token|api key|private key|recovery|seed phrase|card|credit|debit|cvv|cvc|expir\w*|payment|pay|amount|bank|iban|bic|swift|routing|sort code|account (?:number|no)|social security|ssn|tax|passport|licen[cs]e|national id|insurance|address bar|address and search|url|command|terminal|console|shell|prompt|run|execute|script|registry|contrase[ñn]a|clave|tarjeta|senha|cart[ãa]o|mot de passe|carte|passwort|kennwort|karte|konto\w*|wachtwoord|parola|carta|has[łl]o|karta|heslo|[şs]ifre|kart|l[öo]senord|adgangskode|passord|salasana)\b|парол|карт|密码|密碼|パスワード|暗証|カード|비밀번호|카드|पासवर्ड|ಪಾಸ್‌ವರ್ಡ್|كلمة المرور|بطاقة|סיסמה|รหัสผ่าน|κωδικ",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool PrivateBox(string text)=>PrivateWords.IsMatch(Regex.Replace(Regex.Replace(text,@"(?<=\p{Ll})(?=\p{Lu})"," "),@"[_\-]+"," "));
}
