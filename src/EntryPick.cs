using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>
/// For words that no rule has. The local model gets the names of the program's own menu entries and answers with a number,
/// then says yes or no to that entry alone. It can't name anything that isn't in the list, and it presses nothing.
/// </summary>
internal static class EntryPick
{
    /// <summary>A small model finds its way in a list of this size. A longer list is asked in parts, and the best of them once more.</summary>
    internal const int Part=60,Longest=90,Most=700,LimitMs=6000;
    internal const string Instructions=
        "You match a spoken request to one entry in the menus of the program in front. People use their own words and hints, and rarely know the entry's name. An entry can also open the window or panel where the wish is done.\n"+
        "First work out what should be different or visible afterwards. Then answer with the number of the one entry that does it or opens the place for it. Mind direction, amount and object: left is not right, up is not down, bigger is not smaller, a file is not a folder.\n"+
        "Answer 0 when no entry does it. Also answer 0 for talk, for a request about another program, and for a request to buy something or to write to somebody.";
    internal const string CheckInstructions=
        "You check a menu entry that a program picked for a spoken request. The person sees nothing before it happens, so a wrong entry is worse than none.\n"+
        "Think what exactly this entry does in this program. Then compare the action, the object, the direction and the amount with the request.\n"+
        "Answer yes only when a person who knows the program would choose this very entry for the request, or when it opens the window made for it.\n"+
        "Answer no when it only comes near: another object (a scene instead of a source, the program's window instead of the picture, a file instead of a folder), another direction (vertical instead of sideways), only a part of the wish, or a neighbour of the right entry.";

    /// <summary>Whether these words can be a wish for one menu entry. Everything else never costs a question to the model.</summary>
    internal static bool Possible(string text)
    {
        string q=Regex.Replace(Actions.CommandText(text).Trim(' ','.','!',',','?').ToLowerInvariant().Replace('\u2019','\''),@"\s+"," ");
        if(q.Length is <5 or >120 || !q.Contains(' ') || text.IndexOfAny(['\n','"','\u201c','\u201d','@'])>=0 || Regex.IsMatch(q,@"https?:|www\.") || Intent.IsDiscussion(text) || Intent.MicCheck(text) || PrivateText.Mentions(text))return false;
        // Telling something first and asking for something after it: "my cat walks on the keyboard, make it read only".
        if(Talk.IsMatch(q) && !Regex.IsMatch(q,@"[,.;] (?:so |and |um |uh |please |just )*(?:can|could|i want|i need|i'd like|make|put|keep|hang on to|save|show|give|let|pin|turn|get|take|have|change|find|sort|open|move)\b") ||
            Outside.IsMatch(q) || Question.IsMatch(q) && !About.IsMatch(q) && !Where.IsMatch(q))return false;
        // Something to write, to look up, to send or to do in turn, and what names another place than the menus.
        return !Regex.IsMatch(q,@"^(?:type|write|say|tell|send|reply|ask|remind|explain|call|email|message|text|order|buy|search (?:for|the web|google)|google|look up|how (?:do|can|to|would)|why|who|when|don't|do not|never|scroll|click|press|tap|hit)\b|\b(?:and then|then|after that|(?<!\bi )(?:don't|do not)|instead|godview|orb)\b|\b(?:the|that|this) (?:\w+ )?(?:button|link|icon)\b|\b(?:in|into|to|onto|with|from|using) (?:my )?(?:word|excel|notepad|edge|chrome|firefox|spotify|youtube|gmail|outlook|discord)\b");
    }

    // Telling something, thanking and waiting. No menu has an answer to that.
    static readonly Regex Talk=new(@"^(?:(?:ok|okay|yes|yeah|no|nope|well|oh|so|and|but|hey) )*(?:(?:thanks|thank you|wait|stop|hold on|hang on|never ?mind|good (?:morning|night|evening|job)|hello|hi|bye|sorry|cool|nice|great|wow|okay|yes|no)\b(?:[, ]+[\w']+){0,3}$|(?:he|she|they|we|you|people|someone|somebody|everybody)(?:'\w+)? |i (?:told|said|think|feel|love|like|hate|went|was|had|ate|saw|met|bought|got|know|remember|guess|hope|am (?:hungry|tired|bored|sad|happy|sick|late))\b|i'm (?:hungry|tired|bored|sad|happy|late|going|coming|at|sick(?! of (?:this|these|the|that)))\b|(?:my|the|our|his|her) (?:doctor|mom|mum|mother|dad|father|parents|wife|husband|son|daughter|kids?|child|children|baby|friends?|boss|teacher|neighbou?rs?|brother|sister|dog|cat|weather|food|dinner|lunch|house)\b)",RegexOptions.CultureInvariant);
    // The computer, the house, calls and money are for other ways than the menus of one program.
    static readonly Regex Outside=new(@"\b(?:lamps?|heating|thermostat|kitchen|bedroom|living room|garage|oven|coffee|pizza|taxi|uber|restaurant|flights?|hotel|weather|jokes?|wi-?fi|bluetooth|alarm|timer|appointment|a table for)\b|\b(?:turn|switch) (?:on |off )?the lights?\b|\b(?:shut|turn|restart|reboot|lock|put|switch|log)\b.*\b(?:computer|laptop|pc|machine)\b|\bpay\b",RegexOptions.CultureInvariant);
    // A question only belongs to the menus when it is about what is open here.
    static readonly Regex Question=new(@"^(?:what|what's|which|where|where's|is|are|was|were|does|do|did|has|have|will|how)\b",RegexOptions.CultureInvariant),
        About=new(@"\b(?:this|the|my|these|here|in) (?:\w+ )?(?:file|document|page|picture|image|photo|program|app|thing|song|video|movie|text|words?|layer|scene|sheet|project|archive)\b|\b(?:how many (?:words|characters|letters|lines|pages)|which (?:keys|version of|folders?|files?)|what (?:keys|version of|shortcuts?))\b",RegexOptions.CultureInvariant);

    static readonly Regex Where=new(@"^where (?:do|can|would|could|should) (?:i|we) (?:change|set|find|get|turn|pick|choose|see|load|add|save)\b",RegexOptions.CultureInvariant);
    /// <summary>A question whose answer is a window of the program and not a word on the screen, such as "which version is this".</summary>
    internal static bool MenuQuestion(string text)=>Regex.IsMatch(Actions.CommandText(text).ToLowerInvariant(),@"^(?:which version of|what version of|how many (?:words|characters|letters|lines)\b.*\b(?:this|file|document|text)\b|which (?:keys|shortcuts|folders) (?:do|does|did|was|were|have)|what (?:keys|shortcuts)|where (?:do|can|would|could|should) (?:i|we) (?:change|set|find|get|turn|pick|choose|see|load|add|save)|what kind of (?:file|picture|image|document|video|song) is (?:this|it)|how big is (?:this|the) (?:picture|image|photo|file|document|video)|where are the (?:instructions|settings|options|preferences|shortcuts))\b?",RegexOptions.CultureInvariant) && Possible(text);

    // These sound lasting, but open a window or are taken back by one Undo. They still ask where they aren't harmless.
    static readonly Regex Safe=new(@"^(?:save (?:as|a copy)|(?:find and )?replace|shrink|move to (?:top|bottom)|reset zoom|merge (?:cells|visible layers)|undo history|send to back|search commands)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>What deletes, sends or ends something is never guessed. The person has to name it.</summary>
    internal static bool Guessable(string name)=>name.Length is >1 and <70 && (Safe.IsMatch(name) || !Desktop.Lasting(name)) &&
        !Regex.IsMatch(name,@"\b(?:delete|remove|clear|empty|discard|quit|exit|send|publish|upload|erase|close|uninstall|reset(?! zoom)|stream(?:ing)?|record(?:ing)?|virtual camera|updates?|donate|wipe|abandon|abort|factory|reload|revert|broadcast|archive|trust|sync|vacuum|compact|clean up|answer)\b",RegexOptions.IgnoreCase);
    /// <summary>Done at once: it opens a window first, only changes the view, or one Undo takes it back. Everything else is one short question.</summary>
    internal static bool Harmless(string name)=>Regex.IsMatch(name,@"(?:\u2026|\.{3})\s*$") || EntryWords.Plain(name);

    /// <summary>A view or a change with one Undo also has to share an idea or a word with the request. The model alone is not enough for it.</summary>
    internal static bool AtOnce(string said,string name,string process="")=>Harmless(name) &&
        // Viewers of a stream or a recording see every change of the picture. Only a window or a view goes without a question there.
        (process!="obs64" || Opens(name) || EntryWords.ViewOnly(name)) &&
        !Regex.IsMatch(name,@"\b(?:protect|lock)\b",RegexOptions.IgnoreCase) &&
        // "Delete everything I wrote" is not done by selecting it.
        !(Regex.IsMatch(name,@"\bselect\b",RegexOptions.IgnoreCase) && !Regex.IsMatch(said,@"\b(?:select|highlight|mark|grab|copy)",RegexOptions.IgnoreCase)) && (!EntryWords.Plain(name) || Opens(name) || EntryWords.Shares(said,name));
    static bool Opens(string name)=>Regex.IsMatch(name,@"(?:\u2026|\.{3})\s*$");
    /// <summary>What can be on and off, and which of both is wanted. "I don't need the ruler" must not show a hidden one.</summary>
    internal static bool? On(string said,string name)
    {
        if(Opens(name) || !EntryWords.Switch(name) || Regex.IsMatch(name,@"^(?:show|hide|enter|leave)\b",RegexOptions.IgnoreCase))return null;
        string q=said.ToLowerInvariant().Replace('\u2019','\'');
        if(Regex.IsMatch(q,@"\b(?:hide|get rid of|(?:turn|switch) (?:\w+ ){0,4}?off|disable|don't (?:need|want)|no longer|not? (?:need|want)|no more|without|can go|put away|take away|close|stop (?:showing|wrapping|keeping)|leave)\b"))return false;
        return Regex.IsMatch(q,@"\b(?:show|(?:turn|switch) (?:\w+ ){0,4}?on|enable|bring back|(?:want|like) to see|let me see|give me|keep|put)\b")?true:null;
    }

    internal static string Name(string shown)=>Regex.Replace(Regex.Replace(shown.Split('\t')[0],@"\(&\w\)|&(?!&)",""),@"(?:\s+(?:(?:Ctrl|Alt|Shift)\s*\+\s*\S.*|F\d{1,2}))$|(?:\u2026|\.{3})\s*$","").Trim();
    internal static string Line(string[] path)=>string.Join(" > ",path.Select(Name));
    internal static string List(string app,IReadOnlyList<string[]> entries)
    {
        var text=new StringBuilder(Instructions).Append("\n\nMenu entries in ").Append(app).Append(":\n0. none of these");
        for(int i=0;i<entries.Count;i++)text.Append('\n').Append(i+1).Append(". ").Append(Line(entries[i]));
        return text.ToString();
    }
    /// <summary>Parts that keep each menu together where it fits.</summary>
    internal static List<List<string[]>> Parts(IReadOnlyList<string[]> entries)
    {
        var parts=new List<List<string[]>>();
        foreach(var menu in entries.GroupBy(e=>e[0]))
            foreach(var some in menu.Chunk(Longest))
                if(parts.Count>0 && parts[^1].Count+some.Length<=Part)parts[^1].AddRange(some);
                else parts.Add([..some]);
        return parts;
    }

    /// <summary>The entry that was meant, or null when none is, the model is unsure or it takes too long.</summary>
    /// <summary>What was found and then turned down, for the log.</summary>
    internal static string Refused="";
    internal static async Task<string[]?> Pick(string request,string app,IReadOnlyList<string[]> entries,Func<string,string,string,CancellationToken,Task<string>> ask,CancellationToken token,int limitMs=LimitMs)
    {
        var usable=entries.Where(e=>e.Length>1 && e.All(p=>!Regex.IsMatch(p,@"\bsend\b|\binternet\b|\bonline\b",RegexOptions.IgnoreCase)) && Guessable(Name(e[^1]))).DistinctBy(Line).Take(Most).ToArray();
        if(usable.Length==0)return null;
        Refused="";
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);
        end.CancelAfter(limitMs);
        async Task<string[]?> One(IReadOnlyList<string[]> from)=>
            SkillPick.Read(await ask(List(app,from),SkillPick.Tidy(request),SkillPick.Grammar(from.Count),end.Token).WaitAsync(end.Token),from.Count) is int n and >0?from[n-1]:null;
        try{
            var found=new List<string[]>();
            foreach(var part in Parts(usable))if(await One(part) is {} hit)found.Add(hit);
            var best=found.Count switch{0=>null,1=>found[0],_=>await One(found)};
            if(best==null)return null;
            // "That line can go" is never done by opening something.
            if(Regex.IsMatch(request,@"(?i)\b(?:hide|can go|lose it|no longer (?:see|show))\b") && !EntryWords.Switch(best[^1]) && !Regex.IsMatch(best[^1],@"(?i)\b(?:hide|show|close|leave|exit)\b")){Refused=Line(best);return null;}
            string sure=await ask(CheckInstructions,$"Program: {app}\nRequest: {SkillPick.Tidy(request)}\nEntry: {Line(best)}",SkillPick.CheckGrammar,end.Token).WaitAsync(end.Token);
            if(sure.Trim()=="yes")return best;
            Refused=Line(best);return null;
        }
        catch(OperationCanceledException)when(!token.IsCancellationRequested){Refused="out of time";return null;}
        catch(Exception)when(!token.IsCancellationRequested){return null;}
    }
}

public static partial class Desktop
{
    internal static string EntryOwner(nint h){GetWindowThreadProcessId(h,out uint pid);return AppLabel(ProcessName(pid),Name(h),pid);}
    static readonly System.Collections.Concurrent.ConcurrentDictionary<uint,long> slowMenus=new();
    /// <summary>A question that the program itself has open, such as "Quit GIMP?". Nothing else works there until it is answered.</summary>
    internal static string OpenQuestion(nint h)
    {
        GetWindowThreadProcessId(h,out uint pid);
        return WindowsOfProcess(pid).Where(w=>w!=h && IsWindowVisible(w) && OwnerOf(w,4)==h && Area2(w)>20000).Select(w=>Clean(Name(w),50)).FirstOrDefault(n=>n!="")??"";
    }
    static long Area2(nint w)=>WalkRect(w,out var r)?(long)(r.Right-r.Left)*(r.Bottom-r.Top):0;
    internal static bool Lasting(string name)=>LastingEffect(name) || UnclearCommand("MenuItem",name);
    /// <summary>The names of all entries in the closed menus of the program in front. Nothing opens and nothing is pressed. Empty when the program doesn't tell them.</summary>
    internal static string[][] MenuEntries(nint h,CancellationToken ct)
    {
        uint pid=Check(h);
        if(IsIconic(h) || Browser(h) || PageApp(h) || OwnerOf(h,4)!=0)return [];
        // One that didn't answer a moment ago isn't asked again for each request.
        if(slowMenus.TryGetValue(pid,out long when) && Environment.TickCount64-when<60000)return [];
        var all=new List<string[]>();var clock=Stopwatch.StartNew();
        bool Late()=>ct.IsCancellationRequested || clock.ElapsedMilliseconds>1500 || all.Count>=900;
        nint bar=MenuOf(h);
        if(bar!=0){
            var facts=new MenuData{Size=Marshal.SizeOf<MenuData>(),Mask=0x10};
            if(MenuFacts(bar,ref facts) && (facts.Style&0x08000000)!=0)return [];
            string Text(nint menu,int i){var b=new StringBuilder(260);return MenuText(menu,(uint)i,b,b.Capacity,0x400)>0?b.ToString():"";}
            ButtonMessage(h,0x116,bar,0,2,400,out _);
            void Read(nint menu,string[] path){
                for(int i=0,n=MenuCount(menu);i<n && !Late();i++){
                    string name=Text(menu,i);nint sub=SubMenu(menu,i);
                    if(name.Trim().Length==0)continue;
                    if(sub==0){if(path.Length>0 && (MenuState(menu,(uint)i,0x400)&3)==0)all.Add([..path,name]);}
                    else if(path.Length<4){ButtonMessage(h,0x117,sub,i,2,400,out _);Read(sub,[..path,name]);}
                }
            }
            Read(bar,[]);
        }else{
            // A program that doesn't answer must not hold this up.
            bool Names(out List<string[]> names)=>InTime.Ask(h,2000,()=>{
                // VLC says of every entry of a closed menu that it is out of sight, so only "turned off" counts here.
                var found=new List<string[]>();
                if(OlderRoot(h,0xFFFFFFFC,typeof(Accessibility.IAccessible).GUID,out var root)!=0 || root==null || OlderBar(new(root,0),Late) is not {} top)return found;
                OlderPart[] Inside(OlderPart menu){var kids=menu.Kids();return kids.Length==1 && kids[0].Name==""?kids[0].Kids():kids;}
                void Read(OlderPart[] at,string[] path){
                    foreach(var k in at){
                        if(Late() || found.Count>=900)return;
                        string name=k.Name;if(name.Trim().Length==0)continue;
                        var kids=Inside(k);
                        if(kids.Length>0){if(path.Length<4)Read(kids,[..path,name]);}
                        else if(path.Length>0 && (k.State&1)==0)found.Add([..path,name]);
                    }
                }
                Read(Inside(top),[]);
                return found;
            },out names,ct);
            try{if(Names(out var names))all=names;else{
                // A number of a program that ended is given to another one later.
                foreach(var old in slowMenus)if(Environment.TickCount64-old.Value>=60000)slowMenus.TryRemove(old);
                slowMenus[pid]=Environment.TickCount64;
            }}catch(AggregateException){}
        }
        ct.ThrowIfCancellationRequested();
        // Half a menu would make the nearest of what is left look right.
        if(clock.ElapsedMilliseconds>1500 && all.Count<900)return [];
        return all.Count>8?[..all]:MenuBook.Of(ProcessName(pid),Name(h));
    }
}

public partial class Popup
{
    /// <summary>Stands in for the model in tests on a computer without a graphics card. Questions about the screen need the pictures model, so they are left out then.</summary>
    internal static Func<string,string,string,CancellationToken,Task<string>>? EntryModel=null;

    /// <summary>The program's own menus, read by the model on this PC. Null when nothing was picked. Then the planner looks at the screen.</summary>
    async Task<string?> EntryPickTurn(string q,nint target,CancellationToken token,int traceId)
    {
        if(target==0 || Navigate.IsChecked!=true || EntryModel==null && check || !EntryPick.Possible(q)){Flow(traceId,"no menu pick: words");return null;}
        string[][] entries;
        try{entries=await Task.Run(()=>Desktop.MenuEntries(target,token),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
        catch(Exception e)when(e is TimeoutException || e is not InputTakeoverException && e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException){Flow(traceId,"no menu pick: "+e.GetType().Name);return null;}
        if(entries.Length==0){Flow(traceId,"no menu pick: no names");return null;}
        string app=await Task.Run(()=>Desktop.EntryOwner(target),token);
        string[]? path;
        Thinking(true);
        try{path=await EntryPick.Pick(q,app,entries,EntryModel??((rules,prompt,grammar,ct)=>brain.Short(prompt,null,grammar,8,ct,rules)),token,EntryModel==null?EntryPick.LimitMs:240000);}
        finally{Thinking(false);}
        token.ThrowIfCancellationRequested();
        Flow(traceId,"menu pick "+(path==null?"none"+(EntryPick.Refused==""?"":" ("+EntryPick.Refused+")"):EntryPick.Line(path))+" of "+entries.Length);
        // Another window may have come to the front while the model was reading.
        if(path==null || await Task.Run(()=>Desktop.Target(target)!=target,token))return null;
        string shown=path[^1].Split('\t')[0],name=EntryPick.Name(path[^1]),menu=EntryPick.Name(path[0]);
        // The menu itself asks, with the same question as for an entry that was named, and only once.
        bool sure=EntryPick.AtOnce(q,shown,Desktop.ProcessOf(target));
        return await MenuTurn(q,new MenuRequest([..path.Select(EntryPick.Name)],On:EntryPick.On(q,shown),Sure:true,Guessed:!sure),target,token) ??
            (await Task.Run(()=>Desktop.OpenQuestion(target),token) is {Length:>0} open?$"I couldn\u2019t reach \u201c{name}\u201d in the {menu} menu. \u201c{open}\u201d is open in {app}, and that may need an answer first.":
            $"I couldn\u2019t reach \u201c{name}\u201d in the {menu} menu, so I chose nothing.");
    }
}
