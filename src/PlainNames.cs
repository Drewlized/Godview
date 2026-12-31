using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;
// "Click the orange button", with one button named Orange, got the question "Orange?" every time:
// a button whose name the rules did not know as harmless always asked first. This file knows more
// names, and it reads the window before it trusts one. A press needs no question when
//   - the person said the button's whole name, and no other control carries those words,
//   - every word of the name is on the list below: words for a thing, a place, a time, a colour or
//     a look, and a few verbs that only show, find or choose,
//   - the whole window was read, in a language this file can read,
//   - and nothing points to money, a message, a call, a secret, signing in, sharing, deleting,
//     installing, signing, a device or a change: not what the button sits in, not the words on or
//     beside it, not a control beside it, not the title, the address or the program, and no other
//     word the window shows.
// Everything else keeps its question. The rule reads plain words only, so it runs on lists of real
// and made-up windows without Windows (tests/plain-names). PlainNameWindow.cs fills in the scene.
public static partial class Desktop{
    internal sealed class PlainScene{
        public string Kind="Button",Name="",Goal="",Title="",Address="",Program="",Extra="";   // Extra: its tooltip and status.
        public bool Secret;     // The window holds a password field.
        public bool Dialog;     // The window belongs to another window, or shows a dialog.
        public bool Whole=true; // The look reached every part of the window.
        public bool Busy;       // The window shows a progress bar.
        public bool Toggle;     // It is a check mark: a press switches it.
        public List<string> Opened=new();   // An entry of a menu or ribbon: what is open above it, such as "View" and "Sort by".
        public List<string> Around=new();   // The names of what the button sits in: a group, a pane, a row, a dialog.
        public List<string> Ids=new();      // The ids an app gave the button and what it sits in: "btnPlaceOrder", "checkout-form".
        public List<string> Labels=new();   // Words on the button or touching its neighbourhood.
        public List<string> Beside=new();   // The names of the controls that touch it.
        public List<string> Captions=new(); // Every other text the window shows, and the names of its groups and pictures.
        public List<string> Names=new();    // The names of all other controls, also the ones that are off.
        public List<string> Fields=new();   // The names of the fields one can type into.
        // The same three from the second read of the whole window, also what can't be seen. They can raise a question.
        // They are never a sign of what a choice is for, and they don't hide that only one field is in sight.
        public List<string> RestCaptions=new(),RestNames=new(),RestFields=new();
    }
    const RegexOptions plainOptions=RegexOptions.CultureInvariant|RegexOptions.Compiled;
    static Regex PlainRule(string words)=>new(@"\b(?:"+words+@")\b",plainOptions);
    static HashSet<string> PlainSet(params string[] lists)=>new(lists.SelectMany(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries)),StringComparer.Ordinal);

    // A word is here for one reason: a button named with it shows, opens or picks something, or changes
    // how something looks. A word that can also mean doing something to a file, to money, to a message,
    // to a device or to another person is left out, however common it is: no "now", "later", "always",
    // "full", "quick", "standard", "default", "new", "open", "add", "copy", "go", "type", "star", "heart",
    // "story", "card", "people", "camera", "cloud", "book", "video", "audio", "screen", "watch" or "listen".
    static readonly HashSet<string> plainWords=PlainSet(
        // Colours.
        "red orange yellow green blue purple violet pink brown black white gray grey cyan magenta teal turquoise indigo maroon navy olive lime beige tan coral salmon crimson lavender lilac mint peach ivory amber aqua azure khaki color colour colors colours shade shades tint tone tones hue saturation brightness contrast opacity transparency gradient gradients palette palettes swatch swatches rainbow pastel grayscale greyscale monochrome sepia accent",
        // Sizes, shapes, places on the page and looks.
        "small medium large tiny huge big little mini tall wide narrow thin thick light dark bright dim soft warm cool flat round rounded square circle circular triangle rectangle oval ellipse curve curves arrow arrows polygon hexagon shape shapes dot dots dashed dotted solid striped outline outlines border borders shadow shadows frame frames corner corners margin margins spacing padding width height size sizes scale ratio angle depth thickness left right center centre centered middle top bottom upper lower inner outer horizontal vertical diagonal portrait landscape front side above below first last normal regular classic modern simple plain basic compact comfortable cozy dense spacious low high lowest highest slow fast slower faster quiet loud ascending descending alphabetical alphabetically numeric numerical chronological natural even odd equal primary secondary main quality",
        // Ways to set words on a page.
        "bold italic italics underline underlined strikethrough superscript subscript align aligned alignment justify justified indent indentation wrap gridlines ruler rulers guide guides shading effect effects animation animations transition transitions",
        // Parts of a document.
        "text font fonts typeface letter letters word words sentence sentences paragraph paragraphs line lines page pages section sections chapter chapters heading headings title titles subtitle subtitles caption captions header headers footer footers footnote footnotes endnote endnotes column columns row rows cell cells table tables list lists bullet bullets number numbers numbering index contents summary abstract glossary bibliography reference references citation citations note notes comments symbol symbols character characters equation equations formula formulas function functions chart charts graph graphs diagram diagrams picture pictures image images photo photos figure figures drawing drawings sketch icon icons logo watermark background backgrounds foreground cover theme themes style styles template templates layout layouts design designs formatting slide slides presentation presentations books",
        // Parts of an app.
        "language languages dictionary thesaurus spelling grammar translation document documents file files folder folders name names date dates time times field fields object objects item items element elements property properties attribute attributes value values option options setting settings preference preferences parameter parameters detail details info information content source sources plugin plugins extension extensions tool tools toolbar toolbars menu menus panel panels pane panes sidebar window windows tab tabs screens display view views mode modes level levels layer layers group groups category categories kind status state progress result results output input history version versions revision revisions statistic statistics stats count counts average bar bars area navigation feature features filter filters apps system selection author menubar tracking completion widget widgets",
        // Places in an app and things to read or watch.
        "desktop taskbar library libraries gallery galleries album albums collection collections workspace workspaces project projects task tasks calendar calendars agenda timeline dashboard overview explorer browser viewer reader editor player calculator clock timer stopwatch world map maps globe route routes directions places traffic transit weather forecast forecasts radar satellite terrain street streets city cities news sports sport science technology tech nature fashion art arts music movies film films television shows series episodes podcasts radio videos reading magazine magazines comics games puzzle puzzles kids family education learning courses lessons geography animals pets garden gardening culture entertainment lifestyle local national international politics opinion environment climate space astronomy help about faq tutorial tutorials manual documentation docs tips hints examples samples shortcuts keyboard mouse welcome introduction tour privacy accessibility safety blog blogs topics trending popular featured favorites highlights headlines articles article trailer trailers avatar avatars wind humidity temperature pressure pollen sunrise sunset moon sun sky rain snow",
        // Times.
        "today tomorrow yesterday day days week weeks month months year years hour hours minute minutes second seconds daily weekly monthly yearly hourly morning afternoon evening night midnight noon weekday weekdays weekend weekends monday tuesday wednesday thursday friday saturday sunday january february march april may june july august september october november december spring summer autumn winter season seasons recent upcoming past future earlier older newer oldest newest latest",
        // Verbs that only show, find or choose. The press opens or shows something and commits nothing.
        "show browse choose select find search look view preview explore discover navigate locate compare count calculate translate customize customise configure personalize personalise zoom scroll jump fold unfold expand collapse edit");
    // Small words that may stand between them. A name needs at least one word from the list above. "To", "from",
    // "with" and "on" are not here: "Photos to Album" moves something, and "Tracking on" switches something.
    static readonly HashSet<string> plainGlue=PlainSet("the a an of in by for at all more other others another each every both only also this that these those current selected entire whole same different next previous automatic auto manual up down");

    // These names say which one, and not of what: "Large" can be a letter size or a pizza, "Morning" a part of the
    // day or a dose, "Blue" a pen or an answer. Alone they are pressed only where the window says that it is about
    // looks or about a calendar. Without such a sign the question stays.
    static readonly HashSet<string> choiceColours=PlainSet("red orange yellow green blue purple violet pink brown black white gray grey cyan magenta teal turquoise indigo maroon navy olive lime beige tan coral salmon crimson lavender lilac mint peach ivory amber aqua azure khaki rainbow pastel accent");
    static readonly HashSet<string> choiceLooks=PlainSet("small medium large tiny huge big little mini tall wide narrow thin thick light dark bright dim soft warm cool flat round rounded square circle circular triangle rectangle oval ellipse curve curves arrow arrows polygon hexagon dot dots dashed dotted solid striped outline outlines shadow shadows corner corners width height size sizes scale ratio angle depth thickness left right center centre centered middle top bottom upper lower inner outer horizontal vertical diagonal portrait landscape front side above below first last normal regular classic modern simple plain basic compact comfortable cozy dense spacious low high lowest highest slow fast slower faster quiet loud ascending descending alphabetical numeric numerical natural even odd equal primary secondary main quality");
    static readonly HashSet<string> choiceTimes=PlainSet("today tomorrow yesterday day days week weeks month months year years hour hours minute minutes second seconds daily weekly monthly yearly hourly morning afternoon evening night midnight noon weekday weekdays weekend weekends monday tuesday wednesday thursday friday saturday sunday january february march april may june july august september october november december spring summer autumn winter season seasons recent upcoming past future earlier older newer oldest newest latest");
    const string lookSigns=@"theme|themes|appearance|highlight(?:er| colou?r)|shading|fonts?|wallpaper|brush(?:es)?|palettes?|swatch(?:es)?";
    static readonly Regex colourSign=PlainRule(@"colou?rs?|pen|ink|background|foreground|fill|outline|"+lookSigns);
    // Not "Line up" and "Page up": every classic scroll bar has buttons with these names.
    static readonly Regex lookSign=PlainRule(@"(?:text|font|letter|icon|page|paper|image|picture|line|pen|preview|thumbnail) (?:size|width|height)|zoom|orientation|margins?|page (?:setup|layout|view)|layout|align\w*|line spacing|paragraph|outline|gridlines|borders?|shapes?|contrast|sort(?:ed|ing)? by|"+lookSigns);
    static readonly Regex timeSign=PlainRule(@"calendars?|agenda|timeline|statistics|stats|charts?|graphs?|forecasts?|weather|trends?|analytics");
    /// <summary>The name is only a colour, a size, a place or a time, and nothing in the window says of what.</summary>
    internal static bool ChoiceWithoutSign(PlainScene s){
        var parts=Words(s.Name).Split(' ').Where(p=>!plainGlue.Contains(p) || choiceLooks.Contains(p)).ToArray();
        if(parts.Length==0 || parts.Any(p=>!choiceColours.Contains(p) && !choiceLooks.Contains(p) && !choiceTimes.Contains(p)))return false;
        // "Dark blue" needs one sign, and "Dark" alone can be a colour or a look.
        bool colour=parts.Any(choiceColours.Contains),look=parts.Any(choiceLooks.Contains),time=parts.Any(choiceTimes.Contains);
        var said=s.Around.Concat(s.Labels).Concat(s.Captions).Concat(s.Names).Append(s.Title).Append(s.Extra).Select(PlainFlat).ToArray();
        return time?!said.Any(t=>timeSign.IsMatch(t)):!said.Any(t=>(colour || look) && colourSign.IsMatch(t) && (colour || Regex.IsMatch(t,lookSigns)) || look && lookSign.IsMatch(t));
    }

    // Not a name alone. "Select" and "Choose" alone finish a choice, and with a thing after them they open one:
    // "Select color". "Text" alone can send one. "Icon" or "Image" alone is what an app calls a button it gave no name.
    static readonly HashSet<string> plainAlone=new(StringComparer.Ordinal){"select","choose","top up","text","icon","image","picture","logo","symbol","figure","photo","avatar","item","element","object","field","value","name","content","kind","state"};
    // Plain words that make a command together: "Time in", "Text the group", "List this item", "Scale down", "Choose this option".
    static readonly Regex plainCommand=new(@"^(?:(?:time|count|page) in|(?:text|page) (?:the|this|that|these|those|an?|all|every|each|for|other|others|help|group|groups|family|kids|author|editor|player|reader)(?!.* (?:colou?rs?|sizes?|fonts?|styles?|layouts?|width|height|view|settings|options|properties)$)\b.*|list (?:the |this |that |these |those |an? |all |for |other |selected |current )*(?:items?|objects?|articles?|books?|games?|all)|feature (?:the|this|that|an?|all)\b.*|feature (?:project|article|item|video|photo)|(?:choose|select) (?:this|that|the current|current)\b.*|(?!(?:line|lines|page|row|column|paragraph|section|arrow|scroll|look) ).* (?:up|down)|fold)$",plainOptions);
    // The whole name in plain words: one to six of them, at least one that names something.
    internal static bool HarmlessName(string label){
        string name=Words(label);
        if(name.Length<3 || name.Length>48)return false;
        if(plainAlone.Contains(name) || plainCommand.IsMatch(name))return false;
        var parts=name.Split(' ');
        if(parts.Length>6)return false;
        bool names=false;
        foreach(var part in parts){
            if(plainWords.Contains(part))names=true;
            else if(!plainGlue.Contains(part))return false;
        }
        // "Text all" sends and "Clock in" starts paid time: a small word can turn a thing into an action.
        if(name.StartsWith("clock ",StringComparison.Ordinal) || plainAlone.Contains(string.Join(' ',parts.Where(p=>!plainGlue.Contains(p)))))return false;
        return names;
    }
    // The person asked for a press, in plain words, and said the button's whole name.
    internal static bool SaidWholeName(string goal,string label){
        string name=ControlName(label);
        return name.Length>0 && !Intent.IsDiscussion(goal) && !Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t)\b") && DirectLabel(goal)==name;
    }

    // What a word in the window can point to. The lists are wide on purpose: a word that only
    // sounds like a risk ("call stack", "tip of the day") costs one question, a missed one costs a press.
    static readonly Regex plainAmount=new(@"\p{Sc}\s?\d|\d\s?\p{Sc}|\d\s?(?:kč|usd|eur|gbp|chf|cad|aud|jpy|cny|inr|sek|nok|dkk|pln|brl|mxn|dollars?|euros?|cents?|pounds?|bucks?)\b|\b(?:usd|eur|gbp|chf|cad|aud|jpy|cny|inr|sek|nok|dkk|pln|brl|mxn|r\$|kr|zł)\s?\d|\d\s?% ?(?:off|discount)|(?<![\d.,])\d{1,5}[.,]\d{2}(?![\d.,])",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase|RegexOptions.Compiled);
    static readonly Regex plainPhone=new(@"\+\d[\d\s().-]{7,}\d|\(\d{3}\)\s?\d{3}[\s.-]\d{4}|\b\d{3}[\s.-]\d{3}[\s.-]\d{4}\b",plainOptions);
    const string moneyWords=@"buy|buys|buying|bought|purchas\w*|checkout|check out|cart|basket|shopping bag|add to bag|pay|pays|paying|paid|payment\w*|payable|payee|payout\w*|price\w*|pricing|cost|costs|fee|fees|charge|charges|charged|billing|billed|bill|bills|invoice\w*|receipt\w*|subscri\w+|membership\w*|upgrad\w+|premium|donat\w+|bid|bids|bidding|bet|bets|betting|wager\w*|stake\w*|odds|deposit\w*|withdraw\w*|transfer\w*|wallet\w*|bank\w*|credit|credits|debit|card number|cardholder|cvv|cvc|iban|coupon\w*|promo\w*|voucher\w*|gift card\w*|refund\w*|shipping|delivery|deliver\w*|in stock|out of stock|sold out|discount\w*|sale|sales|deal|deals|offer|offers|shop|shops|shopping|store|stores|market\w*|listing\w*|sell|sells|selling|seller\w*|sold|rent|rental\w*|loan\w*|invest\w*|trade|trades|trading|trader\w*|stock|stocks|crypto\w*|bitcoin|cash|money|coin|coins|gem|gems|total|subtotal|balance|tax|taxes|tip|gratuity|fare|fares|ticket|tickets|plan|plans|tier|tiers|qty|quantity|casino|roulette|poker|blackjack|jackpot|gambl\w+|lottery|lotto|raffle|chips|spin|spins|warenkorb|kasse|preis|bestellung|panier|commander|commande|prix|carrito|cesta|precio|pedido|carrello|prezzo|ordine|winkelwagen|prijs|bestelling|koszyk|sepet|fiyat|keranjang|harga|kundvagn|varukorg|handlekurv|(?<!sort |tab |display |reading |alphabetical |ascending |descending |reverse |in |page |layer |stacking |draw |byte |word |column |row |boot )orders?(?! by| of)|reorder\w*|ordered|ordering|buy again|booking\w*|booked|book now|book a|reserv\w+|appointment\w*|free trial|per month|per year|a month|a year|amazon|ebay|paypal|etsy|aliexpress|walmart|venmo|klarna";
    const string sendingWords=@"send|sends|sending|sent|resend|submit\w*|post|posts|posted|posting|publish\w*|reply|replies|replied|replying|compose\w*|e ?mail\w*|mail|mails|mailbox|inbox|outbox|message|messages|messaging|chat|chats|chatting|tweet\w*|comment|commenting|upload\w*|attach\w*|broadcast\w*|go live|live ?stream\w*|streaming|fax\w*|sms|recipient\w*|contact us|notify|react|reaction\w*|emoji\w*|sticker\w*|gif|gifs|whatsapp|telegram|messenger|discord|slack|gmail|outlook";
    const string callingWords=@"call|calls|called|calling|caller|dial|dials|dialed|dialing|dialer|dialpad|dial pad|voicemail\w*|meeting|meetings|meet|conference\w*|webinar\w*|hang up|contact|contacts|invite\w*|invitation\w*|join|joins|joined|joining|phone|phones|softphone|telephon\w*|skype|teams|facetime|ringtone|ring|rings|ringing";
    const string secretWords=@"password\w*|passcode\w*|passphrase\w*|passkey\w*|pin code|pin number|your pin|enter pin|secret\w*|credential\w*|token\w*|two factor|2fa|otp|one time|(?:security|verification|recovery|backup|your|a|the|access|login|sms|get|receive|enter|resend) codes?|recovery keys?|recovery phrase|seed phrase|private keys?|api keys?|license keys?|product keys?|encryption keys?|master keys?|ssn|social security";
    // Tills, gifts, votes and duty: places where one press on a plain tile counts.
    const string countingWords=@"kiosk\w*|vending|dispens\w*|kitchen|beverages?|pledg\w+|sponsor\w*|contribut\w+|fundrais\w+|patreon|kickstarter|ko fi|renew\w*|redeem\w*|rewards?|dealer|salary|payday|you owe|amount due|due today|advert\w*|elections?|elect|candidates?|(?:is|are) final|only (?:choose|pick|select|vote) once|can ?(?:not|t) be changed|attendance|timesheets?|time ?clock|punch clock|clock in|production|roll ?out|releas(?:e|ing) to|replicas?|kubernetes|pager\w*|on call|nurse\w*|announce\w*|alert (?:the|every\w*|all)|tell (?:the|every\w*|all)|every(?:one|body) can|any(?:one|body) can|visible to|push to talk|press to talk|hold to talk|partition\w*|bios|boot order|boiler|sprinkler\w*|irrigation|siren\w*|home assistant|philips hue";
    static readonly (string Kind,Regex Words)[] plainRisks={
        ("money",PlainRule(moneyWords)),("a message",PlainRule(sendingWords)),("a call",PlainRule(callingWords)),("a secret",PlainRule(secretWords)),
        ("a press that counts",PlainRule(countingWords)),
        ("signing in",PlainRule(@"username|user name|log ?in|logged in|log ?on|sign ?in|signed in|sign ?up|sign ?out|log ?out|log ?off|authenticat\w+|authoriz\w+|authoris\w+|verif\w+|certificate\w*|fingerprint\w*|biometric\w*|captcha|account|accounts|profile|profiles|security|secur\w+|protect\w*|trust\w*")),
        ("sharing",PlainRule(@"share|shares|shared|sharing|anyone with the link|collaborat\w+|permission\w*|grant\w*|public|visibility|follower|followers|following|follow|friend|friends|facebook|instagram|twitter|tiktok|snapchat|linkedin|reddit|tumblr|pinterest|mastodon|social")),
        ("deleting",PlainRule(@"delet\w+|remov\w+|eras\w+|wipe|wipes|wiped|wiping|permanent\w*|cannot be undone|can t be undone|irreversibl\w+|destroy\w*|discard\w*|uninstall\w*|purg\w+|shred\w*|trash|recycle bin|empty (?:the )?(?:trash|bin|recycle)|clear (?:all|history|data|cache|everything|browsing|formatting|list|recent)|format (?:the |this |a )?(?:disk|drive|volume|partition|card|usb)|factory|reset|resets|resetting|overwrit\w+|replace|replaces|replaced|replacing|unsaved|will be lost|lose|loss|lost|keep|keeps|keeping|kept|conflict\w*")),
        ("installing",PlainRule(@"install\w*|(?<!page )setup|set up|update (?:now|available|required|and)|updates? (?:are |is )?(?:available|ready|required|pending)|check for updates|updating|software update|windows update|download|downloads|downloaded|downloading|driver|drivers|firmware|flash|flashing|restart\w*|reboot\w*|administrator\w*|admin|elevat\w+|user account control|unknown publisher|make changes to your device|add ons?|addons?|wizard")),
        ("signing",PlainRule(@"signature\w*|e ?sign\w*|sign here|sign (?:the|this|document|and)|docusign|notari\w+|consent\w*|agree\w*|agreement\w*|accept\w*|terms of|terms and|i understand|acknowledg\w+|approv\w+|confirm\w*|are you sure|warning\w*|caution|danger\w*|vote|votes|voted|voting|poll|polls|ballot\w*|petition\w*|license|licence|contract\w*|legal\w*")),
        ("a device",PlainRule(@"shut ?down|power off|power options|sleep|hibernate|lock|locks|locked|locking|unlock\w*|arm|arms|armed|arming|disarm\w*|alarm\w*|garage|thermostat|heating|heater|oven|door|doors|lights|lamp|lamps|plug|plugs|outlet\w*|blinds|shutters|appliance\w*|device|devices|smart home|scene|scenes|routine\w*|automation\w*|camera|cameras|webcam|microphone|mic|bluetooth|wi ?fi|hotspot|vpn|airplane mode|flight mode|remote desktop|remote control|remote access|screen shar\w+|share screen|record|records|recorded|recording|registry|firewall|antivirus|quarantine|kill|terminate\w*|end task|end process|force quit|force stop|force close|task manager|command prompt|powershell|terminal|run as|printer|printers|robot|drone|vehicle|car|cars|engine|ignition|valve|pump|motor")),
        ("health",PlainRule(@"medication\w*|medicine\w*|medical|dose|doses|dosage|insulin|patient|patients|pill|pills|prescription\w*|treatment\w*|therapy|injection\w*|vaccin\w+")),
        ("a request",PlainRule(@"request\w*|apply for|application(?! (?:settings|options|preferences|menu|window|windows|language))|leave|vacation|time off|absence|sick day|shift|shifts|check ?in|checkin|slot|slots|seat|seats|flight|flights|hotel\w*|boarding|passenger\w*|quiz\w*|exam|exams|test|tests|answer|answers|score")),
        ("data",PlainRule(@"drop(?! ?down| cap)|dropping|truncat\w+|query|queries|sql")),
        ("food",PlainRule(@"coffee|pizza\w*|drink|drinks|food|juice\w*|juicy|restaurant\w*|topping\w*|burger\w*|meal|meals|lunch|dinner|breakfast|dessert\w*"))};
    // Words that say something is changed, stored, produced, started or undone. A heading "Restore your files
    // from a backup" over a button "Yesterday" makes a plain name a command. Only the forms that ask for it:
    // "Date modified" and "Last saved" say what has happened.
    static readonly Regex changeWords=PlainRule(@"add(?:s|ing)?|append(?:s|ing)?|archiv(?:e|es|ing)|assign(?:s|ing)?|back ?up|backs up|backing up|burn(?:s|ing)?|chang(?:e|es|ing)|clean(?:s|ing|up)?|clon(?:e|es|ing)|combin(?:e|es|ing)|commit(?:s|ting)?|compress(?:es|ing)?|convert(?:s|ing)?|cop(?:y|ies|ying)|creat(?:e|es|ing)|deactivat(?:e|es|ing)|decrypt(?:s|ing)?|deploy(?:s|ing)?|duplicat(?:e|es|ing)|eject(?:s|ing)?|encrypt(?:s|ing)?|export(?:s|ing)?|extract(?:s|ing)?|finish(?:es|ing)?|generat(?:e|es|ing)|import(?:s|ing)?|insert(?:s|ing)?|merg(?:e|es|ing)|migrat(?:e|es|ing)|modif(?:y|ies|ying)|mov(?:e|es|ing)|past(?:e|es|ing)|print(?:s|ing)?|rebuild(?:s|ing)?|register(?:s|ing)?|reload(?:s|ing)?|renam(?:e|es|ing)|repair(?:s|ing)?|resolv(?:e|es|ing)|restor(?:e|es|ing)|resum(?:e|es|ing)|retry|revert(?:s|ing)?|revok(?:e|es|ing)|roll ?back|schedul(?:e|es|ing)|snooz(?:e|es|ing)|reminds?|postpon(?:e|es|ing)|defer(?:s|ring)?|split(?:s|ting)?|sync(?:s|ing)?|synchroni[sz](?:e|es|ing)|toggl(?:e|es|ing)|writ(?:e|es|ing)|appl(?:y|ies|ying)|sav(?:e|es|ing)|run|runs|execut(?:e|es|ing)|launch(?:es|ing)?|start(?:s|ing)?|stop(?:s|ping)?|enabl(?:e|es|ing)|disabl(?:e|es|ing)|activat(?:e|es|ing)|turn (?:on|off)|switch (?:on|off)|connect(?:s|ing)?|disconnect(?:s|ing)?|cancel(?:s|ing|ling)?|undo|redo|clos(?:e|es|ing)|exit|quit|allow(?:s|ing)?|deny|denies|block(?:s|ing)?|mut(?:e|es|ing)|skip(?:s|ping)?");
    // A window that is still filling up can show its price a moment after the look.
    static readonly Regex loadingWords=PlainRule(@"loading|please wait|just a moment|one moment|working on it|buffering|fetching|processing|refreshing");
    // The buttons that answer a dialog. A button in their row is one of the answers. "Close" is not here:
    // every window has one in its corner, and it answers nothing.
    static readonly Regex answerNames=new(@"^(?:ok|okay|cancel|yes|no|apply|finish|done|abort|retry|ignore|skip|continue|proceed|not now|later|never|dismiss|got it|save|don t save|discard|accept|decline|allow|deny|agree|disagree|confirm|submit)$",plainOptions);
    // Apps and sites whose whole purpose is messages, calls, secrets, money, installing or the system.
    static readonly Regex riskyBrand=PlainRule(@"thunderbird|webex|wechat|viber|signal|zoom|keepass\w*|1password|bitwarden|lastpass|dashlane|authenticator|revolut|stripe|steam|epic games|xbox|playstation|robinhood|coinbase|binance|metamask|proton ?mail|tinder|uber|lyft|doordash|airbnb|expedia|control panel|device manager|disk management|defender|registry editor");
    static readonly Regex riskyProgram=new(@"outlook|thunderbird|mail|teams|slack|discord|whatsapp|telegram|signal|skype|lync|zoom|webex|messenger|wechat|viber|phone|keepass|1password|bitwarden|lastpass|dashlane|wallet|msiexec|setup|install|uninst|updat|regedit|powershell|pwsh|windowsterminal|taskmgr|diskpart|cleanmgr|steam|winstore|^(?:cmd|mmc|olk|line|control|conhost)$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase|RegexOptions.Compiled);
    static readonly Regex riskyAddress=PlainRule(@"checkout|cart|basket|pay|payment|payments|billing|order|orders|purchase|buy|subscribe|subscription|pricing|plans|donate|login|signin|signup|register|account|accounts|auth|oauth|sso|password|verify|wallet|bank|banking|transfer|admin|delete|remove|install|download|share|invite|compose|mail|inbox|message|messages|chat|call|meet|store|shop|trade|trading|booking|book|reserve|reservation|tickets?|vote|poll|bet|casino|whatsapp|telegram|messenger|discord|slack|teams|outlook|gmail|paypal|stripe|amazon|ebay|aliexpress|etsy|shopify|walmart|facebook|instagram|twitter|x com|tiktok|linkedin|reddit|uber|doordash|airbnb|expedia|coinbase|binance|robinhood|docusign");
    static readonly Regex privateField=PlainRule(@"password|passcode|passphrase|pin|card|cvv|cvc|expir\w+|security code|verification code|otp|user ?name|e ?mail|phone|mobile|iban|account|amount|quantity|message|reply|comment|recipient\w*|ssn|date of birth|birthday");
    static bool PrivateField(string name)=>privateField.IsMatch(PlainFlat(name)) || ControlName(name) is "to" or "cc" or "bcc" or "subject" or "code";
    // An id is a programmer's word, so only the plainest words for a lasting step count in one.
    static readonly Regex riskyId=PlainRule(@"buy|purchase|checkout|cart|basket|pay|payment|(?<!sort |tab |z |display |reading |word |byte |column |row )order|subscribe|donate|bid|bet|send|submit|post|publish|reply|share|invite|call|dial|delete|remove|erase|install|uninstall|sign|login|signin|signup|password|confirm|accept|agree|transfer|withdraw|deposit|book|reserve");

    /// <summary>The name says that something is changed, stored, started or ended.</summary>
    internal static bool SaysChange(string name)=>changeWords.IsMatch(PlainFlat(name));
    // Words run together count as their parts: "QuickOrder", "btnBuyNow".
    static string PlainFlat(string text)=>Words(Regex.Replace(text,@"(?<=\p{Ll})(?=\p{Lu})"," "));
    // "" when nothing in the text points to a risk, else what it points to.
    internal static string PointsTo(string text){
        if(text.Length==0)return "";
        if(plainAmount.IsMatch(text))return "money";
        if(plainPhone.IsMatch(text))return "a call";
        // Both ways of reading: "BuyNow" hides its words, and "eBay" loses its name when it is cut.
        string flat=PlainFlat(text)+" | "+Words(text);
        foreach(var (kind,words) in plainRisks)if(words.IsMatch(flat))return kind;
        string plain=PlainLabel(text);
        return Verbs.IsMatch(plain) || Stems.IsMatch(plain)?"a lasting word in another language":"";
    }
    // The same, and words for a change as well. For everything that can say what a press does:
    // the title, the words the window shows and the button's own description.
    internal static string Says(string text){
        string risk=PointsTo(text);
        if(risk.Length>0)return risk;
        string flat=PlainFlat(text);
        return changeWords.IsMatch(flat)?"a change":loadingWords.IsMatch(flat)?"something still loading":"";
    }
    // Words that give the button its meaning: what stands on it, a label beside it, what it sits in.
    // Here every name that the older rules know as lasting counts too, and so do a question and "Use:".
    static readonly Regex nearWords=PlainRule(@"use|uses|take|takes|set as|set to|make");
    static string Governs(string text){
        string risk=Says(text);
        return risk.Length>0?risk:Sensitive(text) || LastingEffect(text)?"a lasting word":text.Contains('?')?"a question":nearWords.IsMatch(PlainFlat(text))?"a word for using it":"";
    }
    // A control anywhere in the window: only what shows that the window is about money, messages, calls or secrets.
    // A toolbar's own Share, Delete or Sign in says nothing about the button that was asked for.
    static string ControlPointsTo(string name){
        if(plainAmount.IsMatch(name))return "money";
        if(plainPhone.IsMatch(name))return "a call";
        string flat=PlainFlat(name)+" | "+Words(name);
        for(int i=0;i<4;i++)if(plainRisks[i].Words.IsMatch(flat))return plainRisks[i].Kind;
        string plain=PlainLabel(name);
        return Verbs.IsMatch(plain) || Stems.IsMatch(plain)?"a lasting word in another language":"";
    }

    // The rule reads English. A window in another language, or in a script it can't read, keeps its question.
    static readonly Regex otherLanguage=PlainRule(
        @"und|nicht|für|zur|zum|eine|einen|oder|aber|auch|sind|wird|werden|nach|mehr|hier|jetzt|bitte|ihre|wenn|dass|diese|noch|über|zurück|weiter|abbrechen|schließen|einstellungen|hilfe|datei|bearbeiten|ansicht|suchen|hinzufügen|speichern|öffnen|"+
        @"avec|dans|vous|nous|cette|pour|votre|sont|tous|voir|mais|être|aussi|comme|très|leur|annuler|fermer|paramètres|aide|fichier|modifier|affichage|rechercher|ajouter|enregistrer|ouvrir|suivant|précédent|retour|"+
        @"para|pero|este|esta|todos|aquí|sobre|también|desde|hasta|cuando|donde|cancelar|cerrar|configuración|ayuda|archivo|buscar|añadir|agregar|guardar|abrir|siguiente|anterior|volver|aceptar|"+
        @"sono|della|delle|nella|alla|questo|questa|tutti|anche|più|annulla|chiudi|impostazioni|aiuto|modifica|visualizza|cerca|aggiungi|salva|apri|avanti|indietro|"+
        @"não|você|isso|aqui|são|até|também|fechar|configurações|ajuda|arquivo|ficheiro|procurar|pesquisar|adicionar|salvar|seguinte|próximo|voltar|"+
        @"voor|niet|zijn|naar|maar|deze|meer|annuleren|sluiten|instellingen|bestand|bewerken|beeld|zoeken|toevoegen|opslaan|openen|volgende|vorige|terug|"+
        @"och|inte|ikke|från|eller|avbryt|stäng|lukk|inställningar|indstillinger|innstillinger|hjälp|hjælp|hjelp|redigera|rediger|visa|sök|søg|søk|spara|lagre|öppna|åbn|åpne|nästa|næste|neste|tillbaka|tilbage|tilbake|"+
        @"jest|oraz|tylko|przez|wszystkie|anuluj|zamknij|ustawienia|pomoc|plik|edytuj|widok|szukaj|dodaj|zapisz|otwórz|dalej|wstecz|"+
        @"için|daha|veya|iptal|kapat|ayarlar|yardım|dosya|düzenle|görünüm|ekle|kaydet|sonraki|geri|"+
        @"yang|dari|untuk|dengan|semua|lebih|atau|batal|tutup|pengaturan|bantuan|berkas|sunting|tampilan|cari|tambah|simpan|buka|berikutnya|kembali");
    static bool OtherLanguage(PlainScene s){
        var signs=new HashSet<string>(StringComparer.Ordinal);
        foreach(string text in s.Around.Concat(s.Labels).Concat(s.Captions).Concat(s.Names).Concat(s.Fields).Concat(s.RestCaptions).Concat(s.RestNames).Concat(s.RestFields).Append(s.Title).Append(s.Extra)){
            // A letter outside the Latin script: one is enough.
            if(text.Any(c=>char.IsLetter(c) && c>0x24f && c is not(>='\u1e00' and <='\u1eff')))return true;
            string flat=Words(text);
            foreach(Match m in otherLanguage.Matches(flat))signs.Add(m.Value);
            // Two different words with an accent, or one beside a word from the list above.
            foreach(string word in flat.Split(' '))if(word.Length>2 && word.Any(c=>c>0x7f))signs.Add(word);
            if(signs.Count>=2)return true;
        }
        return false;
    }

    // A menu entry gets its meaning from what is open above it: "Album" under "Add to" moves something, and
    // "Large icons" under "View" only shows it. So the way to it must be known, and every part of it harmless.
    static readonly Regex menuWay=PlainRule(@"sort|sort by|group by|arrange by|arrange icons by|format|window|go|go to|panes?|show or hide");
    // In a menu these do something to the thing that is selected: "Desktop background" on a picture, "Cover" on a photo.
    static readonly Regex menuDoes=PlainRule(@"backgrounds?|wallpaper|cover|logo|primary|main|favorites|featured|popular|quality|calculate|translate|animals|presentation");
    // A check mark that is about being watched or about the program's own reach.
    static readonly Regex switchAsks=PlainRule(@"tracking|privacy|safety|statistics|stats|history|plugins?|extensions?|features?|apps|help|accessibility|completion|content|news|system");
    static string MenuAsks(PlainScene s){
        string name=PlainFlat(s.Name);
        if(menuDoes.IsMatch(name))return "in a menu this name does something";
        if(s.Toggle && switchAsks.IsMatch(name))return "a check mark that is about more than looks";
        if(s.Opened.Count==0)return "nothing says which menu this is";
        foreach(string way in s.Opened)if(!HarmlessName(way) && !Regex.IsMatch(PlainFlat(way),"^(?:"+menuWay+")$") || menuDoes.IsMatch(PlainFlat(way)))return "the menu it is in: "+way;
        return "";
    }

    // The older list of harmless names looks at the name alone. In a menu below "Send to", "Move to" or "Export",
    // "Music" and "Documents" are places something goes to.
    static readonly Regex menuMoves=new(@"(?:^| )(?:to|as|into|onto|with|new|insert|export|import|save|create)(?: |$)",plainOptions);
    internal static bool MenuWayAsks(IEnumerable<string> opened)=>opened.Any(way=>way.Length>0 && !Regex.IsMatch(PlainFlat(way),"^(?:"+menuWay+")$") && (menuMoves.IsMatch(PlainFlat(way)) || Governs(way).Length>0));

    // "" when the press needs no question, else what stands against it.
    internal static string PlainPress(PlainScene s){
        if(s.Kind is not ("Button" or "MenuItem"))return "not a button or a menu entry";
        if(!SaidWholeName(s.Goal,s.Name))return "not the whole name";
        if(!HarmlessName(s.Name))return "a word that is not on the list";
        if(LastingEffect(s.Name) || FormatsDisk(s.Kind,s.Name) || UnclearCommand(s.Kind,s.Name))return "a lasting name";
        if(s.Kind=="MenuItem" && MenuAsks(s) is {Length:>0} menu)return menu;
        if(ChoiceWithoutSign(s))return "a choice, and the window does not say of what";
        if(!s.Whole)return "the window was not read to its end";
        if(s.Busy)return "a progress bar";
        if(s.Secret)return "a password field";
        if(riskyProgram.IsMatch(s.Program))return "the program";
        // "Orange juice" beside "Orange": the longer name holds every word that was said.
        var said=ControlName(s.Name).Split(' ');
        foreach(string other in s.Names.Concat(s.Fields).Concat(s.RestNames).Concat(s.RestFields)){
            string words=" "+ControlName(other)+" ";
            if(said.All(w=>words.Contains(" "+w+" ",StringComparison.Ordinal)))return "another control with these words";
        }
        if(OtherLanguage(s))return "words in another language";
        string risk;
        foreach(string text in s.Around)if((risk=Governs(text)).Length>0)return "what it sits in: "+risk;
        foreach(string id in s.Ids)if(riskyId.IsMatch(PlainFlat(id)))return "an id the app gave it";
        if((risk=Says(s.Extra)).Length>0)return "the button's own description: "+risk;
        if((risk=Says(s.Title)).Length>0 || riskyBrand.IsMatch(PlainFlat(s.Title)+" | "+Words(s.Title)))return "the title: "+(risk.Length>0?risk:"the app");
        if(s.Address.Length>0 && (riskyAddress.IsMatch(Words(s.Address)) || PointsTo(s.Address).Length>0))return "the address";
        foreach(string text in s.Labels)if((risk=Governs(text)).Length>0)return "words on or beside it: "+risk;
        foreach(string text in s.Beside){
            if((risk=PointsTo(text)).Length>0)return "a control beside it: "+risk;
            if(answerNames.IsMatch(ControlName(text)))return "an answer button beside it";
        }
        foreach(string text in s.Captions.Concat(s.RestCaptions)){
            if((risk=Says(text)).Length>0)return "words in the window: "+risk;
            if(s.Dialog && text.Contains('?'))return "a question in a dialog";
        }
        foreach(string text in s.Names.Concat(s.RestNames))if((risk=ControlPointsTo(text)).Length>0)return "a control in the window: "+risk;
        foreach(string text in s.Fields.Concat(s.RestFields))if(PrivateField(text))return "a field in the window";
        return "";
    }

    // "Next" is on the older list of harmless names. It does more than turn a page where the window has a password
    // or card field, stands at a checkout or a sign-in, or installs. A price or "Subscribe" somewhere on the page is
    // not enough: nearly every shop and video page has one, and there "Next" shows the next picture.
    static readonly Regex stepAddress=PlainRule(@"checkout|cart|basket|pay|payment|payments|billing|purchase|donate|login|signin|signup|register|auth|oauth|sso|password|verify|wallet|bank|banking");
    static readonly Regex stepTitle=PlainRule(@"checkout|payment|pay|billing|transfer|place (?:your )?order|log ?in|sign ?in|sign ?up|create (?:an |your )?account|verify|password|install\w*|uninstall\w*|(?<!page )setup");
    static readonly Regex stepField=PlainRule(@"password|passcode|passphrase|pin|card number|cvv|cvc|security code|verification code|iban|account number");
    // Only as a heading: the words "Sign in" stand on nearly every page.
    static readonly Regex stepHeading=new(@"^(?:payment|billing|card|checkout)(?: (?:details|method|address|information|options))?$",plainOptions);
    static readonly Regex stepBeside=PlainRule(@"e ?mail(?: address)?|phone(?: number)?|user ?name|amount|recipient|payee");
    internal static bool StepAsks(PlainScene s)=>s.Kind is "Button" or "Hyperlink" && ControlName(s.Name) is "next" or "next page" &&
        (s.Secret || s.Around.Concat(s.Labels).Append(s.Title).Any(t=>stepTitle.IsMatch(PlainFlat(t))) || s.Captions.Concat(s.RestCaptions).Any(t=>stepHeading.IsMatch(PlainFlat(t))) || (s.Fields.Count==1?s.Fields:s.Beside).Any(t=>stepBeside.IsMatch(PlainFlat(t))) || Regex.IsMatch(s.Program,"msiexec|setup|install|uninst",RegexOptions.IgnoreCase) ||
         s.Address.Length>0 && stepAddress.IsMatch(Words(s.Address)) || s.Fields.Concat(s.RestFields).Any(f=>stepField.IsMatch(PlainFlat(f))) || s.Ids.Any(id=>riskyId.IsMatch(PlainFlat(id))));
}
