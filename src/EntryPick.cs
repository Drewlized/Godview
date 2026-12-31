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
        "A person asked for something in their own words, and a program found one menu entry that may be meant. You decide whether it is the right one.\n"+
        "Answer yes when the entry does what they asked for, or opens the window or panel where it is done, even if the words are very different.\n"+
        "Answer no when it does something else, the opposite, another amount, or the same to another thing, or when it only shares a word or a subject with the request.";

    /// <summary>Whether these words can be a wish for one menu entry. Everything else never costs a question to the model.</summary>
    internal static bool Possible(string text)
    {
        string q=Regex.Replace(Actions.CommandText(text).Trim(' ','.','!',',','?').ToLowerInvariant().Replace('\u2019','\''),@"\s+"," ");
        if(q.Length is <5 or >120 || !q.Contains(' ') || text.IndexOfAny(['\n','"','\u201c','\u201d','@'])>=0 || Regex.IsMatch(q,@"https?:|www\.") || Intent.IsDiscussion(text) || Intent.MicCheck(text) || PrivateText.Mentions(text))return false;
        // Something to write, to look up, to send or to do in turn, and what names another place than the menus.
        return !Regex.IsMatch(q,@"^(?:type|write|say|tell|send|reply|ask|remind|explain|call|email|message|text|order|buy|search (?:for|the web|google)|google|look up|how (?:do|can|to|would)|why|who|when|click|press|tap|hit)\b|\b(?:and then|then|after that|don't|do not|never|instead|godview|orb)\b|\b(?:the|that|this) (?:\w+ )?(?:button|link|icon)\b|\b(?:in|into|to|onto|with|from|using) (?:my )?(?:word|excel|notepad|edge|chrome|firefox|spotify|youtube|gmail|outlook|discord)\b");
    }

    /// <summary>What deletes, sends or ends something is never guessed. The person has to name it.</summary>
    internal static bool Guessable(string name)=>name.Length is >1 and <70 && !Desktop.Lasting(name) &&
        !Regex.IsMatch(name,@"\b(?:delete|remove|clear|empty|discard|quit|exit|send|publish|upload|erase|close|uninstall|reset|stream(?:ing)?|record(?:ing)?|virtual camera|updates?|donate)\b",RegexOptions.IgnoreCase);
    /// <summary>Done at once: it opens a window first, only changes the view, or one Undo takes it back. Everything else is one short question.</summary>
    internal static bool Harmless(string name)=>Regex.IsMatch(name,@"(?:\u2026|\.{3})\s*$") || EntryWords.Plain(name);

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
    internal static async Task<string[]?> Pick(string request,string app,IReadOnlyList<string[]> entries,Func<string,string,string,CancellationToken,Task<string>> ask,CancellationToken token,int limitMs=LimitMs)
    {
        var usable=entries.Where(e=>e.Length>1 && Guessable(Name(e[^1]))).DistinctBy(Line).Take(Most).ToArray();
        if(usable.Length==0)return null;
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);
        end.CancelAfter(limitMs);
        async Task<string[]?> One(IReadOnlyList<string[]> from)=>
            SkillPick.Read(await ask(List(app,from),SkillPick.Tidy(request),SkillPick.Grammar(from.Count),end.Token).WaitAsync(end.Token),from.Count) is int n and >0?from[n-1]:null;
        try{
            var found=new List<string[]>();
            foreach(var part in Parts(usable))if(await One(part) is {} hit)found.Add(hit);
            var best=found.Count switch{0=>null,1=>found[0],_=>await One(found)};
            if(best==null)return null;
            string sure=await ask(CheckInstructions,$"Request: {SkillPick.Tidy(request)}\nMenu entry in {app}: {Line(best)}",SkillPick.CheckGrammar,end.Token).WaitAsync(end.Token);
            return sure.Trim()=="yes"?best:null;
        }
        catch(OperationCanceledException)when(!token.IsCancellationRequested){return null;}
        catch(Exception)when(!token.IsCancellationRequested){return null;}
    }
}

public static partial class Desktop
{
    internal static string EntryOwner(nint h){GetWindowThreadProcessId(h,out uint pid);return AppLabel(ProcessName(pid),Name(h),pid);}
    internal static bool Lasting(string name)=>LastingEffect(name) || UnclearCommand("MenuItem",name);
    /// <summary>The names of all entries in the closed menus of the program in front. Nothing opens and nothing is pressed. Empty when the program doesn't tell them.</summary>
    internal static string[][] MenuEntries(nint h,CancellationToken ct)
    {
        uint pid=Check(h);
        if(IsIconic(h) || Browser(h) || PageApp(h) || OwnerOf(h,4)!=0)return [];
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
            var look=Task.Run(()=>{
                var found=new List<string[]>();
                if(OlderRoot(h,0xFFFFFFFC,typeof(Accessibility.IAccessible).GUID,out var root)!=0 || root==null || OlderBar(new(root,0),Late) is not {} top)return found;
                OlderPart[] Inside(OlderPart menu){var kids=menu.Kids();return kids.Length==1 && kids[0].Name==""?kids[0].Kids():kids;}
                void Read(OlderPart[] at,string[] path){
                    foreach(var k in at){
                        if(Late() || found.Count>=900)return;
                        string name=k.Name;if(name.Trim().Length==0)continue;
                        var kids=Inside(k);
                        if(kids.Length>0){if(path.Length<4)Read(kids,[..path,name]);}
                        else if(path.Length>0 && (k.State&(1|0x8000))==0)found.Add([..path,name]);
                    }
                }
                Read(Inside(top),[]);
                return found;
            });
            try{if(look.Wait(2000,ct))all=look.Result;}catch(AggregateException){}
        }
        ct.ThrowIfCancellationRequested();
        return all.Count>8?[..all]:MenuBook.Of(ProcessName(pid),Name(h));
    }
}

public partial class Popup
{
    /// <summary>Stands in for the model in tests on a computer without a graphics card.</summary>
    internal static Func<string,string,string,CancellationToken,Task<string>>? EntryModel=null;

    /// <summary>The program's own menus, read by the model on this PC. Null when nothing was picked. Then the planner looks at the screen.</summary>
    async Task<string?> EntryPickTurn(string q,nint target,CancellationToken token,int traceId)
    {
        if(target==0 || Navigate.IsChecked!=true || EntryModel==null && (check || brain.Online!=null) || !EntryPick.Possible(q))return null;
        string[][] entries;
        try{entries=await Task.Run(()=>Desktop.MenuEntries(target,token),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
        catch(Exception e)when(e is TimeoutException || e is not InputTakeoverException && e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException){return null;}
        if(entries.Length==0)return null;
        string app=await Task.Run(()=>Desktop.EntryOwner(target),token);
        string[]? path;
        Thinking(true);
        try{path=await EntryPick.Pick(q,app,entries,EntryModel??((rules,prompt,grammar,ct)=>brain.Short(prompt,null,grammar,8,ct,rules)),token,EntryModel==null?EntryPick.LimitMs:240000);}
        finally{Thinking(false);}
        token.ThrowIfCancellationRequested();
        Flow(traceId,"menu pick "+(path==null?"none":EntryPick.Line(path))+" of "+entries.Length);
        // Another window may have come to the front while the model was reading.
        if(path==null || await Task.Run(()=>Desktop.Target(target)!=target,token))return null;
        string name=EntryPick.Name(path[^1]),menu=EntryPick.Name(path[0]),question=$"Choose \u201c{name}\u201d in the {menu} menu?";
        return await Everyday(q,EntryPick.Harmless(path[^1].Split('\t')[0])?null:question,question,"Choose",async ct=>
            await MenuTurn(q,new MenuRequest([..path.Select(EntryPick.Name)],Sure:true),target,ct) ?? $"I couldn\u2019t reach \u201c{name}\u201d in the {menu} menu, so I chose nothing.",token);
    }
}
