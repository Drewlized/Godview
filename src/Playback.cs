using System;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

namespace DrewOrbit;

public partial class Popup
{
    IntPtr videoWindow;
    Desktop.VideoQueue? videoQueue;

    const int YouTubeWaitMs=25000;
    long videoAt,videoTitleUntil;
    void ClearVideo(){
        videoTitleUntil=0;videoQueue=null;videoAt=0;videoWindow=0;
    }
    // A browser handle can survive navigation to an unrelated site.
    // Only use video-specific routing for a currently verified YouTube window.
    bool VideoContext(IntPtr h)=>!check && h!=0 && Desktop.VideoWindow(h);
    async Task<string> Playback(VideoGoal goal,string q,IntPtr target,Desktop.Pointing? point,CancellationToken token)
    {
        predictions.Reset();
        if(check)return "Video plan intercepted.";
        if(Navigate.IsChecked!=true || goal.Terms!="" && Sensitive(goal.Terms))
            await Review(q,"YouTube · "+(goal.Terms.Length>0?goal.Terms:goal.Mode),"Continue",token);
        token.ThrowIfCancellationRequested();
        void Update(string line){if(!token.IsCancellationRequested){State(2,"YouTube");Thread(q,line);}}
        Update("Finding the YouTube tab…");
        bool visibleOnly=goal.Mode is "visible" or "region" or "pointed";
        bool asksSite=Regex.IsMatch(q,@"(?i)\byou ?tube\b");
        var h=Desktop.VideoWindow(target)?target:visibleOnly && !asksSite?0:Desktop.FindVideoWindow();
        if(h==0 && (goal.Mode=="home" || q.Contains("youtube",StringComparison.OrdinalIgnoreCase)))
            h=await Task.Run(()=>Desktop.SelectVideoTab(token),token);
        token.ThrowIfCancellationRequested();
        bool launching=h==0;
        if(h==0){
            if(visibleOnly && !asksSite)return "I need the video page in view. I did not start a search.";
            if(goal.Mode is "index" or "listed" or "point" or "pause" or "resume" or "previous" or "other" or "next")
                return "I lost the YouTube window. I didn’t open another tab.";
            if(videoAt>0 && Now-videoAt<YouTubeWaitMs)return "YouTube is still opening. I won’t open another tab.";
            if(goal.Terms.Length>220 || goal.Terms.Any(char.IsControl))return "Please use a shorter video title.";
            var url=goal.Mode=="home" || visibleOnly?"https://www.youtube.com/":Desktop.TubeUrl(goal.Terms);
            videoAt=Now;
            bool slow=false;uint quiet=Desktop.LastInputAt();
            if(Intent.OpenSite?.Invoke(url,q)!=true)using(Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}
            // A browser that wasn't running can need far longer than one that was.
            Update("Opening YouTube…");
            while(Now-videoAt<YouTubeWaitMs){
                await Task.Delay(100,token);
                h=Desktop.FindVideoWindow();
                if(h!=0)break;
                if(!slow && Now-videoAt>4000){slow=true;Update("Your browser is still starting…");}
            }
            if(h==0)return "I asked your browser to open YouTube, but no YouTube window has appeared yet. I stopped waiting.";
            // Windows brings a new window to the front by itself, mostly at once.
            for(int i=0;i<9 && Desktop.Target(0)!=h;i++)await Task.Delay(50,token);
            // After a long wait the person may be typing somewhere else by now.
            if(slow && Desktop.Target(0)!=h && Desktop.LastInputAt()!=quiet)return "YouTube is open now, behind your window. I left it there because you went on with something else.";
        }
        token.ThrowIfCancellationRequested();
        if(Desktop.Target(h)!=h || !Live)Desktop.Focus(h);
        if(launching || goal.Mode=="home"){
            await TaskCheckpoint(token);
            if(!Desktop.VideoWindow(h) || Desktop.Target(0)!=h)return "I lost the active YouTube window.";
            var placement=await Task.Run(()=>Desktop.Place(h,Desktop.LaunchDisplay(q),token),token);
            if(goal.Mode=="home")return "YouTube is open. "+placement;
            if(goal.Mode=="pointed")return "YouTube is open. Which visible video should I click?";
        }
        previous=h;
        bool same=h==videoWindow && Now-videoAt<600000;
        if(!same){videoQueue=null;}
        videoWindow=h;videoAt=Now;
        videoTitleUntil=0;
        var remembered=videoQueue;
        if(goal.Mode=="home"){videoQueue=null;return "YouTube is open.";}
        var idle=Desktop.Measure();
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(32));
        var ct=deadline.Token;
        void Guard(){ct.ThrowIfCancellationRequested();idle.RequireUnchanged();}
        void Progress(string line)=>Dispatcher.BeginInvoke(()=>{if(!ct.IsCancellationRequested && !token.IsCancellationRequested && mode==2)Update(line);});
        try{
            var result=await Uncovered(h,ct,()=>Desktop.VideoTask(h,goal,point,Guard,Progress,ct,queue:remembered,ownInput:()=>idle=Desktop.Measure()));
            token.ThrowIfCancellationRequested();
            videoAt=Now;
            videoQueue=result.Queue;
            // Several videos could be meant. Name the best one and wait for a yes. "The second one" and a title still work.
            if(result.Id==null && result.Message.StartsWith("Do you mean ",StringComparison.Ordinal) && result.Queue is {Entries.Length:>0} list){
                var things=list.Entries.Take(10).Select(v=>new Candidate(Desktop.ShortTitle(v.Title),"",System.Drawing.Rectangle.Empty)).ToArray();
                AskPick(things,Enumerable.Range(0,things.Length).ToArray(),0,new ChoiceClues("",null,null,default),(n,ct,_)=>Playback(new VideoGoal("index","",n+1),"play video "+(n+1),h,null,ct));
                videoTitleUntil=Now+20000;
            }
            if(goal.Mode is "point" or "search" or "play" && result.Id==null && (result.Options!=null || result.Message.Contains("Which title")))videoTitleUntil=Now+20000;

            return result.Message;
        }catch(System.Windows.Automation.ElementNotAvailableException){
            return "The YouTube page changed. I stopped before acting on an old result.";
        }finally{deadline.Cancel();}
    }
}





