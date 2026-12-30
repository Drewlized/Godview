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
internal sealed record JobStep(JobDo Do,string App,string AppName,string Role="",string Name="",string Id="",
    string Place="",string? Words=null,bool? On=null,string Site="",FileStep? File=null,string Slot="",bool Starts=false);
internal sealed record ShownJob(Guid Id,string Name,DateTimeOffset Saved,List<JobStep> Steps);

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

    // Paying is always left to the person, also when they showed it.
    internal static bool Pays(string label)=>Regex.IsMatch(Plain(label),@"^(?:buy|buy it|buy now|buy .*|pay|pay now|pay .*|purchase|purchase .*|order now|place (?:the |my |your )?order|complete (?:the |my |your )?(?:order|purchase|payment)|check ?out|proceed to checkout|donate.*|subscribe(?: now)?|bid|place bid|transfer|send money|confirm (?:the |my |your )?(?:payment|purchase|order)|comprar.*|pagar.*|acheter.*|payer.*|kaufen|jetzt kaufen|bezahlen|zahlungspflichtig bestellen|kopen|betalen|acquista|paga|購入|支払う|购买|支付|구매|결제|купить|оплатить)$",Options);

    // Keeps where a page is, never what was asked of it.
    internal static string Address(string? url){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo!="" || uri.Host=="")return "";
        string path=Regex.IsMatch(uri.AbsolutePath,@"(?i)reset|token|verif|confirm|activat|invit|magic|session|signature|unsubscribe") || uri.AbsolutePath.Length>300?"/":uri.AbsolutePath;
        return uri.GetLeftPart(UriPartial.Authority)+path;
    }
    internal static string Host(string address){
        string host=Uri.TryCreate(address,UriKind.Absolute,out var uri)?uri.Host.ToLowerInvariant():"";
        return host.StartsWith("www.",StringComparison.Ordinal)?host[4..]:host;
    }
    // Signing in and paying are never learned, wherever the button is.
    internal static bool PrivatePage(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" &&
        Regex.IsMatch(uri.Host+uri.AbsolutePath,@"(?i)^(?:accounts?|login|signin|auth|sso|id|idp|pay|payments?|checkout|secure\d*|banking|online-?banking)\.|(?:^|[/._-])(?:log-?in|sign-?in|sign-?up|signon|auth(?:enticate|orize)?|oauth2?|sso|2fa|mfa|otp|password|checkout|payments?|billing|wallet)(?:$|[/._-])|\bpaypal\.|\bstripe\.com|\bklarna\.");
    internal static bool WebSearch(string address)=>Regex.IsMatch(address,@"(?i)^https?://(?:www\.)?(?:google\.[a-z.]+/search|bing\.com/search|duckduckgo\.com/?$|search\.yahoo\.com/|ecosia\.org/search|startpage\.com/)");

    // A control inside a page is only used on the site where it was shown.
    internal static string Origin(string address)=>Uri.TryCreate(address,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https"?uri.GetLeftPart(UriPartial.Authority)+"/":"";
    internal static bool OnSite(JobStep step,string address)=>step.Site.Length==0 || (step.Do==JobDo.Go?Address(address)==step.Site:Host(address)==Host(step.Site));

    // A row that holds what someone wrote, such as a message in a list, or a link named by its address.
    // Its name is content, not a name, and it is another one the next time.
    internal static bool Content(string role,string name)=>Regex.IsMatch(name,@"(?i)\b(?:https?://|www\.)\S") ||
        role is "ListItem" or "DataItem" or "TreeItem" && (name.Trim().Length>60 || Regex.IsMatch(name,@"\b(?:from|subject|received|sent|unread)\b.*\b(?:subject|received|sent)\b",Options));

    // "Inbox (3)" and "Inbox (12)" are the same control. "Week 11" and "Week 12" are not, and
    // "Report (1)" and "Report (2)" are two files. So only names that count something new are shortened.
    internal static string Uncounted(string name)=>Exact(Regex.Replace(name,@"(?<=^\s*(?:inbox|drafts?|spam|junk(?: e?-?mail)?|sent|outbox|trash|archive|updates|promotions|social|forums|all mail|unread|notifications?|messages?|chats?|comments?|requests?|activity|mentions?|tasks?|mail))\s*(?:\(\d[\d.,+]*\)|\[\d[\d.,+]*\])\s*$|\s*(?:[,–-]?\s*\d[\d.,+]* (?:unread|new|notifications?|items?|messages?)(?: \p{L}+)?)\s*$","",Options));

    // Differences in case, spaces and an ending such as "…" don't matter. Any other sign can be the whole name.
    internal static string Exact(string name)=>Regex.Replace(name,@"\s+"," ").Trim(' ','…','.',':').ToLowerInvariant();
    internal static bool SamePlace(string taught,string now)=>Plain(taught)==Plain(now) || Uncounted(taught)==Uncounted(now);
    // The one control that a step means. -1: none. -2: more than one, and nothing tells them apart.
    internal static int Pick(JobStep step,IReadOnlyList<(string Role,string Name,string Id)> seen,Func<int,string> place){
        string name=Exact(step.Name),bare=Uncounted(step.Name);
        var all=Enumerable.Range(0,seen.Count).Where(i=>seen[i].Role==step.Role).ToArray();
        var fit=all.Where(i=>seen[i].Name.Trim()==step.Name.Trim()).ToArray();
        if(step.Starts)fit=name.Length<2?[]:all.Where(i=>Regex.IsMatch(Exact(seen[i].Name),"^"+Regex.Escape(name)+@"(?![\p{L}\p{M}\p{N}])")).ToArray() is {Length:>0} words?words:all.Where(i=>Exact(seen[i].Name).StartsWith(name,StringComparison.Ordinal)).ToArray();
        else if(fit.Length==0 && name.Length>0)fit=all.Where(i=>Exact(seen[i].Name)==name).ToArray();
        if(fit.Length==0 && bare.Length>0 && step.Do!=JobDo.Open && !step.Starts)fit=all.Where(i=>Uncounted(seen[i].Name)==bare).ToArray();
        if(fit.Length>1 && step.Id.Length>0 && fit.Where(i=>seen[i].Id==step.Id).ToArray() is {Length:>0} same)fit=same;
        if(fit.Length>1 && step.Place.Length>0)fit=fit.Where(i=>SamePlace(step.Place,place(i))).ToArray() is {Length:>0} near?near:fit;
        return fit.Length==1?fit[0]:fit.Length==0?-1:-2;
    }

    internal static bool SearchField(string name)=>Regex.IsMatch(Plain(name),@"^(?:(?:type )?(?:here )?(?:to )?(?:search|find|filter)(?: .{1,40})?|.{1,30} search|buscar.*|rechercher.*|suchen?.*|zoeken.*|cerca.*|検索|搜索|搜尋|검색|поиск)$",Options);
    static string Quoted(string name)=>"“"+(name.Length>50?name[..49].TrimEnd()+"…":name)+"”";
    internal static string Say(JobStep s)=>s.Do switch{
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
    internal static string Field(JobStep s)=>s.Name.Length>0?Quoted(s.Name):"the text field";

    // Shown before saving and in the list. Numbers are the ones that questions use.
    internal static string List(ShownJob job)=>string.Join("\n",job.Steps.Select((s,i)=>
        $"{i+1}. {Say(s)}"+(s.Do is JobDo.Yours or JobDo.Go or JobDo.Show or JobDo.File or JobDo.Say || i>0 && job.Steps[i-1].App==s.App?"":" in "+s.AppName)));

    // A damaged or hand-made file must not bring in a step that recording would never write.
    internal static bool Valid(ShownJob? job)=>job!=null && job.Id!=Guid.Empty && JobPhrases.Name(job.Name)==job.Name &&
        job.Steps is {Count:>0 and <=MaxSteps} && job.Steps.All(Valid) && (job.Steps.All(s=>s.Do==JobDo.Say) || job.Steps.All(s=>s.Do!=JobDo.Say));
    static bool Valid(JobStep? s)=>s!=null && Enum.IsDefined(s.Do) && s.App!=null && s.AppName!=null && s.Role!=null && s.Name!=null && s.Id!=null && s.Place!=null && s.Site!=null &&
        s.Name.Length<=300 && s.AppName.Length<=80 && (s.Words==null || s.Do==JobDo.Fill && Typeable(s.Words)) &&
        (s.Site=="" || Address(s.Site)==s.Site) && (s.Do!=JobDo.Go || s.Site!="") && (s.Site=="" || s.Do is not (JobDo.Show or JobDo.Yours)) && (s.Do!=JobDo.Set || s.On!=null) &&
        (s.Do!=JobDo.Key || JobKeys.Names.Contains(s.Name)) && (s.Do is not (JobDo.Press or JobDo.Open or JobDo.Set) || s.Name.Trim().Length>0) &&
        (s.Do==JobDo.File)==(s.File!=null) && (s.File==null || Valid(s.File)) && s.Slot!=null && (s.Slot=="" || s.Do==JobDo.Fill && Regex.IsMatch(s.Slot,"^[a-z][a-z0-9_]{0,23}$")) && (!s.Starts || JobSlots.Uses(s.Name)) &&
        (s.Do!=JobDo.Say || s==new JobStep(JobDo.Say,"","",Name:s.Name) && s.Name.Length>2 && s.Name.Trim()==s.Name && Typeable(s.Name) && !PrivateText(s.Name)) &&
        (s.Do switch{JobDo.Say or JobDo.Yours or JobDo.Key or JobDo.Show or JobDo.Go or JobDo.File=>true,JobDo.Fill=>!Private(s.Name) && !PrivateName(s.Name),_=>!PrivateName(s.Name)}) && !PrivateName(s.Place);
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

    // While a job is shown. Everything else that is said is left alone.
    internal static JobAsk Watching(string text){
        string q=Request(text);
        if(Regex.IsMatch(q,@"^(?:im |i am |were |we are |all |thats |that is )?(?:all )?(?:done|finished|it|all)(?: (?:with (?:it|this|that|the job)|watching|recording|showing(?: you)?))?$|^(?:thats|that is|that was) (?:it|all|all of it|the end|everything|the job|the whole job|how i do it)(?: (?:im )?(?:done|finished))?$|^(?:finish|end|save)(?: (?:it|the job|this job|recording|watching))?$|^(?:you can |you may )?(?:stop|quit)(?: (?:watching|recording|learning))?(?: me| this| it)?$|^(?:job|all) (?:done|finished)$|^(?:the )?end of (?:the )?job$",Options) && q is not ("it" or "all"))return JobAsk.Done;
        if(Regex.IsMatch(q,@"^(?:forget|discard|delete|scrap)(?: about)? (?:it|this|that|the recording|this job)$|^cancel(?: the)? (?:watching|recording|learning|job)(?: me)?$|^dont (?:save|keep) (?:it|this|that)$",Options))return JobAsk.Forget;
        if(Regex.IsMatch(q,@"^(?:look away|(?:dont|do not) (?:look|watch|record|learn)(?: (?:at )?(?:this|that|it|now|me))?(?: (?:part|bit|one))?|stop looking|close your eyes|pause|private|this is private|thats private|(?:pause|stop) (?:watching|recording) for a (?:moment|second|minute)|pause (?:watching|recording)|this part is private)$",Options))return JobAsk.Pause;
        if(Regex.IsMatch(q,@"^(?:look again|(?:you can )?(?:look|watch)(?: again)?|keep watching|continue watching|resume watching|resume recording|go on watching)$",Options))return JobAsk.Resume;
        return JobAsk.None;
    }

    // Cheap, so that the saved names are read only for words that could be about a job.
    internal static bool Maybe(string text)=>Regex.IsMatch(text,@"\b(?:jobs?|routine|same|watch|learn|record|remember|show|do|redo|repeat|perform)\b",Options);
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
        if(Known(said,names) is {} known && (asJob || m.Groups["verb"].Value is "do" or "redo" or "repeat" or "perform"))return (JobAsk.Run,known,"");
        return asJob && m.Groups["verb"].Value is "do" or "redo" or "repeat" or "perform" && Regex.IsMatch(q,@"^\w+ (?:my|the) ")?(JobAsk.Unknown,said,""):(JobAsk.None,"","");
    }

    internal static bool SaysGoOn(string text)=>Regex.IsMatch(Request(text),@"^(?:continue|go on|carry on|keep going|next|next step|skip|skip (?:it|this|that|this step)|im done|i am done|done|i did it|i did|did it|finished|its done|ready|im ready|resume)$",Options);
    internal static bool SaysAgain(string text)=>Regex.IsMatch(Request(text),@"^(?:try|try it|try that|do it|do that|look|check)(?: one more time| once more)?$|^retry$",Options) && Regex.IsMatch(Words(text),@"\b(?:again|retry|try|once more|one more time|check)\b");
    internal static bool SaysLeaveEmpty(string text)=>Regex.IsMatch(Request(text),@"^(?:skip|skip (?:it|this|that|this step)|leave (?:it|that) (?:empty|blank|alone)|nothing|leave it)$",Options);
    // Keeping the words that were typed is the person's choice, and asking is the answer to anything unclear.
    internal static bool SaysKeep(string text)=>Regex.IsMatch(Request(text),@"^(?:yes )?(?:keep|save|remember|use) (?:them|the words|those words|the same words|those|it|the same)(?: (?:every|each) time)?$|^(?:always )?(?:the )?same(?: words| every time| each time)?$|^keep$",Options);
    internal static bool SaysAsk(string text)=>Regex.IsMatch(Request(text),@"^(?:no )?(?:ask|ask me)(?: (?:every|each) time)?$|^(?:they|it) changes?$|^dont keep (?:them|it)$|^(?:different|differs)(?: (?:every|each) time)?$",Options);
}
