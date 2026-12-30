using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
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
    const int WatchLimit=3;
    readonly Dictionary<ScreenWatch,CancellationTokenSource> watches=new();
    readonly SemaphoreSlim watchReading=new(1);
    Forms.ToolStripItem? watchMenu;
    bool watchCleanup;

    string? WatchTurn(string request){
        string text=Actions.CommandText(request);
        switch(ScreenWatchRequest.Command(text)){
            case "stop":return StopWatches()?"I stopped watching the screen.":"I’m not watching the screen.";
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
        foreach(var source in watches.Values)source.Cancel();
        watches.Clear();ShowWatchState();
        return any;
    }

    void ShowWatchState(){
        if(tray?.ContextMenuStrip is not {} menu)return;
        if(watchMenu==null)menu.Items.Insert(0,watchMenu=new Forms.ToolStripMenuItem("Stop watching the screen",null,(_,_)=>StopWatches()));
        watchMenu.Visible=watches.Count>0;
        tray.Text=watches.Count>0?"Godview · watching the screen":"Godview";
    }

    async Task<bool?> ReadForWatch(string label,CancellationToken token){
        await watchReading.WaitAsync(token);
        // Godview may be showing the same words. Hide it from this capture only.
        bool hiddenFromCapture=false;
        try{
            if(IsVisible){
                hiddenFromCapture=SetWindowDisplayAffinity(handle,0x11);
                if(!hiddenFromCapture)return null;
                await Task.Delay(80,token);
            }
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(8));
            return await Task.Run(()=>Desktop.WordsVisible(label,limit.Token),limit.Token).WaitAsync(limit.Token);
        }
        // A locked PC, a display change or a slow reader is retried at the next check.
        catch(Exception) when(!token.IsCancellationRequested){return null;}
        finally{
            if(hiddenFromCapture)SetWindowDisplayAffinity(handle,0);
            watchReading.Release();
        }
    }

    async Task Watch(ScreenWatch watch,CancellationTokenSource source){
        var token=source.Token;
        try{
            var wait=TimeSpan.FromSeconds(1);
            while(true){
                await Task.Delay(wait,token);
                // Never compete with a task, a review or standby.
                if(session!=null || standby || modal){
                    if(DateTimeOffset.UtcNow<watch.Ends){wait=TimeSpan.FromSeconds(3);continue;}
                }
                var seen=DateTimeOffset.UtcNow<watch.Ends?await ReadForWatch(watch.Request.Label,token):null;
                token.ThrowIfCancellationRequested();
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
        if(IsVisible)Caption(message);
        tray?.ShowBalloonTip(6000,"Godview",message,Forms.ToolTipIcon.Info);
    }
}
