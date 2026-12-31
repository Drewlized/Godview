using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>The names of what can be pressed in this window now. Null when it can't be read. It presses nothing.</summary>
    internal static (string Kind,string Name)[]? Pressable(IntPtr h,CancellationToken token)
    {
        try{
            Check(h);
            var kinds=new[]{ControlType.Button,ControlType.MenuItem,ControlType.TabItem,ControlType.CheckBox,ControlType.RadioButton}
                .Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray();
            var cache=new CacheRequest();cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ControlTypeProperty);
            using(cache.Activate()){
                var all=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                    new PropertyCondition(AutomationElement.IsEnabledProperty,true),new OrCondition(kinds))).Cast<AutomationElement>().ToArray();
                token.ThrowIfCancellationRequested();
                return [..all.Select(a=>(KindOf(a.Cached.ControlType),Clean(a.Cached.Name??"",300)))];
            }
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or ArgumentException or Win32Exception or COMException){return null;}
    }
    static readonly BoundedReader learnReader=new();
    /// <summary>May something be learned in this window? No clear answer is a no.</summary>
    internal static async Task<bool> LearnsHere(IntPtr h,WindowFact fact,CancellationToken token)
    {
        if(Learning.People(fact.Program,fact.App,Browser(h)?Name(h):"") || !await Task.Run(()=>JobAllowed(h),token) || await MayBePrivate(h,token))return false;
        return await learnReader.TryRead(stop=>ShowsPassword(h,stop)?"yes":"no",TimeSpan.FromMilliseconds(1000),token)=="no";
    }
    /// <summary>A name that sends, buys, deletes, signs in or can't be judged by its name.</summary>
    internal static bool LearnLasts(string kind,string name)=>LastingEffect(name) || UnclearCommand(kind,name) || Sensitive(name);
}

public partial class Popup
{
    readonly LearnedStore learnedWords=new(AppPaths.Data("learned.bin"),
        data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
    readonly List<string> learnSteps=[];  // What this turn pressed.
    LearnedAct? learnLast;                // The request before this one. In memory, for less than two minutes.
    LearnedAct? learnNow;                 // This request, until it is over.
    LearnedAct? learnFix;                 // The one that this request corrects.
    bool learnNamed;                      // The person said "I meant ...", or answered the question about it with just a name.
    (LearnedMeaning What,int Turn)? learnedNow; // For "forget that".
    static string LearnKey(Desktop.WindowFact f)=>f.Program=="applicationframehost"?f.Program+"|"+f.App:f.Program;
    LearnedAct? LearnBefore=>NewParts.LearnsFromMistakes && learnLast is {} l && Now-l.Time is >=0 and <=Learning.Lasts?l:null;

    // Only what follows directly counts, and only when something was pressed or nothing worked. The rest belongs to the conversation.
    partial void FixesPress(string words,ref bool fixes)
    {
        if(LearnBefore is not {} last || last.Turn!=ownTurns || WindowsQuestionOpen || PickOpen)return;
        fixes=LearnMine(Learning.Read(words).Kind,last) && Desktop.Target(previous)==last.Window;
    }
    static bool LearnMine(Learning.Said said,LearnedAct last)=>said switch{
        Learning.Said.Wrong or Learning.Said.Other=>last.Pressed!=null || last.From!=null,
        Learning.Said.Meant=>last.Pressed!=null || last.From!=null || !last.Worked,
        _=>false};

    /// <summary>Request: what to do instead of these words. Reply: a finished answer. Both null when the words are an ordinary request.</summary>
    async Task<(string? Request,string? Reply)> LearnTurn(string q,nint target,WindowsOpen asked,CancellationToken token)
    {
        learnSteps.Clear();learnFix=null;learnNamed=false;
        bool quiet=asked with{Click=false}==nothingOpen;
        if(quiet && LearnedAsked(q) is string told)return (null,told);
        if(!NewParts.LearnsFromMistakes || target==0)return default;
        var last=LearnBefore;learnLast=null;
        if(last!=null && (last.Turn!=ownTurns-1 || last.Window!=target))last=null;
        // With a question open a correction is its answer. Over another app's sound it may be somebody else's.
        if(!quiet || asked.Click)last=null;
        var (said,what)=Learning.Read(q);
        if(last!=null && said==Learning.Said.Undo){learnLast=last with{Wrong=true,Turn=ownTurns,Time=Now};return default;}
        if(await Task.Run(()=>Desktop.ReadWindow(target),token) is not {} fact)return default;
        string? request=null;
        if(last!=null && LearnMine(said,last)){
            // It was wrong with a learned meaning, so that meaning goes at once.
            if(last.From is {} bad)LearnSafely(()=>learnedWords.Drop(bad));
            string other="";
            if(said is Learning.Said.Wrong or Learning.Said.Other && last.Pressed is {} pressed && await LearnLook(target,token) is {} all &&
                Learning.OtherThan(pressed,last.Words,all) is {} next)other=next.Name;
            if(said==Learning.Said.Meant)request=Learning.Request(what,last);
            // "The other one" and only one other fits. What lasts is asked about by name instead.
            else if(said==Learning.Said.Other && other!="")request="click "+Desktop.PlainName(other);
            else{
                learnLast=last with{Wrong=true,Asked=true,Offer=other,From=null,Turn=ownTurns,Time=Now};
                return (null,(last.From!=null?"Okay, I won’t do that again. ":"Sorry. ")+(other!=""?$"Say “click {BestChoice.Short(other,44)}” if you wanted that, or say what you meant.":"What did you mean instead? Say its name, or “show numbers”."));
            }
            learnFix=last;learnNamed=true;
        }
        else if(last!=null && said==Learning.Said.Nothing && (last.Wrong || !last.Worked)){
            learnFix=last;
            if(last.Offer!="" && Regex.IsMatch(q,@"(?i)^\W*(?:yes|yeah|yep|that one|yes please)\W*$")){request="click "+Desktop.PlainName(last.Offer);learnNamed=true;}
            // The answer to "What did you mean instead?" can be just its name. "Scroll down" or "click fill" may be about something else.
            else if(last.Asked && !Learning.Orders(q) && await LearnLook(target,token) is {} here && here.Count(c=>Desktop.CalledExactly(q,c.Name))==1 && !Regex.IsMatch(q,@"(?i)^(?:yes|no|ok|okay|cancel|close)\W*$")){request="click "+Learning.Plain(q);learnNamed=true;}
        }
        LearnedMeaning? used=null;
        // With an online AI connected, words from this list could go out with the request. So it isn't used then.
        if(request==null && brain.Online==null && said==Learning.Said.Nothing && LearnedFor(LearnKey(fact),q) is {} known){
            if(known.Kind=="" ){used=known;request=known.Name;}
            // The rules can have become stricter since, so the name is judged again.
            else if(!Learning.Keepable(known.Kind,known.Name,Desktop.LearnLasts))LearnSafely(()=>learnedWords.Drop(known));
            else if(!Desktop.Browser(target) && await LearnLook(target,token) is {} shown){
                bool there=shown.Any(c=>c.Kind==known.Kind && c.Name.Trim()==known.Name);
                LearnSafely(()=>learnedWords.Seen(known,there));
                if(there){used=known;request="click "+Desktop.PlainName(known.Name);}
            }
        }
        if(used!=null){learnedNow=(used,ownTurns);learnFix=null;learnNamed=false;}
        learnNow=new(q,target,LearnKey(fact),fact.App,null,false,Now,ownTurns,used);
        return (request,null);
    }
    LearnedMeaning? LearnedFor(string program,string q){
        try{return learnedWords.Find(program,q);}
        catch(Exception e)when(StorageProblem(e)){return null;}
    }
    // A window that answers slowly is not waited for.
    static async Task<(string Kind,string Name)[]?> LearnLook(nint target,CancellationToken token){
        try{return await Task.Run(()=>Desktop.Pressable(target,token),token).WaitAsync(TimeSpan.FromMilliseconds(700),token);}
        catch(TimeoutException){return null;}
    }
    bool LearnSafely(Action change){
        try{change();return true;}
        catch(Exception e)when(StorageProblem(e)){Flow(0,"learned meanings could not be saved");return false;}
    }

    /// <summary>After the request: what it did, and what may be learned from it. The words for the end of the answer, or "".</summary>
    async Task<string> LearnFrom(string q,Conversation.Follow? follow,nint target,string answer,CancellationToken token)
    {
        if(learnNow is not {} now)return "";
        learnNow=null;
        var clicks=learnSteps.Select(d=>Regex.Match(d,@"^Click (?<kind>\w+) “(?<name>.+)” in ",RegexOptions.Singleline)).ToArray();
        (string,string)? pressed=clicks.Length==1 && clicks[0].Success?(clicks[0].Groups["kind"].Value,clicks[0].Groups["name"].Value):null;
        bool chose=answer.StartsWith("Chose “",StringComparison.Ordinal);
        bool worked=!Failed(answer) && !answer.EndsWith('?') && !answer.StartsWith("Stopped",StringComparison.Ordinal) && Regex.IsMatch(answer,@"^(?!I (?:couldn|can|don|see more|didn|clicked once but))");
        // Without a press it only counts when it is known what was done.
        bool own=worked && learnSteps.Count==0 && (chose?Regex.Match(answer,"^Chose “(.+?)”") is {Success:true} m && !Desktop.LearnLasts("MenuItem",m.Groups[1].Value):
            follow==null && LearnStep(q,target,answer) is {Length:>0} steps && steps.All(s=>s.Done && s.Kind is "open" or "site" or "maximize" or "minimize" or "restore" or "show" or "move" or "scroll" or "zoom" or "tab" or "newtab" or "volume" or "mute" or "brightness"));
        bool pressedWell=pressed!=null && Regex.IsMatch(answer,@"^(?:Clicked|Pressed|Opened) ");
        now=now with{Pressed=pressed,Worked=pressedWell || own || worked && learnSteps.Count==0};
        learnLast=now with{Time=Now};
        if(learnFix is not {} before)return "";
        learnFix=null;
        // The request as it ran, also when it was only "I meant the export button".
        var done=now with{Words=q,Worked=pressedWell || own};
        if(!NewParts.LearnsFromMistakes || Learning.From(before,done,learnNamed,Desktop.Browser(target),own,Desktop.LearnLasts,(a,b)=>EntryWords.Shares(Learning.Bare(a),Learning.Bare(b))) is not {} lesson)return "";
        if(!await LearnMay(target,token))return "";
        if(!LearnSafely(()=>learnedWords.Learn(lesson)))return "";
        learnedNow=(lesson,ownTurns);learnLast=learnLast with{From=lesson};
        return $" I’ll remember that “{lesson.Words}” means this in {lesson.App}.";
    }
    static async Task<bool> LearnMay(nint target,CancellationToken token){
        try{return await Task.Run(()=>Desktop.ReadWindow(target),token) is {} fact && await Desktop.LearnsHere(target,fact,token).WaitAsync(TimeSpan.FromMilliseconds(2500),token);}
        catch(Exception e)when(!token.IsCancellationRequested && e is TimeoutException or InvalidOperationException or Win32Exception or COMException or ElementNotAvailableException or ArgumentException){return false;}
    }
    Conversation.Step[]? LearnStep(string q,nint target,string answer)=>ReadStep(q,null,target,answer,nothingOpen,Now);
    // The request ended without an answer of its own. A stop by the person says nothing about its meaning.
    void LearnMissed(bool stopped)
    {
        if(learnNow is {} now && !stopped && learnSteps.Count==0)learnLast=now with{Worked=false,Time=Now};
        learnNow=null;learnFix=null;
    }

    // "What have you learned?", "forget that" and "forget everything you learned". They work with the switch off too, while something is kept.
    string? LearnedAsked(string q)
    {
        var order=Learning.Ask(q);
        if(order==Learning.Order.None)return null;
        try{
            if(order==Learning.Order.ForgetLast){
                // Right after it was learned or used. Later "forget that" belongs to the memory.
                if(learnedNow is not {} last || ownTurns-last.Turn!=1)return null;
                learnedNow=null;learnLast=null;
                return learnedWords.Drop(last.What)?"I forgot that “"+last.What.Words+"” means this.":null;
            }
            var all=learnedWords.All();
            if(order==Learning.Order.List){
                // Phrases the person taught in words, "when I say X I mean Y", are listed by the older part.
                if(all.Length==0 && Lessons.Mine.Teach("show my vocabulary")!="No saved phrases.")return null;
                if(all.Length==0)return NewParts.LearnsFromMistakes?"Nothing yet. When I get something wrong, say “no, I meant …” and I’ll remember it.":null;
                string text=string.Join("\n",all.Reverse().Take(8).Select(Learning.Tell))+(all.Length>8?$"\nAnd {all.Length-8} more.":"")+"\nSay “forget everything you learned” to clear it.";
                return text; // Only names of buttons and programs, so it needs no click.
            }
            if(all.Length==0)return "There is nothing to forget.";
            AskMemory("Forget everything I learned?",(all.Length==1?"1 correction":all.Length+" corrections")+" will be deleted.","Forget all",()=>{learnedWords.Clear();learnedNow=null;learnLast=null;return "I forgot everything I learned from your corrections.";});
            return "Click Forget all to delete "+(all.Length==1?"it.":"all "+all.Length+".");
        }catch(Exception e)when(StorageProblem(e)){return "I couldn’t change what I learned. Nothing was deleted.";}
    }
}
