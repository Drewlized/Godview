using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum PlayerDo{Skip,GoTo,Speed,Captions,Volume,Mute,Episode,SkipPart,Pip}

/// <summary>
/// What a player is asked to do beyond play and pause: "skip 30 seconds", "play it at 1.5 speed", "turn the subtitles on",
/// "set the video to 40 percent", "next episode", "pop the video out". Pure code. The whole request must fit.
/// </summary>
/// <param name="Amount">Seconds for Skip and GoTo, the factor for Speed, percent for Volume, 1 or -1 for Episode.</param>
/// <param name="Step">Amount is a change, not a value: "faster" is 1, "a bit louder" is 10.</param>
/// <param name="Player">"music", "video", a program such as "spotify", or "" when it isn't said.</param>
/// <param name="Sure">The words can only mean a player. Otherwise they count only while the window in front shows one.</param>
internal sealed record PlayerJob(PlayerDo Do,double Amount=0,bool On=true,bool Step=false,string Player="",bool Sure=true)
{
    const string Video="videos?|vid|movie|film|clip|show|episode|stream|trailer|youtube|netflix|twitch";
    const string Music="music|song|track|tune|podcast|audio ?book|album|playlist";
    const string Apps="spotify|vlc|apple music|itunes|tidal|deezer|amazon music|media player|chrome|edge|firefox|brave|opera|vivaldi";
    const string Named="(?:(?:the|this|that|my) )?(?<who>"+Video+"|"+Music+"|player|playback|"+Apps+")(?: (?:video|player|app|tab))?";
    const string It="(?<it>it|this|that)";
    const string Thing="(?:"+Named+"|"+It+")";
    const string Where="(?: (?:in|on|of|for) (?:"+Named+"|(?:the|this) (?:page|tab|browser)))?";
    const string Few="a (?:little )?(?:bit|little|tad)|some";
    const string Length="(?<len>half a minute|(?:[a-z0-9.]+ ){1,3}?(?:seconds?|secs?|minutes?|mins?)(?: and (?:a half|(?:[a-z0-9]+ ){1,3}(?:seconds?|secs?)))?|"+Few+")";

    static Match? Is(string q,string pattern)=>Regex.Match(q,"^(?:"+pattern+")$",RegexOptions.CultureInvariant) is {Success:true} m?m:null;
    static string Plain(string text)
    {
        string q=text.ToLowerInvariant().Replace("’","'").Replace("'s"," s").Replace("'","").Replace("%"," percent ").Replace("×","x");
        q=Regex.Replace(q,@"(?<=\d),(?=\d)",".");
        q=Regex.Replace(q,@"(?<!\d)[.:]|[.:](?!\d)|[^\p{L}\p{N}.:]+"," ");
        q=Regex.Replace(Regex.Replace(q,@"\b(?:sub titles|sub title)\b","subtitles")," +"," ").Trim();
        q=Regex.Replace(q,"^(?:(?:hey|ok|okay|so|now|and|then|please|just|quickly|orbit|godview|(?:can|could|would|will) (?:you|we|i)|i (?:want|need|would like|d like)(?: you)?(?: to)?|lets|go ahead and) )+","");
        return Regex.Replace(q,"(?: (?:please|now|right now|for me|again|real quick|quickly|thanks))+$","");
    }
    static string Who(Match m)
    {
        string who=m.Groups["who"].Value;
        return who==""?"":Regex.IsMatch(who,"^(?:"+Apps+")$")?who:Regex.IsMatch(who,"^(?:"+Music+")$")?"music":Regex.IsMatch(who,"^(?:"+Video+")$")?"video":"";
    }
    static double? Number(string words)
    {
        if(double.TryParse(words,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double n))return n;
        if(words is "a" or "an" or "one")return 1;
        if(words is "a couple of" or "a couple")return 2;
        if(words is "a few")return 3;
        if(Regex.Match(words,"^(?<a>.+?) (?:and a half)$") is {Success:true} half)return Number(half.Groups["a"].Value)+0.5;
        if(Regex.Match(words,"^(?<a>.+?) point (?<b>[a-z0-9]+(?: [a-z0-9]+)?)$") is {Success:true} point && Number(point.Groups["a"].Value) is {} whole){
            // "One point two five" is 1.25.
            string digits=string.Concat(point.Groups["b"].Value.Split(' ').Select(w=>Actions.SpokenNumber(w)?.ToString()??"x"));
            return double.TryParse(whole.ToString(CultureInfo.InvariantCulture)+"."+digits,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double all)?all:null;
        }
        return Actions.SpokenNumber(words);
    }
    /// <summary>"A minute and a half" is 90, "a bit" is 10.</summary>
    static double? Seconds(string words)
    {
        if(Regex.IsMatch(words,"^(?:"+Few+")$"))return 10;
        if(words=="half a minute")return 30;
        var m=Regex.Match(words,"^(?<n>.+?) (?<u>seconds?|secs?|minutes?|mins?)(?: and (?:(?<half>a half)|(?<s>.+?) (?:seconds?|secs?)))?$");
        if(!m.Success || Number(m.Groups["n"].Value) is not {} n)return null;
        bool minutes=m.Groups["u"].Value.StartsWith('m');
        double all=n*(minutes?60:1);
        if(m.Groups["half"].Success)all+=minutes?30:0.5;
        if(m.Groups["s"].Success){if(!minutes || Number(m.Groups["s"].Value) is not {} s)return null;all+=s;}
        return all is >0 and <=4*3600?all:null;
    }
    static double? Rate(string words)
    {
        words=Regex.Replace(words,"(?: times| x)$","");words=Regex.Replace(words,@"(?<=\d)x$","");
        double? n=words switch{"normal" or "regular" or "standard" or "the normal" or "original"=>1,"double" or "twice"=>2,"triple"=>3,"half"=>0.5,"quarter"=>0.25,_=>Number(words)};
        return n is >=0.1 and <=16?n:null;
    }

    internal static PlayerJob? Read(string text)
    {
        if(text.Length>110 || text.IndexOfAny(['"','“','”','\n','\r'])>=0 || Regex.IsMatch(text,@"[-−–]\s*\d"))return null;
        string q=Plain(text);
        Match? m;
        // Forwards and back.
        const string fore="ahead|forwards?|further|on",back="back|backwards?";
        if((m=Is(q,$"(?:(?:skip|jump|go|move|seek|scrub)(?: {Thing})? (?<way>{fore}|{back})|(?<way>fast forward|forward|rewind|skip|back)(?: {Thing})?)(?: by)? {Length}{Where}")??
              Is(q,$"(?:skip|jump|go|move|seek|scrub)(?: {Thing})?(?: by)? {Length} (?<way>{fore}|{back}){Where}")??Is(q,$"{Length} (?<way>{fore}|{back}){Where}")??
              Is(q,$"(?<way>fast forward|rewind)(?: {Thing})?{Where}")) is not null){
            string len=m.Groups["len"].Value,way=m.Groups["way"].Value;
            // "Go back a bit" can mean the page.
            if((len=="" || Seconds(len) is {} by && by>0) && !(m.Groups["way"].Value=="back" && m.Groups["who"].Value=="" && Regex.IsMatch(len,"^(?:"+Few+")$")))
                return new(PlayerDo.Skip,(Regex.IsMatch(way,"^(?:"+back+"|rewind)$")?-1:1)*(len==""?10:Seconds(len)!.Value),Player:Who(m));
            return null;
        }
        if((m=Is(q,$"(?:skip|jump|go|move|seek|scrub)(?: {Thing})?(?: (?:ahead|back|forward))? to (?:(?<clock>\\d{{1,2}}(?::\\d\\d){{1,2}})|(?:the )?minute (?<min>[a-z0-9]+)|(?:the )?(?<min>[a-z0-9]+(?: [a-z]+)?) minutes?(?: mark)?|(?:the )?{Length}(?: mark| in))(?: mark| in)?{Where}")) is not null){
            double? at=m.Groups["clock"].Success?m.Groups["clock"].Value.Split(':').Aggregate(0.0,(sum,p)=>sum*60+int.Parse(p)):m.Groups["min"].Success?Number(m.Groups["min"].Value)*60:Seconds(m.Groups["len"].Value);
            // "Go to 2:30" can mean a calendar.
            return at is >=0?new(PlayerDo.GoTo,at.Value,Player:Who(m),Sure:m.Groups["who"].Value!=""):null;
        }
        // Speed.
        const string value="(?<n>[a-z0-9.]+(?: [a-z0-9.]+){0,4}?)";
        if((m=Is(q,$"(?:play|run|watch|put|set|make|get)(?: {Thing})?(?: (?:at|on|in|to))? {value}(?: x)? (?:the )?(?:playback |play )?speed{Where}")??Is(q,$"(?:play|run|watch|put|set)(?: {Thing})? (?:at|on|in|to) (?<n>[0-9.]+x|{value[5..^1]} (?:times|x)){Where}")??
              Is(q,$"(?:(?:set|change|put|turn|bring|make) )?(?:(?:the|its) )?(?:(?:playback|play|video) )?speed(?: of {Thing})? (?:to |at |up to |down to |back to )?{value}(?: speed)?{Where}")??Is(q,$"(?:(?:back to|use) )?{value} speed{Where}")) is not null && Rate(m.Groups["n"].Value) is {} rate)
            return new(PlayerDo.Speed,rate,Player:Who(m),Sure:m.Groups["who"].Value!="" || q.Contains("playback"));
        const string amount="(?:(?:a (?:little )?bit|a little|a lot|much|way) )?";
        if((m=Is(q,$"(?:play|make|run|watch|get) {Thing} (?:go |play |run )?{amount}(?<way>faster|slower|quicker)")??Is(q,$"(?<way>speed|slow) {Thing} (?:up|down)(?: {Few})?")??Is(q,$"(?<way>speed up|slow down) {Thing}(?: {Few})?")) is not null)
            return new(PlayerDo.Speed,m.Groups["way"].Value.StartsWith("slow")?-1:1,Step:true,Player:Who(m),Sure:m.Groups["who"].Value!="");
        // Captions. Without a player in front these can be Windows' own.
        const string cc="(?:(?:the|its|some|any|english) )?(?:closed )?(?:captions?|subtitles?|subs|cc)(?: (?:for|of|on) "+Thing+")?";
        if((m=Is(q,$"(?:turn|switch|put|get) (?<s>on|off) {cc}{Where}")??Is(q,$"(?:turn|switch|put|get) {cc} (?:back )?(?<s>on|off){Where}")??Is(q,$"{cc} (?<s>on|off){Where}")??Is(q,$"(?<s>show|enable|add|hide|disable|remove|get rid of|take off|activate|deactivate)(?: me)? {cc}{Where}")??Is(q,$"(?:play|watch) {Thing} (?<s>with|without) {cc}")) is not null)
            return new(PlayerDo.Captions,On:m.Groups["s"].Value is "on" or "show" or "enable" or "add" or "activate" or "with",Player:Who(m),Sure:false);
        // The volume of one player. Without a name it is the volume of the PC, which has its own rules.
        const string level="(?<n>[a-z0-9]+(?: [a-z]+)?)(?: percent)?";
        const string vol="(?:volume|sound|audio)";
        if((m=Is(q,$"(?:turn|set|put|change|bring|lower|raise|drop|crank)(?: (?:up|down))? (?:{Named}(?: s)?(?: {vol})?|(?:the )?{vol} (?:of|on|in|for) {Named})(?: (?:up|down))? (?:to|at) {level}")??Is(q,$"{Named}(?: s)? {vol} (?:to |at )?{level}")) is not null){
            int? n=m.Groups["n"].Value switch{"half" or "half volume"=>50,"full" or "max" or "maximum" or "full volume"=>100,"minimum" or "the minimum"=>0,var w=>Actions.SpokenNumber(w)};
            return n is >=0 and <=100?new(PlayerDo.Volume,n.Value,Player:Who(m)):null;
        }
        if((m=Is(q,$"(?:turn|bring) (?:(?<way>up|down) {Named}(?: s)?(?: {vol})?|{Named}(?: s)?(?: {vol})? (?<way>up|down))(?: by (?<n>[a-z0-9]+(?: [a-z]+)?)(?: percent)?| (?<few>{Few}|a lot))?")??Is(q,$"make {Named} (?:(?<few>{Few}|a lot) )?(?<way>louder|quieter)")) is not null){
            // What is heard as music is the sound of the PC to most people, and that has its own rules.
            if(Who(m)=="music")return null;
            int? by=m.Groups["n"].Success?Actions.SpokenNumber(m.Groups["n"].Value):m.Groups["few"].Value=="a lot"?30:10;
            return by is >0 and <=100?new(PlayerDo.Volume,m.Groups["way"].Value is "up" or "louder"?by.Value:-by.Value,Step:true,Player:Who(m)):null;
        }
        if((m=Is(q,$"(?<s>mute|unmute|un mute|silence) {Named}")) is not null)return new(PlayerDo.Mute,On:!m.Groups["s"].Value.StartsWith("un"),Player:Who(m));
        // Episodes and the parts that people skip.
        if((m=Is(q,$"(?:(?:(?:play|go|skip|jump|start|watch|put on|move|show)(?: (?:on|ahead|back|me))?(?: (?:to|onto))? )?(?:the )?(?<way>next|following|previous|last) (?:episode|ep)|(?:skip|finish) (?:this|the) (?:episode|ep)){Where}")) is not null)
            return new(PlayerDo.Episode,m.Groups["way"].Value is "previous" or "last"?-1:1,Player:Who(m),Sure:false);
        if((m=Is(q,$"skip (?:past |over )?(?:(?:the|this|that) )?(?:opening )?(?<what>intro|introduction|opening|theme song|recap|credits|outro|ads?|advert(?:isement)?s?|commercials?)(?: song)?{Where}")) is not null)
            return new(PlayerDo.SkipPart,m.Groups["what"].Value switch{"recap"=>2,"credits" or "outro"=>3,var w when Regex.IsMatch(w,"^(?:ad|com)")=>4,_=>1},Player:Who(m),Sure:false);
        const string pip="(?:(?:a )?picture ?in ?picture|pip)(?: mode| view| window)?";
        if((m=Is(q,$"(?:(?:put|play|show|watch|open|make|move|turn|get)(?: {Thing})? )?(?:(?:in|into|to|on|as) )?{pip}(?: on)?(?: (?:for|with) {Thing})?|(?:enter|start|turn on|switch to|use) {pip}|pop {Thing} out|pop out {Thing}|(?:turn|switch) {pip} on")) is not null)
            return new(PlayerDo.Pip,Player:Who(m),Sure:false);
        if((m=Is(q,$"(?:exit|close|leave|stop|end|turn off|get out of|quit) (?:the )?{pip}|(?:turn|switch) {pip} off|pop {Thing} back in")) is not null)return new(PlayerDo.Pip,On:false,Sure:false);
        return null;
    }

    /// <summary>1.5 for "1.5", "1.5x", "1,5×" and 1 for "Normal": an entry of a speed menu. Null for anything else.</summary>
    internal static double? Option(string? name)
    {
        string s=(name??"").Trim().ToLowerInvariant().Replace(',','.').Replace('×','x');
        if(Regex.IsMatch(s,@"^(?:normal|standard|regular|default|normale|normaal|normalny|обычная|標準|标准|正常|보통)(?: speed)?$"))return 1;
        var m=Regex.Match(s,@"^(?<n>\d(?:\.\d{1,2})?) ?(?:x|times)?(?: speed)?(?: ?\(?(?:normal|standard|default|normale)\)?)?$");
        return m.Success && double.Parse(m.Groups["n"].Value,CultureInfo.InvariantCulture) is >0 and var n?n:null;
    }
    /// <summary>The entry to choose, as a place in the list. -1 when the player doesn't offer it.</summary>
    internal static int PickSpeed(IReadOnlyList<double?> options,PlayerJob job,double now)
    {
        var all=Enumerable.Range(0,options.Count).Where(i=>options[i]!=null).ToList();
        if(!job.Step)return all.FirstOrDefault(i=>Math.Abs(options[i]!.Value-job.Amount)<0.011,-1);
        var way=all.Where(i=>job.Amount>0?options[i]>now+0.01:options[i]<now-0.01).ToList();
        return way.Count==0?-1:job.Amount>0?way.MinBy(i=>options[i]):way.MaxBy(i=>options[i]);
    }
    internal static string Clock(double seconds)
    {
        var t=TimeSpan.FromSeconds(Math.Max(0,Math.Round(seconds)));
        return t.TotalHours>=1?$"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}":$"{t.Minutes}:{t.Seconds:00}";
    }
    internal static string Times(double rate)=>rate==1?"normal speed":rate.ToString("0.##",CultureInfo.InvariantCulture)+"x";
}

/// <summary>What the controls around a video are called. No Windows calls here.</summary>
internal static class PlayerParts
{
    static string Clean(string? label)=>Desktop.Words(Regex.Replace((label??"").Trim(),@"\s*[\(（][^()（）]{1,14}[\)）]","")).Trim();
    static Regex Any(string names)=>new("^(?:"+names+")$",RegexOptions.CultureInvariant);
    static readonly Regex caption=Any("(?:(?:turn on|turn off|show|hide|enable|disable|toggle|switch on|switch off) )?(?:the )?(?:subtitles? (?:closed )?captions?|closed captions?|captions?|subtitles?|subs|cc|audio and subtitles|audio subtitles|subtitles? and audio|untertitel|subtítulos|sous titres|sottotitoli|legendas|ondertiteling|ondertitels|napisy|субтитры|字幕|자막)(?: (?:on|off|menu|settings|unavailable|\\d+|c))?|show closed captions menu");
    static readonly Regex captionEntry=new("^(?:show )?(?:closed )?(?:subtitles?|captions?|untertitel|subtítulos|sous titres|sottotitoli|legendas|ondertiteling|napisy|субтитры|字幕|자막)\\b",RegexOptions.CultureInvariant);
    const string speeds="(?:playback speed|playback rate|play speed|speed|wiedergabegeschwindigkeit|geschwindigkeit|velocidad(?: de reproducción)?|vitesse(?: de lecture)?|velocità(?: di riproduzione)?|velocidade(?: d[ae] reprodução)?|afspeelsnelheid|prędkość odtwarzania|скорость(?: воспроизведения)?|再生速度|播放速度|재생 속도)";
    static readonly Regex speed=Any("(?:show |change |set )?"+speeds+"(?: menu| settings| button)?(?: (?:normal|\\d.*))?");
    static readonly Regex options=Any("settings|video settings|player settings|playback settings|show more media controls|more media controls|more options|more controls|more|options|einstellungen|weitere optionen|configuración|ajustes|paramètres|impostazioni|configurações|definições|instellingen|ustawienia|настройки|設定|设置|설정");
    static readonly Regex pip=Any("(?:(?:enter|open|toggle|exit|leave|start) )?(?:picture in picture|pip)(?: mode| player)?|pop out(?: (?:this |the )?video| player)?|bild im bild(?: modus)?|imagen en imagen|imagen dentro de imagen|image dans l image|picture in picture öffnen|picture in picture ausschalten|画中画|ピクチャー イン ピクチャー|pip 모드");
    static readonly Regex next=Any("(?:(?:play|go to|watch|start) )?(?:the )?next (?:episode|ep)|next episode .{1,60}|nächste (?:episode|folge)|(?:siguiente|próximo) episodio|episodio siguiente|épisode suivant|prossimo episodio|episodio successivo|próximo episódio|volgende aflevering|następny odcinek|следующ(?:ая серия|ий эпизод)|次のエピソード|下一集|다음 화|다음 에피소드");
    static readonly Regex previous=Any("(?:(?:play|go to|watch) )?(?:the )?previous (?:episode|ep)|vorherige (?:episode|folge)|episodio anterior|épisode précédent|episodio precedente|episódio anterior|vorige aflevering|предыдущ(?:ая серия|ий эпизод)|前のエピソード|上一集|이전 화");
    static readonly Regex[] skips=[Any("skip (?:the )?(?:intro|introduction|opening)|intro überspringen|saltar (?:la )?intro(?:ducción)?|omitir intro|passer l intro|salta intro|pular (?:a )?abertura|イントロをスキップ|跳过片头"),
        Any("skip (?:the )?recap|rückblick überspringen|saltar (?:el )?resumen|omitir resumen|passer le récapitulatif|salta riepilogo|pular resumo"),
        Any("skip (?:the )?(?:credits|outro|ending)|abspann überspringen|saltar (?:los )?créditos|omitir créditos|passer le générique|pular créditos"),
        Any("skip(?: the)? (?:ads?|advert|adverts|advertisement)|anzeigen? überspringen|werbung überspringen|(?:saltar|omitir) (?:anuncios?|publicidad)|(?:ignorer|passer) (?:les annonces|l annonce|la pub)|salta annunci(?:o)?|pular anúncios?|広告をスキップ|跳过广告|광고 건너뛰기")];
    static readonly Regex seek=new("\\b(?:scrubber|seek|progress|timeline|time slider|playhead|seekbar)\\b|^(?:seek slider|zeitleiste|barra de progreso|curseur de recherche)$",RegexOptions.CultureInvariant);
    static readonly Regex off=Any("(?:(?:subtitles?|captions?) )?(?:off|none|disabled)|(?:turn|switch) off(?: (?:subtitles|captions))?|no (?:subtitles|captions)|aus|desactivad[oa]s?|désactivés?|non attivi|desativad[oa]s?|uit|выкл\\w*|オフ|关闭|사용 안함");
    static readonly Regex notTrack=new("\\b(?:auto translate|options|settings|back|add|search|size|style|customi[sz]e|upload|audio|quality|speed|menu)\\b",RegexOptions.CultureInvariant);

    internal static bool Captions(string? label)=>caption.IsMatch(Clean(label));
    internal static bool CaptionEntry(string? label)=>captionEntry.IsMatch(Clean(label));
    internal static bool EndsOff(string? label)=>Regex.IsMatch(Clean(label),"(?:captions|subtitles|menu|untertitel|subtítulos|sous titres) (?:off|aus|desactivado|désactivés)$");
    internal static bool NoCaptions(string? label)=>Clean(label).EndsWith(" unavailable",StringComparison.Ordinal);
    internal static bool Speed(string? label)=>speed.IsMatch(Clean(label)) || Regex.IsMatch((label??"").Trim(),@"^\d(?:[.,]\d{1,2})? ?[x×]$",RegexOptions.IgnoreCase);
    internal static bool Options(string? label)=>options.IsMatch(Clean(label));
    /// <summary>Also the name of other things on a page.</summary>
    internal static bool General(string? label)=>Clean(label) is "more" or "options" or "more options" or "settings" or "more controls" or "einstellungen" or "weitere optionen" or "ajustes";
    internal static bool Pip(string? label)=>pip.IsMatch(Clean(label));
    internal static bool Episode(string? label,bool forward)=>(forward?next:previous).IsMatch(Clean(label));
    /// <param name="part">1 intro, 2 recap, 3 credits, 4 adverts.</param>
    internal static bool Skip(string? label,int part)=>part is >=1 and <=4 && skips[part-1].IsMatch(Clean(label));
    internal static bool Seek(string? label)=>seek.IsMatch(Clean(label));
    internal static bool Volume(string? label)=>Regex.IsMatch(Clean(label),"^(?:(?:media|video|player) )?volume(?: (?:slider|control|level))?$|^lautstärke$|^volumen$");
    internal static bool Mute(string? label,bool on)=>Regex.IsMatch(Clean(label),on?"^(?:mute|stummschalten|silenciar|désactiver le son|sound off)(?: m)?$":"^(?:unmute|stummschaltung aufheben|activar sonido|réactiver le son|sound on|turn on sound|tap to unmute|click to unmute)(?: m)?$");
    /// <summary>Whether captions are on, by what a button without a state promises to do: "Hide captions" is on. Null when the name doesn't say.</summary>
    internal static bool? CaptionsOn(string? label)=>Regex.IsMatch(Clean(label),"^(?:turn off|hide|disable|switch off)\\b")?true:Regex.IsMatch(Clean(label),"^(?:turn on|show(?! closed captions menu)|enable|switch on)\\b")?false:null;
    /// <summary>The entry of a list of captions: "Off", or the first language. -1 when there is none.</summary>
    internal static int Track(IReadOnlyList<string> entries,bool on)
    {
        for(int i=0;i<entries.Count;i++){
            string name=Clean(entries[i]);
            if(on?Language(entries[i]) && !off.IsMatch(name):off.IsMatch(name))return i;
        }
        return -1;
    }
    static readonly Lazy<HashSet<string>> languages=new(()=>CultureInfo.GetCultures(CultureTypes.NeutralCultures).SelectMany(c=>new[]{c.EnglishName,c.NativeName,c.DisplayName})
        .Select(n=>Clean(Regex.Replace(n,@"[\(（].*$",""))).Where(n=>n.Length>1 && !n.StartsWith("invariant",StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal));
    /// <summary>What a list of captions calls one of them: a language, "Track 1", "On". A chat name or "Buy now" is none.</summary>
    internal static bool Language(string? label)
    {
        string name=Regex.Replace(Clean(label)," (?:auto generated|automatic|auto|cc|sdh|captions?|subtitles?|forced|original|default|selected|\\d)$","");
        return languages.Value.Contains(name) || Regex.IsMatch(name,"^(?:on|(?:english|spanish|french|portuguese|german|chinese) (?:us|uk|united states|united kingdom|america|american|british|canada|india|australia|latin america|spain|mexico|france|brazil|brasil|portugal|germany|simplified|traditional|hong kong|taiwan)|(?:track|subtitles?|captions?) \\d{1,2})$");
    }
    /// <summary>What opened, sorted into menus: entries of one kind right under each other, on the picture. Everything else that is new on the page,
    /// such as a chat or an offer beside the video, is left out, and so is a name that buys, sends or deletes.</summary>
    internal static List<int[]> Menus(IReadOnlyList<(string Kind,string Name,Rectangle Box)> fresh,Rectangle film)
    {
        var left=Enumerable.Range(0,fresh.Count).Where(i=>fresh[i].Kind is "MenuItem" or "RadioButton" or "CheckBox" or "ListItem" or "Button").OrderBy(i=>fresh[i].Box.Top).ToList();
        var menus=new List<int[]>();
        while(left.Count>0){
            var menu=new List<int>{left[0]};left.RemoveAt(0);
            for(int k=0;k<left.Count;){
                var (kind,_,box)=fresh[left[k]];var (kind0,_,above)=fresh[menu[^1]];
                if(kind==kind0 && Math.Abs(box.Left-above.Left)<=24 && Math.Abs(box.Height-above.Height)<=Math.Max(6,above.Height/3) && box.Top>=above.Bottom-4 && box.Top-above.Bottom<=Math.Max(8,above.Height/2)){menu.Add(left[k]);left.RemoveAt(k);}
                else k++;
            }
            // Most of it lies on the picture. A list beside the video doesn't.
            if(menu.Count(i=>film.Contains(fresh[i].Box.Left+fresh[i].Box.Width/2,fresh[i].Box.Top+fresh[i].Box.Height/2))*2<=menu.Count)continue;
            // One such name, and this is no menu of a player.
            // The browsers' own menu has these too. They are never pressed from here.
            if(menu.Any(i=>Clean(fresh[i].Name) is not ("download" or "download media" or "mute" or "unmute") && (Desktop.LastingEffect(fresh[i].Name) || Desktop.UnclearCommand(fresh[i].Kind,fresh[i].Name))))continue;
            menus.Add(menu.ToArray());
        }
        return menus;
    }
    /// <summary>A list of speeds has the normal one and at least two others. A single "2" on the page is none.</summary>
    internal static bool Speeds(IReadOnlyList<string> names)=>names.Select(PlayerJob.Option).Where(v=>v!=null).Distinct().ToArray() is {Length:>=3} all && all.Contains(1d);
    /// <summary>A list of captions has "Off" and a language, or only languages.</summary>
    internal static bool Tracks(IReadOnlyList<string> names)=>names.Any(Language) && names.All(n=>Language(n) || off.IsMatch(Clean(n)) || notTrack.IsMatch(Clean(n)));
    // "Skip forward 10 seconds", "Rewind 10 seconds", "Go back 10s".
    internal static int Jump(string? label)
    {
        var m=Regex.Match(Clean(label),"^(?:(?:skip|seek|go|jump|fast) )?(?<way>forward|ahead|rewind|back|backward|backwards|replay)(?: by)? (?<n>5|10|15|20|30|60) ?(?:s|sec|secs|seconds?)?$|^(?:skip|seek) (?<n>5|10|15|30) ?(?:s|sec|secs|seconds?) (?<way>forward|ahead|back|backward)$");
        return !m.Success?0:int.Parse(m.Groups["n"].Value)*(m.Groups["way"].Value is "forward" or "ahead"?1:-1);
    }
}
