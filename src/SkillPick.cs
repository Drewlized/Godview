using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Why no question about a skill follows. Today's way then takes the request.</summary>
internal enum PickNo{None,NotForThis,NoModel,TooSlow,Failed,BadAnswer,NothingFits,Unsure,NeedsWords,Moved}

/// <summary>
/// What the model read in a request. This is never permission: with No=None one question may be asked,
/// and in every other case the skill is at most a hint for the planner.
/// </summary>
internal sealed record SkillPicked(Skill? Skill,string App,PickNo No)
{
    internal bool Asks=>Skill!=null && No==PickNo.None;
}

/// <summary>
/// For a request in words that no phrase has. The local model gets the titles of one app and answers with a number,
/// then says yes or no to that title alone. It can't name a step, a window or a word to type.
/// This file has no way to carry anything out. SkillTurn asks the person first.
/// </summary>
internal static class SkillPick
{
    /// <summary>Both readings together. A slower model is not waited for.</summary>
    internal const int ModelMs=4000;
    // When it was too slow twice in a row, this PC is not asked again until the program starts anew. Nobody waits for it every time.
    static int slow;
    internal static bool Worth=>Volatile.Read(ref slow)<2;
    internal static void Timed(PickNo no){if(no==PickNo.TooSlow)Interlocked.Increment(ref slow);else if(no is not (PickNo.NotForThis or PickNo.NoModel))Interlocked.Exchange(ref slow,0);}
    const int LongestRequest=200,MostSkills=120;

    // The instructions and the list stay the same from request to request, so the engine can keep them.
    internal const string Instructions=
        "You match a spoken request to a list of tasks for the app in front. People use their own words, slang and hints: \"it's too small\" means make it bigger, \"shut it up\" means mute it, \"I can't follow him\" on a video means captions.\n"+
        "First work out what should be different afterwards. Then answer with the number of the one task that makes exactly that difference. Mind direction and amount: up is not back, large is not extra large, on is not off.\n"+
        "Answer 0 when no task on the list makes that difference. Also answer 0 for a question about content, a request to write, send, delete, buy or play something, or a request for a particular person, song, file or item.";
    internal const string CheckInstructions=
        "A person asked for something in their own words, and a program found one task that may be meant. You decide whether to offer it.\n"+
        "Answer yes when doing the task gives the person what they asked for, even if the words are very different.\n"+
        "Answer no when the task does something else, the opposite, another amount, or the same to another thing, or when it only shares a word or a subject with the request.";
    internal const string CheckGrammar="root ::= \"yes\" | \"no\"\n";

    /// <summary>The app whose list is used. Without a known app in front, these are the Windows settings.</summary>
    internal static string App(string[] front)=>front.Length==0?"settings":front[0];
    internal static Skill[] List(string app,Skill[]? skills=null)=>(skills??SkillBook.All).Where(s=>s.Apps.Contains(app)).Take(MostSkills).ToArray();

    /// <summary>Those that may be used by default: seen working in the real program, and not with the person's mouse.</summary>
    internal static Skill[] Usable()=>usable??=SkillBook.All.Where(s=>s.Tested!="none" && !s.UsesMouse).ToArray();
    static Skill[]? usable;

    // Programs whose skills were looked through one by one. Any other program asks first.
    static readonly HashSet<string> looked=[.."browser firefox chrome edge explorer settings calculator mediaplayer notepad npp obs vlc paint photos snipping".Split(' ')];
    // These send a page to a company, make the keyboard or the screen seem broken, can lose something typed or the place in a video, change a text or a picture, or show in a recording that runs.
    static readonly Regex asks=new(@"^(?:chrome\.translate|settings\.(?:filter-keys-on|color-filters-on)|notepad\.select-all|(?:browser|firefox)\.(?:reload|page-(?:back|forward)|home$)|calculator\.memory|notepad\.(?:time-date|link|style|bullets|numbers)|paint\.(?:new|background|import|crop)|photos\.rotate|vlc\.(?:stop|snapshot|wallpaper|visual)|"+
        @"obs\.(?:record(?:-|$)|stream|replay|vcam|studio|transition|scene$|add-scene|mute|collection|profile|fit|docks-reset)|npp\.(?:sort|duplicate|empty|up$|down$|case|trim|tabs|comment|path|filename|reverse|join|replace|utf8|column))",RegexOptions.CultureInvariant);
    /// <summary>
    /// The model can read a request wrongly. A task that only opens or shows something, or that is seen at once and easily
    /// taken back, goes without a question. Everything else asks first. The list stands here and not in the skills, so no
    /// skill can say it of itself. It gives no permission: each press still asks what it asks today.
    /// </summary>
    internal static bool Gentle(Skill s)=>looked.Contains(s.Id.Split('.')[0]) && !asks.IsMatch(s.Id) && !s.UsesMouse;

    internal static string Tasks(string app,Skill[] list)
    {
        var text=new StringBuilder(Instructions).Append("\n\nTasks in ").Append(SkillApps.Find(app)?.Name??app).Append(":\n0. none of these");
        for(int i=0;i<list.Length;i++){
            text.Append('\n').Append(i+1).Append(". ").Append(list[i].Do);
            if(Examples(list[i]) is {Length:>0} more)text.Append(" (").AppendJoin("; ",more).Append(')');
        }
        return text.ToString();
    }
    static readonly Dictionary<Skill,string[]> examples=new(ReferenceEqualityComparer.Instance);
    /// <summary>At most two ways to ask that say something the title does not.</summary>
    static string[] Examples(Skill s)
    {
        lock(examples){
            if(examples.TryGetValue(s,out var ready))return ready;
            var known=Words(s.Do).ToHashSet();
            var more=new List<string>();
            foreach(string say in s.Say.Take(4)){
                string text=SkillPhrase.Read(say).Texts(1)[0];
                var words=Words(text).ToArray();
                int fresh=words.Count(w=>!known.Contains(w));
                if(fresh==0 || fresh*2<words.Length)continue;
                more.Add(Regex.Replace(text,@"\{\w+\}","…"));known.UnionWith(words);
                if(more.Count==2)break;
            }
            return examples[s]=more.ToArray();
        }
    }
    static IEnumerable<string> Words(string text)=>SkillWords.Read(text).List().Where(w=>!SkillWords.Small(w)).Select(SkillWords.Stem).Distinct();

    /// <summary>Only numbers that are on the list. No word of the person gets into it.</summary>
    internal static string Grammar(int count)=>new StringBuilder("root ::= ").AppendJoin(" | ",Enumerable.Range(0,count+1).Select(n=>$"\"{n}\"")).Append('\n').ToString();
    internal static string Tidy(string text)=>Regex.Replace(text,@"[\p{C}\p{Zl}\p{Zp}\s]+"," ").Trim();
    internal static string CheckPrompt(string request,Skill skill,string app)=>$"Request: {Tidy(request)}\nTask in {SkillApps.Find(app)?.Name??app}: {skill.Do}";

    /// <summary>The number from the answer, 0 for none of them, or null when the answer is not one of the numbers.</summary>
    // Checked again here, because another engine or version could ignore the grammar.
    internal static int? Read(string? answer,int count)
    {
        string text=answer?.Trim(' ','\n','\r','\t')??"";
        return Regex.IsMatch(text,@"\A(?:0|[1-9][0-9]{0,2})\z") && int.Parse(text) is var n && n<=count?n:null;
    }

    /// <summary>False for words that are no wish for one task. Those never cost a question to the model.</summary>
    internal static bool Possible(string request)
    {
        string text=Tidy(request);
        return text.Length is >=5 and <=LongestRequest && text.Contains(' ') && !SkillFinder.NotOneTask(text) && !SkillFinder.Private(text);
    }

    /// <param name="ask">Instructions, prompt, grammar. Null when no local model may be used.</param>
    /// <param name="still">Whether the same window is still in front. Asked when the answer is there.</param>
    internal static async Task<SkillPicked> Pick(string request,string[] front,Func<string,string,string,CancellationToken,Task<string>>? ask,Func<Task<bool>> still,CancellationToken token,int limitMs=ModelMs,Skill[]? skills=null)
    {
        string app=App(front);
        SkillPicked Not(PickNo why,Skill? hint=null)=>new(hint,app,why);
        if(!Possible(request))return Not(PickNo.NotForThis);
        if(ask==null)return Not(PickNo.NoModel);
        var list=List(app,skills);
        if(list.Length==0)return Not(PickNo.NotForThis);
        token.ThrowIfCancellationRequested();
        Skill? picked=null;
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);
        end.CancelAfter(limitMs);
        // An engine that does not listen to the cancellation is left behind, and its answer is dropped.
        async Task<string> Ask(string instructions,string prompt,string grammar)
        {
            var work=ask(instructions,prompt,grammar,end.Token);
            _=work.ContinueWith(t=>_=t.Exception,CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);
            string answer=await work.WaitAsync(end.Token);
            end.Token.ThrowIfCancellationRequested();
            return answer;
        }
        try{
            if(Read(await Ask(Tasks(app,list),Tidy(request),Grammar(list.Length)),list.Length) is not {} n)return Not(PickNo.BadAnswer);
            if(n==0)return Not(PickNo.NothingFits);
            picked=list[n-1];
            // The words for a name or a cell would have to be guessed. The planner reads them itself.
            if(picked.Say.Any(s=>s.Contains('{')) || picked.Go.Contains('{'))return Not(PickNo.NeedsWords,picked);
            // The best of a list is not always good. Read alone, a title that only sounds alike gets a no.
            string sure=(await Ask(CheckInstructions,CheckPrompt(request,picked,app),CheckGrammar))?.Trim()??"";
            if(sure!="yes")return Not(sure=="no"?PickNo.Unsure:PickNo.BadAnswer,picked);
        }
        catch(LateRequestException){throw;}
        catch(OperationCanceledException) when(!token.IsCancellationRequested){return Not(PickNo.TooSlow,picked);}
        catch(Exception) when(!token.IsCancellationRequested){return Not(PickNo.Failed,picked);}
        finally{end.Cancel();}
        // The person said something else or stopped it: the whole turn ends here, and the late answer with it.
        token.ThrowIfCancellationRequested();
        // Another window came to the front while the model was reading, so its question would be about the wrong app.
        if(!await still())return Not(PickNo.Moved);
        token.ThrowIfCancellationRequested();
        return new(picked,app,PickNo.None);
    }

    /// <summary>What the planner gets: the picked skill first, then the ones that share words with the request.</summary>
    internal static Skill[] Hints(SkillPicked? picked,Skill[] likely)=>
        (picked?.Skill is {} s?likely.Prepend(s):likely).DistinctBy(x=>x.Id).Take(2).ToArray();
}
