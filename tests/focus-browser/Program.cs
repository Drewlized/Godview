using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

// Run only on disposable GitHub-hosted machines. Never attach to an existing
// profile or use a debugging port. Each local page reports its own observations.
internal static class Smoke {
    delegate Task<string?> Command(string words,nint previous,Func<string[],Task<int>> choose,CancellationToken token);
    static Command invoke=null!;
    static string origin="";
    record State(int Serial,bool Visible,int Clicks,int Typed,bool Scrolled,bool ChangedTitle){
        internal bool Untouched=>Clicks==0 && Typed==0 && !Scrolled;
        public override string ToString()=>$"{(Visible?"visible":"hidden")},clicks={Clicks},draft={(Typed==0?"empty":Typed==1?"expected":"other")},scroll={(Scrolled?"down":"top")}"+(ChangedTitle?",counter=6":"");
    }
    static readonly ConcurrentDictionary<string,State> reports=new();
    static string Page(string title)=>$$"""
        <!doctype html><html lang="en"><meta charset="utf-8"><title>{{(title=="Song"?"(4) Song - YouTube":title)}}</title>
        <style>body{height:450vh;margin:3em}button,input{padding:1em;margin:1em;font-size:18px}</style>
        <button id="demo">Demo</button><input id="draft" aria-label="Draft" autocomplete="off">
        <button id="details">Details</button>
        <p>Test scrolling area</p>
        <script>
        const draft=document.querySelector("#draft");
        let clicks=0, last="";
        function report(){
          const typed=draft.value===""?0:draft.value==="violet"?1:2;
          const changed=document.title==="Song - YouTube (6)";
          const state=[!document.hidden,clicks,typed,scrollY>0,changed].join("/");
          if(state===last)return;
          last=state;
          const serial=Number(sessionStorage.sequence||0)+1;
          sessionStorage.sequence=serial;
          const path=location.pathname+"/state/"+serial+"/"+state;
          fetch(path,{cache:"no-store",keepalive:true});
        }
        document.querySelector("#demo").onclick=()=>{clicks++;report()};
        document.querySelector("#details").onclick=()=>location.assign("Details");
        draft.oninput=report;
        // UI Automation can assign a value without a DOM input event.
        setInterval(report,150);
        document.addEventListener("visibilitychange",()=>{
          if(document.hidden && clicks===1 && location.pathname.endsWith("/Song"))
            document.title="Song - YouTube (6)";
          report();
        });
        window.addEventListener("pageshow",()=>{last="";report()});
        window.addEventListener("scroll",report);
        report();
        </script></html>
        """;

    static async Task<int> Main(string[] args){
        string? Env(string name)=>Environment.GetEnvironmentVariable(name);
        if(Env("GITHUB_ACTIONS")!="true" || Env("FOCUS_RUNNER")!="github-hosted" ||
            Env("RUNNER_OS")!="Windows" || !OperatingSystem.IsWindowsVersionAtLeast(10,0,26100) || !Environment.UserInteractive)
            throw new InvalidOperationException("Only a disposable GitHub-hosted Windows runner may run this test.");
        var desktop=Assembly.LoadFrom(Path.GetFullPath(args.Single())).GetType("DrewOrbit.Desktop",true)!;
        invoke=desktop.GetMethod("FocusRequest",BindingFlags.NonPublic|BindingFlags.Static)!.CreateDelegate<Command>();
        var builder=WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var web=builder.Build();
        web.MapGet("/{run}/{tab}",(string run,string tab)=>tab is "Alpha" or "Beta" or "Song" or "Details" ?
            Results.Content(Page(tab),"text/html"):Results.NotFound());
        web.MapGet("/{run}/{tab}/state/{seq:int}/{visible:bool}/{clicks:int}/{typed:int}/{scrolled:bool}/{changed:bool}",
            (string run,string tab,int seq,bool visible,int clicks,int typed,bool scrolled,bool changed)=>{
                var update=new State(seq,visible,clicks,typed,scrolled,changed);
                reports.AddOrUpdate(run+"/"+tab,update,(_,old)=>seq>old.Serial?update:old);
                return Results.NoContent();
            });
        await web.StartAsync();origin=web.Urls.Single();
        int failed=0;
        string[] scenarios=["Chrome","Edge","Chrome counters","Edge counters","Chrome history","Edge history","ambiguity"];
        foreach(string brand in scenarios){
            try{
                if(brand=="ambiguity")await Ambiguous();
                else if(brand.EndsWith(" counters"))await Counters(brand.Split(' ')[0]);
                else if(brand.EndsWith(" history"))await History(brand.Split(' ')[0]);
                else await Exercise(brand);
            }catch(Exception ex){
                failed++;
                Console.WriteLine($"FAIL {brand}: {ex.GetType().Name} {ex.Message}");
            }
        }
        await web.StopAsync();
        Console.WriteLine($"Browser scenarios {scenarios.Length-failed}/{scenarios.Length} passed");
        return failed;
    }
    sealed class Client : IDisposable {
        readonly Process process;
        readonly string id=Guid.NewGuid().ToString("N");
        internal readonly string Brand;
        readonly string first;
        internal Client(string brand,string first="Alpha"){
            Brand=brand;
            this.first=first;
            string exe=brand=="Chrome"?@"Google\Chrome\Application\chrome.exe":@"Microsoft\Edge\Application\msedge.exe";
            string path=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}
                .Select(f=>Path.Combine(Environment.GetFolderPath(f),exe)).FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException(brand+" is missing.");
            var profile=Directory.CreateTempSubdirectory("gv-browser-");
            var start=new ProcessStartInfo(path){UseShellExecute=false};
            foreach(var arg in new[]{"--user-data-dir="+profile.FullName,"--no-first-run","--no-default-browser-check",
                "--disable-sync","--disable-background-networking","--disable-background-mode","--disable-extensions",
                "--disable-features=msEdgeFirstRunExperience,msEdgeWelcomePage","--force-renderer-accessibility=complete",
                "--new-window",origin+"/"+id+"/"+first,origin+"/"+id+"/Beta"})start.ArgumentList.Add(arg);
            process=Process.Start(start)??throw new Exception("Browser did not start");
        }
        internal nint Window{get{process.Refresh();return process.MainWindowHandle;}}
        internal State? First=>reports.TryGetValue(id+"/"+first,out var a)?a:null;
        internal State? Beta=>reports.TryGetValue(id+"/Beta",out var b)?b:null;
        internal State? Details=>reports.TryGetValue(id+"/Details",out var d)?d:null;
        string Snapshot=>$"{first}={First?.ToString()??"missing"} Beta={Beta?.ToString()??"missing"}"+(Details==null?"":$" Details={Details}");
        internal async Task Ready(){
            await Wait(()=>Window!=0 && First!=null && Beta!=null,"both fixture tabs loaded",25);
            await Task.Delay(750);
        }
        internal async Task Wait(Func<bool> observed,string name,int seconds=6){
            var timer=Stopwatch.StartNew();
            while(timer.Elapsed.TotalSeconds<seconds && !process.HasExited){
                if(observed()){await Task.Delay(200);if(observed()){Console.WriteLine($"PASS {Brand} {name} | {Snapshot}");return;}}
                await Task.Delay(100);
            }
            throw new Exception($"{name} after {timer.ElapsedMilliseconds}ms | exited={process.HasExited} | {Snapshot}");
        }
        internal async Task Act(string words,bool? pickChrome=null){
            int prompts=0;
            bool valid=true;
            string choice="none";
            Task<int> Choose(string[] options){
                prompts++;
                int chrome=Array.FindIndex(options,o=>o.Contains("Chrome",StringComparison.OrdinalIgnoreCase));
                int edge=Array.FindIndex(options,o=>o.Contains("Edge",StringComparison.OrdinalIgnoreCase));
                valid=valid && options.Length==2 && chrome>=0 && edge>=0 && chrome!=edge;
                choice=valid?(pickChrome==true?"Chrome":"cancel"):"unexpected";
                return Task.FromResult(pickChrome==true && valid?chrome:-1);
            }
            nint h=Window;
            if(h==0)throw new Exception("Lost the fixture window");
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var elapsed=Stopwatch.StartNew();
            string result="interrupted";
            try{
                var reply=await Task.Run(()=>invoke(words,h,Choose,timeout.Token)).WaitAsync(TimeSpan.FromSeconds(18));
                // Never print a real window title, a URL, or typed text in CI.
                result=reply switch{
                    null=>"unhandled",
                    "The window list didn't respond in time."=>"scan timeout",
                    "I couldn't find that window or tab."=>"target missing",
                    "No other visible window is available."=>"no previous window",
                    "The target changed or wasn't ready, so I stopped."=>"target changed",
                    "I couldn't identify one editable field in that window."=>"ambiguous field",
                    "No scrollable area is visible."=>"no scroll area",
                    "I couldn't find that control in the selected window."=>"control missing",
                    _ when reply.StartsWith("Switched to ")=>"switched",
                    _ when reply.EndsWith('?')=>"question",
                    _=>"reply"
                };
            }
            catch(OperationCanceledException) when(pickChrome==false && !timeout.IsCancellationRequested){}
            finally{
                Console.WriteLine($"CASE {Brand} {words} | {elapsed.ElapsedMilliseconds}ms result={result} prompts={prompts} choice={choice}");
            }
            if(!valid || prompts!=(pickChrome.HasValue?1:0))throw new Exception($"Unexpected choices for {words}: {prompts}");
        }
        public void Dispose(){
            try{if(!process.HasExited){process.Kill(entireProcessTree:true);process.WaitForExit(5000);}}
            finally{process.Dispose();}
        }
    }
    static async Task Exercise(string brand){
        using var app=new Client(brand);await app.Ready();
        if(app.Beta?.Visible!=true)await app.Act("switch to Beta");
        await app.Wait(()=>app.Beta is {Visible:true,Untouched:true} && app.First is {Visible:false,Untouched:true},"start on Beta");
        await app.Act("in Alpha, click Demo");
        await app.Wait(()=>app.First is {Visible:true,Clicks:1,Typed:0,Scrolled:false} && app.Beta is {Visible:false,Untouched:true},"inactive Alpha click");
        await app.Act("in Alpha, type violet");
        await app.Wait(()=>app.First is {Visible:true,Clicks:1,Typed:1,Scrolled:false} && app.Beta is {Visible:false,Untouched:true},"active Alpha Draft input");
        await app.Act("in Alpha, scroll down");
        await app.Wait(()=>app.First is {Visible:true,Clicks:1,Typed:1,Scrolled:true} && app.Beta is {Visible:false,Untouched:true},"Alpha scrolled");
        await app.Act("switch to Beta");
        await app.Wait(()=>app.Beta is {Visible:true,Untouched:true} && app.First is {Visible:false},"switched to untouched Beta");
        await app.Act("the other tab");
        await app.Wait(()=>app.First is {Visible:true,Clicks:1,Typed:1,Scrolled:true} && app.Beta is {Visible:false,Untouched:true},"returned to Alpha");
    }
    static async Task Counters(string brand){
        using var app=new Client(brand,"Song");await app.Ready();
        if(app.Beta?.Visible!=true)await app.Act("switch to Beta");
        await app.Wait(()=>app.Beta?.Visible==true && app.First is {Visible:false,ChangedTitle:false},"counter starts at (4)");
        await app.Act("in YouTube, click Demo");
        await app.Wait(()=>app.First is {Visible:true,Clicks:1} && app.Beta?.Untouched==true,"selected (4) Song - YouTube");
        await app.Act("switch to Beta");
        await app.Wait(()=>app.First is {Visible:false,ChangedTitle:true} && app.Beta?.Visible==true,"hidden tab changed to Song - YouTube (6)");
        await app.Act("the other tab");
        await app.Wait(()=>app.First is {Visible:true,Clicks:1,ChangedTitle:true} && app.Beta is {Visible:false,Untouched:true},"restored previous tab despite counter change");
    }
    static async Task History(string brand){
        using var app=new Client(brand);await app.Ready();
        if(app.Beta?.Visible!=true)await app.Act("switch to Beta");
        await app.Wait(()=>app.Beta?.Visible==true && app.First?.Visible==false,"history starts on Beta");
        int before=app.Beta!.Serial;
        await app.Act("in Beta, click Details");
        await app.Wait(()=>app.Details?.Visible==true && app.Beta?.Visible==false && app.First?.Visible==false,"opened Details in Beta");
        await app.Act("go back");
        await app.Wait(()=>app.Beta is {Visible:true,Untouched:true} beta && beta.Serial>before &&
            app.Details?.Visible==false && app.First is {Visible:false,Untouched:true},"Back restored previous page in the same tab");
    }
    static async Task Ambiguous(){
        using var edge=new Client("Edge");await edge.Ready();
        using var chrome=new Client("Chrome");await chrome.Ready();
        await chrome.Act("in Alpha, click Demo",false);
        await chrome.Wait(()=>edge.First?.Untouched==true && chrome.First?.Untouched==true,"cancel Chrome or Edge");
        await chrome.Act("in Alpha, click Demo",true);
        await chrome.Wait(()=>chrome.First is {Visible:true,Clicks:1,Typed:0,Scrolled:false} && edge.First?.Untouched==true &&
            chrome.Beta?.Untouched==true && edge.Beta?.Untouched==true,"one Chrome or Edge choice acts only on Chrome");
        await chrome.Act("click Demo");
        await chrome.Wait(()=>chrome.First is {Visible:true,Clicks:2} && edge.First?.Untouched==true &&
            chrome.Beta?.Untouched==true && edge.Beta?.Untouched==true,"front Demo wins without a question");
    }
}
