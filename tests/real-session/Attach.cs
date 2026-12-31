using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using F=System.Windows.Forms;

// "Attach the PDF I downloaded …" in a made-up program and in made-up pages in the real Edge and Chrome, with the real
// window for choosing a file. Nothing leaves this computer: the pages come from this program and only it hears back.
static partial class Program{
    static readonly ConcurrentQueue<string> news=new();
    static void Ask(nint front,string words){
        for(int i=0;i<12 && GetForegroundWindow()!=front;i++){Press(0x87);SetForegroundWindow(front);Thread.Sleep(60);}
        if(GetForegroundWindow()!=front)Say("  the window did not come to the front");
        Thread.Sleep(150);Press(0x11,0x12,0x49);
        if(!Until(()=>{try{return Part("Input") is {} b && b.Current.HasKeyboardFocus;}catch(ElementNotAvailableException){return false;}},3000))Say("  the text box did not get the keyboard: "+State());
        ((ValuePattern)(Part("Input")??throw new Exception("No text box. "+State())).GetCurrentPattern(ValuePattern.Pattern)).SetValue(words);Thread.Sleep(80);Press(0x0D);
    }
    static string Said(string part,int ms){Until(()=>Words("Answer").Contains(part,StringComparison.OrdinalIgnoreCase),ms);return Words("Answer");}
    const string Page="""
        <!doctype html><meta charset=utf-8><title>TITLE</title><body style="font:20px sans-serif;margin:40px">BODY
        <script>
        const tell=x=>fetch('/news?'+encodeURIComponent(x));
        document.querySelectorAll('input[type=file]').forEach(f=>f.addEventListener('change',()=>{for(const x of f.files){tell('got '+f.id+' '+x.name+' '+x.size);if(f.hidden){const d=document.createElement('div');d.textContent=x.name;document.body.append(d)}}}));
        document.querySelectorAll('.send').forEach(b=>b.onclick=()=>tell('SENT'));
        const plus=document.getElementById('plus');if(plus)plus.onclick=()=>{document.getElementById('menu').hidden=false};
        </script>
        """;
    static readonly Dictionary<string,(string Title,string Body)> pages=new(){
        ["/mail"]=("Letter to Rose","<h1>New letter</h1><p>To: Rose</p><textarea aria-label='Letter' rows=5 cols=50></textarea><p><button class=send>Send</button> <button onclick=\"mail.click()\">Attach files</button> <button>Insert link</button> <button>Insert files using Drive</button><input type=file id=mail hidden>"),
        ["/form"]=("Garden job form","<h1>Work in the garden</h1><p><label>Resume <input type=file id=resume></label><p><label>Cover letter <input type=file id=letter></label><p><button class=send>Submit application</button>"),
        ["/chat"]=("Garden chat","<h1>Garden chat</h1><button id=plus aria-label='Add files and more' aria-haspopup=menu>+</button> <button class=send>Send</button><div id=menu role=menu hidden><div role=menuitem tabindex=0 onclick=\"menu.hidden=true;chat.click()\">Upload a file</div><div role=menuitem tabindex=0>Create a poll</div></div><input type=file id=chat hidden>"),
        ["/other"]=("Another letter","<h1>Something else</h1><button onclick=\"other.click()\">Attach files</button><input type=file id=other hidden>")};
    static HttpListener Serve(){
        var site=new HttpListener();site.Prefixes.Add("http://localhost:8317/");site.Start();
        new Thread(()=>{while(site.IsListening)try{
            var c=site.GetContext();string path=c.Request.Url!.AbsolutePath;
            if(path=="/news")news.Enqueue(Uri.UnescapeDataString(c.Request.Url.Query.TrimStart('?')));
            byte[] b=pages.TryGetValue(path,out var p)?Encoding.UTF8.GetBytes(Page.Replace("TITLE",p.Title).Replace("BODY",p.Body)):[];
            c.Response.ContentType="text/html; charset=utf-8";c.Response.OutputStream.Write(b);c.Response.Close();
        }catch(Exception e) when(e is HttpListenerException or ObjectDisposedException or InvalidOperationException){}}){IsBackground=true}.Start();
        return site;
    }
    static nint Titled(string part){nint found=0;EnumWindows((h,_)=>{if(!IsWindowVisible(h))return true;var b=new StringBuilder(300);GetWindowText(h,b,300);if(b.ToString().Contains(part)){found=h;return false;}return true;},0);return found;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder b,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint m,nint w,nint l);
    [DllImport("user32.dll")] static extern nint GetDlgItem(nint h,int id);
    static nint Chooser(){nint found=0;EnumWindows((h,_)=>{var b=new StringBuilder(64);GetClassName(h,b,64);if(IsWindowVisible(h) && b.ToString()=="#32770" && GetDlgItem(h,1148)!=0){found=h;return false;}return true;},0);return found;}
    static void CloseChooser(){for(int i=0;i<4 && Chooser() is var h && h!=0;i++){PostMessage(h,0x0111,2,0);Thread.Sleep(500);}}
    static string News(){var all=news.ToArray();news.Clear();return string.Join("; ",all);}

    // The temporary user's home is new and empty. Without these folders Windows shows "Location is not available" over the window for choosing.
    static void UsualFolders(){foreach(string place in new[]{"Desktop","Documents","Pictures","Music","Videos","Downloads"})Directory.CreateDirectory(Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,place));}
    // A button that only says "Upload" may do more than open the choice of a file, so it gets its own click first.
    static void Uploading(){
        UsualFolders();File.WriteAllBytes(Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,"Downloads","Garden insurance 2026.pdf"),new byte[3210]);
        F.Form letter=null!;F.Label shown=null!;nint own=0;
        garden.Invoke(()=>{
            letter=new F.Form{Text="Letter program",StartPosition=F.FormStartPosition.Manual,Bounds=new(200,150,900,500)};
            var pick=new F.Button{Text="Upload",Size=new(140,40),Location=new(30,30)};shown=new F.Label{AutoSize=true,Location=new(30,120)};
            pick.Click+=(_,_)=>{using var d=new F.OpenFileDialog();if(d.ShowDialog(letter)==F.DialogResult.OK)shown.Text=Path.GetFileName(d.FileName);};
            letter.Controls.AddRange([pick,shown]);letter.Show();own=letter.Handle;
        });
        string InProgram(){string s="";garden.Invoke(()=>s=shown.Text);return s;}
        bool Asked()=>Until(()=>{try{return Part("Approve") is {} b && !b.Current.IsOffscreen && Named(b)=="Press";}catch(System.Windows.Automation.ElementNotAvailableException){return false;}},9000);
        Ask(own,"attach the garden insurance PDF");Said("Should I attach",9000);Ask(own,"yes");
        bool asked=Asked();Thread.Sleep(1500);
        Check(asked && InProgram()=="" && Chooser()==0,$"a button that only says “Upload” is asked about before the press: “{Words("Answer")}”");Photo("upload");
        if(asked && Card("Press","Approve")){
            string from=DateTime.Now.ToString("HH:mm:ss.fff");
            bool ok=Until(()=>InProgram().Contains("Garden insurance 2026.pdf"),15000);
            Check(ok,$"after the click the file is there: “{InProgram()}”. It says “{Said("attached",9000)}”");
            if(!ok){Say("  "+State()+" chooser "+Chooser());Photo("not-pressed");Story(from);}
        }
        CloseChooser();garden.Invoke(()=>letter.Close());
    }
    // What the program did and what went wrong inside it since then, with times. Everything on this computer is made up.
    static void Story(string from){
        var lines=calls.ToList();string log=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Godview","voice-steps.log");
        try{lines.AddRange(File.ReadLines(said+".times").Where(l=>string.CompareOrdinal(l,from)>=0));}catch(IOException){}
        try{lines.AddRange(File.ReadLines(said+".faults").Where(l=>string.CompareOrdinal(l,from)>=0));}catch(IOException){}
        try{using var f=new StreamReader(new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite));while(f.ReadLine() is string l)if(l.Length>6 && string.CompareOrdinal(l[6..],from)>=0)lines.Add(l[6..]);}catch(IOException){}
        foreach(string l in lines.Where(l=>string.CompareOrdinal(l,from)>=0).OrderBy(x=>x,StringComparer.Ordinal).Take(90))Say("    "+l);
    }
    static void Attaching(){
        UsualFolders();
        string downloads=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,"Downloads");
        void Make(string name,int size){File.WriteAllBytes(Path.Combine(downloads,name),new byte[size]);}
        Make("Garden insurance 2026.pdf",3210);Make("Garden resume.pdf",2345);Make("Greenhouse plan.docx",1234);Make("tulips.png",777);
        // Asked first, answered with yes, and only then done.
        bool Do(nint front,string words,string file,Func<string> got,string where,string answer="yes"){
            News();Ask(front,words);string asked=Said("Should I attach",9000);
            bool named=asked.Contains(file) && asked.Contains("Should I attach");
            bool still=got()=="" && (front==Chooser() || Chooser()==0);
            Check(named && still,$"{where}: “{words}” asks first and names the file: “{asked}”{(still?"":" but something happened already")}");
            if(!named){Photo("no-question");Say("  "+Reason());return false;}
            Ask(front,answer);bool ok=Until(()=>got().Contains(file),15000);string said=ok?Said("attached",9000):Words("Answer");
            Check(ok,$"{where}: after “{answer}” the file is there: “{got()}”. It says “{said}”");
            if(!ok){Photo("not-attached");Say("  "+Reason());CloseChooser();return false;}
            Check(said.Contains("I attached") && Chooser()==0,$"{where}: it says so, and the window for choosing is closed");
            return true;
        }

        // ---- a normal program
        F.Form letter=null!;F.Label shown=null!;nint own=0;
        garden.Invoke(()=>{
            letter=new F.Form{Text="Letter program",StartPosition=F.FormStartPosition.Manual,Bounds=new(200,150,900,500)};
            var pick=new F.Button{Text="Attach file",Size=new(140,40),Location=new(30,30)};var send=new F.Button{Text="Send",Size=new(140,40),Location=new(200,30)};
            shown=new F.Label{AutoSize=true,Location=new(30,120)};
            pick.Click+=(_,_)=>{using var d=new F.OpenFileDialog();if(d.ShowDialog(letter)==F.DialogResult.OK)shown.Text=Path.GetFileName(d.FileName);};
            send.Click+=(_,_)=>news.Enqueue("SENT");letter.Controls.AddRange([pick,send,shown]);letter.Show();own=letter.Handle;
        });
        string InProgram(){string s="";garden.Invoke(()=>s=shown.Text);return s;}
        Do(own,"attach the garden insurance PDF","Garden insurance 2026.pdf",InProgram,"a normal program");
        garden.Invoke(()=>shown.Text="");
        Ask(own,"attach the garden insurance PDF");Said("Should I attach",9000);Ask(own,"no");Thread.Sleep(2500);
        Check(InProgram()=="" && Chooser()==0,$"after “no” nothing is attached: “{Words("Answer")}”");
        // The person opened the window for choosing a file. Only the choice is left.
        garden.BeginInvoke(()=>letter.Controls.OfType<F.Button>().First().PerformClick());
        if(Until(()=>Chooser()!=0,5000)){Thread.Sleep(1200);Do(Chooser(),"choose my newest picture","tulips.png",InProgram,"the window for choosing was open");CloseChooser();}
        else Check(false,"the window for choosing did not open for the test");
        garden.Invoke(()=>{shown.Text="";});
        // A file that is gone by the time of the yes.
        Ask(own,"attach the greenhouse plan document");Said("Should I attach",9000);File.Delete(Path.Combine(downloads,"Greenhouse plan.docx"));Ask(own,"yes");Thread.Sleep(3000);
        Check(InProgram()=="" && Chooser()==0,$"a file that vanished is not attached: “{Words("Answer")}”");
        garden.Invoke(()=>letter.Close());
        Check(!news.Contains("SENT"),"Send was never pressed in the program");

        // ---- pages in real browsers
        using var site=Serve();
        foreach(var (browser,path) in new[]{("Edge",@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),("Chrome",@"C:\Program Files\Google\Chrome\Application\chrome.exe")}){
            if(!File.Exists(path)){Say("  no "+browser);continue;}
            string profile=Path.Combine(Path.GetTempPath(),"attach-"+browser);
            void Go(string page)=>Process.Start(new ProcessStartInfo(path,$"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --disable-features=msEdgeFirstRunExperience --window-size=1500,900 --window-position=100,60 http://localhost:8317{page}"){UseShellExecute=false})!.Dispose();
            nint Open(string page){Go(page);string title=pages[page].Title;if(!Until(()=>Titled(title)!=0,60000)){Go(page);if(Until(()=>Titled(title)!=0,30000)){Thread.Sleep(2500);return Titled(title);}Photo("no-page");throw new Exception(browser+" did not show "+title);}Thread.Sleep(2500);return Titled(title);}
            string sent="";
            string Got(){string s=string.Join("; ",news.ToArray());return s;}
            void Keep(){string s=News();if(s.Contains("SENT"))sent+=s;}
            nint h=Open("/mail");
            Do(h,"attach the garden insurance PDF to this email","Garden insurance 2026.pdf",Got,browser+", a letter");Check(Got().Contains("3210"),browser+": it is the whole file");Keep();
            Do(h,"add my newest picture to this message","tulips.png",Got,browser+", a second file","yes, attach it");Keep();
            h=Open("/form");
            Do(h,"upload my garden resume","Garden resume.pdf",Got,browser+", a form with two fields");Check(Got().Contains("got resume "),browser+": it is in the field for the resume: "+Got());Keep();
            Do(h,"attach the garden insurance PDF to the cover letter field","Garden insurance 2026.pdf",Got,browser+", the other field by name");Check(Got().Contains("got letter "),browser+": it is in the field that was named: "+Got());Keep();
            h=Open("/chat");
            Do(h,"upload the garden insurance PDF here","Garden insurance 2026.pdf",Got,browser+", behind a menu");Keep();
            // The person goes to another page before the yes.
            Ask(h,"attach the garden insurance PDF");Said("Should I attach",9000);h=Open("/other");Ask(h,"yes");Thread.Sleep(4000);
            Check(Got()=="" && Chooser()==0,$"{browser}: on another page the yes does nothing: “{Words("Answer")}”");CloseChooser();Keep();
            Check(sent=="",browser+": Send was never pressed "+sent);
            Photo(browser);
            if(Titled(pages["/other"].Title) is var last && last!=0)PostMessage(last,0x0010,0,0);Thread.Sleep(1500);
        }
    }
}
