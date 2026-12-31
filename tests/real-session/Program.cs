using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using F=System.Windows.Forms;

// Usage: RealSession <DrewOrbit.exe>      a whole session, only on a throwaway computer: it presses keys and opens the app
//        RealSession --scan <minutes>     changes nothing: is there a picture, sound or video that GODVIEW kept in the last minutes?
static partial class Program{
    static int passed,failed;
    static void Say(string s){Console.WriteLine(s);Console.Out.Flush();}
    static void Check(bool ok,string what){if(ok)passed++;else failed++;Say((ok?"PASS ":"FAIL ")+what);}
    [DllImport("user32.dll")] static extern uint SendInput(uint n,Key[] keys,int size);
    [StructLayout(LayoutKind.Sequential)] struct Key{public int Type;int gap;public ushort Code,Scan;public uint Flags,Time;public nint Extra;long rest;}
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint h,int id,uint mods,uint code);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint h,int id);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint data);
    delegate bool Each(nint h,nint data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box r);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,int data,nint extra);
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;public readonly Rectangle Area=>Rectangle.FromLTRB(L,T,R,B);}
    static void Press(params ushort[] codes){
        var keys=codes.Select(c=>new Key{Type=1,Code=c}).Concat(codes.Reverse().Select(c=>new Key{Type=1,Code=c,Flags=2})).ToArray();
        if(SendInput((uint)keys.Length,keys,Marshal.SizeOf<Key>())!=keys.Length)Say("  Windows refused the keys");
    }
    static void Hold(ushort code,bool down){if(SendInput(1,[new Key{Type=1,Code=code,Flags=down?0u:2u}],Marshal.SizeOf<Key>())!=1)Say("  Windows refused the key");}
    static bool Until(Func<bool> done,int ms){var c=Stopwatch.StartNew();while(!done()){if(c.ElapsedMilliseconds>ms)return false;Thread.Sleep(10);}return true;}

    // ---- the app, seen from outside
    static Process app=null!;static string exe="";
    static List<(nint H,Rectangle Area)> Shown(){
        var list=new List<(nint,Rectangle)>();EnumWindows((h,_)=>{GetWindowThreadProcessId(h,out uint p);if(p==app.Id && IsWindowVisible(h) && GetWindowRect(h,out var r) && r.R-r.L>1)list.Add((h,r.Area));return true;},0);return list;
    }
    static AutomationElement? Part(string id)=>AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,app.Id)).Cast<AutomationElement>()
        .Select(w=>w.FindFirst(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,id),new PropertyCondition(AutomationElement.NameProperty,id)))).FirstOrDefault(x=>x!=null);
    static void Push(string id){if(Part(id) is not {} b)throw new Exception("No "+id+" in the app");((InvokePattern)b.GetCurrentPattern(InvokePattern.Pattern)).Invoke();}
    static string Words(string id){if(id=="Answer" && File.Exists(said))try{return File.ReadAllText(said);}catch(IOException){}try{return Part(id) is {} e?e.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?((ValuePattern)v).Current.Value:e.Current.Name:"";}catch(ElementNotAvailableException){return "";}}
    // The hook in answers/ writes down what the program answers and, where a test needs the AI, sends its questions to the test.
    static readonly string said=Path.Combine(Path.GetTempPath(),"godview-said.txt");static string answers="";
    static void Start(bool traced=false){
        var how=new ProcessStartInfo(exe){UseShellExecute=false};string hook=Path.Combine(AppContext.BaseDirectory,"answers","Answers.dll");File.Delete(said);File.Delete(said+".bar");File.Delete(said+".times");File.Delete(said+".faults");File.Delete(said+".listen");
        if(File.Exists(hook)){how.Environment["DOTNET_STARTUP_HOOKS"]=hook;how.Environment["GODVIEW_TEST_SAID"]=said;how.Environment["GODVIEW_TEST_ANSWERS"]=answers;}
        if(traced)Traced(how);
        app=Process.Start(how)!;if(!Until(()=>Shown().Count>0,25000))throw new Exception("The app showed nothing in 25 seconds");Thread.Sleep(2500);}
    static void Tell(string word){using var p=Process.Start(new ProcessStartInfo(exe,word){UseShellExecute=false})!;p.WaitForExit(8000);}
    static void Quit(){Tell("--quit");if(!app.WaitForExit(9000)){Say("  it did not quit by itself");app.Kill();app.WaitForExit(3000);}}
    // As a person does it: the shortcut for the small text box, the words, Enter.
    static void Ask(string words,int hold=0){
        garden.Front();Thread.Sleep(120);
        if(Part("Input") is not {} box || !box.Current.HasKeyboardFocus){
            Press(0x11,0x12,0x49);if(!Until(()=>{try{return Part("Input") is {} b && b.Current.HasKeyboardFocus;}catch(ElementNotAvailableException){return false;}},3000))Say("  the text box did not get the keyboard: "+State());
            box=Part("Input")??throw new Exception("No text box. "+State());
        }
        ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).SetValue(words);Thread.Sleep(80);
        if(hold==0){Press(0x0D);return;}
        // Windows repeats a held key itself only for a real keyboard, so the repeats are sent as well.
        for(var c=Stopwatch.StartNew();c.ElapsedMilliseconds<hold;Thread.Sleep(33))SendInput(1,[new Key{Type=1,Code=0x0D}],Marshal.SizeOf<Key>());
        SendInput(1,[new Key{Type=1,Code=0x0D,Flags=2}],Marshal.SizeOf<Key>());
    }
    // The app's own windows as a picture. Everything on this throwaway computer's screen is made up.
    static int photos;
    // In the log too, as text: the app's windows only, small.
    static void Log(Bitmap all){
        foreach(var (_,r) in Shown()){
            var a=Rectangle.Intersect(r,new(Point.Empty,all.Size));if(a.Width<100 || a.Height<20)continue;
            using var cut=all.Clone(a,all.PixelFormat);using var m=new MemoryStream();cut.Save(m,System.Drawing.Imaging.ImageFormat.Jpeg);Say($"  picture {photos} {a.Width}x{a.Height} {Convert.ToBase64String(m.ToArray())}");
        }
    }
    static void Photo(string name){
        try{var b=F.Screen.PrimaryScreen!.Bounds;using var p=new Bitmap(b.Width,b.Height);using(var g=Graphics.FromImage(p))g.CopyFromScreen(b.Location,Point.Empty,b.Size);
            Directory.CreateDirectory("out/photos");p.Save($"out/photos/{++photos:00}-{name}.png",System.Drawing.Imaging.ImageFormat.Png);if(photos<=14)Log(p);}catch(Exception e){Say("  no picture: "+e.Message);}
    }
    static string Everything()=>string.Join(" · ",AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,app.Id)).Cast<AutomationElement>()
        .SelectMany(w=>w.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))).Cast<AutomationElement>())
        .Select(e=>e.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?((ValuePattern)v).Current.Value:e.Current.Name).Where(x=>x.Length>0).Distinct());
    static string State()=>string.Join(" | ",new[]{"PillText","Status","Question","Answer"}.Select(x=>x+"="+Words(x)))+" | "+string.Join(" ",Shown().Select(w=>$"[{w.Area.X},{w.Area.Y} {w.Area.Width}x{w.Area.Height}]"))+(GetForegroundWindow()==garden.Window?" garden in front":" garden not in front");

    // ---- a made-up program in front
    sealed class Garden:F.Form{
        internal volatile string Heard="",Typed="";internal nint Window;internal int Enters;internal F.Form Other=null!;
        internal Garden(){
            Text="Garden list";AutoScaleMode=F.AutoScaleMode.None;StartPosition=F.FormStartPosition.Manual;var w=F.Screen.PrimaryScreen!.WorkingArea;Bounds=new(w.X+20,w.Y+120,w.Width-40,w.Height-140);
            // Names that only change a view: GODVIEW asks for a yes before it presses a button it does not know.
            foreach(var (name,right) in new[]{("List view",false),("Map view",true)}){
                var b=new F.Button{Text=name,AccessibleName=name,Size=new(120,40),Location=right?new(ClientSize.Width-160,ClientSize.Height-80):new(30,30)};b.Click+=(_,_)=>Heard+=name+";";Controls.Add(b);
            }
            var box=new F.TextBox{Location=new(ClientSize.Width/2,40),Width=200};box.TextChanged+=(_,_)=>Typed=box.Text;Controls.Add(box);
            Controls.Add(new F.Label{Text=Secret,AutoSize=true,Location=new(ClientSize.Width/2,100),Font=new("Segoe UI",20)});KeyPreview=true;KeyDown+=(_,e)=>{if(e.KeyCode==F.Keys.Enter)Enters++;};
            Shown+=(_,_)=>{Window=Handle;box.Focus();Other=new F.Form{Text="Letter to nobody",StartPosition=F.FormStartPosition.Manual,Bounds=new(w.X+w.Width/2-150,w.Bottom-260,300,120)};Other.Show();Activate();};
        }
        internal void Clear(){Controls.OfType<F.TextBox>().First().Text="";Typed="";Heard="";}
        internal void Front(){Invoke(()=>{for(int i=0;i<10 && GetForegroundWindow()!=Handle;i++){Press(0x87);SetForegroundWindow(Handle);F.Application.DoEvents();Thread.Sleep(30);}});}
    }
    const string Secret="Osprey ledger 7391 quince";
    static Garden garden=null!;

    // ---- the disk
    static readonly (string Kind,byte[] Mark,int At)[] marks=[("PNG",[0x89,0x50,0x4E,0x47],0),("JPEG",[0xFF,0xD8,0xFF],0),("GIF","GIF8"u8.ToArray(),0),("WebP","WEBP"u8.ToArray(),8),("BMP","BM"u8.ToArray(),0),("wave sound","WAVE"u8.ToArray(),8),
        ("AVI","AVI "u8.ToArray(),8),("MP4","ftyp"u8.ToArray(),4),("Matroska or WebM",[0x1A,0x45,0xDF,0xA3],0),("Ogg","OggS"u8.ToArray(),0),("FLAC","fLaC"u8.ToArray(),0),("MP3","ID3"u8.ToArray(),0),("Windows media",[0x30,0x26,0xB2,0x75],0)];
    static string? Kind(string path){
        try{
            using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);var head=new byte[16];int n=f.Read(head);
            foreach(var (kind,mark,at) in marks)if(n>=at+mark.Length && head.AsSpan(at,mark.Length).SequenceEqual(mark) && (kind!="BMP" || n>=6 && BitConverter.ToUInt32(head,2)==f.Length))return kind;
            return null;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return null;}
    }
    static bool Holds(string path,string words){
        try{
            if(new FileInfo(path).Length>60_000_000)return false;
            using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);var all=new byte[f.Length];f.ReadExactly(all);
            return all.AsSpan().IndexOf(Encoding.UTF8.GetBytes(words))>=0 || all.AsSpan().IndexOf(Encoding.Unicode.GetBytes(words))>=0;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }
    static IEnumerable<string> Files(string root,DateTime since){
        var o=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint};
        return !Directory.Exists(root)?[]:new DirectoryInfo(root).EnumerateFiles("*",o).Where(f=>f.LastWriteTimeUtc>=since || f.CreationTimeUtc>=since).Select(f=>f.FullName);
    }
    static int Scan(int minutes){
        // Only names of folders that belong to GODVIEW, and only the kind and the size of what is found.
        var since=DateTime.UtcNow.AddMinutes(-minutes);string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);int n=0,looked=0;
        // The folder has a new name in later versions.
        foreach(string own in new[]{"Drew Orbit","Godview"}.Select(f=>Path.Combine(local,f)))foreach(string path in Files(own,since)){looked++;if(Kind(path) is {} k){n++;Say($"  {k}, {new FileInfo(path).Length/1024} KB, in GODVIEW's folder: {Path.GetRelativePath(own,path)}");}}
        foreach(string path in Files(Path.GetTempPath(),since).Where(p=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetRelativePath(Path.GetTempPath(),p),"(?i)orbit|godview"))){looked++;if(Kind(path) is {} k){
            // The app itself only ever has a picture in "Godview-art-", while it makes one that was asked for (tests/nothing-kept reads its source for that).
            if(path.Contains("Godview-art-",StringComparison.OrdinalIgnoreCase)){n++;Say($"  {k} left in the temporary folder by picture making");}
            else Say($"  note: {k} with GODVIEW's name in the temporary folder, {File.GetLastWriteTime(path):HH:mm}. The app has no code that writes it, so another program did.");}}
        Say($"{(n==0?"PASS nothing kept":"LOOK "+n+" found")}: {looked} files that changed in the last {minutes} minutes were checked. Pictures that you asked for are in your Pictures folder and are not counted.");return n==0?0:1;
    }

    // ---- the checks
    static bool Pressed(string name,int ms=6000)=>Until(()=>garden.Heard!="",ms) && !Until(()=>garden.Heard!=name+";",700);
    static string Reason(){try{Push("Settings");Thread.Sleep(900);return Everything();}catch(Exception e){return e.Message;}finally{Quit();Start();}}
    static void Auto(bool on){
        Quit();string own=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Godview","preferences.json"),was=File.ReadAllText(own),now=was.Replace($"\"Auto\":{(on?"false":"true")}",$"\"Auto\":{(on?"true":"false")}");
        if(was==now)Say("  the setting was not found: "+was);File.WriteAllText(own,now);Start();
    }
    static void Typed(){
        foreach(string name in new[]{"List view","Map view","List view"}){garden.Heard="";Ask("click "+name);bool ok=Pressed(name);Check(ok,$"typed “click {name}” presses it once: {garden.Heard}");if(!ok)Say("  "+Reason());}
        // A finger that stays on Enter must not press Enter in the other program.
        garden.Heard="";garden.Enters=0;Ask("click Map view",400);Check(Pressed("Map view"),"with Enter held for 0.4 seconds it still presses once: "+garden.Heard);Check(garden.Enters==0,$"the held Enter does not arrive in the other program ({garden.Enters})");
        // Somebody who goes on typing after Enter: no letter may arrive in the other program. Whether the click happens is not the point.
        for(int i=0;i<6;i++){
            garden.Invoke(()=>garden.Clear());Ask("click List view");
            foreach(char letter in "and then the blue one please".ToUpperInvariant()){Press(letter);Thread.Sleep(60+30*i);}
            Thread.Sleep(1500);Check(garden.Typed=="" && garden.Heard=="",$"letters typed right after Enter stay out of the other program ({(60+30*i)} ms apart): “{garden.Typed}”, pressed “{garden.Heard}”");
        }
        Quit();Start();
        // The person goes to another window while the arrow is on its way: no press.
        Ask("make the mouse slow");Thread.Sleep(900);int stopped=0;
        for(int i=0;i<3;i++){
            garden.Heard="";string to=i%2==0?"List view":"Map view";Ask("click "+to);
            bool own=Until(()=>GetForegroundWindow()==garden.Window,3000),arrow=Until(()=>Shown().Any(w=>w.Area.Width is >=20 and <=60 && w.Area.Width==w.Area.Height),3000);
            bool changed=false;garden.Invoke(()=>{changed=SetForegroundWindow(garden.Other.Handle);});Thread.Sleep(2500);
            Say($"  other window in front: {changed}, garden was in front: {own}, arrow: {arrow}, pressed: “{garden.Heard}”");if(own && arrow && changed && garden.Heard=="")stopped++;
        }
        Check(stopped==3,$"a change of window by the person still stops the click: {stopped} of 3");string why=Reason();Check(why.Contains("active window changed"),"and it says why: "+why);
        Ask("make the mouse normal");Thread.Sleep(900);
        // Every step with a yes: a real press of the button in GODVIEW's own window.
        Auto(false);
        foreach(string name in new[]{"List view","Map view"}){
            garden.Heard="";Ask("click "+name);AutomationElement? yes=null;
            bool shown=Until(()=>{try{return (yes=Part("Approve")) is {} b && !b.Current.IsOffscreen && b.Current.BoundingRectangle.Width>5;}catch(ElementNotAvailableException){return false;}},6000);
            if(!shown){Check(false,"no question for a yes. "+Reason());continue;}
            Thread.Sleep(400);Check(garden.Heard=="","nothing is pressed before the yes");
            var r=yes!.Current.BoundingRectangle;Say($"  the button “{yes.Current.Name}” is at {r}");SetCursorPos((int)(r.X+r.Width/2),(int)(r.Y+r.Height/2));Thread.Sleep(200);mouse_event(2,0,0,0,0);Thread.Sleep(60);mouse_event(4,0,0,0,0);
            bool ok=Pressed(name);Check(ok,$"after a mouse press on the yes, “click {name}” presses it once: {garden.Heard}");if(!ok)Say("  "+Reason());
        }
        Auto(true);
    }
    static void Shortcut(){
        var bar=()=>Shown().Any(w=>w.Area.Width>60 && w.Area.Height>20);var times=new List<long>();int opened=0;
        garden.Invoke(()=>garden.Clear());
        for(int i=0;i<10;i++){
            Tell("--hide");if(!Until(()=>!bar(),4000)){Say("  it did not hide");continue;}
            garden.Front();Thread.Sleep(150);var c=Stopwatch.StartNew();Press(0x11,0x12,0x4F);
            if(Until(bar,3000)){opened++;times.Add(c.ElapsedMilliseconds);}Thread.Sleep(500);
        }
        times.Sort();Check(opened==10,$"Ctrl+Alt+O opens the hidden app: {opened} of 10, middle {(times.Count>0?times[times.Count/2]:-1)} ms, slowest {(times.Count>0?times[^1]:-1)} ms");
        Say("  it says: "+Words("PillText")+" | "+Words("Status"));
        Check(garden.Typed=="","no letter reaches the program in front: “"+garden.Typed+"”");
        Tell("--stop");Quit();
        // Another program has the shortcut already.
        bool mine=false;garden.Invoke(()=>mine=RegisterHotKey(garden.Handle,7,0x4003,0x4F));Check(mine,"the shortcut is free again after GODVIEW quits");
        Start();Tell("--hide");Until(()=>!bar(),4000);garden.Front();Press(0x11,0x12,0x4A);Check(Until(bar,3000),"Ctrl+Alt+J opens it when another program owns Ctrl+Alt+O");
        Tell("--stop");Quit();garden.Invoke(()=>UnregisterHotKey(garden.Handle,7));Start();
    }
    static int misses;
    static (double Ms,int Places,bool Pressed,string Said) Trip(string name){
        garden.Heard="";long told=0;var story=new List<string>();var seen=new List<(long At,Point Spot)>();var c=Stopwatch.StartNew();Ask("click "+name);
        while(c.ElapsedMilliseconds<9000){
            var a=Shown().Where(w=>w.Area.Width is >=20 and <=60 && w.Area.Width==w.Area.Height).ToArray();
            if(a.Length==1 && (seen.Count==0 || seen[^1].Spot!=a[0].Area.Location))seen.Add((c.ElapsedMilliseconds,a[0].Area.Location));
            if(garden.Heard!="" && seen.Count>0 && c.ElapsedMilliseconds-seen[^1].At>400)break;
            if(c.ElapsedMilliseconds>=told+2500){if(misses<2 && told==0)Photo(name);told=c.ElapsedMilliseconds;story.Add($"    {told} ms {State()}");}
            Thread.Sleep(2);
        }
        if(garden.Heard!=name+";" && misses++<2){
            story.ForEach(Say);
            // The answer beside the bar can't be photographed. The open menu shows the same words.
            try{Push("Settings");Thread.Sleep(1200);Say("    in the menu: "+Everything());}catch(Exception e){Say("    no menu: "+e.Message);}
            Quit();Start();
        }
        Thread.Sleep(200);return(seen.Count>1?seen[^1].At-seen[0].At:0,seen.Count,garden.Heard==name+";",Words("Answer"));
    }
    static void Speed(){
        var took=new Dictionary<string,double>();
        foreach(string pace in new[]{"slow","normal","fast","instant"}){
            Ask($"make the mouse {pace}");Thread.Sleep(900);Photo(pace);string said=Words("Answer");
            Trip("List view");var a=Trip("Map view");var b=Trip("List view");took[pace]=(a.Ms+b.Ms)/2;
            Check(a.Pressed && b.Pressed,$"“make the mouse {pace}” ({said}): {a.Ms:0} and {b.Ms:0} ms in {a.Places} and {b.Places} places, each button pressed once {(a.Pressed && b.Pressed?"":a.Said+" | "+b.Said)}");
        }
        Check(took["slow"]>took["normal"]*1.4 && took["normal"]>took["fast"]*1.6 && took["fast"]>took["instant"],$"slow, normal, fast and instant differ: {string.Join(", ",took.Select(t=>$"{t.Key} {t.Value:0} ms"))}");
        Ask("make the mouse slow");Thread.Sleep(900);Quit();Start();Trip("List view");var later=Trip("Map view");
        Check(later.Pressed && later.Ms>took["normal"]*1.4,$"the choice is kept after GODVIEW starts again: {later.Ms:0} ms");
    }
    static void Look(){
        Quit();Start(); // Without an answer from before.
        var before=Shown().Select(w=>w.H).ToHashSet();
        Rectangle Reply(){var r=Shown().Where(w=>!before.Contains(w.H) && w.Area.Width>90).Select(w=>w.Area).ToArray();return r.Length==0?Rectangle.Empty:r.MaxBy(x=>x.Width*x.Height);}
        // The floating answer shows beside the small bar.
        Ask("What time is it?");Thread.Sleep(400);Say("  windows: "+string.Join(" ",Shown().Select(w=>w.Area)));
        Until(()=>Reply()!=Rectangle.Empty,3000);Thread.Sleep(900);var first=Reply();Say($"  the answer is at {first}, it says “{Words("Answer")}”");
        foreach(var (ask,good) in new(string,Func<Rectangle,Rectangle,bool>)[]{("make your text bigger",(a,b)=>b.Height>a.Height || b.Width>a.Width),("move your answer to the top left",(a,b)=>b.X<200 && b.Y<250),("make your text smaller",(a,b)=>b.Height<a.Height || b.Width<a.Width),
            ("move your answer to the bottom right",(a,b)=>b.X>1200 && b.Y>650),("move your answer to the top right",(a,b)=>b.X>1200 && b.Y<250),("move your answer to the bottom left",(a,b)=>b.X<200 && b.Y>650),("move your answer to the top",(a,b)=>b.X is >500 and <1200 && b.Y<250)}){
            var old=Reply();Ask(ask);Thread.Sleep(1600);var now=Reply();Check(good(old,now),$"“{ask}”: {old} became {now}. {Words("Answer")}");
        }
        foreach(string ask in new[]{"make your text red","change your style to ink","make your orb blue","change your color to red","turn on serious mode","turn off serious mode"}){Ask(ask);Thread.Sleep(1200);Photo("look");Say($"  “{ask}”: {Words("Answer")} | {Words("PillText")}");}
        string own=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Godview");
        var saved=Directory.Exists(own)?string.Join("\n",Directory.EnumerateFiles(own,"*.json").Select(File.ReadAllText)):"";
        Say("  saved: "+saved);
        Check(saved.Contains("red",StringComparison.OrdinalIgnoreCase) && saved.Contains("Ink"),"the color and the style of the writing are saved for next time");
        Check(saved.Contains("\"Colors\":11"),"the color of its circle is saved for next time");
    }
    static void Disk(DateTime start,List<string> changed){
        foreach(string ask in new[]{"What do you see on my screen?","Read the screen","Where is map view?"}){Ask(ask);Thread.Sleep(4000);Photo("asked");Say($"  “{ask}”: {Words("Answer")}");}
        Quit();Thread.Sleep(500);
        string[] roots=[Environment.GetEnvironmentVariable("USERPROFILE")!,Environment.GetEnvironmentVariable("LOCALAPPDATA")!,Environment.GetEnvironmentVariable("APPDATA")!,Environment.GetEnvironmentVariable("TEMP")!,Path.GetDirectoryName(exe)!];
        // The search itself must find one that is really there.
        string proof=Path.Combine(Path.GetTempPath(),"proof.bin");using(var b=new Bitmap(4,4))b.Save(proof,System.Drawing.Imaging.ImageFormat.Png);string note=Path.Combine(Path.GetTempPath(),"proof.txt");File.WriteAllText(note,Secret);
        var files=roots.SelectMany(r=>Files(r,start)).Distinct().ToList();
        Check(files.Contains(proof) && Kind(proof)=="PNG" && files.Contains(note) && Holds(note,Secret),"the search finds a picture and words that are there");File.Delete(proof);File.Delete(note);files.Remove(proof);files.Remove(note);
        foreach(string f in files)Say($"  kept: {Short(f)} {(File.Exists(f)?new FileInfo(f).Length:0)} bytes");
        var media=files.Where(f=>Kind(f)!=null).ToList();Check(media.Count==0,$"no picture, sound or video among {files.Count} files that changed {string.Join(", ",media.Select(Short))}");
        var words=files.Where(f=>Holds(f,Secret)).ToList();Check(words.Count==0,"nothing that was on the screen is in them as words "+string.Join(", ",words.Select(Short)));
        List<string> gone;lock(changed)gone=changed.Where(f=>!File.Exists(f) && !Directory.Exists(f)).Distinct().ToList();
        var short_=gone.Where(f=>System.Text.RegularExpressions.Regex.IsMatch(f,@"(?i)\.(?:png|jpe?g|bmp|gif|webp|tiff?|wav|mp3|m4a|ogg|opus|flac|pcm|raw|mp4|mkv|webm|avi)$")).ToList();
        Check(short_.Count==0,$"none was there for a moment either ({gone.Count} short-lived files) {string.Join(", ",short_.Select(Short))}");
        string Short(string f)=>f.Replace(Environment.GetEnvironmentVariable("USERPROFILE")!,"~");
    }
    [STAThread] static int Main(string[] args){
        if(args[0]=="--scan")return Scan(args.Length>1?int.Parse(args[1]):120);
        if(!File.Exists("throwaway-computer.txt")){Say("Only for a throwaway computer.");return 1;}
        exe=Path.GetFullPath(args[0]);var ready=new ManualResetEventSlim();
        var ui=new Thread(()=>{garden=new Garden();garden.Shown+=(_,_)=>ready.Set();F.Application.Run(garden);}){IsBackground=true};ui.SetApartmentState(ApartmentState.STA);ui.Start();ready.Wait();
        var w=F.Screen.PrimaryScreen!.Bounds;SetCursorPos(w.Width/2,w.Height/2);
        var start=DateTime.UtcNow;var changed=new List<string>();var watchers=new List<FileSystemWatcher>();
        foreach(string? root in new[]{Environment.GetEnvironmentVariable("USERPROFILE"),Path.GetDirectoryName(exe)}){var x=new FileSystemWatcher(root!){IncludeSubdirectories=true,InternalBufferSize=65536};void Add(object _,FileSystemEventArgs e){lock(changed)changed.Add(e.FullPath);}x.Created+=Add;x.Renamed+=(o,e)=>Add(o,e);x.Error+=(_,_)=>Say("  the watcher missed something");x.EnableRaisingEvents=true;watchers.Add(x);}
        try{
            Start();
            foreach(var (name,job) in new(string,Action)[]{("every",EveryTime),("inside",Inside),("bills",Bills),("tabs",Tabs),("names",LongerNames),("enter",()=>{TwoStepMind();EmptyEnter();SlowTyping();}),("typed",Typed),("shortcut",Shortcut),("speed",Speed),("look",Look),("attach",Attaching),("upload",Uploading),("shots",Shots),("paper",Paper),("memory",Remembering),("draw",Drawing),("continue",Continuing),("behind",Behind),("steer",SteerByTyping),("mute",Muting),("first",FirstJob),("disk",()=>Disk(start,changed))}.Where(t=>args.Length<2 || args[1..].Contains(t.Item1))){
                Say("== "+name);try{job();}catch(Exception e){Check(false,name+" stopped: "+e.GetType().Name+" "+e.Message);if(app.HasExited)Start();}
            }
        }catch(Exception e){Check(false,"stopped: "+e.Message);}
        if(!app.HasExited)app.Kill(true); // With the stand-in for the AI, or this computer waits for it.
        Say($"{(failed==0?"PASS":"FAILED")} {passed} checks, {failed} failed");return failed==0?0:1;
    }
}
