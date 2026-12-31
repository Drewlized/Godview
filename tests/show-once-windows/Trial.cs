using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

// Copied into a test build by Trial.ps1. The real app is started, a separate program plays the
// person with a real mouse and keyboard, and each result is read from the screen, from the
// practice pages' own server or from Windows. Every name in it is made up.
public partial class Popup{
    sealed class PracticePages:IDisposable{
        readonly TcpListener door=new(IPAddress.Loopback,0);
        internal readonly ConcurrentQueue<string> Hits=new();
        internal volatile int Count=3;
        internal volatile bool Gone,Swapped,Renamed,Moved;
        internal volatile int Slow;
        internal string At=>"http://127.0.0.1:"+((IPEndPoint)door.LocalEndpoint).Port;
        internal PracticePages(){door.Start();_=Task.Run(async()=>{while(true){try{var c=await door.AcceptTcpClientAsync();_=Task.Run(()=>Serve(c));}catch(Exception e) when(e is SocketException or ObjectDisposedException or InvalidOperationException){return;}}});}
        void Serve(TcpClient c){
            try{using(c){
                c.ReceiveTimeout=5000;
                var s=c.GetStream();var b=new byte[8192];int n=s.Read(b,0,b.Length);
                string path=Encoding.UTF8.GetString(b,0,n).Split(' ').ElementAtOrDefault(1)??"/";
                if(path.StartsWith("/hit?"))Hits.Enqueue(Uri.UnescapeDataString(path[5..]));
                if(path=="/later")System.Threading.Thread.Sleep(Slow); // A page that takes its time.
                if(path=="/letters")Hits.Enqueue("letters opened");
                byte[] body=Encoding.UTF8.GetBytes(Page(path.Split('?')[0]));
                s.Write(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"));s.Write(body);
            }}catch(Exception e) when(e is IOException or SocketException){}
        }
        string Page(string path){
            static string Button(string label,string hit)=>$"<button onclick=\"fetch('/hit?'+encodeURIComponent({hit}))\">{label}</button>";
            string group(string month)=>$"<fieldset><legend>{month}</legend>{Button("Open sheet",$"'sheet {month}'")}</fieldset>";
            string body=path switch{
                "/orders"=>"<label>Customer <input id=c></label><p><label><input type=checkbox id=p> Packed</label><p>"+Button("Show summary","'order '+c.value+' '+p.checked"),
                "/inbox"=>$"<a href=/letters>Inbox ({Count})</a><p><a href=/blank>Archive</a>",
                "/months"=>Swapped?group("August")+group("July"):group("July")+group("August"),
                "/tools"=>Button(Gone?"Clean up everything":"Sort by name","'sorted'"),
                "/lists"=>Button(Renamed?"Sort list by name":"Sort by name","'listed'"),
                "/far"=>"<div style='height:1300px'>A long page.</div>"+Button("Make summary","'summary'"),
                "/filters"=>"<button id=f aria-expanded=false onclick=\"d.hidden=!d.hidden;f.setAttribute('aria-expanded',!d.hidden)\">Filters</button><div id=d hidden><p>"+Button("Use filters","'filtered'")+"</div>",
                "/days"=>string.Concat(new[]{"Monday","Thursday","Friday"}.Select(d=>$"<button onclick=\"day='{d}'\">{d}</button> "))+"<script>var day=''</script><p><label>Title <input id=t></label><p>"+Button(Moved?"Present it":"Show plan","'plan '+day+' '+t.value"),
                "/first"=>"<a href=/later>Open the list</a><p>"+Button("Make list","'wrong page'"),
                "/later"=>Button("Make list","'right page'"),
                "/letter"=>"<label>Subject <input id=j autocomplete=off></label><p>"+Button("Send letter","'letter '+j.value"),
                "/update"=>Button("Send update","'sent'"),
                "/notes"=>"<label>Notes <input id=n size=60></label><p>"+Button("Preview","'note '+n.value"),
                "/member"=>"<label>Nickname <input></label><p><label>Password <input type=password></label><p>"+Button("Show list","'list'"),
                _=>"<p>Nothing here."};
            return $"<!doctype html><html lang=en><title>Practice {path.Trim('/')}</title><style>body{{font:22px sans-serif;margin:140px 60px}}button,input{{font:inherit;padding:8px}}</style><body>{body}";
        }
        public void Dispose()=>door.Stop();
    }

    async Task RunJobTrial(){
        int passed=0,failed=0,skipped=0;
        string[] only=File.Exists("parts.txt")?File.ReadAllText("parts.txt").Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries):[];
        string part="start",work=Path.GetFullPath("made-up folder");
        var quoted=new object();
        void Log(string text){lock(quoted)File.AppendAllText("verification.txt",Regex.Replace(text.Replace(work,"<folder>"),@"[\r\n]+"," / ").Replace(Environment.UserName,"<user>")+"\n");}
        void Check(bool ok,string what,string seen=""){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+part+": "+what+(seen==""?"":" · "+seen));}
        void Skip(string why){skipped++;Log("SKIP "+part+" · "+why);}
        using var pages=new PracticePages();
        Process? person=null;
        string looking="";
        async Task<string> Person(params string[] a){
            if(a[0] is "click" or "double" or "window")looking=a[1];
            // The bar can lie over what the person needs next. They would put it away too.
            if(a[0] is "click" or "also" or "drag" or "double" && jobWatch==null && IsVisible){Hide();await Task.Delay(150);}
            person!.StandardInput.WriteLine(JsonSerializer.Serialize(a));person.StandardInput.Flush();
            string? line=await person.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60));
            string reply=JsonSerializer.Deserialize<string>(line??throw new Exception("the person stopped"))!;
            if(reply[0]=='-')throw new Exception(string.Join(" ",a.Take(4))+": "+reply[1..]);
            return reply[1..];
        }
        async Task<bool> Until(Func<bool> done,int ms){for(long end=Now+ms;Now<end;await Task.Delay(20))if(done())return true;return done();}
        // The same way in as typed words. What is spoken arrives in the same place.
        async Task<string> Say(string words,Func<Task>? during=null){
            Answer.Text="";long from=Now;
            Run(words);
            if(during!=null)await during();
            if(!await Until(()=>session==null,90000)){Cancel(this,new());throw new Exception("no end to “"+words+"”");}
            await Task.Delay(80);
            Log($"  said “{words}” · {Now-from} ms · {Answer.Text}");
            return Answer.Text;
        }
        // Teaches one job. What the sign shows, and that it never takes the keyboard, is checked every time.
        async Task<ShownJob?> Teach(string name,Func<Task> act,string expected,string? words=null){
            string front=await Person("front");
            await Say("watch me do my "+name+" job");
            Check(jobSign?.InSight==true,"the sign is in sight");
            string now=await Person("front");
            Check(front==now,"the sign leaves the keyboard alone",front==now?"":now);
            try{await act();}catch(Exception){Log("  seen so far: "+(jobWatch==null?"not watching":jobWatch.State+" "+jobWatch.Count));ForgetJobs();throw;}
            await Task.Delay(900);
            string reply=await Say("done");
            Check(jobSign==null && jobWatch==null,"nothing watches after “done”");
            if(reply.Contains("Should I keep those words"))await Say(words??"ask me");
            var job=jobs.Find(name);
            string steps=job==null?"nothing saved":string.Join(" > ",job.Steps.Select(s=>s.Do+(s.File is {} file?$" {file.How} {file.Item} {Path.GetFileName(file.To)} {file.From}>{file.New}":s.Name==""?"":" "+s.Name)+(s.Do==JobDo.Go?" "+Regex.Replace(s.Site,@":\d+",""):"")+(s.Do!=JobDo.Set || s.On==null?"":s.On==true?" on":" off")));
            Check(Regex.IsMatch(steps,"^"+expected+"$"),"it learned the steps",steps);
            if(job!=null)foreach(var s in job.Steps)Log($"  step {s.Do} role={s.Role} name={s.Name} id={s.Id} group={s.Place} app={s.App} box={s.Box} on={s.On}");
            return job;
        }
        // Repeats a job. Each expected question has its answer. Any other question is a failure.
        async Task<string> Do(string name,params (string Asks,string Answer)[] answers){
            string reply=await Say("do my "+name+" job");
            foreach(var (asks,answer) in answers){
                bool ok=Regex.IsMatch(reply,asks);
                Check(ok,"it asks what it should",ok?"":reply+" instead of "+asks);
                if(!ok)break;
                if(answer=="")return reply;
                object? was=Shown();
                reply=await Say(answer);
                if(reply.Contains("something changed"))Log("  it was "+was+"  and is now "+Shown()); // Only made-up pages.
            }
            object? Shown()=>windowsOpen.Job?.Run is {} run?typeof(ShownRun).GetField("asked",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.GetValue(run)?.ToString()?.Replace("\n"," / "):null;
            return reply;
        }
        void Finished(string reply)=>Check(reply.StartsWith("I did ") || reply.StartsWith("That was "),"it finishes",reply);
        async Task<bool> Hit(string what,int ms=4000)=>await Until(()=>pages.Hits.Contains(what),ms);
        const string browser=" - Google Chrome";
        string chrome=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}.Select(f=>Path.Combine(Environment.GetFolderPath(f),@"Google\Chrome\Application\chrome.exe")).FirstOrDefault(File.Exists)??"";
        async Task Page(string path){
            await Person("start",chrome,"--no-first-run","--no-default-browser-check","--disable-search-engine-choice-screen","--do-not-de-elevate",pages.At+"/"+path);
            await Person("window","Practice "+path,"25000");await Task.Delay(900);
        }
        async Task Part(string name,Func<Task> run){
            if(only.Length>0 && !only.Contains(name.Split(' ')[0]))return;
            part=name;Log("== "+name);
            // A menu that the part before left open would take the first click.
            if(person!=null){await Person("key","Esc");await Person("key","Esc");}
            try{await run();}
            catch(Exception e){
                Check(false,"it can be tried",e.GetType()==typeof(Exception) || e is InvalidOperationException?e.Message:e.ToString());
                try{Log("  screen: "+await Person("titles"));if(looking!="")Log("  there: "+await Person("dump",looking));}catch{}
            }finally{ForgetJobs();Cancel(this,new());DropWindowsQuestion();await Task.Delay(200);}
        }
        try{
            Speak.IsChecked=false;Navigate.IsChecked=true;
            person=Process.Start(new ProcessStartInfo(Environment.ProcessPath!){ArgumentList={"--show-once-person"},UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=new UTF8Encoding(false)})!;
            Log("desktop ready "+await Person("ready","15000"));
            Log("screen "+await Person("screen")+" · "+Environment.OSVersion.Version+" · "+await Person("titles"));
            Directory.CreateDirectory(Path.Combine(work,"Papers","Older"));
            foreach(string f in new[]{"June.txt","July.txt"})File.WriteAllText(Path.Combine(work,f),"practice");

            // --- Notepad
            string note=Path.Combine(work,"June.txt");
            File.WriteAllText(note,"red apple, green pear, red apple");
            async Task Notepad(){if(await Person("title","June.txt")=="")await Person("start",Path.Combine(Environment.SystemDirectory,"notepad.exe"),note);await Person("window","June.txt","15000");}
            await Part("1 Notepad menu",async()=>{
                await Notepad();
                string start=await Person("has","June.txt","StatusBar","","300");
                await Teach("status bar",async()=>{await Person("click","June.txt","MenuItem","View");await Person("click","June.txt","MenuItem","Status Bar");},"Press View > (?:Press|Set) Status Bar.*");
                string taught=await Person("has","June.txt","StatusBar","","300");
                Check(start!=taught,"showing it changed the status bar");
                // It was shown once how it should end up. A repeat ends there, also when it is that way already.
                async Task Again(string how){Finished(await Do("status bar"));string now=await Person("has","June.txt","StatusBar","","500");Check(now==taught,how,taught+" then "+now);}
                bool ticked=jobs.Find("status bar")?.Steps.Any(s=>s.On==true)==true;
                Log("  taught as "+(ticked?"on":"off or without a tick"));
                if(ticked)await Again("the status bar is left on when it is on");
                await Person("click","June.txt","MenuItem","View");await Person("click","June.txt","MenuItem","Status Bar");
                Check(await Person("has","June.txt","StatusBar","","500")==start,"the person put it back");
                await Again("the status bar is as it was shown");
            });
            await Part("2 Notepad after its window moved",async()=>{
                await Notepad();await Person("place","June.txt","40","60","760","480");
                await Teach("wrap",async()=>{await Person("click","June.txt","MenuItem","Format");await Person("click","June.txt","MenuItem","Word Wrap");},"Press Format > (?:Press|Set) Word Wrap.*");
                await Person("click","June.txt","MenuItem","Format");string taught=await Person("on","June.txt","MenuItem","Word Wrap");await Person("key","Esc");await Person("key","Esc");
                bool ticked=jobs.Find("wrap")?.Steps.Any(s=>s.On==true)==true;
                async Task<string> Wrap(){await Person("click","June.txt","MenuItem","Format");string on=await Person("on","June.txt","MenuItem","Word Wrap");await Person("key","Esc");await Person("key","Esc");return on;}
                if(ticked){Finished(await Do("wrap"));string still=await Wrap();Check(still==taught,"word wrap is left on when it is on",taught+" then "+still);}
                await Person("click","June.txt","MenuItem","Format");await Person("click","June.txt","MenuItem","Word Wrap");
                Log("  now at "+await Person("place","June.txt","330","190","560","400"));
                Finished(await Do("wrap"));
                await Person("click","June.txt","MenuItem","Format");string after=await Person("on","June.txt","MenuItem","Word Wrap");await Person("key","Esc");await Person("key","Esc");
                Check(taught==after || taught=="?","word wrap is as it was shown",taught+" then "+after);
            });
            await Part("3 Notepad find, with other words in the field",async()=>{
                await Notepad();await Person("place","June.txt","40","60","760","480");
                await Teach("find apple",async()=>{
                    await Person("click","June.txt","MenuItem","Edit");await Person("click","June.txt","MenuItem","Find...*");
                    await Person("key","Ctrl+A");await Person("type","apple");await Person("click","June.txt","Button","Find Next");await Person("click","June.txt","Button","Cancel");
                },"Press Edit > Press Find.* > (?:Key Ctrl\\+A > )?Fill .*> Press Find Next > Press Cancel","keep them");
                // The field still holds what was looked for last.
                await Person("click","June.txt","MenuItem","Edit");await Person("click","June.txt","MenuItem","Find...*");await Person("key","Ctrl+A");await Person("type","pear");
                await Person("click","June.txt","Button","Find Next");await Person("click","June.txt","Button","Cancel");
                string other=await Person("selected","June.txt","Edit|Document","");Check(other=="pear","the person found something else in between",other);
                Finished(await Do("find apple",("already has words in it","yes")));
                other=await Person("selected","June.txt","Edit|Document","");Check(other=="apple","“apple” is found",other);
            });
            await Part("4 Taking over in the middle",async()=>{
                await Notepad();
                if(jobs.Find("find apple")==null){Skip("needs the job of part 3");return;}
                // The part before did the same job, so only a new line counts.
                int Steps(){lock(turnLog)return turnLog.Count(x=>x.Contains("job step 2"));}int seen=Steps();
                string reply=await Say("do my find apple job",async()=>{
                    await Until(()=>Steps()>seen,15000);await Person("wiggle","12");});
                Check(reply.Contains("you took over"),"the person’s mouse stops it",reply);
                await Person("key","Esc");await Person("key","Esc");
            });
            await Part("5 Name given after the Done button",async()=>{
                await Notepad();
                await Say("watch me do this");
                await Person("click","June.txt","MenuItem","View");await Person("click","June.txt","MenuItem","Status Bar");
                await Person("click","Godview is watching","Button","Look away");
                await Until(()=>jobWatch?.Looking==false,3000);
                Check(jobWatch?.State=="Not looking","the sign says it isn’t looking",jobWatch?.State??"");
                await Person("click","June.txt","MenuItem","Format");await Person("key","Esc");await Person("key","Esc");
                await Person("click","Godview is watching","Button","Keep watching");
                await Person("click","June.txt","MenuItem","View");await Person("click","June.txt","MenuItem","Status Bar");
                await Task.Delay(700);await Person("click","Godview is watching","Button","Done");
                await Person("window","Name this job","5000");await Person("type","two parts");await Person("click","Name this job","Button","Save");
                var job=jobs.Find("two parts");
                string steps=job==null?"nothing saved":string.Join(" > ",job.Steps.Select(s=>(s.Do+" "+s.Name).Trim()));
                Check(Regex.IsMatch(steps,"^Press View > (?:Press|Set) Status Bar > Yours > Press View > (?:Press|Set) Status Bar$"),"the part it looked away from is a gap",steps);
            });

            // --- File Explorer
            async Task Explorer(){
                await Person("close","Older");await Person("close","Papers");await Person("close","made-up folder");
                await Person("start",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),work);
                await Person("window","made-up folder","20000");
            }
            await Part("6 File Explorer folders",async()=>{
                await Explorer();
                await Teach("older papers",async()=>{await Person("double","made-up folder","ListItem","Papers");await Person("window","Papers","6000");await Person("double","Papers","ListItem","Older");await Person("window","Older","6000");},"Open Papers > Open Older");
                await Explorer();await Person("place","made-up folder","200","120","900","560");
                Finished(await Do("older papers"));
                // Its title changes a moment after the folder opens.
                for(int i=0;i<20 && await Person("title","Older")=="";i++)await Task.Delay(200);
                Check((await Person("title","Older"))!="","the folder “Older” is open",await Person("front"));
            });
            await Part("7 File Explorer view",async()=>{
                await Explorer();
                // Two small buttons at the bottom right.
                async Task<string> View()=>await Person("on","made-up folder","RadioButton","Large Icons");
                await Person("click","made-up folder","RadioButton","Details");
                await Teach("big icons",async()=>await Person("click","made-up folder","RadioButton","Large Icons"),"Press Large Icons");
                string big=await View();
                await Person("click","made-up folder","RadioButton","Details");string details=await View();
                Finished(await Do("big icons"));
                string after=await View();
                Check(big!=details && after==big,"large icons are back",$"{big}, {details}, {after}");
            });

            // --- Settings
            const string look=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            string Clear()=>Microsoft.Win32.Registry.GetValue(look,"EnableTransparency",null)?.ToString()??"none";
            async Task Settings(string page=""){await Person("start","ms-settings:"+page);await Person("window","Settings","25000");await Task.Delay(1500);}
            await Part("8 Settings switch",async()=>{
                await Settings("colors");
                string was=await Person("on","Settings","Button","Transparency effects");
                if(was=="On"){await Person("click","Settings","Button","Transparency effects");}
                await Settings("personalization");
                await Teach("glass",async()=>{await Person("click","Settings","ListItem|Button|Hyperlink|Group","Colors");await Person("click","Settings","Button","Transparency effects");},"Press Colors > Set Transparency effects on");
                Check(await Until(()=>Clear()=="1",3000),"Windows has it on",Clear());
                await Person("click","Settings","Button","Transparency effects");await Until(()=>Clear()=="0",3000);
                Check(Clear()=="0","the person turned it off again",Clear());
                await Settings("personalization");
                Finished(await Do("glass"));
                Check(await Until(()=>Clear()=="1",3000),"it is on again",Clear());
                await Settings("personalization");
                Finished(await Do("glass"));
                await Task.Delay(700);Check(Clear()=="1","doing it twice leaves it on",Clear());
            });

            // --- A browser
            if(chrome=="")Skip("no Chrome here");
            await Part("9 Browser form, asked each time",async()=>{
                await Page("orders");
                await Teach("order",async()=>{await Person("click",browser,"Edit","Customer");await Person("type","Miller");await Person("click",browser,"CheckBox","Packed");await Person("click",browser,"Button","Show summary");},
                    "Go http://127.0.0.1/orders > Fill Customer > Set Packed on > Press Show summary");
                Check(await Hit("order Miller true"),"showing it reached the page",string.Join(", ",pages.Hits));
                await Page("blank");
                Finished(await Do("order",("what should I put in “Customer”","Smith")));
                Check(await Hit("order Smith true"),"the page got the new name and the tick",string.Join(", ",pages.Hits));
            });
            await Part("10 Browser link with a changed number",async()=>{
                await Page("inbox");
                await Teach("letters",async()=>{await Person("click",browser,"Hyperlink","Inbox (3)");await Person("window","Practice letters","6000");},"Go http://127.0.0.1/inbox > Press Inbox \\(3\\)");
                pages.Count=12;pages.Hits.Clear();await Page("blank");
                Finished(await Do("letters"));
                Check(await Hit("letters opened"),"the inbox opened, now with 12",string.Join(", ",pages.Hits));
            });
            await Part("11 Browser, two alike in other groups",async()=>{
                await Page("months");
                await Teach("august sheet",async()=>await Person("click",browser,"Button","Open sheet","August"),"Go http://127.0.0.1/months > Press Open sheet");
                Check(await Hit("sheet August"),"showing it reached the page",string.Join(", ",pages.Hits));
                pages.Swapped=true;pages.Hits.Clear();await Page("blank");
                Finished(await Do("august sheet"));
                Check(await Hit("sheet August") && !pages.Hits.Contains("sheet July"),"August again, though the months changed places",string.Join(", ",pages.Hits));
            });
            await Part("12 Browser button that is gone",async()=>{
                await Page("tools");
                await Teach("sorting",async()=>await Person("click",browser,"Button","Sort by name"),"Go http://127.0.0.1/tools > Press Sort by name");
                Check(await Hit("sorted"),"showing it reached the page");
                pages.Gone=true;pages.Hits.Clear();await Page("blank");
                string reply=await Do("sorting");
                Check(reply.Contains("I can’t find “Sort by name”"),"it stops and says what is missing",reply);
                Check(!pages.Hits.Contains("sorted"),"it pressed nothing else");
            });
            await Part("13 Sending asks every time",async()=>{
                await Page("update");
                await Teach("update",async()=>await Person("click",browser,"Button","Send update"),"Go http://127.0.0.1/update > Press Send update");
                pages.Hits.Clear();await Page("blank");
                await Do("update",("Press “Send update”\\?","no"));
                await Task.Delay(700);Check(!pages.Hits.Contains("sent"),"“no” sends nothing");
                Finished(await Do("update",("Press “Send update”\\?","yes")));
                Check(await Hit("sent"),"“yes” sends it");
                pages.Hits.Clear();
                await Do("update",("Press “Send update”\\?",""));
                await Task.Delay(500);Check(!pages.Hits.Contains("sent"),"the yes from before doesn’t count again");
            });
            await Part("14 From Notepad to the browser",async()=>{
                File.WriteAllText(note,"first words");await Person("close","June.txt");await Page("notes");await Notepad();
                await Teach("carry over",async()=>{
                    await Person("click","June.txt","Edit|Document","");await Person("key","Ctrl+A");await Person("key","Ctrl+C");
                    await Person("window","Practice notes","5000");await Person("click",browser,"Edit","Notes");await Person("key","Ctrl+V");await Person("click",browser,"Button","Preview");
                },"Key Ctrl\\+A > Key Ctrl\\+C > (?:Go http://127.0.0.1/notes > )?Key Ctrl\\+V > Press Preview");
                Check(await Hit("note first words"),"showing it reached the page",string.Join(", ",pages.Hits));
                await Person("close","June.txt");File.WriteAllText(note,"second words");await Page("notes");await Notepad();
                Finished(await Do("carry over"));
                Check(await Hit("note second words"),"the new words arrived",string.Join(", ",pages.Hits));
            });
            await Part("15 A password is never learned",async()=>{
                await Page("member");
                await Teach("member",async()=>{
                    await Person("click",browser,"Edit","Nickname");await Person("type","practice");
                    await Person("click",browser,"Edit","Password");await Person("type","made-up-Zebra-77");await Person("click",browser,"Button","Show list");
                },"Go http://127.0.0.1/member > Fill Nickname > Yours > Press Show list");
                string log;lock(turnLog)log=string.Join("\n",turnLog);
                Check(!(JsonSerializer.Serialize(jobs.List())+log+Answer.Text).Contains("Zebra",StringComparison.OrdinalIgnoreCase),"the password is nowhere");
            });
            await Part("16 A private window is never learned",async()=>{
                await Person("start",chrome,"--incognito","--no-first-run","--do-not-de-elevate",pages.At+"/tools");
                await Person("window","Practice tools","20000");await Task.Delay(900);
                await Say("watch me do my secret job");
                await Task.Delay(1500);
                Check(jobWatch?.Looking==false,"the sign says it isn’t learning this",jobWatch?.State??"");
                await Person("click","Practice tools","Button",pages.Gone?"Clean up everything":"Sort by name");
                await Say("done");
                Check(jobs.Find("secret")==null,"nothing was saved");
                await Person("close","Practice tools");
            });
            // --- The same job with something else in it
            string scans=Path.Combine(work,"Scans"),invoices=Path.Combine(work,"Invoices");
            string There(string folder)=>string.Join(", ",Directory.GetFiles(folder).Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal));
            async Task Files(params string[] names){
                Directory.CreateDirectory(scans);Directory.CreateDirectory(invoices);Directory.CreateDirectory(Path.Combine(scans,"Done"));
                foreach(string n in names)File.WriteAllText(Path.Combine(scans,n+".txt"),"practice "+n);
                foreach(string open in new[]{"Older","Papers","Invoices","Scans","made-up folder"})await Person("close",open);
                await Person("start",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),scans);
                await Person("window","Scans","20000");await Task.Delay(700);
            }
            async Task Select(params string[] names){for(int i=0;i<names.Length;i++)await Person(i==0?"click":"also","Scans","ListItem",names[i]+"*");}
            await Part("17 Rename a file and move it, then the same for others",async()=>{
                await Files("scan_smith","scan_jones","scan_lee","scan_kim","scan_ana","scan_bo","scan_mo");
                await Select("scan_smith");
                try{
                    var views=await DirectTurns.Sta(explorer.Views);var sight=new WindowsFiles();
                    foreach(var v in views)Log($"  window {v.Folder} chosen {string.Join(", ",v.Selected)} number {(v.Selected.Length>0?sight.Id(v.Selected[0])+" at "+(sight.Id(v.Selected[0]) is {} n?sight.Where(n):""):"")}");
                }catch(Exception e){Log("  File Explorer can’t be read: "+e.GetType().Name+" "+e.Message);}
                await Teach("invoice",async()=>{
                    await Select("scan_smith");await Person("key","F2");await Person("key","Ctrl+A");await Person("type","Smith invoice");await Person("key","Enter");await Task.Delay(1200);
                    Log("  chosen after the new name: "+string.Join(", ",(await DirectTurns.Sta(explorer.Views)).SelectMany(v=>v.Selected)));
                    await Person("key","Ctrl+X");await Person("start",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),invoices);
                    await Person("window","Invoices","15000");await Person("key","Ctrl+V");await Task.Delay(1000);
                },"File rename 1  scan \\{1\\}>\\{1\\^\\} invoice > File move 1 Invoices >");
                Check(There(invoices)=="Smith invoice","showing it moved the file",There(invoices));
                await Person("close","Invoices");await Person("window","Scans","5000");
                await Select("scan_jones","scan_lee");
                string reply=await Say("do the same for these five");
                Check(reply.Contains("You said 5, but 2 files are selected") && There(invoices)=="Smith invoice","a wrong number stops it",reply);
                Finished(await Say("do the same for these two"));
                Check(There(invoices)=="Jones invoice, Lee invoice, Smith invoice","both are renamed and moved",There(invoices));
                await Person("window","Scans","5000");
                Finished(await Say("do that with the Kim file"));
                Check(There(invoices).Contains("Kim invoice"),"the Kim file too",There(invoices));
                reply=await Say("do that with the Peter file");
                Check(reply.Contains("no file with “Peter”"),"a file that isn’t there stops it",reply);
                await Files("scan_smith_a","scan_smith_b");
                reply=await Say("do that with the Smith file");
                Check(reply.Contains("2 files fit “Smith”"),"two that fit stop it",reply);
                await Select("scan_ana","scan_bo","scan_mo");
                Finished(await Say("do my invoice job for these three"));
                Check(new[]{"Ana","Bo","Mo"}.All(n=>There(invoices).Contains(n+" invoice")),"by its name, for three",There(invoices));
            });
            await Part("18 A file dropped on a folder",async()=>{
                await Files("first","second");
                await Teach("put away",async()=>{await Person("drag","Scans","ListItem","first*","ListItem","Done");Log("  after the drag: "+There(scans)+" | "+There(Path.Combine(scans,"Done")));},"File move 1 Done >");
                Finished(await Say("do that with the second file"));
                Check(There(Path.Combine(scans,"Done"))=="first, second","both are in the folder",There(Path.Combine(scans,"Done")));
            });
            await Part("19 Deleting asks for each file",async()=>{
                await Files("old one","old two","old three");
                await Teach("clean up",async()=>{await Select("old one");await Person("key","Delete");await Task.Delay(800);if(await Person("title","Delete File")!="")await Person("key","Enter");await Task.Delay(800);},"File recycle 1.*");
                Check(!File.Exists(Path.Combine(scans,"old one.txt")),"showing it deleted the file");
                await Select("old three","old two");
                string reply=await Say("do the same for these two");
                Check(reply.Contains("Recycle Bin?") && There(scans).Contains("old three") && There(scans).Contains("old two"),"it asks first",reply);
                reply=await Say("yes");
                Check(reply.Contains("Recycle Bin?") && There(scans).Contains("old three")!=There(scans).Contains("old two"),"one yes is for one file",reply);
                reply=await Say("no");
                Check(reply.Contains("1 of 2 are done"),"“no” leaves the other one",reply);
            });
            await Part("20 The order job for other names",async()=>{
                if(jobs.Find("order")==null){Skip("needs the job of part 9");return;}
                pages.Hits.Clear();await Page("blank");
                Finished(await Say("do my order job for Smith, Jones and Lee"));
                foreach(string n in new[]{"Smith","Jones","Lee"})Check(await Hit("order "+n+" true"),"the page got "+n,string.Join(", ",pages.Hits));
            });
            // --- The same job on another day
            await Part("24 A smaller window, with the button further down",async()=>{
                await Page("far");await Person("place","Practice far","20","20","1000","700");
                await Teach("summary",async()=>await Person("click",browser,"Button","Make summary"),"Go http://127.0.0.1/far > Press Make summary");
                Check(await Hit("summary"),"showing it reached the page");
                pages.Hits.Clear();await Page("blank");Log("  now at "+await Person("place","Practice blank","260","150","640","420"));
                Finished(await Do("summary"));Check(await Hit("summary"),"it is found in the small window",string.Join(", ",pages.Hits));
                await Person("place",browser,"20","20","1000","700");
            });
            await Part("25 Other scaling",async()=>{
                await Page("lists");await Notepad();await Person("place","June.txt","40","60","760","480");
                await Teach("scaled",async()=>{await Person("click","June.txt","MenuItem","Edit");await Person("click","June.txt","MenuItem","Select All");await Person("window","Practice lists","5000");await Person("click",browser,"Button","Sort by name");},"Press Edit > Press Select All > (?:Go http://127.0.0.1/lists > )?Press Sort by name");
                string was=await Person("scaled"),now=await Person("scale","1");
                if(now==was)now=await Person("scale","2");
                try{
                    if(now==was){Skip("this computer’s screen stays at "+was);return;}
                    Log("  scaling "+was+" then "+now);
                    pages.Hits.Clear();await Person("window","June.txt","5000");
                    Finished(await Do("scaled"));Check(await Hit("listed"),"both windows are worked in at "+now,string.Join(", ",pages.Hits));
                }finally{await Person("scale","0");}
            });
            await Part("26 A button with a slightly different name",async()=>{
                pages.Renamed=false;await Page("lists");
                await Teach("listing",async()=>await Person("click",browser,"Button","Sort by name"),"Go http://127.0.0.1/lists > Press Sort by name");
                pages.Renamed=true;pages.Hits.Clear();await Page("blank");
                await Do("listing",("I can’t find “Sort by name”. Press “Sort list by name” instead\\?","no"));
                await Task.Delay(500);Check(!pages.Hits.Contains("listed"),"“no” presses nothing");
                await Page("blank");
                string reply=await Do("listing",("instead\\?","yes"));Finished(reply);
                Check(await Hit("listed") && reply.Contains("I’ll remember the new name"),"“yes” presses it, and it is remembered",reply);
                pages.Hits.Clear();await Page("blank");
                Finished(await Do("listing"));Check(await Hit("listed"),"the next time it asks nothing");
            });
            await Part("27 One step is done already",async()=>{
                await Page("filters");
                await Teach("filter",async()=>{await Person("click",browser,"Button","Filters");await Person("click",browser,"Button","Use filters");},"Go http://127.0.0.1/filters > Press Filters > Press Use filters");
                pages.Hits.Clear();await Page("blank");Finished(await Do("filter"));Check(await Hit("filtered"),"from the start");
                pages.Hits.Clear();await Page("filters");await Person("click",browser,"Button","Filters");
                Check(await Person("has",browser,"Button","Use filters","1500")=="yes","the person opened the filters already");
                Finished(await Do("filter"));Check(await Hit("filtered"),"it doesn’t close them again",string.Join(", ",pages.Hits));
            });
            await Part("28 A box in between",async()=>{
                await Person("desk");await Person("window","Practice desk","5000");
                await Teach("desk",async()=>{await Person("click","Practice desk","Button","Make list");await Person("click","Practice desk","Button","Sort list");},"Press Make list > Press Sort list");
                Check(await Person("counts")=="1 1","showing it pressed both",await Person("counts"));
                Finished(await Do("desk"));Check(await Person("counts")=="2 2","a plain repeat",await Person("counts"));
                await Person("ask","Practice notice");
                string reply=await Do("desk");
                Check(reply.Contains("the box “Practice notice” is in the way"),"it says what is in the way",reply);
                Check(await Person("asked")=="open" && await Person("counts")=="2 2","it pressed nothing, also not the same button in the box",await Person("asked")+" "+await Person("counts"));
                await Person("answer");
                Finished(await Say("continue"));Check(await Person("counts")=="3 3","and then it goes on",await Person("counts"));
                await Person("shut");
            });
            await Part("29 A slow page",async()=>{
                pages.Slow=0;await Page("first");
                await Teach("later",async()=>{await Person("click",browser,"Hyperlink","Open the list");await Person("window","Practice later","9000");await Task.Delay(700);await Person("click",browser,"Button","Make list");},"Go http://127.0.0.1/first > Press Open the list > Press Make list");
                pages.Slow=12000;pages.Hits.Clear();await Page("blank");
                Finished(await Do("later"));
                Check(await Hit("right page") && !pages.Hits.Contains("wrong page"),"it waits twelve seconds, and leaves the same button on the old page alone",string.Join(", ",pages.Hits));
                pages.Slow=0;
            });
            await Part("30 Do that again with this other file",async()=>{
                await Files("scan_uma","scan_vic");await Select("scan_uma");
                await Teach("rename scan",async()=>{await Select("scan_uma");await Person("key","F2");await Person("key","Ctrl+A");await Person("type","Uma invoice");await Person("key","Enter");await Task.Delay(1200);},"File rename 1  scan \\{1\\}>\\{1\\^\\} invoice");
                await Select("scan_vic");Finished(await Say("do that again with this other file"));
                Check(There(scans).Contains("Vic invoice"),"the other file has its new name",There(scans));
                await Select("Vic invoice");string reply=await Say("now with this other file");
                Check(reply.Contains("is the file I just did"),"the same file again is noticed",reply);
            });
            await Part("31 Another file in the app’s own box",async()=>{
                File.WriteAllText(note,"june words");string july=Path.Combine(work,"July.txt");File.WriteAllText(july,"july words");
                foreach(string open in new[]{"June","July","Scans","made-up folder"})await Person("close",open);
                await Person("start",Path.Combine(Environment.SystemDirectory,"notepad.exe"));await Person("window","Untitled - Notepad","15000");
                await Teach("open note",async()=>{
                    await Person("click","Untitled - Notepad","MenuItem","File");await Person("click","Untitled - Notepad","MenuItem","Open...*");await Person("window","Open","8000");
                    await Person("key","Ctrl+A");await Person("type",note);await Person("click","Open","Button|SplitButton","Open");await Person("window","June","6000");
                },"Press File > Press Open.* > (?:Key Ctrl\\+A > )?Fill File name:.* > Press Open");
                await Explorer();await Person("click","made-up folder","ListItem","July*");
                string reply=await Say("do that again with this other file");
                // File Explorer was clicked last, and Windows may not let another program change that. The person clicks, as asked.
                if(reply.Contains("Click Notepad once")){Log("  Notepad stayed behind");await Person("click","June","StatusBar|Edit|Document","");reply=await Say("continue");}
                Finished(reply);
                for(int i=0;i<20 && await Person("title","July")=="";i++)await Task.Delay(200);
                Check(await Person("title","July")!="","Notepad has the other file",await Person("titles"));
                await Person("close","July");
            });
            // --- Living with taught jobs
            await Part("33 Other words, and another day",async()=>{
                foreach(string made in jobs.List().Where(j=>j.Name=="weekly plan").Select(j=>j.Name).ToList())jobs.Delete(jobs.Find(made)!.Id);
                await Page("days");
                await Teach("weekly plan",async()=>{await Person("click",browser,"Button","Thursday");await Person("click",browser,"Edit","Title");await Person("type","Plan Thursday");await Person("click",browser,"Button","Show plan");},"Go http://127.0.0.1/days > Press Thursday > Fill Title > Press Show plan","keep them");
                pages.Hits.Clear();await Page("blank");
                string reply=await Say("can you handle the weekly plans");
                if(reply.Contains("Do you mean")){Check(pages.Hits.Count==0,"it asks before it starts",reply);reply=await Say("yes");}
                Finished(reply);Check(await Hit("plan Thursday Plan Thursday"),"started in other words",string.Join(", ",pages.Hits));
                pages.Hits.Clear();await Page("blank");
                Finished(await Say("The same, but for Friday"));
                Check(await Hit("plan Friday Plan Friday") && !pages.Hits.Any(h=>h.Contains("Thursday")),"Friday on the button and in the field",string.Join(", ",pages.Hits));
                pages.Hits.Clear();await Page("blank");
                Finished(await Do("weekly plan"));Check(await Hit("plan Thursday Plan Thursday"),"the job itself is still for Thursday",string.Join(", ",pages.Hits));
            });
            await Part("34 One step by voice",async()=>{
                if(jobs.Find("weekly plan")==null){Skip("needs the job of part 33");return;}
                string reply=await Say("step 2 of my weekly plan job should press Monday");
                Check(reply.Contains("Press “Monday”? Now it is: Press “Thursday”"),"it says both",reply);
                reply=await Say("yes");Check(reply.Contains("Step 2 is now: Press “Monday”"),"changed",reply);
                pages.Hits.Clear();await Page("blank");Finished(await Do("weekly plan"));Check(await Hit("plan Monday Plan Thursday"),"it presses Monday now",string.Join(", ",pages.Hits));
                await Page("days");
                reply=await Say("let me show you step 2 of my weekly plan job");Check(reply.Contains("Do only step 2") && jobSign?.InSight==true,"only that step is shown, with the sign",reply);
                await Task.Delay(400);await Person("click",browser,"Button","Friday");await Task.Delay(500);
                reply=await Say("done");Check(reply.Contains("in place of step 2") && reply.Contains("Press “Friday”"),"it asks before it takes its place",reply);
                reply=await Say("yes");Check(jobWatch==null && jobs.Find("weekly plan")!.Steps is {Count:4} s && s[1].Name=="Friday","in the same place",reply);
                pages.Hits.Clear();await Page("blank");Finished(await Do("weekly plan"));Check(await Hit("plan Friday Plan Thursday"),"it presses Friday now",string.Join(", ",pages.Hits));
            });
            await Part("35 A new name where it stopped",async()=>{
                if(jobs.Find("weekly plan")==null){Skip("needs the job of part 33");return;}
                pages.Moved=true;pages.Hits.Clear();await Page("blank");
                string reply=await Do("weekly plan");Check(reply.Contains("can’t find “Show plan”") && pages.Hits.Count==0,"it stops at the button that is gone",reply);
                reply=await Say("it's called Present it now");Check(reply.Contains("Press “Present it”?"),"it asks",reply);
                reply=await Say("yes");Check(reply.Contains("Say “continue”") && pages.Hits.Count==0,"kept, and nothing pressed yet",reply);
                Finished(await Say("continue"));Check(await Hit("plan Friday Plan Thursday"),"and it goes on from there",string.Join(", ",pages.Hits));
                pages.Moved=false;
            });
            await Part("36 The list from Settings",async()=>{
                OpenTaughtJobs(this,new());await Task.Delay(900);
                Check(jobsWindow is {IsVisible:true},"the button opens the list");
                await Say("rename my weekly plan job to day plan");Check(jobs.Find("day plan")!=null,"renamed by voice");
                string reply=await Say("delete my day plan job");Check(reply.Contains("can’t be brought back"),"deleting asks",reply);
                await Say("yes");Check(jobs.Find("day plan")==null,"deleted");jobsWindow?.Close();
            });
            // --- Interruptions
            await Part("37 It goes on by itself after a box",async()=>{
                await Person("desk");await Person("window","Practice desk","5000");
                await Teach("desk work",async()=>{await Person("click","Practice desk","Button","Make list");await Person("click","Practice desk","Button","Sort list");},"Press Make list > Press Sort list");
                await Person("ask","Practice notice");
                string reply=await Do("desk work");Check(reply.Contains("the box “Practice notice” is in the way") && reply.Contains("I’ll go on"),"it waits",reply);
                await Task.Delay(4000);Check(await Person("counts")=="1 1" && await Person("asked")=="open","it does nothing while the box is there",await Person("counts"));
                await Person("answer");long gone=Now;
                Check(await Until(()=>Answer.Text.StartsWith("I did "),15000),"it goes on without a word",Answer.Text);
                Log($"  went on {Now-gone} ms after the box was gone");
                Check(await Person("counts")=="2 2","each step once",await Person("counts"));
                // Over and over with "stop": then it stays quiet.
                await Person("ask","Practice notice");await Do("desk work");await Say("stop");await Person("answer");
                await Task.Delay(6000);Check(await Person("counts")=="2 2","“stop” ends the waiting",await Person("counts"));
                await Person("shut");
            });
            if(only.Contains("39"))await Part("39 Fourteen minutes of watching",async()=>{ // Only when asked for. It needs a longer time limit.
                // The same clicks without watching first, so what Godview does anyway is known. It stops by itself after fifteen minutes.
                await Person("desk");await Person("window","Practice desk","5000");
                async Task<double> Busy(int seconds){
                    var self=System.Diagnostics.Process.GetCurrentProcess();var used=self.TotalProcessorTime;long from=Now;
                    for(int i=0;Now-from<seconds*1000L;i++){if(i%5==0)await Person("click","Practice desk","Button",i%2==0?"Make list":"Sort list");await Task.Delay(8000);}
                    self.Refresh();return (self.TotalProcessorTime-used).TotalMilliseconds/(Now-from)/Environment.ProcessorCount*100;
                }
                double before=await Busy(180);
                await Say("watch me do my long desk job");
                double during=await Busy(840);
                Log($"  processor: {before:F2} percent without watching, {during:F2} percent while watching, {Environment.ProcessorCount} processors");
                Check(jobWatch!=null,"it still watches after fourteen minutes",Answer.Text);
                Check(during<5,"under 5 percent of the processor",during.ToString("F2"));
                await Say("don't save it");await Person("shut");
            });
            await Part("38 The page is loaded again before the yes",async()=>{
                await Page("letter");
                await Teach("letter",async()=>{await Person("click",browser,"Edit","Subject");await Person("type","Hello Ann");await Person("click",browser,"Button","Send letter");},"Go http://127.0.0.1/letter > Fill Subject > Press Send letter","keep them");
                pages.Hits.Clear();await Page("blank");
                string reply=await Do("letter");Check(reply.Contains("Press “Send letter”?"),"it asks to send",reply);
                await Person("click",browser,"Document|Pane","Practice letter");await Person("key","F5");await Task.Delay(1500);
                Check(await Person("text",browser,"Edit","Subject")=="","the page lost the words",await Person("text",browser,"Edit","Subject"));
                reply=await Say("yes");Check(reply.Contains("“Subject” is empty now") && !pages.Hits.Any(h=>h.StartsWith("letter")),"it sees that and sends nothing",reply);
                reply=await Say("yes");Check(reply.Contains("Press “Send letter”?"),"typed again, and it asks",reply);
                Finished(await Say("yes"));Check(await Hit("letter Hello Ann") && pages.Hits.Count(h=>h.StartsWith("letter"))==1,"sent once, with the words",string.Join(", ",pages.Hits));
            });
            await Part("23 A reminder rings on time",async()=>{
                long asked=Now;string reply=await Say("remind me in one minute to stretch");
                var item=waiting.Items.FirstOrDefault();
                Check(item!=null,"it is on the list",reply);
                if(item==null)return;
                await Until(()=>item.State==WaitingState.Ringing,100000);
                double late=(DateTimeOffset.UtcNow-item.Due).TotalSeconds;
                Check(item.State==WaitingState.Ringing && late<3,"it rings within three seconds of its time",$"{late:0.0} s late, {(Now-asked)/1000.0:0.0} s after it was asked");
                waiting.Remove(item);WaitingChanged();
            });
            await Part("32 An action that waited, after an earlier request",async()=>{
                await Person("close","Settings");
                foreach(var (words,right) in new[]{("in one minute set the volume to 30","volume is 30|0x80070490|no speaker or headphones"),("in one minute open Bluetooth settings","Bluetooth")}){
                    await Say("open File Explorer");
                    string reply=await Say(words);
                    var item=waiting.Items.FirstOrDefault();
                    Check(item!=null,"it is on the list",reply);
                    if(item==null)continue;
                    Answer.Text="";
                    await Until(()=>!waiting.Items.Contains(item),100000);await Until(()=>session==null && Answer.Text!="",15000);await Task.Delay(500);
                    // A computer without sound can only say so. What counts is that the action itself was tried.
                    Check(Regex.IsMatch(Answer.Text,right) && !Answer.Text.Contains("couldn’t start"),"“"+words+"” is done at its time",Answer.Text);
                }
                Check(await Person("title","Settings")!="","Settings is open",await Person("titles"));
                await Person("close","Settings");await Person("close","File Explorer");
            });
            await Part("22 A routine made by talking",async()=>{
                foreach(string open in new[]{"Older","Papers","Invoices","Scans","made-up folder","File Explorer","Google Chrome"})await Person("close",open);
                Log("  apps: "+Apps.Catalog(""));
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
            await Part("21 The file",()=>{
                var again=new JobStore(Path.Combine(Folder,"shown-jobs.bin"),b=>System.Security.Cryptography.ProtectedData.Protect(b,null,System.Security.Cryptography.DataProtectionScope.CurrentUser),b=>System.Security.Cryptography.ProtectedData.Unprotect(b,null,System.Security.Cryptography.DataProtectionScope.CurrentUser));
                Check(again.List().Count==jobs.List().Count && again.List().Count>0,"all jobs are there after a restart",again.List().Count.ToString());
                string raw=Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(Folder,"shown-jobs.bin")));
                Check(!raw.Contains("Notepad") && !raw.Contains("Customer"),"the file can’t be read without this account");
                return Task.CompletedTask;
            });
        }catch(Exception e){failed++;Log("FAIL "+part+": "+e);}
        finally{
            Log($"{(failed==0 && passed>0?"PASS":"END")} show once · passed={passed} failed={failed} skipped={skipped}");
            try{person?.StandardInput.Close();}catch(Exception e) when(e is IOException or InvalidOperationException){}
            Environment.ExitCode=failed==0?0:1;
            Close();
        }
    }
}
