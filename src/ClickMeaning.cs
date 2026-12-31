using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Decides from a control's own label whether pressing it needs a question first.
// Naming or pointing at a control says which one, not that its effect is wanted.
public static partial class Desktop{
    const RegexOptions Meaning=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // English commands with a lasting effect that Sensitive does not list. They count as the
    // start of a short label, so "Book review" and "Merge sort" stay ordinary.
    static readonly Regex Command=new(@"^(?:please )?(?:(?:book|reserve|order|rent|hire|bid|donate|renew|upgrade|vote|deploy|merge|rebase|rollback|roll back|revert|force push|wipe|revoke|withdraw|refund|charge|terminate|eject|unfollow|unfriend|kick|ban)(?: (?:now|it|all|this|selected|everything|to|and|anyway|instead|a|an|the|my|your|pull|branch|changes|commits?|plan|account|user|member|order|payment)\b.*)?"+
        @"|(?:complete|finish|place) (?:(?:the|my|your|an?) )?(?:order|purchase|payment|booking|bid|setup|transfer)|leave (?:the |this |my )?(?:group|meeting|server|chat|call|channel|team|organi[sz]ation)|(?:archive|report|move|rename|mark) (?:all|this|it|chat|conversation|selected|to|as|project|repository|user|spam|abuse)\b.*)$",Meaning);
    // More complete names that send money, publish, or end something for good. Matched whole, so "Release notes" and "Push notifications" stay ordinary.
    static readonly Regex Final=new(@"^(?:please )?(?:(?:put (?:it |this |them )?up|list) for sale|tweet|retweet|repost|go live|(?:hand|turn) in|clock (?:in|out)|top up|add (?:funds|money|friend)|sell (?:now|all|it|(?:my |your )?(?:shares?|stocks?|position|coins?|tickets?))|"+
        @"(?:request|issue|give|claim) (?:a |full )?(?:refund|reward|offer|prize)|return items?|file (?:my |your )?(?:return|taxes)|e-?file|finish signing|decline (?:the )?(?:offer|invitation|invite|request|call|all|order)|"+
        @"(?:squash|rebase) and merge|create (?:a )?(?:merge commit|release|invoice)|push (?:origin|changes|commits?|to [^ ]+)|commit (?:changes|and push|to [^ ]+|(?:all|staged)(?: changes)?)|sync changes|"+
        @"unblock(?: (?:user|contact|this))?|end (?:the |this |my )?(?:meeting|call|stream|broadcast|session)(?: for (?:all|everyone))?|(?:make|change to|set to) (?:it |this )?(?:public|private)|unpublish|unshare|"+
        @"void (?:the |this )?(?:invoice|check|cheque|payment|transaction|label)|finali[sz]e (?:the |this |my )?(?:invoice|order|payment|return)|deactivate(?: (?:my |this |the )?(?:account|user|card|plan))?|cast (?:my |your )?(?:vote|ballot)|"+
        @"unenroll|enroll now|update now|print now|renew (?:my |your |the )?(?:subscription|membership|plan|licen[cs]e|domain|policy|lease)|book (?:an? |the |this |my )?(?:appointment|flight|room|table|hotel|ride|trip|tickets?|stay)|"+
        @"terminate instances?|revoke (?:access|tokens?|keys?|permissions?|invitation)|drop (?:the |this )?(?:class|course)|release (?:the )?(?:funds|payment|money))$",Meaning);
    // One word that names an action on a button, but only a place or a title elsewhere: a "Trade" tab, a song called "Push".
    static readonly Regex FinalButton=new(@"^(?:sell|trade|push|commit|claim|leave|resolve|release|void|escalate|reschedule|finali[sz]e|enroll|decline|bridge|spin)$",Meaning);
    // The same actions with an object: "Sell 10 shares", "Claim your reward". A button that only opens a form, a list or a page
    // about it stays ordinary, as in "Leave a comment" or "Commit history".
    static readonly Regex FinalStart=new(@"^(?:please )?(?:(?:sell|tweet|retweet|go live|trade|swap|stake|unstake|liquidate|redeem|cash out|claim|push|commit|release|void|resolve|withdraw|refund|issue|decline|enroll|unenroll|deactivate|unfriend|unfollow|kick|ban|endorse|promote|clock (?:in|out)|punch (?:in|out)|turn in|unsubmit|merge|squash|rebase|reboot|leave|bet|tip)(?! (?:histor(?:y|ies)|messages?|notes?|sheets?|pins?|feedback|(?:a |your )?(?:comment|review|reply|note|message)|cent(?:er|re)|settings?|options|details?|guides?|polic(?:y|ies)|status|types?|dates?|times?|reasons?|requests|notifications?|list|log|sort|cells?|to talk|of the day|into|languages?|colou?rs?|axes|sides|cameras?|full ?screen|layers?|shapes?|down|and cent(?:er|re)|v?\d+\.\d)\b)(?: .+)?|"+
        @"(?:place|execute|close|roll|exercise|submit) (?:an? |the |this |my |your |all )?(?:trades?|bets?|wagers?|positions?|options?|contracts?)|(?:create|open) pull request|change (?:the )?visibility(?: to .+)?|end (?:live|(?:it )?for) .+|dial(?: .+)?|emergency (?:sos|call)|export wallet|(?:re)?generate (?:an? |the |new |my )*keys?|trust (?:this|the) (?:device|computer|pc|certificate|site|app|publisher)|(?:start|begin) (?:the |a |your )?(?:live ?)?(?:stream|streaming|broadcast|broadcasting))$",Meaning);
    // Commands on a disk, a connection or a running job. The object, or nothing, must end the label,
    // so "Format painter", "Date format" and "Encrypted chats" stay ordinary.
    const string Things=@"(?:(?:the|this|that|your|my|a|an|all|selected|entire|whole|usb|hard|hdd|ssd|sd|external|internal|local|flash|memory|system|boot|removable|virtual|storage|disk|network|bluetooth|paired|running|remote|wi-?fi) )*(?:drives?|disks?|volumes?|partitions?|usb|cards?|sticks?|storage|devices?|computer|pc|phone|headset|networks?|tasks?|process(?:es)?|programs?|jobs?|sessions?|servers?|calls?|instances?|queues?|cache|logs?|tables?|databases?|collections?|buckets?|files?|folders?|data|everything|it|all|[a-z]:?(?: drive)?)";
    static readonly Regex Destructive=new(@"^(?:please )?(?:(?:quick|full|low[- ]level|fast|secure) format|(?:re)?format(?= "+Things+@"\b)|(?:re)?partition|initiali[sz]e|encrypt|decrypt|shrink|extend|unmount|dismount|detach|unpair|unlink|forget|purge|destroy|shred|flush|truncate|drop|kill|end|suspend|hibernate|flash|evict|expel|hang up|log off|sign off|power (?:off|down)|factory reset)(?: "+Things+@")?(?: (?:now|anyway|permanently))?(?: \([^)]*\))?$",Meaning);
    // Whole words in Latin, Greek and Cyrillic scripts. Words that are also common English are left out.
    static readonly Regex Verbs=new(@"(?<![\p{L}\p{M}])(?:"+
        // Spanish, Portuguese, Catalan
        @"envi(?:ar|a|e|o)|elimin(?:ar|a|e|i)|borr(?:ar|a|e)|suprimir|vaciar|descartar|public(?:ar|a|o)|compart(?:ir|e|ilhar)|compr(?:ar|a|e)|pag(?:ar|a|ue)|reserv(?:ar|a|e)|pedir|confirm(?:ar|a|er|e)|acept(?:ar|a|e)|aceitar|autoriz(?:ar|a|e)|autorizza|instal(?:ar|a|e)|desinstal(?:ar|a|e)|restablecer|reiniciar|redefinir|suscrib(?:ir|irse|ete)|assinar|transferir|cerrar sesi[oó]n|terminar sess[aã]o|exclu(?:ir|a|i)|apag(?:ar|a|ue)|esvaziar|remover|finalizar compra|"+
        // French
        @"supprime[rz]?|envoye[rz]|publie[rz]|partage[rz]|achete[rz]|paye[rz]|r[ée]serve[rz]|confirme[rz]|accepte[rz]|autorise[rz]|installe[z]|d[ée]sinstalle[rz]?|r[ée]initialise[rz]?|vide[rz]|effac(?:er|ez)|abonne[rz]|d[ée]connecter|d[ée]connexion|virement|passer (?:la )?commande|corbeille|"+
        // German
        @"l[öo]sch(?:en|e)|gel[öo]scht|entfernen|leeren|senden|absenden|abschicken|ver[öo]ffentlichen|teilen|kaufen|bestellen|bezahlen|buchen|reservieren|best[äa]tigen|akzeptieren|zustimmen|erlauben|zulassen|installieren|deinstallieren|zur[üu]cksetzen|abmelden|abonnieren|[üu]berweisen|papierkorb|verwerfen|"+
        // Italian
        @"invi(?:a|are)|elimina(?:re)?|cancella(?:re)?|svuota(?:re)?|pubblica(?:re)?|condividi|condividere|acquista(?:re)?|comprare|pagare|prenota(?:re)?|ordinare|conferma(?:re)?|accett(?:a|are|o)|consenti|installa(?:re)?|disinstalla(?:re)?|ripristina(?:re)?|iscriviti|trasferisci|disconnetti|cestino|"+
        // Dutch, Danish, Norwegian, Swedish
        @"verwijder(?:en)?|verzend(?:en)?|versturen|verstuur|kopen|betalen|betaal|publiceren|delen|bevestigen|bevestig|accepteren|installeren|afmelden|wissen|slet|slett|sletta|k[øo]b|kj[øo]p|betal|godkend|bekr[æe]ft|bekreft|radera|ta bort|skicka|betala|k[öo]p|publicera|publiser|godk[äa]nn|bekr[äa]fta|installera|avinstallera|"+
        // Finnish, Hungarian, Estonian
        @"poista|l[äa]het[äa]|osta|maksa|julkaise|vahvista|hyv[äa]ksy|asenna|t[öo]rl[ée]s|t[öo]rl[öo]m|k[üu]ld[ée]s|v[áa]s[áa]rl[áa]s|fizet[ée]s|meger[őo]s[íi]t[ée]s|kustuta|saada|"+
        // Polish, Czech, Slovak, Croatian, Slovenian, Romanian
        @"usu[ńn]|wy[śs]lij|kup|zap[łl]a[ćc]|opublikuj|udost[ęe]pnij|potwierd[źz]|zainstaluj|odinstaluj|smazat|odstranit|odstr[áa]ni[ťt]|odeslat|odosla[ťt]|koupit|zaplatit|potvrdit|izbri[šs]i|obri[šs]i|po[šs]alji|po[šs]lji|kupi|plati|potvrdi|[șsş]terge|trimite|cump[ăa]r[ăa]|pl[ăa]te[șsş]te|confirm[ăa]|"+
        // Turkish, Indonesian, Malay, Vietnamese, Filipino
        @"sil|g[öo]nder|sat[ıi]n al|[öo]de|onayla|payla[şs]|y[üu]kle|kald[ıi]r|hapus|kirim|beli|bayar|padam|hantar|x[óo]a|x[oó]a|g[ửu]i|mua|thanh to[áa]n|x[áa]c nh[ậa]n|burahin|ipadala|bilhin|"+
        // Greek
        @"διαγραφ\p{L}*|αποστολ\p{L}*|αγορ[άα]\p{L}*|πληρωμ\p{L}*|επιβεβα[ίι]ωσ\p{L}*|αποδοχ\p{L}*|"+
        // Russian, Ukrainian, Bulgarian, Serbian
        @"удал\p{L}*|видал\p{L}*|изтри\p{L}*|обриши|избриши|отправ\p{L}*|надісла\p{L}*|изпрат\p{L}*|пошаљи|купи\p{L}*|придба\p{L}*|оплат\p{L}*|заплат\p{L}*|плати\p{L}*|опубликова\p{L}*|опублікува\p{L}*|подтверд\p{L}*|підтверд\p{L}*|потвърд\p{L}*|принять|прийняти|разреш\p{L}*|установи\p{L}*|встанови\p{L}*|очист\p{L}*|сброс\p{L}*|скинути|выйти|вийти|подпис\p{L}*|перевести"+
        @")(?![\p{L}\p{M}])",Meaning);
    // Names from shops, banks, clouds and social sites that spend, stop, publish or reach another person at once. Whole
    // names, for buttons and links. "Pause video", "Get started", "Skip intro" and "Set as background" stay ordinary.
    static readonly Regex Binding=new(@"^(?:please )?(?:"+
        // Shops and memberships.
        @"(?:buy |order )?(?:1|one)[- ]click (?:order(?:ing)?|buy(?:ing)?|purchase)|get (?:it|this|yours) (?:now|today|for .+)|re-?order(?: (?:now|items?|all|again|this|last .+))?|pre-?order(?: (?:now|for .+))?|rent (?:for|from) .+|make (?:an |my |your )?offer|bid (?:\p{Sc} ?\d.*|\d.*|on .+|again)|(?:increase|raise|change) (?:my |your )?(?:max(?:imum)? )?bid|"+
        @"(?:try|start) (?:(?:it|prime|premium|pro|plus|[a-z]+ premium) )?(?:for )?free(?: (?:for|trial).*)?|go (?:premium|pro|unlimited|plus|ad[- ]free)|get (?:premium|pro|plus|prime|unlimited)|switch to (?:annual|yearly|monthly|a yearly|an annual)(?: .+)?|become a (?:member|patron|sponsor|subscriber)|"+
        @"(?:pause|resume|end|stop|freeze|downgrade|switch|skip|extend) (?:my |your |the |this )?(?:membership|subscription|plan|trial|delivery|deliveries|order|orders|(?:next|this) (?:delivery|order|month|box|shipment|payment))|(?:return|exchange) (?:this |these |the |selected )?items?|"+
        @"(?:end|relist|boost|promote) (?:my |your |the |this )?listing(?: .+)?|re-?list(?: item)?|un-?list|list (?:it|item|for sale)(?: .+)?|(?:lower|drop|reduce) (?:the |my )?price|mark as (?:sold|shipped|received|delivered|paid)|(?:add|leave) (?:a )?tip|tip (?:your |the )?(?:driver|courier|creator)|(?:use|apply|spend) (?:my |your )?(?:points|miles|credits?|rewards?)|add (?:a |the )?(?:protection|insurance|warranty)(?: plan)?|"+
        @"(?:deliver|ship|send) (?:here|to this address)|use this (?:address|card)|set as (?:my |the )?default (?:address|card|payment.*)|notify (?:the )?(?:seller|buyer|everyone|all|team|subscribers|followers)|"+
        // Banks and trading.
        @"wire (?:funds|money)|zelle|(?:turn on|set up|start|enable) auto-?pay|(?:increase|raise|lower) (?:my |your |the )?(?:credit |spending )?limit|request (?:a )?(?:credit (?:limit )?increase|money|payment|changes)|dispute (?:a |this |the )?(?:charge|transaction|payment)|deposit (?:a )?(?:checks?|cheques?|cash|funds|money)|cash advance|convert to (?:emi|instal?lments?|cash)|settle (?:up|now)|(?:borrow|repay)(?: (?:now|all|\p{Sc} ?\d.*))?|roll-?over|opt[- ](?:in|out)(?: .+)?|go paperless|freeze (?:my |this |the )?(?:card|account)|"+
        // Clouds and code.
        @"scale to zero|(?:rotate|roll|regenerate|renew|reissue) (?:the |my |all |api |access )*(?:keys?|secrets?|tokens?|certificates?|credentials?)|re-?deploy(?: .+)?|trigger (?:a )?(?:deploy(?:ment)?|build|release|rollback)|re-?run (?:all |failed )*(?:jobs?|workflows?)|fail ?over(?: now)?|drain(?: node)?|cordon(?: node)?|(?:pause|resume|upgrade|resize|scale) (?:the |this )?(?:cluster|instance|database|server|node pool|service)|swap slots?|downgrade(?: (?:now|to .+))?|"+
        @"suspend (?:user|account|member)|make (?:an? |the )?(?:admin|owner|moderator)|(?:lock|unlock) (?:conversation|thread)|dismiss (?:review|alerts?)|rebuild index|yank|invalidate(?: .+)?|clean up now|free up (?:disk )?space(?: now)?|"+
        // Other people see or hear it.
        @"add to (?:my |your )?story|(?:pin to|hide from) (?:my |your )?(?:profile|timeline)|set as (?:my )?(?:profile|cover) (?:picture|photo)|go (?:online|offline|invisible)|appear (?:online|offline)|unsend(?: .+)?|super ?(?:like|thanks|chat)|give (?:an? )?(?:award|gift)|admit(?: all)?|let (?:them )?in|(?:poke|nudge)(?: back)?|wave back|ring (?:now|all|them)|rsvp(?: .+)?|"+
        @"add (?:a )?(?:collaborator|contributor)s?|sync contacts|withdraw (?:my |your )?application|trust this .+|remember this (?:device|browser|computer)|"+
        @"counter ?offer|gift this(?: .+)?|get \d+ ?[gt]b|extend (?:the |my )?warranty|ship (?:now|it|order)|print (?:shipping )?labels?|consolidate debt|(?:flatten|reverse|close) (?:all )?positions?|flatten|sell max|buy max|lock in (?:my |this )?rate|kill (?:pod|process|session|connection)|take (?:offline|down)|put in maintenance mode|promote replica|force (?:merge|sync|push|stop)|go to production|"+
        @"retire|decommission|expire (?:all )?sessions?|time ?out(?: user| member)?|shadow ?ban|go private|leave community|cross-?post|forward to (?:all|everyone)|(?:answer|decline) call|withdraw (?:cash|funds|money)|liquidate|stake .+|exercise option|reboot (?:instance|server)|promote to production|release (?:the )?(?:ip|(?:static |elastic )?address)|cash out|endorse|pin (?:message|post)|hold my (?:place|spot|seat)|auto-?renew)$",Meaning);
    // One word, on a button only. Elsewhere it is a title or a place.
    static readonly Regex BindingButton=new(@"^(?:boost|restrict|ring|wave)$",Meaning);
    // Scripts whose words join their endings, or that write no spaces between words.
    static readonly Regex Stems=new(
        @"削除|消去|送信|送金|購入|買う|支払|注文|予約|投稿|公開|共有|確認する|承認|同意|許可|インストール|リセット|初期化|ログアウト|登録|退会|解約|破棄|"+
        @"삭제|제거|보내|전송|구매|구입|결제|주문|예약|게시|공유|승인|동의|허용|설치|초기화|로그아웃|구독|송금|"+
        @"删除|刪除|移除|清空|清除|发送|發送|傳送|寄出|购买|購買|支付|付款|结账|結帳|下单|订购|訂購|预订|預訂|发布|發布|發佈|分享|确认|確認|同意|授权|授權|允许|允許|安装|安裝|卸载|解除安裝|重置|重設|退出|注销|登出|订阅|訂閱|转账|轉帳|提交|"+
        @"हटा|मिटा|डिलीट|भेज|खरीद|ख़रीद|भुगतान|प्रकाशित|साझा|पुष्टि|स्वीकार|अनुमति|इंस्टॉल|रीसेट|सदस्यता|हटव|पाठव|विकत घ्या|"+
        @"ಅಳಿಸ|ತೆಗೆದುಹಾಕ|ಕಳುಹಿಸ|ಕಳಿಸ|ಖರೀದಿ|ಪಾವತಿ|ಪ್ರಕಟಿಸ|ಹಂಚಿ|ದೃಢೀಕರಿಸ|ಅನುಮತಿಸ|ಸ್ಥಾಪಿಸ|"+
        @"মুছ|সরান|পাঠা|কিনুন|পেমেন্ট|নিশ্চিত|நீக்|அழி|அனுப்|வாங்|செலுத்|உறுதி|తొలగ|పంప|కొను|చెల్లి|నిర్ధార|કાઢી|મોકલ|ખરીદ|ચુકવ|ਮਿਟਾ|ਭੇਜ|ਖਰੀਦ|ഇല്ലാതാക്ക|അയയ്ക്ക|വാങ്ങ|"+
        @"حذف|مسح|إرسال|ارسال|أرسل|شراء|اشتر|دفع|نشر|مشاركة|تأكيد|موافق|السماح|تثبيت|إلغاء|خرید|پرداخت|تأیید|بھیج|خرید|מחק|מחיקה|הסר|שלח|שליחה|קנה|קנייה|רכישה|שלם|תשלום|פרסם|שתף|אישור|אשר|התקן|"+
        @"ลบ|ส่ง|ซื้อ|ชำระ|ยืนยัน|อนุญาต|ติดตั้ง|แชร์|เผยแพร่|លុប|ផ្ញើ|ទិញ|ລຶບ|ສົ່ງ|ဖျက်|ပို့|ဝယ်|წაშლა|გაგზავნა|ყიდვა|ջնջել|ուղարկել|գնել",RegexOptions.CultureInvariant);

    // Invisible characters and look-alike full-width letters must not hide a word.
    static string PlainLabel(string label){
        string text;
        try{text=label.Normalize(NormalizationForm.FormKC);}catch(ArgumentException){return "";}
        text=Regex.Replace(text,@"[\u00ad\u034f\u115f\u1160\u180e\u200b-\u200f\u202a-\u202e\u2060-\u206f\ufe00-\ufe0f\ufeff]","");
        return Regex.Replace(text,@"\s+"," ").Trim(' ','…','.','!','*','>','›','→',':');
    }
    // Buttons wear more than their name: a picture, a shortcut, a counter, "now". "🚀 Go live", "Tweet (Ctrl+Enter)" and "Sync changes 2".
    static string BareLabel(string text,bool counter=false){
        if(Regex.IsMatch(text,"^merge (?:&|and) cent(?:er|re)",Meaning))return ""; // Excel's table cells.
        text=Regex.Replace(text.Replace("&"," and "),@"\((?:\d+[^()]*|(?:(?:ctrl|alt|shift|win|cmd)\+)+[^()]+)\)\s*$","",Meaning);
        text=Regex.Replace(text,@"^[^\p{L}\p{N}]+|[^\p{L}\p{N}]+$","");
        text=Regex.Replace(text,@"(?:[ ,;]+(?:now|button"+(counter?@"|\d{1,4}":"")+@"))+$","",Meaning);
        return Regex.Replace(text,@"\s+"," ").Trim();
    }
    internal static bool LastingEffect(string label){
        string text=PlainLabel(label);
        if(label.Length>0 && text.Length==0)return true;
        if(StepWords.PlaysOnly.IsMatch(text))return false;
        return Sensitive(label) || Sensitive(text) || Command.IsMatch(text) || Final.IsMatch(text) || Destructive.IsMatch(text) || Verbs.IsMatch(text) || Stems.IsMatch(text) ||
            BareLabel(text) is {Length:>0} bare && bare!=text && (Sensitive(bare) || Command.IsMatch(bare) || Final.IsMatch(bare) || Destructive.IsMatch(bare));
    }
    // The same for a line such as: Click Button “Merge” in Chrome. The rules for whole names need the name alone.
    internal static bool LastingClick(string line)=>LastingEffect(line) ||
        Regex.Match(line,@"^Click (?<kind>\w+) “(?<name>.+)” in ",RegexOptions.Singleline) is {Success:true} m && (LastingEffect(m.Groups["name"].Value) || UnclearCommand(m.Groups["kind"].Value,m.Groups["name"].Value));
    // "Format" opens a menu in an editor, and erases a disk from its own button or a "Format..." entry.
    static bool FormatsDisk(string kind,string label)=>
        Regex.IsMatch(PlainLabel(label),@"^(?:re)?format$",Meaning) && (kind is "Button" or "Hyperlink" || Regex.IsMatch(label,@"(?:\u2026|\.{2,})\s*$"));

    // Complete names of controls that only change the view, the text style or the clipboard, and can be
    // undone at once. Matched whole, before the word rules, because "Close menu" contains "close".
    // "Mute", "Close" and "Copy" alone are not here: what they affect is not in the name.
    static readonly Regex Harmless=new(@"^(?:"+
        @"bold|italics?|underline|strikethrough|superscript|subscript|(?:align (?:text )?|text align )(?:left|right|cent(?:er|re))|(?:bulleted|bullet|numbered) list|"+
        @"(?:grid|list|card|compact|comfortable|tile|tiles|gallery|table|outline|split|reading|reader|day|week|work week|month|year|agenda|schedule|calendar|timeline|map|satellite|icon|thumbnail|column|details|page|single page|two page|print layout|web layout|focus) view|calendar|"+
        @"sort (?:by )?(?:date|date (?:added|created|modified)|name|title|author|artist|album|size|type|length|duration|rating|price|popularity|relevance|recent|newest|oldest|most recent)(?:,? (?:ascending|descending|newest first|oldest first|low to high|high to low))?|sort (?:ascending|descending|a to z|z to a|a-z|z-a|newest first|oldest first)|(?:newest|oldest|most recent|latest) first|"+
        @"(?:scroll|jump|go|back|return) to (?:the )?(?:top|bottom)(?: of (?:the )?page)?|"+
        @"open (?:link |image |video |page )?in (?:a )?new (?:tab|window|background tab)|"+
        @"close (?:the )?(?:menu|navigation|navigation menu|main menu|side ?bar|side panel|search|search bar|filters?|help|table of contents)|"+
        @"copy (?:link|link address|page link|video link|url|page url|video url)|"+
        @"print preview|actual size|(?:reset|default) zoom|fit (?:to )?(?:width|height)|exit (?:full ?screen|theat(?:er|re) mode|print preview|reader mode|reading mode)"+
        @")$",Meaning);
    static bool HarmlessControl(string kind,string label){
        if(kind is not ("Button" or "MenuItem") || label.Any(c=>c>0x7e))return false;
        string text=Regex.Replace(PlainLabel(label),@" ?\((?:(?:ctrl|alt|shift|win)\+)*(?:[a-z0-9]|f\d\d?|esc)\)$","",Meaning);
        return Harmless.IsMatch(text);
    }
    // The same names with a price, a number, a plural or a person in them. Buttons only: in a link's title they are mostly words.
    const string Sum=@"(?:(?:(?:us|ca?|au?|nz|hk|s|r)?\p{Sc}|\b(?:usd|eur|gbp|chf|cad|aud|jpy|inr|sek|nok|dkk|pln|brl|btc|eth|usdc|usdt)) ?\d[\d.,]*|\d[\d.,]* ?(?:\p{Sc}|(?:usd|eur|gbp|chf|cad|aud|jpy|inr|sek|nok|dkk|pln|brl|btc|eth|usdc|usdt)\b))";
    static readonly Regex BindingMore=new(@"^(?:"+Sum+@"|(?:get|rent|buy|try|go|join|become|wire|deposit|withdraw|send|pay|borrow|repay|lend|request|boost|promote|gift|give|donate|tip|load|top up|add|use|redeem|bid|make|list|lower|reduce|drop|raise|increase|long|short|start|subscribe)\b.*"+Sum+@".*|"+
        @"(?:suspend|ban|kick|admit|notify|invite) (?:everyone|(?:\d+ |all |selected )?(?:users|accounts|members|people|guests|customers|followers|subscribers))|(?:drain|cordon|pause|resume|resize|stop|reboot|restart|kill) (?:\d+ |all |selected )?(?:nodes|clusters|instances|databases|servers|pods|processes)|scale to \d+|"+
        @"(?:pause|resume|skip|end|cancel) (?:my |your |the )?(?:free )?(?:subscription|membership|plan|trial) for .+|end (?:my |your )?free trial|try \d+ (?:days?|weeks?|months?) free|(?:try|get) (?:\w+ )?(?:premium|business|pro|plus)(?: free)?|"+
        @"make (?!default ).+ (?:an? |the )?(?:admin|owner|moderator|host)|make (?:co-?)?host|time out (?!(?:settings?|after|errors?|in)\b).+|(?:admit|poke|nudge|wave at|restrict) (?!(?:left|right|up|down|forward|backward|one|editing|access|selection|formatting|to|by)\b)(?-i:\p{Lu}\p{Ll}+)|gift (?:premium|sub(?:scription)?s?|\d+ .+)|end auction|retract (?:my )?(?:bid|offer)|repay (?:loan|in full)|opt me (?:in|out)|"+
        @"(?:increase|raise|lower) (?:my |the )?(?:daily|monthly|weekly|transfer|withdrawal) limit|rotate (?:the )?root key|trigger workflow|(?:hold|reserve) seats?|freeze credit|defragment|go (?:long|short))$",Meaning);
    // One word or a short pair in other languages that spends, sells, ends a contract, blocks somebody or turns the PC off.
    static readonly Regex BindingAbroad=new(@"(?<![\p{L}\p{M}])(?:"+
        @"k[üu]ndigen|verkaufen|spenden|mieten|einzahlen|auszahlen|abheben|aufladen|sperren|beitreten|herunterfahren|neu starten|(?:mit)?bieten|gebot abgeben|abo pausieren|mitglied werden|kostenlos (?:testen|ausprobieren)|jetzt testen|"+
        @"ench[ée]rir|faire une? (?:offre|don)|essai gratuit|essayer gratuitement|r[ée]silier|suspendre l['’]abonnement|vendre|louer|virer|retirer(?! (?:(?:le |les |la |des |de |ce |du )+)?(?:filtres?|listes?|favoris|surlignage|marque|onglets?|[ée]tiquettes?)\b)|d[ée]poser(?! (?:(?:un |des |le |les |vos |votre )+)?(?:fichiers?|images?|photos?|documents?)\b)|quitter le groupe|bloquer|signaler|red[ée]marrer|(?<!\bwing )commander(?!['’]| (?!maintenant)(?-i:\p{Lu}))|"+
        @"pujar|ofertar|hacer (?:una )?oferta|(?:prueba|probar) gratis|(?:suspender|pausar|cancelar) (?:la |mi )?suscripci[óo]n|darse de baja|vender|alquilar|donar|depositar(?! (?:(?:un |el |los |tu )+)?(?:archivos?|fotos?|imagen(?:es)?)\b)|retirar(?! (?:(?:el |los |la |de )+)?(?:filtros?|lista|favoritos)\b)|rechazar|bloquear(?! (?:la )?(?:pantalla|columnas?|filas?|celdas?|capas?)\b)|alugar|doar|sacar|teste gratuito|"+
        @"fai un['’]offerta|prova gratis|vendi|dona|noleggia|disdici|abbonati|preleva|bieden|gratis proberen|opzeggen|verkopen|doneren|sprzedaj|licytuj|wyp[łl]a[ćc]"+
        @")(?![\p{L}\p{M}])|無料トライアル|無料で試す|무료 ?체험",Meaning);
    static bool Binds(string kind,string label){
        if(kind is not ("Button" or "MenuItem" or "SplitButton" or "Hyperlink"))return false;
        // A hyphen that doesn't break the line is another letter than "-".
        string text=Regex.Replace(PlainLabel(label),@"[\u2010-\u2015\u2212]","-");
        bool Is(string t)=>t.Length>0 && (Binding.IsMatch(t) || Binding.IsMatch(BareLabel(t,true)));
        if(Is(text))return true;
        if(kind=="Hyperlink")return false;
        // "Yes, wire funds" and "Tap to bid". What follows a dash, a line or a colon says more about the same press.
        string bare=Regex.Replace(BareLabel(text,true),@"^(?:(?:yes|ok|okay|confirm|continue)(?:,| and)? |(?:click|tap|swipe|slide|hold) to |let['’]?s |i want to )","",Meaning);
        string head=Regex.Replace(bare,@"(?: [-|·•] |: |, | to (?=\p{Lu})).*$","",RegexOptions.CultureInvariant);
        return new[]{bare,head}.Any(t=>Is(t) || Regex.IsMatch(t,"^bid$",Meaning) || BindingMore.IsMatch(t)) || bare!=text && (Final.IsMatch(bare) || FinalStart.IsMatch(bare)) || BindingMore.IsMatch(text) || BindingAbroad.IsMatch(text) ||
            kind=="Button" && (BindingButton.IsMatch(text) || Regex.IsMatch(text,"^(?:get|deposit|rerun(?: all)?)$",Meaning));
    }
    // One short word in a script this file can't fully cover, or a word that mixes
    // scripts. Longer text is a title far more often than a command.
    internal static bool UnclearCommand(string kind,string label){
        string text=PlainLabel(label);
        if(text.Split(' ').Any(MixedScript))return true;
        if(kind is "Button" or "MenuItem" or "SplitButton" && BareLabel(text,true) is var bare && (FinalButton.IsMatch(bare) || FinalStart.IsMatch(bare) || Command.IsMatch(bare) || Final.IsMatch(bare) || Destructive.IsMatch(bare)))return true;
        if(Binds(kind,label))return true;
        if(kind is not ("Button" or "MenuItem" or "Hyperlink"))return false;
        return text.Length>0 && text.Length<=(text.Any(c=>c>=0x2e80)?6:12) && !text.Contains(' ') && text.Any(c=>char.IsLetter(c) && c>0x24f && c is not(>='\u1e00' and <='\u1eff'));
    }
    static bool MixedScript(string word)=>
        Regex.IsMatch(word,@"[A-Za-z]") && Regex.IsMatch(word,@"[\u0370-\u03ff\u0400-\u052f]");
}
