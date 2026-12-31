using System.Diagnostics;
using System.IO;

// "Every time I open Paint, open Google Chrome" and "whenever a download finishes, open the folder", with Windows' own programs
// and made-up files on a throwaway computer.
static partial class Program{
    static void EveryTime(){
        UsualFolders();
        string downloads=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,"Downloads");
        int Open(string name){int n=0;foreach(var p in Process.GetProcessesByName(name))using(p)if(p.MainWindowHandle!=0)n++;return n;}
        void End(string name){foreach(var p in Process.GetProcessesByName(name))using(p)try{p.Kill();p.WaitForExit(3000);}catch(Exception){}}
        void Person(string program){using var _=Process.Start(new ProcessStartInfo(program){UseShellExecute=true});} // Opened like from the Start menu, not by the program.
        End("mspaint");
        // Chrome, because the user of this test may not start File Explorer, and has no list of apps. Its first start is slow.
        int Browser(){int n=0;foreach(var p in Process.GetProcessesByName("chrome"))using(p)if(p.MainWindowHandle!=0)n++;return n;}
        void CloseChrome(){End("chrome");}
        const string chrome=@"C:\Program Files\Google\Chrome\Application\chrome.exe";
        Person(chrome);Until(()=>Browser()>0,60000);Thread.Sleep(5000);CloseChrome();
        Ask("Every time I open Paint, open Google Chrome");string made=Said("From now on",12000);
        // This Windows may not list Paint. A program that is open can be named too.
        if(made.Contains("don’t know an app")){Say("  Paint isn't in the list here");Person("mspaint.exe");Until(()=>Open("mspaint")==1,15000);Ask("Every time I open Paint, open Google Chrome");made=Said("From now on",12000);End("mspaint");Thread.Sleep(6000);}
        Check(made.Contains("every time Paint opens, open Google Chrome"),"it says back what it will do: “"+made+"”");
        Thread.Sleep(4000);Check(Browser()==0,"nothing opens before Paint does");Photo("every-made");
        for(int i=1;i<=2;i++){
            var c=Stopwatch.StartNew();Person("mspaint.exe");Until(()=>Open("mspaint")==1,15000);long there=c.ElapsedMilliseconds;
            bool ok=Until(()=>Browser()==1,15000);Check(ok,$"time {i}: Chrome opens {c.ElapsedMilliseconds-there} ms after Paint is there. It says “{Words("Answer")}”");if(!ok)Photo("every-"+i);
            Thread.Sleep(6000);Check(Browser()==1,$"time {i}: only once: {Browser()}");
            CloseChrome();End("mspaint");Thread.Sleep(7000);
        }
        Ask("what do you do every time?");string list=Said("Every time Paint",6000);Check(list.Contains("Every time Paint opens, open Google Chrome."),"the list: “"+list+"”");
        Ask("every time I open Paint, delete my downloads");string no=Said("nothing up",6000);Check(no.Contains("I can’t") && no.Contains("nothing up"),"it doesn’t delete by itself: “"+no+"”");
        Ask("stop doing that every time I open Paint");string over=Said("no longer",6000);Check(over.Contains("no longer"),"ended: “"+over+"”");
        Person("mspaint.exe");Until(()=>Open("mspaint")==1,15000);Thread.Sleep(7000);Check(Browser()==0,"then Paint opens alone");End("mspaint");CloseChrome();

        Ask("whenever a download finishes, open Google Chrome");made=Said("From now on",12000);Check(made.Contains("a download is done, open Google Chrome"),"downloads: “"+made+"”");
        string part=Path.Combine(downloads,"seed list.pdf.crdownload"),whole=Path.Combine(downloads,"seed list.pdf");
        File.WriteAllBytes(part,new byte[2000]);Thread.Sleep(5000);Check(Browser()==0,"while it runs, nothing happens: “"+Words("Answer")+"”");
        string from=DateTime.Now.ToString("HH:mm:ss.fff");File.WriteAllBytes(part,new byte[9000]);File.Move(part,whole);bool done=Until(()=>Browser()>0,25000);
        Check(done,"the download is done, and Chrome opens: “"+Words("Answer")+"”");Said("Opening Chrome",15000);Thread.Sleep(3000);Photo("every-download");if(!done)Story(from);CloseChrome();Thread.Sleep(3000);
        // The folder itself. Only told, because File Explorer may be refused to this user.
        Ask("whenever a download finishes, open the folder");Said("open the folder",9000);from=DateTime.Now.ToString("HH:mm:ss.fff");string next=Path.Combine(downloads,"seed plan.pdf");
        File.WriteAllBytes(next+".crdownload",new byte[2000]);Thread.Sleep(5000);File.Move(next+".crdownload",next);Thread.Sleep(20000);Say("  the folder: “"+Words("Answer")+"”");Story(from);
        Ask("stop doing that every time");Said("no longer",6000);
        File.WriteAllBytes(part,new byte[2000]);Thread.Sleep(5000);File.Move(part,Path.Combine(downloads,"seed list (1).pdf"));Thread.Sleep(12000);
        Check(Words("Answer").Contains("no longer"),"after “stop doing that every time” a download opens nothing: “"+Words("Answer")+"”");
    }
}
