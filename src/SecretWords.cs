using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Words that stand near something nobody should hear read aloud. When in doubt
// this says yes: a refused order number is a smaller mistake than a spoken code.
internal static class SecretWords
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // "Promo code" and "postal code" open nothing.
    static readonly Regex harmless=new(@"\b(?:postal|post|zip|area|country|product|item|discount|promo|promotion(?:al)?|coupon|voucher|booking|reservation|error|dress|tracking|bar|qr|source|colou?r|(?:flight|airline|hotel|booking|reservation|order) confirmation) ?codes?\b",Options);
    static readonly Regex strong=new(@"\b(?:passwords?|passcodes?|passphrase|pwd|pin(?= ?(?:codes?|numbers?|is\b|[:#]|\d))|(?:your|the) pin|cvv|cvc|otp|2fa|mfa|totp|one[- ]?time|secret|api key|private key|(?:recovery|seed|secret|backup) (?:phrase|key|words?)|card (?:number|ending)|ssn|social security|contraseña|mot de passe|passwort|kennwort|senha|wachtwoord|пароль)\b|密码|密碼|パスワード|비밀번호",Options);
    // A bare "code" is a sign-in code until its own words say otherwise.
    static readonly Regex code=new(@"\b(?:\w*codes?|c[óo]digos?|codice|codici|k[óo]d|kode|koodi|koda?|код|κωδικ\w*|kodu)\b|验证码|驗證碼|代码|コード|코드|인증번호|קוד|رمز",Options);
    static readonly Regex entry=new(@"\b(?:log(?:ging)?[- ]?in(?:to)?|sign(?:ing)?[- ]?in(?:to)?|log[- ]?on|verif(?:y|ies|ying|ication)|authenticat\w+|magic link|do not share (?:it|this)|don['’]t share (?:it|this))\b",Options);
    static readonly Regex entryLink=new(@"\b(?:reset|recover|unlock|activate|confirm your|set (?:up )?a new password|get back into)\b",Options);
    static readonly Regex identity=new(@"\b(?:(?:bank )?(?:account|acct)\.? ?(?:number|num|no\b\.?|#|ending)|routing(?: (?:number|no\b\.?))?|iban|swift|sort code|passport|driv(?:er['’]?s?|ing) licen[cs]e|national id|tax(?:payer)? id|identity (?:card|number)|social insurance|national insurance)",Options);

    internal static bool Strong(string line)=>strong.IsMatch(line) || code.IsMatch(harmless.Replace(line," "));
    internal static bool Any(string line)=>Strong(line) || entry.IsMatch(line);
    internal static bool Identity(string line)=>identity.IsMatch(line);
    internal static bool NearLink(string line)=>Any(line) || entryLink.IsMatch(line);
    // Whoever holds such an address may get in without a password.
    static readonly Regex key=new(@"[?&#/;.](?:[\w-]*(?:token|magic|reset|passw(?:or)?d|pwd|otp|verif\w*|activat\w*|signature|session_?id|log-?in|sign-?in)[\w-]*|confirm(?:ation)?(?:[-_]\w+)*|(?:\w+[-_])?auth(?:[-_]?\w*key|enticat\w*|orize)?|sso|code|key|sig|invite)(?=[=/?&#-]|$)|[?&]ticket=",Options);
    internal static bool OpensAccount(string url)=>key.IsMatch(url);

    // Apps and pages that hold passwords or keys. They stay closed even when a
    // question names them. The list can't be complete.
    static readonly Regex vault=new(@"^(?:keepass\w*|1password|bitwarden|dashlane|lastpass|nordpass|proton ?pass|enpass|keeper\w*|roboform\w*|stickypassword|authy\w*|winauth|yubico\w*|ledger ?(?:live|wallet)|trezor\w*|exodus|electrum\w*)$",Options);
    static readonly Regex vaultPage=new(@"(?:^|[-–—|·] )(?:(?:bitwarden|1password|lastpass|dashlane|nordpass|proton pass|keeper)(?: (?:web )?vault)?|(?:google )?password manager|passwords)(?= [-–—|·]|$)",Options);
    internal static bool Vault(string process,string title)=>vault.IsMatch(process) || vaultPage.IsMatch(title);

    // "482913 is your code" is often the title of the email. Say only that much.
    internal static string Title(string title)=>Any(title)?Regex.Replace(title,@"\b(?=[\p{L}-]*\d)[\p{L}\d]+(?:[- ]?\d[\p{L}\d]*)*","…"):title;
}
