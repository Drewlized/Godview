using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// A job the person showed once. It says which controls were used and what for. There is
// no place in it for a screen position, a picture, a key that was typed or a window title.
// Values are saved, so only append.
internal enum JobDo{Press,Open,Set,Fill,Key,Go,Show,Yours,File,Say}
// Role and Name are how Windows describes the control. Id and Place only tell two alike apart.
// Words: what to type. Null means ask each time. On: the state a check box was left in.
// Slot: a later step uses the words of this field, as "{customer}" in its name. Starts: the name is only the beginning.
// Site: a web address without anything after "?" or "#". For a control inside a page, only which site it was on.
// Mark: eight characters made from the whole address, or from the name of the chat. They tell another page or chat apart,
// and can't be read back.
// Box: "main" for an app's own window, or eight characters made from the title of the small window that asked something.
// On, for a press: whether it opened (true) or closed (false) a menu or a part of the page.
internal sealed record ShownStep(JobDo Do,string App,string AppName,string Role="",string Name="",string Id="",
    string Place="",string? Words=null,bool? On=null,string Site="",FileStep? File=null,string Slot="",bool Starts=false,string Mark="",string Box="");
// Also: other words the person starts it with, after they said yes to them once.
internal sealed record ShownJob(Guid Id,string Name,DateTimeOffset Saved,List<ShownStep> Steps,List<string>? Also=null);

internal static class JobRules{
    internal const int MaxSteps=60,MaxJobs=50,MaxName=60,MaxWords=800;
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal static string Plain(string? text)=>Regex.Replace(text??"",@"[^\p{L}\p{M}\p{N}]+"," ").Trim().ToLowerInvariant();

    // Names of fields and pages whose contents are never read, in the languages that matter most here.
    static readonly Regex Secret=new(@"(?<!\p{L})(?:pass ?(?:word|code|phrase|key)s?|pwd|passwd|pin(?: ?(?:code|number))?|otp|totp|2fa|mfa|two factor|two step|authenticat\p{L}*|"+
        @"(?:security|verification|verify|sign ?in|login|log ?in|access|one time|recovery|backup|sms|confirmation|auth) (?:codes?|numbers?|tokens?|keys?|questions?|answers?)|"+
        @"(?:secret|private|api|license|licence|product|seed|encryption) (?:keys?|tokens?|phrases?|answers?|codes?)|secrets?|tokens?|credentials?|"+
        @"cvv2?|cvc2?|csc|(?:credit|debit|payment|gift|bank)? ?card (?:numbers?|details|holder|security|code|expiry|ending)|cardholder|credit card|debit card|name on (?:the )?card|expir(?:y|ation)(?: (?:date|month|year))?|"+
        @"iban|bic|swift|routing|sort code|account (?:number|no)|bank account|payment (?:details|method|information|info)|billing|ssn|social security|national insurance|tax id|passport|driver s? ?licen[cs]e|id number|"+
        @"contrase[ñn]a|clave|c[óo]digo (?:de )?(?:verificaci[óo]n|seguridad|acceso)|tarjeta|mot de passe|code de (?:v[ée]rification|s[ée]curit[ée])|carte (?:bancaire|de cr[ée]dit)|passwort|kennwort|sicherheitscode|kreditkarte|kartennummer|wachtwoord|senha|cart[ãa]o|codice di sicurezza|has[łl]o|пароль|код подтверждения)(?!\p{L})|パスワード|暗証番号|認証コード|密码|密碼|验证码|驗證碼|비밀번호|인증",Options);
    internal static bool Private(string? label)=>Secret.IsMatch(Spaced(label));
    // "newPassword" and "card_number" are how a program names a field.
    static string Spaced(string? label)=>Regex.Replace(Regex.Replace(label??"",@"(?<=\p{Ll})(?=\p{Lu})"," "),@"[\W_]+"," ");

    // A control to press, not a field: "Pin tab" is harmless, and a button may be called "2026".
    internal static bool PrivateName(string name)=>Private(Regex.Replace(name,@"\bpin\b(?! ?(?:codes?|numbers?)\b)(?=.*\w)","",Options)) || Card(name) || Regex.IsMatch(name,@"[•*]{2,} ?\d{2,4}\b") ||
        Regex.IsMatch(name,@"\b\d{3}[ -]?\d{3}\b") && Regex.IsMatch(name,@"\b(?:code|c[óo]digo|kode|codice)\b",Options);

    // The number of a card, of an account or of a person. No date or amount looks like one.
    internal static bool PrivateNumber(string text)=>Card(text) || Regex.IsMatch(text,@"(?<!\d)\d{3}[- ]\d{2}[- ]\d{4}(?!\d)|(?i)(?<![\p{L}\d])[A-Z]{2}\d{2}(?: ?[A-Z0-9]{4}){3,7}(?: ?[A-Z0-9]{1,3})?(?![\p{L}\d])|(?<!\d)\d(?:[ -]?\d){12,18}(?!\d)");
    static bool Card(string text){
        foreach(Match m in Regex.Matches(text,@"(?<!\d)\d(?:[ -]?\d){12,18}(?!\d)")){
            string digits=Regex.Replace(m.Value,@"\D","");
            int sum=0;
            for(int i=0;i<digits.Length;i++){
                int d=digits[digits.Length-1-i]-'0';
                if(i%2==1){d*=2;if(d>9)d-=9;}
                sum+=d;
            }
            if(sum%10==0)return true;
        }
        return false;
    }
    // Text that looks like a secret whatever the field is called.
    internal static bool PrivateText(string? text)=>text!=null && (Private(text) || Card(text) ||
        Regex.IsMatch(text,@"^\s*(?:[A-Z]-?)?\d{3}[ -]?\d{3}\s*$|^\s*\d{4,8}\s*$|\b[A-Z]{2}\d{2}(?: ?[A-Z0-9]{4}){3,7}\b|\b\d{3}-\d{2}-\d{4}\b|[•*xX]{3,} ?\d{2,4}\b") ||
        Regex.Matches(text,@"[A-Za-z0-9_\-+/=]{16,}").Any(m=>Regex.IsMatch(m.Value,@"\d") && Regex.IsMatch(m.Value,@"[a-z]") && Regex.IsMatch(m.Value,@"[A-Z]")));

    // One word with letters, and digits or signs. Only for a field without a name, where nothing says what it is for.
    internal static bool LikePassword(string text)=>Regex.IsMatch(text,@"^(?=\S*\p{L})(?=\S*[\d\p{P}\p{S}])\S{8,}$");
    // Paying is always left to the person, also when they showed it.
    internal static bool Pays(string label)=>Regex.IsMatch(Plain(label),@"^(?:buy|buy it|buy now|buy .*|pay|pay now|pay .*|purchase|purchase .*|order now|place (?:the |my |your )?order|complete (?:the |my |your )?(?:order|purchase|payment)|check ?out|proceed to checkout|donate.*|subscribe(?: now)?|bid|place bid|transfer|send money|confirm (?:the |my |your )?(?:payment|purchase|order)|comprar.*|pagar.*|acheter.*|payer.*|kaufen|jetzt kaufen|bezahlen|zahlungspflichtig bestellen|kopen|betalen|acquista|paga|購入|支払う|购买|支付|구매|결제|купить|оплатить|(?:apple|google|shop|samsung|amazon) pay|.* (?:and|to) pay(?: .*)?|(?:submit|send|confirm|make|complete|finish|finali[sz]e|place|authori[sz]e)(?: .*)? (?:order|payment|purchase|donation|pay))$",Options);

    // Words that finish something, on top of the ones that ask everywhere else. An ending such as "…" opens a window that asks more,
    // except for "Format…", and "Format" in a menu bar only opens the menu.
    internal static bool Lasts(string role,string label){
        string text=Plain(label);bool more=Regex.IsMatch(label,@"(?:…|\.{2,})\s*$");
        return Regex.IsMatch(text,@"^(?:re)?format(?: (?:disk|drive|now))?$",Options)?role!="MenuItem" || more || text.Contains(' '):
            !more && Regex.IsMatch(text,@"^(?:(?:finish|create|archive|generate|merge|book|reserve|schedule|approve|reject|submit|register)(?: .*)?|print(?: (?:now|all|.*copies))?|done and .*)$",Options) ||
            // Others see it, or it can't be taken back. Outside a job the person says these words themselves, so there they need no question.
            Regex.IsMatch(text,@"^(?:(?:tweet|repost|like|leave|commit|push|sync|deactivate|decline|e file|enroll|unenroll|escalate|finalize|claim|terminate|revoke|void|unpublish|unshare|unblock|renew|resolve|reschedule|assign|sell|trade)(?: (?!notifications?$|settings?$).*)?|release(?: (?!notes?\b).*)?|" +
                @"go live|(?:hand|turn|clock) in|clock out|(?:end|leave) (?:the )?(?:meeting|call|stream|session).*|(?:make|change to|set to) (?:it )?(?:public|private)|(?:request|issue|give) (?:a )?refund|return items?|file (?:my )?(?:return|taxes)|" +
                @"drop (?:class|course)|cast (?:my )?(?:vote|ballot)|top up|add (?:funds|money|friend)|update now|.* and (?:merge|send|publish|submit|post))$",Options);
    }

    // Eight characters made from a text, only to compare. "" for no text.
    internal static string Hash(string text)=>text.Length==0?"":Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..8].ToLowerInvariant();
    // Which page it is, with the part after "?". What only says where someone came from is left out.
    internal static string Mark(string? url){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https") || uri.Host=="")return "";
        var asked=uri.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries).Where(p=>!Regex.IsMatch(p,@"^(?:utm_\w+|[a-z]*clid|usp|ref|referrer|source|hl|lang|sid|session\w*|_ga|si|authuser)(?:=|$)",Options)).Order(StringComparer.Ordinal);
        return Hash(Host(url!)+uri.AbsolutePath.TrimEnd('/')+"?"+string.Join("&",asked)+uri.Fragment.TrimEnd('#'));
    }
    // A row, a chat or a long group name is content. This stands for it, so that another one is noticed.
    internal static string Hidden(string name)=>name.Length==0?"":"#"+Hash(Uncounted(name));
    internal static bool IsHidden(string place)=>Regex.IsMatch(place,"^#[0-9a-f]{8}$");
    // "Type a message to Anna" is the field for messages. Who it goes to is not kept.
    internal static string Partner(string field)=>Regex.Replace(field.Trim(),@"^((?:(?:type|write|send|enter)(?: an?| your)? )?(?:message|reply|bericht|nachricht|mensaje))(?: (?:to|for|aan|an|a) | [#@]).+$","$1",Options);

    // Keeps where a page is, never what was asked of it.
    internal static string Address(string? url){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo!="" || uri.Host=="")return "";
        string path=Regex.IsMatch(uri.AbsolutePath,@"(?i)reset|token|verif|confirm|activat|invit|magic|session|signature|unsubscribe") || uri.AbsolutePath.Length>300?"/":
            // Some sites put the words that were looked for in the path.
            Regex.Replace(uri.AbsolutePath,@"(?i)(?<=^|/)(search|dir|place|find|results|market|s|q)/.+$","");
        // An e-mail address in a path is somebody, and so is what follows a chat link.
        path=Regex.Replace(path,@"(?i)(?<=/)[^/]*(?:@|%40)[^/]*\..*$","");
        if(uri.Host is "wa.me" or "t.me" or "m.me")path="/";
        return uri.GetLeftPart(UriPartial.Authority)+path;
    }
    internal static string Host(string address){
        string host=Uri.TryCreate(address,UriKind.Absolute,out var uri)?uri.Host.ToLowerInvariant():"";
        return host.StartsWith("www.",StringComparison.Ordinal)?host[4..]:host;
    }
    // Signing in and paying are never learned, wherever the button is.
    static readonly Regex PrivateHost=new(@"(?:^|\.)(?:bitwarden|1password|lastpass|dashlane|keepersecurity|nordpass|roboform|passbolt|enpass|zoho-?vault|digid|itsme|"+
        @"chase|wellsfargo|citi|citibank|capitalone|usbank|americanexpress|schwab|fidelity|vanguard|robinhood|coinbase|binance|kraken|revolut|n26|wise|monzo|starling|barclays|hsbc|lloyds|natwest|halifax|santander|bbva|caixabank|sparkasse|comdirect|"+
        @"ing|rabo|abnamro|snsbank|triodos|bunq|knab|venmo|paypal|klarna|adyen|mollie|ideal)\.[a-z.]+$|(?:^|[.-])(?:pass|passwords|vault|wallet|pay|bankieren)\.|bank(?:ing|ieren)?\.[a-z.]+$|^(?:my)?bank\w*\.|^cash\.app$",Options);
    static readonly Regex PrivatePath=new(@"(?i)/(?:gp/(?:buy|css)|ap|buy|kassa|afrekenen|kasse|caisse|pagamento|place-?order|inloggen|aanmelden|anmelden|connexion|iniciar-?sesion|session|sessions/new|passwords?|passkeys?|vault|(?:settings|account)/(?:tokens|security|password|billing|payments?|keys|recover\w*)|(?:[^/]+/)*(?:pay|betalen|bezahlen|pagar|payer|register|logon|logon\.\w+|einloggen))(?:$|[/._?-])");
    // A browser's own pages: only the ones about passwords and payment, and every page of an add-on.
    static bool PrivateInside(string? url)=>Regex.IsMatch(url??"",@"(?i)^(?:[a-z]+-extension:|(?:chrome|edge|brave|opera|vivaldi|about|firefox):.*(?:password|passkey|autofill|payment|address|login|wallet|credential))");
    internal static bool PrivatePage(string? url)=>PrivateInside(url) || Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" &&
        (PrivateHost.IsMatch(uri.Host) || PrivatePath.IsMatch(uri.AbsolutePath)) || PrivateWords(url);
    static bool PrivateWords(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" &&
        Regex.IsMatch(uri.Host+uri.AbsolutePath,@"(?i)^(?:accounts?|login|signin|auth|sso|id|idp|pay|payments?|checkout|secure\d*|banking|online-?banking)\.|(?:^|[/._-])(?:log-?in|sign-?in|sign-?up|signon|auth(?:enticate|orize)?|oauth2?|sso|2fa|mfa|otp|password|checkout|payments?|billing|wallet)(?:$|[/._-])|\bpaypal\.|\bstripe\.com|\bklarna\.");
    internal static bool WebSearch(string address)=>Regex.IsMatch(address,@"(?i)^https?://(?:www\.)?(?:google\.[a-z.]+/search|bing\.com/search|duckduckgo\.com/?$|search\.yahoo\.com/|ecosia\.org/search|startpage\.com/|search\.brave\.com/search|perplexity\.ai/search|(?:html\.)?duckduckgo\.com/|google\.[a-z.]+/maps/(?:search|dir|place))");

    // A control inside a page is only used on the site where it was shown.
    internal static string Origin(string address)=>Uri.TryCreate(address,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https"?uri.GetLeftPart(UriPartial.Authority)+"/":"";
    internal static bool OnSite(ShownStep step,string address)=>step.Site.Length==0 || (step.Do==JobDo.Go?Address(address)==step.Site:Host(address)==Host(step.Site));

    // A row that holds what someone wrote, such as a message in a list, or a link named by its address.
    // Its name is content, not a name, and it is another one the next time.
    // In an app or page for messages, every row, and every button or link with more than a few words, is somebody's.
    static readonly Regex Talk=new(@"^(?:store:)?(?:whatsapp|telegram|discord|slack|teams|ms-teams|microsoft teams|signal|outlook|olk|hxoutlook|mail|thunderbird|messenger|skype|zoom|wechat|viber|line|element|phone link|phoneexperiencehost|messages)\b|"+
        @"^(?:mail|webmail|outlook|messages|chat|web\.whatsapp|web\.telegram|teams|app\.slack|app\.element|voice)\.|(?:^|\.)(?:messenger|discord|slack|whatsapp|proton|protonmail|tutanota|fastmail|hey|linkedin|instagram)\.[a-z.]+$",Options);
    internal static bool Talks(string app,string site)=>Talk.IsMatch(app) || site.Length>0 && Talk.IsMatch(Host(site));
    static int Count(string name)=>Plain(name).Split(' ',StringSplitOptions.RemoveEmptyEntries).Length;
    internal static bool Content(string role,string name,string app="",string site=""){
        if(Content(role,name) || name.Length>120 || Regex.IsMatch(name,@"[\w.+-]+@[\w-]+\.\w|^\s*(?:re|fw|fwd|aw|antw|sv)\s*:",Options))return true;
        bool row=role is "ListItem" or "DataItem" or "TreeItem",files=app is "explorer" || app.StartsWith("store:settings",StringComparison.Ordinal);
        int words=Count(name);
        if(Talks(app,site) && (row || words>(role is "Hyperlink" or "TabItem"?2:3)))return true;
        // A tab in an editor is called after the first line of the text, or after the file.
        if(role=="TabItem" && (app is "notepad" or "notepad++" or "sublime_text" or "code" or "wordpad" || Regex.IsMatch(name,@"\. (?:un)?modified\.?$",Options)))return true;
        if(role=="MenuItem" && Regex.IsMatch(name,"[\"“‘].{3,}[\"”’]"))return true;
        return row && !files && (words>6 || words>2 && Regex.IsMatch(name,@"[:;,?!] |\b\d{1,2}:\d{2}\b") || Regex.IsMatch(name,@"[$€£¥]\s?\d|\d{6,}|\d[\d.,]*\d{3}[.,]\d{2}\b")) ||
            role is "Button" or "Hyperlink" or "SplitButton" && (words>10 || Regex.IsMatch(name,@"^\s*\d{5,}\s*$") || Regex.IsMatch(name,@"^\D{0,12}\+?\d[\d ()-]{7,}$"));
    }
    // Only a short plain label is kept as the name of the group around a control.
    internal static string Near(string name,string app="",string site="")=>IsHidden(name) || name.Trim().Length==0?name:
        Count(name)<=4 && !Talks(app,site) && !Content("",name) && !Regex.IsMatch(name,@"[?!:@]|\.\w{2,4}\b|\d{4,}") && !PrivateName(name)?name:Hidden(name);
    internal static bool Content(string role,string name)=>Regex.IsMatch(name,@"(?i)\b(?:https?://|www\.)\S") ||
        role is "ListItem" or "DataItem" or "TreeItem" && (name.Trim().Length>60 || Regex.IsMatch(name,@"\b(?:from|subject|received|sent|unread)\b.*\b(?:subject|received|sent)\b",Options));

    // "Inbox (3)" and "Inbox (12)" are the same control. "Week 11" and "Week 12" are not, and
    // "Report (1)" and "Report (2)" are two files. So only names that count something new are shortened.
    internal static string Uncounted(string name)=>Exact(Regex.Replace(name,@"(?<=^\s*(?:inbox|drafts?|spam|junk(?: e?-?mail)?|sent|outbox|trash|archive|updates|promotions|social|forums|all mail|unread|notifications?|messages?|chats?|comments?|requests?|activity|mentions?|tasks?|mail))\s*(?:\(\d[\d.,+]*\)|\[\d[\d.,+]*\])\s*$|\s*(?:[,–-]?\s*\d[\d.,+]* (?:unread|new|notifications?|items?|messages?)(?: \p{L}+)?)\s*$","",Options));

    // Differences in case, spaces and an ending such as "…" don't matter. Any other sign can be the whole name.
    internal static string Exact(string name)=>Regex.Replace(name,@"\s+"," ").Trim(' ','…','.',':').ToLowerInvariant();
    internal static bool SamePlace(string taught,string now)=>Plain(taught)==Plain(now) || Uncounted(taught)==Uncounted(now);
    // The one control that a step means. -1: none. -2: more than one, and nothing tells them apart.
    internal static int Pick(ShownStep step,IReadOnlyList<(string Role,string Name,string Id)> seen,Func<int,string> place){
        string name=Exact(step.Name),bare=Uncounted(step.Name);
        var all=Enumerable.Range(0,seen.Count).Where(i=>seen[i].Role==step.Role).ToArray();
        var fit=all.Where(i=>seen[i].Name.Trim()==step.Name.Trim()).ToArray();
        if(step.Starts)fit=name.Length<2?[]:all.Where(i=>Regex.IsMatch(Exact(seen[i].Name),"^"+Regex.Escape(name)+@"(?![\p{L}\p{M}\p{N}])")).ToArray() is {Length:>0} words?words:all.Where(i=>Exact(seen[i].Name).StartsWith(name,StringComparison.Ordinal)).ToArray();
        else if(fit.Length==0 && name.Length>0)fit=all.Where(i=>Exact(seen[i].Name)==name).ToArray();
        // The field for messages names the person it goes to.
        if(fit.Length==0 && step.Role is "Edit" or "Document" && Partner(step.Name+" to x")==step.Name)fit=all.Where(i=>Partner(seen[i].Name).Equals(step.Name,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(fit.Length==0 && bare.Length>0 && step.Do!=JobDo.Open && !step.Starts)fit=all.Where(i=>Uncounted(seen[i].Name)==bare).ToArray();
        if(fit.Length>1 && step.Id.Length>0 && fit.Where(i=>seen[i].Id==step.Id).ToArray() is {Length:>0} same)fit=same;
        if(fit.Length>1 && step.Place.Length>0)fit=fit.Where(i=>SamePlace(step.Place,place(i))).ToArray() is {Length:>0} near?near:fit;
        return fit.Length==1?fit[0]:fit.Length==0?-1:-2;
    }

    // A control that was probably only given another name: "Export" and "Export all" are not, "Sort by name" and "Sort list by name" are.
    // It is never used without asking, so this only decides what is worth a question.
    static readonly HashSet<string> turns=[..("no not dont never without all every everything none on off in out up down next previous back forward first last left right start stop begin end open close show hide add remove enable disable new old more less cancel delete discard erase clear send forever permanently as copy exit quit later now and or undo redo lock unlock import export upload download "+
        "monday tuesday wednesday thursday friday saturday sunday january february march april may june july august september october november december today tomorrow yesterday").Split(' ')];
    internal static bool Turns(string word)=>turns.Contains(word);
    internal static int Distance(string a,string b)=>Apart(a,b);
    static readonly HashSet<string> namedOnce=["Button","Hyperlink","CheckBox","RadioButton","TabItem","MenuItem","SplitButton","ComboBox","Edit"];
    internal static bool Alike(string role,string shown,string now){
        if(!namedOnce.Contains(role) || Pays(now) || PrivateName(now) || now.Length>100)return false;
        string a=Plain(Regex.Replace(shown,"['’]","")),b=Plain(Regex.Replace(now,"['’]",""));
        if(a.Length<3 || b.Length<3)return false;
        if(a==b || a.Replace(" ","")==b.Replace(" ",""))return true;
        string[] x=a.Split(' '),y=b.Split(' ');
        // "Week 11" and "Week 12" are two things.
        if(!x.Where(w=>w.Any(char.IsDigit)).SequenceEqual(y.Where(w=>w.Any(char.IsDigit))))return false;
        if(x.Except(y).Concat(y.Except(x)).Any(turns.Contains))return false;
        var (few,many)=x.Length<=y.Length?(x,y):(y,x);
        if(many.Length>few.Length)return many.Length-few.Length<=2 && few.All(many.Contains) && few.Any(w=>w.Length>2);
        var other=Enumerable.Range(0,x.Length).Where(i=>x[i]!=y[i]).ToArray();
        if(other.Length!=1)return false;
        var (from,to)=(x[other[0]],y[other[0]]);
        int least=Math.Min(from.Length,to.Length);
        // "Follow" and "Following", "Send" and "Sent": the second says that it was done.
        return least>=4 && from[0]==to[0] && !Regex.IsMatch(from+" "+to,@"^(\w+?)e? \1(?:e?d|t|ing)$|^(\w+?)(?:e?d|t|ing) \2e?$|^(\w+)[dt] \3[dt]$",Options) && Apart(from,to)<=(least>=7?2:1);
    }
    static int Apart(string a,string b){
        var row=Enumerable.Range(0,b.Length+1).ToArray();
        for(int i=1;i<=a.Length;i++){
            int before=row[0];row[0]=i;
            for(int j=1;j<=b.Length;j++){int up=row[j];row[j]=Math.Min(Math.Min(up,row[j-1])+1,before+(a[i-1]==b[j-1]?0:1));before=up;}
        }
        return row[^1];
    }
    // The small window that a step was shown in. Its title can hold a name, so only a number made from it is kept.
    internal const string Main="main";
    internal static string Box(string title)=>Hash("box "+Uncounted(title));

    internal static bool SearchField(string name)=>Regex.IsMatch(Plain(name),@"^(?:(?:type )?(?:here )?(?:to )?(?:search|find|filter)(?: .{1,40})?|.{1,30} search|buscar.*|rechercher.*|suchen?.*|zoeken.*|cerca.*|検索|搜索|搜尋|검색|поиск)$",Options);
    static string Quoted(string name)=>"“"+(name.Length>50?name[..49].TrimEnd()+"…":name)+"”";
    internal static string Say(ShownStep s)=>s.Do switch{
        JobDo.Press=>(s.Role is "ListItem" or "DataItem" or "TreeItem" or "RadioButton" or "TabItem"?"Choose ":"Press ")+Quoted(s.Name),
        JobDo.Open=>"Open "+Quoted(s.Name),
        JobDo.Set=>"Turn "+(s.On==true?"on ":"off ")+Quoted(s.Name),
        JobDo.Fill=>(s.Words==null?"Ask you what to put in ":"Type "+Quoted(s.Words)+" in ")+Field(s),
        JobDo.Key=>s.Name=="Enter"?"Press Enter"+(s.Place==""?"":" in "+Quoted(s.Place)):s.Name switch{
            "Ctrl+C"=>"Copy","Ctrl+X"=>"Cut","Ctrl+V"=>"Paste","Ctrl+A"=>"Select everything","Ctrl+S"=>"Save","Ctrl+F"=>"Open Find",
            "Ctrl+N"=>"Open a new window","Ctrl+T"=>"Open a new tab","Ctrl+P"=>"Open Print",_=>"Press "+s.Name},
        JobDo.Go=>"Go to "+Host(s.Site),
        JobDo.Show=>"Bring up "+s.AppName,
        JobDo.File=>File(s.File!),
        JobDo.Say=>char.ToUpperInvariant(s.Name[0])+s.Name[1..], // A request in plain words, in a routine.
        _=>s.Name.Length>0?"You: "+s.Name:"You do a private part"};
    internal static string Folder(string path)=>Quoted(path.TrimEnd('\\','/').Split('\\','/')[^1]);
    static string File(FileStep f){
        string it="the "+(f.Item==1?"":f.Item==2?"second ":f.Item==3?"third ":f.Item+"th ")+"file";
        return f.How switch{
            "rename"=>"Rename "+it+(f.New.Length>0?" to "+Quoted(NameShape.Part.Replace(f.New,"…")):", and ask you for the name"),
            "move"=>"Move "+it+" to "+Folder(f.To),"copy"=>"Copy "+it+" to "+Folder(f.To),"recycle"=>"Move "+it+" to the Recycle Bin",_=>"Open "+it};
    }
    internal static string Field(ShownStep s)=>s.Name.Length>0?Quoted(s.Name):"the text field";

    // Shown before saving and in the list. Numbers are the ones that questions use.
    internal static string List(ShownJob job)=>string.Join("\n",job.Steps.Select((s,i)=>
        $"{i+1}. {Say(s)}"+(s.Do is JobDo.Yours or JobDo.Go or JobDo.Show or JobDo.File or JobDo.Say || i>0 && job.Steps[i-1].App==s.App?"":" in "+s.AppName)));

    // A damaged or hand-made file must not bring in a step that recording would never write.
    internal static bool Valid(ShownJob? job)=>job!=null && job.Id!=Guid.Empty && JobPhrases.Name(job.Name)==job.Name &&
        job.Steps is {Count:>0 and <=MaxSteps} && (job.Also==null || job.Also.Count<=JobCall.MaxAlso && job.Also.All(n=>JobPhrases.Name(n)==n)) && job.Steps.All(Valid) && (job.Steps.All(s=>s.Do==JobDo.Say) || job.Steps.All(s=>s.Do!=JobDo.Say));
    static bool Valid(ShownStep? s)=>s!=null && Enum.IsDefined(s.Do) && s.App!=null && s.AppName!=null && s.Role!=null && s.Name!=null && s.Id!=null && s.Place!=null && s.Site!=null &&
        s.Name.Length<=300 && s.AppName.Length<=80 && (s.Words==null || s.Do==JobDo.Fill && Typeable(s.Words)) &&
        s.Mark!=null && (s.Mark=="" || Regex.IsMatch(s.Mark,"^[0-9a-f]{8}$")) && s.Box!=null && (s.Box is "" or Main || Regex.IsMatch(s.Box,"^[0-9a-f]{8}$")) && (s.Site=="" || Site(s.Site)) && (s.Do!=JobDo.Go || s.Site!="") && (s.Site=="" || s.Do is not (JobDo.Show or JobDo.Yours)) && (s.Do!=JobDo.Set || s.On!=null) &&
        (s.Do!=JobDo.Key || JobKeys.Names.Contains(s.Name)) && (s.Do is not (JobDo.Press or JobDo.Open or JobDo.Set) || s.Name.Trim().Length>0) &&
        (s.Do==JobDo.File)==(s.File!=null) && (s.File==null || Valid(s.File)) && s.Slot!=null && (s.Slot=="" || s.Do==JobDo.Fill && Regex.IsMatch(s.Slot,"^[a-z][a-z0-9_]{0,23}$")) && (!s.Starts || JobSlots.Uses(s.Name)) &&
        (s.Do!=JobDo.Say || s==new ShownStep(JobDo.Say,"","",Name:s.Name) && s.Name.Length>2 && s.Name.Trim()==s.Name && Typeable(s.Name) && !PrivateText(s.Name)) &&
        (s.Do switch{JobDo.Say or JobDo.Yours or JobDo.Key or JobDo.Show or JobDo.Go or JobDo.File=>true,JobDo.Fill=>!Private(s.Name) && !PrivateName(s.Name),_=>!PrivateName(s.Name)}) && !PrivateName(s.Place);
    // A job that was saved by an older version can hold an address that is shortened more by now.
    static bool Site(string site)=>Uri.TryCreate(site,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" && uri.UserInfo=="" && uri.Query=="" && uri.Fragment=="" && site.Length<=600;
    static bool Valid(FileStep f)=>f.How is "rename" or "move" or "copy" or "recycle" or "open" && f.Item is >0 and <=9 && f.At is {Length:<=400} && f.To is {Length:<=400} && f.From is {Length:<=300} && f.New is {Length:<=300} &&
        (f.How is "move" or "copy")==(f.To.Length>0) && (f.How=="rename" || f.From.Length+f.New.Length==0) && !f.New.Any(c=>char.IsControl(c) || "\\/:*?\"<>|".Contains(c));
    internal static bool Typeable(string words)=>words.Length is >0 and <=MaxWords && !Regex.IsMatch(words,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]");
}

// The only keys that are ever looked at while a job is shown. Letters are looked at only
// while Ctrl is down, so nothing that is typed can be seen here.
internal static class JobKeys{
    static readonly (string Name,int Code)[] ctrl=[("Ctrl+A",65),("Ctrl+C",67),("Ctrl+X",88),("Ctrl+V",86),("Ctrl+S",83),("Ctrl+F",70),("Ctrl+N",78),("Ctrl+T",84),("Ctrl+P",80)];
    internal static readonly string[] Names=["Enter",..ctrl.Select(k=>k.Name)];
    internal static int Code(string name)=>name=="Enter"?13:ctrl.First(k=>k.Name==name).Code;
    internal static string? Down(Func<int,bool> down){
        if(down(18) || down(91) || down(92))return null; // Alt, AltGr and the Windows key.
        if(!down(17))return !down(16) && down(13)?"Enter":null;
        if(down(16))return null;
        foreach(var key in ctrl)if(down(key.Code))return key.Name;
        return null;
    }
}

internal enum JobAsk{None,Watch,Done,Forget,Pause,Resume,Run,Unknown,List,Show,Delete,Rename,GoOn}
internal static class JobPhrases{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static string Words(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant(),@"['’]",""),@"[^\p{L}\p{M}\p{N}]+"," ").Trim();
    static string Request(string text){
        string q=Words(text);
        for(string before="";before!=q;){before=q;q=Regex.Replace(q,@"^(?:please|okay|ok|hey|so|now|then|just|godview|orbit|(?:can|could|would|will) you|i want you to|go ahead and) (?=.)|(?<=.) (?:please|now|for me|again|godview|thanks|thank you)$","",Options);}
        return q;
    }
    const string Tail=@"(?:(?: do| how i do| how to do)?(?: (?:this|it|that|something))?(?: (?:once|one time|and learn(?: it)?|and remember(?: it)?))?)";
    static readonly Regex Start=new(@"^(?:watch me|watch(?: and learn)? how i do|watch what i do|learn how i do|learn from me|let me show you how(?: i| to)? do|ill show you how(?: i| to)? do|show you once|let me show you once|learn this|learn this job|learn a (?:new )?job|record (?:this|a|my) job|record what i do|remember how i do)"+Tail+"$",Options);
    static readonly Regex StartNamed=new(@"^(?:watch me do|watch how i do|learn how i do|let me show you how (?:i|to) do|ill show you how (?:i|to) do|learn|record|remember how i do) (?:my |the )(?<name>.+? (?:job|routine))$",Options);

    // A name is what was said, without the words around it.
    internal static string? Name(string? said){
        string name=Regex.Replace((said??"").Trim().Trim('"','“','”','.','!','?',',',' '),@"\s+"," ");
        for(string before="";before!=name;){before=name;
            name=Regex.Replace(name,@"^(?:please |okay,? |um,? |uh,? |(?:you can )?(?:call|name|save) (?:it|this|that)(?: job)?(?: as)? |(?:its|it's|it’s|the name is|that's|that’s)(?: called)? |my |the )(?=\S)|(?<=\S) (?:job|routine|please)$","",Options).Trim(' ','"','“','”',',');}
        return name.Length is <2 or >JobRules.MaxName || name.Split(' ').Length>6 || Regex.IsMatch(name,@"[\p{Cc}\p{Cf}]") || Words(name).Length<2 ||
            Regex.IsMatch(Words(name),@"^(?:it|this|that|something|anything|job|yes|yeah|no|nope|okay|ok|done|last|same|new|good|great|nice)$") || JobRules.PrivateText(name)?null:name;
    }
    static string? Known(string said,IReadOnlyList<string> names){
        string key=Words(Name(said)??said);
        return names.FirstOrDefault(n=>Words(n)==key);
    }

    // No name and no job: "don't save anything", "I don't want to keep it", "throw it away".
    internal static bool Drops(string text){
        string q=Request(text);
        return Words(text)=="start again" || q.Split(' ').Length<=14 && Regex.IsMatch(q,@"\b(?:dont|do not|not|never|without|wont|cant|shouldnt|rather not|save|keep) (?:(?:want|you|to|have|need|ever|really|even|me|please|going) )*(?:sav(?:e|ing)|keep(?:ing)?(?! (?:watching|looking|recording|going))|stor(?:e|ing)|nothing|remember(?= it$))\b|"+
            @"^(?:no |oh |actually |sorry |never mind |stop )*(?:forget|discard|delete|scrap|erase|remove|throw(?: away)?|cancel|get rid of|drop|trash)(?: about)?(?: (?:it|this|that|everything|all(?: of it)?|(?:the |this |that )?(?:recording|job|whole thing|watching|learning)|what you saw))?(?: (?:away|all|me))?$|^start (?:over|again)$",Options);
    }
    // One to three plain words. Anything else may have been a remark, so it is asked about first.
    internal static bool PlainName(string name){
        string q=Words(name);
        return q.Split(' ').Length<=3 && !Regex.IsMatch(q,@"\b(?:i|im|its|this|that|these|it|you|me|we|dont|do|not|no|wait|what|whats|when|who|how|why|stop|stopping|cancel|undo|nothing|everything|all|never|nevermind|is|are|was|can|please|sorry|hang|hold|sec|second|look|watch|watching|done|continue|okay|yes|private|personal|secret|same|again|mind|know|maybe|later|something|thing|next|back|jobs?|open|close|hello|hey|thanks|discard|forget|delete|drop|search|disturb)\b|^(?:play|pause|mute|unmute|set|turn|start|scroll|read|remind|find|show|tell|call|click|press|go|volume|louder|quieter)\b",Options);
    }
    // Said while thinking, not something to type.
    internal static bool Hesitates(string text)=>Regex.IsMatch(Request(text),@"^(?:um+|uh+|er+|hmm+|well|wait|hold on|hang on|one (?:second|moment|minute)|(?:give me )?(?:a|one) (?:second|sec|moment|minute)|let me (?:think|see|check|look)(?: .*)?|i (?:dont|do not) know(?: yet)?|im not sure(?: yet)?|not sure|what|sorry|pardon|huh|what do you mean|i changed my mind|changed my mind|(?:wait|hold on|hang on) .{1,40}|never mind that)$",Options);

    internal static bool Orders(string text)=>Regex.IsMatch(Request(text),@"^(?:open|close|launch|play|pause|mute|unmute|stop|click|press|scroll|minimize|maximize|switch to|turn (?:on|off|up|down)|volume|go to|go back|search for|look up|show me|tell me|what(?:s| is| are| time)|whats|who is|where is|how do|can you|could you|remind me|set (?:a|the|an))\b",Options);

    // While a job is shown. Everything else that is said is left alone.
    internal static JobAsk Watching(string text){
        string q=Request(text);
        if(q.Length==0 || q.Split(' ').Length>14)return JobAsk.None;
        // A part that is private is left out. That is not a wish to throw all of it away.
        bool part=Regex.IsMatch(q,@"\b(?:part|bit|next|second|moment|minute|for now)\b",Options);
        if(!part && Drops(text))return JobAsk.Forget;
        if(Regex.IsMatch(q,@"^(?:im |i am |were |we are |all |thats |that is )?(?:all )?(?:done|finished|it|all)(?: (?:with (?:it|this|that|the job)|watching|recording|showing(?: you)?))?$|^(?:thats|that is|that was) (?:it|all|all of it|the end|everything|the job|the whole job|how i do it)(?: (?:im )?(?:done|finished))?$|^(?:finish|end|save)(?: (?:it|the job|this job|recording|watching))?$|^(?:you can |you may )?(?:stop|quit)(?: (?:watching|recording|learning))?(?: me| this| it)?$|^(?:job|all) (?:done|finished)$|^(?:the )?end of (?:the )?job$",Options) && q is not ("it" or "all"))return JobAsk.Done;
        if(!part && Regex.IsMatch(q,@"^(?:you can |you may )?(?:stop|quit|end|finish|turn off|no more) (?:the )?(?:watching|recording|learning)(?: me| my screen| this| it)?$|^(?:its|its all|its really|okay|done|and) (?:done|finished)$|^(?:thats )?enough$|^turn it off$",Options))return JobAsk.Done;
        // Anything that sounds private pauses it. Pausing too often costs one click, and too late can't be undone.
        if(Regex.IsMatch(q,@"^(?:pause|pause (?:it|this|that|for .*)|(?:pause|stop) (?:the )?(?:watching|recording|learning)(?: .*)?)$|\blook(?:ing)? (?:away|elsewhere|somewhere else|the other way)\b|\b(?:turn away|avert your eyes|(?:no|stop) peeking|close your eyes)\b|"+
            @"\b(?:private|personal|confidential|secret|passwords?|passcode|pin code|pincode|log in|sign in|credit card)\b|\b(?:dont|do not|stop|never|not) (?:\w+ )?(?:look|watch|record|learn|remember|save|keep|store)(?:ing)?\b(?! (?:the )?(?:music|video|song|movie|timer))",Options))return JobAsk.Pause;
        // "Look" alone is too easily said by somebody else.
        if(Regex.IsMatch(q,@"^(?:(?:you can |you may )(?:look|watch)(?: again| now)?|keep (?:watching|looking|recording)|(?:continue|resume|go on) (?:watching|looking|recording))$",Options) || Regex.IsMatch(Words(text),@"\b(?:look|watch) again\b") && q is "look" or "watch")return JobAsk.Resume;
        return JobAsk.None;
    }

    // Cheap, so that the saved names are read only for words that could be about a job.
    internal static bool Maybe(string text)=>Regex.IsMatch(text,@"\b(?:jobs?|routine|same|watch|learn|record|remember|show|do|redo|repeat|perform|again|(?:now|once more|one more time)(?=,? (?:but )?(?:with|for)\b))\b",Options);
    internal static (JobAsk Ask,string Name,string To) Read(string text,IReadOnlyList<string> names){
        string q=Request(text);
        if(q.Length==0 || q.Length>160)return (JobAsk.None,"","");
        if(StartNamed.Match(q) is {Success:true} named)return (JobAsk.Watch,Name(named.Groups["name"].Value)??"","");
        if(Start.IsMatch(q))return (JobAsk.Watch,"","");
        if(Regex.IsMatch(q,@"^(?:what|which) jobs (?:do you know|have you learned|have i (?:shown|taught)(?: you)?|can you do)$|^(?:show|list|open|manage|edit)(?: me)? (?:all )?(?:my|the|your) (?:saved |learned )?jobs$|^my jobs$",Options))return (JobAsk.List,"","");
        var m=Regex.Match(q,@"^(?:show|show me|open|edit|change|explain|whats in|what is in|what are the steps (?:of|in)) (?:my |the )?(?<name>.+?) job$",Options);
        if(m.Success && Known(m.Groups["name"].Value,names) is {} shown)return (JobAsk.Show,shown,"");
        m=Regex.Match(q,@"^(?:delete|forget|remove|erase) (?:my |the )?(?<name>.+?) job$",Options);
        if(m.Success && Known(m.Groups["name"].Value,names) is {} gone)return (JobAsk.Delete,gone,"");
        m=Regex.Match(q,@"^rename (?:my |the )?(?<name>.+?) job (?:to|as) (?<to>.+)$",Options);
        if(m.Success && Known(m.Groups["name"].Value,names) is {} old)return (JobAsk.Rename,old,m.Groups["to"].Value);
        m=Regex.Match(q,@"^(?:continue|resume|go on with|carry on with|finish) (?:with )?(?:my |the )?(?:(?<name>.+?) )?job$",Options);
        if(m.Success)return (JobAsk.GoOn,m.Groups["name"].Success?Known(m.Groups["name"].Value,names)??m.Groups["name"].Value:"","");
        m=Regex.Match(q,@"^(?<verb>do|run|repeat|redo|start|start doing|perform|play back) (?:my |the )?(?<name>.+?)(?<job> (?:job|routine))?$",Options);
        if(!m.Success)return (JobAsk.None,"","");
        string said=m.Groups["name"].Value;
        bool asJob=m.Groups["job"].Success;
        // A job called "music" must not take "start the music" away from the player.
        // "Repeat the email" asks to hear it once more.
        if(Known(said,names) is {} known && (asJob || m.Groups["verb"].Value is "do" or "redo"))return (JobAsk.Run,known,"");
        return asJob && m.Groups["verb"].Value is "do" or "redo" or "repeat" or "perform" && Regex.IsMatch(q,@"^\w+ (?:my|the) ")?(JobAsk.Unknown,said,""):(JobAsk.None,"","");
    }

    internal static bool SaysGoOn(string text)=>Regex.IsMatch(Request(text),@"^(?:continue|go on|carry on|keep going|next|next step|skip|skip (?:it|this|that|this step)|im done|i am done|done|i did it|i did|did it|finished|its done|ready|im ready|resume)$",Options);
    internal static bool SaysAgain(string text)=>Regex.IsMatch(Request(text),@"^(?:try|try it|try that|do it|do that|look|check)(?: one more time| once more)?$|^retry$",Options) && Regex.IsMatch(Words(text),@"\b(?:again|retry|try|once more|one more time|check)\b");
    internal static bool SaysLeaveEmpty(string text)=>Regex.IsMatch(Request(text),@"^(?:skip|skip (?:it|this|that|this step)|leave (?:it|that) (?:empty|blank|alone)|nothing|leave it)$",Options);
    // Keeping the words that were typed is the person's choice, and asking is the answer to anything unclear.
    internal static bool SaysKeep(string text)=>Regex.IsMatch(Request(text),@"^(?:yes )?(?:keep|save|remember|use) (?:them|the words|those words|the same words|those|it|the same)(?: (?:every|each) time)?$|^(?:always )?(?:the )?same(?: words| every time| each time)?$|^keep$",Options);
    internal static bool SaysAsk(string text)=>Regex.IsMatch(Request(text),@"^(?:no )?(?:ask|ask me)(?: (?:every|each) time)?$|^(?:they|it) changes?$|^dont keep (?:them|it)$|^(?:different|differs)(?: (?:every|each) time)?$",Options);
}
