using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum PartKind{App,Site,Folder,Settings,File,Control,Sound,Windows,Named,Front,Close,Type,Key,Scroll,Browse,Video,Search,Wait,Picture,Pointer,Copy}

/// <summary>One part of a longer sentence. Name is the app, site or folder that it opens.</summary>
internal sealed record SentencePart(string Text,PartKind Kind,string Name="")
{
    /// <summary>Afterwards another window is in front.</summary>
    internal bool Opens=>Kind is PartKind.App or PartKind.Site or PartKind.Folder or PartKind.Settings or PartKind.File;
    /// <summary>It acts on whatever window is in front, so that has to be the right one.</summary>
    internal bool NeedsFront=>Kind is PartKind.Front or PartKind.Close or PartKind.Type or PartKind.Key or PartKind.Scroll or PartKind.Browse or PartKind.Video or PartKind.Copy;
}

/// <summary>
/// Reads "open Chrome, go to YouTube and make it louder" as separate requests. It only splits a sentence when
/// every part is a request that GODVIEW already knows by itself, without the AI model. If a single word can't be
/// placed, the answer is null and the whole sentence takes the same way as before.
/// </summary>
internal static class SeveralThings
{
    internal const int Most=5;
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Joins=@"(?:and|then|also|plus|after that|afterwards|next,|finally)";
    // Speech often comes without commas, so a new request may also start at its own verb.
    const string Starts=@"(?:open|launch|close|minimi[sz]e|maximi[sz]e|mute|unmute|pause|go to|make it|turn (?:up|down|on|off|it|the)|scroll|take a screen ?shot|type)";
    static readonly Regex separator=new(@"(?:\s*[,;.!]\s+(?:"+Joins+@"[,\s]+)*|\s+(?:"+Joins+@"[,\s]+)+|(?<=\S)\s+(?="+Starts+@"\b))",Loose);
    // A condition, a choice, a correction or a negation changes what the other words mean.
    static readonly Regex doubt=new(@"\b(?:not|dont|don.t|do n.t|doesn.t|never|no|nope|without|except|unless|instead|rather|actually|wait|hold on|sorry|i mean|i meant|scratch that|or|if|when|whenever|while|until|till|before|once|every|each|later|tomorrow|tonight|but|only|maybe|why|how|because|same time)\b|\bafter (?!that\b)",Loose);
    // The other hand on the mouse: these belong to the longer jobs.
    static readonly Regex byHand=new(@"\b(?:drag|drop|double[- ]?click|right[- ]?click|draw|paint (?:a|an|the|me|some)|select all the|hold down)\b",Loose);
    static readonly Regex verb=new(@"^(?<verb>open up|open|launch|start|bring up|pull up|go to|close|quit|exit|minimi[sz]e|maximi[sz]e)\s+\S",Loose);
    // Words that can end a search or a title only by accident.
    static readonly Regex louder=new(@"^(?:make|turn) (?:it|the (?:volume|sound|music|video)) (?:(?:a (?:bit|little)|much) )?(?:louder|quieter|up|down)(?: (?:a (?:bit|little)|to \w+(?: percent|%)?))?$|^turn (?:up|down) the (?:volume|sound)$",Loose);

    /// <summary>A quick look, so that a short request loses no time.</summary>
    internal static bool Maybe(string sentence)=>sentence.Length is >=8 and <=300 && separator.IsMatch(sentence.Trim());
    internal static SentencePart[]? Read(string sentence,Func<string,string?> app)
    {
        string text=sentence.Trim();
        if(text.Length is <8 or >300 || text.Any(char.IsControl) || text.IndexOfAny(['"','“','”'])>=0)return null;
        text=Regex.Replace(Actions.CommandText(text),@"^(?:first(?: of all)?|firstly)[,\s]+","",Loose).Trim().TrimEnd('.','!','?',',',' ');
        text=Regex.Replace(text,@"[,\s]+(?:please|for me|thanks|thank you|at the end)$","",Loose);
        if(!separator.IsMatch(text) || byHand.IsMatch(text) || WindowsControl.OnlyAsks(sentence))return null;
        var pieces=new List<(int Start,int End,string Join)>();
        int from=0;string join="";
        foreach(Match m in separator.Matches(text)){
            if(m.Index>from)pieces.Add((from,m.Index,join));
            from=m.Index+m.Length;join=m.Value;
        }
        if(from<text.Length)pieces.Add((from,text.Length,join));
        if(pieces.Count is <2 or >16)return null;
        var parts=Split(text,pieces,0,[],app);
        if(parts==null || parts.Count<2)return null;
        parts=Together(parts);
        if(parts.Count is <2 or >Most || AlreadyOne(text,parts,app))return null;
        return [..parts];
    }

    // The shortest known part first. A piece that is not known by itself joins the next one.
    static List<SentencePart>? Split(string text,List<(int Start,int End,string Join)> pieces,int at,List<SentencePart> before,Func<string,string?> app)
    {
        if(at==pieces.Count)return before;
        if(before.Count>Most+1)return null;
        for(int end=at;end<pieces.Count;end++){
            string words=text[pieces[at].Start..pieces[end].End].Trim();
            if(doubt.IsMatch(words) && !Free(words))break;
            var part=Know(words,app) ?? Borrowed(words,before,app);
            if(part==null)continue;
            if(TakesRest(part)){
                // What is typed or remembered is the person's own text, up to the end of the sentence.
                string rest=text[pieces[at].Start..];
                return Know(rest,app) is {} whole && whole.Kind==part.Kind?[..before,whole]:null;
            }
            // "Search for cats and dogs", "play Salt and Pepper": a title may go on.
            if(end+1<pieces.Count && OpenEnded(part) && !Ends(pieces[end+1].Join,text[pieces[end+1].Start..pieces[end+1].End]))continue;
            if(Split(text,pieces,end+1,[..before,part],app) is {} found)return found;
        }
        return null;
    }
    static bool Free(string words)=>TypeRequest.Read(words)!=null || Desktop.Dictated(words) is {Length:>0} || Wait(words)?.Text=="";
    static bool TakesRest(SentencePart part)=>part.Kind==PartKind.Type || part.Kind==PartKind.Wait && part.Name=="reminder";
    static bool OpenEnded(SentencePart part)=>part.Kind==PartKind.Search || part.Kind==PartKind.Video && part.Name=="title";
    static bool Ends(string join,string next)=>Regex.IsMatch(join,@"\b(?:then|after that|afterwards)\b",Loose) || louder.IsMatch(next.Trim());

    // "Open Word and Excel": the second name uses the first verb. It must be something that can be opened here.
    static SentencePart? Borrowed(string words,List<SentencePart> before,Func<string,string?> app)
    {
        if(before.Count==0 || !(before[^1].Opens || before[^1].Kind==PartKind.Named))return null;
        var used=verb.Match(Actions.CommandText(before[^1].Text));
        if(!used.Success || words.Split(' ').Length>5 || verb.IsMatch(words))return null;
        string action=used.Groups["verb"].Value;
        if(Know("open "+words,app) is not {Kind:PartKind.App or PartKind.Site or PartKind.Folder} thing)return null;
        if(before[^1].Kind!=PartKind.Named)return action.Equals("go to",StringComparison.OrdinalIgnoreCase) && thing.Kind==PartKind.App?null:thing;
        return thing.Kind==PartKind.App?Know(action+" "+words,app):null;
    }

    // "Go to YouTube" and "search for piano music" is one request that GODVIEW already does as a whole.
    static List<SentencePart> Together(List<SentencePart> parts)
    {
        var result=new List<SentencePart>();
        foreach(var part in parts){
            if(result.Count>0 && part.Kind==PartKind.Search && result[^1] is {Kind:PartKind.Site,Name:"YouTube"} && VideoGoal.Read(result[^1].Text+" and "+part.Text,false)?.Mode=="search")
                result[^1]=new(result[^1].Text+" and "+part.Text,PartKind.Search,"YouTube");
            else result.Add(part);
        }
        return result;
    }

    static bool AlreadyOne(string text,List<SentencePart> parts,Func<string,string?> app)
    {
        string cmd=text.ToLowerInvariant();
        // The page that is meant is not the one in front yet, and only YouTube has a fixed way to search it.
        for(int i=1;i<parts.Count;i++)
            if(parts[i].Kind==PartKind.Search && parts[i].Name=="" && parts[i-1] is {Kind:PartKind.Site or PartKind.App or PartKind.Folder or PartKind.File})return true;
        // Two parts of one thing are planned together, with one question.
        if(WindowsPlan.Parse(cmd,false,Actions.SpokenNumber)!=null || WindowsControl.Parse(cmd,Actions.SpokenNumber)!=null)return true;
        if(DelayRequest.Read(text,DateTimeOffset.Now,TimeZoneInfo.Local).Request?.Kind==DelayKind.Action)return true;
        if(app(text)!=null || Desktop.Destination(cmd)!=null || Desktop.ContinueOnTab(text)!=null || Desktop.TabWork(text) is {Query:not null})return true;
        if(VideoGoal.Read(text,true) is {Mode:"search"} && parts.Count==1)return true;
        return FileRequest.Read(text,false,DateTime.Now)!=null && !parts.Any(p=>p.Kind==PartKind.File);
    }

    static readonly Regex folder=new(@"^(?:open(?: up)?|show(?: me)?|go to|bring up|pull up) (?:the |my )?(?<name>downloads|documents|pictures|music|videos)(?: folder)?$",Loose);
    static readonly Regex plainSearch=new(@"^(?:google|search google for|search the web for|search youtube for|search for|look up) \S",Loose);

    /// <summary>What these words do by themselves, or null when only the AI model could tell.</summary>
    internal static SentencePart? Know(string words,Func<string,string?> app)
    {
        string text=words.Trim().TrimEnd('.','!','?',',',' ');
        if(text.Length is <4 or >240)return null;
        string q=SpokenSites.Normalize(Desktop.FluentAction(text)),cmd=Actions.CommandText(q).TrimEnd('.','?','!').ToLowerInvariant();
        if(Desktop.AtPointer(cmd))return null;
        SentencePart Is(PartKind kind,string name="")=>new(text,kind,name);
        if(TypeRequest.Read(q)!=null || Desktop.Dictated(q) is {Length:>0})return Is(PartKind.Type);
        if(Wait(q) is {} wait)return wait.Text==""?Is(PartKind.Wait,wait.Kind):null;
        if(Intent.IsDiscussion(q) || q.Contains('?'))return null;
        if(KeyRequest.Read(q) is {Key:not null})return Is(PartKind.Key);
        if(VolumeRequest.Read(q)!=null || SoundRequest.Resolve(q)!=null)return Is(PartKind.Sound);
        if(DesktopRequest.Read(q)!=null)return Is(PartKind.Windows);
        if(folder.Match(cmd) is {Success:true} known)return Is(PartKind.Folder,char.ToUpperInvariant(known.Groups["name"].Value[0])+known.Groups["name"].Value[1..]);
        if(cmd is "open file explorer" or "show file explorer")return Is(PartKind.App,"File Explorer");
        if(cmd is "open settings" or "open the settings" or "open windows settings")return Is(PartKind.Settings,"Settings");
        if(cmd is "open chrome" or "open google chrome")return Is(PartKind.App,"Google Chrome");
        if(Desktop.Destination(cmd) is {} site)return Is(PartKind.Site,site);
        // "Open Word on the left screen" opens it and then moves it there.
        if((app(cmd) ?? app(Desktop.RemoveDisplay(cmd))) is {} name)return Is(PartKind.App,name);
        if(FileRequest.Read(q,false,DateTime.Now) is {Open:true})return Is(PartKind.File);
        if(WindowsSettings.Parse(cmd,false) is {} page)return Is(PartKind.Settings,page.Page.Title);
        // Only a clear on, off, more or less. A plain question gives an answer, not an action.
        if(WindowsControl.Parse(cmd,Actions.SpokenNumber) is {Action:not "read"})return Is(PartKind.Control);
        if(Desktop.NamedWindowGoal(q) is {} window)
            return AppWindows.Programs.ContainsKey(window.App) || app("open "+window.App)!=null?Is(PartKind.Named,window.App):null;
        if(Desktop.CloseGoal(cmd) is {} goal)return Is(goal is "calculator" or "paint" or "notepad" or "file explorer" || goal.StartsWith("settings")?PartKind.Named:PartKind.Close,goal);
        if(Desktop.WindowGoal(q) is {Previous:false,Kind:not "reopen"} || Desktop.DisplayMove(cmd)!=null)return Is(PartKind.Front);
        if(Desktop.ScrollRequest(q)!=null)return Is(PartKind.Scroll);
        if(PointerPaceRequest.Read(q,PointerPace.Normal)!=null)return Is(PartKind.Pointer);
        if(Desktop.WantsShot(cmd))return Is(PartKind.Picture);
        if(Desktop.NewTabGoal(q) || Desktop.RelativeTab(q)!=0 || Desktop.TabPosition(cmd)!=0 || Desktop.ZoomGoal(q)!=null || Desktop.ToolbarIntent(q)!=null ||
            Desktop.NavigationGoal(cmd,"")!=null || Desktop.LinkNumber(cmd)!=0)return Is(PartKind.Browse);
        if(plainSearch.IsMatch(cmd))return Is(PartKind.Search,cmd.Contains("youtube")?"YouTube":cmd.Contains("google") || cmd.Contains("the web")?"Google":"");
        if(Desktop.DirectLabel(q) is "full screen" or "exit full screen")return Is(PartKind.Browse);
        if(cmd is "copy this" or "copy that" or "copy it")return Is(PartKind.Copy);
        return VideoGoal.Read(q,true) switch{
            {Mode:"pause" or "resume" or "next" or "previous" or "index"}=>Is(PartKind.Video),
            {Mode:"play",Terms.Length:>0} when Regex.IsMatch(cmd,@"^(?:play|watch) ")=>Is(PartKind.Video,"title"),
            _=>null};
    }
    // Text is empty for a timer or reminder that starts now. An action that waits belongs to the whole sentence.
    static (string Kind,string Text)? Wait(string q)=>DelayRequest.Read(q,DateTimeOffset.Now,TimeZoneInfo.Local) switch{
        ({Kind:DelayKind.Timer},_)=>("timer",""),({Kind:DelayKind.Reminder},_)=>("reminder",""),({} other,_)=>("action",other.Text),_=>null};

    // ---- What was done ----

    static readonly Regex failed=new(@"\b(?:could ?n.t|could not|can.t|cannot|did ?n.t|did not|does ?n.t|was ?n.t|is ?n.t|are ?n.t|won.t|unable|no longer|declined|failed|unavailable|disabled|not available|not found|not in front|too long|try again|nothing|(?:left|leave) (?:it|the|that|them|those|everything)|may be waiting|may not|kept another|stopped|paused before|is still|is empty|moved to something)\b|"+
        @"^(?:which|what|where|no|bring|please|click|say|point|focus|select|i (?:need|lost|don.t)|this pc|there.s no|that (?:tab|window|page)|the (?:tab|cursor|page|window|display|active|layout)[\w ]* (?:changed|moved|has))\b|\?\s*$",Loose);
    /// <summary>The answer says that this part was not done, or asks something, so the next part must not run.</summary>
    internal static bool Failed(SentencePart part,string answer)
    {
        // A title or a file name may say anything.
        string text=Regex.Replace(answer,"“[^”]*”|\"[^\"]*\"","“”").Trim();
        if(text.Length==0)return true;
        // "Close Word" is done when Word was never open.
        if(part.Kind==PartKind.Named && Regex.IsMatch(part.Text,@"\b(?:close|quit|exit|shut)\b",Loose) && Regex.IsMatch(text,@"^[^.]{1,60} isn.t open\.$",Loose))return false;
        // Opening is asked of Windows. A remark about where the window went does not undo it.
        if(part.Opens && Regex.IsMatch(text,@"^(?:opening|opened|brought|showing)\b",Loose))return false;
        if(part.Kind is PartKind.Wait or PartKind.Windows)return !Regex.IsMatch(text,@"^(?:i.ll (?:ring|remind)|timer set|“” timer set|here.s the desktop|i brought)\b",Loose) && failed.IsMatch(text);
        return failed.IsMatch(text);
    }
    internal static string List(IEnumerable<string> items)
    {
        var all=items.Select(i=>"“"+i.Trim().TrimEnd('.','!','?',',')+"”").ToArray();
        return all.Length<2?string.Concat(all):string.Join(", ",all[..^1])+" and "+all[^1];
    }
}
