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
    record State(int Serial,bool Visible,int Clicks,int Typed,bool Scrolled){
        internal bool Untouched=>Clicks==0 && Typed==0 && !Scrolled;
        public override string ToString()=>$"{(Visible?"visible":"hidden")},clicks={Clicks},draft={(Typed==0?"empty":Typed==1?"expected":"other")},scroll={(Scrolled?"down":"top")}";
    }
    static readonly ConcurrentDictionary<string,State> reports=new();
    static string Page(string title)=>$$"""
        <!doctype html><html lang="en"><meta charset="utf-8"><title>{{title}}</title>
        <style>body{height:450vh;margin:3em}button,input{padding:1em;margin:1em;font-size:18px}</style>
        <button id="demo">Demo</button><input id="draft" aria-label="Draft" autocomplete="off">
        <p>Test scrolling area</p>
        <script>
        const draft=document.querySelector("#draft");
        let clicks=0, serial=0, last="";
        function report(){
          const typed=draft.value===""?0:draft.value==="violet"?1:2;
          const state=[document.hidden,clicks,typed,scrollY>0].join("/");
          if(state===last)return;
          last=state;
          const path=location.pathname+"/state/"+(++serial)+"/"+(!document.hidden)+"/"+clicks+"/"+typed+"/"+(scrollY>0);
          fetch(path,{cache:"no-store"});
        }
        document.querySelector("#demo").onclick=()=>{clicks++;report()};
        draft.oninput=report;
        // UI Automation can assign a value without a DOM input event.
        setInterval(report,150);
        document.addEventListener("visibilitychange",report);
        window.addEventListener("scroll",report);
        report();
        </script></html>
        """;

    static async Task<int> Main(string[] args){
        string? Env(string name)=>Environment.GetEnvironmentVariable(name);
        if(Env("GITHUB_ACTIONS")!="true" || Env("FOCUS_RUNNER")!="github-hosted" ||
            Env("RUNNER_OS")!="Windows" || Env("ImageOS")!="win25" || !Environment.UserInteractive)
            throw new InvalidOperationException("Only a disposable GitHub-hosted Windows runner may run this test.");
        var desktop=Assembly.LoadFrom(Path.GetFullPath(args.Single())).GetType("DrewOrbit.Desktop",true)!;
        invoke=desktop.GetMethod("FocusRequest",BindingFlags.NonPublic|BindingFlags.Static)!.CreateDelegate<Command>();
        var builder=WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var web=builder.Build();
        web.MapGet("/{run}/{tab}",(string run,string tab)=>tab is "Alpha" or "Beta" ?
            Results.Content(Page(tab),"text/html"):Results.NotFound());
        web.MapGet("/{run}/{tab}/state/{seq:int}/{visible:bool}/{clicks:int}/{typed:int}/{scrolled:bool}",
            (string run,string tab,int seq,bool visible,int clicks,int typed,bool scrolled)=>{
                var update=new State(seq,visible,clicks,typed,scrolled);
                reports.AddOrUpdate(run+"/"+tab,update,(_,old)=>seq>old.Serial?update:old);
                return Results.NoContent();
            });
        await web.StartAsync();origin=web.Urls.Single();
        int failed=0;
        foreach(string brand in new[]{"Chrome","Edge","ambiguity"}){
            try{
                if(brand=="ambiguity")await Ambiguous();else await Exercise(brand);
            }catch(Exception ex){
                failed++;
                Console.WriteLine($"FAIL {brand}: {ex.GetType().Name} {ex.Message}");
            }
        }
        await web.StopAsync();
        Console.WriteLine($"Browser scenarios {3-failed}/3 passed");
        return failed;
    }
    sealed class Client : IDisposable {
        readonly Process process;
        readonly string id=Guid.NewGuid().ToString("N");
        internal readonly string Brand;
        internal Client(string brand){
            Brand=brand;
            string exe=brand=="Chrome"?@"Google\Chrome\Application\chrome.exe":@"Microsoft\Edge\Application\msedge.exe";
            string path=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}
                .Select(f=>Path.Combine(Environment.GetFolderPath(f),exe)).FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException(brand+" is missing.");
            var profile=Directory.CreateTempSubdirectory("gv-browser-");
            var start=new ProcessStartInfo(path){UseShellExecute=false};
            foreach(var arg in new[]{"--user-data-dir="+profile.FullName,"--no-first-run","--no-default-browser-check",
                "--disable-sync","--disable-background-networking","--disable-background-mode","--disable-extensions",
                "--disable-features=msEdgeFirstRunExperience,msEdgeWelcomePage","--force-renderer-accessibility=complete",
                "--new-window",origin+"/"+id+"/Alpha",origin+"/"+id+"/Beta"})start.ArgumentList.Add(arg);
            process=Process.Start(start)??throw new Exception("Browser did not start");
        }
        internal nint Window{get{process.Refresh();return process.MainWindowHandle;}}
        internal State? Alpha=>reports.TryGetValue(id+"/Alpha",out var a)?a:null;
        internal State? Beta=>reports.TryGetValue(id+"/Beta",out var b)?b:null;
        string Snapshot=>$"Alpha={Alpha?.ToString()??"missing"} Beta={Beta?.ToString()??"missing"}";
        internal async Task Ready(){
            await Wait(()=>Window!=0 && Alpha!=null && Beta!=null,"both fixture tabs loaded",25);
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
        await app.Wait(()=>app.Beta is {Visible:true,Untouched:true} && app.Alpha is {Visible:false,Untouched:true},"start on Beta");
        await app.Act("in Alpha, click Demo");
        await app.Wait(()=>app.Alpha is {Visible:true,Clicks:1,Typed:0,Scrolled:false} && app.Beta is {Visible:false,Untouched:true},"inactive Alpha click");
        await app.Act("in Alpha, type violet");
        await app.Wait(()=>app.Alpha is {Visible:true,Clicks:1,Typed:1,Scrolled:false} && app.Beta is {Visible:false,Untouched:true},"active Alpha Draft input");
        await app.Act("in Alpha, scroll down");
        await app.Wait(()=>app.Alpha is {Visible:true,Clicks:1,Typed:1,Scrolled:true} && app.Beta is {Visible:false,Untouched:true},"Alpha scrolled");
        await app.Act("switch to Beta");
        await app.Wait(()=>app.Beta is {Visible:true,Untouched:true} && app.Alpha is {Visible:false},"switched to untouched Beta");
        await app.Act("go back");
        await app.Wait(()=>app.Alpha is {Visible:true,Clicks:1,Typed:1,Scrolled:true} && app.Beta is {Visible:false,Untouched:true},"returned to Alpha");
    }
    static async Task Ambiguous(){
        using var edge=new Client("Edge");await edge.Ready();
        using var chrome=new Client("Chrome");await chrome.Ready();
        await chrome.Act("in Alpha, click Demo",false);
        await chrome.Wait(()=>edge.Alpha?.Untouched==true && chrome.Alpha?.Untouched==true,"cancel Chrome or Edge");
        await chrome.Act("in Alpha, click Demo",true);
        await chrome.Wait(()=>chrome.Alpha is {Visible:true,Clicks:1,Typed:0,Scrolled:false} && edge.Alpha?.Untouched==true &&
            chrome.Beta?.Untouched==true && edge.Beta?.Untouched==true,"one Chrome or Edge choice acts only on Chrome");
    }
}
