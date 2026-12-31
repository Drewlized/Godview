using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum ProgramAct{ZoomIn,ZoomOut,ZoomReset,TextBigger,TextSmaller,Find,NewTab,NewFile,NewPicture,CopyAll,SaveAs,ExportPdf,Export,Bold,Italic,Underline,Center,AlignLeft,AlignRight,Print,CloseTab,WrapOn,WrapOff,Pause,Play,StopPlaying,NextItem,PreviousItem,FullScreen,LeaveFullScreen,Playlist,Repeat,BlackAndWhite,FlipAcross,FlipDown,Tool,Menu,UpFolder,SortBy,Extract,InsertTable,InsertLink,StopRecording,StopStreaming,AddScene,AddSource,Entry,PauseRecording,SaveKind,CountWords}

/// <summary>A key with its modifiers, as a program prints it: "Ctrl+Shift+S".</summary>
internal sealed record Chord(string Name,int Key,bool Ctrl=false,bool Shift=false,bool Alt=false)
{
    /// <summary>Reads a printed shortcut. Null for anything not known for certain, and for a plain letter, which could be typed into a document.</summary>
    internal static Chord? Read(string printed)
    {
        string rest=printed.Trim();
        bool ctrl=false,shift=false,alt=false;
        while(Regex.Match(rest,@"(?i)^(ctrl|control|shift|alt) ?\+ ?(?=.)") is {Success:true} m){
            switch(m.Groups[1].Value.ToLowerInvariant()){case "shift":shift=true;break;case "alt":alt=true;break;default:ctrl=true;break;}
            rest=rest[m.Length..];
        }
        string k=rest.Trim().ToLowerInvariant();
        int key=k switch{
            {Length:1} when k[0] is >='a' and <='z' or >='0' and <='9'=>char.ToUpperInvariant(k[0]),
            // The main keyboard's plus and minus keys, on every layout.
            "+" or "plus" or "="=>0xBB,"-" or "minus"=>0xBD,
            "num +" or "numpad +"=>0x6B,"num -" or "numpad -"=>0x6D,"num /" or "numpad /"=>0x6F,
            "pgup" or "page up" or "pageup"=>33,"pgdn" or "page down" or "pagedown"=>34,
            "["=>0xDB,"]"=>0xDD,"end"=>35,"home"=>36,
            _ when Regex.Match(k,"^f(1[0-2]|[1-9])$") is {Success:true} f=>111+int.Parse(f.Groups[1].Value),
            _=>0};
        if(key==0 || !ctrl && key is not (>=112 and <=123) || alt && key==115)return null;
        return new((ctrl?"Ctrl+":"")+(alt?"Alt+":"")+(shift?"Shift+":"")+rest.Trim(),key,ctrl,shift,alt);
    }
}

/// <summary>A command that nearly every program has: zoom, find, new, save as, bold, print. The words decide only what is wanted. The program decides how.</summary>
internal sealed record ProgramCommand(ProgramAct Act,string Text="",bool Bare=false,string Place="")
{
    const string It=@"(?:it|this|that|them|these|those|(?:the |this |that |my |these |those )?(?:selected |whole )?(?:text|words?|line|sentence|paragraph|title|heading|selection))";
    const string Paper=@"(?:document|doc|file|text|note|letter|page)";
    static readonly HashSet<string> NotAName=new(StringComparer.OrdinalIgnoreCase){"pdf","docx","doc","word","jpg","jpeg","png","gif","txt","html","csv","zip","template","draft","is","well","soon","usual","it","this","that","something","something else","another file","another name","a new name","a different name","new","default","copy"};
    internal static ProgramCommand? Read(string q)
    {
        if(q.Length>200 || Intent.IsDiscussion(q) || WindowsControl.OnlyAsks(q))return null;
        string cmd=Actions.CommandText(q).Trim().TrimEnd('.','!','?',' '),w=WindowsSettings.RequestWords(cmd);
        const RegexOptions i=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        bool Is(string p)=>Regex.IsMatch(w,"^(?:"+p+")$");
        if(Regex.Match(w,$"^(?:save|export) (?:it|this|that|(?:the|this|that|my) (?:picture|image|photo|drawing)) (?:as|to|in) (?:a |an )?(?<kind>jpe?g|png|gif|bmp|tiff?)(?: file| image| picture)?$") is {Success:true} kind)return new(ProgramAct.SaveKind,kind.Groups["kind"].Value.Replace("jpg","jpeg").ToUpperInvariant());
        // Words with their own capitals, for a name or something to find.
        // "Save this on my desktop as groceries" and "save this as groceries on my desktop".
        const string Places="(?<place>desktop|documents|downloads|pictures|music|videos)(?: folder)?",Saved="(?:it|this|that|(?:this|the|my) (?:document|doc|file|note|letter|text|picture|drawing|image|photo|work))";
        var put=Regex.Match(cmd,$"^(?:save|store|put) (?:{Saved} )?(?:on|in|to|into) (?:the |my )?{Places} (?:as|under the name|with the name|called|named) (?<name>.+)$",i);
        // The usual reading takes "on my desktop" off the end, because it is often only said along. Here it says where.
        string whole=Regex.Replace(q.Trim().TrimEnd('.','!','?',' '),@"(?:,? (?:please|for me|now|right now|thanks|thank you))+$","",i);
        if(!put.Success && Regex.IsMatch(whole," on my desktop$",i))put=Regex.Match(Regex.Replace(cmd," on my desktop$","",i)+" on my desktop",$"^(?:save|store) (?:{Saved} )?as (?<name>.+?) on my {Places}$",i);
        if(!put.Success)put=Regex.Match(cmd,$"^(?:save|store) (?:{Saved} )?as (?<name>.+?) (?:on|in|to|into) (?:the |my )?{Places}$",i);
        if(put.Success){
            string named=SpokenRepair.Unquote(put.Groups["name"].Value.Trim());
            string there=char.ToUpperInvariant(put.Groups["place"].Value[0])+put.Groups["place"].Value[1..].ToLowerInvariant();
            return FileName(named,named!=put.Groups["name"].Value.Trim())?new(ProgramAct.SaveAs,named,Place:there):null;
        }
        if(Regex.Match(cmd,@"^(?:save|store) (?:(?:it|this|that|(?:this|the|my) (?:document|doc|file|note|letter|text|picture|drawing|image|photo|work)) )?(?:as|under the name|with the name)(?: a (?:new )?file)?(?: (?:called|named))? (?<name>.+)$",i) is {Success:true} save)
        {
            string name=SpokenRepair.Unquote(save.Groups["name"].Value.Trim());
            bool quoted=name!=save.Groups["name"].Value.Trim();
            if(!quoted && Regex.IsMatch(name,"^(?:a |an )?pdf(?: file| document)?$",i))return new(ProgramAct.ExportPdf);
            // "Save it as soon as you can" gives no name.
            if(!quoted && Regex.IsMatch(name,@"^(?:(?:soon|quick(?:ly)?|fast|early|often|well|much) as\b|(?:usual|always|normal|before|is|it is|needed|requested|possible|necessary|planned|discussed|well)$|(?:you|i|we|they|if|though)\b)",i))return null;
            return FileName(name,quoted)?new(ProgramAct.SaveAs,name):null;
        }
        var find=Regex.Match(cmd,$@"^(?:find|look for|locate) the (?:words?|text|phrase|name|number) (?<term>.+?)(?: (?:in|on) (?:the|this|my) {Paper})?$",i);
        if(!find.Success)find=Regex.Match(cmd,$@"^(?:find|look for|search for|locate) (?<term>.+?) (?:in|on) (?:the|this|my) {Paper}$",i);
        if(!find.Success)find=Regex.Match(cmd,$@"^search (?:the|this|my) {Paper} for (?:the words? )?(?<term>.+)$",i);
        bool bare=!find.Success;
        if(bare)find=Regex.Match(cmd,"^find (?<term>.+)$",i);
        if(find.Success)
        {
            string raw=find.Groups["term"].Value.Trim(),term=SpokenRepair.Unquote(raw);
            if(term.Length is 0 or >100 || Regex.IsMatch(term,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]"))return null;
            if(term==raw && Regex.IsMatch(term,@"\band (?:then )?(?:replace|click|open|delete|remove|change|select|copy|press|send|close|read|tell|make|turn|go)\b|^(?:it|this|that|something|anything)$",i))return null;
            // "Find" alone can also mean a file, a shop or an answer. Only a word or two without such a hint counts.
            if(bare && term==raw && (term.Split(' ').Length>3 || Regex.IsMatch(term,@"^(?:me|my|a|an|the|out|all|some|any|every|in|and|next|previous|where|what|who|when|why|how|if|whether|another|your|our)\b|\b(?:files?|folders?|documents?|docs?|pdfs?|photos?|pictures?|images?|videos?|songs?|music|settings?|menu|button|apps?|programs?|windows?|tabs?|near|nearby|online|web|internet|google|youtube|website|email|bluetooth|printers?|devices?|mouse|cursor|replace|panel|tool|recipes?|restaurants?|directions|weather|on|for|about|from)\b|\.\w{2,4}$",i)))return null;
            return new(ProgramAct.Find,term,bare);
        }
        if(Is("(?:select|highlight) (?:all|everything|all (?:of )?(?:it|this|that|the text)|the whole (?:thing|document|text)) and (?:then )?copy(?: (?:it|this|that|them|everything|all))?(?: to (?:the|my) clipboard)?"))return new(ProgramAct.CopyAll);
        if(Is($"(?:make|turn|set|put) {It} (?:in )?bold|bold {It}"))return new(ProgramAct.Bold);
        if(Is($"(?:make|turn|set|put) {It} (?:in )?italics?|italici[sz]e {It}"))return new(ProgramAct.Italic);
        if(Is($"(?:make|set) {It} underlined?|underline {It}"))return new(ProgramAct.Underline);
        if(Is($"cent(?:er|re) {It}|(?:make|align) {It} (?:centered|centred|(?:in|to) the (?:center|centre|middle)|center|centre)"))return new(ProgramAct.Center);
        if(Is($"align {It} (?:to the )?left|left align {It}"))return new(ProgramAct.AlignLeft);
        if(Is($"align {It} (?:to the )?right|right align {It}"))return new(ProgramAct.AlignRight);
        if(Is("make (?:the|this|that|my) (?:text|words|letters|writing|font)(?: size)? (?:bigger|larger)|(?:increase|enlarge) the (?:font|text)(?: size)?"))return new(ProgramAct.TextBigger);
        if(Is("make (?:the|this|that|my) (?:text|words|letters|writing|font)(?: size)? smaller|(?:decrease|reduce) the (?:font|text)(?: size)?"))return new(ProgramAct.TextSmaller);
        // "Make it bigger" can mean the picture or the window, so only zoom itself counts here.
        if(Regex.IsMatch(w,@"\bzoom\b") && Desktop.ZoomGoal(q) is {} zoom)return new(zoom switch{"zoom in"=>ProgramAct.ZoomIn,"zoom out"=>ProgramAct.ZoomOut,_=>ProgramAct.ZoomReset});
        if(Is("(?:(?:open|make|create|start|add|give me|get me) )?(?:a |another )?(?:new|blank|empty|another) tab|(?:open|make|create|add) another tab"))return new(ProgramAct.NewTab);
        if(Is("(?:(?:open|make|create|start|give me) )?(?:a |another )?(?:new|blank|empty|fresh) (?:text |blank |empty )?(?:file|document|doc|note)"))return new(ProgramAct.NewFile);
        if(Is("(?:(?:open|make|create|start|give me) )?(?:a |another )?(?:new|blank|empty) (?:picture|image|drawing|canvas)"))return new(ProgramAct.NewPicture);
        if(Is($"print(?: (?:it|this|that|(?:the|this|that|my) (?:{Paper}|picture|image|photo|drawing|spreadsheet|presentation)))?"))return new(ProgramAct.Print);
        if(Is("(?:close|shut) (?:the|this|that|my|the current|this current) tab"))return new(ProgramAct.CloseTab);
        if(Is($"(?:export|turn|convert|make|print) (?:it|this|that|(?:the|this|my) {Paper}) (?:as|to|into) (?:a )?pdf(?: file)?"))return new(ProgramAct.ExportPdf);
        if(Is("export (?:it|this|that|(?:the|this|my) (?:picture|image|photo|drawing))"))return new(ProgramAct.Export);
        if(Is("(?:insert|add|put in|make|create) (?:a |another |one )?(?:new |empty |blank )?table(?: here)?"))return new(ProgramAct.InsertTable);
        // OBS only.
        if(Is("pause (?:the |this |my )?(?:recording|video recording)"))return new(ProgramAct.PauseRecording);
        if(Is("(?:stop|end|finish) (?:the |this |my )?(?:recording|video recording)"))return new(ProgramAct.StopRecording);
        if(Is("(?:stop|end|finish) (?:the |this |my )?(?:stream(?:ing)?|live ?stream(?:ing)?)"))return new(ProgramAct.StopStreaming);
        if(Is("(?:add|make|create) (?:a |another )?(?:new )?scene"))return new(ProgramAct.AddScene);
        if(Is("(?:add|make|create) (?:a |another )?(?:new )?source"))return new(ProgramAct.AddSource);
        if(Is("(?:insert|add|put in) (?:a |another )?(?:new )?(?:hyper)?link(?: here)?"))return new(ProgramAct.InsertLink);
        const string wrap="(?:(?:word|text|line) ?wrap(?:ping)?)";
        if(Is($"(?:turn|switch) on (?:the )?{wrap}|(?:turn|switch) (?:the )?{wrap} on|enable (?:the )?{wrap}|wrap the (?:text|lines|words)(?: so (?:that )?i can .+)?"))return new(ProgramAct.WrapOn);
        if(Is($"(?:turn|switch) off (?:the )?{wrap}|(?:turn|switch) (?:the )?{wrap} off|disable (?:the )?{wrap}"))return new(ProgramAct.WrapOff);
        // Players and picture programs whose buttons have no names. Bare "stop" stays GODVIEW's own.
        const string Playing="(?:it|this|that|(?:the|this|that|my) (?:song|music|track|video|movie|film|playback|audio))";
        if(Is($"pause(?: {Playing})?"))return new(ProgramAct.Pause);
        if(Is($"(?:play|resume|unpause|continue)(?: {Playing})?|(?:keep|continue) playing"))return new(ProgramAct.Play);
        if(Is("stop (?:the |this |that |my )?(?:song|music|track|video|movie|film|playback|audio)|stop playing(?: (?:it|this|that))?"))return new(ProgramAct.StopPlaying);
        if(Is("(?:(?:play|go to|skip to) )?(?:the )?next (?:song|track|video|one)|skip (?:this|the) (?:song|track|video)"))return new(ProgramAct.NextItem);
        if(Is("(?:(?:play|go to|go back to) )?(?:the )?previous (?:song|track|video|one)"))return new(ProgramAct.PreviousItem);
        const string full="full[ -]?screen";
        if(Is($"(?:(?:go|switch|change)(?: to)? |enter |make (?:it|this|(?:the|this) (?:video|movie|film)) )?{full}"))return new(ProgramAct.FullScreen);
        if(Is($"(?:exit|leave|close|end|stop|get out of|go out of|turn off) (?:the )?{full}(?: mode)?"))return new(ProgramAct.LeaveFullScreen);
        if(Is("(?:open|show)(?: me)? (?:the |my )?playlist"))return new(ProgramAct.Playlist);
        if(Is("(?:loop|repeat) (?:it|(?:this|the|that|my) (?:current )?(?:song|track|music|video|movie|playlist))|(?:put|play|set) (?:it|(?:this|the|that|my) (?:current )?(?:song|track|music|video|movie|playlist)) on (?:repeat|loop)|turn on (?:repeat|loop(?:ing)?)|turn (?:repeat|loop(?:ing)?) on"))return new(ProgramAct.Repeat);
        const string Shown="(?:it|this|that|(?:the|this|that|my) (?:picture|image|photo|drawing))";
        if(Is($"(?:make|turn|change) {Shown} (?:in ?to |to )?(?:black and white|gr[ae]y ?scale)"))return new(ProgramAct.BlackAndWhite);
        if(Is($"(?:flip|mirror) {Shown}(?: (?:horizontally|sideways|left to right))?"))return new(ProgramAct.FlipAcross);
        if(Is($"flip {Shown} (?:vertically|upside down)"))return new(ProgramAct.FlipDown);
        if(Is("go up(?: (?:one|a|1) (?:folder|level))?|(?:open|go to) the (?:parent|folder above)(?: folder)?"))return new(ProgramAct.UpFolder);
        if(Regex.Match(w,"^(?:sort|order|arrange) (?:it |this |that |them |(?:the|these|my) files )?by (?:the )?(?:file )?(?<by>name|size|type|date)$") is {Success:true} sort)return new(ProgramAct.SortBy,sort.Groups["by"].Value);
        if(Is("(?:extract|unzip) (?:it|this|that|them|everything|(?:the|this|these) (?:files?|zip|archive|zip file))(?: (?:right )?here)?"))return new(ProgramAct.Extract);
        var tool=Regex.Match(w,"^(?:pick|choose|select|use|take|grab|get|switch to|change to|click(?: on)?) (?:the )?(?<tool>paint ?brush|brush|eraser|rubber|pencil|(?:bucket |paint )?fill|(?:paint )?bucket)(?: tool)?$");
        if(tool.Success)return new(ProgramAct.Tool,tool.Groups["tool"].Value switch{"eraser" or "rubber"=>"eraser","pencil"=>"pencil","brush" or "paintbrush" or "paint brush"=>"paintbrush",_=>"bucket fill"});
        var menu=Regex.Match(w,"^(?:open|click(?: on)?|show(?: me)?|press) (?:the )?(?<menu>file|edit|select|view|image|layer|colou?rs|tools|filters|windows|help) menu$");
        if(menu.Success)return new(ProgramAct.Menu,menu.Groups["menu"].Value.Replace("colours","colors"));
        if(Is("how many words (?:is|are|does|do) (?:this|it|there|the|in|have|has|here|document|text|my|letter| )+|(?:what is |whats |show me )?the word count|count (?:the|my) words"))return new(ProgramAct.CountWords);
        return MenuWords.Read(w) is {} entry?new(ProgramAct.Entry,entry):null;
    }
    /// <summary>A name Windows accepts and that names a file, not a kind of file or a place.</summary>
    internal static bool FileName(string name,bool quoted=false)=>
        name.Length is >0 and <=100 && !Regex.IsMatch(name,@"[\\/:*?""<>|\p{Cc}\p{Cf}\p{Zl}\p{Zp}]|^\.|[. ]$|^(?:con|prn|aux|nul|com\d|lpt\d)(?:\.|$)",RegexOptions.IgnoreCase) &&
        (quoted || !NotAName.Contains(name) && !Regex.IsMatch(name,@"^(?:an? |the same|the default|my default|\.?(?:pdf|docx?|jpe?g|png|gif|txt|html?|csv)\b)|\b(?:file|format|template)$|\b(?:in|on|to|into|onto|under) (?:the |my |this |a |our )?(?:\w+ )?(?:desktop|documents|downloads|pictures|folder|drive|usb|stick|onedrive|cloud)\b|\band (?:then )?(?:close|send|email|print|open|share|exit|quit|upload|delete|replace|overwrite)\b|\b(?:replace|overwrite|instead)\b",RegexOptions.IgnoreCase));

    /// <summary>The exact names of a menu entry for this. A label that only comes close is another command.</summary>
    internal static string[] MenuNames(ProgramAct act)=>act switch{
        ProgramAct.Find=>["find"],ProgramAct.SaveAs=>["save as"],ProgramAct.Print=>["print"],ProgramAct.CloseTab=>["close tab","close current tab"],
        ProgramAct.NewFile=>["new","new file","new document","new text file"],ProgramAct.NewPicture=>["new","new image","new picture"],
        ProgramAct.Export=>["export","export as"],
        ProgramAct.WrapOn or ProgramAct.WrapOff=>["word wrap"],ProgramAct.UpFolder=>["up one level"],
        _=>ButtonNames(act)};
    /// <summary>The exact names of a button that does this at once. Find, print and save are not here: a button can search, print or save something else.</summary>
    internal static string[] ButtonNames(ProgramAct act)=>act switch{
        ProgramAct.ZoomIn=>["zoom in"],ProgramAct.ZoomOut=>["zoom out"],ProgramAct.ZoomReset=>["reset zoom","restore default zoom","default zoom"],
        ProgramAct.TextBigger=>["increase font size","grow font","increase size"],ProgramAct.TextSmaller=>["decrease font size","shrink font","decrease size"],
        ProgramAct.NewTab=>["new tab","add new tab"],
        ProgramAct.Bold=>["bold"],ProgramAct.Italic=>["italic"],ProgramAct.Underline=>["underline"],
        ProgramAct.Center=>["center","centre","align center","align centre","center text","center horizontally","align center horizontally"],
        ProgramAct.AlignLeft=>["align left","align text left"],ProgramAct.AlignRight=>["align right","align text right"],
        ProgramAct.ExportPdf=>["export directly as pdf","export as pdf","export to pdf"],
        ProgramAct.Extract=>["extract"],
        _=>[]};
    /// <summary>These words are menu entries with another meaning elsewhere, such as "Size" for letters.</summary>
    internal static bool OnlyArchiver(ProgramAct act)=>act is ProgramAct.UpFolder or ProgramAct.SortBy or ProgramAct.Extract;
    /// <summary>"Print" without dots may print at once, so only an entry that says it opens a window counts.</summary>
    internal static bool EntryFits(ProgramAct act,string label,string text="")
    {
        string name=Label(label);
        if(act==ProgramAct.SortBy)return name==text;
        // Where a window has to follow, the dots say that one does. Without them some programs do it at once.
        if(act==ProgramAct.Entry)return MenuWords.Of(text) is {} words && words.Names.Contains(name) && (!words.Window || Regex.IsMatch(label.Split('\t')[0],@"(?:…|\.\.\.)\s*$"));
        return MenuNames(act).Contains(name) && (act is not (ProgramAct.Print or ProgramAct.SaveAs or ProgramAct.Export) || Regex.IsMatch(label.Split('\t')[0],@"(?:…|\.\.\.)\s*$"));
    }
    /// <summary>The name of a menu entry or button without its access key, dots and shortcut.</summary>
    internal static string Label(string text)
    {
        string name=Regex.Replace(text.Split('\t')[0],@"&(?=[^&])","");
        name=Regex.Replace(name,@"\s*\((?:(?:Ctrl|Shift|Alt)\s?\+\s?)+[^)]*\)\s*$","",RegexOptions.IgnoreCase);
        return Regex.Replace(name,@"(?:…|\.\.\.)\s*$","").Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Shortcuts from each program's own source or help. The same key means other things elsewhere: Ctrl+Plus widens the brush in Paint
    /// and inserts cells in Calc, Ctrl+B jumps to a bracket in Notepad++, Ctrl+N makes a file in 7-Zip, Ctrl+F opens a folder in VLC and
    /// resizes a source in OBS, Ctrl+E overwrites the exported picture in GIMP. A program that is not here gets no key.
    /// GIMP zooms with a plain plus, which its text tool would write into the picture, so that is left out too.
    /// </summary>
    internal static Chord? Known(string process,string title,ProgramAct act,bool tabs)
    {
        string office=process=="soffice.bin"?Regex.Match(title,@"[-–—] LibreOffice (Writer|Calc|Impress|Draw)$").Groups[1].Value:"";
        string? keys=(process,act) switch{
            ("notepad" or "notepad++" or "winword",ProgramAct.Find)=>"Ctrl+F",
            ("notepad" or "notepad++" or "winword",ProgramAct.NewFile)=>"Ctrl+N",
            ("notepad" or "notepad++" or "winword" or "mspaint",ProgramAct.Print)=>"Ctrl+P",
            // Without tabs the same key would empty the window.
            ("notepad",ProgramAct.NewTab) when tabs=>"Ctrl+N",
            ("notepad++",ProgramAct.NewTab)=>"Ctrl+N",
            ("notepad++",ProgramAct.CloseTab)=>"Ctrl+W",
            ("notepad",ProgramAct.ZoomIn or ProgramAct.TextBigger)=>"Ctrl+Plus",
            ("notepad",ProgramAct.ZoomOut or ProgramAct.TextSmaller)=>"Ctrl+Minus",
            ("notepad",ProgramAct.ZoomReset)=>"Ctrl+0",
            ("notepad++",ProgramAct.ZoomIn or ProgramAct.TextBigger)=>"Ctrl+Num +",
            ("notepad++",ProgramAct.ZoomOut or ProgramAct.TextSmaller)=>"Ctrl+Num -",
            ("notepad++",ProgramAct.ZoomReset)=>"Ctrl+Num /",
            ("notepad",ProgramAct.SaveAs)=>"Ctrl+Shift+S",
            ("notepad++",ProgramAct.SaveAs)=>"Ctrl+Alt+S",
            ("mspaint" or "winword",ProgramAct.SaveAs)=>"F12",
            ("mspaint",ProgramAct.SaveKind)=>"F12",("gimp-3",ProgramAct.SaveKind)=>"Ctrl+Shift+E",
            ("mspaint",ProgramAct.ZoomIn)=>"Ctrl+Page Up",
            ("mspaint",ProgramAct.ZoomOut)=>"Ctrl+Page Down",
            ("mspaint",ProgramAct.NewPicture or ProgramAct.NewFile)=>"Ctrl+N",
            ("gimp-3",ProgramAct.NewPicture)=>"Ctrl+N",
            ("gimp-3",ProgramAct.SaveAs)=>"Ctrl+Shift+S",
            ("gimp-3",ProgramAct.Export)=>"Ctrl+Shift+E",
            ("winword",ProgramAct.InsertLink)=>"Ctrl+K",
            ("winword",_)=>Writing(act),
            ("soffice.bin",_) when office is "Writer" or "Calc" or "Impress"=>act switch{
                ProgramAct.Find=>"Ctrl+F",ProgramAct.NewFile=>"Ctrl+N",ProgramAct.SaveAs=>"Ctrl+Shift+S",ProgramAct.Print=>"Ctrl+P",
                ProgramAct.InsertTable=>office=="Writer"?"Ctrl+F12":null,ProgramAct.InsertLink=>"Ctrl+K",
                // In Calc these mark other cells.
                ProgramAct.TextBigger or ProgramAct.TextSmaller when office=="Calc"=>null,
                _=>Writing(act)},
            _=>null};
        return keys==null?null:Chord.Read(keys);
    }
    static string? Writing(ProgramAct act)=>act switch{
        ProgramAct.Bold=>"Ctrl+B",ProgramAct.Italic=>"Ctrl+I",ProgramAct.Underline=>"Ctrl+U",
        ProgramAct.Center=>"Ctrl+E",ProgramAct.AlignLeft=>"Ctrl+L",ProgramAct.AlignRight=>"Ctrl+R",
        ProgramAct.TextBigger=>"Ctrl+]",ProgramAct.TextSmaller=>"Ctrl+[",_=>null};
    // Programs with their own route, or where these words mean something else.
    internal static bool OwnRoute(string process)=>process is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi" or "explorer" or "excel" or
        "applicationframehost" or "systemsettings" or "searchhost" or "searchapp" or "startmenuexperiencehost" or "shellexperiencehost";
    internal static bool Switches(ProgramAct act)=>act is ProgramAct.Bold or ProgramAct.Italic or ProgramAct.Underline or ProgramAct.Center or ProgramAct.AlignLeft or ProgramAct.AlignRight;

    internal static bool OnlyObs(ProgramAct act)=>act is ProgramAct.PauseRecording or ProgramAct.StopRecording or ProgramAct.StopStreaming or ProgramAct.AddScene or ProgramAct.AddSource;

    /// <summary>Why an everyday key does something else in this program, or null. A key the person named is pressed as named.</summary>
    internal static string? OtherMeaning(string process,KeyRequest key,string request)
    {
        if(!key.Ctrl || Regex.IsMatch(request,@"(?i)\b(?:press|hit|push|tap|ctrl|control|command|key|keys)\b"))return null;
        return (process,(char)key.Key) switch{
            ("7zfm",'Z')=>"In 7-Zip, Ctrl+Z opens a file’s comment instead of undoing, so I pressed nothing.",
            ("obs64",'S')=>"In OBS, Ctrl+S stretches the selected source instead of saving, so I pressed nothing.",
            ("vlc",'S')=>"In VLC, Ctrl+S opens streaming instead of saving, so I pressed nothing.",
            _=>null};
    }
    /// <summary>What happened, in words that do not claim more than was seen.</summary>
    internal static string Said(ProgramAct act,string app,bool seen,string how)
    {
        if(seen)return act switch{
            ProgramAct.ZoomIn or ProgramAct.TextBigger=>$"Zoomed in in {app}.",ProgramAct.ZoomOut or ProgramAct.TextSmaller=>$"Zoomed out in {app}.",ProgramAct.ZoomReset=>$"{app} is back at its normal zoom.",
            ProgramAct.NewTab=>$"Opened a new tab in {app}.",ProgramAct.NewFile or ProgramAct.NewPicture=>$"{app} opened something new.",
            ProgramAct.CloseTab=>"Closed the tab.",ProgramAct.Print=>"The print window is open. Nothing is printed until you choose Print there.",
            ProgramAct.ExportPdf or ProgramAct.Export=>"The export window is open.",ProgramAct.SaveAs=>"The Save as window is open.",
            ProgramAct.AddScene=>"Type a name for the new scene in the window that opened.",ProgramAct.AddSource=>"Choose the kind of source in the list that opened.",
            ProgramAct.InsertTable=>"Choose the size of the table in the window that opened.",ProgramAct.InsertLink=>"Fill in the link in the window that opened.",
            ProgramAct.WrapOn=>"Word wrap is on.",ProgramAct.WrapOff=>"Word wrap is off.",
            ProgramAct.Bold=>"It’s bold now.",ProgramAct.Italic=>"It’s italic now.",ProgramAct.Underline=>"It’s underlined now.",
            ProgramAct.Center=>"It’s centered now.",ProgramAct.AlignLeft=>"It’s aligned left now.",ProgramAct.AlignRight=>"It’s aligned right now.",_=>"Done."};
        return $"I {how} in {app}, but I couldn’t check the result.";
    }
    /// <summary>The one zoom level a program prints, such as "100%". Null when there is none or more than one.</summary>
    internal static int? Percent(IEnumerable<string> names)
    {
        var all=names.Select(n=>Regex.Match(n,@"^\s*(\d{1,4}) ?%\s*$")).Where(m=>m.Success).Select(m=>int.Parse(m.Groups[1].Value)).Distinct().Take(2).ToArray();
        return all.Length==1?all[0]:null;
    }
    /// <summary>True when a file of that name is there, with any ending, because the program adds its own.</summary>
    internal static bool Taken(IEnumerable<string> files,string name)=>files.Any(f=>f.Equals(name,StringComparison.OrdinalIgnoreCase) || Regex.Replace(f,@"\.[^. ]{1,8}$","").Equals(name,StringComparison.OrdinalIgnoreCase) ||
        Regex.Replace(f,@"\.[^. ]{1,8}$","").Equals(Regex.Replace(name,@"\.[^. ]{1,8}$",""),StringComparison.OrdinalIgnoreCase));
}
