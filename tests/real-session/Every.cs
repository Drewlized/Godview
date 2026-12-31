using System.Diagnostics;
using System.IO;

// "Every time I open Paint, open Notepad" and "whenever a download finishes, open the folder", with Windows' own programs
// and made-up files on a throwaway computer.
static partial class Program{
    static void EveryTime(){
        UsualFolders();
        string downloads=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,"Downloads");
        int Open(string name){int n=0;foreach(var p in Process.GetProcessesByName(name))using(p)if(p.MainWindowHandle!=0)n++;return n;}
        void End(string name){foreach(var p in Process.GetProcessesByName(name))using(p)try{p.Kill();p.WaitForExit(3000);}catch(Exception){}}
        void Person(string program){using var _=Process.Start(new ProcessStartInfo(program){UseShellExecute=true});} // Opened like from the Start menu, not by the program.
        End("mspaint");End("notepad");
        Ask("Every time I open Paint, open Notepad");string made=Said("From now on",12000);
        Check(made.Contains("every time Paint opens, open Notepad"),"it says back what it will do: “"+made+"”");
        Thread.Sleep(4000);Check(Open("notepad")==0,"nothing opens before Paint does");Photo("every-made");
        for(int i=1;i<=2;i++){
            var c=Stopwatch.StartNew();Person("mspaint.exe");Until(()=>Open("mspaint")==1,15000);long there=c.ElapsedMilliseconds;
            bool ok=Until(()=>Open("notepad")==1,15000);Check(ok,$"time {i}: Notepad opens {c.ElapsedMilliseconds-there} ms after Paint is there. It says “{Words("Answer")}”");if(!ok)Photo("every-"+i);
            Thread.Sleep(6000);Check(Open("notepad")==1,$"time {i}: only once: {Open("notepad")}");
            End("notepad");End("mspaint");Thread.Sleep(7000);
        }
        Ask("what do you do every time?");string list=Said("Every time Paint",6000);Check(list.Contains("Every time Paint opens, open Notepad."),"the list: “"+list+"”");
        Ask("every time I open Paint, delete my downloads");string no=Said("nothing up",6000);Check(no.Contains("I can’t") && no.Contains("nothing up"),"it doesn’t delete by itself: “"+no+"”");
        Ask("stop doing that every time I open Paint");string over=Said("no longer",6000);Check(over.Contains("no longer"),"ended: “"+over+"”");
        Person("mspaint.exe");Until(()=>Open("mspaint")==1,15000);Thread.Sleep(7000);Check(Open("notepad")==0,"then Paint opens alone");End("mspaint");

        Ask("whenever a download finishes, open the folder");made=Said("From now on",12000);Check(made.Contains("a download is done, open the folder"),"downloads: “"+made+"”");
        string part=Path.Combine(downloads,"seed list.pdf.crdownload"),whole=Path.Combine(downloads,"seed list.pdf");
        File.WriteAllBytes(part,new byte[2000]);Thread.Sleep(5000);Check(Words("Answer")==made,"while it runs, nothing happens: “"+Words("Answer")+"”");
        File.WriteAllBytes(part,new byte[9000]);File.Move(part,whole);string folder=Said("the folder.",25000);
        Check(folder.Contains("Here’s the folder"),"the folder opens: “"+folder+"”");Photo("every-download");
        Ask("stop doing that every time");Said("no longer",6000);
        File.WriteAllBytes(part,new byte[2000]);Thread.Sleep(5000);File.Move(part,Path.Combine(downloads,"seed list (1).pdf"));Thread.Sleep(12000);
        Check(Words("Answer").Contains("no longer"),"after “stop doing that every time” a download opens nothing: “"+Words("Answer")+"”");
    }
}
