using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal sealed partial class LiveLoop
{
    /// <summary>What the app knows about a control that has just turned up: why it is left to the person, or null. Asked with a fresh list, right before the press.</summary>
    internal Func<LiveControl,IReadOnlyList<LiveControl>,string?>? Doubt {get;init;}
    readonly AutoResetEvent changed=new(false);
    volatile Listed nearby=new([],-1);volatile string? shut;
    sealed record Keyboard(LiveControl? Has,bool? Writes,long At);
    volatile Keyboard keyboard=new(null,null,long.MinValue/2);

    /// <summary>What runs beside the loop for a reaction. Reading a window can take long, and the loop must notice a hand on the mouse all the time.</summary>
    List<Task> Beside(ReactAsk ask,CancellationToken token){
        var side=new List<Task>{Task.Run(()=>WatchPrivate(token),CancellationToken.None)};
        if(ask.Kind is ReactKind.Click or ReactKind.SkipAd)side.Add(Task.Run(()=>ReadNearby(ask,token),CancellationToken.None));
        if(ask.Kind==ReactKind.Find)side.Add(Task.Run(()=>ReadControls(token),CancellationToken.None));
        if(ask.Key!='\0')side.Add(Task.Run(()=>WatchKeyboard(token),CancellationToken.None));
        return side;
    }
    // A page can turn into one that asks for a password at any time.
    void WatchPrivate(CancellationToken token){
        while(!token.IsCancellationRequested){
            long at=Now;
            try{if(eyes.Private() is {} why)shut=why;}catch(Exception e) when(e is not OutOfMemoryException){note?.Invoke("private: "+e.GetType().Name);shut="I can’t tell any more whether this page is private, so I stopped.";}
            for(long end=Now+Math.Clamp((Now-at)*4,500,4000);Now<end && !token.IsCancellationRequested && (eyes.Cleared() || Now-at<120);)token.WaitHandle.WaitOne(60);
        }
    }
    // Only asks for the wanted names, which is quick. It asks again the moment the picture changes, and otherwise four times a second.
    void ReadNearby(ReactAsk ask,CancellationToken token){
        var names=ask.Names().ToArray();long whole=long.MinValue/2;var wake=new[]{changed,token.WaitHandle};
        while(!token.IsCancellationRequested){
            long at=Now;
            try{
                var hits=eyes.Find(names);
                // A name with a sign or a key behind it, such as "Continue ▸", is only found in the whole list.
                if(hits is {Count:0} && at-whole>700){hits=eyes.Controls();whole=Now;}
                if(hits!=null)nearby=new(hits,at);
            }catch(Exception e) when(e is not OutOfMemoryException){note?.Invoke("find: "+e.GetType().Name);}
            token.WaitHandle.WaitOne((int)Math.Clamp((Now-at)/3,8,150));
            WaitHandle.WaitAny(wake,250);
        }
    }
    void WatchKeyboard(CancellationToken token){
        while(!token.IsCancellationRequested){
            long at=Now;LiveControl? has=null;bool? writes=null;
            try{writes=eyes.Writing();has=eyes.Focus();}catch(Exception e) when(e is not OutOfMemoryException){note?.Invoke("focus: "+e.GetType().Name);}
            keyboard=new(has,writes,at);token.WaitHandle.WaitOne(25);
        }
    }
    void StillOpen(){if(shut is {} why)throw new InputTakeoverException(why,StopReason.Protected);}
    /// <summary>One key of a game. The space bar also presses whatever button has the keyboard, so it is only used while none has it.</summary>
    bool GameKey(char key,CancellationToken token,int ms=90){
        Guard(token);StillOpen();
        if(keys==null || hold?.Invoke()==true || !eyes.Cleared())return false;
        if(key!=' ' && !KeyLabels.Allowed(key))throw new InputTakeoverException("That key isn’t one I press in a game, so I stopped.",StopReason.Other);
        var now=keyboard;
        if(now.Writes==true || now.Has is {Kind:"Edit" or "Password" or "ComboBox" or "Slider" or "Spinner"})throw new InputTakeoverException("The cursor is in a field, so the key would land there. I stopped.",StopReason.Other);
        if(now.Writes==null || now.Has==null || Now-now.At>500){note?.Invoke("no key, because I don’t know where it would go");return false;}
        if(now.Has is {} at && (key==' '?at.Pressable || at.Kind is "TreeItem" or "DataItem":at.Kind is "ListItem" or "TreeItem" or "DataItem" or "RadioButton" or "TabItem" or "MenuItem"))
            throw new InputTakeoverException((at.Name.Trim()==""?"A button":$"“{Short(at.Name)}”")+" has the keyboard, so the key would press that. Click on the game itself, then ask again.",StopReason.Other);
        if(!keys.Hold(key,ms,token))throw new InputTakeoverException("Windows can’t press that key on its own, so I stopped.",StopReason.Other);
        Acted();presses++;useful=Now;note?.Invoke("key "+key);return true;
    }
    static string Short(string s)=>s.Trim() is var t && t.Length>40?t[..39]+"…":t;
    /// <summary>In full screen there is no place outside of the page where a press could be taken back. So the control itself is asked to act, without
    /// the mouse. It can't be another one then, whatever slides over it.</summary>
    bool PressItself(Point at,string name,CancellationToken token){
        Guard(token);
        if(hold?.Invoke()==true || !eyes.Cleared() || !eyes.Invoke(at,name))return false;
        Acted();presses++;useful=Now;note?.Invoke("pressed itself: "+name);return true;
    }

    abstract class ReactSkill(LiveLoop loop,ReactAsk ask):LiveSkill(loop)
    {
        protected readonly ReactAsk Ask=ask;
        protected void Done(string text)=>Loop.over=new(text,true);
        protected void Leave(string text)=>Loop.over=new(text,false);
    }

    /// <summary>Waits for one named control and presses it once, or once each time it comes back.</summary>
    sealed class AppearSkill(LiveLoop loop,ReactAsk ask):ReactSkill(loop,ask)
    {
        SmallView? before;long tried=-1,pressedAt=-1,goneAt=-1,twoAt=-1,quietAt=-1;Task<Fresh>? asking;LiveControl? wanted;string nearText="";SmallView? asked;
        sealed record Fresh(IReadOnlyList<LiveControl>? Items,string? Shut,long From);
        internal override int Pause=>Loop.Now-(quietAt<0?Loop.started:quietAt)>1500?40:15;
        internal override void See(LiveFrame frame,CancellationToken token){
            Loop.useful=Loop.Now;Loop.StillOpen();
            var now=new SmallView(frame);
            if(before==null || before.Width!=now.Width || before.Height!=now.Height || now.Difference(before,12).Count>0){Loop.changed.Set();quietAt=Loop.Now;}
            before=now;
            if(asking is {IsCompleted:false})return;
            if(asking is {} answer){asking=null;Decide(answer.Result,now,token);return;}
            var seen=Loop.nearby;
            if(seen.At<=tried)return;
            tried=seen.At;
            var fits=Fits(seen.Items);
            if(fits.Count==0){
                twoAt=-1;if(goneAt<0)goneAt=Loop.Now;
                if(pressedAt>=0 && Ask.Kind==ReactKind.SkipAd && !Ask.Again && Loop.Now-pressedAt>2500)Done("I skipped the ad.");
                return;
            }
            // After a press the same control has to be gone once before it counts as a new one.
            if(pressedAt>=0){
                if(goneAt<pressedAt || seen.At-goneAt<150){
                    if(Ask.Kind==ReactKind.SkipAd && !Ask.Again && Loop.Now-pressedAt>4000)Leave("I pressed the skip button, but it is still there.");
                    return;
                }
            }
            if(fits.Count>1){
                // A page that builds itself anew can show both for a moment.
                if(twoAt<0)twoAt=Loop.Now;else if(Loop.Now-twoAt>1500)Leave($"I see “{Ask.Name}” more than once, so I can’t tell which one you mean. I pressed nothing.");
                return;
            }
            twoAt=-1;
            if(!fits[0].Enabled)return;
            // It is there. What stands around it is read anew before anything is pressed.
            Read(fits[0],now);
        }
        void Read(LiveControl it,SmallView now){
            wanted=it;asked=now;
            asking=Task.Run(()=>{
                long from=Loop.Now;
                try{
                    var closed=Task.Run(Loop.eyes.Private);var items=Loop.eyes.Controls();
                    return new Fresh(items,closed.Result,from);
                }catch(Exception e) when(e is not OutOfMemoryException){Loop.note?.Invoke("around: "+e.GetType().Name);return new Fresh(null,null,from);}
            });
        }
        void Decide(Fresh fresh,SmallView now,CancellationToken token){
            if(fresh.Shut is {} why){Loop.shut=why;Loop.StillOpen();}
            if(fresh.Items is not {} items || wanted is not {} was || !Loop.eyes.Cleared())return;
            var fits=Fits(items);
            // It slid on, turned gray or went away. The next look decides anew.
            if(fits.Count!=1 || !fits[0].Enabled || !Near(fits[0].Place,was.Place)){if(fits.Count==1 && fits[0].Enabled)Read(fits[0],now);return;}
            var it=fits[0];
            if(Ask.Kind==ReactKind.SkipAd && SpokenOrder.Plain(it.Name) is "skip" && !LiveReactMark(items)){tried=fresh.From;return;} // The skip button of something else.
            string text=string.Join("\n",items.Where(c=>c.Name.Trim()!="" && Rectangle.Inflate(it.Place,620,420).IntersectsWith(c.Place)).Select(c=>c.Name));
            if(Ask.Kind==ReactKind.Click){
                if(ReactRules.Around(it,items) is {} about){Leave($"“{Ask.Name}” is there now, but {about} stands beside it. I didn’t press it.");return;}
                // The words of a box can come a moment after its button. So the picture around it has to be the same as before the read, or the words the same twice.
                var place=Rectangle.Inflate(new(it.Place.X/SmallView.Block,it.Place.Y/SmallView.Block,it.Place.Width/SmallView.Block,it.Place.Height/SmallView.Block),155,105);
                bool still=asked!=null && asked.Width==now.Width && asked.Height==now.Height && Same(asked,now,place);
                if(!still && text!=nearText){nearText=text;Read(it,now);return;}
            }
            if(Loop.Doubt?.Invoke(it,items) is {} doubt){Leave($"“{it.Name.Trim()}” is there now, but {doubt} I didn’t press it.");return;}
            nearText="";
            if(!Loop.Click(it,token))return; // Something else is there now. It looks again.
            pressedAt=Loop.Now;goneAt=-1;tried=Loop.Now;
            if(Ask.Kind==ReactKind.Click && !Ask.Again)Done($"I pressed “{Ask.Name}”.");
        }
        static bool LiveReactMark(IReadOnlyList<LiveControl> items)=>ReactRules.AdShown(items);
        static bool Near(Rectangle a,Rectangle b)=>Math.Abs(a.X-b.X)<=2 && Math.Abs(a.Y-b.Y)<=2 && Math.Abs(a.Width-b.Width)<=4 && Math.Abs(a.Height-b.Height)<=4;
        static bool Same(SmallView a,SmallView b,Rectangle r){
            r.Intersect(new(0,0,a.Width,a.Height));int off=0;
            for(int y=r.Top;y<r.Bottom;y++)for(int x=r.Left;x<r.Right;x++){int o=(y*a.Width+x)*3;if(Math.Abs(a.Pixels[o]-b.Pixels[o])>=20 || Math.Abs(a.Pixels[o+1]-b.Pixels[o+1])>=20 || Math.Abs(a.Pixels[o+2]-b.Pixels[o+2])>=20)if(++off>6)return false;}
            return true;
        }
        // The same control can be listed twice, a link and the button in it. That is one.
        List<LiveControl> Fits(IReadOnlyList<LiveControl> items){
            var names=Ask.Names().Select(SpokenOrder.Plain).ToArray();var all=new List<LiveControl>();
            foreach(var c in items){
                if(!c.Pressable || c.Name.Length>60)continue;
                string name=SpokenOrder.Plain(c.Name);
                if(!names.Any(n=>name==n || Ask.Kind==ReactKind.Click && name.StartsWith(n+" ",StringComparison.Ordinal) && Shortcut.IsMatch(name[(n.Length+1)..])))continue;
                int at=all.FindIndex(o=>Rectangle.Intersect(o.Place,c.Place) is var both && both.Width*(long)both.Height*10>=Math.Min(o.Place.Width*(long)o.Place.Height,c.Place.Width*(long)c.Place.Height)*8);
                if(at<0)all.Add(c);else if(c.Kind=="Button")all[at]=c;
            }
            return all;
        }
    }

    /// <summary>Clicks where the mouse is, or presses the space bar, the moment the color there changes.</summary>
    sealed class ColorSkill(LiveLoop loop,ReactAsk ask):ReactSkill(loop,ask)
    {
        (int R,int G,int B)? first,last;bool waits=true,ready;int same;long seenOther=-1;Point spot;
        internal override void See(LiveFrame frame,CancellationToken token){
            Loop.useful=Loop.Now;Loop.StillOpen();
            var at=new Point(Loop.pointer.X-frame.Origin.X,Loop.pointer.Y-frame.Origin.Y);
            if(!ready){
                if(at.X<4 || at.Y<4 || at.X>=frame.Width-4 || at.Y>=frame.Height-4){Leave("Put the mouse on the place first, then ask again.");return;}
                // Said now and not only at the moment itself.
                if(Ask.Key=='\0' && Loop.eyes.Under(Loop.pointer) is {} there && there.Where((c,i)=>i==0 || c.Pressable).Any(c=>c.Kind=="Password" || c.Name.Trim()!="" && ReactRules.Never(c.Name,Loop.Lasting) && c.Name.Length<=60)){Leave("What is under the mouse needs your own click, so I left it alone.");return;}
                ready=true;
            }
            spot=at;
            if(ReactRules.Spot(frame,at) is not {} now){last=null;same=0;return;}
            first??=now;
            same=last is {} l && Far(l,now)<=14?same+1:0;last=now;
            bool hit=Ask.Name==""?Far(first.Value,now)>70 && same>=1:ReactRules.ColorName(now.R,now.G,now.B)==Ask.Name;
            if(!hit){if(seenOther<0)seenOther=Loop.Now;if(Ask.Name!="" || Far(first.Value,now)<=30)waits=false;return;}
            // It already had that color when this began, or still has it after the last press.
            if(waits)return;
            if(!Loop.eyes.Cleared())return;
            bool done=Ask.Key!='\0'?Loop.GameKey(Ask.Key,token):Loop.Click(new(spot.X,spot.Y,1,1),"",token);
            if(!done)return;
            waits=true;
            if(!Ask.Again)Done($"It {(Ask.Name==""?"changed":"turned "+Ask.Name)}, and I {(Ask.Key!='\0'?"pressed "+Ask.KeyName:"clicked")}.");
            static int Far((int R,int G,int B) a,(int R,int G,int B) b)=>Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
        }
    }

    /// <summary>One key in a running game, whenever something comes along.</summary>
    sealed class RunnerSkill(LiveLoop loop,ReactAsk ask):ReactSkill(loop,ask)
    {
        readonly RunnerWatcher watcher=new();long unknown=-1;bool woke;
        internal override void See(LiveFrame frame,CancellationToken token){
            Loop.StillOpen();
            bool now=watcher.Look(frame);
            if(watcher.MovedAt==frame.At)Loop.useful=Loop.Now;
            // Many games wait for their key before anything moves. That is one press at the beginning, and none after a game is over.
            if(!woke && watcher.MovedAt<0 && Loop.Now-Loop.started>1500){if(Loop.GameKey(Ask.Key,token)){woke=true;return;}}
            if(Loop.Now-Loop.useful>(watcher.MovedAt>=0?8000:25_000)){
                Leave(watcher.MovedAt>=0?"Nothing is moving any more, so I stopped.":"I don’t see anything that comes along here. I can only do games where one figure stays in place and things come towards it.");return;
            }
            if(!now)return;
            Loop.note?.Invoke(watcher.State);
            // Held like a finger does. Many games jump lower after a short tap.
            if(Loop.GameKey(Ask.Key,token,170)){watcher.Pressed(frame.At);unknown=-1;return;}
            if(unknown<0)unknown=Loop.Now;else if(Loop.Now-unknown>4000)Leave("Windows doesn’t say where the key would go, so I didn’t press it.");
        }
    }

    /// <summary>Scrolls on until the words come into sight, then brings them to a good place and stops.</summary>
    sealed class FindSkill(LiveLoop loop,ReactAsk ask):ReactSkill(loop,ask)
    {
        const long Most=180_000;
        readonly List<(string Name,double Y)> known=[];readonly HashSet<(string,int,int)> pinned=[];
        double gone,owed;long at=-1,taken=-1,endAt=-1,settle=-1;double each=300;bool begun,again;(LiveControl It,double Gone)? maybe;int fixes;
        readonly List<(long At,double Gone)> path=[];
        internal override void See(LiveFrame frame,CancellationToken token){
            long t=Loop.Now;Loop.useful=t;Loop.StillOpen();
            double passed=at<0?0:Math.Min(60,t-at)/1000.0;at=t;
            path.Add((t,gone));if(path.Count>400)path.RemoveRange(0,200);
            if(t-Loop.started>Most){Leave($"I scrolled for three minutes and didn’t see “{Ask.Name}”, so I stopped.");return;}
            if(Loop.hold?.Invoke()==true || !Loop.eyes.Cleared())return;
            var list=Loop.listed;
            if(list.At<0)return;
            if(list.At>taken){
                if(taken>=0)each=each*.6+(list.At-taken)*.4;
                taken=list.At;
                if(Take(list,frame))return;
            }
            if(settle>=0)return;
            // So fast that everything is in sight for at least two reads. Slower once something was seen.
            double pace=Math.Clamp(frame.Height*.45/(each/1000),260,2600)*(maybe!=null?.3:1);
            owed+=Ask.Way*pace*passed;
            Move(ref owed);
            if(endAt>=0 && t-endAt>2500){
                Leave((Ask.Way>0?"That’s the end of the page. ":"That’s the top of the page. ")+(known.Count>0?$"“{Ask.Name}” only stands where I started.":$"I didn’t see “{Ask.Name}” in words. A picture without a text I can’t find this way."));
            }
        }
        void Move(ref double by){
            double least=Loop.Hand!.Least;
            if(Math.Abs(by)<least)return;
            Loop.StillOpen();
            double step=Math.Truncate(by/least)*least;by-=step;
            if(Loop.Hand.Move(step)){gone+=step;Loop.presses++;endAt=-1;}
            else if(endAt<0)endAt=Loop.Now; // A page may still load more. It gets a moment.
        }
        double GoneAt(long when){for(int i=path.Count-1;i>=0;i--)if(path[i].At<=when)return path[i].Gone;return 0;}
        /// <summary>True when it needs no further scrolling now.</summary>
        bool Take(Listed list,LiveFrame frame){
            var all=list.Items.Where(c=>ReactRules.Shows(c,Ask.Name) && c.Place.Y+c.Place.Height/2>=0 && c.Place.Y+c.Place.Height/2<frame.Height).ToList();
            double then=GoneAt(list.At);
            if(!begun){begun=true;foreach(var c in all)known.Add((c.Name,c.Place.Y));return false;}
            if(settle>=0){
                // It stands still now. Is it really in a good place?
                if(list.At<settle)return true;
                var it=all.Where(c=>maybe is {} m && c.Name==m.It.Name && !Known(c,then)).MinBy(c=>Math.Abs(c.Place.Y-frame.Height*.35));
                if(it==null){if(again){Done($"I found “{Ask.Name}”.");return true;}again=true;settle=Loop.Now+200;return true;}
                double off=it.Place.Y+Math.Min(it.Place.Height,frame.Height*.3)/2-frame.Height*.38;
                if(Math.Abs(off)<frame.Height*.27 || fixes++>=3 || endAt>=0){Done($"I found “{Ask.Name}”.");return true;}
                double by=off;Move(ref by);settle=Loop.Now+250;return true;
            }
            foreach(var c in all){
                if(Known(c,then) || pinned.Contains((c.Name,c.Place.X,c.Place.Y)))continue;
                if(maybe is not {} m || m.It.Name!=c.Name){if(maybe==null){maybe=(c,then);return false;}continue;}
                double went=Math.Abs(then-m.Gone),moved=Math.Abs(c.Place.Y-m.It.Place.Y);
                if(went<30 && endAt<0)return false;
                // A bar that stays at the top of the page moves with nothing. It isn't what they are looking for.
                if(endAt<0 && moved<went*.25){pinned.Add((c.Name,c.Place.X,c.Place.Y));maybe=null;return false;}
                maybe=(c,then);owed=0;settle=Loop.Now+200;return true;
            }
            if(maybe!=null && !all.Any(c=>c.Name==maybe.Value.It.Name))maybe=null;
            return false;
        }
        bool Known(LiveControl c,double then)=>known.Any(k=>k.Name==c.Name && (Math.Abs(k.Y-then-c.Place.Y)<90+Math.Abs(then)*.12 || Math.Abs(k.Y-c.Place.Y)<=2));
    }
}
