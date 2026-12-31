using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

// Copied into a test build by Trial.ps1. The real app watches a made-up download, a made-up chat page and a
// small window with a progress bar. A separate program plays the person. Every name in it is made up.
public partial class Popup{
    readonly List<string> told=new(); // What the app told by itself. Trial.ps1 adds the line that fills it.

    sealed class WatchPages:IDisposable{
        readonly TcpListener door=new(IPAddress.Loopback,0);
        internal volatile string[] Rows=["Smith: Shall we meet at noon?","You: Let me check"];
        internal volatile string Mark="",Price="49.99";
        internal readonly ManualResetEventSlim Rest=new();
        internal string At=>"http://127.0.0.1:"+((IPEndPoint)door.LocalEndpoint).Port;
        internal WatchPages(){door.Start();_=Task.Run(async()=>{while(true){try{var c=await door.AcceptTcpClientAsync();_=Task.Run(()=>Serve(c));}catch(Exception e) when(e is SocketException or ObjectDisposedException or InvalidOperationException){return;}}});}
        void Serve(TcpClient c){
            try{using(c){
                c.ReceiveTimeout=5000;
                var s=c.GetStream();var b=new byte[8192];int n=s.Read(b,0,b.Length);
                string path=(Encoding.UTF8.GetString(b,0,n).Split(' ').ElementAtOrDefault(1)??"/").Split('?')[0];
                if(path is "/film" or "/quick"){
                    // Half of the file, and the rest when the trial says so.
                    byte[] half=new byte[300000];
                    s.Write(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Disposition: attachment; filename=\"practice{path.Replace('/','-')}.bin\"\r\nContent-Length: {half.Length*2}\r\nConnection: close\r\n\r\n"));
                    s.Write(half);s.Flush();if(path=="/film")Rest.Wait(120000);s.Write(half);return;
                }
                string type="text/html",text=path switch{
                    "/rows"=>JsonSerializer.Serialize(new{mark=Mark,rows=Rows}),
                    "/price"=>Price,
                    // Like a shop: the price in three pieces, an old one, the postage and another lamp.
                    "/shop"=>"<!doctype html><html lang=en><title>Practice shop</title><style>body{font:18px sans-serif;margin:60px}b{font-size:44px}sup{font-size:18px}s{font-size:18px}</style><h1>Practice lamp</h1><p><s>$59.99</s></p><p><b>$<span id=w>49</span><span>.</span><span id=c>99</span></b></p><p>$5.00 shipping</p><p>Practice desk $80.00</p><p>4.7 of 5, 1,204 ratings</p><script>"+
                        "setInterval(async()=>{let t=(await(await fetch('/price')).text()).split('.');if(w.textContent!==t[0])w.textContent=t[0];if(c.textContent!==t[1])c.textContent=t[1]},400)</script>",
                    "/login"=>"<!doctype html><html lang=en><title>Practice sign-in</title><ul aria-label=Messages><li>Smith: hello</ul>",
                    _=>"<!doctype html><html lang=en><title>Practice chat</title><style>body{font:22px sans-serif;margin:60px}li{margin:12px 0}</style><h1>Chat</h1><ul id=m aria-label=Messages></ul><script>"+
                        "let had='';async function look(){try{let t=await(await fetch('/rows')).text();if(t!==had){had=t;let d=JSON.parse(t);document.title=d.mark+'Practice chat';while(m.children.length<d.rows.length){let l=document.createElement('li');l.textContent=d.rows[m.children.length];m.append(l)}}}catch{}}look();setInterval(look,300)</script>"};
                if(path=="/rows")type="application/json";
                byte[] body=Encoding.UTF8.GetBytes(text);
                s.Write(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: {type}; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"));s.Write(body);
            }}catch(Exception e) when(e is IOException or SocketException){}
        }
        public void Dispose(){Rest.Set();door.Stop();}
    }

    async Task RunWatchTrial(){
        int passed=0,failed=0;
        string[] only=File.Exists("parts.txt")?File.ReadAllText("parts.txt").Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries):[];
        string part="start",downloads=new WatchEyes().DownloadsFolder,videos=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        var quoted=new object();
        void Log(string text){lock(quoted)File.AppendAllText("verification.txt",Regex.Replace(text,@"[\r\n]+"," / ").Replace(Environment.UserName,"<user>")+"\n");}
        void Check(bool ok,string what,string seen=""){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+part+": "+what+(seen==""?"":" · "+seen));}
        using var pages=new WatchPages();
        Process? person=null;
        async Task<string> Person(params string[] a){
            person!.StandardInput.WriteLine(JsonSerializer.Serialize(a));person.StandardInput.Flush();
            string? line=await person.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60));
            string reply=JsonSerializer.Deserialize<string>(line??throw new Exception("the person stopped"))!;
            if(reply[0]=='-')throw new Exception(string.Join(" ",a.Take(4))+": "+reply[1..]);
            return reply[1..];
        }
        long gap=0;
        async Task<bool> Until(Func<bool> done,int ms){long last=Now;for(long end=Now+ms;Now<end;await Task.Delay(20)){gap=Math.Max(gap,Now-last);last=Now;if(done())return true;}gap=Math.Max(gap,Now-last);return done();}
        // Another clock of the usual kind, to compare: how often it came, and when it came last.
        int usual=0;long came=0;var probe=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};probe.Tick+=(_,_)=>{usual++;came=Now;};probe.Start();
        // In sight above the other windows. Windows decides whether it also gets the keyboard.
        async Task<string> Sight(string title,int ms){
            string seen="";
            for(long end=Now+ms;Now<end;await Task.Delay(150))if((seen=await Person("sight",title))=="all of it")break;
            return seen;
        }
        async Task<string> Say(string words){
            Answer.Text="";long from=Now;
            Run(words);
            if(!await Until(()=>session==null,60000)){Cancel(this,new());throw new Exception("no end to “"+words+"”");}
            await Task.Delay(80);
            Log($"  said “{words}” · {Now-from} ms · {Answer.Text}");
            return Answer.Text;
        }
        // Starts a watch. The sign and the keyboard are looked at every time.
        async Task Watch(string words){
            // A window that was just closed or opened may still be handing the keyboard on.
            string front=await Person("front");
            for(int i=0,same=0;i<30 && same<5;i++){await Task.Delay(200);string next=await Person("front");same=next==front?same+1:0;front=next;}
            string reply=await Say(words);
            Check(reply.StartsWith("I’m watching for ") && watchFor.Count==1,"it watches",reply);
            Check(await Until(()=>WatchSignInSight,3000),"the sign is in sight");
            Check(await Person("has","Godview waiting requests","Text",watchFor.FirstOrDefault()?.Row.Title??"?","4000")=="yes","the sign says what is watched",watchFor.FirstOrDefault()?.Row.Title??"");
            string now=await Person("front");
            Check(front==now,"the sign leaves the keyboard alone",front==now?"":front+" before, "+now+" after");
            told.Clear();
        }
        // What the app says by itself, and how long after the event.
        async Task Tells(string expected,int ms=25000){
            long from=Now;
            bool came=await Until(()=>told.Count>0,ms);
            Check(came && Regex.IsMatch(told[0],expected),"it tells",came?$"{told[0]} · {Now-from} ms":"nothing after "+ms+" ms");
        }
        async Task Quiet(int ms){await Task.Delay(ms);Check(told.Count==0,"it says nothing before it happens",string.Join(" ",told));}
        async Task<bool> Front(string title,int ms){for(long end=Now+ms;Now<end;await Task.Delay(150))if((await Person("front")).Contains(title))return true;return false;}
        string chrome=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}.Select(f=>Path.Combine(Environment.GetFolderPath(f),@"Google\Chrome\Application\chrome.exe")).FirstOrDefault(File.Exists)??"";
        async Task Page(string path,params string[] more){
            await Person(["start",chrome,"--no-first-run","--no-default-browser-check","--disable-search-engine-choice-screen","--do-not-de-elevate",..more,pages.At+"/"+path]);
        }
        async Task Chat(){
            if(await Person("title","Practice chat")=="")await Page("chat");
            await Person("window","Practice chat","25000");await Task.Delay(1200);
        }
        void Write(string row)=>pages.Rows=[..pages.Rows,row];
        async Task Clean(){foreach(string f in Directory.GetFiles(downloads,"practice*"))await Person("delete",f);}
        async Task Part(string name,Func<Task> run){
            if(only.Length>0 && !only.Contains(name.Split(' ')[0]))return;
            part=name;Log("== "+name);told.Clear();
            long count=Now;gap=0;usual=0;var wall=DateTimeOffset.UtcNow;int before=failed;
            try{await run();}
            catch(Exception e){
                Check(false,"it can be tried",e.GetType()==typeof(Exception) || e is InvalidOperationException?e.Message:e.ToString());
                try{Log("  screen: "+await Person("titles"));Log("  told: "+string.Join(" | ",told));}catch{}
            }finally{
                double moved=(DateTimeOffset.UtcNow-wall).TotalMilliseconds-(Now-count);
                if(Math.Abs(moved)>500)Log($"  the time of day moved by {moved:0} ms against the computer’s own count");
                Log($"  {Now-count} ms · the window’s thread was away for {gap} ms at most · the usual clock came {usual} times, last {Now-came} ms ago");
                if(failed>before)try{Log($"  after a failure: watches {watchFor.Count}, clock {watchForClock?.On}, looking {watchForBusy}, free {FreeForWaiting}, hands still {WatchHandsStill}, sign {WatchSignInSight}, told “{string.Join(" | ",told)}”, answer “{Answer.Text}”, screen {await Person("titles")}");}catch(Exception e){Log("  "+e.Message);}
                StopWatchFor();Cancel(this,new());DropWindowsQuestion();try{await Person("shut");}catch{}await Task.Delay(300);}
        }
        try{
            Speak.IsChecked=false;Navigate.IsChecked=true;
            part="0 Switched off";
            // The checkbox in Settings, as the person presses it, and the file that keeps it.
            string kept=Path.Combine(Folder,"watch-for-something.txt");
            void Press(System.Windows.Controls.CheckBox box)=>((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.CheckBoxAutomationPeer(box)).Toggle();
            Check(!NewParts.Watch && WatchForSwitch.IsChecked==false,"it is off on a new PC");
            string off=await Say("tell me when the download is done");Check(off.Contains("It is in Settings") && watchFor.Count==0,"it only says where the switch is",off);
            Press(WatchForSwitch);await Task.Delay(100);Check(NewParts.Watch && File.Exists(kept),"the checkbox turns it on, and that is kept");
            Press(WatchForSwitch);await Task.Delay(100);Check(!NewParts.Watch && !File.Exists(kept),"and off");
            Press(WatchForSwitch);await Task.Delay(100);
            person=Process.Start(new ProcessStartInfo(Environment.ProcessPath!){ArgumentList={"--watch-for-person"},UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=new UTF8Encoding(false)})!;
            Log("desktop ready "+await Person("ready","15000"));
            Log("screen "+await Person("screen")+" · "+Environment.OSVersion.Version);
            Directory.CreateDirectory(downloads);await Clean();

            await Part("1 A download in the browser, then its folder",async()=>{
                await Page("film");
                Check(await Until(()=>Directory.GetFiles(downloads).Any(DownloadWatch.Partial),25000),"the browser downloads");
                await Watch("when the download is done, open the folder");
                await Quiet(6000);
                pages.Rest.Set();
                await Tells("^The download is done\\.$");
                Check(await Front("Downloads",15000),"the folder opens",await Person("front"));
                Check(watchFor.Count==0,"the watch is over");
                await Person("close","Downloads");await Clean();
            });
            await Part("2 A download that is cancelled",async()=>{
                string file=Path.Combine(downloads,"practice.crdownload");
                await Person("file",file,"5000");
                await Watch("tell me when the download is done");
                await Person("delete",file);
                await Tells("stopped before it was done");
            });
            await Part("3 The next download, over in a moment",async()=>{
                await Watch("tell me when the download is done");
                await Quiet(4500);
                await Page("quick");
                await Tells("^The download is done\\.$");await Clean();
            });
            await Part("4 An answer in a chat, then show me",async()=>{
                await Chat();
                await Watch("when Smith answers, show me");
                await Quiet(5000);
                Write("You: Noon works");
                await Quiet(6000);
                await Person("place","Practice chat","0","0","900","660");
                await Person("render");await Person("window","Practice render","8000");
                Write("Smith: Perfect, see you then");
                // While the person is busy nothing comes to the front.
                long busy=Now+7000;bool moved=false;
                while(Now<busy){await Person("wiggle","6");moved|=!(await Person("front")).Contains("Practice render") || await Person("sight","Practice chat")=="all of it";await Task.Delay(350);}
                Check(told.Count>0,"it tells while the person is busy",string.Join(" ",told));
                Check(!moved,"it doesn’t show it while the mouse moves");
                Check(told.Count>0 && told[0]=="Smith answered.","it says who, and none of the message",string.Join(" ",told));
                string shown=await Sight("Practice chat",12000);
                Check(shown=="all of it","it shows the chat after a pause",$"{shown} · {Answer.Text} · keyboard: {await Person("front")}");
            });
            await Part("5 A chat that another window covers",async()=>{
                await Chat();
                await Watch("tell me when Smith answers");
                await Person("render");await Person("big");await Person("window","Practice render","8000");
                await Quiet(4000);
                Write("Smith: One more thing");
                // Browsers may stop working on a page that nobody can see. The number in the title still changes.
                bool alone=await Until(()=>told.Count>0,12000);
                Log("  noticed without a number in the title: "+(alone?"yes":"no"));
                if(!alone)pages.Mark="(1) ";
                await Tells("Smith answered|Something new arrived");pages.Mark="";
            });
            await Part("6 A progress bar to its end",async()=>{
                await Person("render");await Person("bar","20");await Person("window","Practice render","8000");
                await Watch("when the render finishes, open the folder");
                await Person("bar","70");await Quiet(5000);
                await Person("file",Path.Combine(videos,"practice-render.mp4"),"9000");
                await Person("bar","100");
                await Tells("^The render is done\\.$");
                string shown=await Sight("Videos",15000);
                Check(shown=="all of it","the folder with the new video opens",$"{shown} · {Answer.Text} · keyboard: {await Person("front")}");
                await Person("close","Videos");await Person("delete",Path.Combine(videos,"practice-render.mp4"));
            });
            await Part("7 A bar that is gone before its end",async()=>{
                await Person("render");await Person("bar","40");await Person("window","Practice render","8000");
                await Watch("tell me when the render is done");
                await Quiet(3000);
                await Person("nobar");
                await Tells("didn’t see it reach the end");
            });
            await Part("8 A bar that is gone, with the word for it",async()=>{
                await Person("render");await Person("bar","40");await Person("window","Practice render","8000");
                await Watch("tell me when the render is done");
                await Quiet(3000);
                await Person("words","Render complete");await Person("nobar");
                await Tells("^The render is done\\.$");
            });
            await Part("9 A window that is closed",async()=>{
                await Person("render");await Person("bar","40");await Person("window","Practice render","8000");
                await Watch("tell me when the render is done");
                await Person("shut");
                await Tells("was closed");
            });
            await Part("10 Ending it",async()=>{
                await Person("render");await Person("bar","40");await Person("window","Practice render","8000");
                await Watch("tell me when the render is done");
                string reply=await Say("what are you watching?");Check(reply.Contains("the render"),"it says what it watches",reply);
                reply=await Say("stop watching");Check(reply.StartsWith("I stopped watching") && watchFor.Count==0 && !WatchSignInSight,"by words",reply);
                await Person("window","Practice render","8000");
                await Watch("tell me when the render is done");
                await Person("click","Godview waiting requests","Button","Cancel Watching: the render");
                Check(await Until(()=>watchFor.Count==0 && !WatchSignInSight,3000),"by the cross on the sign");
                await Person("bar","100");await Quiet(5000);
            });
            await Part("11 It ends by itself",async()=>{
                await Person("render");await Person("bar","40");await Person("window","Practice render","8000");
                await Watch("tell me when the render is done, for one minute");
                await Tells("after one minute",75000);
                Check(watchFor.Count==0 && !WatchSignInSight,"nothing watches any more");
            });
            await Part("12 A sign-in page",async()=>{
                await Page("login");await Person("window","Practice sign-in","25000");await Task.Delay(1200);
                string reply=await Say("tell me when Smith answers");
                Check(watchFor.Count==0 && reply.Contains("sign-in"),"it refuses",reply);
                await Person("close","Practice sign-in");
            });
            await Part("13 A private window",async()=>{
                await Person("close","Google Chrome");await Task.Delay(1500);
                await Page("chat","--incognito");await Person("window","Practice chat","25000");await Task.Delay(1500);
                string reply=await Say("tell me when Smith answers");
                Check(watchFor.Count==0 && reply.Contains("private"),"it refuses",reply);
                await Person("close","Practice chat");
            });
            await Part("16 A price that changes",async()=>{
                await Page("shop");await Person("window","Practice shop","25000");await Task.Delay(1500);
                await Watch("tell me when the price changes");
                Check(Answer.Text.Contains("$49.99"),"it took the big price, not the old one or the postage",Answer.Text);
                await Quiet(8000);
                pages.Price="44.49";await Tells("^The price went down from \\$49\\.99 to \\$44\\.49\\.$");
                Check((await Person("title","Practice shop"))!="" && watchFor.Count==0,"the page is as it was, and the watch is over");
            });
            await Part("17 A price below a limit",async()=>{
                pages.Price="49.99";await Page("shop");await Person("window","Practice shop","25000");await Task.Delay(1500);
                await Watch("tell me when the price drops below 40 dollars");
                pages.Price="42.00";await Quiet(8000);pages.Price="38.50";await Tells("to \\$38\\.50\\.$");
                string reply=await Say("when the price drops, buy it");Check(watchFor.Count==0 && reply.Contains("only tell you"),"it never buys",reply);
            });
            await Part("18 It, without a bar",async()=>{
                await Person("render");await Person("nobar");await Person("words","Rendering frame 12…");await Person("window","Practice render","8000");
                await Watch("tell me when it's finished");
                await Quiet(5000);
                await Person("words","Ready for the next one");await Tells("most likely finished");
                string reply=await Say("tell me when it's finished");Check(watchFor.Count==0 && reply.Contains("can’t see anything running"),"with nothing running it says so",reply);
            });
            await Part("19 Somebody writes in a window behind",async()=>{
                pages.Mark="";await Chat();await Person("render");await Person("window","Practice render","8000");
                await Watch("tell me when somebody writes");
                await Quiet(6000);
                pages.Mark="(1) ";await Tells("^Something new arrived in ");pages.Mark="";
            });
            await Part("14 A reminder rings on time",async()=>{
                long asked=Now;string reply=await Say("remind me in one minute to stretch");
                var item=waiting.Items.FirstOrDefault();
                Check(item!=null,"it is on the list",reply);
                if(item==null)return;
                await Until(()=>item.State==WaitingState.Ringing,100000);
                double late=(DateTimeOffset.UtcNow-item.Due).TotalSeconds;
                Check(item.State==WaitingState.Ringing && late<3,"it rings within three seconds of its time",$"{late:0.0} s late, {(Now-asked)/1000.0:0.0} s after it was asked");
                waiting.Remove(item);WaitingChanged();
            });
            await Part("15 A routine made by talking",async()=>{
                foreach(string open in new[]{"File Explorer","Google Chrome"})await Person("close",open);
                Log("  apps: "+Apps.Catalog(""));
                Press(RoutineSwitch);await Task.Delay(100);Check(NewParts.Routines && File.Exists(Path.Combine(Folder,"routines.txt")),"the checkbox turns routines on, and that is kept");
                // Notepad and Calculator are Windows 11 packages, and this computer has the old ones.
                string reply=await Say("When I say practice time, open File Explorer and Google Chrome, maximize Google Chrome, open Bluetooth settings and set the volume to 30.");
                Check(reply.Contains("Should I save it?") && reply.Contains("5. "),"it says the steps back",reply);
                Check((await Person("title","File Explorer"))=="","nothing runs before it is saved");
                reply=await Say("yes");Check(reply.StartsWith("Saved."),"saved",reply);
                async Task<string> Routine(string words){
                    long from=Now;await Say(words);
                    if(!await Until(()=>routine==null && session==null,120000))throw new Exception("the routine has no end");
                    await Task.Delay(100);Log($"  routine · {Now-from} ms · {Answer.Text}");return Answer.Text;
                }
                reply=await Routine("practice time");
                Check((await Person("title","File Explorer"))!="" && (await Person("title","Google Chrome"))!="","both apps are open",await Person("titles"));
                // This computer has no sound device. That step has to be named, and the others still done.
                Check(reply.Contains("4 of 5 steps") && Regex.IsMatch(reply,"“set the volume to 30” didn’t work|couldn’t confirm “set the volume to 30”") || reply.Contains("all 5 steps"),"it tells how it went",reply);
                reply=await Say("change practice time");reply=await Say("remove the volume");reply=await Say("yes");Check(reply.StartsWith("Saved."),"changed",reply);
                reply=await Routine("start practice time");Check(reply.Contains("all 4 steps"),"without that step everything is done",reply);
                reply=await Say("what routines do I have");Check(reply.Contains("1 routine: “practice time”"),"the list",reply);
                await Say("forget practice time");reply=await Say("yes");Check(reply.Contains("deleted"),"forgotten",reply);
                await Person("close","File Explorer");await Person("close","Google Chrome");await Person("close","Settings");
            });
        }catch(Exception e){failed++;Log("FAIL "+part+": "+e);}
        finally{
            try{await Clean();}catch(Exception){}
            Log($"{(failed==0 && passed>0?"PASS":"END")} watch for · passed={passed} failed={failed}");
            try{person?.StandardInput.Close();}catch(Exception e) when(e is IOException or InvalidOperationException){}
            Environment.ExitCode=failed==0?0:1;
            Close();
        }
    }
}
