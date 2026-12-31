using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The same thing in two people's words: what somebody says for a command, and what a program calls it. "Send this to the printer" is Print,
/// "mirror the photo sideways" is Flip horizontally. Both sides are brought to the same few ideas and have to be equal. Nothing is guessed:
/// a word that is left over on either side means that it isn't this entry. Pure code, and no program is named here.
/// </summary>
internal static class EntryWords
{
    const RegexOptions Options=RegexOptions.CultureInvariant;
    // What people wrap around a request, and small words. They carry no idea of their own.
    static readonly HashSet<string> Small=[..("a an the my this that these those it its me i i'd i'll we us you your to of for in into on onto at by with from as and is are be do does can could would will please just now "+
        "need want like let lets let's get got give make made put go going take show see bring have has here there some so then thing things stuff bit little real quick quickly really actually maybe hey ok okay "+
        "kind sort-of right-now last latest current selected currently chosen whole one ones whatever new-one tool mode option feature function command button menu entry dialog box").Split(' ')];
    // What the command works on. Said on one side only it doesn't matter, but two different ones are two commands.
    static readonly Dictionary<string,string> Things=new(){
        ["picture"]="picture",["image"]="picture",["photo"]="picture",["photograph"]="picture",["pic"]="picture",["drawing"]="picture",["canvas"]="picture",["painting"]="picture",
        ["layer"]="layer",["line"]="line",["row"]="row",["column"]="column",["paragraph"]="paragraph",["word"]="text",["text"]="text",["writing"]="text",["selection"]="text",["sentence"]="text",
        ["file"]="file",["document"]="file",["doc"]="file",["note"]="file",["archive"]="archive",["zip"]="archive",["folder"]="folder",["directory"]="folder",
        ["window"]="window",["page"]="page",["site"]="page",["website"]="page",["webpage"]="page",["tab"]="tab",
        ["song"]="media",["track"]="media",["music"]="media",["video"]="media",["movie"]="media",["film"]="media",["clip"]="media",["media"]="media"};
    // Ideas that take several words, or that programs word another way. The first that fits is used, so longer ones come first.
    static readonly (string Say,string Idea)[] Ideas=[
        // Turning and mirroring
        (@"(?:flip|mirror|turn)\w*\b(?<x>.*)\b(?:vertical(?:ly)?|top to bottom)","_flip _vertical ${x}"),(@"(?:flip|mirror)\w*\b(?<x>.*)\bupside down","_flip _vertical ${x}"),
        (@"(?:flip|mirror)\w*\b(?<x>.*)\b(?:horizontal(?:ly)?|sideways|left to right|the other way(?: (?:a)?round)?)","_flip _horizontal ${x}"),(@"\bmirror(?:ed)?\b","_flip _horizontal"),
        (@"\b(?:rotate|turn|spin)\w*\b(?<x>.*)\b(?:upside down|around|halfway|180(?: degrees)?)","_rotate 180 ${x}"),
        (@"\b(?:rotate|turn|spin|tilt)\w*\b(?<x>.*?)\b(?:(?:to )?the )?(?:left|counter ?-?clockwise|anti ?-?clockwise)(?: (?:by )?90)?(?: degrees)?","_rotate _left ${x}"),
        (@"\b(?:rotate|turn|spin|tilt)\w*\b(?<x>.*?)\b(?:(?:to )?the )?(?:right|clockwise)(?: (?:by )?90)?(?: degrees)?","_rotate _right ${x}"),(@"(?<=_rotate.*)\b90(?: degrees)?\b",""),
        // Print, look up, spelling, counting
        (@"\b(?:open|bring|pull|pop|put|show) up\b","open"),(@"\bsee[- ]?through\b|\btransparent\b","_transparent"),
        (@"\b(?:send|get|put|take) (?:\w+ ){1,3}(?:to|on|out of) (?:a |the |my )?printer\b","_print"),(@"\b(?:print(?:ed|ing|out)?|(?:paper|hard) copy|(?:on|onto) paper)\b","_print"),
        (@"\bhow many words\b(?: (?:is|are|does|do|did|have|has|i|we|this|it|there|in|written|write|so far|here))*|\b(?:word count|count (?:up )?(?:the |my |all the )?words|number of words|words? counter)\b","_wordcount"),
        (@"\b(?:(?:check|fix|correct|run|look over) )?(?:(?:the|my|this|for|a) )*(?:spell(?:ing)?(?: ?check(?:er|ing)?)?|typos?)(?: (?:mistakes?|errors?|and grammar))?\b","_spelling"),
        // Undo and whole selections
        (@"\b(?:undo|take (?:that|it|this) back|(?:reverse|revert) (?:that|this|it|the last \w+))\b","_undo"),(@"\bredo\b","_redo"),
        (@"\b(?:select|highlight|mark)\b(?: \w+)?? (?:all|everything|the whole thing|the entire \w+|the whole \w+)\b(?: of (?:it|this|that|the text))?","_select _all"),
        (@"\b(?:deselect|unselect) (?:all|everything|it|this|that)\b|\bselect none\b|\bclear (?:the |my )?selection\b","_select _none"),
        // Looking closer. Text and pictures have a size of their own, so "make the text bigger" isn't meant here.
        (@"^(?:make|get|have) (?:(?:it|this|that|everything|all(?: of (?:it|this))?|the (?:page|screen|view|whole thing|preview)) )(?:all )?(?:look )?(?:a (?:little|bit|lot|little bit) |much |some )?(?:bigger|larger|closer)$|\bzoom(?: me)? in\b|\b(?:get|go|move) (?:in )?closer\b|\bmagnify\b","_zoom _in"),
        (@"^(?:make|get|have) (?:(?:it|this|that|everything|all(?: of (?:it|this))?|the (?:page|screen|view|whole thing|preview)) )(?:all )?(?:look )?(?:a (?:little|bit|lot|little bit) |much |some )?(?:smaller|tinier)$|\bzoom(?: me)? out\b","_zoom _out"),
        (@"\b(?:full ?-?screen|whole screen|entire screen|fill (?:up )?(?:the |my )?(?:whole |entire )?screen)\b","_fullscreen"),
        (@"\b(?:always|stays?|staying|keep|float|floating|remain)\b.*\bon top\b(?: of (?:everything|all|the others?|other windows|the rest)(?: else)?)?","_always _top"),
        (@"\b(?:scroll|go|jump|take me|get me|bring me|move)\b(?<x>.*?)\b(?:(?:all the way|right|straight|clear) )?(?:back )?(?:(?:up )?to )?the (?:very )?(?:top|start|beginning)\b|\bscroll (?:all the way|completely) up\b","_goto _top ${x}"),
        (@"\b(?:scroll|go|jump|take me|get me|bring me|move)\b(?<x>.*?)\b(?:(?:all the way|right|straight|clear) )?(?:(?:down )?to )?the (?:very )?(?:bottom|end)\b|\bscroll (?:all the way|completely) down\b","_goto _bottom ${x}"),
        // Playing
        (@"\b(?:(?:play|go|run) )?(?:(?:it|this|that|the \w+) )?(?:(?:a (?:little|bit|lot|little bit)|much) )?(?:faster|quicker)\b|\bspeed (?:(?:it|this|that|the \w+|things) )?up\b","_faster"),
        (@"\b(?:(?:play|go|run) )?(?:(?:it|this|that|the \w+) )?(?:(?:a (?:little|bit|lot|little bit)|much) )?slower\b|\bslow (?:(?:it|this|that|the \w+|things) )?down\b","_slower"),
        (@"\b(?:shuffle|random(?:ly|ize)?|mix (?:up )?(?:the |my )?(?:songs|order|music|playlist)|(?:in )?(?:a )?random order)\b","_random"),
        (@"\b(?:increase|raise|turn up)\b(?: the)? (?:volume|sound)\b|\b(?:volume|sound) up\b|\blouder\b|\bturn (?:it|the (?:volume|sound)) up\b","_volume _more"),
        (@"\b(?:decrease|lower|reduce|turn down)\b(?: the)? (?:volume|sound)\b|\b(?:volume|sound) down\b|\bquieter\b|\bturn (?:it|the (?:volume|sound)) down\b","_volume _less"),
        (@"\b(?:(?:take|grab|save|get|capture|make) )?(?:a |the )?(?:snapshots?|screen ?-?shots?|(?:picture|photo|still)s? of (?:this|the) (?:frame|video|movie|moment|scene))\b","_snapshot"),
        (@"\b(?:closed )?(?:subtitles?|captions?)\b","_subtitle"),(@"\bplay ?-?list\b|\bqueue\b","_playlist"),(@"\bequali[sz]er\b","_equalizer"),
        // Files and archives
        (@"\b(?:unzip|extract|unpack|decompress|uncompress)\w*\b(?: (?:all|everything))?|\b(?:take|pull|get) (?:(?:all|everything) )?(?:(?:the|these|those|all the|my|of the) )?(?:files|contents|stuff|everything) out(?: of (?:the|this|that|it)(?: \w+)?)?","_extract"),
        (@"\b(?:(?:show|see|view|give|get|tell)(?: me)? )?(?:(?:the|some|more|its) )*(?:properties|info(?:rmation)?|details?)\b(?: (?:about|on|of|for))?","_info"),
        (@"\bsave\b(?<x>.*?)\b(?:as|under|with) (?:something else|(?:a |an )?(?:another|different|new|other) (?:name|file|copy|one))\b|\bsave (?:a |another )?copy(?: of (?:it|this|that))?(?: as)?\b|\bsave as\b","_save _as ${x}"),
        (@"\bopen recent\b|\brecent(?:ly)?(?: (?:opened|used|files?|documents?|items?|media))*\b|\bwhat i (?:had open|opened) (?:before|last|recently)\b","_recent"),
        (@"\b(?:preferences|settings|options|configur(?:e|ation))\b","_settings"),(@"\b(?:key ?board )?short ?cuts?\b|\bhot ?keys?\b","_shortcuts"),
        // Text
        (@"\bcomment(?:s|ed)?(?: (?:it|this|that|the \w+|this \w+|that \w+))? out\b|\btoggle (?:single |a )?(?:line )?comment\b","_commentout"),
        (@"\b(?:number of (?:the )?page|page numbers?|number (?:the |all the |my )?pages)\b","_pagenumber"),(@"\bline numbers?\b|\bnumbers (?:next to|beside|by|on) (?:the |my |each |every )?lines?\b","_linenumber"),
        (@"\bdouble[- ]spac(?:e|ed|ing)\b|\b(?:line )?spacing (?:to )?(?:2|double)(?: 0)?\b","_spacing 2"),(@"\bsingle[- ]spac(?:e|ed|ing)\b|\b(?:line )?spacing (?:to )?(?:1|single)\b","_spacing 1"),(@"\bone and a half spac(?:e|ed|ing)\b|\b(?:line )?spacing (?:to )?1 5\b","_spacing 1 5"),
        (@"\b(?:cross|strike) (?:it|this|that|the \w+) out\b|\bcross out\b|\bstrike ?-?through\b|\bstrike out\b","_strike"),(@"\bital(?:ic)?(?:s|i[sz]e)?\b|\bslanted\b","_italic"),(@"\b(?:bold(?:ed|face)?|thicker letters)\b","_bold"),(@"\bunderlined?\b","_underline"),
        (@"\bpage break\b|\b(?:start|begin) (?:a |the )?new page\b","_pagebreak"),(@"\btable of contents\b","_contents"),
        (@"\b(?:symbols?|special characters?|emojis?)\b","_symbol"),(@"\b(?:hyper ?)?links?\b","_link"),(@"\bfoot ?notes?\b","_footnote"),(@"\btables?\b","_table"),(@"\b(?:charts?|graphs?)\b","_chart"),
        (@"\b(?:align(?:ed)?|line up|move|push|put|justify)\b(?<x>.*)\b(?:center(?:ed)?|centre(?:d)?|middle)\b|\bcent(?:er|re)d?\b|\bin the middle\b","_center ${x}"),
        (@"\b(?:word ?-?)?wrap(?:ping|ped)?\b(?: (?:the )?(?:lines?|words?|text))?","_wrap"),
        (@"\b(?:hidden|invisible|non ?-?printing|formatting) (?:characters?|marks?|symbols?)\b","_marks"),
        (@"\b(?:upper ?-?case|all (?:caps|capitals?)|capital letters|big letters)\b","_upper"),(@"\blower ?-?case\b|\bsmall letters\b","_lower"),
        // Pictures
        (@"\b(?:gr[ae]y ?-?scale|black (?:and|&) white|desaturated?|no colou?rs?|take (?:the |all the )?colou?rs? out)\b","_gray"),(@"\b(?:invert(?:ed)?|negative)\b(?: (?:the )?colou?rs?)?","_invert"),
        (@"\bcrop(?:ped)?\b|\bcut (?:it |this |the \w+ )?down to size\b","_crop"),(@"\b(?:eraser?|rubber)\b","_eraser"),(@"\bblur(?:ry|red)?\b","_blur"),(@"\bsharp(?:en|er)\b","_sharpen"),
        (@"\bruler s?\b|\brulers?\b","_ruler"),(@"\bgrid ?(?:lines?)?\b","_grid"),(@"\bstatus ?bar\b|\bbar at the bottom\b","_statusbar"),(@"\btool ?bars?\b","_toolbar"),(@"\bside ?-?bar\b|\bside ?-?panel\b","_sidebar"),
        // Single words
        (@"\bcopy (?<x>(?:it|this|that|the)(?: \w+)?) (?:once )?(?:more|again)\b","_duplicate ${x}"),(@"\b(?:duplicate|clone)\w*\b|\b(?:make|create|get|give me|i want) (?:a|another|one more|a second) copy(?: of (?:it|this|that|the))?","_duplicate"),(@"\b(?:insert|add|attach)(?:ed|ing)?\b","_add"),(@"\bmute\b","_mute"),(@"\b(?:fresh|blank|new|create)\b","_new"),(@"\bbegin\b","start"),
        (@"\bsearch(?: for)?\b|\bfind\b|\blook (?:for|up)\b","_find"),(@"\b(?:replace|substitute)\b","_replace"),(@"\b(?:bookmark|favou?rite)s\b","_bookmarks"),(@"\b(?:bookmark|favou?rite)\b","_bookmark"),(@"\b(?:private|incognito|in ?-?private)\b(?: (?:mode|browsing))?","_private"),
        (@"\bprevious\b|\bprior\b","_previous"),(@"\b(?:next|following)\b","_next"),(@"\b(?:increase|bigger|larger)\b","_more"),(@"\b(?:decrease|smaller|reduce)\b","_less"),(@"\bpicture in picture\b","_pip"),
    ];
    static readonly (Regex Say,string Idea)[] Ready=Ideas.Select(i=>(new Regex(i.Say,Options),i.Idea)).ToArray();
    // A program has hundreds of entries, and they are the same every time.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,(string[],string[],bool)> seen=new();
    static readonly string[] Numbers=["zero","one","two","three","four","five","six","seven","eight","nine","ten"];

    /// <summary>The ideas in these words, and what they are about. Known says that at least one is a word programs use for a command.</summary>
    internal static (string[] Ideas,string[] Things,bool Known) Of(string text)
    {
        if(seen.TryGetValue(text,out var known))return known;
        if(seen.Count>4000)seen.Clear();
        return seen[text]=Read(text);
    }
    static (string[] Ideas,string[] Things,bool Known) Read(string text)
    {
        string q=" "+Regex.Replace(MenuRequest.Label(text.Replace('º',' ').Replace('°',' ')).Replace("'s "," "),@"\s+"," ")+" ";
        q=Regex.Replace(q,@"^ (?:(?:hey|ok|okay|please|can you|could you|would you|will you|i want to|i want you to|i need to|i need you to|i'd like to|let's|go ahead and|just) )+"," ").Trim();
        foreach(var (say,idea) in Ready)q=say.Replace(q,m=>" "+m.Result(idea)+" ");
        var ideas=new SortedSet<string>(StringComparer.Ordinal);var things=new SortedSet<string>(StringComparer.Ordinal);bool known=false;
        foreach(string raw in q.Split(' ',StringSplitOptions.RemoveEmptyEntries)){
            string w=raw;
            if(w[0]=='_'){ideas.Add(w);known=true;continue;}
            int n=Array.IndexOf(Numbers,w);
            if(n>1)w=n.ToString();
            if(Small.Contains(w))continue;
            string single=w.Length>3 && w[^1]=='s' && w[^2]!='s'?w[..^1]:w;
            if(Things.TryGetValue(single,out var thing)){things.Add(thing);continue;}
            ideas.Add(single);
        }
        // To add something is what an entry of that name does anyway: "Table" and "Insert table" are the same.
        // Only for what is put into a document. "Add this to the playlist" isn't Playlist.
        if(ideas.Any(Put))ideas.Remove("_add");
        if(ideas.Count>1)ideas.Remove("open");
        return ([..ideas],[..things],known);
    }
    // "Crop the photo" is Crop. But "open photos" isn't Open, and "delete the folder" isn't Delete: there the thing says what is meant.
    static bool Clear(string idea)=>idea[0]=='_' && idea is not ("_new" or "_add" or "_find" or "_replace" or "_next" or "_previous" or "_more" or "_less");
    /// <summary>What an entry of that name puts into a document.</summary>
    internal static bool Put(string idea)=>idea is "_table" or "_chart" or "_link" or "_symbol" or "_footnote" or "_pagenumber" or "_pagebreak" or "comment" or "header" or "footer";
    static bool Own(string thing)=>thing is "folder" or "tab" or "layer" or "archive" or "window";
    /// <summary>Whether what was said and this name of an entry are the same command.</summary>
    internal static bool Same(string said,string shown)
    {
        var a=Of(said);var b=Of(shown);
        // "Delete this line" and "New layer": what it works on is part of the command then.
        return a.Ideas.Length>0 && a.Ideas.SequenceEqual(b.Ideas) && (a.Things.Length==0 || (b.Things.Length==0?a.Ideas.Any(Clear):a.Things.Intersect(b.Things).Any() && !a.Things.Except(b.Things).Any(Own))) &&
            // "Table" isn't "Text to Table", and "Settings" isn't "Settings folder". A list of details is no information about one thing.
            !b.Things.Except(a.Things).Any(t=>t=="text" || Own(t) || !a.Ideas.Any(Clear)) && !(a.Things.Contains("folder") && !b.Things.Contains("folder")) && !(a.Ideas.Contains("_info") && MenuRequest.Label(shown)=="details" && MenuRequest.Label(said)!="details") &&
            (!a.Ideas.Contains("_new") || a.Things.SequenceEqual(b.Things)) && (!a.Ideas.Contains("_settings") || !a.Things.Except(b.Things).Any());
    }

    // What only changes the view, and what one Undo takes back.
    static readonly HashSet<string> Views=[.."_zoom _in _out _fullscreen _always _top _bottom _goto _statusbar _toolbar _sidebar _ruler _grid _marks _linenumber _wrap _playlist _equalizer _subtitle _info _settings _shortcuts _recent _wordcount _spelling _find _bookmarks _faster _slower _volume _more _less _mute _random _eraser _select _all _none _snapshot _contents _next _previous".Split(' ')];
    static readonly HashSet<string> Edits=[.."_flip _vertical _horizontal _rotate _left _right _crop _gray _invert _blur _sharpen _bold _italic _underline _strike _center _spacing _upper _lower _commentout _duplicate _pagebreak _footnote _undo _redo".Split(' ')];
    /// <summary>
    /// The idea fits, but the name is another one. Then only what changes the view, opens a window first or goes back with one Undo is done at once.
    /// </summary>
    internal static bool Asks(string said,string shown)=>MenuRequest.Fits(said,shown)<2 && !Regex.IsMatch(shown.Split('\t')[0],@"(?:\u2026|\.{2,})\s*$") &&
        Of(shown).Ideas.Any(i=>i[0]=='_' && !Views.Contains(i) && !Edits.Contains(i));
    /// <summary>A name that only stands for things that change the view or go back with one Undo.</summary>
    internal static bool Plain(string shown)=>Of(shown) is {Known:true} it && it.Ideas.Any(i=>i[0]=='_') && it.Ideas.All(i=>i[0]!='_' || Views.Contains(i) || Edits.Contains(i));
    /// <summary>Whether both name one same idea or thing. "Play the songs" and "Fullscreen" share nothing.</summary>
    internal static bool Shares(string said,string shown){var a=Of(said);var b=Of(shown);return a.Ideas.Concat(a.Things).Intersect(b.Ideas.Concat(b.Things)).Any(i=>i.Length>2);}
    static readonly HashSet<string> Acts=[.."_mute _random _eraser _select _all _none _snapshot _faster _slower _volume _more _less".Split(' ')],
        Switches=[.."_statusbar _toolbar _sidebar _ruler _grid _marks _linenumber _wrap _playlist _always _fullscreen".Split(' ')];
    /// <summary>Only what the person sees on their own screen changes.</summary>
    internal static bool ViewOnly(string shown)=>Of(shown) is {Known:true} it && it.Ideas.Any(i=>i[0]=='_') && it.Ideas.All(i=>i[0]!='_' || Views.Contains(i) && !Acts.Contains(i));
    /// <summary>The whole name is about the view, with no other word left. "Move to Top" has one.</summary>
    internal static bool OnlyViews(string shown)=>Of(shown) is {Known:true} it && it.Ideas.All(i=>Views.Contains(i) && !Acts.Contains(i) && !Written.Contains(i));
    // These are also what a document gets: a style, a list of contents, words around a picture.
    static readonly HashSet<string> Written=[.."_subtitle _contents _bookmarks _wrap _top _bottom".Split(' ')];
    /// <summary>Something that is shown or not, with a tick in the menu.</summary>
    internal static bool Switch(string shown)=>Of(shown).Ideas.Any(Switches.Contains);
    /// <summary>One Undo takes this back.</summary>
    internal static bool Undoes(string shown)=>Of(shown).Ideas is {Length:>0} ideas && ideas.Any(i=>Edits.Contains(i) && i is not ("_undo" or "_redo")) && ideas.All(i=>i[0]!='_' || Edits.Contains(i) || Views.Contains(i));

    // Commands that GODVIEW itself has a proven way for, in the words that it knows.
    static readonly (string Name,string Ask)[] Proven=[("print","print this"),("undo","undo that"),("redo","redo that"),("select all","select all"),("zoom in","zoom in"),("zoom out","zoom out"),("full screen","full screen"),
        ("go to the top","go to the top"),("go to the bottom","go to the bottom"),("bookmark","bookmark this page"),("new private window","open a private window"),("private window","open a private window")];
    internal static string? Usual(string said)=>Proven.Where(o=>Same(said,o.Name)).Select(o=>o.Ask).FirstOrDefault();

    // Where programs keep such commands. Only that menu is opened.
    static readonly (string Ideas,string[] Menus)[] Homes=[
        ("_rotate _flip _crop",["image","picture"]),("_gray _invert",["colors","image"]),("_blur _sharpen",["filters","effects"]),("_spelling _wordcount",["tools","review"]),
        ("_pagenumber _pagebreak _symbol _link _footnote _chart _contents",["insert"]),("_table",["insert","table"]),("_center _italic _bold _underline _strike _spacing _upper _lower",["format"]),
        ("_ruler _grid _statusbar _toolbar _sidebar _marks _linenumber _fullscreen _playlist",["view"]),("_info _recent",["file"]),("_snapshot _subtitle",["video","subtitle"]),("_faster _slower",["playback"]),("_always",["view","video"]),
        ("_settings",["tools","edit","file"])];
    internal static string[] Menus(string said)=>Of(said).Ideas is var ideas?Homes.Where(h=>h.Ideas.Split(' ').Intersect(ideas).Any()).SelectMany(h=>h.Menus).Distinct().Take(2).ToArray():[];
}
