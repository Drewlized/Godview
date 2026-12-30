using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Copied into a test build by AppPagesTrial.ps1. Only made-up apps on a throwaway computer.
internal static class AppPagesTrial
{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    delegate bool Each(nint h,nint state);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint state);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    static readonly string Out=Environment.GetEnvironmentVariable("APP_TRIAL_OUT")!;
    static int failed;
    static void Log(string text)=>File.AppendAllText("verification.txt",text+Environment.NewLine);
    static bool Check(bool ok,string what,string seen=""){if(!ok)failed++;Log((ok?"PASS ":"FAIL ")+what+(seen==""?"":" · "+seen));return ok;}
    static bool Until(Func<bool> done,int limit){for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<limit;Thread.Sleep(20))if(done())return true;return done();}
    static string[] Said(string name){try{return File.ReadAllLines(Path.Combine(Out,name+".log"));}catch(IOException){return [];}}
    static nint[] Shown(string process){
        var found=new List<nint>();
        var ids=Process.GetProcessesByName(process).Select(p=>{using(p)return (uint)p.Id;}).ToHashSet();
        EnumWindows((h,_)=>{GetWindowThreadProcessId(h,out uint pid);if(ids.Contains(pid) && IsWindowVisible(h) && Desktop.Name(h).Length>0)found.Add(h);return true;},0);
        return found.ToArray();
    }
    static nint Window(string process,int limit=20000)=>Until(()=>Shown(process).Length>0,limit)?Shown(process)[0]:0;
    static bool Front(nint h){for(int i=0;i<10 && Desktop.Target(0)!=h;i++){try{Desktop.BringForTrial(h);}catch(InvalidOperationException){}Thread.Sleep(100);}return Desktop.Target(0)==h;}
    static string? Number(string view,string label)=>Regex.Match(view,@"(?m)^(\d+) \w+ "+Regex.Escape(label)+@"(?: \[|\s*$)") is {Success:true} m?m.Groups[1].Value:null;
    static void Part(string name,Action work){try{work();}catch(Exception e){Check(false,name,e.GetType().Name+": "+e.Message);}}

    [STAThread]
    static void Main(){
        try{
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
            Task.Run(Run).GetAwaiter().GetResult();
            Log(failed==0?"PASS app pages trial":"FAIL "+failed+" checks");
        }catch(Exception e){Log("FAIL "+e);}
        Environment.ExitCode=failed==0?0:1;
    }
    static void Run(){
        // The Start menu needs a moment before it lists new entries.
        Part("Start menu",()=>{
            foreach(string app in new[]{"Discord","Spotify","OBS Studio","Steam"})Check(Apps.Has(app),"1 "+app+" is found");
        });
        nint discord=0,spotify=0;
        Part("Discord",()=>{
            Apps.Open("Discord");
            discord=Window("Discord");
            Check(discord!=0 && Said("starter").SequenceEqual(["--processStart Discord.exe"]),"2 Discord starts through its own starter",string.Join(" | ",Said("starter")));
            Check(Desktop.PageApp(discord),"3 Its window counts as a web page");
            var time=Stopwatch.StartNew();
            string first=Desktop.Inspect(discord);
            long took=time.ElapsedMilliseconds;
            Check(Number(first,"Join lounge")!=null,"4 The first read already has the buttons",$"{took} ms, {Regex.Matches(first,@"(?m)^\d+ ").Count} listed");
            Check(first.Contains("2 controls here have no name"),"5 The two buttons without a name are mentioned",Regex.Match(first,@"\d+ controls? here ha\w+ no name").Value);
            time.Restart();string again=Desktop.Inspect(discord);
            Check(Number(again,"Join lounge")!=null,"6 A later read has them too",time.ElapsedMilliseconds+" ms");
            Check(Front(discord),"7 Its window comes to the front");
            if(Number(Desktop.Inspect(discord),"Join lounge") is {} id){
                Desktop.Execute(discord,"click",id,0,0,default,true);
                Check(Until(()=>Said("discord").Contains("page join"),3000),"8 The button inside the page is pressed once",Said("discord").Count(l=>l=="page join").ToString());
            }
        });
        Part("Discord again",()=>{
            Apps.Open("Discord");Thread.Sleep(1200);
            Check(Said("starter").Length==1 && Shown("Discord").Length==1,"9 Opening it again only shows the window it has");
            File.WriteAllText(Path.Combine(Out,"discord.hide"),"");
            Check(Until(()=>Shown("Discord").Length==0,3000),"10 It hides near the clock");
            Apps.Open("Discord");
            Check(Window("Discord",8000)!=0 && Said("discord").Contains("shown again") && Said("discord").Count(l=>l.StartsWith("start "))==1,"11 Opening it from there shows the same one",string.Join(" | ",Said("discord").TakeLast(4)));
        });
        Part("Discord update",()=>{
            foreach(var p in Process.GetProcessesByName("Discord"))using(p){p.Kill();p.WaitForExit(3000);}
            string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Discord");
            Directory.Move(Path.Combine(home,"app-1.0.9"),Path.Combine(home,"app-1.0.10"));
            Apps.Open("Discord");
            discord=Window("Discord");
            Check(discord!=0 && Said("discord").Contains("start app-1.0.10") && Desktop.BelongsTo(discord,"Discord"),"12 After an update it still opens and is still Discord",string.Join(" | ",Said("discord").Where(l=>l.StartsWith("start"))));
        });
        Part("Spotify",()=>{
            Apps.Open("Spotify");
            spotify=Window("Spotify");
            Check(spotify!=0 && Until(()=>Desktop.Name(spotify).Contains("Song"),8000),"13 Spotify opens and shows a song in its title");
            Check(Desktop.BelongsTo(spotify,"Spotify") && !Desktop.BelongsTo(spotify,"Discord"),"14 It is known by its program");
            Check(Desktop.WindowList().Contains("(app: spotify)",StringComparison.OrdinalIgnoreCase),"15 The window list names it");
            Check(Desktop.Describe(spotify,"switch","Spotify",0,0).Contains("Song"),"16 \"Switch to Spotify\" finds it");
            Check(Front(spotify),"17 Its window comes to the front");
            string? id=null;
            Until(()=>(id=Number(Desktop.Inspect(spotify),"Play mix"))!=null,5000);
            string title=Desktop.Name(spotify);
            Check(id!=null && Until(()=>Desktop.Name(spotify)!=title,4000),"18 The song changes after the buttons were read");
            if(id!=null){Desktop.Execute(spotify,"click",id,0,0,default,true);Check(Until(()=>Said("spotify").Contains("page play"),3000),"19 The button still works after the song changed");}
        });
        Part("OBS",()=>{
            Apps.Open("OBS Studio");
            Check(Window("obs64")!=0,"20 OBS opens");
            File.WriteAllText(Path.Combine(Out,"obs.hide"),"");
            Check(Until(()=>Shown("obs64").Length==0,3000),"21 It hides near the clock");
            string said="";try{Apps.Open("OBS Studio");}catch(InvalidOperationException e){said=e.Message;}
            Thread.Sleep(1200);
            Check(said.Contains("already running") && !Said("obs").Contains("second"),"22 It is not started twice, and the reason is said",said);
        });
        Part("Steam",()=>{
            Apps.Open("Steam");
            var steam=Window("steamwebhelper");
            Check(steam!=0 && Desktop.BelongsTo(steam,"Steam"),"23 Steam's window belongs to Steam although a helper shows it");
        });
    }
}
public static partial class Desktop{internal static void BringForTrial(IntPtr h)=>Focus(h);}
