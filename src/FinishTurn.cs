using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup{
    // The task log keeps the result and the time it took, never the words.
    async Task<string> FinishTask(HonestFinish finish,string claim,int traceId,CancellationToken token){
        long start=Stopwatch.GetTimestamp();
        if(finish.Disk() is {} asked)
            try{finish.OnDisk(asked,await Task.Run(()=>DiskProof.Look(asked,DocumentFolders(),DownloadFolder()),token).WaitAsync(TimeSpan.FromMilliseconds(250),token));}
            catch(TimeoutException){} // A slow drive proves nothing.
        var ending=finish.Say(claim);var proof=ending.Proof;
        Flow(traceId,$"finish {proof.ToString().ToLowerInvariant()} · {finish.Count} steps · {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F1} ms");
        // Task history says "Reported complete" only for a result that was seen.
        if(proof==Proof.Seen)HistoryComplete(traceId);
        lastEnding=ending;
        return ending.Line;
    }
    Ending? lastEnding;
    // The note belongs to this one answer. It is shown but not spoken.
    string WithNote(string answer){
        var ending=lastEnding;lastEnding=null;
        return ending!=null && ending.Line==answer?ending.Shown:answer;
    }
    static string DownloadFolder()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    static string[] DocumentFolders()=>[Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),DownloadFolder(),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)];

    // Runs after the action. Setting the volume and copying already fail when they don't work.
    static async Task<string> LocalResult(Reply local,IntPtr target,CancellationToken token){
        if(local.Button=="Set volume")return Actions.Volume.Read().Text;
        bool? reached=null;
        if(local.Button is "Minimize" or "Maximize" or "Restore")
            for(int i=0;i<20 && (reached=Desktop.InState(target,local.Button))==false;i++)await Task.Delay(15,token);
        return HonestFinish.Local(local.Button,local.Text,reached);
    }
}
