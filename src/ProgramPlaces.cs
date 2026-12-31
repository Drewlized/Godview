using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// Chat, mail and game programs have the same places under different names: the calls are "Calls", a file goes in with "Attach" or "Attach
/// file", a call starts with "Call", "Audio call" or "Voice call". A request says what is wanted, the window in front says what it is called
/// there. Nothing is pressed that doesn't show, and the names here permit nothing: what the shared rules call risky is asked about with
/// the button's real name, and what reaches other people is asked about always.
/// </summary>
internal static class ProgramPlaces
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    /// <summary>Which menu to look in when the thing doesn't show: the program's own one, or the one of the chat that is open.</summary>
    internal enum Menu{None,Own,This}
    /// <param name="Names">What programs call it, best first. "Start huddle*" also fits longer names.</param>
    /// <param name="Shows">Only a view. Nothing starts, changes or leaves the PC by going there.</param>
    /// <param name="Asks">It reaches others, or can't be taken back.</param>
    /// <param name="Row">Also a row of a list: a chat, a folder, a game.</param>
    /// <param name="Next">What is left for the person, when the press is only the beginning.</param>
    /// <param name="Who">The person that was named. The button only knows the chat that is open.</param>
    internal sealed record Wish(string[] Names,bool Shows=false,bool Asks=false,Menu In=Menu.None,bool Row=false,string Who="",bool Calls=false,string Next="")
    {
        /// <summary>0 when it is something else, otherwise the place in the list of names, from 1.</summary>
        internal int Rank(string kind,string label)
        {
            if(kind is "ListItem" or "TreeItem" or "DataItem"?!Row:kind is not ("Button" or "SplitButton" or "MenuItem" or "TabItem" or "Hyperlink" or "CheckBox" or "RadioButton") && !(kind=="ComboBox" && Shows && Names[0].StartsWith("Search",StringComparison.Ordinal)))return 0;
            string name=Desktop.PlainName(label);
            for(int i=0;i<Names.Length;i++){
                string n=Names[i];
                // "User: Drew" is a menu, "User settings" is not.
                if(n.EndsWith(":*",StringComparison.Ordinal)){if(label.StartsWith(n[..^1]+" ",StringComparison.OrdinalIgnoreCase))return i+1;continue;}
                bool longer=n.EndsWith('*');n=n.TrimEnd('*');
                if(Desktop.CalledExactly(n,label) || longer && name.StartsWith(n+" ",StringComparison.OrdinalIgnoreCase))return i+1;
            }
            // A row begins with its name: "Anna Berger, See you tomorrow, 12:04".
            return Row && Names.Length>0 && kind is "ListItem" or "TreeItem" or "DataItem" && Names[0].Length>2 && Desktop.Words(label).StartsWith(Desktop.Words(Names[0])+" ",StringComparison.Ordinal)?Names.Length+1:0;
        }
    }

    sealed record Program(Regex Process,string Said);
    static Program P(string process,string said)=>new(new("^(?:"+process+")$",Opt),said);
    // Programs where people talk, and programs that keep games. Elsewhere "library" and "calls" are everyday words.
    static readonly Program[] programs=[
        P(@"whatsapp[\w.]*","whats ?app"),P(@"ms-teams|teams","(?:microsoft |ms )?teams"),P("zoom","zoom"),P("slack","slack"),P("telegram","telegram"),P("signal","signal"),P("skype","skype"),P(@"webex\w*","webex"),
        P("viber","viber"),P(@"discord\w*","discord"),P("olk|outlook|hxoutlook","outlook"),P("thunderbird","thunderbird"),P(@"messenger|element|mattermost|line","messenger|element|mattermost|line"),
        P("xboxpcapp|xboxapp","(?:the )?xbox(?: app)?"),P("epicgameslauncher","epic(?: games)?(?: launcher)?"),P("steam|steamwebhelper","steam"),P("eadesktop","ea(?: app)?"),P("upc|ubisoftconnect","ubisoft(?: connect)?"),
        P(@"galaxyclient","gog(?: galaxy)?"),P(@"battle\.net","battle ?net")];
    internal static bool Knows(string process)=>programs.Any(p=>p.Process.IsMatch(process));

    static readonly Regex Before=new(@"^(?:(?:hey|hi|ok|okay|so|now|and|please|just|quickly|(?:can|could|would|will) you|i (?:want|need|would like|'d like)(?: you)? to|i'd like(?: you)? to|help me(?: to)?|let's|go ahead and|try to) )+",Opt),
        After=new(@"(?: (?:please|now|right now|for me|thanks|thank you|again|real quick|quickly|at the moment|currently))+$",Opt),
        Talk=new(@"\b(?:not|don't|dont|never|without|except|instead|unless|if|when|until|but|then|after|before|and|or|because|why|how|should|did he|did she|was|were|said|says)\b",Opt);
    // "Call mom tomorrow" is a plan, not a call now. "What meetings do I have tomorrow" only looks.
    static readonly Regex Later=new(@"^(?:(?:video ?|voice ?|audio ?)?call|ring|phone|dial|face ?time|give|start|make|begin|do|have|join|record|send|share|present|leave|write|message|text|reply|answer|forward|post)\b.*\b(?:later|tomorrow|tonight|soon|next (?:week|month|year|time)|(?:this|on|next) (?:morning|afternoon|evening|weekend|monday|tuesday|wednesday|thursday|friday|saturday|sunday)|in (?:a|an|\d+|\p{L}+) (?:bit|while|moment|seconds?|minutes?|hours?|days?|weeks?)|(?:at|around|by) (?:\d|noon|midnight|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|lunch|night))\b",Opt),
        Games=new(@"^(?:xboxpcapp|xboxapp|epicgameslauncher|steam|steamwebhelper|eadesktop|upc|ubisoftconnect|galaxyclient|battle\.net)$",Opt);
    const string Look=@"(?:show|open|see|view|go(?: over)? to|take me to|bring up|get|check|switch to|jump to|look at|let me (?:see|look at)|where (?:is|are|'?s)|pull up|find|list|what'?s in|what is in)(?: me)?",
        Art=@"(?:(?:the|my|all|all the|all my|our|this|that|his|her|their|people's|other people's) )";
    static bool Shown(string q,string what)=>Regex.IsMatch(q,$"^(?:{Look} {Art}?|{Art})(?:{what})$",Opt);
    static bool Is(string q,string what)=>Regex.IsMatch(q,$"^(?:{what})$",Opt);
    const string Chat=@"(?:chat|conversation|group|channel|dm|person|contact|user|guy)",Msg=@"(?:e ?mails?|mails?|messages?|this|that|it)",Person=@"(?<who>him|her|them|(?!(?:it|this|that|me|the|a|an|my|of|ring|up|in|out|on|off|for|back)\b)[\p{L}][\p{L}'-]*(?: (?!(?:a|an|the|on|up|over|with|by|now|back)\b)[\p{L}][\p{L}'-]*)?|my (?:mom|mum|mother|dad|father|brother|sister|wife|husband|boss|friend)|this (?:person|contact|chat|group|guy)|the (?:group|team|channel))";

    /// <summary>What a request wants in this program. Null when it is none of these, or names another program.</summary>
    internal static Wish? Read(string text,string process)
    {
        if(text.Length is <4 or >100 || programs.FirstOrDefault(p=>p.Process.IsMatch(process)) is not {} program)return null;
        if(text.IndexOfAny(['"','“','”','\n',':','@','/','\\'])>=0)return null;
        string q=Regex.Replace(text.Replace('\u2019','\''),@"[^\p{L}\p{N}' -]+"," ");q=Regex.Replace(q," +"," ").Trim();
        q=After.Replace(Before.Replace(q,""),"").Trim();
        // The program can be named anywhere: "open slack preferences", "go to my contacts in zoom". Another one means another window.
        bool named=false;
        if(programs.Any(p=>p!=program && Regex.IsMatch(q,$@"\b(?:in|on|from) (?:{p.Said})$",Opt)))return null;
        string cut=Regex.Replace(q,$@" (?:in|on|from|of|out of) (?:{program.Said})$","",Opt);named=cut!=q;q=cut;
        cut=Regex.Replace(q,$@"(?<=^(?:.* )?)(?:{program.Said}) (?=\p{{L}})","",Opt);named|=cut!=q;q=cut;
        q=After.Replace(q,"").Trim();
        if(q.Length<4 || Talk.IsMatch(q) || Later.IsMatch(q))return null;
        return Views(q,named) ?? Acts(q,named,Games.IsMatch(process)) ?? Called(q,named);
    }

    static Wish? Views(string q,bool named)
    {
        Wish See(params string[] names)=>new(names,Shows:true);
        if(Shown(q,"calls|call history|call list|call log|recent calls|missed calls|last calls|phone calls"))return See("Calls","Call history","Phone");
        if(Shown(q,"stories|status(?:es)?|status updates|status page") && !Is(q,".*my status(?:es)?"))return See("Status","Updates","Stories");
        if(Shown(q,"(?:starred|favou?rite|marked) messages?|starred (?:ones|stuff)"))return See("Starred messages","Starred","Favorites");
        if(Shown(q,"saved (?:messages|items|things|stuff|posts)|(?:things|stuff|messages) i saved|later list") || Is(q,"what did i save(?: for later)?"))return See("Saved Messages","Later","Saved items","Saved") with{In=Menu.Own};
        if(Shown(q,"archived? (?:chats?|messages|conversations)|archived"))return See("Archived","Archived chats");
        if(Shown(q,"threads?|thread list"))return See("Threads") with{Row=true};
        if(Shown(q,"(?:direct|private) messages|dms|private chats"))return See("Direct messages","DMs","Direct Messages") with{Row=true};
        if(Shown(q,"activity|activity (?:feed|page|tab)|mentions") || Is(q,"what(?:'s| is| did i)? (?:miss|missed|new)(?: here)?|what have i missed|who mentioned me|did anyone mention me"))return See("Activity","Mentions","Notifications");
        if(Shown(q,"notifications?|alerts|notification (?:list|center|centre)"))return See("Notifications","Activity");
        if(Shown(q,"calendar|schedule|agenda|appointments") || Is(q,@"(?:what|which) (?:meetings?|appointments?) (?:do|have) i (?:have|got|got )?(?: ?(?:today|tomorrow|this week|next))?|(?:what's|what is) (?:on )?my (?:schedule|calendar|agenda)(?: today| tomorrow| this week)?|what do i have (?:today|tomorrow|this week)") ||
           Shown(q,"(?:upcoming |next |planned |scheduled |today's )?meetings?"))return See("Calendar","Meetings");
        if(Shown(q,"contacts?|contact list|address book|people i know"))return See("Contacts","People") with{In=Menu.Own};
        if(Shown(q,"friends?|friends? list|friends online|online friends") || Is(q,"(?:who|which) (?:of|from) my friends (?:is|are) (?:online|on|here|playing)|(?:which|what) friends are (?:online|on|playing)|(?:are|is) (?:any|any of|one of) my friends (?:online|on|playing)|who(?:'s| is) online"))return See("Friends","Friends and chat","Friends & Chat","Friends list","Social");
        if(Is(q,@"(?:show|open|see|view|check|list|tell)(?: me)? (?:who(?:'s| is| else is)(?: here| in)?(?: .*)?|(?:the |all the |all )?(?:participants?|members?|people|attendees|people list|member list|participant list|list of (?:people|members|participants))(?: (?:in|of) (?:this|the|our) (?:meeting|call|channel|group))?)|who(?:'s| is)?(?: all)?(?: else)?(?: is)? (?:here|in)(?: (?:this|the|our) (?:meeting|call|channel|group))?|who else (?:is )?(?:in |on )?(?:this|the) (?:meeting|call)|how many people are (?:here|in (?:this|the) (?:meeting|call))"))return See("Participants","Show participants","View all members*","Show member list","Members","People");
        if(Shown(q,"(?:meeting |zoom |teams )?chats?|(?:meeting |call )?messages?|chat (?:panel|list|window)"))return See("Chat","Chats","Team Chat","Open chat");
        if(Shown(q,"files|one ?drive|shared files") || Is(q,$"(?:{Look} )?my files (?:in|on|from) one ?drive"))return See("OneDrive","Files");
        if(Is(q,@"(?:only |just )?(?:show|see|list|filter)(?: me)?(?: only| just)?(?: the| my)? unread(?: (?:chats?|messages?|e ?mails?|mails?|ones|stuff|conversations))?(?: only)?"))return See("Unread","Filter","Filters") with{Next="If a list opens, choose Unread there."};
        if(Is(q,$@"(?:search|look|find something|find a (?:message|word))(?: for .+)? (?:in|inside|within|through) (?:this|the|our) (?:{Chat})(?: for .+)?|(?:search|look through|go through) (?:this|the|our) (?:{Chat})(?: for .+)?"))return See("Search in chat","Search in conversation","Search messages","Search") with{Next="Now type what you’re looking for."};
        if(Is(q,"(?:search|look|find) for (?:a |some |another )?(?:games?|apps?|new games?)|(?:search|look) for something|(?:find|search) (?:a |some )?(?:new )?games?|(?:open|show)(?: me)?(?: the)? search(?: bar| box)?") || Is(q,"(?:search|look|find)(?: for)? (?:the |a |that )?.+ (?:messages?|e ?mails?|mails?)(?: from .{2,30})?") && !Regex.IsMatch(q,"\\b(?:online|web|internet|google|youtube)\\b",Opt))return See("Search","Search*") with{Next="Now type what you’re looking for."};
        if(Shown(q,"drafts?|draft (?:folder|mails?|e ?mails?|messages?)|unsent (?:mails?|messages?|e ?mails?)"))return See("Drafts","Drafts & sent") with{Row=true};
        if(Shown(q,"sent (?:e ?mails?|mails?|messages?|items|folder)|outgoing mail|(?:e ?mails?|mails?|messages) i(?:'ve| have)? sent"))return See("Sent Items","Sent","Sent mail","Drafts & sent") with{Row=true};
        if(Shown(q,"(?:junk|spam)(?: (?:folder|e ?mails?|mails?|box))?"))return See("Junk Email","Junk","Spam","Junk mail") with{Row=true};
        if(Shown(q,"(?:trash|bin|deleted (?:e ?mails?|mails?|items|messages))(?: (?:folder|can))?"))return See("Deleted Items","Trash","Bin","Deleted") with{Row=true};
        if(Shown(q,"inbox|e ?mails?|mails?|mail box|mailbox"))return See("Inbox","Mail") with{Row=true};
        if(Shown(q,"wish ?list(?: games)?"))return See("Wishlist","Wish list");
        if(Shown(q,"(?:shopping )?(?:cart|basket)"))return See("Cart","Shopping cart","Basket");
        if(Shown(q,"(?:game )?library|games|installed games|games i (?:own|have)|game collection") || Is(q,"(?:what|which) games do i (?:have|own)"))return See("My library","Library","My games","Games","Installed");
        if(Shown(q,"(?:game )?(?:store|shop)(?: page)?"))return See("Store","Shop","STORE");
        if(Shown(q,"(?:game )?downloads?|download (?:list|queue|page)|download progress") || Is(q,"(?:what|which game)(?:'s| is) (?:downloading|installing|being (?:downloaded|installed))|how far is (?:my|the) (?:game )?download"))return See("Downloads","Queue","Manage Downloads","Download queue");
        if(Shown(q,"game ?pass(?: games?)?(?: catalog(?:ue)?)?") || Is(q,"(?:what|which)(?: games)?(?: is| are|'s) (?:in|on) (?:the )?game ?pass"))return See("Game Pass");
        if(Is(q,@"(?:play|stream)(?: a| some| my)? games? (?:from|in|on|over|via) the cloud|(?:open |show |go to )?(?:the )?cloud (?:gaming|games)"))return See("Cloud Gaming","Cloud gaming");
        if(Shown(q,"(?:game )?news") || Is(q,"read (?:me )?(?:the|some)? ?(?:game )?news"))return See("News");
        if(Shown(q,"home(?: page| screen)?|start page|main page") || Is(q,"go home"))return See("Home");
        // Windows has settings of its own, so this program has to be named.
        if(named && Shown(q,"settings|preferences|options|settings page"))return See("Settings","Preferences","Options") with{In=Menu.Own};
        if(Is(q,@"(?:show|open|see|view|check|look at)(?: me)? (?:his|her|their|this (?:person|contact|guy|chat|user|group)'?s?|the (?:contact|group|chat)'?s?) (?:profile|info|details|information|page)|who is this(?: person| contact)?"))return See("Contact info","Group info","View profile","Chat info","Profile info","Channel info","Profile details") with{In=Menu.This};
        if(Is(q,"(?:show |open |see )(?:me )?(?:the |this )?(?:main )?menu"))return See("Main menu","Menu","Open menu","Open navigation menu");
        if(Is(q,"(?:go|take me|get me) back(?: (?:one page|a page|to the last page|to where i was))?|back please"))return See("Back","Go back");
        return null;
    }

    static Wish? Acts(string q,bool named,bool games)
    {
        Match m;bool Did(string p){m=Regex.Match(q,$"^(?:{p})$",Opt);return m.Success;}
        m=Match.Empty;
        string Who()=>Regex.Replace(m.Groups["who"].Value,"^(?:him|her|them|this .*|the .*)$","",Opt);
        Wish Ask(params string[] names)=>new(names,Asks:true);
        Wish Do(params string[] names)=>new(names);
        // Calls. "Call it a day" has no person in it, and the button always asks.
        if(Did($@"(?:video ?call|face ?time) {Person}|(?:start|make|begin|do) (?:a |the )?video ?(?:call|chat)(?: with {Person})?|(?:call|ring|phone) {Person} (?:on|with|over|by) (?:video|camera|cam)|give {Person} a video ?call|have a video ?call with {Person}"))
            return Ask("Video call","Start video call","Start a video call","Video chat","Start Video Call") with{Calls=true,Who=Who()};
        if(Did(@"(?:start|begin|open|join|do) (?:a |the )?huddle(?: .{1,30})?"))return Ask("Start huddle*","Huddle*","Join huddle*","Start huddle","Join huddle","Huddle") with{Calls=true};
        if(Did($@"(?:call|ring|phone|dial|voice ?call|audio ?call) {Person}(?: up)?|give {Person} (?:a |an )?(?:voice |audio |phone |quick )*(?:call|ring|buzz)|(?:start|make|begin|do) (?:a |an |the )?(?:voice |audio |phone |normal )*call(?: (?:with|to) {Person})?") && !Regex.IsMatch(m.Groups["who"].Value,"^(?:back|off|in|out|it|for|up)$",Opt))
            return Ask("Voice call","Audio call","Call","Start voice call","Start audio call","Start an audio call","Start call","Start Voice Call") with{Calls=true,Who=Who()};
        if(Did("join (?:a|the|this|my|that|another) (?:meeting|call)|join(?: it| in)"))return Ask("Join","Join now","Join meeting","Join a meeting","Join call");
        if(Did("(?:start|begin|make|open|host) (?:a |an |the )?(?:new |instant |quick )*meeting"))return Ask("New meeting","Meet now","Start meeting","Start a meeting");
        if(Did("(?:schedule|plan|set up|arrange|book) (?:a |an |the |another )?(?:new )?(?:meeting|call|appointment)(?: .{1,40})?"))return Do("Schedule","Schedule a meeting","Schedule meeting","New meeting","New event") with{Next="Now fill in when it is."};
        if(Did("(?:record|start recording)(?: (?:this|the|our) (?:meeting|call|conversation))?"))return Ask("Record","Start recording","Record meeting","Record to the cloud");
        if(Did($@"(?:record|make|send|leave)(?: {Person})? (?:a |an )?(?:voice|audio) ?(?:message|note|memo|clip)"))return Ask("Voice message","Record voice message","Record audio clip","Record audio message");
        if(Did("(?:share|present)(?: (?:them|everyone|everybody|people|him|her))? (?:my |the |this )?(?:screen|desktop|display|window|slides)(?: (?:with|to) .{2,30})?|show (?:them|everyone|everybody|him|her) (?:my |the |this )?(?:screen|desktop|window|slides)|show my (?:screen|desktop) to .{2,30}|present(?: something)?|start (?:presenting|sharing|screen sharing)(?: my screen)?"))return Ask("Share screen","Share content","Share your screen","Share");
        if(Did("(?:leave|exit|quit|end|get out of|get me out of|hang up(?: on)?|drop out of) (?:this |the |my |our )?(?:call|meeting|huddle|zoom|voice chat|chat call)|hang up"))return Ask("Leave","Leave meeting","Leave call","Hang up","End call","Leave huddle");
        if(Did("(?:mute|silence) (?:my )?(?:mic|mike|microphone|self|audio)|mute (?:me|myself)|(?:turn|switch) (?:off my (?:mic|mike|microphone)|my (?:mic|mike|microphone) off)"))return Do("Mute mic","Mute my mic","Mute microphone","Mute my microphone","Mute my audio","Mute myself","Mute, currently unmuted*");
        if(Did("unmute (?:my )?(?:mic|mike|microphone|self|audio)|unmute (?:me|myself)|(?:turn|switch) (?:on my (?:mic|mike|microphone)|my (?:mic|mike|microphone) (?:back )?on)"))return Ask("Unmute mic","Unmute my mic","Unmute microphone","Unmute my microphone","Unmute my audio","Unmute myself","Unmute, currently muted*");
        if(Did("(?:show|share) my (?:face|video|camera)|(?:turn|switch|put) (?:on my (?:camera|cam|webcam|video)|my (?:camera|cam|webcam|video) (?:back )?on)|start my (?:camera|cam|webcam|video)"))return Ask("Turn camera on","Turn on camera","Start video","Start my video","Start Video");
        if(Did("(?:hide|stop) my (?:face|video|camera)|(?:turn|switch) (?:off my (?:camera|cam|webcam|video)|my (?:camera|cam|webcam|video) off)"))return Do("Turn camera off","Turn off camera","Stop video","Stop my video","Stop Video");
        if(Did("(?:raise|put up|lift) (?:my )?hand(?: up)?|(?:put|get) my hand up|hand up|i (?:want|have) (?:to say something|a question)"))return Do("Raise hand","Raise your hand","Raise");
        if(Did("(?:lower|put down|take down) (?:my )?hand(?: down)?|put my hand (?:back )?down"))return Do("Lower hand","Lower your hand","Lower");
        // The list of reactions. Which one goes out is still chosen by the person.
        if(Did(@"(?:give|send|put|add|show|make|do|react with)(?: (?:them|him|her|everyone))? (?:a |an |some )?(?:thumbs? ?up|thumb|heart|reaction|like|clap(?:s|ping)?|applause|smiley|laugh(?:ing)?)(?: (?:reaction|emoji))?|react(?: to (?:this|that|it))?|clap"))return Do("React","Reactions","Open reactions","Send a reaction") with{Next="Now choose one."};
        if(Did(@"(?:open|show|pick|choose|insert|add|send|put|use)(?: me)?(?: in)? (?:an? |the |some )?(?:emojis?|smileys?|stickers?|gifs?|emoji (?:picker|list|menu))"))return new(["Emoji","Emojis, GIFs, Stickers","Emojis","Emoji picker","Choose an emoji","Open emoji picker","Stickers","GIFs"],Shows:true,Next:"Now choose one.");
        if(Did(@"(?:attach|add|share|send|upload|include|insert)(?: (?:them|him|her))? (?:an? |some |my |the )?(?:files?|photos?|pictures?|pics?|images?|videos?|documents?|attachments?|pdfs?)(?: (?:here|to (?:this|the|my) .{2,20}|from my (?:pc|computer)))?"))return new(["Attach file","Attach files","Attach","Add attachment","Attach a file","Attachments","Actions and apps"],Shows:true,Next:"Now choose the file.");
        // An empty message. It goes nowhere until it is written and sent.
        if(Did("(?:write|start|compose|create|make|draft|open|begin|new)(?: (?:a|an|another))?(?: new)? (?:e ?mail|mail)"))return new(["New mail","New email","New message","Compose","Write","New Email"],Shows:true);
        if(Did("(?:write|start|compose|create|make|open|begin|new)(?: (?:a|an|another))?(?: new)? (?:message|chat|conversation|dm)|(?:write|message|text|talk|chat|i want to write)(?: to| with)? (?:someone|somebody)(?: new| else| different)?|(?:start|begin) (?:a )?(?:chat|conversation) with (?:someone|somebody)(?: new| else)?"))return new(["New chat","New message","New conversation","New Message","Start a new chat","Compose"],Shows:true);
        if(Did("(?:make|create|start|open|begin) (?:a |an |another )?(?:new )?group(?: chat)?"))return Do("New group","New Group","Create group","New group chat","Create a group") with{In=Menu.Own};
        // The message that is written in the box. It is asked about even when it is the only thing in the window.
        if(Did("(?:send|post)(?: (?:it|this|that|this message|the message|that message|my message|this (?:e ?mail|mail)|the (?:e ?mail|mail)))(?: off)?"))return Ask("Send","Send now","Send message","Post");
        if(Did($@"(?:answer|reply|write back)(?: to)? (?:everyone|everybody|all|them all|all of them)|reply all"))return Ask("Reply all","Reply to all");
        if(Did($@"(?:answer|reply to|respond to) (?:the |this |that )?(?:{Msg})|(?:reply|write back)(?: to (?:him|her|them))?"))return Ask("Reply");
        if(Did($@"(?:forward|pass on) (?:the |this |that )?(?:{Msg})"))return Ask("Forward");
        if(Did($@"(?:delete|remove|throw away|bin|trash|get rid of) (?:the |this |that )?(?:{Msg})"))return Ask("Delete","Delete message");
        if(Did($@"(?:delete|remove|get rid of) (?:this |the |that )(?:{Chat})"))return Ask("Delete chat","Delete conversation","Delete group") with{In=Menu.This};
        if(Did($@"(?:put|move) (?:the |this |that )?(?:{Msg}) (?:in|into|to) (?:the |my )?archive|archive (?:the |this |that )?(?:{Msg})"))return Do("Archive");
        if(Did($@"(?:flag|mark|star) (?:the |this |that )?(?:{Msg})(?: (?:for (?:later|follow ?up)|as important|with a flag))?|put a flag on (?:the |this )?(?:{Msg})"))return Do("Flag / Unflag","Flag","Star","Follow up");
        if(Did($@"(?:remind me (?:about|of) (?:the |this |that )?(?:{Msg})(?: later| tomorrow| again)?|snooze (?:the |this |that )?(?:{Msg})(?: .{{1,20}})?|bring (?:the |this )?(?:{Msg}) back later)"))return Do("Snooze","Remind me later","Remind me") with{Next="Now choose when."};
        if(Did($@"print (?:the |this |that )?(?:{Msg})(?: out)?"))return Do("Print");
        if(Did($@"block (?:the |this |that )?(?:{Chat}|him|her|them)"))return Ask("Block","Block contact","Block user") with{In=Menu.This};
        if(Did($@"(?:mute|silence|quiet|shush) (?:the |this |that )?(?:{Chat})|(?:turn|switch) off (?:the )?notifications (?:for|of|from|in) (?:this|the|that) (?:{Chat})"))return Do("Mute notifications","Mute chat","Mute conversation","Mute channel") with{In=Menu.This};
        if(Did($@"(?:pin|stick|keep) (?:the |this |that )?(?:{Chat})(?: (?:to|at|on) (?:the )?top)?"))return Do("Pin chat","Pin conversation","Pin") with{In=Menu.This};
        if(Did("(?:set|show|mark|make|put) (?:me|myself|my status|my status to)(?: as| to)? (?:away|afk|busy)|i'?m (?:away|afk)|go away mode"))return Do("Set yourself as away","Away") with{In=Menu.Own};
        if(Did("(?:change|set|update|edit|write) my status(?: message| text)?"))return Do("Update your status","Set status message","Set a status","Set status","Set Status") with{Next="Now write it."} with{In=Menu.Own};
        if(Did($@"mark (?:the |this |that )?(?:{Msg})(?: as)? unread"))return Do("Mark as unread","Mark unread","Read / Unread");
        // Windows has these two as well. Without the program's name they mean this program only when it shows them.
        if(Did("(?:pause|snooze|stop|turn off|mute|silence) (?:the |my |all )?notifications"))return Do("Pause notifications","Snooze notifications") with{Next="Now choose for how long."} with{In=named?Menu.Own:Menu.None};
        if(Did("(?:turn on|switch on|use|enable|activate) (?:the )?(?:night|dark) mode|(?:turn|switch) (?:the )?(?:night|dark) mode on|make it dark"))return Do("Night Mode","Dark mode") with{In=named?Menu.Own:Menu.None};
        if(Did("(?:sign|log) (?:me )?(?:out|off)") || named && Did("(?:sign|log)(?: me)?"))return Ask("Sign out*","Sign out","Log out","Log out*") with{In=Menu.Own};
        // Games. Buying and installing always ask.
        if(Did("(?:buy|purchase|order) (?:this|it|this game|the game|that)(?: game)?"))return Ask("Buy now","Buy","Purchase","Buy game");
        if(Did("(?:install|download) (?:this|it|this game|the game|that)(?: game)?"))return Ask("Install","Install to","Download","Get");
        if(Did("(?:get|claim|grab) (?:the|this|that|my) (?:free )?game"))return Ask("Get","Claim","Get free");
        if(Did("(?:add|put) (?:this|it|this game|the game|that)(?: game)? (?:in|into|to|on) (?:the |my )?(?:shopping )?(?:cart|basket)"))return Ask("Add to cart","Add to basket");
        if(Did("(?:add|put|save) (?:this|it|this game|the game|that)(?: game)? (?:in|into|to|on) (?:the |my )?wish ?list|wish ?list (?:this|it)"))return Do("Add to wishlist","Add to your wishlist","Wishlist this");
        if(games && Did("(?:start|play|launch|run) (?:this|it|this game|the game|that)(?: game)?"))return Do("Play","Launch","Play now","Play game","Start");
        return null;
    }

    /// <summary>"Open the random channel", "go to my chat with Anna", "launch Rocket League": something by the name it has here.</summary>
    static Wish? Called(string q,bool named)
    {
        var m=Regex.Match(q,@"^(?<v>open|go to|switch to|jump to|show(?: me)?|take me to|bring up|pull up|find|launch|start|play|run|enter|load) (?<name>.+)$",Opt);
        if(!m.Success)return null;
        string verb=m.Groups["v"].Value.ToLowerInvariant(),name=m.Groups["name"].Value;
        var kind=Regex.Match(name,@"^(?:(?:the|my|our) )?(?:(?:chat|conversation|group|dm|messages?|talk) (?:with|from|of) (?:the )?(?<n>.+)|(?:channel|folder|group|chat|game|team|server) (?:called |named )?(?<n>.+)|(?<n>.+?) (?:chat|conversation|group|channel|folder|team|game|messages?|tab|page))$",Opt);
        bool sure=kind.Success;
        name=Regex.Replace(sure?kind.Groups["n"].Value:name,"^(?:(?:the|my|our|a) )+","",Opt).Trim();
        if(name.Length<3 || Regex.IsMatch(name,@"^(?:it|this|that|them|one|me|all|everything|something|settings|options|new|last|next|previous|first|other|file|window|website|app|program)(?: |$)",Opt))return null;
        string group=m.Groups["name"].Value;
        var names=new List<string>{name};
        if(sure)names.Add(Regex.Replace(group,"^(?:(?:the|my|our|a) )+","",Opt));
        if(verb is "launch" or "start" or "play" or "run" or "open")names.AddRange(["Launch "+name,"Play "+name]);
        // "Open notepad" is a program, wherever it is said.
        if(!sure && !named && verb is "open" or "start" or "launch" or "run" or "load" or "bring up" or "pull up" && Apps.Has(name))names.Remove(name);
        return names.Count==0?null:new(names.ToArray(),Row:names[0]==name);
    }

    static readonly string[] own=["Main menu","Open navigation menu","Open menu","Settings and more","User:*","Your profile*","Account manager*","Menu"],
        here=["More options","More actions","Chat options","Conversation options","More","Menu"];
    /// <summary>Buttons that only unfold a menu. What is in it is judged when it is pressed.</summary>
    internal static Wish Opener(Menu menu)=>new(menu==Menu.Own?own:here);
    /// <summary>The name is one of those that only lead to a view, so a question before it helps nobody. An unlisted one goes by the shared rules.</summary>
    internal static bool Harmless(Wish wish,string kind,string label)=>wish.Shows && !wish.Asks && !Both(kind,label) && wish.Rank(kind,label)>0;
    /// <summary>A folder and a command share these names. In a list "Junk" is the folder, as a button it moves the mail that is selected.</summary>
    internal static bool Both(string kind,string label)=>kind is not ("ListItem" or "TreeItem" or "DataItem" or "TabItem") && Regex.IsMatch(Desktop.PlainName(label),"^(?:junk(?: e?-?mail)?|spam|trash|bin|deleted|unread|archive(?: chats?)?)$",Opt);
}

public partial class Popup
{
    /// <summary>Null when it is no such request or nothing here is called that. Then nothing was pressed.</summary>
    async Task<string?> PlaceTurn(string q,IntPtr target,CancellationToken token,int traceId)
    {
        if(target==0)return null;
        string process=await Task.Run(()=>Desktop.ProcessOf(target),token);
        if(!ProgramPlaces.Knows(process) || ProgramPlaces.Read(q,process) is not {} wish || Desktop.Browser(target))return null;
        // "Who is online?" only opens the list. Whatever does more has to be a request.
        if(!wish.Shows && (q.Contains('?') && !Regex.IsMatch(q.Trim(),@"^(?:can|could|will|would) you\b",RegexOptions.IgnoreCase) || Intent.IsDiscussion(q)))return null;
        // A known task with an address of its own opens just that page. A name can also be the menu above it.
        if(SkillFinder.Find(q,SkillApps.InFront(process,"","")) is {Skill.Go.Length:>0})return null;
        async Task<Desktop.NamedControl?> See(ProgramPlaces.Wish what){
            try{return await Task.Run(()=>Desktop.FindNamed(target,new NamedPress(what.Names,null,"",Rank:what.Rank),token),token).WaitAsync(TimeSpan.FromMilliseconds(1200),token);}
            catch(TimeoutException){return null;}
        }
        var found=await See(wish);
        if(found==null && wish.In!=ProgramPlaces.Menu.None && await See(ProgramPlaces.Opener(wish.In)) is {Many:false} menu){
            Flow(traceId,"menu for a place");
            string opened=await Operate("click "+Desktop.PlainName(menu.Label),target,token,traceId,Desktop.PlainName(menu.Label),agreed:menu.Plain?null:menu);
            if(!opened.StartsWith("Clicked ",StringComparison.Ordinal))return opened;
            for(int i=0;i<6 && found==null;i++){
                if(i>0)await Task.Delay(250,token);
                found=await See(wish);
            }
            if(found==null)return $"I opened “{menu.Label}”, but I don’t see that in it.";
        }
        if(found==null)return null;
        string name=Desktop.PlainName(found.Label),shown="“"+(found.Label.Length>60?found.Label[..59]+"…":found.Label)+"”";
        if(found.Many)return "I see more than one "+shown+" here. Say “show numbers” to choose.";
        if(!Desktop.WholeName("click "+name,found.Label))return null;
        // A switch that is already on would go off.
        if(found.On==true && !wish.Shows)return shown+" is already on.";
        Flow(traceId,"place by its name here");
        bool free=!wish.Asks && !ProgramPlaces.Both(found.Kind,found.Label) && (found.Plain || ProgramPlaces.Harmless(wish,found.Kind,found.Label));
        if(!free){
            string who=wish.Calls?wish.Who!="" && !Desktop.Name(target).Contains(wish.Who,StringComparison.OrdinalIgnoreCase)?$" It calls the chat that is open, so check that it is {wish.Who}.":" It calls the chat that is open.":"";
            await Object(q,new(SecondCheck.Look.Ask,"Press "+shown+"?"+who,"Press","name"),true,token,traceId);
        }
        Attach(2);
        string answer=await Operate("click "+name,target,token,traceId,name,agreed:free && found.Plain?null:found);
        return wish.Next!="" && answer.StartsWith("Clicked ",StringComparison.Ordinal)?answer+" "+wish.Next:answer;
    }
}
