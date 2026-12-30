using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

public static partial class Desktop{
    // Reads every display with local Windows text recognition. Nothing is kept or sent.
    internal static async Task<bool?> WordsVisible(string label,CancellationToken token){
        var reads=await Task.WhenAll(Monitors().Select(m=>DetailReader.ReadDisplay(m.Bounds.Size,
            g=>g.CopyFromScreen(m.Bounds.Location,Point.Empty,m.Bounds.Size),label,token))).ConfigureAwait(false);
        if(reads.Any(r=>r.X>=0 || r.X==-2))return true;
        // -3 means two text sizes disagreed about a number.
        return reads.Any(r=>r.X==-3)?null:false;
    }
}

// Dispatcher-owned. Watches exist only after an explicit request, only in memory,
// and end when found, when stopped, after four hours or when the app closes.
public partial class Popup{
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h,out uint mode);
    [DllImport("user32.dll")] static extern bool EnumWindows(OwnWindow each,IntPtr extra);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    delegate bool OwnWindow(IntPtr h,IntPtr extra);
    const int WatchLimit=3;
    readonly Dictionary<ScreenWatch,CancellationTokenSource> watches=new();
    readonly SemaphoreSlim watchReading=new(1);
    Forms.ToolStripItem? watchMenu;
    bool watchCleanup;
    DateTimeOffset watchQuiet;
    bool WatchMustWait=>session!=null || standby || modal;

    string? WatchTurn(string request){
        string text=Actions.CommandText(request);
        switch(ScreenWatchRequest.Command(text)){
            case "stop":
                if(StopWatches())return "I stopped watching the screen.";
                // With no watch running, "stop watching" can be about a video.
                return Regex.IsMatch(text,@"(?i)^stop watching\W*$")?null:"I’m not watching the screen.";
            case "list":return watches.Count==0?"I’m not watching the screen.":"Watching for "+string.Join(", ",watches.Keys.Select(w=>"“"+w.Request.Label+"”"))+". Say “stop watching” to end.";
        }
        var (wanted,problem)=ScreenWatchRequest.Parse(text);
        if(wanted==null)return problem;
        if(!DisplayPhrase.Searchable(DisplayPhrase.Key(wanted.Label)))return "Which exact words should I watch for?";
        if(watches.Count>=WatchLimit)return "I’m already watching for three things. Say “stop watching” first.";
        var watch=new ScreenWatch(wanted,DateTimeOffset.UtcNow);
        var source=new CancellationTokenSource();
        watches[watch]=source;
        if(!watchCleanup){watchCleanup=true;Closed+=(_,_)=>StopWatches();}
        ShowWatchState();
        _=Watch(watch,source);
        return $"I’ll check every {ScreenWatch.Span(wanted.Every)} and tell you when “{wanted.Label}” {(wanted.Gone?"goes away":"appears")}. This continues with the mic off. Say “stop watching” to end.";
    }

    bool StopWatches(){
        bool any=watches.Count>0;
        foreach(var source in watches.Values.ToArray())source.Cancel();
        watches.Clear();ShowWatchState();
        return any;
    }

    void ShowWatchState(){
        if(tray?.ContextMenuStrip is not {} menu)return;
        if(watchMenu==null)menu.Items.Insert(0,watchMenu=new Forms.ToolStripMenuItem("Stop watching the screen",null,(_,_)=>StopWatches()));
        watchMenu.Visible=watches.Count>0;
        tray.Text=watches.Count>0?"Godview · watching the screen":"Godview";
    }

    // The window, guides, labels and tips can all show the watched words. Glow is always hidden from capture.
    List<IntPtr> OwnExposed(){
        var found=new List<IntPtr>();
        EnumWindows((h,_)=>{
            GetWindowThreadProcessId(h,out int pid);
            if(pid==Environment.ProcessId && (h==handle || IsWindowVisible(h)) && GetWindowDisplayAffinity(h,out uint mode) && mode==0)found.Add(h);
            return true;
        },IntPtr.Zero);
        return found;
    }

    async Task<bool?> ReadForWatch(string label,CancellationToken token){
        await watchReading.WaitAsync(token);
        // Godview may be showing the same words. Hide it from this capture only.
        var concealed=new List<IntPtr>();
        try{
            foreach(var h in OwnExposed()){
                if(SetWindowDisplayAffinity(h,0x11))concealed.Add(h);
                else if(IsWindowVisible(h))return null;
            }
            await Task.Delay(80,token);
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(8));
            var seen=await Task.Run(()=>Desktop.WordsVisible(label,limit.Token),limit.Token).WaitAsync(limit.Token);
            // A tip or label that opened meanwhile may be what was read.
            return seen==true && OwnExposed().Exists(IsWindowVisible)?null:seen;
        }
        // A locked PC, a display change or a slow reader is retried at the next check.
        catch(Exception) when(!token.IsCancellationRequested){return null;}
        finally{
            foreach(var h in concealed)SetWindowDisplayAffinity(h,0);
            watchReading.Release();
        }
    }

    async Task Watch(ScreenWatch watch,CancellationTokenSource source){
        var token=source.Token;
        try{
            var wait=TimeSpan.FromSeconds(1);
            while(true){
                await Task.Delay(wait,token);
                bool expired=DateTimeOffset.UtcNow>=watch.Ends;
                bool? seen=null;
                if(!expired){
                    // Never compete with a task, a review or standby, or read our own notification.
                    if(WatchMustWait || DateTimeOffset.UtcNow<watchQuiet){wait=TimeSpan.FromSeconds(3);continue;}
                    seen=await ReadForWatch(watch.Request.Label,token);
                    token.ThrowIfCancellationRequested();
                    // Work that began during the reading comes first. Look again afterwards.
                    if(WatchMustWait){wait=TimeSpan.FromSeconds(3);continue;}
                }
                var result=watch.Observe(seen,DateTimeOffset.UtcNow);
                if(result==WatchResult.Waiting){
                    if(watch.Unread==3)TellWatch("I can’t read the screen right now. I’ll keep trying.");
                    wait=watch.Request.Every;continue;
                }
                watches.Remove(watch);ShowWatchState();
                TellWatch(watch.Message(result));
                return;
            }
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}
        finally{
            if(watches.Remove(watch))ShowWatchState();
            source.Dispose();
        }
    }

    void TellWatch(string message){
        if(IsVisible && !WatchMustWait)Caption(message);
        watchQuiet=DateTimeOffset.UtcNow+TimeSpan.FromSeconds(12);
        tray?.ShowBalloonTip(6000,"Godview",message,Forms.ToolTipIcon.Info);
    }
}
