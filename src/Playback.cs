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
            if(videoAt>0 && Now-videoAt<11000)return "YouTube is still opening. I won’t open another tab.";
            if(goal.Terms.Length>220 || goal.Terms.Any(char.IsControl))return "Please use a shorter video title.";
            var url=goal.Mode=="home" || visibleOnly?"https://www.youtube.com/":Desktop.TubeUrl(goal.Terms);
            videoAt=Now;
            if(Intent.OpenSite?.Invoke(url,q)!=true)using(Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}
            for(int i=0;i<50;i++){
                await Task.Delay(220,token);
                h=Desktop.FindVideoWindow();
                if(h!=0)break;
            }
            if(h==0)return "I couldn’t verify the YouTube tab. I stopped.";
            await Task.Delay(450,token);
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





