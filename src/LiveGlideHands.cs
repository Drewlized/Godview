using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// What live mode can keep moving on Windows. The person's mouse stays free, because none of these needs it.
public static partial class Desktop
{
    /// <summary>Gets hold of what the request means in this window. Says why when it can't.</summary>
    internal static IGlideHand GlideHand(nint h,GlideRequest want,CancellationToken token){
        if(want.Kind=="volume")return new VolumeHand(want.Way);
        RequireFocus(h);Check(h);
        return want.Kind switch{"scroll"=>new ScrollHand(h,token),"zoom"=>new ZoomHand(h,token),_=>new SliderHand(h,want.Name)};
    }
    sealed class ScrollHand:IGlideHand
    {
        [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool Post(nint h,uint message,nint a,nint b);
        readonly nint window,page;readonly System.Drawing.Point at;readonly AutomationElement owner;readonly ScrollPattern scroll;readonly CancellationTokenSource life=new();
        readonly bool browser;double units,line=36,seen=double.NaN;int steps,looks;volatile int edge;volatile bool onValue;
        internal ScrollHand(nint h,CancellationToken token){
            window=h;browser=Browser(h);
            BeginScroll(token);
            try{(owner,at)=VisibleScroll(h,Bounds(h),token);}finally{EndScroll();}
            scroll=(ScrollPattern)owner.GetCurrentPattern(ScrollPattern.Pattern);onValue=NearValue();
            // The part that draws the page takes tiny wheel steps, sent to it alone. The real wheel and pointer aren't used.
            var under=WindowFromPoint(at);var kind=new StringBuilder(128);
            if(browser && under!=h && GetAncestor(under,2)==h && GetClassName(under,kind,kind.Capacity)>0 && kind.ToString()=="Chrome_RenderWidgetHostHWND" &&
                at.X is >=short.MinValue and <=short.MaxValue && at.Y is >=short.MinValue and <=short.MaxValue)page=under;
            _=Task.Run(()=>Watch(life.Token));
        }
        public double Least=>page!=0?1:browser?6:line; // Other programs move by whole lines.
        public bool Presses=>false;
        // While the page moves, a number or a slider can pass under that spot. The wheel would change its value.
        bool NearValue()=>new[]{0,-70,70}.Any(y=>{try{return ValueAt(window,new(at.X,at.Y+y));}catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){return true;}});
        public bool Move(double by){
            if(edge==Math.Sign(by))return false;
            // Another window may lie over that spot, and the page may have been swapped for another one.
            if(TopAt(at)!=window || page!=0 && WindowFromPoint(at)!=page)throw Error("Something covers the page now, so I stopped.");
            if(page!=0 && !onValue){
                units-=by*1.2;int whole=(int)units;units-=whole;
                if(whole!=0 && !Post(page,0x20A,(nint)(whole<<16),(nint)((at.X&0xffff)|(at.Y<<16))))throw Error("Windows didn’t take the scrolling, so I stopped.");
            }
            else if(browser){
                double size=scroll.Current.VerticalViewSize,now=scroll.Current.VerticalScrollPercent,high=owner.Current.BoundingRectangle.Height;
                if(!(size is >0 and <100) || now<0 || high<1)throw Error("This page doesn’t say how far it is scrolled, so I can’t scroll it slowly.");
                scroll.SetScrollPercent(ScrollPattern.NoScroll,Math.Clamp(now+by/high*size/(100-size)*100,0,100));
            }
            else{
                if(looks<6)Line();
                steps=(int)Math.Round(Math.Abs(by)/line);
                for(int i=steps;i>0;i--)scroll.ScrollVertical(by>0?ScrollAmount.SmallIncrement:ScrollAmount.SmallDecrement);
            }
            return true;
        }
        // How far one line really goes differs from program to program, so the first steps are measured.
        void Line(){
            double size=scroll.Current.VerticalViewSize,now=scroll.Current.VerticalScrollPercent,high=owner.Current.BoundingRectangle.Height;looks++;
            if(!(size is >0 and <100) || now<0 || high<1)return;
            double went=Math.Abs(now-seen)/100*high*(100-size)/size;seen=now;
            if(steps>0 && went/steps is >=6 and <=150)line=went/steps;
        }
        // Asking a window can take a while, so it happens beside the movement. A page that is still loading grows, so one look isn't enough.
        void Watch(CancellationToken token){
            int before=0;
            while(!token.WaitHandle.WaitOne(400)){
                int now=0;
                try{double p=scroll.Current.VerticalScrollPercent;now=p>=99.99?1:p is >=0 and <=.01?-1:0;}catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
                edge=now==before?now:0;before=now;
                if(page!=0)onValue=NearValue();
            }
        }
        public void Dispose()=>life.Cancel();
    }
    /// <summary>Browsers zoom in fixed steps, so this presses their own zoom keys again and again.</summary>
    sealed class ZoomHand:IGlideHand
    {
        readonly nint window;readonly CancellationToken token;int place;
        internal ZoomHand(nint h,CancellationToken token){
            GetWindowThreadProcessId(h,out uint pid);
            if(!Browser(h) && ProcessName(pid)!="notepad")throw Error("I can only keep zooming in a browser or Notepad for now.");
            window=h;this.token=token;
        }
        public double Least=>1;
        public bool Presses=>true;
        public bool Move(double by){
            int way=Math.Sign(by);
            if(Math.Abs(place+way)>10)return false; // From 100% a browser has no more steps than that.
            place+=way;Navigate(window,way>0?"zoom in":"zoom out",token);
            // Windows notices the release a moment later. Until then it would look like the person's own key.
            for(int i=0;i<20 && (GetAsyncKeyState(17)<0 || GetAsyncKeyState(way>0?187:189)<0);i++)Thread.Sleep(2);
            return true;
        }
        public void Dispose(){}
    }
    sealed class SliderHand:IGlideHand
    {
        const string Known=@"volume|zoom|opacity|transparency|size|brightness|speed|width|height|saturation|contrast|exposure|scale|balance|position|progress|seek|highlights?|shadows?|warmth|tint|hue|sharpness|blur|strength|intensity|vibrance|clarity|grain|fade|bass|treble|whites|blacks|gamma|radius|smoothness";
        readonly AutomationElement slider;readonly RangeValuePattern range;readonly double min,max,low=0,high=100;readonly string name;double at;
        internal SliderHand(nint h,string label){
            var all=Controls(AutomationElement.FromHandle(h),ControlType.Slider).Where(s=>s.Current.IsEnabled && !s.Current.IsOffscreen && !s.Current.IsPassword && s.TryGetCurrentPattern(RangeValuePattern.Pattern,out _)).ToArray();
            GetCursorPos(out var cursor);
            var fit=label is "this" or "that"?all.Where(s=>s.Current.BoundingRectangle.Contains(cursor.X,cursor.Y)).ToArray():
                all.Where(s=>(" "+Words(s.Current.Name)+" ").Contains(" "+Words(label)+" ")).ToArray();
            // "This slider" is clear too when the window has only one.
            if(fit.Length==0 && label is "this" or "that" && all.Length==1)fit=all;
            if(fit.Length!=1)throw Error("I need one slider. Point at it with the mouse, or say its name.");
            slider=fit[0];name=Words(slider.Current.Name);
            if(Sensitive(name) || !Regex.IsMatch(name,@"\b(?:"+Known+@")\b"))throw Error("I can’t tell what that slider changes, so I left it alone.");
            range=(RangeValuePattern)slider.GetCurrentPattern(RangeValuePattern.Pattern);var now=range.Current;
            if(now.IsReadOnly || !double.IsFinite(now.Minimum) || !double.IsFinite(now.Maximum) || now.Maximum<=now.Minimum)throw Error("That slider can’t be moved.");
            min=now.Minimum;max=now.Maximum;at=(now.Value-min)/(max-min)*100;
            // The same limits as when a slider is set to a number. Beyond them is only where it was already.
            if(name.Contains("volume"))high=Math.Max(79,at);
            if(name.Contains("brightness"))low=Math.Min(10,at);
        }
        public double Least=>.5;
        public bool Presses=>false;
        public bool Move(double by){
            double next=Math.Clamp(at+by,low,high);
            if(Math.Abs(next-at)<1e-9)return false;
            if(slider.Current.IsOffscreen || !slider.Current.IsEnabled || Words(slider.Current.Name)!=name)throw Error("The slider changed, so I stopped.");
            at=next;range.SetValue(min+(max-min)*at/100);
            return true;
        }
        public void Dispose(){}
    }
    sealed class VolumeHand:IGlideHand
    {
        readonly Actions.Volume.Slow volume=new();
        internal VolumeHand(int way){if(volume.Muted && way>0)throw Error("The sound is muted. Say “unmute” first.");}
        public double Least=>1;
        public bool Presses=>false;
        public bool Move(double by)=>volume.Move((float)(by/100));
        public void Dispose(){}
    }
}
public static partial class Actions
{
    internal static partial class Volume
    {
        /// <summary>The volume in small steps.</summary>
        internal sealed class Slow
        {
            readonly int silent;float last;
            internal bool Muted=>silent!=0;
            internal Slow(){
                float level=0;int mute=0;
                WithEndpoint(e=>{e.GetMasterVolumeLevelScalar(out level);e.GetMute(out mute);});
                last=level;silent=mute;
            }
            internal bool Move(float by){
                bool did=false;
                WithEndpoint(e=>{
                    e.GetMasterVolumeLevelScalar(out float now);
                    if(Math.Abs(now-last)>.015f)throw new InvalidOperationException("The volume was changed by someone else, so I stopped.");
                    // 80% and more is asked about every time, so this never gets there on its own.
                    float next=Math.Clamp(now+by,0,Math.Max(.79f,now));
                    if(Math.Abs(next-now)<.002f)return;
                    e.SetMasterVolumeLevelScalar(next,IntPtr.Zero);e.GetMasterVolumeLevelScalar(out last);did=true;
                });
                return did;
            }
        }
    }
}
