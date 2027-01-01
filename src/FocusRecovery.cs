using System;
using System.Linq;
using System.Text;
using System.Threading;

namespace DrewOrbit;

public static partial class Desktop{
    // Worker-owned, one dispatch. A lease may restore focus, never replay an action.
    internal sealed class FocusLease{
        static readonly BoundedReader tabs=new();
        readonly nint window;
        readonly uint pid;
        readonly CancellationToken token;
        readonly Activity start;
        readonly bool browser;
        string title;
        string? tab;
        bool attempted,brought,issued,recovered;

        internal FocusLease(nint window,CancellationToken token){
            this.window=window;
            this.token=token;
            token.ThrowIfCancellationRequested();
            start=Measure();
            pid=Check(window);
            title=Title();
            browser=Browser(window);
            if(browser && !IsIconic(window))tab=ReadTab();
        }

        string Title(){
            var text=new StringBuilder(4096);
            int n=GetWindowText(window,text,text.Capacity);
            if(n<=0 || n>=text.Capacity-1)throw Changed();
            return text.ToString();
        }
        static InputTakeoverException Changed()=>new(TitleChanged,StopReason.TargetChanged);
        static InputTakeoverException NotReady()=>new(OtherWindow,StopReason.NotInFront);
        string ReadTab(){
            var key=tabs.TryRead(_=>CurrentTabKey(window,TabPage(window)),
                TimeSpan.FromMilliseconds(800),token).GetAwaiter().GetResult();
            if(string.IsNullOrEmpty(key))throw Changed();
            return key;
        }
        void Identity(bool newTab=false){
            token.ThrowIfCancellationRequested();
            if(Check(window)!=pid || !newTab && Title()!=title)throw Changed();
        }
        Activity Quiet(){
            token.ThrowIfCancellationRequested();
            var now=Measure();
            start.RequireInput(now,false);
            if(start.Window!=0 && now.Window==0)throw NotReady();
            return now;
        }
        void Settle(){
            // A just-submitted typed request can be the last input. Never rebase
            // the anchor on a newer keystroke, wheel event or pointer movement.
            while(true){
                var current=Quiet();
                uint elapsed=unchecked((uint)Environment.TickCount64-current.At);
                if(elapsed>=250)return;
                token.WaitHandle.WaitOne(Math.Min(15,250-(int)elapsed));
            }
        }
        bool Front=>GetForegroundWindow()==window && !IsIconic(window);
        void Visible(){
            var box=Bounds(window);
            if(!Monitors().Any(m=>box.IntersectsWith(m.Bounds)))throw NotReady();
        }
        void Activate(bool initial){
            Identity();
            var current=Quiet();
            if(initial && current.Window!=start.Window && current.Window!=window)throw NotReady();
            if(Front)return;
            if(!IsIconic(window)){
                Visible();
                if(tab!=null && ReadTab()!=tab)throw Changed();
            }
            // Do not switch away from a game, presentation or full-screen application.
            if(SHQueryUserNotificationState(out int state)!=0 || state is 1 or 2 or 3 or 4 ||
                FullScreens(Monitors().Select(m=>m.Bounds).ToArray()).Length!=0)throw NotReady();
            if(Quiet()!=current)throw NotReady();
            Identity();
            if(Quiet()!=current)throw NotReady();
            try{Focus(window);}
            catch(InvalidOperationException e)when(StopReasons.Of(e)==StopReason.WindowsRefused){throw NotReady();}
        }
        void Verify(bool newTab=false){
            Identity(newTab);
            if(!Front || SHQueryUserNotificationState(out int state)!=0 || state==3)throw NotReady();
            Visible();
            string expected=newTab?Title():title;
            string? selected=browser?ReadTab():null;
            if(!newTab && tab!=null && selected!=tab)throw Changed();
            if(Check(window)!=pid || Title()!=expected)throw Changed();
            RequireFocus(window);
            if(Quiet().Window!=window || !Front)throw NotReady();
            token.ThrowIfCancellationRequested();
            if(newTab)title=expected;
            tab=selected;
        }
        void EnsureReady(bool initial){
            try{
                if(initial){
                    Settle();
                    Activate(true);
                }
                Verify();
            }catch(InputTakeoverException e)when(!recovered && e.Cause==StopReason.NotInFront && !Front){
                // One shared recovery budget, used only before dispatch. Activate
                // rechecks the original input anchor, identity and display state.
                recovered=true;
                Settle();
                Activate(false);
                Verify();
            }
        }
        internal bool Ready{
            get{
                if(!brought || issued)return false;
                try{Verify();return true;}
                catch(Exception e)when(e is InputTakeoverException or InvalidOperationException or OperationCanceledException){return false;}
            }
        }
        internal void BringForward(){
            if(attempted)throw NotReady();
            attempted=true;
            EnsureReady(true);
            brought=true;
        }
        // Only after the caller independently verified an intentional UIA tab selection.
        internal void RetargetAfterTab(){
            if(!brought || issued || !browser)throw NotReady();
            Verify(true);
        }
        internal void BeforeInput(){
            if(!brought || issued)throw NotReady();
            issued=true;
            EnsureReady(false);
        }
    }
}
