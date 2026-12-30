using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Why live mode ended, in words for the person.</summary>
internal sealed record LiveEnd(string Text,bool Done);

/// <summary>
/// Watches, listens and acts in one window. The picture sets the pace. Sound and the list of controls arrive beside it.
/// Every click goes through the mouse work's button holder, and the person's own hand always wins.
/// </summary>
internal sealed class LiveLoop
{
    const int Pace=15;                    // About 60 looks a second at most.
    const long Longest=30*60_000;         // Then it asks again instead of going on forever.
    const long Idle=60_000;               // Nothing of the job seen for a minute: it is over.
    readonly ILiveEyes eyes;readonly ILiveEars ears;readonly LiveHearing? hearing;readonly IMouseWire mouse;readonly LivePlan plan;
    readonly Func<string,bool> risky;readonly Action<string>? note;readonly Func<bool>? hold;
    readonly LiveFrame frame=new();
    readonly object gate=new();readonly Queue<LiveWords> words=new();
    volatile Listed listed=new([],-1);volatile bool deaf;
    nint front;Point pointer;long started,useful;int presses;
    sealed record Listed(IReadOnlyList<LiveControl> Items,long At);

    /// <param name="risky">Whether a control's name means something that needs a question of its own. Such a control is never pressed here.</param>
    /// <param name="hold">True while GODVIEW checks whether the person just said stop. It keeps looking and listening then, but presses nothing.</param>
    internal LiveLoop(LivePlan plan,ILiveEyes eyes,ILiveEars ears,LiveHearing? hearing,IMouseWire mouse,Func<string,bool> risky,Action<string>? note=null,Func<bool>? hold=null){
        this.plan=plan;this.eyes=eyes;this.ears=ears;this.hearing=hearing;this.mouse=mouse;this.risky=risky;this.note=note;this.hold=hold;
    }
    internal int Presses=>presses;
    internal long Looks {get;private set;}
    long Now=>mouse.Now;

    internal async Task<LiveEnd> Run(CancellationToken token){
        foreach(string name in plan.Names())
            if(risky(name))return new($"“{name}” is something I ask about every time, so I can’t press it in live mode.",false);
        using var life=CancellationTokenSource.CreateLinkedTokenSource(token);
        front=mouse.Front();pointer=mouse.Where()??throw new InputTakeoverException("I couldn’t check for a takeover. I stopped.");
        started=useful=Now;
        var side=new List<Task>{Task.Run(()=>ReadControls(life.Token),CancellationToken.None)};
        if(hearing!=null)side.Add(Task.Run(()=>Listen(life.Token),CancellationToken.None));
        try{return await Task.Run(()=>Work(life.Token),CancellationToken.None);}
        catch(InputTakeoverException e){return new(e.Message,false);}
        catch(OperationCanceledException){return new("Stopped.",false);}
        finally{life.Cancel();try{await Task.WhenAll(side);}catch{}}
    }
    LiveEnd Work(CancellationToken token){
        if(plan.Start!=""){
            var first=Await(()=>Named(plan.Start),15000,token);
            if(first==null)return new($"I don’t see “{plan.Start}” in this window.",false);
            Click(first,token);
        }
        LiveSkill skill=plan.Do switch{"repeat"=>new RepeatSkill(this),"recall"=>new RecallSkill(this),_=>new FollowSkill(this)};
        while(true){
            long began=Now;
            Guard(token);
            if(!eyes.Look(frame))throw new InputTakeoverException("I can’t see the window any more, so I stopped.",StopReason.NotInFront);
            Looks++;
            while(true){
                LiveWords? next;lock(gate)next=words.Count>0?words.Dequeue():null;
                if(next==null)break;
                note?.Invoke($"heard{(next.Final?"":" so far")}: {next.Text}");
                skill.Heard(next);
            }
            skill.See(frame,token);
            if(Now-useful>Idle)return new(presses>1?"It looks finished, so I stopped.":"Nothing I was waiting for happened, so I stopped.",presses>1);
            if(Now-started>Longest)return new("I’ve been at it for half an hour, so I stopped. Ask again to go on.",false);
            int left=(int)(Pace-(Now-began));if(left>0)mouse.Wait(left);
        }
    }
    /// <summary>Everything that ends live mode at once. Called before every look and every press.</summary>
    void Guard(CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(mouse.Front()!=front)throw new InputTakeoverException("Another window came to the front, so I stopped.",StopReason.NotInFront);
        if(!MouseGesture.Near(mouse.Where(),pointer))throw new InputTakeoverException("You moved the mouse, so I stopped.",StopReason.YourInput);
        if(deaf)throw new InputTakeoverException("I can’t hear the window any more, so I stopped.");
        if(mouse.Others(null))throw new InputTakeoverException("You pressed a key or button, so I stopped.",StopReason.HeldKey);
    }
    void ReadControls(CancellationToken token){
        while(!token.IsCancellationRequested){
            long at=Now;
            try{listed=new(eyes.Controls(),at);}catch(Exception e) when(e is not OutOfMemoryException){note?.Invoke("controls: "+e.GetType().Name);}
            token.WaitHandle.WaitOne((int)Math.Clamp(Now-at,40,400)); // Never more than half of the time.
        }
    }
    void Listen(CancellationToken token){
        var block=new float[1600];
        while(!token.IsCancellationRequested){
            int n;long at;
            try{n=ears.Hear(block,out at);}catch(InvalidOperationException){deaf=true;return;}
            if(n==0){token.WaitHandle.WaitOne(10);continue;}
            foreach(var w in hearing!.Push(block[..n],at))Tell(w);
        }
    }
    /// <summary>Words that were heard. Also the way in for tests.</summary>
    internal void Tell(LiveWords said){lock(gate)words.Enqueue(said);}
    LiveControl? Await(Func<LiveControl?> what,int ms,CancellationToken token){
        for(long end=Now+ms;Now<end;mouse.Wait(30)){Guard(token);if(what() is {} found)return found;}
        return null;
    }
    /// <summary>The one control with this name. Null when there is none, or more than one that fits equally well.</summary>
    LiveControl? Named(string name){
        string want=SpokenOrder.Plain(name);
        var fits=listed.Items.Where(c=>c.Pressable && c.Name!="").Select(c=>(c,Name:SpokenOrder.Plain(c.Name))).ToList();
        foreach(var same in new Func<string,bool>[]{n=>n==want,n=>n.StartsWith(want+" ",StringComparison.Ordinal)}){
            var hit=fits.Where(f=>same(f.Name)).ToList();
            if(hit.Count==1)return hit[0].c;
            if(hit.Count>1)return null;
        }
        return null;
    }
    void Click(LiveControl control,CancellationToken token)=>Click(control.Place,control.Name,token);
    void Click(Rectangle place,string name,CancellationToken token){
        if(name!="" && risky(name))throw new InputTakeoverException($"“{name}” needs your answer first, so I stopped.",StopReason.Other);
        if(frame.Width==0)eyes.Look(frame);
        var at=new Point(frame.Origin.X+place.X+place.Width/2,frame.Origin.Y+place.Y+place.Height/2);
        while(true){
            Guard(token);
            if(hold?.Invoke()==true){mouse.Wait(Pace);continue;}
            try{MouseGesture.Click(mouse,at,1,false,Ready,token);break;}
            catch(HeldBackException){}
        }
        // The mouse goes back to where the person left it. Look where it really is, in case it could not.
        pointer=mouse.Where()??pointer;
        presses++;useful=Now;
        note?.Invoke($"clicked {(name==""?"a picture":name)} at {place.X+place.Width/2},{place.Y+place.Height/2}");
        // The last look, with the mouse already there.
        void Ready(){
            if(mouse.Front()!=front)throw new InputTakeoverException("Another window came to the front, so I stopped.",StopReason.NotInFront);
            if(!eyes.Look(frame))throw new InputTakeoverException("I can’t see the window any more, so I stopped.",StopReason.NotInFront);
            if(!eyes.Reaches(at))throw new InputTakeoverException("Something covers the place I wanted to click, so I stopped.",StopReason.Covered);
            if(hold?.Invoke()==true)throw new HeldBackException();
        }
    }
    sealed class HeldBackException():Exception("Held back.");

    abstract class LiveSkill(LiveLoop loop)
    {
        protected readonly LiveLoop Loop=loop;
        internal abstract void See(LiveFrame frame,CancellationToken token);
        internal virtual void Heard(LiveWords words){}
    }

    /// <summary>Presses one control whenever it is ready, until a voice gives me the order.</summary>
    sealed class RepeatSkill(LiveLoop loop):LiveSkill(loop)
    {
        const int Settle=180;  // A "don't" or "never mind" can still follow.
        long pressedAt=-1,orderAt=-1;bool ordered,wasOff;string about="";
        internal override void Heard(LiveWords words){
            bool order=SpokenOrder.IsFor(words.Text,Loop.plan.Order,Loop.plan.Me,Loop.plan.Press);
            if(order && orderAt<0 && about!="done "+words.Began){orderAt=Loop.Now;about=words.Began.ToString();}
            else if(!order && orderAt>=0 && about==words.Began.ToString())orderAt=-1;
        }
        internal override void See(LiveFrame frame,CancellationToken token){
            var now=Loop.listed;
            if(now.At<=pressedAt+20)return;
            var press=Loop.Named(Loop.plan.Press);
            if(press!=null)Loop.useful=Loop.Now;
            var then=Loop.plan.Then==""?null:Loop.Named(Loop.plan.Then);
            if(press==null || then is {Enabled:false})wasOff=true;
            if(orderAt>=0 && Loop.Now-orderAt>=Settle){
                Loop.note?.Invoke("that order is for me");
                ordered=true;wasOff=false;orderAt=-1;about="done "+about;
                if(then is {Enabled:true}){Loop.Click(then,token);pressedAt=Loop.Now;}
                return;
            }
            // After the order it waits until the whole thing starts again.
            if(ordered){if(wasOff && press is {Enabled:true} && then is not {Enabled:false}){ordered=false;}else return;}
            if(orderAt>=0 || press is not {Enabled:true})return;
            Loop.Click(press,token);pressedAt=Loop.Now;
        }
    }

    /// <summary>Remembers the pictures it saw and finds the one a voice meant.</summary>
    sealed class RecallSkill(LiveLoop loop):LiveSkill(loop)
    {
        readonly PictureMemory memory=new();LiveWords? wish;long wanted=-1,settled=-1,choseAt=-1,offered=-1;
        internal override void Heard(LiveWords words){
            if(words.Began<choseAt)return;
            // The first voice sets the starting picture. A correction counts from the same one.
            if(wish==null || wish.Text.Length<=words.Text.Length || words.Began-wish.At>200){
                if(wanted<0)wanted=words.Began;
                wish=wish!=null && words.Began!=wish.Began?words with{Text=wish.Text+" "+words.Text}:words;
            }
            settled=Loop.Now;
        }
        internal override void See(LiveFrame frame,CancellationToken token){
            if(memory.Look(new(frame)))Loop.note?.Invoke($"picture {memory.All.Count} from {memory.All[^1].From-Loop.started} ms");
            var now=Loop.listed;
            if(memory.All.Count<3 || now.At<=memory.All[^1].From+60 || now.At<=choseAt+100)return;
            var choices=Choices(now.Items);
            if(choices.Count<2){offered=-1;return;}
            Loop.useful=Loop.Now;
            // The list of controls can be ahead of the picture. Wait until both show the choices.
            if(offered<0)offered=Loop.Now;
            if(Loop.Now-offered<150 || memory.Changing)return;
            if(wish==null || Loop.Now-settled<(wish.Final?0:450))return;
            int grid=memory.All.Count-1,anchor=memory.At(wanted);
            if(anchor>=grid)anchor=grid-1;
            int offset=SpokenReference.Find(wish.Text)??0,target=anchor+offset;
            Loop.note?.Invoke($"“{wish.Text}” began {wanted-Loop.started} ms: picture {anchor+1}, {offset:+0;-0;0}");
            if(target<0 || target>=grid){Loop.note?.Invoke("that picture was never shown");Forget(grid);return;}
            var area=PictureMatch.Changing(memory.All.Take(grid).Select(s=>s.View).ToList());
            if(area.IsEmpty){Forget(grid);return;}
            int hit=PictureMatch.Find(memory.All[target].View,area,frame,choices.Select(c=>c.Place).ToList(),out var far);
            Loop.note?.Invoke($"area {area}, distances {string.Join(" ",far.Select(f=>f.ToString("0")))}");
            if(hit>=0)Loop.Click(choices[hit],token);
            Forget(grid);
        }
        void Forget(int grid){memory.Forget(grid+1);wish=null;wanted=-1;choseAt=Loop.Now;}
        /// <summary>Several pictures of one size that can be pressed.</summary>
        static List<LiveControl> Choices(IReadOnlyList<LiveControl> items){
            var big=items.Where(c=>c.Pressable && c.Enabled && c.Place.Width>=48 && c.Place.Height>=36 && c.Place.Height>c.Place.Width/4).ToList();
            return big.Select(c=>big.Where(o=>Math.Abs(o.Place.Width-c.Place.Width)<=c.Place.Width/10 && Math.Abs(o.Place.Height-c.Place.Height)<=c.Place.Height/10).ToList()).Where(g=>g.Count>1).MaxBy(g=>g.Count)??[];
        }
    }

    /// <summary>Keeps an eye on one thing among lookalikes.</summary>
    sealed class FollowSkill(LiveLoop loop):LiveSkill(loop)
    {
        readonly LookalikeTracker tracker=new(){Note=loop.note};
        HashSet<string> during=[];long chose=-1,lost=-1;int changes;
        internal override void See(LiveFrame frame,CancellationToken token){
            tracker.Look(new(frame));
            var now=Loop.listed;long at=Loop.Now;
            if(tracker.Moving){Loop.useful=at;during=[..now.Items.Select(i=>i.Name)];return;}
            if(now.At<=Math.Max(chose,tracker.MovedAt)+60 || chose>=tracker.MovedAt || tracker.Changes==changes)return;
            // The window may show the word all the time in its help. Only a text that wasn't there during the moves counts.
            bool cue=Loop.plan.Cue==""?at-tracker.MovedAt>1500:
                now.Items.Any(i=>!during.Contains(i.Name) && SpokenOrder.Plain(i.Name).Split(' ').Contains(SpokenOrder.Plain(Loop.plan.Cue)));
            if(!cue)return;
            if(tracker.Target is not {} spot){if(lost!=tracker.MovedAt){lost=tracker.MovedAt;Loop.note?.Invoke("I don’t know where it is, so I don’t choose");}return;}
            if(!tracker.InPlace)return;
            changes=tracker.Changes;int b=SmallView.Block;
            Loop.Click(new Rectangle(spot.X*b,spot.Y*b,spot.Width*b,spot.Height*b),"",token);chose=Loop.Now;
        }
    }
}
