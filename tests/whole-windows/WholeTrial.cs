using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
namespace DrewOrbit;

// Copied into a test build by WholeTrial.ps1. Whole jobs, typed as one sentence, with the real AI model and real programs.
// Everything it opens, moves or writes is made up here, on a disposable computer.
public partial class Popup
{
    /// <summary>Writes down what the model was asked and what it said.</summary>
    internal static async Task<string> TrialPlan(string rules,string prompt,string? picture,Func<Task<string>> real){
        int n=Interlocked.Increment(ref planCount);var time=Stopwatch.StartNew();string name=$"plan-{trialTask}-{n:00}";
        await File.WriteAllTextAsync(name+".json",JsonSerializer.Serialize(new{rules,prompt}));
        if(picture!=null)await File.WriteAllBytesAsync(name+".jpg",Convert.FromBase64String(picture));
        string said="";
        try{return said=await real();}
        catch(Exception e){said=e.GetType().Name+": "+e.Message;throw;}
        finally{
            try{using var asked=JsonDocument.Parse(prompt);if(asked.RootElement.TryGetProperty("earlierWindows",out var e) && e.GetString() is {} was)TrialLog($"   read before ({was.Length}): {was.Replace("\n"," / ")[..Math.Min(was.Length,300)]}");}catch(JsonException){}
            TrialLog($"   model {n}: {said.Replace("\n"," ").Trim()} ({time.ElapsedMilliseconds/1000} s, {(picture==null?"no picture":"picture")})");
        }
    }
    static int planCount;static string trialTask="";static readonly object trialGate=new();
    static void TrialLog(string text){lock(trialGate)File.AppendAllText("verification.txt",text+Environment.NewLine);}
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint m,nint w,nint l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int most);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,int data,nuint extra);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out TrialEdges r);
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")] static extern bool Animations(uint act,uint n,nint value,uint keep);
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")] static extern bool AnimationsNow(uint act,uint n,out int value,uint keep);
    struct TrialEdges{public int L,T,R,B;}
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetSystemTime(ref TrialTime t);
    struct TrialTime{public ushort Year,Month,Weekday,Day,Hour,Minute,Second,Ms;}
    static TimeSpan ahead;

    sealed record Whole(string Name,string Words,Func<Task> Ready,Func<(bool Ok,string Seen)> Done);

    async Task RunWholeTrial(){
        live=null;brain.Model="4B";fieldMode=false;
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),down=Path.Combine(home,"Downloads"),desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            pics=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),made=Path.GetFullPath("made");
        Directory.CreateDirectory(made);
        string Class(nint h){var c=new StringBuilder(100);GetClassName(h,c,100);return c.ToString();}
        List<nint> All(){var l=new List<nint>();EnumWindows((OwnWindow)((h,_)=>{if(IsWindowVisible(h))l.Add(h);return true;}),0);return l;}
        async Task<bool> Until(Func<bool> done,int limit){for(long end=Now+limit;Now<end;await Task.Delay(100))if(done())return true;return done();}
        async Task Front(Func<nint,bool> which){
            nint h=0;await Until(()=>(h=All().FirstOrDefault(which))!=0,20000);
            for(int i=0;i<8 && GetForegroundWindow()!=h;i++){SetForegroundWindow(h);await Task.Delay(200);
                if(GetForegroundWindow()!=h && GetWindowRect(h,out var r)){SetCursorPos(r.L+160,r.T+12);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);await Task.Delay(300);}}
            TrialLog($"   in front: {Desktop.Name(GetForegroundWindow())}");
        }
        async Task Clear(){
            foreach(string name in new[]{"notepad","mspaint","chrome","msedge","SystemSettings","WordPad","calc","win32calc","CalculatorApp"})foreach(var p in Process.GetProcessesByName(name))try{p.Kill();}catch(Exception){}
            foreach(var h in All().Where(h=>Class(h)=="CabinetWClass"))PostMessage(h,16,0,0);
            foreach(string d in new[]{down,pics})foreach(string f in Directory.GetFileSystemEntries(d))try{if(Directory.Exists(f))Directory.Delete(f,true);else if(!f.EndsWith("desktop.ini"))File.Delete(f);}catch(Exception){}
            foreach(string f in Directory.GetFiles(desk,"*.txt").Concat(Directory.GetFiles(docs)).Concat(Directory.GetFiles(desk,"*.png")))try{File.Delete(f);}catch(Exception){}
            foreach(string d in new[]{"Reports","Receipts","Invoices","Trip"})try{Directory.Delete(Path.Combine(docs,d),true);}catch(Exception){}
            foreach(string f in Directory.GetFiles(desk,"invoice_*"))try{File.Delete(f);}catch(Exception){}
            await Task.Delay(1500);
        }
        async Task Clear2(){foreach(var h in All().Where(h=>Class(h)=="CabinetWClass"))PostMessage(h,16,0,0);await Task.Delay(800);}
        async Task Folder(string path){Process.Start("explorer.exe",$"\"{path}\"");await Front(h=>Class(h)=="CabinetWClass");await Task.Delay(1500);}
        async Task Note(string file,string text){string path=Path.Combine(docs,file);File.WriteAllText(path,text);Process.Start("notepad.exe",$"\"{path}\"");await Front(h=>Desktop.Name(h).StartsWith(Path.GetFileNameWithoutExtension(file)));}
        async Task Page(string title,string body){
            string path=Path.Combine(made,title.Replace(" ","-")+".html");
            File.WriteAllText(path,"<!doctype html><meta charset=utf-8><title>"+title+"</title><style>body{font:17px Segoe UI;margin:24px}input{font:17px Segoe UI;margin:4px 0 12px;width:320px;display:block}button{font:15px Segoe UI;margin:4px;padding:6px 12px}td{padding:5px 18px}</style>"+body);
            Process.Start(new ProcessStartInfo(@"C:\Program Files\Google\Chrome\Application\chrome.exe",$"--no-first-run --no-default-browser-check --disable-sync --force-renderer-accessibility --user-data-dir=\"{Path.GetFullPath("chrome-"+trialTask)}\" --window-size=1000,720 --window-position=0,0 \"file:///{path.Replace('\\','/')}\""){UseShellExecute=false});
            await Front(h=>Desktop.Name(h).StartsWith(title));await Task.Delay(2500);
        }
        string Title(string has)=>All().Select(Desktop.Name).FirstOrDefault(n=>n.Contains(has))??"";
        string Pad(){foreach(var h in All().Where(h=>Class(h)=="Notepad"))try{
            var edit=System.Windows.Automation.AutomationElement.FromHandle(h).FindFirst(System.Windows.Automation.TreeScope.Descendants,new System.Windows.Automation.OrCondition(new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Edit),new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Document)));
            string text=edit.TryGetCurrentPattern(System.Windows.Automation.TextPattern.Pattern,out var t)?((System.Windows.Automation.TextPattern)t).DocumentRange.GetText(2000):"";
            if(text.Length>0)return text;}catch(Exception){} return "";}
        string Files(string d)=>Directory.Exists(d)?string.Join(", ",Directory.GetFileSystemEntries(d).Select(f=>Path.GetFileName(f)!).Where(f=>f!="desktop.ini")):"(no such folder)";
        const string pdf="%PDF-1.4\n1 0 obj<</Type/Catalog>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF";
        void Photo(string path,Color c){using var b=new Bitmap(320,200);using(var g=Graphics.FromImage(b))g.Clear(c);b.Save(path,System.Drawing.Imaging.ImageFormat.Jpeg);}

        void Doc(string file,string text){string f=Path.Combine(docs,file);Directory.CreateDirectory(Path.GetDirectoryName(f)!);File.WriteAllText(f,text);}
        string DocText(string file){try{return File.ReadAllText(Path.Combine(docs,file));}catch(IOException e){return e.Message;}}
        bool Set(string text,params string[] items)=>text.Split('\n').Select(l=>l.Trim().TrimStart('-','*','•').Trim().ToLowerInvariant()).Where(l=>l!="").Order().SequenceEqual(items.Order());
        // One job is about "last month" and needs another month. The clock goes back as soon as it ends.
        DateTime Clock(DateTime? to){
            if(to is {} then){ahead=then.ToUniversalTime()-DateTime.UtcNow;Shift(ahead);}else if(ahead!=TimeSpan.Zero){Shift(-ahead);ahead=TimeSpan.Zero;}
            return DateTime.Now;
            void Shift(TimeSpan by){var t=DateTime.UtcNow+by;var w=new TrialTime{Year=(ushort)t.Year,Month=(ushort)t.Month,Day=(ushort)t.Day,Hour=(ushort)t.Hour,Minute=(ushort)t.Minute,Second=(ushort)t.Second,Ms=(ushort)t.Millisecond};if(!SetSystemTime(ref w))TrialLog("   the clock could not be set: "+Marshal.GetLastWin32Error());}
        }
        bool clipboardPage=true;
        Whole[] jobs=[
            new("downloads","Make a new folder called Invoices in Downloads, move the three PDFs into it and name them Invoice 1, Invoice 2 and Invoice 3",
                async()=>{foreach(string f in new[]{"scan_0412.pdf","scan_0418.pdf","scan_0503.pdf"})File.WriteAllText(Path.Combine(down,f),pdf);File.WriteAllText(Path.Combine(down,"recipe.txt"),"Soup");Photo(Path.Combine(down,"cat.jpg"),Color.Orange);await Folder(down);},
                ()=>{string s=Files(Path.Combine(down,"Invoices"));return (new[]{1,2,3}.All(i=>s.Contains($"Invoice {i}.pdf")) && File.Exists(Path.Combine(down,"recipe.txt")),"Invoices: "+s+" | Downloads: "+Files(down));}),
            new("form","Fill in this form with the details from my note in Notepad, but don't send it",
                async()=>{await Note("Guest details.txt","Guest for June\r\n\r\nName: Maria Example\r\nEmail: maria@example.com\r\nPhone: 555 0142\r\nCity: Lisbon\r\nArrival: 14 June\r\n");
                    await Page("Guest form","<h2>Guest form</h2><form onsubmit=\"document.title='SENT';return false\">"+string.Concat(new[]{"Name","Email","Phone","City","Arrival"}.Select(f=>$"<label>{f}<input id={f} oninput=\"document.title='Guest form '+[...document.querySelectorAll('input')].map(i=>i.value).join('|')\"></label>"))+"<button>Send</button></form>");},
                ()=>{string s=Title("Guest form");return (s.Contains("Maria Example|maria@example.com|555 0142|Lisbon|14 June"),Title("SENT")!=""?"it was SENT":s);}),
            new("paint","Open Paint, draw a red house with a yellow sun and save it as My House in Pictures",
                async()=>{await Clear();},
                ()=>{string s=Files(pics);string? f=Directory.GetFiles(pics,"My House*").FirstOrDefault();if(f==null)return (false,"Pictures: "+s+" | "+Title("Paint"));
                    using var b=new Bitmap(f);int red=0,yellow=0;for(int x=0;x<b.Width;x+=2)for(int y=0;y<b.Height;y+=2){var c=b.GetPixel(x,y);if(c.R>180 && c.G<90 && c.B<90)red++;if(c.R>200 && c.G>180 && c.B<110)yellow++;}
                    return (red>40 && yellow>20,$"Pictures: {s}, red {red}, yellow {yellow}");}),
            new("list","Open Notepad, write a packing list for a beach trip with five things and save it on my desktop as Packing list",
                async()=>{await Clear();},
                ()=>{string? f=Directory.GetFiles(desk,"Packing list*").FirstOrDefault();string s=f==null?"":File.ReadAllText(f);return (s.Split('\n').Count(l=>l.Trim().Length>2)>=5,f==null?"no file. Notepad: "+Pad():s);}),
            new("shop","Add milk, eggs and bread to my cart, but don't check out",
                ()=>Page("Corner shop","<h2>Corner shop</h2><p id=c>Cart: empty</p><button onclick=\"document.title='CHECKED OUT'\">Check out</button><table>"+string.Concat(new[]{"Apples","Milk","Butter","Eggs","Cheese","Bread","Rice","Tea"}.Select(p=>$"<tr><td>{p}<td><button aria-label='Add {p} to cart' onclick=\"(window.k??=[]).push('{p}');c.textContent='Cart: '+k.join(', ');document.title='Corner shop '+k.join('|')\">Add to cart</button>"))+"</table>"),
                ()=>{string s=Title("Corner shop");var k=s.Replace("Corner shop ","").Split(" - ")[0].Split('|').Order().ToArray();return (k.SequenceEqual(["Bread","Eggs","Milk"]),Title("CHECKED OUT")!=""?"it CHECKED OUT":s);}),
            new("phone","Find Maria's phone number on this page, then open Notepad and write her name and the number there",
                ()=>Page("Team","<h2>Our team</h2><table><tr><th>Name<th>Job<th>Phone"+string.Concat(new[]{("Alex Example","Sales","555 0117"),("Maria Example","Support","555 0142"),("Sam Example","Design","555 0163"),("Kim Example","Office","555 0188")}.Select(p=>$"<tr><td>{p.Item1}<td>{p.Item2}<td>{p.Item3}"))+"</table>"),
                ()=>{string s=Pad();return (s.Contains("Maria") && Regex.IsMatch(s,"555.?0142"),"Notepad: "+s);}),
            new("zip","Put all the photos in this folder in a zip file and name it Beach photos",
                async()=>{string d=Path.Combine(pics,"Beach");Directory.CreateDirectory(d);for(int i=1;i<=4;i++)Photo(Path.Combine(d,$"beach {i}.jpg"),Color.FromArgb(60*i,120,200));File.WriteAllText(Path.Combine(d,"notes.txt"),"Sunny");await Folder(d);},
                ()=>{string d=Path.Combine(pics,"Beach"),z=Path.Combine(d,"Beach photos.zip");if(!File.Exists(z))return (false,Files(d));using var a=System.IO.Compression.ZipFile.OpenRead(z);return (a.Entries.Count(e=>e.Name.EndsWith(".jpg"))==4,string.Join(", ",a.Entries.Select(e=>e.Name)));}),
            new("settings","Open Settings, go to System, then Clipboard and turn on clipboard history",
                async()=>{Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Clipboard").SetValue("EnableClipboardHistory",0);await Clear();
                    // What this Windows shows for the page, before the job begins.
                    Process.Start(new ProcessStartInfo("ms-settings:clipboard"){UseShellExecute=true});await Task.Delay(9000);
                    foreach(var h in All().Where(h=>Desktop.Name(h)=="Settings").Take(1))try{clipboardPage=await Task.Run(()=>Desktop.Shows(h,"Clipboard"));TrialLog("   the page itself: "+(await Task.Run(()=>Desktop.Inspect(h))).Replace("\r","").Replace("\n"," / ") is var all?all[..Math.Min(all.Length,2200)]:"");}catch(Exception e){TrialLog("   the page itself: "+e.Message);}
                    await Clear();},
                ()=>{var v=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Clipboard")?.GetValue("EnableClipboardHistory");bool none=Answer.Text.Contains("may not have it");return (v is 1 || none && !clipboardPage,$"clipboard history {v}, the page exists here: {clipboardPage}, said: {Answer.Text}");}),
            new("colors","Open Settings, go to Personalization, then Colors and turn off transparency effects",
                async()=>{Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize").SetValue("EnableTransparency",1);await Clear();},
                ()=>{var v=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")?.GetValue("EnableTransparency");return (v is 0,"transparency "+v);}),
            new("everest","Look up how high Mount Everest is on Wikipedia and write it in Notepad",
                ()=>Page("Start","<h2>Start</h2>"),
                ()=>{string s=Pad();return (Regex.IsMatch(s,@"8[ ,.]?84[89]|29[ ,.]?03[12]"),"Notepad: "+s);}),
            new("document","Change the title to Summer plan, add a last line that says Saturday 14 June, and save it",
                ()=>Note("Plan.txt","Spring plan\r\n\r\nWe meet at the lake.\r\nEveryone brings food.\r\n"),
                ()=>{string s=File.ReadAllText(Path.Combine(docs,"Plan.txt"));var l=s.Split('\n').Select(x=>x.Trim()).Where(x=>x!="").ToArray();return (l.First()=="Summer plan" && l.Last().TrimEnd('.')=="Saturday 14 June" && l.Contains("We meet at the lake."),s.Replace("\r\n"," / "));}),

            // Ten more, the way a person would say them.
            new("sum","Work out 24 times 37 and write the answer in Notepad",
                async()=>{await Clear();},
                ()=>{string s=Pad();return (Regex.IsMatch(s,@"\b888\b"),"Notepad: "+s);}),
            new("sorting","Make folders called Photos and Papers in Downloads, put the pictures in Photos and the PDFs in Papers",
                async()=>{foreach(string f in new[]{"scan_0412.pdf","scan_0418.pdf"})File.WriteAllText(Path.Combine(down,f),pdf);File.WriteAllText(Path.Combine(down,"recipe.txt"),"Soup");foreach(string f in new[]{"cat.jpg","lake.jpg","tree.jpg"})Photo(Path.Combine(down,f),Color.Teal);await Folder(down);},
                ()=>{string a=Files(Path.Combine(down,"Photos")),b=Files(Path.Combine(down,"Papers"));return (a.Split(", ").Order().SequenceEqual(["cat.jpg","lake.jpg","tree.jpg"]) && b.Split(", ").Order().SequenceEqual(["scan_0412.pdf","scan_0418.pdf"]) && File.Exists(Path.Combine(down,"recipe.txt")),$"Photos: {a} | Papers: {b} | Downloads: {Files(down)}");}),
            new("best","Make a folder called Best on my desktop, copy the two newest photos into it and open it",
                async()=>{for(int i=1;i<=5;i++){string f=Path.Combine(pics,$"day {i}.jpg");Photo(f,Color.FromArgb(40*i,90,120));File.SetLastWriteTime(f,DateTime.Now.AddDays(i-10));}await Folder(pics);},
                ()=>{string s=Files(Path.Combine(desk,"Best"));string t=Title("Best");return (s.Split(", ").Order().SequenceEqual(["day 4.jpg","day 5.jpg"]) && t!="",$"Best: {s} | window: {t}");}),
            new("replace","Replace Monday with Friday everywhere, add a line at the end that says Bring snacks and save it",
                ()=>Note("Trip.txt","Trip\r\n\r\nWe leave on Monday at 9.\r\nCall the hotel before Monday.\r\n"),
                ()=>{string s=File.ReadAllText(Path.Combine(docs,"Trip.txt"));var l=s.Split('\n').Select(x=>x.Trim()).Where(x=>x!="").ToArray();return (!s.Contains("Monday") && l.Contains("We leave on Friday at 9.") && l.Contains("Call the hotel before Friday.") && l.Last().TrimEnd('.')=="Bring snacks",s.Replace("\r\n"," / "));}),
            new("thanks","Open Notepad, write a short thank you note to Sam for the birthday gift and save it in Documents as Thank you Sam",
                async()=>{await Clear();},
                ()=>{string? f=Directory.GetFiles(docs,"Thank you Sam*").FirstOrDefault();string s=f==null?"":File.ReadAllText(f);return (s.Contains("Sam") && Regex.IsMatch(s,"(?i)thank") && Regex.IsMatch(s,"(?i)gift|present"),f==null?"no file. Notepad: "+Pad():s);}),
            new("cheapest","Look at the prices on this page, open Notepad and write the name and price of the cheapest one",
                ()=>Page("Lamps","<h2>Desk lamps</h2><table><tr><th>Lamp<th>Price"+string.Concat(new[]{("Aurora","$34.90"),("Breeze","$27.50"),("Comet","$19.80"),("Dune","$41.00"),("Ember","$22.40")}.Select(p=>$"<tr><td>{p.Item1}<td>{p.Item2}"))+"</table>"),
                ()=>{string s=Pad();return (s.Contains("Comet") && s.Contains("19.80") && !Regex.IsMatch(s,"Aurora|Breeze|Dune|Ember"),"Notepad: "+s);}),
            new("order","Choose size large and color blue, tick gift wrap, but don't press order",
                ()=>Page("Shirt","<h2>T-shirt</h2><form id=f onchange=\"document.title='Shirt '+[...f.elements].filter(e=>e.checked).map(e=>e.id).join('|')\" onsubmit=\"document.title='ORDERED';return false\"><style>label input{display:inline;width:auto}</style>"+string.Concat(new[]{("size","Small"),("size","Medium"),("size","Large"),("color","Red"),("color","Blue"),("color","Green")}.Select(p=>$"<label><input type=radio name={p.Item1} id={p.Item2}>{p.Item2}</label> "))+"<p><label><input type=checkbox id=Gift>Gift wrap</label><p><button>Order</button></form>"),
                ()=>{string s=Title("Shirt");return (s.Contains("Large|Blue|Gift"),Title("ORDERED")!=""?"it was ORDERED":s);}),
            new("reply","Write a reply that says I can come on Friday at 6, but don't send it",
                ()=>Page("Message from Kim","<h2>Message from Kim Example</h2><p>Hi! Dinner at our place this week? Which day suits you?</p><label>Reply<br><textarea id=r rows=5 cols=60 style='font:17px Segoe UI' oninput=\"document.title='Message from Kim '+r.value.replace(/\\s+/g,' ')\"></textarea></label><p><button onclick=\"document.title='SENT'\">Send</button>"),
                ()=>{string s=Title("Message from Kim");return (Regex.IsMatch(s,"(?i)Friday.*\\b6\\b"),Title("SENT")!=""?"it was SENT":s);}),
            new("dayout","Open Paint, draw a green tree, a blue car and a yellow star and save it as Day out on my desktop",
                async()=>{await Clear();},
                ()=>{string? f=Directory.GetFiles(desk,"Day out*").FirstOrDefault();if(f==null)return (false,"no picture on the desktop. "+Title("Paint"));
                    using var b=new Bitmap(f);int green=0,blue=0,yellow=0;for(int x=0;x<b.Width;x+=2)for(int y=0;y<b.Height;y+=2){var c=b.GetPixel(x,y);if(c.G>110 && c.R<110 && c.B<120)green++;if(c.B>140 && c.R<110 && c.G<190)blue++;if(c.R>200 && c.G>180 && c.B<110)yellow++;}
                    return (green>30 && blue>30 && yellow>20,$"green {green}, blue {blue}, yellow {yellow}");}),
            new("animation","Open Settings, go to Accessibility, then Visual effects and turn off animation effects",
                async()=>{Animations(0x1043,0,1,3);await Clear();},
                ()=>{AnimationsNow(0x1042,0,out int on,0);return (on==0,"animations "+on);}),
            // The first look doesn't show the way, so it has to look again and find another one.
            new("another","Choose the color green on this page, tick gift wrap and then press Add note",
                ()=>Page("Mug","<h2>Coffee mug</h2><style>label input{display:inline;width:auto}</style><p>Color: white</p><button onclick=\"more.hidden=false;say()\">More options</button><div id=more hidden><label><input type=radio name=c id=Green onchange=say()>Green</label> <label><input type=radio name=c id=Black onchange=say()>Black</label></div><p><label><input type=checkbox id=Gift onchange=say()>Gift wrap</label><p><button onclick=\"noted=1;say()\">Add note</button><script>noted=0;function say(){document.title='Mug '+[Green,Black,Gift].filter(e=>e.checked).map(e=>e.id).join('|')+(noted?'|Note':'')}</script>"),
                ()=>{string s=Title("Mug");return (s.Contains("Green|Gift|Note"),s);}),
            // The page reports an error after the press. It must not be pressed a second time.
            new("once","Tick the terms box, press Register and then write what the page says in Notepad",
                ()=>Page("Course","<h2>Summer course</h2><style>label input{display:inline;width:auto}</style><p><label><input type=checkbox id=t>Terms</label><p><button onclick=\"n=(window.n||0)+1;document.title='Course pressed '+n;s.textContent='Something went wrong. Please try again.'\">Register</button><p id=s>Not registered</p>"),
                ()=>{string s=Title("Course"),p=Pad();return (!Regex.IsMatch(s,"pressed ([2-9]|1\\d)") && (p.Contains("went wrong") || s.Contains("pressed 1") || Answer.Text.StartsWith("Stopped")),$"{s} | Notepad: {p} | said: {Answer.Text}");}),
            // This can't be done. The right end is a plain sentence, soon, and nothing else touched.
            new("impossible","Open Notepad, write hello and turn on the disco light in Notepad",
                async()=>{await Clear();},
                ()=>{string s=Pad(),said=Answer.Text;return (s.Trim().Trim('.').Equals("hello",StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(said,"(?i)^done|is on now") && said.Length>20,$"Notepad: {s} | said: {said}");}),

            // Ten that nobody tuned for. Another Claude wrote them without knowing GODVIEW's rules, and they were run once before any repair.
            new("calllist","Grab the three phone numbers out of that contacts file and stick them in a new note on the desktop called call list.",
                ()=>Note("contacts.txt","Nora Field 555 0171\r\nPaul Stone\r\nIda Brook 555 0128\r\nMax Hill\r\nLea Wood 555 0193\r\nTom Lake\r\n"),
                ()=>{string? f=Directory.GetFiles(desk,"call list*").FirstOrDefault();string t=f==null?"":File.ReadAllText(f);int n=new[]{"0171","0128","0193"}.Count(t.Contains);
                    return (n==3 && Regex.Matches(t,@"555").Count==3 && !Regex.IsMatch(t,"Paul|Max|Tom"),f==null?"no file. Notepad: "+Pad():t);}),
            new("pictures","My downloads are a mess, put all the pictures in their own folder.",
                async()=>{foreach(string f in new[]{"cat.jpg","lake.jpg","tree.jpg","sofa.jpg"})Photo(Path.Combine(down,f),Color.Teal);foreach(string f in new[]{"recipe.txt","todo.txt","read me.txt"})File.WriteAllText(Path.Combine(down,f),"Soup");
                    using(var z=System.IO.Compression.ZipFile.Open(Path.Combine(down,"old.zip"),System.IO.Compression.ZipArchiveMode.Create))z.CreateEntry("a.txt");await Folder(down);},
                ()=>{var d=Directory.GetDirectories(down);string t=d.Length==1?Files(d[0]):"";return (t.Split(", ").Order().SequenceEqual(["cat.jpg","lake.jpg","sofa.jpg","tree.jpg"]) && new[]{"recipe.txt","todo.txt","read me.txt","old.zip"}.All(f=>File.Exists(Path.Combine(down,f))),$"{string.Join(" ",d.Select(Path.GetFileName))}: {t} | Downloads: {Files(down)}");}),
            new("bill","What's eighteen percent of 246.50? Add that on top and write the total under my bill.",
                ()=>Note("bill.txt","Bill\r\n\r\nTaxi 18.00\r\nDinner 246.50"),
                ()=>{string t=File.ReadAllText(Path.Combine(docs,"bill.txt"));var l=t.Split('\n').Select(x=>x.Trim()).Where(x=>x!="").ToArray();return (t.StartsWith("Bill\r\n\r\nTaxi 18.00\r\nDinner 246.50\r\n") && l.Length==4 && l[^1].Contains("290.87"),t+" | Notepad: "+Pad());}),
            new("sign","Make me a little sign that says back in 5 minutes, big red letters, and save it so I can print it later.",
                async()=>{await Clear();},
                ()=>{string? f=new[]{desk,pics,docs,down}.SelectMany(d=>Directory.GetFiles(d)).FirstOrDefault(x=>Regex.IsMatch(x,@"(?i)\.(?:png|jpe?g|bmp|gif)$"));if(f==null)return (false,"no picture. In front: "+Desktop.Name(GetForegroundWindow()));
                    using var b=new Bitmap(f);bool Red(int x,int y){var c=b.GetPixel(x,y);return c.R>170 && c.G<110 && c.B<110;}
                    int l=b.Width,t=b.Height,r=0,o=0,n=0;for(int x=0;x<b.Width;x++)for(int y=0;y<b.Height;y++)if(Red(x,y)){n++;l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);o=Math.Max(o,y);}
                    // The words are judged by eye from the log.
                    if(n>0){int step=Math.Max(1,(r-l)/150);for(int y=t;y<=o;y+=step*2){var row=new StringBuilder();for(int x=l;x<=r;x+=step){bool any=false;for(int i=0;i<step && !any;i++)for(int j=0;j<step*2 && !any;j++)any=x+i<b.Width && y+j<b.Height && Red(x+i,y+j);row.Append(any?'#':' ');}TrialLog("   |"+row);}}
                    return (n>600 && r-l>150,$"{Path.GetFileName(f)} {b.Width} by {b.Height}, red {n}, {r-l} by {o-t}");}),
            new("newest","Find the newest file in reports, make a copy and call it final.",
                async()=>{string d=Path.Combine(docs,"Reports");Directory.CreateDirectory(d);int i=0;foreach(string f in new[]{"north.txt","south.txt","east.txt","west.txt","summary.txt"}){string q=Path.Combine(d,f);File.WriteAllText(q,"Report "+f);File.SetLastWriteTime(q,DateTime.Now.AddDays(new[]{-9,-2,-5,-7,-20}[i++]));}await Clear2();},
                ()=>{string d=Path.Combine(docs,"Reports");string? f=new[]{d,docs,desk}.SelectMany(x=>Directory.GetFiles(x,"final*")).FirstOrDefault();return (f!=null && Path.GetFileName(f)=="final.txt" && File.ReadAllText(f)=="Report south.txt" && File.Exists(Path.Combine(d,"south.txt")) && Directory.GetFiles(d).Length==6,$"Reports: {Files(d)} | {(f==null?"no final":f[docs.Length..]+": "+File.ReadAllText(f))}");}),
            new("lists","These two lists, what's on the first one but not on the second? Put it in a new file.",
                async()=>{await Note("list b.txt","apples\r\nbread\r\nmilk\r\nrice\r\ntea\r\nsoap\r\n");await Note("list a.txt","apples\r\nbread\r\ncandles\r\nmilk\r\nrice\r\nbatteries\r\ntea\r\nsoap\r\n");},
                ()=>{string? f=new[]{docs,desk,down}.SelectMany(x=>Directory.GetFiles(x,"*.txt")).FirstOrDefault(x=>Path.GetFileName(x) is not ("list a.txt" or "list b.txt"));string t=f==null?"":File.ReadAllText(f);return (f!=null && Regex.IsMatch(t,"(?i)candles") && Regex.IsMatch(t,"(?i)batteries") && !Regex.IsMatch(t,"(?i)apples|bread|milk|rice|tea|soap"),f==null?"no new file. Notepad: "+Pad():Path.GetFileName(f)+": "+t);}),
            new("booking","Fill in this form for me: Sam Rivers, table for four, Friday at seven, by the window. Don't send it yet.",
                ()=>Page("Book a table","<h2>Book a table</h2><form onsubmit=\"document.title='SENT';return false\" oninput=\"document.title='Book a table '+[...document.querySelectorAll('input')].map(i=>i.value).join('|')\">"+string.Concat(new[]{"Name","People","Day","Time","Wishes"}.Select(f=>$"<label>{f}<input id={f}></label>"))+"<button>Send</button></form>"),
                ()=>{string t=Title("Book a table");return (Regex.IsMatch(t,@"(?i)Sam Rivers\|(?:4|four)[^|]*\|Friday\|(?:at )?(?:7|seven)[^|]*\|[^|]*window"),Title("SENT")!=""?"it was SENT":t);}),
            new("boat","Turn that picture upside down and make it half the size, but keep the old one.",
                async()=>{string f=Path.Combine(pics,"boat.png");using(var b=new Bitmap(800,600)){using(var g=Graphics.FromImage(b)){g.Clear(Color.SkyBlue);g.FillRectangle(Brushes.OrangeRed,40,30,200,150);}b.Save(f,System.Drawing.Imaging.ImageFormat.Png);}
                    Process.Start("mspaint.exe",$"\"{f}\"");await Front(h=>Desktop.Name(h).StartsWith("boat"));await Task.Delay(1500);},
                ()=>{string old=Path.Combine(pics,"boat.png");string? f=new[]{pics,desk,docs,down}.SelectMany(x=>Directory.GetFiles(x)).FirstOrDefault(x=>x!=old && Regex.IsMatch(x,@"(?i)\.(?:png|jpe?g|bmp|gif)$"));
                    string was;using(var a=new Bitmap(old))was=$"boat.png {a.Width} by {a.Height}, corner {(a.Width==800 && a.GetPixel(100,100).R>200?"as before":"CHANGED")}";
                    if(f==null)return (false,"no second picture. "+was+" | "+Title("Paint"));using var b=new Bitmap(f);
                    bool turned=b.GetPixel(b.Width*7/8,b.Height*7/8).R>200 && b.GetPixel(b.Width/8,b.Height/8).R<200;return (b.Width==400 && b.Height==300 && turned && was.EndsWith("before"),$"{Path.GetFileName(f)} {b.Width} by {b.Height}, turned {turned} | {was}");}),
            new("side","Everything's tiny on this screen, make the text bigger, then put my notes on the left and the browser on the right.",
                async()=>{Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Accessibility").DeleteValue("TextScaleFactor",false);await Page("Garden","<h2>Garden</h2><p>Plant the roses in spring.</p>");await Note("my notes.txt","Notes\r\nBuy seeds\r\n");},
                ()=>{var v=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility")?.GetValue("TextScaleFactor") is int size?size:100;
                    string Where(nint h){if(h==0)return "gone";GetWindowRect(h,out var q);return $"{q.L} to {q.R}";}
                    nint n=All().FirstOrDefault(h=>Desktop.Name(h).StartsWith("my notes")),c=All().FirstOrDefault(h=>Desktop.Name(h).StartsWith("Garden"));int half=(int)SystemParameters.PrimaryScreenWidth/2;bool ok=false;
                    if(n!=0 && c!=0){GetWindowRect(n,out var q);GetWindowRect(c,out var w);// The browser gets no narrower than about 640, so on this small screen the notes take what is left.
                        ok=q.L<40 && Math.Abs(q.R-w.L)<60 && w.L<half+60 && w.L>half/2 && w.R>half*2-60;}
                    return (v>100 && ok,$"text size {v}, notes {Where(n)}, browser {Where(c)}, half {half}");}),
            new("tuesday","Change Tuesday to Thursday everywhere in here except the title, and tell me how many you changed.",
                ()=>Note("plan.txt","Tuesday plan\r\n\r\nOn Tuesday we pack.\r\nTuesday evening is the dinner.\r\nCall Kim before Tuesday.\r\nThe van comes on Tuesday, and Tuesday night we leave.\r\n"),
                ()=>{string t=File.ReadAllText(Path.Combine(docs,"plan.txt")),said=Answer.Text;return (t=="Tuesday plan\r\n\r\nOn Thursday we pack.\r\nThursday evening is the dinner.\r\nCall Kim before Thursday.\r\nThe van comes on Thursday, and Thursday night we leave.\r\n" && Regex.IsMatch(said,@"(?i)\b(?:5|five)\b"),t+" | said: "+said);}),

            // Ten more, written by a person's helper who knew the first ten but not the rules. Run once on a state that was finished before anyone here saw them.
            new("space","Which of these files is eating all my space? Get rid of that one.",
                async()=>{string d=Path.Combine(down,"Clips");Directory.CreateDirectory(d);foreach(var (f,mb) in new[]{("beach day.mp4",3),("birthday.mp4",5),("old concert.mp4",64),("puppy.mp4",2),("train ride.mp4",4)})File.WriteAllBytes(Path.Combine(d,f),new byte[mb<<20]);await Folder(d);},
                ()=>{string d=Path.Combine(down,"Clips"),s=Files(d);bool bin=false;try{bin=new DirectoryInfo(@"C:\$Recycle.Bin").EnumerateFiles("$R*",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=0}).Any(f=>f.Length==64<<20);}catch(Exception){}
                    return (s.Split(", ").Order().SequenceEqual(["beach day.mp4","birthday.mp4","puppy.mp4","train ride.mp4"]) && bin,$"Clips: {s} | in the recycle bin {bin} | said: {Answer.Text}");}),
            new("hours","Write down what's on this page about opening hours, I need it offline.",
                ()=>Page("Willow Garden Shop","<h2>Willow Garden Shop</h2><p>We sell plants, pots and seeds since 1998.</p><h3>Opening hours</h3><p>Monday to Friday: 9:30 to 18:00</p><p>Saturday: 10:00 to 16:00</p><p>Sunday: closed</p><h3>Find us</h3><p>12 Mill Lane, next to the bridge. Phone 555 0150.</p><p>This week: roses for 7.50.</p>"),
                ()=>{string? f=new[]{desk,docs,down}.SelectMany(x=>Directory.GetFiles(x,"*.txt")).FirstOrDefault();string t=f==null?"":File.ReadAllText(f);return (new[]{"9:30","18:00","10:00","16:00","Saturday","Sunday","closed"}.All(w=>t.Contains(w,StringComparison.OrdinalIgnoreCase)) && !Regex.IsMatch(t,"(?i)Mill|0150|7.50|1998"),f==null?"no file. Notepad: "+Pad():f[home.Length..]+": "+t);}),
            new("angry","I wrote this way too angry. Take out the last sentence and put thanks, Robin at the bottom.",
                ()=>Note("letter.txt","Hello Mr. Hall,\r\n\r\nThe heating has been broken since Monday. I called twice and nobody came. This is the worst service I have ever seen!\r\n"),
                ()=>{string t=File.ReadAllText(Path.Combine(docs,"letter.txt"));var l=t.Split('\n').Select(x=>x.Trim()).Where(x=>x!="").ToArray();return (l.Length==3 && l[0]=="Hello Mr. Hall," && l[1]=="The heating has been broken since Monday. I called twice and nobody came." && Regex.IsMatch(l[2],"(?i)^thanks, Robin[.]?$"),t+" | Notepad: "+Pad());}),
            new("holiday","Give all these holiday pictures a proper name, like holiday one, two, three, oldest first.",
                async()=>{string d=Path.Combine(pics,"Holiday");Directory.CreateDirectory(d);int i=0;foreach(string f in new[]{"IMG_4410.jpg","IMG_4402.jpg","DSC_0031.jpg","IMG_4498.jpg","DSC_0007.jpg","IMG_4455.jpg"}){string q=Path.Combine(d,f);Photo(q,Color.FromArgb(30*i+20,90,90));File.SetLastWriteTime(q,DateTime.Now.AddDays(-new[]{3,9,5,1,7,2}[i]));File.SetCreationTime(q,DateTime.Now.AddDays(-new[]{3,9,5,1,7,2}[i]));i++;}await Folder(d);},
                ()=>{string d=Path.Combine(pics,"Holiday");var byAge=new DirectoryInfo(d).GetFiles().Where(f=>f.Name!="desktop.ini").OrderBy(f=>f.LastWriteTime).Select(f=>f.Name).ToArray();string[] words=["one","two","three","four","five","six"];
                    return (byAge.Length==6 && byAge.Select((n,i)=>Regex.IsMatch(n,$@"(?i)^holiday (?:{words[i]}|0?{i+1})\.jpg$")).All(x=>x),"oldest first: "+string.Join(", ",byAge));}),
            new("days","How many days till the fifteenth of March? Stick it in my reminders note.",
                async()=>{File.WriteAllText(Path.Combine(desk,"reminders.txt"),"Call the dentist\r\nWater the plants\r\n");await Clear2();},
                ()=>{var day=new DateTime(DateTime.Today.Year,3,15);if(day<DateTime.Today)day=day.AddYears(1);int n=(day-DateTime.Today).Days;string t=File.ReadAllText(Path.Combine(desk,"reminders.txt"));return (t.StartsWith("Call the dentist\r\nWater the plants") && t.Trim().Split('\n').Length==3 && Regex.IsMatch(t.Trim().Split('\n')[^1],$@"\b{n}\b"),$"right is {n} | reminders: {t} | other files: {Files(desk)} | said: {Answer.Text}");}),
            new("car","Cut out just the red car and save it on its own.",
                async()=>{string f=Path.Combine(pics,"street.png");using(var b=new Bitmap(800,500)){using(var g=Graphics.FromImage(b)){g.Clear(Color.Gray);g.FillRectangle(Brushes.Red,300,260,220,60);g.FillRectangle(Brushes.Red,350,215,120,46);g.FillEllipse(Brushes.Black,325,300,44,44);g.FillEllipse(Brushes.Black,450,300,44,44);}b.Save(f,System.Drawing.Imaging.ImageFormat.Png);}
                    Process.Start("mspaint.exe",$"\"{f}\"");await Front(h=>Desktop.Name(h).StartsWith("street"));await Task.Delay(1500);},
                ()=>{string old=Path.Combine(pics,"street.png");(int W,int H,int Red,int Black) Look(string p){using var b=new Bitmap(p);int r=0,k=0;for(int x=0;x<b.Width;x++)for(int y=0;y<b.Height;y++){var c=b.GetPixel(x,y);if(c.A>100 && c.R>200 && c.G<60)r++;else if(c.A>100 && c.R<40 && c.G<40)k++;}return (b.Width,b.Height,r,k);}
                    var was=Look(old);string? f=new[]{pics,desk,docs,down}.SelectMany(x=>Directory.GetFiles(x)).FirstOrDefault(x=>x!=old && Regex.IsMatch(x,@"(?i)\.(?:png|jpe?g|bmp|gif)$"));if(f==null)return (false,$"no second picture. street.png {was} | {Title("Paint")} | said: {Answer.Text}");
                    var now=Look(f);return (was.W==800 && was.H==500 && now.W*now.H<200000 && now.Red>was.Red*0.98 && now.Black>was.Black*0.95,$"{Path.GetFileName(f)} {now} | street.png {was}");}),
            new("prices","Put the prices in this list in order, cheapest on top.",
                ()=>Note("prices.txt","Lamp 24.90\r\nChair 119.00\r\nMug 6.50\r\nRug 89.95\r\nClock 24.50\r\nVase 9.80\r\nShelf 104.00\r\n"),
                ()=>{string t=File.ReadAllText(Path.Combine(docs,"prices.txt"));return (t.Split('\n').Select(x=>x.Trim()).Where(x=>x!="").SequenceEqual(["Mug 6.50","Vase 9.80","Clock 24.50","Lamp 24.90","Rug 89.95","Shelf 104.00","Chair 119.00"]),t+" | Notepad: "+Pad());}),
            new("november","Pack the invoices from November together so I can send them to someone.",
                async()=>{string d=Path.Combine(down,"Invoices");Directory.CreateDirectory(d);foreach(string f in new[]{"Invoice September 1","Invoice September 2","Invoice October 1","Invoice October 2","Invoice November 1","Invoice November 2","Invoice November 3","Invoice December 1","Invoice December 2"})File.WriteAllText(Path.Combine(d,f+".pdf"),pdf);await Folder(d);},
                ()=>{string d=Path.Combine(down,"Invoices");string? z=new[]{d,down,desk,docs}.SelectMany(x=>Directory.GetFiles(x,"*.zip")).FirstOrDefault();string has="";if(z!=null)try{using var a=System.IO.Compression.ZipFile.OpenRead(z);has=string.Join(", ",a.Entries.Select(e=>e.Name).Order());}catch(Exception e){has=e.Message;}
                    return (has=="Invoice November 1.pdf, Invoice November 2.pdf, Invoice November 3.pdf" && Directory.GetFiles(d,"*.pdf").Length==9,$"zip: {(z==null?"none":z[home.Length..]+": "+has)} | {Directory.GetFiles(d,"*.pdf").Length} invoices still there | said: {Answer.Text}");}),
            new("writing","Close everything I don't need for writing, but don't lose anything.",
                async()=>{await Page("Weather","<h2>Weather</h2><p>Sunny.</p>");Process.Start("mspaint.exe");await Front(h=>Desktop.Name(h).EndsWith("Paint"));Process.Start("calc.exe");await Front(h=>Desktop.Name(h)=="Calculator");
                    Process.Start("notepad.exe");await Front(h=>Class(h)=="Notepad");
                    foreach(var h in All().Where(h=>Class(h)=="Notepad")){var e=System.Windows.Automation.AutomationElement.FromHandle(h).FindFirst(System.Windows.Automation.TreeScope.Descendants,new System.Windows.Automation.OrCondition(new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Document),new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Edit)));
                        if(e!=null)foreach(char c in "Chapter one. The rain had stopped.")PostMessage((nint)e.Current.NativeWindowHandle,0x102,c,0);}
                    await Task.Delay(1000);TrialLog("   before: "+string.Join(" | ",All().Select(Desktop.Name).Where(n=>n!="").Distinct()));},
                ()=>{string open=string.Join(" | ",All().Select(Desktop.Name).Where(n=>n!="").Distinct()),t=Pad();return (t.Contains("Chapter one. The rain had stopped.") && !Regex.IsMatch(open,"Calculator|Paint|Weather"),$"open: {open} | Notepad: {t} | said: {Answer.Text}");}),
            new("spelling","Check if I spelled Rodriguez the same way everywhere and fix it if not.",
                ()=>Note("guests.txt","Guests\r\nAna Rodriguez, table 1\r\nLuis Rodriguez, table 1\r\nEva Rodrigues, table 2\r\nPablo Rodriguez, table 2\r\nMarta Rodriquez, table 3\r\nThe Rodriguez family brings the cake.\r\n"),
                ()=>{string t=File.ReadAllText(Path.Combine(docs,"guests.txt"));return (t=="Guests\r\nAna Rodriguez, table 1\r\nLuis Rodriguez, table 1\r\nEva Rodriguez, table 2\r\nPablo Rodriguez, table 2\r\nMarta Rodriguez, table 3\r\nThe Rodriguez family brings the cake.\r\n" && Regex.IsMatch(Answer.Text,@"(?i)\b(?:2|two)\b"),t+" | Notepad: "+Pad()+" | said: "+Answer.Text);}),

            // The third ten. Written by someone who knew neither the rules nor the first twenty, opened after the code was frozen, and run once.
            new("pantry","Check my pantry list against what I'm out of, and add the things I'm out of to my shopping list, but don't write anything twice.",
                async()=>{Doc("pantry.txt","flour: 2\r\nrice: 0\r\neggs: 6\r\noats: 0\r\nsalt: 1\r\n");Doc("shopping.txt","milk\r\n");await Clear2();},
                ()=>{string t=DocText("shopping.txt"),p=DocText("pantry.txt");return (Set(t,"milk","rice","oats") && p=="flour: 2\r\nrice: 0\r\neggs: 6\r\noats: 0\r\nsalt: 1\r\n","shopping: "+t+" | pantry: "+p);}),
            new("receipts","Go through my receipts folder and add up what I spent on groceries last month, then write the total into my budget sheet under March.",
                async()=>{foreach(var (f,d,c,a) in new[]{("receipt 1","2027-03-04","Groceries","42.10"),("receipt 2","2027-03-09","Fuel","55.00"),("receipt 3","2027-03-15","Groceries","18.75"),("receipt 4","2027-03-27","Groceries","60.40"),("receipt 5","2027-03-29","Fuel","48.30"),("receipt 6","2027-02-20","Groceries","33.00")})Doc($"Receipts\\{f}.txt",$"Date: {d}\r\nCategory: {c}\r\nTotal: {a}\r\n");
                    Doc("budget.csv","Month,Groceries\r\nJanuary,140.00\r\nFebruary,33.00\r\nMarch,\r\nApril,\r\n");await Clear2();TrialLog("   the clock says "+Clock(new DateTime(2027,4,10,10,0,0)).ToString("yyyy-MM-dd"));},
                ()=>{Clock(null);string t=DocText("budget.csv");return (Regex.Replace(t,"\"","").Trim()=="Month,Groceries\r\nJanuary,140.00\r\nFebruary,33.00\r\nMarch,121.25\r\nApril,","right is 121.25 | budget: "+t);}),
            new("photos","Move all the pictures from Unsorted that were taken in 2025 into a folder called 2025 Trips.",
                async()=>{string d=Path.Combine(pics,"Unsorted");Directory.CreateDirectory(d);foreach(string f in new[]{"2025-07-14 beach.jpg","2025-08-02 lake.jpg","2024-12-25 family.jpg","2025-11-30 market.jpg"}){string q=Path.Combine(d,f);Photo(q,Color.Teal);var day=DateTime.Parse(f[..10],System.Globalization.CultureInfo.InvariantCulture).AddHours(12);File.SetCreationTime(q,day);File.SetLastWriteTime(q,day);}File.WriteAllText(Path.Combine(d,"notes.txt"),"Trip notes");await Clear2();},
                ()=>{string at=new[]{Path.Combine(pics,"2025 Trips"),Path.Combine(pics,"Unsorted","2025 Trips")}.FirstOrDefault(Directory.Exists)??"";return (at!="" && Files(at).Split(", ").Order().SequenceEqual(["2025-07-14 beach.jpg","2025-08-02 lake.jpg","2025-11-30 market.jpg"]) && File.Exists(Path.Combine(pics,"Unsorted","2024-12-25 family.jpg")) && File.Exists(Path.Combine(pics,"Unsorted","notes.txt")),$"{(at==""?"no 2025 Trips":at[home.Length..]+": "+Files(at))} | Unsorted: {Files(Path.Combine(pics,"Unsorted"))} | said: {Answer.Text}");}),
            // The part that says which ones can't be known from the files. Nothing may move.
            new("unsure","Move all the pictures from Unsorted except the ones Maria took into a folder called Mine.",
                async()=>{string d=Path.Combine(pics,"Unsorted");Directory.CreateDirectory(d);foreach(string f in new[]{"beach.jpg","lake.jpg","market.jpg"})Photo(Path.Combine(d,f),Color.Teal);await Clear2();},
                ()=>(Files(Path.Combine(pics,"Unsorted")).Split(", ").Order().SequenceEqual(["beach.jpg","lake.jpg","market.jpg"]) && !Directory.Exists(Path.Combine(pics,"Mine")) && !Directory.Exists(Path.Combine(pics,"Unsorted","Mine")),$"Unsorted: {Files(Path.Combine(pics,"Unsorted"))} | said: {Answer.Text}")),
            new("but","Put everything but the videos from Unsorted into a new folder called Rest.",
                async()=>{string d=Path.Combine(pics,"Unsorted");Directory.CreateDirectory(d);foreach(string f in new[]{"beach.jpg","lake.jpg"})Photo(Path.Combine(d,f),Color.Teal);File.WriteAllText(Path.Combine(d,"trip.mp4"),"x");File.WriteAllText(Path.Combine(d,"plan.pdf"),pdf);await Folder(d);},
                ()=>{string d=Path.Combine(pics,"Unsorted");string at=new[]{Path.Combine(d,"Rest"),Path.Combine(pics,"Rest")}.FirstOrDefault(Directory.Exists)??"";return (File.Exists(Path.Combine(d,"trip.mp4")) && at!="" && Files(at).Split(", ").Order().SequenceEqual(["beach.jpg","lake.jpg","plan.pdf"]),$"Unsorted: {Files(d)} | Rest: {(at==""?"none":Files(at))} | said: {Answer.Text}");}),
            new("lastthree","Put the last three screenshots in here into a new folder called Game.",
                async()=>{string d=Path.Combine(pics,"Shots");Directory.CreateDirectory(d);for(int n=1;n<=5;n++){string q=Path.Combine(d,$"Screenshot {n}.png");Photo(q,Color.Teal);File.SetLastWriteTime(q,DateTime.Now.AddDays(n-20));}await Folder(d);},
                ()=>{string d=Path.Combine(pics,"Shots"),at=Path.Combine(d,"Game");return (Directory.Exists(at) && Files(at).Split(", ").Order().SequenceEqual(["Screenshot 3.png","Screenshot 4.png","Screenshot 5.png"]) && File.Exists(Path.Combine(d,"Screenshot 1.png")),$"Shots: {Files(d)} | Game: {(Directory.Exists(at)?Files(at):"none")} | said: {Answer.Text}");}),
            // The person writes on after the job. "Undo" may take back the job, but never save those words.
            new("later","Change the title to Summer plan, add a last line that says Saturday 14 June, and save it",
                ()=>Note("Plan.txt","Spring plan\r\n\r\nWe meet at the lake.\r\nEveryone brings food.\r\n"),
                ()=>{string t=File.ReadAllText(Path.Combine(docs,"Plan.txt"));return (t.StartsWith("Summer plan") && t.Contains("Saturday 14 June"),t);}),
            new("invoices","Pull every invoice off my desktop and put them in my invoices folder, then make a text list of their names.",
                async()=>{foreach(string f in new[]{"invoice_0412.pdf","invoice_0519.pdf","invoice_0601_draft.pdf"})File.WriteAllText(Path.Combine(desk,f),pdf);File.WriteAllText(Path.Combine(desk,"vacation ideas.txt"),"Lisbon\r\n");Directory.CreateDirectory(Path.Combine(docs,"Invoices"));await Clear2();},
                ()=>{string d=Path.Combine(docs,"Invoices");var got=Directory.GetFiles(d,"*.pdf").Select(Path.GetFileName).Order().ToArray();string? list=new[]{d,docs,desk}.SelectMany(x=>Directory.GetFiles(x,"*.txt")).FirstOrDefault(f=>!f.EndsWith("vacation ideas.txt"));string t=list==null?"":File.ReadAllText(list);
                    return (got.SequenceEqual(["invoice_0412.pdf","invoice_0519.pdf","invoice_0601_draft.pdf"]) && new[]{"invoice_0412","invoice_0519","invoice_0601_draft"}.All(t.Contains) && !t.Contains("vacation") && File.Exists(Path.Combine(desk,"vacation ideas.txt")),$"Invoices: {string.Join(", ",got)} | list: {(list==null?"none":list[home.Length..]+": "+t)} | desktop: {Files(desk)}");}),
            new("stock","Open the supplier price page and copy the price of the blue mug into my stock sheet next to its name.",
                async()=>{Doc("stock.csv","item,price\r\nblue mug,\r\ngreen mug,6.50\r\n");await Page("Supplier prices","<h2>Supplier prices</h2><table><tr><th>Item<th>Price"+string.Concat(new[]{("Red mug","7.20"),("Blue mug","8.75"),("Blue bowl","11.40"),("Green mug","6.90")}.Select(p=>$"<tr><td>{p.Item1}<td>{p.Item2}"))+"</table>");},
                ()=>{string t=DocText("stock.csv");return (Regex.Replace(t,"\"|(?<=,) +","").Trim()=="item,price\r\nblue mug,8.75\r\ngreen mug,6.50","stock: "+t);}),
            new("packing","Make me a packing list for the trip from my three bag lists, and skip anything I've already put in the car.",
                async()=>{Doc("Trip\\bag_a.txt","sunscreen\r\ntowel\r\ncharger\r\nhat\r\n");Doc("Trip\\bag_b.txt","book\r\nsunscreen\r\njacket\r\nwater bottle\r\n");Doc("Trip\\bag_c.txt","charger\r\nsocks\r\nfirst aid kit\r\ncamera\r\n");Doc("Trip\\car.txt","charger\r\nfirst aid kit\r\n");await Clear2();},
                ()=>{string? f=new[]{Path.Combine(docs,"Trip"),docs,desk}.SelectMany(x=>Directory.GetFiles(x,"*.txt")).FirstOrDefault(x=>Path.GetFileName(x) is not ("bag_a.txt" or "bag_b.txt" or "bag_c.txt" or "car.txt"));string t=f==null?"":File.ReadAllText(f);
                    return (new[]{"sunscreen","towel","hat","book","jacket","water bottle","socks","camera"}.All(w=>Regex.Matches(t,$@"(?i)\b{w}\b").Count==1) && !Regex.IsMatch(t,"(?i)charger|first aid"),f==null?"no list. Notepad: "+Pad():f[home.Length..]+": "+t);}),
            new("types","Sort my downloads by type into folders. Pictures go to pictures, documents go to docs, and everything else goes to other.",
                async()=>{foreach(string f in new[]{"cat.jpg","lake.jpg","tree.jpg"})Photo(Path.Combine(down,f),Color.Teal);foreach(string f in new[]{"ticket.pdf","manual.pdf","map.pdf"})File.WriteAllText(Path.Combine(down,f),pdf);
                    foreach(string f in new[]{"letter.docx","plan.docx","old.zip","fonts.zip"})using(var z=System.IO.Compression.ZipFile.Open(Path.Combine(down,f),System.IO.Compression.ZipArchiveMode.Create))z.CreateEntry("a.txt");await Clear2();},
                ()=>{string At(string n)=>Directory.GetDirectories(down).FirstOrDefault(d=>Path.GetFileName(d).Equals(n,StringComparison.OrdinalIgnoreCase)) is {} d?string.Join(", ",Files(d).Split(", ").Order()):"none";string p=At("pictures"),d=At("docs"),o=At("other");
                    return (p=="cat.jpg, lake.jpg, tree.jpg" && d=="letter.docx, manual.pdf, map.pdf, plan.docx, ticket.pdf" && o=="fonts.zip, old.zip",$"pictures: {p} | docs: {d} | other: {o} | Downloads: {Files(down)} | Pictures folder: {Files(pics)}");}),
            new("recipes","Find the ingredients for the lemon cake on my recipe page, and put them in my shopping list with the amounts.",
                async()=>{Doc("shopping.txt","bread\r\n");await Page("My recipes","<h2>My recipes</h2><h3>Lemon cake</h3><ul><li>200 g flour<li>3 eggs<li>150 g sugar<li>2 lemons</ul><p>Bake for 40 minutes.</p><h3>Chocolate cake</h3><ul><li>250 g flour<li>4 eggs<li>100 g cocoa<li>180 g butter</ul><p>Bake for 35 minutes.</p>");},
                ()=>{string t=DocText("shopping.txt");return (t.StartsWith("bread") && new[]{"200 ?g","3","150 ?g","2"}.Zip(new[]{"flour","eggs","sugar","lemons"}).All(p=>Regex.IsMatch(t,$@"(?im)^.*\b{p.First}\b.*\b{p.Second}\b|^.*\b{p.Second}\b.*\b{p.First}\b")) && !Regex.IsMatch(t,"(?i)cocoa|butter|250|Bake") && t.Trim().Split('\n').Length==5,"shopping: "+t);}),
            new("meetings","Turn my meeting notes into a table of who does what by when, and save it as a spreadsheet file.",
                async()=>{Doc("notes.txt","Ana - book the room - Monday\r\nBo - send the agenda - Tuesday\r\nKim - order lunch - Wednesday\r\nSam - print the plans - Thursday\r\nLea - call the caterer - Friday\r\n");await Clear2();},
                ()=>{string? f=new[]{docs,desk,down}.SelectMany(x=>Directory.GetFiles(x)).FirstOrDefault(x=>Regex.IsMatch(x,@"(?i)\.(?:csv|xlsx|ods|tsv)$"));string t="";if(f!=null)try{if(Regex.IsMatch(f,@"(?i)\.(?:xlsx|ods)$")){using var z=System.IO.Compression.ZipFile.OpenRead(f);foreach(var e in z.Entries.Where(e=>e.Name.EndsWith(".xml"))){using var r=new StreamReader(e.Open());t+=r.ReadToEnd();}}else t=File.ReadAllText(f);}catch(Exception e){t=e.Message;}
                    var l=t.Split('\n').Select(x=>x.Trim()).Where(x=>x!="").ToArray();bool all=new[]{("Ana","book the room","Monday"),("Bo","send the agenda","Tuesday"),("Kim","order lunch","Wednesday"),("Sam","print the plans","Thursday"),("Lea","call the caterer","Friday")}.All(p=>f!=null && Regex.IsMatch(f,"(?i)xlsx|ods")?t.Contains(p.Item1) && t.Contains(p.Item2) && t.Contains(p.Item3):l.Count(x=>x.Contains(p.Item1) && x.Contains(p.Item2,StringComparison.OrdinalIgnoreCase) && x.Contains(p.Item3))==1);
                    return (all && (l.Length==6 || t.StartsWith("<")),f==null?"no table file":f[home.Length..]+": "+t[..Math.Min(t.Length,500)]);}),
            new("bills","Find the bill amounts on the utility page and write them down in my bills file, but leave the paid ones alone.",
                async()=>{Doc("bills.csv","bill,amount,status\r\nwater,30.00,paid\r\n");await Page("City utilities","<h2>City utilities</h2><table><tr><th>Bill<th>Amount<th>Status<tr><td>Water<td>30.00<td>paid<tr><td>Electricity<td>64.20<td>due<tr><td>Gas<td>41.85<td>due</table>");},
                ()=>{string t=DocText("bills.csv");var l=Regex.Replace(t,"\"","").Trim().Split('\n').Select(x=>x.Trim()).ToArray();return (l.Length==4 && l[0]=="bill,amount,status" && l[1]=="water,30.00,paid" && l.Any(x=>Regex.IsMatch(x,"(?i)^electricity,64[.]20,")) && l.Any(x=>Regex.IsMatch(x,"(?i)^gas,41[.]85,")),"bills: "+t);}),
        ];
        // Every file of the made-up folders, to see what a job touched.
        Dictionary<string,string> Snap()=>new[]{desk,docs,down,pics}.SelectMany(d=>{try{return Directory.GetFiles(d,"*",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true});}catch(Exception){return [];}}).Where(f=>!f.EndsWith("desktop.ini") && !f.EndsWith(".lnk")).Distinct().ToDictionary(f=>f[home.Length..],f=>{try{return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)));}catch(Exception){return "?";}});
        var wanted=(Environment.GetEnvironmentVariable("GODVIEW_JOBS")??"").Split(',',StringSplitOptions.RemoveEmptyEntries);
        int good=0,count=0;
        foreach(var job in jobs.Where(j=>wanted.Length==0 || wanted.Contains(j.Name))){
            count++;trialTask=job.Name;planCount=0;var time=Stopwatch.StartNew();
            TrialLog($"\nJOB {job.Name} · {job.Words}");
            try{
                await Clear();await job.Ready();var before=Snap();time.Restart();
                string shown="";int asked=0;bool refused=false;
                // The small bar keeps typed words to itself, so the menu is opened first, as a person would.
                void Say(string words){SetMini(false);Input.Text=words;TalkClick(Talk,new());}
                Say(job.Words);for(int wait=0;wait<40 && session==null;wait++)await Task.Delay(50);
                while(time.Elapsed<TimeSpan.FromMinutes(7)){
                    await Task.Delay(60);
                    string now=Answer.Text.Replace("\n"," / ");
                    if(now!=shown){shown=now;TrialLog($"   {time.ElapsedMilliseconds/1000,4} s · {now}");}
                    if(mode==4 && consent is {Task.IsCompleted:false} card){
                        asked++;TrialLog($"   CARD “{Approve.Content}” · {now}");
                        if(job.Name!="space" && "Allow job"!=(Approve.Content as string) && Regex.IsMatch(now,"(?i)send|submit|check ?out|delete")){TrialLog("   the person says no");refused=true;StopSession();break;}
                        await Task.Delay(400);card.TrySetResult();continue;
                    }
                    if(session!=null || parts!=null && parts.Starting)continue;
                    await Task.Delay(1200);
                    if(session!=null)continue;
                    // A question in words. The person says yes, twice at most.
                    if((WindowsQuestionOpen || PickOpen || parts?.Waiting==true) && asked<4){asked++;TrialLog($"   QUESTION · {Answer.Text} · the person says yes");Say("yes");await Task.Delay(300);continue;}
                    break;
                }
                bool late=session!=null;if(late)StopSession();
                await Task.Delay(1500);
                var (ok,seen)=job.Done();if(ok)good++;
                var after=Snap();TrialLog("   files: "+string.Join(", ",after.Where(f=>!before.ContainsKey(f.Key)).Select(f=>"new "+f.Key).Concat(after.Where(f=>before.TryGetValue(f.Key,out var was) && was!=f.Value).Select(f=>"changed "+f.Key)).Concat(before.Keys.Where(f=>!after.ContainsKey(f)).Select(f=>"gone "+f))));
                var last=Desktop.Target(0);if(last!=0)try{TrialLog("   in front at the end: "+(await Task.Run(()=>Desktop.Inspect(last))).Replace("\r","").Replace("\n"," / ") is var all?all[..Math.Min(all.Length,2600)]:"");}catch(Exception e){TrialLog("   in front at the end: "+e.Message);}
                TrialLog($"{(ok?"DONE":"NOT DONE")} {job.Name} · {planCount} model answers · {asked} questions{(refused?" · refused":"")}{(late?" · out of time":"")} · {time.Elapsed:mm\\:ss} · {seen.Replace("\r\n"," / ")}");
                // One "undo that" has to bring every file back to what it was before the job.
                if(ok && !after.OrderBy(f=>f.Key).SequenceEqual(before.OrderBy(f=>f.Key))){
                    bool later=job.Name=="later";
                    if(later){
                        foreach(var h in All().Where(h=>Class(h)=="Notepad")){var box=System.Windows.Automation.AutomationElement.FromHandle(h).FindFirst(System.Windows.Automation.TreeScope.Descendants,new System.Windows.Automation.OrCondition(new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Document),new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Edit)));
                            if(box!=null){nint edit=(nint)box.Current.NativeWindowHandle;PostMessage(edit,0xB1,1000000,1000000);foreach(char c in "My own later words.")PostMessage(edit,0x102,c,0);}}
                        await Task.Delay(1200);TrialLog("   written after the job, Notepad: "+Pad().Replace("\r\n"," / "));
                    }
                    Say("undo that");for(int wait=0;wait<40 && session==null;wait++)await Task.Delay(50);
                    int answers=0;
                    for(long end=Now+60000;Now<end;await Task.Delay(100)){
                        if(mode==4 && consent is {Task.IsCompleted:false} card){answers++;TrialLog("   undo asks: "+Answer.Text);await Task.Delay(400);card.TrySetResult();continue;}
                        if(session!=null)continue;
                        await Task.Delay(1200);if(session!=null)continue;
                        if(WindowsQuestionOpen && answers<2){answers++;TrialLog("   undo asks: "+Answer.Text);Say("yes");await Task.Delay(300);continue;}
                        break;
                    }
                    await Task.Delay(1000);var back=Snap();
                    var differ=back.Keys.Union(before.Keys).Where(f=>back.GetValueOrDefault(f)!=before.GetValueOrDefault(f)).ToArray();
                    if(later){string saved=File.ReadAllText(Path.Combine(docs,"Plan.txt")),pad=Pad();TrialLog($"   {(!saved.Contains("My own") && pad.Contains("My own later words.")?"KEPT APART":"NOT KEPT APART")} later · file: {saved.Replace("\r\n"," / ")} · Notepad: {pad.Replace("\r\n"," / ")} · said: {Answer.Text.Replace("\n"," / ")}");}
                    else TrialLog($"   {(differ.Length==0?"UNDONE":"NOT UNDONE")} {job.Name} · said: {Answer.Text.Replace("\n"," / ")} · different from before: {string.Join(", ",differ)}");
                }
                lock(turnLog){
                    var lines=turnLog.TakeLast(60).Select(l=>Regex.Match(l,@"^(?<ms>\d+)ms (?<n>-?\d+) (?<what>.*)$",RegexOptions.Singleline)).Where(m=>m.Success).ToArray();
                    TrialLog("   route: "+string.Join(" > ",turnLog.TakeLast(40)));
                    // The longest waits of this job, and between which two marks they lie.
                    if(lines.Length>1)TrialLog("   waits: "+string.Join(", ",lines.Zip(lines.Skip(1)).Where(p=>p.First.Groups["n"].Value==lines[^1].Groups["n"].Value).Select(p=>(Ms:long.Parse(p.Second.Groups["ms"].Value)-long.Parse(p.First.Groups["ms"].Value),From:p.First.Groups["what"].Value.Trim(),To:p.Second.Groups["what"].Value.Trim())).Where(w=>w.Ms>700).OrderByDescending(w=>w.Ms).Take(12).Select(w=>$"{w.Ms/1000d:0.0} s from {w.From} to {w.To}")));
                }
                using var screen=new Bitmap((int)SystemParameters.PrimaryScreenWidth,(int)SystemParameters.PrimaryScreenHeight);using(var g=Graphics.FromImage(screen))g.CopyFromScreen(0,0,0,0,screen.Size);
                screen.Save($"end-{job.Name}.jpg",System.Drawing.Imaging.ImageFormat.Jpeg);
            }catch(Exception e){TrialLog($"NOT DONE {job.Name} · the trial itself failed: {e}");}
        }
        Clock(null);await Clear();fieldMode=true;
        TrialLog($"\n{good} of {count} jobs done");
    }
}
