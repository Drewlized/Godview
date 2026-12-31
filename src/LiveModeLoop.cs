using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Why live mode ended, in words for the person.</summary>
internal sealed record LiveEnd(string Text,bool Done,InputTakeoverException? Takeover=null);

/// <summary>
/// Watches, listens and acts in one window. The picture sets the pace. Sound and the list of controls arrive beside it.
/// Every click goes through the mouse work's button holder, and the person's own hand always wins.
/// </summary>
internal sealed partial class LiveLoop
{
    const int Pace=15;                    // About 60 looks a second at most.
    const long Longest=30*60_000;         // Then it asks again instead of going on forever.
    const long Idle=60_000;               // Nothing of the job seen for a minute: it is over.
    readonly ILiveEyes eyes;readonly ILiveEars ears;readonly LiveHearing? hearing;readonly IMouseWire mouse;readonly LivePlan plan;
    readonly Func<string,bool> risky;readonly Action<string>? note;readonly Func<bool>? hold;readonly Func<uint>? lastInput;
    readonly LiveFrame frame=new();
    readonly object gate=new();readonly Queue<LiveWords> words=new();
    volatile Listed listed=new([],-1);volatile bool deaf;
    nint front;Point pointer;long started,useful,actedAt;uint inputAt;int presses,unanswered;
    sealed record Listed(IReadOnlyList<LiveControl> Items,long At);

    /// <param name="risky">Whether a control's name means something that needs a question of its own. Such a control is never pressed here.</param>
    /// <param name="hold">True while GODVIEW checks whether the person just said stop. It keeps looking and listening then, but presses nothing.</param>
    /// <param name="lastInput">When Windows last got any input. It also notices the scroll wheel and a key that was only tapped.</param>
    internal LiveLoop(LivePlan plan,ILiveEyes eyes,ILiveEars ears,LiveHearing? hearing,IMouseWire mouse,Func<string,bool> risky,Action<string>? note=null,Func<bool>? hold=null,ILiveKeys? keys=null,Func<uint>? lastInput=null){
        this.plan=plan;this.eyes=eyes;this.ears=ears;this.hearing=hearing;this.mouse=mouse;this.risky=risky;this.note=note;this.hold=hold;this.keys=keys;this.lastInput=lastInput;
    }
    internal int Presses=>presses;
    /// <summary>The same question for a name that the person never said, such as one that only the window shows. "Yes" and "Continue" ask then.</summary>
    internal Func<string,bool> Lasting {get=>lasting??risky;init=>lasting=value;}
    readonly Func<string,bool>? lasting;
    volatile string lastSaid="";long lastSaidAt=long.MinValue/2;
    /// <summary>Whether the window said this whole sentence in the last seconds. Only for sentences of three words and more.</summary>
    internal bool JustSaid(string words)=>SpokenOrder.Plain(words) is var said && said.Split(' ').Length>=3 && Now-Volatile.Read(ref lastSaidAt)<3000 && lastSaid.Contains(said,StringComparison.Ordinal);
    internal long Looks {get;private set;}
    long Now=>mouse.Now;

    internal async Task<LiveEnd> Run(CancellationToken token){
        foreach(string name in plan.Names())
            if(risky(name))return new($"“{name}” is something I ask about every time, so I can’t press it in live mode.",false);
        using var life=CancellationTokenSource.CreateLinkedTokenSource(token);
        front=mouse.Front();pointer=mouse.Where()??throw new InputTakeoverException("I couldn’t check for a takeover. I stopped.");
        started=useful=actedAt=Now;inputAt=lastInput?.Invoke()??0;
        // Something that only keeps moving presses no control, so it needs no list of them.
        var side=new List<Task>{plan.Glide!=null || plan.React!=null?Task.CompletedTask:Task.Run(()=>ReadControls(life.Token),CancellationToken.None)};
        if(hearing!=null)side.Add(Task.Run(()=>Listen(life.Token),CancellationToken.None));
        if(plan.Keys)_=Task.Run(()=>WatchCursor(life.Token),CancellationToken.None);
        if(plan.React is {} react)foreach(var beside in Beside(react,life.Token))_=beside;
        try{return await Task.Run(()=>Work(life.Token),CancellationToken.None);}
        catch(InputTakeoverException e){return new(e.Message,false,e);}
        catch(OperationCanceledException){return new("Stopped.",false);}
        finally{
            life.Cancel();
            // A window that hangs can keep the list of controls waiting for long. Nothing is pressed any more, so don't wait for that.
            await Task.WhenAny(side[0],Task.Delay(1000));
            if(side.Count>1)try{await side[1];}catch{}
        }
    }
    LiveEnd Work(CancellationToken token){
        if(plan is {Do:"beat",Keys:true} && keys==null)return new("I can’t press keys here.",false);
        if(plan.Start!=""){
            bool begun=false;
            for(long end=Now+15000;!begun && Now<end;mouse.Wait(30)){
                Guard(token);
                if(!eyes.Look(frame))throw new InputTakeoverException("I can’t see the window any more, so I stopped.",StopReason.NotInFront);
                if(Named(plan.Start) is {} first)begun=Click(first,token);
            }
            if(!begun)return new($"I don’t see “{plan.Start}” in this window.",false);
        }
        LiveSkill skill=plan.React is {} react?react.Kind switch{ReactKind.Key=>new RunnerSkill(this,react),ReactKind.Color=>new ColorSkill(this,react),ReactKind.Find=>new FindSkill(this,react),_=>new AppearSkill(this,react)}:
            plan.Glide is {} glide?new GlideSkill(this,glide):plan.Do switch{"repeat"=>new RepeatSkill(this),"recall"=>new RecallSkill(this),"match"=>new MatchSkill(this),"beat"=>new BeatSkill(this),_=>new FollowSkill(this)};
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
            if(over==null)skill.See(frame,token);
            if(over!=null)return over;
            if(Now-useful>Idle)return new(presses>1?"It looks finished, so I stopped.":"Nothing I was waiting for happened, so I stopped.",presses>1);
            if(Now-started>Longest)return new("I’ve been at it for half an hour, so I stopped. Ask again to go on.",false);
            int left=(int)(skill.Pause-(Now-began));if(left>0)mouse.Wait(left);
        }
    }
    /// <summary>Everything that ends live mode at once. Called before every look and every press.</summary>
    void Guard(CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(mouse.Front()!=front)throw new InputTakeoverException("Another window came to the front, so I stopped.",StopReason.NotInFront);
        if(!MouseGesture.Near(mouse.Where(),pointer))throw new InputTakeoverException("You moved the mouse, so I stopped.",StopReason.YourInput);
        if(deaf)throw new InputTakeoverException("I can’t hear the window any more, so I stopped.");
        if(mouse.Others(null))throw new InputTakeoverException("You pressed a key or button, so I stopped.",StopReason.HeldKey);
        if(lastInput==null || lastInput() is var input && input==inputAt)return;
        // A mouse on a table trembles a little. Input that leaves it exactly in place is the wheel or a tapped key.
        // Its time tells whether it was GODVIEW's own click. Windows' clock moves in steps of 16 ms.
        if((int)(input-(uint)actedAt)>16 && mouse.Where()==pointer)throw new InputTakeoverException("You used the scroll wheel or a key, so I stopped.",StopReason.UnknownInput);
        inputAt=input;pointer=mouse.Where()??pointer;
    }
    /// <summary>What GODVIEW just sent itself isn't the person.</summary>
    void Acted(){actedAt=Now;inputAt=lastInput?.Invoke()??0;}
    void ReadControls(CancellationToken token){
        while(!token.IsCancellationRequested){
            long at=Now;
            try{if(eyes.Controls() is {} read)listed=new(read,at);}catch(Exception e) when(e is not OutOfMemoryException){note?.Invoke("controls: "+e.GetType().Name);}
            token.WaitHandle.WaitOne((int)Math.Clamp(Now-at,40,400)); // Never more than half of the time.
        }
    }
    sealed record Cursor(bool? Writes,long At);
    volatile Cursor cursor=new(null,long.MinValue/2);
    /// <summary>Where letters would go, asked again and again beside the loop, so that it costs a key no time.</summary>
    void WatchCursor(CancellationToken token){
        while(!token.IsCancellationRequested){
            // As of the moment of the question, not of the answer.
            long at=Now;bool? writes=null;
            try{writes=eyes.Writing();}catch(Exception e) when(e is not OutOfMemoryException){note?.Invoke("cursor: "+e.GetType().Name);}
            cursor=new(writes,at);token.WaitHandle.WaitOne(25);
        }
    }
    void Listen(CancellationToken token){
        var block=new float[1600];
        while(!token.IsCancellationRequested){
            int n;long at;
            // Without hearing it could miss the order to stop, so any failure ends it.
            try{
                n=ears.Hear(block,out at);
                if(n==0){token.WaitHandle.WaitOne(10);continue;}
                foreach(var w in hearing!.Push(block[..n],at)){lastSaid=SpokenOrder.Plain(w.Text);Volatile.Write(ref lastSaidAt,Now);Tell(w);}
            }catch(Exception e) when(e is not OutOfMemoryException){note?.Invoke("hearing: "+e.GetType().Name);deaf=true;return;}
        }
    }
    /// <summary>Words that were heard. Also the way in for tests.</summary>
    internal void Tell(LiveWords said){lock(gate)words.Enqueue(said);}
    // A button may also show its key, such as "Next (N)". Any other word more makes it another button.
    static readonly Regex Shortcut=new(@"^(?:enter|return|space|spacebar|esc|tab|f\d+|\d|\p{L})$");
    /// <summary>The one control with this name. Null when there is none, or more than one that fits equally well.</summary>
    LiveControl? Named(string name){
        string want=SpokenOrder.Plain(name);
        var fits=listed.Items.Where(c=>c.Pressable && c.Name!="").Select(c=>(c,Name:SpokenOrder.Plain(c.Name))).ToList();
        foreach(var same in new Func<string,bool>[]{n=>n==want,n=>n.StartsWith(want+" ",StringComparison.Ordinal) && Shortcut.IsMatch(n[(want.Length+1)..])}){
            var hit=fits.Where(f=>same(f.Name)).ToList();
            if(hit.Count==1)return hit[0].c;
            if(hit.Count>1)return null;
        }
        return null;
    }
    bool Click(LiveControl control,CancellationToken token)=>Click(control.Place,control.Name,token);
    // What the person said themselves. All other names come from the window.
    bool Asks(string name)=>plan.Names().Any(n=>SpokenOrder.Plain(n)==SpokenOrder.Plain(name))?risky(name):Lasting(name);
    /// <summary>Clicks if the place still shows what was meant. False when nothing was pressed. Then the job looks again and decides anew.</summary>
    /// <param name="sign">Whether the name is only the sign on a key. That may be plain text, and it is no name of a button.</param>
    bool Click(Rectangle place,string name,CancellationToken token,bool sign=false){
        if(name!="" && !sign && Asks(name))throw new InputTakeoverException($"“{name}” needs your answer first, so I stopped.",StopReason.Other);
        Guard(token);
        if(hold?.Invoke()==true)return false;
        Point origin=frame.Origin;var size=new Size(frame.Width,frame.Height);
        var at=new Point(origin.X+place.X+place.Width/2,origin.Y+place.Y+place.Height/2);
        // Without such a place a press couldn't be taken back when something slides over the whole page.
        if(plan.React!=null && name!="" && Outside()==null){
            try{Right(false);}catch(HeldBackException e){note?.Invoke("not pressed: "+e.Message);return false;}
            return PressItself(at,name,token);
        }
        var way=Outside()??throw new InputTakeoverException("This window fills the whole screen, so I can’t press here safely. Make it a little smaller, or leave full screen.",StopReason.Other);
        var wire=new Watched(mouse,pointer,lastInput,inputAt,actedAt);
        try{MouseGesture.Click(wire,at,1,false,Ready,token,way,Still);}
        catch(HeldBackException e){
            Acted();note?.Invoke("not clicked: "+e.Message);
            if(e.Silent && ++unanswered>=3)throw new InputTakeoverException("The window doesn’t say what is under the mouse, so I stopped.",StopReason.TargetChanged);
            return false;
        }
        Acted();presses++;useful=Now;unanswered=0;
        if(wire.Ended is {} taken)throw taken;
        // The mouse is back where the person left it. If it isn't, the person moved it in that very moment.
        if(!MouseGesture.Near(mouse.Where(),pointer))throw new InputTakeoverException("You moved the mouse, so I stopped.",StopReason.YourInput);
        pointer=mouse.Where()??pointer;
        note?.Invoke($"clicked {(name==""?"a picture":name)} at {place.X+place.Width/2},{place.Y+place.Height/2}");
        return true;
        // The last look, with the mouse already there.
        void Ready(){
            // GODVIEW sends nothing during these checks, so any input now is the person's. A quick tap is over before the next look.
            uint input=lastInput?.Invoke()??0;
            if(mouse.Front()!=front)throw new InputTakeoverException("Another window came to the front, so I stopped.",StopReason.NotInFront);
            if(!eyes.Look(frame))throw new InputTakeoverException("I can’t see the window any more, so I stopped.",StopReason.NotInFront);
            if(!eyes.Reaches(at))throw new InputTakeoverException("Something covers the place I wanted to click, so I stopped.",StopReason.Covered);
            if(frame.Origin!=origin || frame.Width!=size.Width || frame.Height!=size.Height)throw new HeldBackException("the window moved");
            Right(false);
            if(hold?.Invoke()==true)throw new HeldBackException("a possible stop is checked");
            if(lastInput!=null && lastInput()!=input){
                // The mouse may tremble. More than that is seen as a movement.
                if(mouse.Where()==at)throw new InputTakeoverException("You used the scroll wheel or a key, so I stopped.",StopReason.UnknownInput);
            }
        }
        // Once more, with the button already down. A page can change in the few milliseconds after the last look, and a "Buy" can slide in.
        // A button acts when it is let go on it. So the mouse goes beside it first, and nothing has been clicked.
        void Still(HeldButton button){
            try{
                if(!eyes.Reaches(at))throw new InputTakeoverException("Something covers the place I wanted to click, so I stopped.",StopReason.Covered);
                Right(true);
                if(hold?.Invoke()==true)throw new HeldBackException("a possible stop is checked");
            }catch(Exception e) when(e is HeldBackException or InputTakeoverException){
                note?.Invoke("let go beside it: "+e.Message);
                // The window can have moved.
                if(!eyes.Outside(way) && Outside() is {} other)button.LetGoAt(other);
                throw;
            }
        }
        // On the title bar first, then beside the window. A button on the page gets no click when it is let go there, however large it is.
        Point? Outside(){
            int x=origin.X+size.Width/2,y=origin.Y+size.Height/2;
            foreach(var p in new Point[]{new(x,origin.Y+5),new(origin.X+size.Width/4,origin.Y+12),new(x,origin.Y+18),new(origin.X+size.Width*3/4,origin.Y+12),
                new(origin.X-24,y),new(origin.X+size.Width+24,y),new(x,origin.Y-24),new(x,origin.Y+size.Height+24)})
                if(eyes.Outside(p))return p;
            return null;
        }
        void Right(bool down){
            var there=eyes.Under(at)??throw new HeldBackException("no answer",true);
            if(name!="" && !Meant(there)){
                if(there.Any(c=>c.Pressable && !(sign && SignOn(c))))throw new HeldBackException("another control is there now");
                // Something with a name of its own, such as a text in a box that slid in, is no blank spot either.
                if(there.Count>0 && there[0].Name.Trim()!="" && !(sign && SignOn(there[0])) && there[0].Kind is not ("Group" or "Pane"))throw new HeldBackException("something else is there now");
                // Some windows name no control for a spot, only in their list.
                there=[..there,..(eyes.Controls()??throw new HeldBackException("no answer",true)).Where(c=>Rectangle.Inflate(c.Place,1,1).Contains(at.X-origin.X,at.Y-origin.Y))];
                if(!Meant(there))throw new HeldBackException("something else is there now");
            }
            // Pages build buttons out of plain text and of parts without a kind. So the name of the innermost thing counts, whatever it is.
            if(there.Any(c=>c.Kind=="Password") || there.Where((c,i)=>i==0 || Acts(c)).Any(c=>c.Name.Trim()!="" && !(sign && SignOn(c)) && Asks(c.Name)))
                throw new InputTakeoverException("What is there now needs your answer first, so I stopped.",StopReason.Other);
            // A picture is never a place to write in.
            if((name=="" || sign) && there.Any(c=>c.Kind is "Edit" or "ComboBox"))throw new HeldBackException("a text field is there now");
            bool Acts(LiveControl c)=>c.Pressable || c.Kind is "Custom" or "DataItem" or "TreeItem";
            bool SignOn(LiveControl c)=>string.Equals(c.Name.Trim(),name.Trim(),StringComparison.OrdinalIgnoreCase);
            // Some buttons turn gray the moment they are pressed. That is still the same button.
            bool Meant(IReadOnlyList<LiveControl> there)=>there.Any(c=>(down || c.Enabled) && (sign?SignOn(c):c.Pressable && c.Name.Trim()==name.Trim()));
        }
    }
    /// <summary>
    /// The mouse during one click. A movement of GODVIEW's own would cover up what the person did just before it, so this looks once more
    /// directly before each one. A release is always sent, and the click ends live mode afterwards.
    /// </summary>
    sealed class Watched(IMouseWire inner,Point left,Func<uint>? lastInput,uint inputAt,long sentAt):IMouseWire
    {
        internal InputTakeoverException? Ended {get;private set;}
        public bool Send(Point? to,bool? press,bool right){
            var now=inner.Where();
            if(!MouseGesture.Near(now,left))Ended??=new("You moved the mouse, so I stopped.",StopReason.YourInput);
            else if(lastInput?.Invoke() is uint input && input!=inputAt && (int)(input-(uint)sentAt)>16 && now==left)
                Ended??=new("You used the scroll wheel or a key, so I stopped.",StopReason.UnknownInput);
            var theirs=inner.Taken();
            if(theirs!=null)Ended??=new("You moved the mouse, so I stopped.",StopReason.YourInput);
            // The gesture may still put the mouse back to where the person has it.
            if(Ended!=null && press!=false && (theirs==null || to!=theirs))throw Ended;
            bool sent=inner.Send(to,press,right);
            left=to??now??left;sentAt=inner.Now;inputAt=lastInput?.Invoke()??0;
            return sent;
        }
        public Point? Where()=>inner.Where();
        public bool Down(bool right)=>inner.Down(right);
        public bool Others(bool? holding)=>inner.Others(holding);
        public nint Front()=>inner.Front();
        public void Wait(int ms)=>inner.Wait(ms);
        public long Now=>inner.Now;
        public IDisposable? Listen(Point at)=>inner.Listen(at);
        public Point? Taken()=>inner.Taken();
        public bool Pressed(bool right)=>inner.Pressed(right);
        public nint Under(Point p)=>inner.Under(p);
        public void Cancel(nint window)=>inner.Cancel(window);
        public bool Dragging(nint window)=>inner.Dragging(window);
    }
    sealed class HeldBackException(string why,bool silent=false):Exception(why){internal bool Silent=>silent;}

    abstract class LiveSkill(LiveLoop loop)
    {
        protected readonly LiveLoop Loop=loop;
        internal abstract void See(LiveFrame frame,CancellationToken token);
        internal virtual void Heard(LiveWords words){}
        /// <summary>Milliseconds from one look to the next. Something that waits for long looks less often while nothing changes.</summary>
        internal virtual int Pause=>Pace;
    }

    /// <summary>Presses one control whenever it is ready, until a voice gives me the order.</summary>
    sealed class RepeatSkill(LiveLoop loop):LiveSkill(loop)
    {
        const int Settle=180;  // A "don't" or "never mind" can still follow.
        long pressedAt=-1,orderAt=-1,goneAt=-1,waitUntil=-1,waitFor=-1;bool ordered,wasOff;string about="";
        internal override void Heard(LiveWords words){
            bool order=SpokenOrder.IsFor(words.Text,Loop.plan.Order,Loop.plan.Me,Loop.plan.Press);
            if(order && orderAt<0 && about!="done "+words.Began){orderAt=Loop.Now;about=words.Began.ToString();}
            else if(!order && orderAt>=0 && about==words.Began.ToString())orderAt=-1;
            // Someone says my name. Hear them out before the next press, but not for long.
            if(!order && !words.Final && SpokenOrder.Addressed(words.Text,Loop.plan.Me)){if(waitFor!=words.Began){waitFor=words.Began;waitUntil=Loop.Now+1200;}}
            else if(waitFor==words.Began)waitUntil=-1;
        }
        internal override void See(LiveFrame frame,CancellationToken token){
            var now=Loop.listed;
            if(now.At<=pressedAt+20)return;
            var press=Loop.Named(Loop.plan.Press);
            if(press!=null)Loop.useful=Loop.Now;
            var then=Loop.plan.Then==""?null:Loop.Named(Loop.plan.Then);
            // Gone for a moment can be a page that draws itself anew. Only gone for longer means that the whole thing ended.
            if(press!=null && then is not {Enabled:false})goneAt=-1;else if(goneAt<0)goneAt=Loop.Now;
            if(goneAt>=0 && Loop.Now-goneAt>=400)wasOff=true;
            if(orderAt>=0 && Loop.Now-orderAt>=Settle){
                if(then is {Enabled:true} && !Loop.Click(then,token))return; // It tries again at the next look.
                Loop.note?.Invoke("that order is for me");
                ordered=true;wasOff=false;goneAt=-1;orderAt=-1;about="done "+about;pressedAt=Loop.Now;
                return;
            }
            // After the order it waits until the whole thing starts again.
            if(ordered){if(wasOff && press is {Enabled:true} && then is not {Enabled:false}){ordered=false;}else return;}
            if(orderAt>=0 || Loop.Now<waitUntil || press is not {Enabled:true})return;
            if(Loop.Click(press,token))pressedAt=Loop.Now;
        }
    }

    /// <summary>Remembers the pictures it saw and finds the one a voice meant.</summary>
    /// <summary>Several pictures of one size that can be pressed, each at a place of its own. What was there during the pictures is no choice.</summary>
    internal static List<LiveControl> Choices(IReadOnlyList<LiveControl> items,HashSet<Rectangle> standing){
        var big=new List<LiveControl>();
        // A picture inside a button of the same size is listed twice, and so is one inside another picture.
        foreach(var c in items.Where(c=>c.Pressable && c.Enabled && c.Place.Width>=48 && c.Place.Height>=36 && c.Place.Height>c.Place.Width/4 && !standing.Contains(c.Place)))
            if(!big.Any(o=>o.Place.IntersectsWith(Rectangle.Inflate(c.Place,-c.Place.Width/6,-c.Place.Height/6))))big.Add(c);
        return big.Select(c=>big.Where(o=>Math.Abs(o.Place.Width-c.Place.Width)<=c.Place.Width/10 && Math.Abs(o.Place.Height-c.Place.Height)<=c.Place.Height/10).ToList()).Where(g=>g.Count>1).MaxBy(g=>g.Count)??[];
    }
    sealed class RecallSkill(LiveLoop loop):LiveSkill(loop)
    {
        readonly PictureMemory memory=new();HashSet<Rectangle> standing=[],latest=[];LiveWords? wish;long wanted=-1,settled=-1,choseAt=-1,offered=-1;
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
            var now=Loop.listed;
            if(memory.Look(new(frame))){
                Loop.note?.Invoke($"picture {memory.All.Count} from {memory.All[^1].From-Loop.started} ms");
                // The list can be ahead of the picture and already hold the choices, so the one from a picture earlier counts.
                standing=latest;latest=now.Items.Select(i=>i.Place).ToHashSet();
            }
            if(memory.All.Count<3 || now.At<=memory.All[^1].From+60 || now.At<=choseAt+100)return;
            var choices=Choices(now.Items,standing);
            if(choices.Count<2){offered=-1;return;}
            Loop.useful=Loop.Now;
            // The list of controls can be ahead of the picture. Wait until both show the choices.
            if(offered<0)offered=Loop.Now;
            if(Loop.Now-offered<150 || memory.Changing)return;
            if(wish==null || Loop.Now-settled<(wish.Final?0:450))return;
            int grid=memory.All.Count-1,anchor=memory.At(wanted);
            if(anchor>=grid)anchor=grid-1;
            int offset=SpokenReference.Find(wish.Text) is {} found?found:int.MinValue,target=offset==int.MinValue?-1:anchor+offset;
            // A remark that means none of the pictures is no wish. Keep listening.
            if(offset==int.MinValue){Loop.note?.Invoke($"“{wish.Text}” means no picture");wish=null;wanted=-1;return;}
            Loop.note?.Invoke($"“{wish.Text}” began {wanted-Loop.started} ms: picture {anchor+1}, {offset:+0;-0;0}");
            if(target<0 || target>=grid){Loop.note?.Invoke("that picture was never shown");Forget(grid);return;}
            var area=PictureMatch.Changing(memory.All.Take(grid).Select(s=>s.View).ToList());
            if(area.IsEmpty){Forget(grid);return;}
            int hit=PictureMatch.Find(memory.All[target].View,area,frame,choices.Select(c=>c.Place).ToList(),out var far);
            Loop.note?.Invoke($"choices {string.Join(" ",choices.Select(c=>$"{c.Kind} {c.Place.X},{c.Place.Y},{c.Place.Width}x{c.Place.Height}"))}");
            Loop.note?.Invoke($"area {area}, distances {string.Join(" ",far.Select(f=>f.ToString("0")))}");
            if(hit>=0 && !Loop.Click(choices[hit],token))return; // It tries again at the next look.
            Forget(grid);
        }
        void Forget(int grid){memory.Forget(grid+1);wish=null;wanted=-1;choseAt=Loop.Now;}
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
            int b=SmallView.Block;
            if(Loop.Click(new Rectangle(spot.X*b,spot.Y*b,spot.Width*b,spot.Height*b),"",token)){changes=tracker.Changes;chose=Loop.Now;}
        }
    }
}
