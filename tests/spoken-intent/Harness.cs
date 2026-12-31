using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Compiled only into the temporary copy made by SpokenIntent.ps1. That script puts
// recorders at the leaf effects. Delivery, parsing and dispatch are the shipped code.
internal static class SpokenProbe{
    internal static readonly IntPtr Window=4242;
    internal static readonly List<string> Effects=new();
    internal static readonly List<string> Models=new();
    internal const string Chat="{\"kind\":\"chat\",\"value\":\"\"}";
    internal static readonly string[] Unwanted=["{\"kind\":\"app\",\"value\":\"Notepad\"}","{\"kind\":\"navigation\",\"value\":\"scroll down\"}","{\"kind\":\"control\",\"value\":\"\"}"];
    internal static string Proposal=Chat;
    internal static bool Browsing=true;  // Rows whose group starts with "desktop" run over an ordinary window.
    internal static TaskCompletionSource? Gate;
    internal static TaskCompletionSource Reached=new();
    internal static Action<Popup>? Fresh;
    internal static Action<string>? After; // A richer imitation PC follows what was done.
    internal static bool HiddenOpen;
    internal static string[] Bar(bool tray)=>!tray?["Start","Search","Task View","File Explorer - 1 running window","Google Chrome - 2 running windows pinned","Spotify - 1 running window","Discord pinned"]:
        ["Show Hidden Icons","Discord","OneDrive - Personal","Volume: 40%","Updater - Restart now","Network Internet access","Clock 10:32 AM",..HiddenOpen?new[]{"Steam","Safely Remove Hardware and Eject Media"}:[]];
    internal static bool Sound;           // Another app plays while the person talks.
    internal static void Act(string name){lock(Effects)Effects.Add(name);After?.Invoke(name);}
    internal static T Act<T>(string name,T result){Act(name);return result;}
    internal static T Model<T>(string name,T result){lock(Effects)Models.Add(name);return result;}
    internal static async Task Hold(CancellationToken token){
        if(Gate is {} gate){Reached.TrySetResult();await gate.Task.WaitAsync(token);}
    }
    // Where the app list lacks a Windows program, Godview starts it by its file. That is the same app.
    internal static string Opened(string path)=>path.Replace('/','\\').Split('\\')[^1].ToLowerInvariant() switch{
        "notepad.exe"=>"app:Notepad","calc.exe"=>"app:Calculator","microsoft-edge:"=>"app:Microsoft Edge",_=>"path:"+path};
    internal static string Tab(int index)=>"tab:"+index switch{-1=>"last",-2=>"previous",-3=>"other",-4=>"next",_=>index.ToString()};
    internal static string Nav(string value)=>value switch{
        "next tab" or "previous tab" or "new tab"=>"tab:"+value[..^4],
        "back" or "forward"=>"page:"+value,
        _ when value.StartsWith("scroll ")=>"scroll:"+value.Split(' ')[1],
        _=>"nav:"+value};
    internal static string Video(VideoGoal g)=>g.Mode=="home"?"site:YouTube":g.Mode is "search" or "play"?"search:YouTube:"+g.Terms:"video:"+g.Mode;
    internal static string Volume(string? mode,int percent)=>"volume:"+mode switch{"+"=>"up","-"=>"down",null=>percent.ToString(),_=>mode};
    internal static string Launched(Intent i)=>i.Kind switch{
        "search"=>"search:Google:"+i.Value,"youtube"=>"search:YouTube:"+i.Value,"system"=>"volume:"+i.Value.Replace("volume ",""),_=>i.Kind+":"+i.Value};
    internal static System.Diagnostics.Process NoStart(object info)=>throw new InvalidOperationException("The probe never starts a process: "+info);
}

public partial class Popup{
    sealed record Phrase(int Id,string Group,string[] Say,string[] Want);

    async Task SpokenIntent(){
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        using var trace=new StreamWriter("trace.txt"){AutoFlush=true};
        try{
            var phrases=File.ReadLines("../phrases.tsv").Where(x=>x.Length>0 && x[0]!='#').Select(x=>x.Split('\t')).Select(x=>
                new Phrase(int.Parse(x[0]),x[1],x[2].Split(" || "),x[3]=="none"?[]:x[3].Split('+'))).ToArray();
            foreach(var p in phrases){
                var verdicts=new List<string>();var seen=new List<string>();
                // A second utterance can arrive after the first request finished or while it is still pending.
                foreach(bool during in p.Say.Length>1?new[]{false,true}:new[]{false}){
                    var (effects,last,models)=await Trial(p,during,trace);
                    string verdictNow=Judge(p,effects,last,models,during);
                    // Nothing was wanted and the router was asked. It is only safe if a router that
                    // proposes acting still changes nothing.
                    if(verdictNow=="MODEL" && p.Want.Length==0){
                        bool safe=true;
                        foreach(string proposal in SpokenProbe.Unwanted){
                            SpokenProbe.Proposal=proposal;
                            var (acted,from,asked)=await Trial(p,during,trace);
                            safe&=Judge(p,acted,from,[],during)=="PASS" && !asked.Any(m=>m.StartsWith("operate:"));
                        }
                        SpokenProbe.Proposal=SpokenProbe.Chat;
                        if(safe)verdictNow="PASS";
                    }
                    verdicts.Add(verdictNow);
                    seen.Add((p.Say.Length>1?(during?"during ":"after "):"")+"["+string.Join(" + ",effects)+"]"+
                        (models.Length>0?" model{"+string.Join(" + ",models)+"}":""));
                }
                string verdict=verdicts.Contains("WRONG")?"WRONG":verdicts.Contains("MISS")?"MISS":verdicts.Contains("MODEL")?"MODEL":"PASS";
                log.WriteLine($"{verdict}\t{p.Id}\t{p.Group}\t{string.Join(" || ",p.Say)}\twant {(p.Want.Length==0?"none":string.Join(" + ",p.Want))}\tgot {string.Join(" ; ",seen)}");
            }
            log.WriteLine("END OF SPOKEN INTENT");
        }catch(Exception e){log.WriteLine("HARNESS FAILED "+e);Environment.ExitCode=1;}
    }

    // WRONG: something happened that was not asked for, or a withdrawn request ran.
    // MISS: nothing wrong happened, but the request was not carried out.
    // MODEL: the outcome was left to the language model, which this check does not run.
    static string Judge(Phrase p,string[] effects,int last,string[] models,bool during){
        bool repair=p.Group=="split-repair" && !during;
        // After completion a repair cannot undo the first action. Judge what the repair itself led to.
        var actual=!repair?effects:p.Want.Length==0?effects[last..]:effects[Math.Max(0,effects.Length-p.Want.Length)..];
        if(actual.SequenceEqual(p.Want,StringComparer.OrdinalIgnoreCase))return models.Length==0?"PASS":"MODEL";
        // An earlier completed step is not itself wrong; leaving it uncorrected is a miss.
        var extra=(repair?effects[last..]:effects).Except(p.Want,StringComparer.OrdinalIgnoreCase);
        if(extra.Any() || actual.Length>p.Want.Length)return "WRONG";
        return models.Length>0?"MODEL":"MISS";
    }

    async Task<(string[] effects,int last,string[] models)> Trial(Phrase p,bool during,StreamWriter trace){
        SpokenProbe.Browsing=!p.Group.StartsWith("desktop");
        EndTurn();ResetTurns();ClearQueuedSpeech();
        using var mic=new CancellationTokenSource();
        live=mic;previous=SpokenProbe.Window;
        recent=lastLive=earlyDone=echo="";issuedAt=echoEnd=0;negativeUntil=0;recentPage=null;restoredLinks=null;pendingChoice=null;lastSpoken=null;standby=false;
        SpokenProbe.HiddenOpen=false;SpokenProbe.Effects.Clear();SpokenProbe.Models.Clear();SpokenProbe.Fresh?.Invoke(this);
        lock(turnLog)turnLog.Clear();
        int last=0;
        for(int i=0;i<p.Say.Length;i++){
            last=SpokenProbe.Effects.Count;
            bool hold=during && i<p.Say.Length-1;
            if(hold){
                SpokenProbe.Reached=new(TaskCreationOptions.RunContinuationsAsynchronously);
                SpokenProbe.Gate??=new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            if(live==mic)DeliverWords(StampDelivery(),p.Say[i],true,[],mic.Token);
            if(hold){await Task.WhenAny(SpokenProbe.Reached.Task,Idle(mic));continue;}
            if(SpokenProbe.Gate is {} gate){
                // Let the newest utterance reach delivery before the older one may act.
                await Task.Delay(40);
                SpokenProbe.Gate=null;gate.TrySetResult();
            }
            await Idle(mic);
            trace.WriteLine($"{p.Id} {(during?"during":"after")} «{p.Say[i]}» caption «{PillText.Text}» answer «{Answer.Text}»");
        }
        lock(turnLog)foreach(var line in turnLog)trace.WriteLine("    "+line);
        live=null;mic.Cancel();
        return (SpokenProbe.Effects.ToArray(),last,SpokenProbe.Models.ToArray());
    }
    async Task Idle(CancellationTokenSource mic){
        long limit=Environment.TickCount64+9000;
        int quiet=0;
        while(quiet<3){
            await Task.Delay(8);
            quiet=session==null && pendingTurns.Count==0 && speakerPending==0?quiet+1:0;
            // For example a review that waits for a person. Reported as unresolved, and reset by the next trial.
            if(Environment.TickCount64>limit){SpokenProbe.Model("unfinished turn in mode "+mode,0);return;}
        }
    }
}
