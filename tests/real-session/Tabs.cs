using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using F=System.Windows.Forms;

// "Copy the links of my open tabs" and "put the links of my open tabs into this email", with made-up pages from this computer in
// the real Edge and Chrome. The page itself tells what arrived in its text box and whether Send was pressed.
static partial class Program{
    static void Tabs(){
        UsualFolders();using var site=Serve();
        const string told="<script>addEventListener('input',e=>fetch('/news?'+encodeURIComponent('text '+e.target.value)));addEventListener('keydown',e=>{if(e.key=='Enter')fetch('/news?SENT')})</script>";
        pages["/roses"]=("How to grow roses","<h1>Roses</h1><p>Water them.</p>");pages["/tulips"]=("Tulips in spring","<h1>Tulips</h1><input aria-label=Search>");
        pages["/key"]=("Shared photos","<h1>Photos</h1>");pages["/login"]=("Sign in to the club","<h1>Sign in</h1>");
        pages["/draft"]=("Letter to the garden club","<h1>New letter</h1><textarea aria-label='Letter' rows=9 cols=80 autofocus></textarea><p><button class=send>Send</button>"+told);
        string Clip(){string s="";garden.Invoke(()=>s=F.Clipboard.GetText());return s;}
        foreach(var (browser,path) in new[]{("Edge",@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),("Chrome",@"C:\Program Files\Google\Chrome\Application\chrome.exe")}){
            if(!File.Exists(path)){Say("  no "+browser);continue;}
            string profile=Path.Combine(Path.GetTempPath(),"tabs-"+browser);
            void Go(string page,string more="")=>Process.Start(new ProcessStartInfo(path,$"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --disable-features=msEdgeFirstRunExperience --window-size=1500,900 --window-position=100,60 {more}http://localhost:8317{page}"){UseShellExecute=false})!.Dispose();
            nint Open(string page,string more=""){string title=pages[page.Split('?')[0]].Title;Go(page,more);if(!Until(()=>Titled(title)!=0,60000)){Go(page,more);if(!Until(()=>Titled(title)!=0,30000)){Photo("no-page");throw new Exception(browser+" did not show "+title);}}Thread.Sleep(2500);return Titled(title);}
            foreach(string page in new[]{"/roses","/tulips","/key?token=abcdef123456","/login","/roses"})Open(page);
            nint h=Open("/draft");News();
            bool Front()=>Until(()=>Titled(pages["/draft"].Title)==h,3000);
            garden.Invoke(()=>F.Clipboard.SetText("before"));
            var clock=Stopwatch.StartNew();Ask(h,"copy the links of my open tabs");string said=Said("Copied",40000);string got=Clip();
            Check(got=="How to grow roses: http://localhost:8317/roses\r\nTulips in spring: http://localhost:8317/tulips\r\nLetter to the garden club: http://localhost:8317/draft",$"{browser}: three links after {clock.ElapsedMilliseconds} ms for six tabs: “{got.Replace("\r\n"," | ")}”. It says “{said}”");
            if(!said.Contains("Copied")){Log("tabs");Photo(browser+"-tabs");}
            Check(said.Contains("Shared photos") && said.Contains("Sign in to the club") && !said.Contains("abcdef"),browser+": the page to sign in and the link with a key are left out and named");
            Check(Front(),browser+": the first tab is in front again");
            Ask(h,"put the links of my open tabs into this email");said=Said("nothing was sent",40000);Thread.Sleep(1200);string news=News();
            Check(news.Contains("http://localhost:8317/roses") && news.Contains("http://localhost:8317/tulips") && !news.Contains("8317/draft"),$"{browser}: the links are in the letter: “{news.Replace("\n"," | ")}”. It says “{said}”");
            Check(!news.Contains("SENT"),browser+": Enter and Send were never pressed");if(!news.Contains("8317/roses")){Photo(browser+"-letter");Say("  "+State());}
            Ask(h,"save my open tabs as a list");said=Said("Saved",40000);string docs=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,"Documents");
            string[] Lists()=>Directory.GetFiles(docs,"Open tabs*.txt");
            Check(Lists().Length==1 && File.ReadAllText(Lists()[0]).Contains("Tulips in spring: http://localhost:8317/tulips"),$"{browser}: a new list in Documents: “{said}”");
            Ask(h,"undo that");string back=Said("undid",9000);if(!back.Contains("undid")){Ask(h,"yes");back=Said("undid",15000);}
            Check(Lists().Length==0,$"{browser}: and it goes away again: “{back}”");foreach(string f in Lists())File.Delete(f);
            garden.Invoke(()=>F.Clipboard.SetText("before"));
            nint hidden=Open("/tulips",browser=="Edge"?"--inprivate ":"--incognito ");Ask(hidden,"copy the links of my open tabs");Until(()=>Words("Answer").Contains("collected nothing"),15000);
            Check(Clip()=="before" && Words("Answer").Contains("collected nothing"),$"{browser}: nothing from a private window: “{Words("Answer")}”");
            PostMessage(hidden,0x0010,0,0);PostMessage(h,0x0010,0,0);Thread.Sleep(2500);
        }
    }
}
