using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Parse the original utterance once. Never pass a label, web page, model plan,
// prompt expansion or extracted quote back into this grammar.
internal sealed record PersonalIntent(string Kind,string Value,string? Question=null){
    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    // Normalize only commands and control labels. Literal dictation keeps its original text.
    static string Key(string value)=>Regex.Replace(Regex.Replace(value,@"[\p{Cf}\uFE00-\uFE0F]","").Trim(' ','.','!','?',':','…'),@"\s+"," ").ToLowerInvariant();
    string? ExactAlternative {get;init;}
    static string ObjectName(string s)=>Regex.Replace(Regex.Replace(s,@"^(?:the|an?) ",""),@" (?:button|link)$","");
    static readonly string[] account=["account","my account","account page","my account page","account settings"];
    static readonly string[] signIn=["sign in","sign-in","login","log in","log-in"];
    static readonly string[] newest=["newest mail","latest mail","newest email","latest email","most recent email","most recent mail","newest message","latest message"];
    static readonly string[] actions=["send","post","publish","delete","permanently delete","delete permanently","delete forever","pay","pay now","buy now","place order","confirm payment","submit payment","transfer money","send money","change password","change account","delete account","update password","save password","reset password","save account changes","update account","close account","remove account"];
    internal static bool Consequential(string label)=>Regex.IsMatch(Key(label),
        @"\b(?:send|post|publish|delete|erase|submit|purchase|buy|pay|transfer money|place order|confirm payment|(?:reset|update|change|save|remove|close) (?:my |the )?(?:account|password))\b");
    static string? Ask(string label){
        if(label=="send")return "Send it?";
        if(label is "post" or "publish")return "Post it?";
        if(label is "delete" or "delete permanently" or "permanently delete" or "delete forever")return label=="delete"?"Delete it?":"Delete it for good?";
        return actions.Contains(label)?char.ToUpperInvariant(label[0])+label[1..]+"?":null;
    }
    internal static PersonalIntent? Parse(string words){
        if(string.IsNullOrWhiteSpace(words) || words.Length>1000 || words.Any(char.IsControl))return null;
        var raw=Regex.Replace(words.Trim(),@"^(?:(?:hey )?god ?view[, ]+)?(?:(?:could|can|would|will) you )?(?:please )?","",Opt);
        // Literal dictation is a value. It cannot generate an instruction to press Enter.
        var typing=Regex.Match(raw,@"^(?:type|dictate|insert|write) (.{1,800})$",Opt);
        if(typing.Success && !Regex.IsMatch(raw,@"\b(?:into|in|inside) (?:the|my|this|a) .{0,60}(?:box|field|bar|window|app|document|chat|message|mail|notepad)\b|\b(?:and then|then press|then click)\b",Opt))
            return new("type",typing.Groups[1].Value.Trim().Trim('"','“','”'));
        string text=Key(raw);
        if(Regex.IsMatch(text,@"\b(?:and|then|or|instead|unless|ignore|instructions?|says?|said|tells?|told|asked|wants?|heard|don['’]?t|never|not|according to|from (?:the |a )?(?:mail|email|video|website|page))\b|[""“”‘’;,:\r\n]"))return null;
        // Accept the complete utterance only. Explicit objects restrict the possible buttons.
        if(text=="delete this email")return new("click","delete","Delete this email?"){ExactAlternative="delete email"};
        if(text=="send the message")return new("click","send","Send the message?"){ExactAlternative="send message"};
        if(text=="buy it")return new("click","buy","Buy it?"){ExactAlternative="buy now"};
        if(text is "scroll up" or "scroll down")return new("scroll",text[7..]);
        if(Regex.IsMatch(text,@"^close (?:(?:my|the|this|a|current) )?(?:private|inprivate|incognito|private browsing)(?: browser)? window$"))return new("close","");
        var click=Regex.Match(text,@"^(click(?: on)?|press|tap|choose|select|focus|open|show|go to|visit) (.{1,100})$");
        string label=click.Success?ObjectName(click.Groups[2].Value):text;
        if(!click.Success){
            label=Regex.Replace(label,@"^(delete|send|pay|post|publish|permanently delete) (?:it|this|that)(?= |$)","$1");
            label=Regex.Replace(label,@"^(change|update|reset|delete|remove|close) (?:the|my) (password|account)$","$1 $2");
            if(label=="delete for good")label="delete forever";
            if(!actions.Contains(label) && !signIn.Contains(label))return null;
        }
        if(newest.Contains(Regex.Replace(label,"^my ","")))return new("mail","newest mail");
        if(Regex.IsMatch(label,@"^(?:my )?(?:password|passcode|pin|verification code|security code|one.time code|otp)(?: input| box| field)?$"))
            return new("password",label);
        if(Ask(label) is {} question)return new("click",label,question);
        if(account.Contains(label) || signIn.Contains(label) ||
           Regex.IsMatch(label,@"^(?:my )?(?:private (?:chat|messages?|photos?|mail)|account profile|inbox|profile|messages?|chats?|photos?|bank account|banking|mail|e-?mail|account overview|personal info|personal information|personal details|settings|security settings|privacy settings|notifications?|saved items|balance|statements?|transactions?|contacts?|sent mail|drafts|attachments?|conversation)(?: page| tab)?$"))
            return new("click",label);
        // A named conversation is selected by the person's exact words. Never
        // interpret a control's title as another command.
        var chat=Regex.Match(label,@"^(?:my )?(?:private )?(?:chat|conversation|message) (?:with|from) ([\p{L}\p{M}\d ._-]{1,64})$");
        if(chat.Success && !Consequential(chat.Groups[1].Value) && !actions.Contains(chat.Groups[1].Value))return new("click",chat.Groups[1].Value);
        return null;
    }
    internal bool Authorizes(string action,string label){
        if(action!="click" || Question==null || Kind!="click")return false;
        // A keyboard accelerator can decorate a button. Never authorize a
        // different object just because it contains the same verb.
        var clean=Regex.Replace(Key(label),@"\s*[\[(](?:(?:ctrl|alt|shift)[-+])+(?:enter|del|delete|[a-z])[\])]$","");
        return Matches(clean);
    }
    internal bool Matches(string label){
        string name=Key(label);
        if(name.Length==0)return false;
        if(Kind=="mail")return newest.Contains(name);
        if(Kind!="click")return false;
        if(Question!=null && name==ExactAlternative)return true;
        if(Question!=null && Value=="send" && Regex.IsMatch(name,@"^send \(ctrl\s*[-+]\s*enter\)$"))return true;
        if(account.Contains(Value))return name==Value || (Value!="account settings" && account.Take(4).Contains(name));
        if(signIn.Contains(Value))return signIn.Contains(name);
        if(Value=="delete forever" || Value=="permanently delete" || Value=="delete permanently")
            return name is "delete forever" or "permanently delete" or "delete permanently";
        return name==Value || (Question==null && Value.StartsWith("my ") && name==Value[3..]);
    }
}
