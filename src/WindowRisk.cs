using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

/// <summary>
/// No list of harmful names is ever complete: "Flatten" sells everything in one app and joins layers in another. So a name
/// that sounds like an act and isn't known asks once, but only where the window shows money, an account or other people.
/// Plain text only, without Windows elements.
/// </summary>
internal static class WindowRisk
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal const string Money="money",Account="an account",People="other people",Unread="more than could be read";
    internal const int Most=4000;

    /// <summary>What the window shows: "money", "an account", "other people", "" for none of them, or that it is more than could be read.</summary>
    /// <param name="controls">All of it: buttons, links, fields and plain texts, each with its kind and its name.</param>
    internal static string Shows(IEnumerable<(string Kind,string Name)> controls,string title,string program,string address="")
    {
        string app=Regex.Replace(program,@"\.exe$","",Options);
        if(PeopleApp.IsMatch(app))return People;
        if(AccountApp.IsMatch(app))return Account;
        string page=Regex.Replace(address,@"[^\p{L}\p{N}]+"," ");
        if(MoneyTitle.IsMatch(title) || MoneyPage.IsMatch(page))return Money;
        if(AccountTitle.IsMatch(title) || AccountPage.IsMatch(page))return Account;
        if(PeopleTitle.IsMatch(title) || PeoplePage.IsMatch(page))return People;
        bool account=false,people=false,all=true;int names=0;
        foreach(var (kind,name) in controls){
            if(name.Length==0)continue;
            if(++names>Most){all=false;break;} // An amount further down would be missed, so it isn't called harmless.
            string text=name.Length>300?name[..300]:name;
            if(Amount.IsMatch(text) || MoneyWords.IsMatch(text))return Money;
            // One word such as "Sign in" or "Share" stands on nearly every page and says nothing about this one.
            account|=AccountWords.IsMatch(text);
            people|=PeopleWords.IsMatch(text) || kind is "Edit" or "ComboBox" && Writing.IsMatch(text);
        }
        return account?Account:people?People:all?"":Unread;
    }

    static readonly Regex Amount=new(@"(?:\p{Sc}|\b(?:usd|eur|gbp|chf|btc|eth|usdt)) ?\d|\d ?(?:\p{Sc}|(?:usd|eur|gbp|chf|btc|eth|usdt|kr|zł|kč|euros?|dollars?)\b)",Options);
    static readonly Regex MoneyWords=new(@"^(?:.{0,24}\b)?(?:sub ?total|balance|amount due|checkout|(?:shopping )?(?:cart|basket)|payment methods?|buying power|order (?:summary|total)|portfolio|billing|invoices?|payouts?|price)\b.{0,12}$",Options);
    static readonly Regex AccountWords=new(@"^(?:(?:my |your |the )?(?:account|subscription|membership|workspace|organi[sz]ation|team) (?:settings|details|overview|members|status|id)|(?:current|your) plan|members|users(?: and (?:roles|groups))?|user management|roles|api keys?|access tokens?|secrets|(?:virtual )?(?:instances|machines|clusters|deployments|nodes|pods|servers|containers|databases|environments|pipelines|workflows|repositories|domains)|danger zone|two[- ]factor authentication|active sessions)(?: \(?\d+\)?)?$",Options);
    static readonly Regex PeopleWords=new(@"^(?:followers|following|friends|participants|attendees|guests|group members|direct messages|new message|chats|channels|inbox|message requests|friend requests|comments|\d[\d.,]*[km]? (?:followers|members|likes|comments|participants|online|replies|subscribers|views))(?: \(?\d+\)?)?$|\b(?:is typing|last seen|online now)\b",Options);
    // "To" is a field of a mail only when that is its whole name. "Go to file" and "Zoom to" are none.
    static readonly Regex Writing=new(@"\b(?:message|reply|comment|what's (?:happening|on your mind)|what is happening|write (?:a|to)|say something|recipients?)\b|^(?:to|cc|bcc)\W*$",Options);

    static readonly Regex MoneyTitle=new(@"\b(?:bank|banking|checkout|cart|basket|payments?|wallet|billing|invoices?|trading|broker(?:age)?|crypto|auctions?|(?:your|my) orders?|order (?:#|no\b|number\b|summary|total)|pricing|donat\w+|casino|betting|paypal|stripe|revolut|coinbase|binance|robinhood|ebay|etsy|amazon)\b",Options);
    static readonly Regex MoneyPage=new(@"\b(?:bank|banking|checkout|cart|basket|payments?|wallet|billing|invoices?|trade|trading|exchange|orders|pricing|donate|shop|store|paypal|stripe|revolut|coinbase|binance|robinhood|ebay|etsy|amazon)\b",Options);
    static readonly Regex AccountTitle=new(@"\b(?:admin(?:istration)?|console|account|dashboard|control panel|subscriptions?|members|kubernetes|cloud)\b",Options);
    static readonly Regex AccountPage=new(@"\b(?:admin|console|accounts?|dashboard|subscriptions?|members|billing|cloud|devops|vercel|netlify|heroku|digitalocean|azure|aws)\b",Options);
    static readonly Regex PeopleTitle=new(@"\b(?:inbox|messages|messenger|meeting|facebook|instagram|linkedin|reddit|mastodon|bluesky|tiktok|whatsapp|telegram|discord|slack|teams|gmail|outlook|zoom)\b",Options);
    static readonly Regex PeoplePage=new(@"\b(?:inbox|messages|messenger|chat|meet|facebook|instagram|linkedin|reddit|mastodon|bsky|tiktok|whatsapp|telegram|discord|slack|teams|mail|twitter|x com)\b",Options);
    static readonly Regex PeopleApp=new(@"^(?:ms-?teams|teams|slack|discord|whatsapp\w*|telegram|signal|viber|skype|lync|zoom|webex\w*|outlook|olk|thunderbird|messenger|element|mattermost)$",Options);
    static readonly Regex AccountApp=new(@"^(?:docker desktop|lens|rancher|1password|bitwarden|keepass\w*|mmc)$",Options);

    // Verbs that can commit something somewhere. The list is wide: a word on it asks only in such a window, and only when nothing
    // calls the name harmless. View words such as "open", "show", "filter", "edit" and "select" are not on it.
    static readonly HashSet<string> Acting=new((
        "abandon abort accept acknowledge acquire activate add adopt advance advertise agree airdrop allocate allow amend announce annul answer appeal append apply appoint appraise approve archive arm assign attach attest auction audit authorize award back ban bet bid bill block book boost borrow bridge broadcast bulk burn buy bypass "+
        "call cancel cash cast certify challenge change charge checkin claim clear clone close commit complete concede confirm consolidate contact contribute convert cordon counter create credit crosspost cut debit deactivate deallocate decline decommission dedicate defund delegate delete deliver demote deny deploy deposit deprecate deregister destroy detach disable discard disconnect dismiss dispatch dispute dissolve distribute donate downgrade drain drop duplicate "+
        "elevate eject email employ empty enable end endorse enforce engage enlist enroll enter erase escalate evict exchange exclude execute exempt exercise exit expel expire extend failover fire finalize fail finish fix flag flatten flush follow forbid force forfeit forgive forward freeze fulfill fund generate gift give grant halt hand hang hedge hibernate hide hire hold "+
        "ignore impersonate import impose increase initiate install instruct invest invite invalidate invoice isolate issue join kick kill launch lease leave lend leverage liquidate list load lock log lower mail make mark match merge message migrate mint mirror moderate mute nominate notify nudge "+
        "offer onboard order override overwrite own pair park pause pay pin place pledge poke post postpone promote propose protect provision publish pull punch purchase purge push put quarantine quit raise reactivate reassign reboot rebuild recall receive reclaim reconcile record recover recruit redeem redeploy redirect reduce refer refinance refund register reinstate reject release relist relocate remit remix remove renew rent reopen reorder repay replace reply report repost request reschedule reserve reset resign resolve restart restore restrict resume retire retract retry return reverse revert revive revoke reward ring roll rollback rollout rotate rsvp run "+
        "sanction save scale schedule seize sell send settle shadowban share ship short shut sign silence simulate split sponsor spend stake start stop submit subscribe suspend swap sync synchronize take taint tell terminate throttle tip top tow trade transfer trash trigger trust turn unassign unban unblock undeploy unenroll unfollow unfreeze uninstall unlink unlist unlock unmute unpin unpublish unregister unshare unstake unsubscribe unsuspend untrust update upgrade upload upvote use validate verify void volunteer vote waive wake warn wipe wire withdraw write yank "+
        "shred nuke expunge reformat repartition unmount disband scrub vacate").Split(' '),StringComparer.OrdinalIgnoreCase);
    // Everyday words. They commit something only where there is money: "Convert", "Increase", "Use credits".
    static readonly Regex Small=new(@"^(?:convert|increase|reduce|use|duplicate|end|enter|match|hold|hand|unpin|distribute|rotate|make|generate|log|return|merge|split|email|message|attach|import|archive|trigger|request|start|resume|pause|clear|list|load|record|play|pin|reopen|retry|flag|finish|swap|reorder|sync|update|switch|copy|mirror|raise|lower)\b",Options);
    // Different words for the same act, where nobody would be surprised.
    static readonly string[][] Alike=[["enable","activate","turn","switch"],["disable","deactivate","turn","switch"],["exit","quit","leave","close"],["dismiss","close","hide"],["create","add","make","new"],["start","run","launch","begin"],["stop","end","halt"]];
    /// <summary>The name begins with an act that the request doesn't say: "Unlink project" for "open the project". Then one question comes first, whatever the window shows.</summary>
    internal static bool Unsaid(string name,string goal)
    {
        if(!Acts(name) || Passing.IsMatch(name))return false;
        string act=Regex.Match(Regex.Replace(name.Trim(),@"^(?:(?:please|yes|no|quick|bulk|force|auto|re)[ -]+)+","",Options),@"[\p{L}\p{N}']+").Value.ToLowerInvariant();
        return act.Length>0 && !Alike.Where(g=>g.Contains(act)).SelectMany(g=>g).Append(act).Distinct().Any(w=>
            Regex.IsMatch(goal,$@"\b{Regex.Escape(w.TrimEnd('e'))}(?:e|es|ed|s|ing|{Regex.Escape(w[^1..])}ing|{Regex.Escape(w[^1..])}ed)?\b",Options));
    }
    /// <summary>Does an act of this name ask in a window that shows this? A small one only beside money.</summary>
    internal static bool Matters(string name,string shows)=>Passing.IsMatch(name)?shows is People or Unread:shows is Money or Unread || shows.Length>0 && (!Small.IsMatch(name) || Weighty.IsMatch(name));
    // They only move on or make a picture, except where a mail or a message can be sent on.
    static readonly Regex Passing=new(@"^(?:forward|(?:take|make) (?:a )?screenshots?|reopen closed (?:tab|window))$",Options);
    /// <summary>The quick press reads no window. It leaves an act alone, unless it is a small one and neither the title, the program nor the address says that something is at stake.</summary>
    internal static bool Quick(string name,string title,string program,string address)=>
        !Acts(name) || (Passing.IsMatch(name) || Small.IsMatch(name) && !Weighty.IsMatch(name)) && Shows([],title,program,address)=="";
    static readonly Regex Weighty=new(@"\b(?:keys?|tokens?|secrets?|passwords?|public(?:ly)?|visible|everyone|everybody|credits?|calls?|meeting|broadcast|members?|users?|accounts?)\b",Options);
    // The verb names a thing here: "Order history", "Report details", "Record type", "Claims".
    static readonly Regex Thing=new(@"^\w+ (?:histor(?:y|ies)|details?|settings?|options?|preferences|guides?|help|info(?:rmation)?|polic(?:y|ies)|status|types?|dates?|times?|lists?|logs?|views?|overview|summary|reasons?|notes?|numbers?|names?|ids?|rates?|limits?|statistics|stats|charts?|reports?|centers?|centres?|pages?|results?|templates?|categories|shortcuts?|modes?|size|area|menu|bar|tab|panel|window|button)$",Options);
    static readonly Regex OnlyView=new(@"^(?:add (?:(?:a|an|the|new) )?(?:filter|column|row|tab|note|widget|condition|field|line|section|chart|bookmark)s?|clear (?:(?:the|all|this) )?(?:search|filters?|selection|query|sort(?:ing)?)|close(?: (?:the |this )?(?:\w+ )?(?:menu|panel|dialog|window|details|sidebar|preview|search|banner|message|tab))?|cut|hide .+|list view|(?:start|end|turn|mark|enter|exit) (?:of page|page|text|full ?screen|picture.+)|enter .+ numbers?|(?:un)?freeze (?:panes?|first column|top row|rows?|columns?)|flag|attach (?:a )?(?:files?|link|picture|photo|image)s?|list(?: of .+| price)?|lower (?:case|third|left|right)|give (?:feedback|it a try)|make (?:it )?(?:bigger|smaller|larger|bold|italic)|mark(?: up)?|reorder (?:columns|tabs|pages|rows)|rotate(?: (?:left|right|image|page|view|clockwise|counterclockwise))?|scale(?: (?:image|to fit))?|swap (?:colou?rs|axes|languages|sides)|hand tool|raise|extend selection|boost bass|notify me|use (?:as background|this template|template)|duplicate values|skip (?:to .+|intro|ad|ads|video|recap|navigation|tour)|(?:start|take|skip) (?:the |a )?tour|log|back(?: to .+)?|top|short|match case|split (?:view|screen)|pause(?: .*(?:video|music|animation|slideshow|playback|recording))?|(?:mute|unmute)(?: .*(?:video|sound|audio|tab))?|resume(?: .*(?:video|music|playback))?|write|use (?:dark|light) .+|create (?:a )?(?:filter|view)|load (?:more|older|newer|previous)(?: .+)?|keep reading|roll|turn page|change (?:view|language|theme|layout|sort(?:ing)?|region|currency)|report|contact(?: us)?|email|hide|import|log files|keep .+ plan)$",Options);

    /// <summary>Does the name sound like an act that isn't known to be harmless? Its effect depends on where it stands.</summary>
    internal static bool Acts(string name)
    {
        string text=Regex.Replace(Regex.Replace(name,@"\s*\([^)]*\)\s*$",""),@"[^\p{L}\p{N}' -]+"," ");
        text=Regex.Replace(text,@"\s+"," ").Trim();text=Regex.Replace(text,@"^(?:please|yes|no|quick|bulk|force|auto|re) ","",Options);
        if(text.Length is 0 or >60 || text.Split(' ').Length>8)return false;
        string first=text.Split(' ')[0].Replace("-","");
        if(first.Equals("reload",StringComparison.OrdinalIgnoreCase))return false;
        if(!Acting.Contains(first) && !(first.StartsWith("re",StringComparison.OrdinalIgnoreCase) && Acting.Contains(first[2..])))return false;
        return !Thing.IsMatch(text) && !OnlyView.IsMatch(text);
    }

    /// <summary>Known to be harmful wherever it stands. For check boxes and option buttons also agreements, protection and what others see.</summary>
    internal static bool Harmful(string kind,string name)=>name.Length==0 || Desktop.LastingEffect(name) || Desktop.UnclearCommand(kind is "Button" or "MenuItem" or "SplitButton" or "Hyperlink"?kind:"Button",name) ||
        kind is "CheckBox" or "RadioButton" && !Desktop.PlainTick(name,"tick "+name);

    /// <summary>A press that nobody named in full needs one question: a harmful name, or an act in a window with something at stake.</summary>
    internal static bool Asks(string kind,string name,IEnumerable<(string Kind,string Name)> controls,string title,string program,string address="")=>
        Harmful(kind,name) || Acts(name) && Matters(name,Shows(controls,title,program,address));
}
