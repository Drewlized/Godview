using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum ReactKind{Click,SkipAd,Key,Color,Find}

/// <summary>
/// "Click Continue as soon as it appears", "skip the ad when you can", "press jump when the cactus comes", "click when it turns green",
/// "keep scrolling until you see shoes". One thing to wait for and one thing to do, both in the person's own words. No model is asked,
/// and nothing that is seen or heard later can change it. Pure code.
/// </summary>
/// <param name="Name">The control to press, what to look for while scrolling, or the color. "" means the thing under the mouse.</param>
/// <param name="Again">Every time, and not only once.</param>
internal sealed record ReactAsk(ReactKind Kind,string Name="",bool Again=false,char Key='\0',int Way=1)
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Lead=@"^(?:(?:hey|ok|okay|please|just|now|so|also|then|and|um+|uh+|god ?view|i (?:want|need|would like|'d like) you to|(?:can|could|would|will) you(?: please)?)[, ]+)*";
    const string When=@"(?<when>as soon as|the (?:moment|second|instant)(?: that)?|immediately when|right when|when(?:ever)?|once|every ?time(?: that)?|each time(?: that)?|any ?time(?: that)?|if)";
    const string Press=@"(?:click(?: on)?|press(?: on)?|hit|tap(?: on)?|push|select|choose)";
    // What makes a control usable. "Is done" and "finishes" belong to a job and not to a button.
    const string Shows=@"(?:(?:first |finally |ever )?(?:appears?|shows? up|show|pops? up|comes? up|turns? up|is (?:there|here|visible|showing|shown|up|on (?:the )?screen)|lights? up|becomes? (?:available|active|enabled|clickable|visible|possible)|gets? (?:enabled|active)|is (?:available|active|enabled|clickable|ready|lit(?: up)?|not gr[ae]y(?:ed out)?(?: any ?more)?|no longer gr[ae]y(?:ed out)?)|can be (?:clicked|pressed)|(?:i|you) can (?:click|press) (?:it|that|this)|lets (?:me|you))(?: again)?)";
    const string It="(?:it|this|that|this button|that button|the button|this one)";
    const string Thing=@"(?:(?:the|a|an|that|this) )?(?:(?:button|link) (?:called |named |that says )?)?(?<name>[^,]{1,48}?)(?: (?:button|link|icon))?";
    static readonly Regex
        // "Click Continue as soon as it appears."
        click=new(Lead+Press+" "+Thing+",? "+When+" (?:it|that|(?:the )?button|the \\k<name>(?: button)?|\\k<name>(?: button)?) "+Shows+"$",Options),
        // "Click it as soon as Continue appears", "press Next when the Next button lights up".
        clickIt=new(Lead+Press+" "+It+",? "+When+" "+Thing+" "+Shows+"$",Options),
        // "When Continue appears, click it."
        whenFirst=new(Lead+When+" "+Thing+" "+Shows+",? (?:then |just |please )*"+Press+" (?:it|that|(?:on )?(?:the )?button|(?:the )?\\k<name>(?: button)?)$",Options),
        ad=new(Lead+@"skip (?<what>(?:the|this|that|these|those|all|any|every|each)?(?: of)?(?: the)? ?(?:youtube |video )?(?:ads?|adverts?|advertisements?|commercials?))(?: (?:for me|automatically|right away))?(?:,? (?:as soon as|when(?:ever)?|once|the (?:moment|second)|if)(?: (?:you|i|we|it) (?:can|could|'s possible|is possible|lets? (?:you|me)(?: do it)?|are able to|are allowed to|may)| (?:possible|it appears|it comes up|the button (?:appears|shows up|is there)|(?:it|they|one|there(?:'s| is) one) (?:comes? up|appears?|shows? up|starts?|plays?)?)))?$",Options),
        adFirst=new(Lead+When+@" (?:an?|the|any) (?:ad|advert|advertisement|commercial)s? (?:comes? (?:up|on)|appears?|shows? up|starts?|plays?|is (?:on|playing)),? (?:then |just |please )*skip (?:it|them|that)$",Options),
        find=new(Lead+@"(?:keep(?: on)? |start |just |slowly |carry on )*(?:scroll|scrolling)(?: (?<way>up|down))?(?: (?:the|this) (?:page|list|site|website|window))?(?: (?<way>up|down))?,? (?:and (?:stop|tell me|pause) when|until|till|'?til) (?:(?:you|i|we) (?:can )?(?:see|find|spot|get to|reach|come to|come across|hit)|(?:there(?:'s| is| are)|it says|it shows|it gets to))(?: something (?:about|with|called)| the (?:words?|part|section|bit)(?: (?:about|called|that says|with))?)? (?<name>[^,]{2,60})$",Options);
    // Things that come towards the player in a game where one key is enough.
    const string Obstacle=@"(?:(?:the|a|an|any|each|every|another|next|those|these) )*(?:(?:big|small|next|green|red|little) )?(?:cact(?:us(?:es)?|i)|obstacles?|spikes?|blocks?|box(?:es)?|crates?|rocks?|stones?|barrels?|hurdles?|fences?|logs?|trees?|birds?|walls?|pipes?|bush(?:es)?|holes?|gaps?|something|one)";
    const string Comes=@"(?:comes?(?: (?:close|near|along|up|at (?:me|you|it|him)|towards? (?:me|you|it|him)))?|(?:is|are|'s) (?:coming|close|near|there|right there|approaching)(?: up)?|gets? (?:close|near|there)(?: enough)?|approach(?:es)?|arrives?|reach(?:es)?(?: (?:me|you|it|him|(?:the )?(?:dino(?:saur)?|player|runner|guy|character|box|cube)))?|shows? up|appears?)";
    const string Named=@"(?:the )?(?:(?:space ?bar|space|jump|up|down|left|right|(?-i:[A-Z])|(?:letter )?(?<letter>[a-z]))(?: (?:key|button|arrow|arrow key))?|(?:up|down|left|right) arrow(?: key)?)";
    static readonly Regex
        key=new(Lead+"(?:keep )?(?:press(?:ing)?|hit(?:ting)?|tap(?:ping)?|push(?:ing)?) (?<key>"+Named+")(?: (?:for me|to jump))?,? (?:"+When+"|as|just before|right before|before) "+Obstacle+" "+Comes+"$",Options),
        keyFirst=new(Lead+When+" "+Obstacle+" "+Comes+",? (?:then |just |please )*(?:(?:press|hit|tap|push) (?<key>"+Named+")|(?<key>jump))$",Options),
        jump=new(Lead+@"(?:keep )?(?:(?:make (?:it|him|her|the \w+) |help (?:me|the \w+) )?(?<key>jump)(?:ing)?)(?: (?:for me|over (?:all |each |every )?(?:of )?"+Obstacle+@"|(?:"+When+"|as) "+Obstacle+" "+Comes+@"))+$",Options),
        dino=new(Lead+@"play (?:the |this |chrome'?s? )*(?:dino(?:saur)?|t[- ]?rex|cactus)(?: (?:jump(?:ing)?|run(?:ner)?))?(?: game)?(?: (?:for me|in chrome))*$",Options);
    const string Colors="green|red|blue|yellow|orange|white|black|purple|pink|gr[ae]y";
    static readonly Regex color=new(Lead+"(?:"+Press+@"(?: (?:it|this|that|here|the (?:screen|box|circle|button|light|page|square|area)))?|(?:press|hit|tap|push) (?<key>(?:the )?space(?: ?bar)?)),? "+When+@" (?:it|this|that|the (?:\w+ )?(?:screen|box|circle|light|page|square|area|background|picture|dot|button|color|colour|thing)) (?:(?:turns?|goes|becomes?|is|gets?|changes? to|switch(?:es)? to|flash(?:es)?|'s) (?<color>"+Colors+@")|(?<color>changes?)(?: (?:its |the )?colou?r)?)$",Options);
    static readonly Regex talk=new(@"\b(?:don'?t|do not|never|how|why|what|did|does|example|means?|would|should|not until)\b|\?$",Options);
    static readonly Regex every=new("^(?:whenever|every|each|any)",Options);

    static string Clean(string text)=>Regex.Replace(Regex.Replace(text.Trim().Replace('’','\'').Trim('"','“','”'),@"\s+"," "),@"(?:,? (?:please|thanks|thank you|for me|ok|okay))+[.!]*$|[.!,]+$","",Options).TrimEnd(' ','.','!',',');
    /// <summary>Null when it is something else. Every word has to fit, so half of a longer request is never taken for one.</summary>
    internal static ReactAsk? Read(string request){
        string q=Regex.Replace(Clean(request),@"\b(it|that|this|button|there)'s\b","$1 is",Options);
        if(q.Length is <8 or >160 || q.Contains('\n'))return null;
        // "Can you …?" is a request. Any other question isn't, and neither is something that is not to happen.
        if(talk.IsMatch(Regex.Replace(q,Lead,"",Options).TrimEnd('?')) || q.EndsWith('?') && !Regex.IsMatch(q,@"^(?:\w+,? )?(?:can|could|would|will) you\b",Options))return null;
        q=q.TrimEnd('?');
        if(ad.Match(q) is {Success:true} a)return new(ReactKind.SkipAd,"Skip Ad",Again:Regex.IsMatch(a.Groups["what"].Value,@"\b(?:all|any|every|each)\b|s$",Options) || q.Contains("whenever",StringComparison.OrdinalIgnoreCase) || q.Contains("automatically",StringComparison.OrdinalIgnoreCase));
        if(adFirst.Match(q) is {Success:true} b)return new(ReactKind.SkipAd,"Skip Ad",Again:every.IsMatch(b.Groups["when"].Value) || Regex.IsMatch(q,@"\b(?:an|any) (?:ad|comm)",Options));
        if(find.Match(q) is {Success:true} f){
            string what=Regex.Replace(f.Groups["name"].Value.Trim(' ','"','“','”'),"^(?:the|a|an|some|any|my) ","",Options).Trim(' ','"','“','”');
            // The end of the page and "something I like" are no words that could stand there.
            if(what.Length<2 || Regex.IsMatch(what,@"^(?:(?:very )?(?:end|bottom|top|start|beginning)(?: of .+)?|it|this|that|them|something\b.*|anything\b.*|nothing\b.*|one|more|everything|enough|me|.*\b(?:i (?:like|want|need)|and (?:then )?(?:click|press|open|buy|send|select)\b).*)$",Options))return null;
            return new(ReactKind.Find,what,Way:f.Groups["way"].Value.Equals("up",StringComparison.OrdinalIgnoreCase)?-1:1);
        }
        if(dino.IsMatch(q))return new(ReactKind.Key,"obstacle",true,' ');
        foreach(var form in new[]{key,keyFirst,jump})if(form.Match(q) is {Success:true} k)
            return KeyOf(k.Groups["key"].Value,k.Groups["letter"].Value) is {} which?new(ReactKind.Key,"obstacle",true,which):null;
        if(color.Match(q) is {Success:true} c){
            string to=c.Groups["color"].Value.ToLowerInvariant();
            return new(ReactKind.Color,to.StartsWith("change",StringComparison.Ordinal)?"":to=="grey"?"gray":to,every.IsMatch(c.Groups["when"].Value),c.Groups["key"].Success?' ':'\0');
        }
        foreach(var form in new[]{whenFirst,clickIt,click})if(form.Match(q) is {Success:true} m && NameOf(m.Groups["name"].Value) is {} name)
            return new(ReactKind.Click,name,every.IsMatch(m.Groups["when"].Value));
        return null;
    }
    static char? KeyOf(string said,string letter){
        said=Regex.Replace(said.ToLowerInvariant(),@"^the |^letter | (?:key|button|arrow|arrow key)$","");
        said=Regex.Replace(said," (?:arrow|key)$","");
        return said switch{"jump" or "space" or "spacebar" or "space bar"=>' ',"up"=>'↑',"down"=>'↓',"left"=>'←',"right"=>'→',{Length:1} one when one[0] is >='a' and <='z'=>char.ToUpperInvariant(one[0]),_=>null};
    }
    // "" for "it": the thing under the mouse. Null for words that name nothing.
    static string? NameOf(string said){
        said=said.Trim(' ','"','“','”','\'');
        if(Regex.IsMatch(said,"^"+It+"$",Options))return "";
        if(Regex.IsMatch(said,@"^(?:here|there|me|them|left|right|middle|something|anything|everything|one|the|a|an|and|button|link|play and .*|.* (?:and|then) .*|(?:the )?(?:left|right|middle) (?:mouse )?(?:side|button)|space(?: ?bar)?|enter|return|esc(?:ape)?|tab|ctrl.*|control.*|alt.*|shift.*)$",Options))return null;
        // A control's name is short. A longer text is a story.
        return said.Split(' ').Length<=6?said:null;
    }

    /// <summary>The names it may press. All of them were said by the person, except for the ways to write "Skip ad".</summary>
    internal IEnumerable<string> Names()=>Kind switch{ReactKind.Click when Name!=""=>[Name],ReactKind.SkipAd=>SkipNames,_=>[]};
    internal static readonly string[] SkipNames=["Skip Ad","Skip Ads","Skip","Skip advert","Skip advertisement","Skip this ad","Skip commercial","Skip video ad","Werbung überspringen","Anzeige überspringen","Omitir anuncio","Omitir anuncios","Saltar anuncio","Passer l’annonce","Ignorer l’annonce","Ignorer les annonces","Pular anúncio","Pular anúncios"];

    // --- What Godview says.
    internal string KeyName=>Key switch{' '=>"the space bar",'↑'=>"the up arrow",'↓'=>"the down arrow",'←'=>"the left arrow",'→'=>"the right arrow",_=>Key.ToString()};
    string Often=>Again?" every time":" once";
    internal string Promise=>Kind switch{
        ReactKind.Click=>$"I’m watching this window and will press “{Name}”{Often} when it’s there",
        ReactKind.SkipAd=>Again?"I’m watching this window and will skip each ad when its button is there":"I’m watching this window and will skip the ad when the button is there",
        ReactKind.Key=>$"I’m watching this game and will press {KeyName} when something comes",
        ReactKind.Color=>$"I’m watching the spot under your mouse and will {(Key!='\0'?"press "+KeyName:"click it")}{Often} when it {(Name==""?"changes":"turns "+Name)}",
        _=>$"I’m scrolling until I see “{Name}”"}+". Say “stop”, press Esc or move the mouse to end it.";
    /// <summary>What stands on the sign at the top of the window for the whole time.</summary>
    internal string Sign{get{
        string short_=Name.Length>24?Name[..23]+"…":Name;
        return Kind switch{ReactKind.Click=>$"Watching for “{short_}”",ReactKind.SkipAd=>"Watching for the skip button",ReactKind.Key=>"Playing: "+KeyName,ReactKind.Color=>"Watching the color under your mouse",_=>$"Looking for “{short_}”"}+" · Esc stops me";
    }}
}

/// <summary>What must never be pressed by something that waits, because the person doesn't see the moment. Stricter than for an ordinary click.</summary>
internal static class ReactRules
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // An agreement to something that nobody has read yet, a purchase, other people, and proofs of being human.
    static readonly Regex never=new(@"\b(?:accept|agree|allow|approve|confirm|consent|authori[sz]e|grant|permit|trust|yes|i am|i'm|i do|robot|human|captcha|verify|verification|password|passcode|pin|log ?in|sign ?(?:in|up|on)|register|enrol+|checkout|cart|basket|bag|buy|order|pay|purchase|bid|bet|book|reserve|tickets?|claim|redeem|donate|tip|trade|sell|withdraw|deposit|transfer|"+
        @"send|submit|post|publish|share|reply|comment|tweet|call|answer|join|vote|like|follow|subscribe|invite|friend|delete|remove|erase|clear|discard|reset|format|uninstall|install|update|restart|shut ?down|turn off|overwrite|replace|save|upload|download|run|enable|disable|unlock|cancel|leave|quit|exit|end|decline|deny|reject)\b",Options);
    /// <summary>Whether this name is left to the person, whatever the window shows.</summary>
    /// <param name="lasting">The rule of every other click.</param>
    internal static bool Never(string name,Func<string,bool> lasting)=>name.Trim()=="" || never.IsMatch(name) || !Plain.IsMatch(SpokenOrder.Plain(name)) && lasting(name);
    /// <summary>The same for a name that the window shows and nobody said. A whole sentence is no button, so there only the ordinary rule counts.</summary>
    internal static bool Other(string name,Func<string,bool> lasting)=>name.Trim().Length<=60?Never(name,lasting):lasting(name);
    // The person named these, and what stands around them is read first.
    static readonly Regex Plain=new(@"^(?:start|begin|continue|proceed|next|play|pause|resume|skip|ok(?:ay)?|got it|retry|try again|play again|refresh|reload|show more|load more|close)$",Options);
    // They say nothing about what happens, so the words around them do.
    static readonly Regex empty=new(@"^(?:ok(?:ay)?|continue|proceed|next|start|begin|go|done|finish|got it|close|try again|retry)$",Options);
    static readonly Regex harm=new(@"\p{Sc} ?\d|\d ?(?:\p{Sc}|(?:usd|eur|gbp|euros?|dollars?)\b)|\b(?:delet\w*|remov(?:e|es|ing|al)|eras\w+|permanent(?:ly)?|can(?:not|'t|’t) be undone|undone|irreversibl\w+|los[et] (?:your|all|any|this)|purchas\w+|buy(?:ing)?|pay(?:ment|ing|s)?|charged?|billing|billed|subscri\w+|free trial|checkout|your order|place (?:the |an |your )?order|"+
        @"password|passcode|sign(?:ing)? in|log(?:ging)? in|your account|agree(?:s|ment|ing)?|accept(?:s|ing)?|terms|consent|privacy policy|licen[sc]e|permission|(?:wants?|would like) (?:to|access)|allow(?:s|ing)?|grant|install(?:s|ing|ation|er)?|uninstall\w*|(?:will be|to) (?:sent|shared|published|posted|overwritten|replaced)|send(?:s|ing)?|publish\w*|overwrit\w+|discard\w*|unsaved|format(?:ting)? (?:the|this|your)|factory|reset\w*|shut(?:ting)? down|restart\w*|"+
        @"administrator|make changes to|transfer\w*|withdraw\w*|donat\w+|robot|human|captcha)\b",Options);
    /// <summary>
    /// Why the control isn't pressed although it is the right one: what the texts around it say. Null when there is nothing. A question
    /// box puts its question above the button, or to the left of it.
    /// </summary>
    internal static string? Around(LiveControl it,IReadOnlyList<LiveControl> items){
        bool blank=empty.IsMatch(it.Name.Trim());
        var near=Rectangle.FromLTRB(it.Place.Left-620,it.Place.Top-(blank?420:140),it.Place.Right+620,it.Place.Bottom+(blank?160:60));
        foreach(var c in items){
            if(ReferenceEquals(c,it) || c.Name.Trim()=="" || c.Place==it.Place || !near.IntersectsWith(c.Place))continue;
            if(c.Kind=="Password")return "a password";
            // A button beside it says what else could be pressed, which only tells something about a name that says nothing.
            // In the same row, that is: "Sign in" at the top of a page has nothing to do with "Next" below.
            // The words in a link or button are listed once more by themselves. They belong to it.
            bool button=c.Pressable || items.Any(o=>o.Pressable && !ReferenceEquals(o,it) && o.Place.Width<620 && o.Place.Height<120 && o.Place.Contains(c.Place.X+c.Place.Width/2,c.Place.Y+c.Place.Height/2));
            if(button && (!blank || Math.Abs(c.Place.Y+c.Place.Height/2-it.Place.Y-it.Place.Height/2)>80))continue;
            string text=c.Name.Length>500?c.Name[..500]:c.Name;
            if(harm.IsMatch(text))return "something that needs your own answer";
            if(blank && text.TrimEnd().EndsWith('?'))return "a question";
        }
        return null;
    }
    // What a video page writes beside an ad. A bare "Skip" is also a part of setups, tours and games.
    static readonly Regex adMark=new(@"^(?:ad|ads|advertisement|sponsored|anzeige|werbung|gesponsert|publicidad|annonce|sponsorisé|patrocinado|an[uú]ncio)$|^ad (?:\d+ of \d+|[·•:-]? ?\d+:\d\d|will end in\b.*|\d+)|\b(?:my ad cent(?:er|re)|visit advertiser(?:'s site)?|why this ad|video will play after (?:the )?ads?|your video will (?:begin|resume|play)|skip (?:the )?ads? in|ad (?:ends|will end) in)\b",Options);
    internal static bool AdShown(IReadOnlyList<LiveControl> items)=>items.Any(c=>c.Name.Length<=80 && adMark.IsMatch(c.Name.Trim()));

    // --- Games
    // Other people are on the other side there, or money is.
    static readonly Regex peopleHost=new(@"(?:^|\.)(?:chess|lichess|chess24|roblox|fortnite|epicgames|krunker|typeracer|nitrotype|kahoot|quizizz|wayground|blooket|gimkit|geoguessr|boardgamearena|playok|pokerstars|wsop|stake|bet365|draftkings|fanduel|jklm|papergames|skribbl|gartic|garticphone|surviv|venge|ev|smashkarts|lolbeans|slowroads|pokemonshowdown|playdiplomacy|colonist|codenames|stumbleguys|faceit|battlefy)\.[a-z.]+$",Options),
        // Most games on such an address are against other people. Single ones live on these three.
        io=new(@"(?:^|\.)(?!(?:github|itch|gitlab)\.io$)[a-z0-9-]+\.io$",Options),
        peopleWords=new(@"\b(?:opponents?|multi-?player|match-?making|pvp|versus|1v1|ranked|elo|players? (?:online|joined|connected|left)|online players|lobby|(?:join|create|private|invite to) (?:a )?(?:room|game|match|party)|waiting for (?:other )?players?|spectat\w+|tournament|clan|guild|esports?|anti-?cheat|casino|slots?|poker|bet(?:s|ting)?|jackpot|real money)\b",Options);
    internal const string OnlyPages="I only play simple games for one person on a web page. In other programs I can’t tell whether other people play too, so I left it alone.";
    internal const string WithPeople="That looks like a game with other people or for money. I only play simple games for one person.";
    /// <summary>Null when it may play there. Everything but a page that shows no sign of other people is refused.</summary>
    internal static string? Game(bool browser,string address,string title,IEnumerable<string> texts){
        if(!browser)return OnlyPages;
        if(Regex.IsMatch(address,@"^(?:chrome|edge)://dino/?$",Options))return null;
        if(!Uri.TryCreate(address,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https" or "file"))return OnlyPages;
        if(peopleHost.IsMatch(uri.Host) || io.IsMatch(uri.Host) || peopleWords.IsMatch(title) || peopleWords.IsMatch(Regex.Replace(uri.AbsolutePath,"[^A-Za-z0-9]+"," ")))return WithPeople;
        return texts.Any(t=>t.Length<=200 && peopleWords.IsMatch(t))?WithPeople:null;
    }

    // --- Words while scrolling. "Shoes" is also in "Running shoe" and not in "Horseshoes".
    internal static bool Shows(LiveControl c,string what){
        if(c.Kind is "Edit" or "Password" or "ComboBox")return false; // What was typed into a search box isn't on the page.
        string text=SpokenOrder.Plain(c.Name.Length>2000?c.Name[..2000]:c.Name),want=SpokenOrder.Plain(what);
        if(want=="" || text=="")return false;
        string one=string.Join(" ",want.Split(' ').Select((w,i)=>i==want.Count(x=>x==' ')?Regex.Escape(Stem(w))+"(?:s|es)?":Regex.Escape(w)));
        return Regex.IsMatch(text,@"(?<!\S)"+one+@"(?!\S)",RegexOptions.CultureInvariant);
        static string Stem(string w)=>w.Length>4 && w.EndsWith("ches",StringComparison.Ordinal) || w.Length>4 && w.EndsWith("xes",StringComparison.Ordinal) || w.Length>5 && w.EndsWith("shes",StringComparison.Ordinal)?w[..^2]:w.Length>3 && w.EndsWith('s') && !w.EndsWith("ss",StringComparison.Ordinal)?w[..^1]:w;
    }

    /// <summary>The color of a spot in one word, or "" when it is none clearly.</summary>
    internal static string ColorName(int r,int g,int b){
        int max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),span=max-min;
        if(max<45)return "black";
        if(span<28)return min>215?"white":max is >=70 and <=200?"gray":"";
        if(span*100<max*28)return ""; // Too pale to call it by a name.
        double h=max==r?60.0*(g-b)/span:max==g?120+60.0*(b-r)/span:240+60.0*(r-g)/span;if(h<0)h+=360;
        return h switch{<16=>"red",<24=>"",<44=>"orange",<50=>"",<68=>"yellow",<78=>"",<168=>"green",<188=>"",<252=>"blue",<262=>"",<296=>"purple",<345=>"pink",_=>"red"};
    }
    /// <summary>What most of the spot around the mouse looks like. The mouse pointer itself isn't in the picture.</summary>
    internal static (int R,int G,int B)? Spot(LiveFrame f,Point at,int reach=14){
        var counts=new Dictionary<int,(int N,int R,int G,int B)>();int all=0;
        for(int y=at.Y-reach;y<=at.Y+reach;y+=2)for(int x=at.X-reach;x<=at.X+reach;x+=2){
            if(x<0 || y<0 || x>=f.Width || y>=f.Height)continue;
            int o=(y*f.Width+x)*4,b=f.Pixels[o],g=f.Pixels[o+1],r=f.Pixels[o+2];all++;
            int key=(r>>5)<<10|(g>>5)<<5|b>>5;var c=counts.GetValueOrDefault(key);counts[key]=(c.N+1,c.R+r,c.G+g,c.B+b);
        }
        if(all<20)return null;
        var most=counts.Values.MaxBy(c=>c.N);
        return most.N*2>=all?(most.R/most.N,most.G/most.N,most.B/most.N):null;
    }
}
