using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// While the person still speaks, the model on this PC already reads what the request will need: the controls of the window in front and
// its newest picture. When the first careful reading of the sentence is there, it also gets the questions that the request is about to ask.
// This only prepares. It has no way to press, open or type anything, and its answers go nowhere but into AheadAnswers, where only a
// request with the very same question finds them. Only the order is here. What it reads and asks is in ThinkAheadTurn.
// Off unless ORBIT_THINK_AHEAD=1.
internal sealed class ThinkAhead(ThinkAhead.IHands hands)
{
    internal static readonly bool On=Environment.GetEnvironmentVariable("ORBIT_THINK_AHEAD")=="1";
    /// <summary>One stage never takes longer. A sentence has long ended by then, or the PC is busy.</summary>
    internal const int StageMs=8000,PictureWords=3;
    internal enum Room{
        /// <summary>A game, or nobody knows: the graphics card is left alone.</summary>
        None,
        /// <summary>A film or a call: only the short questions at the pause, which the request asks anyway.</summary>
        Questions,
        All}
    internal sealed record Question(string Rules,string Prompt,string Grammar="",int Tokens=0);
    internal interface IHands
    {
        /// <summary>The microphone listens, nobody said "stop" or "look away", no request runs, no battery and no game.</summary>
        bool Wanted();
        Room Card();
        /// <summary>The window that a request would look at now. Null when it is private, shows a password box, gives no clear answer or can't be read.</summary>
        Task<IScene?> Look(CancellationToken token);
        /// <summary>The answer, or null when the model isn't there, or a request already asks it itself.</summary>
        Task<string?> Ask(Question question,string? picture,string goal,CancellationToken token);
        Task<bool> Read(string rules,string? picture,CancellationToken token);
        /// <summary>The form for everyday kinds, when these words can be one.</summary>
        Question? Form(string words);
        bool FormFits(string answer,string words);
    }
    internal interface IScene
    {
        /// <summary>Still the same window with the same title, and looked at a moment ago.</summary>
        bool Fresh{get;}
        /// <summary>Still the same window with the same title.</summary>
        bool Same{get;}
        /// <summary>A control has this name, so no model is needed.</summary>
        bool Settled(string words);
        /// <summary>The first part of the list that the search for the right control begins with.</summary>
        string? FirstList(string words);
        bool CanPick(string words);
        Task<bool> Pick(string words,Func<Question,CancellationToken,Task<string?>> ask,CancellationToken token);
        Question? Names(string words);
        /// <summary>The next step as the planner is asked for it.</summary>
        Question? Plan(string words);
        /// <summary>Null when the window became private meanwhile, or can't be copied.</summary>
        Task<string?> Picture(CancellationToken token);
    }

    readonly object gate=new();
    int turn=-1;
    string latest="",whole="";
    bool listRead,pictureRead;
    IScene? scene;
    CancellationTokenSource? stage;
    Task work=Task.CompletedTask;
    /// <summary>The last stage. For tests.</summary>
    internal Task Work{get{lock(gate)return work;}}

    /// <param name="id">The number of the sentence.</param>
    /// <param name="careful">The careful reading at a pause. Before that, only the window is read.</param>
    internal void Hear(int id,string words,bool careful)
    {
        words=words.Trim();
        if(words.Length==0)return;
        lock(gate){
            if(id!=turn){End();turn=id;}
            if(careful){
                if(words==whole)return;
                whole=words;Begin(token=>Ask(words,token));
                return;
            }
            if(words==latest)return;
            latest=words;
            // The person speaks on, so the sentence wasn't whole. What was read stays, what was asked for it ends.
            if(whole!=""){whole="";stage?.Cancel();}
            if(work.IsCompleted && !(listRead && pictureRead))Begin(Read);
        }
    }
    /// <summary>The sentence has ended. Other words than those at the pause, or none that count: what is prepared for them ends.</summary>
    internal void Ended(string words){lock(gate)if(whole!=words.Trim())End();}
    /// <summary>"Stop", "look away", the microphone goes off or the request is done. Nothing goes on after this, and nothing is kept.</summary>
    internal void Drop(){lock(gate){End();turn=-1;}}
    void End(){stage?.Cancel();stage=null;scene=null;latest=whole="";listRead=pictureRead=false;}

    void Begin(Func<CancellationToken,Task> what)
    {
        stage?.Cancel();
        var mine=stage=new CancellationTokenSource(StageMs);var before=work;
        work=Task.Run(async()=>{
            await before.ConfigureAwait(false);
            try{if(!mine.IsCancellationRequested)await what(mine.Token).ConfigureAwait(false);}
            // Preparing never disturbs a request. Without it the request works as always.
            catch(Exception e)when(e is not OutOfMemoryException){if(!mine.IsCancellationRequested)Debug.WriteLine("Think ahead: "+e.GetType().Name);}
        });
    }
    bool Go(CancellationToken token)=>!token.IsCancellationRequested && hands.Wanted();
    async Task<IScene?> Here(CancellationToken token)
    {
        IScene? known;lock(gate)known=scene;
        if(known is {Fresh:true})return known;
        var seen=await hands.Look(token).ConfigureAwait(false);
        lock(gate){
            if(token.IsCancellationRequested)return null;
            scene=seen;listRead=pictureRead=false;
        }
        return seen;
    }
    async Task Read(CancellationToken token)
    {
        while(Go(token)){
            string words;lock(gate)words=latest;
            if(hands.Card()!=Room.All || await Here(token).ConfigureAwait(false) is not {} here || !Go(token))return;
            if(!listRead && here.FirstList(words) is {} list){
                bool done=await hands.Read(list,null,token).ConfigureAwait(false);
                lock(gate){if(token.IsCancellationRequested)return;listRead=true;}
                if(!done)return;
            }
            if(!pictureRead && words.Split(' ').Length>=PictureWords && !here.Settled(words) && here.Plan(words) is {} plan){
                if(!Go(token) || hands.Card()!=Room.All)return;
                if(await here.Picture(token).ConfigureAwait(false) is not {} picture){lock(gate)if(scene==here)scene=null;return;} // Perhaps private by now, so the next stage looks anew.
                if(!Go(token))return;
                await hands.Read(plan.Rules,picture,token).ConfigureAwait(false);
                lock(gate){if(token.IsCancellationRequested)return;pictureRead=true;}
            }
            lock(gate)if(latest==words || listRead && pictureRead)return;
        }
    }
    async Task Ask(string words,CancellationToken token)
    {
        if(!Go(token) || hands.Card()==Room.None)return;
        if(hands.Form(words) is {} form && (await hands.Ask(form,null,"",token).ConfigureAwait(false) is not {} filled || hands.FormFits(filled,words)))return;
        if(!Go(token) || await Here(token).ConfigureAwait(false) is not {} here || !Go(token) || here.Settled(words))return;
        if(here.CanPick(words)){
            bool behind=false;
            bool found=await here.Pick(words,async(question,stop)=>{
                string? answer=Go(stop) && here.Same?await hands.Ask(question,null,"",stop).ConfigureAwait(false):null;
                if(answer==null)behind=true;
                return answer;
            },token).ConfigureAwait(false);
            // Behind: the request asks by itself now, or the model isn't there. Going on would only be in its way.
            if(found || behind || !Go(token))return;
        }
        if(here.Names(words) is {} names){await hands.Ask(names,null,"",token).ConfigureAwait(false);return;}
        if(here.Plan(words) is not {} plan || hands.Card()!=Room.All || await here.Picture(token).ConfigureAwait(false) is not {} picture || !Go(token))return;
        await hands.Ask(plan,picture,words,token).ConfigureAwait(false);
    }

    /// <summary>What Windows says about the graphics card. Others: the busiest part of it with other programs, 0 to 1. Null: not known.</summary>
    internal static Room RoomFor(double? others,bool video)=>others is not {} busy || busy>=.35?Room.None:video?Room.Questions:Room.All;
}
