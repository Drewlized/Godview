using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace DrewOrbit;

// What ThinkAhead reads and asks while the person speaks. Every question here is built by the same code that the request uses, because
// only the very same question counts. Off unless ORBIT_THINK_AHEAD=1.
public partial class Popup
{
    ThinkAhead? ahead;
    (long Asked,long Used,long Saved) thought;
    // The words as the job gets them.
    static string ThoughtOf(string words)=>Conversation.Urged(AssistantAddress.Body(AppKnowledge.SpeechName(words).Trim()));

    // A TV or a video must not keep the model busy all day. With Godview's name in it, a sentence is for Godview.
    partial void ThinkLive(string words,float[] samples,CancellationToken token)
    {
        if(ThinkAhead.On && (AssistantAddress.SaysName(words) || !OtherSound.Within(1500) && !FarVoice(samples))){ThinkAlong(words,false,token);near=phrase;}
    }
    partial void ThinkAtPause(string words,CancellationToken token){if(ThinkAhead.On && near==phrase)ThinkAlong(words,true,token);}
    partial void ThoughtEnded(string words){if(ThinkAhead.On)ahead?.Ended(ThoughtOf(words));}
    partial void StopsThinking(string words){if(ThinkAhead.On && StopWords(words))DropThinking();}
    int near=-1; // The sentence that was near enough to be meant for Godview.
    void ThinkAlong(string words,bool careful,CancellationToken token)
    {
        if(token.IsCancellationRequested || !Live || check || fieldMode || standby || session!=null || mode!=1 || attach!=0 || AnswerExpected || pendingChoice!=null ||
           numberBoard!=null || JobListening || Dictating || LiveModeOn || SpeakerFilter.Enabled || SkipForecast || voice.Language!="en" || Navigate.IsChecked!=true ||
           !brain.Ready || earlyDone!="" || IsEcho(words) || StopWords(words))return;
        string goal=ThoughtOf(words);
        bool quick=false;IsQuickQuestion(goal,ref quick);
        // Talk, questions and whatever is done without the model needs no preparing.
        if(quick || !ThoughtGoal.May(goal) || KnownAction(goal) || LivePlanner.PrepareLaunch(goal) || early!=null || Desktop.Destination(goal)!=null ||
           Desktop.ToolbarIntent(goal)!=null || Desktop.PageIntent(goal)!=null || Desktop.VisualCardRequest(goal) || Desktop.ContinueOnTab(goal)!=null){
            ahead?.Drop();return; // What was read for the first words of it is not needed either.
        }
        ahead??=new(new Hands(this));
        thinkingToken=token;thinkingWindow=Desktop.Target(previous);
        if(thinkingPhrase!=phrase){thinkingPhrase=phrase;TellThinking();brain.Early.Fresh();}
        ahead.Hear(phrase,goal,careful);
    }
    CancellationToken thinkingToken;
    nint thinkingWindow;
    int thinkingPhrase=-1;
    /// <summary>At once, whatever it was doing. The model stops too.</summary>
    partial void DropThinking()
    {
        if(ahead==null)return;
        ahead.Drop();brain.Early.Forget();TellThinking();
    }
    // Numbers only: how many questions were asked ahead, how many of them a request used, and the model's time it didn't wait for.
    void TellThinking()
    {
        var now=(brain.Early.Asked,brain.Early.Used,brain.Early.SavedMs);
        if(now.Asked>thought.Asked)Flow(phrase,$"early thinking asked {now.Asked-thought.Asked} used {now.Used-thought.Used} saved {now.SavedMs-thought.Saved} ms");
        thought=now;
    }

    sealed class Hands(Popup app):ThinkAhead.IHands
    {
        readonly object cardLock=new();
        CardUse? card;long looked=long.MinValue/2;
        // Asked on another thread. These are plain values, and an old one only counts until the next look.
        public bool Wanted()=>app.Live && !app.standby && app.mode!=4 && !app.thinkingToken.IsCancellationRequested && app.jobWatch?.State!="Not looking" &&
            app.brain.Profile!="Gaming" && !app.OnBattery && !Desktop.HandsOff;
        public ThinkAhead.Room Card()
        {
            lock(cardLock){
                card??=new();
                // Windows counts from one look to the next. After a rest that would be the average of the whole time in between.
                if(Environment.TickCount64-looked>1500){card.Look();System.Threading.Thread.Sleep(120);}
                looked=Environment.TickCount64;
                return ThinkAhead.RoomFor(card.Look()?.Others,card.Video);
            }
        }
        public async Task<ThinkAhead.IScene?> Look(CancellationToken token)=>await Desktop.LookAhead(app.thinkingWindow,token).ConfigureAwait(false);
        public Task<string?> Ask(ThinkAhead.Question q,string? picture,string goal,CancellationToken token)=>
            app.brain.AskAhead(q.Rules,q.Prompt,picture,goal,q.Tokens==0?null:new(q.Tokens,q.Grammar),token);
        public Task<bool> Read(string rules,string? picture,CancellationToken token)=>
            app.brain.ReadAhead(rules,picture,picture==null?EngineSlots.Screen:EngineSlots.Planner,token);
        public ThinkAhead.Question? Form(string words)=>MeantForm.Might(words)?new(MeantForm.Rules,words,MeantForm.Grammar,60):null;
        public bool FormFits(string answer,string words)=>MeantForm.Read(answer,words,DateTime.Now)!=null;
    }
}

/// <summary>Which words are worth preparing for: one plain request about the window in front.</summary>
internal static class ThoughtGoal
{
    internal static bool May(string goal)=>goal.Contains(' ') && goal.Length<=300 && !Intent.IsDiscussion(goal) && !AssistantAddress.Discussion(goal) &&
        Asked.Of(goal) is Asked.Kind.Order or Asked.Kind.Open && !PrivateText.Mentions(goal) &&
        !Operator.Sequence(goal) && !WholeJob.Several(goal) && !Desktop.AtPointer(goal) && MouseWords.Read(Actions.CommandText(goal))==null &&
        !Regex.IsMatch(Actions.CommandText(goal),@"(?i)^(?:type|write|scroll|say|tell|play|pause)\b");
}

public static partial class Desktop
{
    static readonly BoundedReader aheadFields=new(),aheadRead=new();
    internal static bool HandsOff=>LeaveAlone();
    /// <summary>Not private and without a password box, by a clear answer. Anything else counts as private.</summary>
    static async Task<bool> OpenToAll(nint h,CancellationToken token)=>Viewable(h) && !await MayBePrivate(h,token).ConfigureAwait(false) &&
        await aheadFields.TryRead(stop=>ShowsPassword(h,stop)?"yes":"no",TimeSpan.FromMilliseconds(900),token).ConfigureAwait(false)=="no";

    /// <summary>The controls of the window, read beside the requests. Null when it may be private or gives no answer.</summary>
    internal static async Task<ThinkAhead.IScene?> LookAhead(nint h,CancellationToken token)
    {
        if(h==0 || LeaveAlone() || !await OpenToAll(h,token).ConfigureAwait(false))return null;
        var scene=await aheadRead.TryRead(stop=>{
            string title=Name(h);
            InspectCore(h,false,"",out var seen,out var told,stop,true);
            return seen.View is View{Secret:false} view && told!=null?new AheadScene(h,title,seen,view,told):null!;
        },TimeSpan.FromSeconds(3),token).ConfigureAwait(false);
        // Another page can have come between the check and the read.
        return scene is {Fresh:true} && await OpenToAll(h,token).ConfigureAwait(false) && scene.Fresh?scene:null;
    }

    sealed class AheadScene(nint h,string title,SeenControls seen,View view,Func<string,string> told):ThinkAhead.IScene
    {
        const int OldMs=2500;
        readonly long at=Environment.TickCount64;
        (string Words,PickControl.Thing[] Things)? listed;
        public bool Fresh=>Environment.TickCount64-at<OldMs && Same;
        public bool Same=>GetForegroundWindow()==h && Name(h)==title;
        PickControl.Thing[] Things(string words)
        {
            if(listed is {} known && known.Words==words)return known.Things;
            var things=Pressable(view,words);listed=(words,things);
            return things;
        }
        public bool Settled(string words)=>TabStep(words) || Things(words).Any(t=>NameFits(words,t.Name)==9) || SaidControl.Find(words,Things(""),out _)!=null || Operator.NamedStep(words,seen.Items)!=null;
        bool TabStep(string words)=>Operator.TabStep(words,seen.Items,0)!=null;
        public string? FirstList(string words)=>
            !MeantForm.Might(words) && Things(words) is {Length:>0} things?PickControl.List(title,things.Where(t=>t.Name.Trim().Length>0).Take(PickControl.Part).ToArray()):null;
        public bool CanPick(string words)=>PickControl.Possible(words);
        public async Task<bool> Pick(string words,Func<ThinkAhead.Question,CancellationToken,Task<string?>> ask,CancellationToken token)=>
            await PickControl.Pick(words,title,"",Things(words),async(rules,question,grammar,tokens,stop)=>
                await ask(new(rules,question,grammar,tokens),stop).ConfigureAwait(false)??throw new InvalidOperationException("Not asked."),token).ConfigureAwait(false)!=null;
        public ThinkAhead.Question? Names(string words)=>DirectLabel(words)!="" && SmallIcon.Placed(words)==null && SmallIcon.Named(words) is {Length:>0} named &&
            SmallIcon.NamesQuestion(SmallIcon.Listed(seen,named),named) is {} asked?new(SmallIcon.PickRules,asked,SmallIcon.PickGrammar,6):null;
        public ThinkAhead.Question? Plan(string words)
        {
            // An icon by its name goes other ways first, and the words of a picture can't be known yet.
            if(DirectLabel(words)!="" || SkillBook.Everything)return null;
            string tree=told(words);
            if(Operator.NeedsWords(tree))return null;
            tree=WindowButtons.LeftOut(tree,seen.Items,words);
            return new(Operator.PlanRules(words,tree).Told,Operator.PlanQuestion(words,Apps.Catalog(words),tree,[]));
        }
        public async Task<string?> Picture(CancellationToken token)
        {
            if(!Same || LeaveAlone() || !await OpenToAll(h,token).ConfigureAwait(false) || !Same)return null;
            string picture=await Task.Run(()=>Operator.Capture(h),token).ConfigureAwait(false);
            // The page can have changed meanwhile. Then this picture goes nowhere.
            return Same && await OpenToAll(h,token).ConfigureAwait(false) && Same?picture:null;
        }
    }
}
