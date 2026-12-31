using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

internal static class TalkProbe
{
    internal static IntPtr Window;
    internal static string Skill="";
    internal static readonly List<string> Marks=new();
    internal static void Mark(string what){lock(Marks)Marks.Add(Environment.TickCount64%1000000+" "+what);}
    internal static Process NoStart(object info)=>throw new InvalidOperationException("The trial never starts another program: "+info);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h,int how);
    [DllImport("user32.dll")] internal static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
}

// Whole requests: the sentence arrives where heard speech arrives, and the browser is looked at afterwards.
public partial class Popup
{
    async Task TalkFlow()
    {
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        int failed=0,passed=0;string root=Environment.GetEnvironmentVariable("TALK_FILES")!,name=Environment.GetEnvironmentVariable("TALK_BROWSER")!;
        TalkProbe.SystemParametersInfo(0x2001,0,0,0);
        CancellationTokenSource mic=new();int asked=0;string question="";
        async Task Idle(int seconds=60){
            long limit=Environment.TickCount64+seconds*1000;int quiet=0;
            while(quiet<4 && Environment.TickCount64<limit){
                await Task.Delay(25);
                if(consent is {Task.IsCompleted:false}){asked++;question=Answer.Text;Accept(this,new());await Task.Delay(100);}
                quiet=session==null && pendingTurns.Count==0 && speakerPending==0?quiet+1:0;
            }
            if(quiet<4)log.WriteLine("NOTE a request was still open in mode "+mode);
        }
        void Say(string words){issuedAt=0;DeliverWords(StampDelivery(),words,true,[],mic.Token);}
        int profile=0;
        IntPtr[] Windows()=>Process.GetProcessesByName(name).Select(p=>{using(p)return p.MainWindowHandle;}).Where(h=>h!=0).ToArray();
        async Task Open(int pages){
            foreach(var p in Process.GetProcessesByName(name))using(p)try{p.Kill();}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            await Task.Delay(500);
            string data=Path.GetFullPath("profile-"+ ++profile),urls=string.Join(" ",(pages<0?["catch","page1"]:Enumerable.Range(1,pages).Select(i=>"page"+i)).Select(i=>"\"file:///"+Path.Combine(root,i+".html").Replace('\\','/')+"\""));
            using(Process.Start(new ProcessStartInfo(name+".exe",$"--no-first-run --no-default-browser-check --force-renderer-accessibility --window-position=0,0 --window-size=1100,750 --user-data-dir=\"{data}\" {urls}"){UseShellExecute=true})){}
            for(int i=0;i<150 && Windows().Length==0;i++)await Task.Delay(200);
            var h=Windows().First();await Task.Delay(2500);
            for(int i=0;i<15 && TalkProbe.GetForegroundWindow()!=h;i++){TalkProbe.keybd_event(0x87,0,0,0);TalkProbe.keybd_event(0x87,0,2,0);TalkProbe.ShowWindow(h,5);TalkProbe.SetForegroundWindow(h);await Task.Delay(200);}
            TalkProbe.Window=h;
        }
        string Title()=>Desktop.Name(TalkProbe.GetForegroundWindow());
        Task<string[]> Seen()=>Task.Run(()=>AutomationElement.FromHandle(TalkProbe.GetForegroundWindow()).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.IsOffscreenProperty,false)).Cast<AutomationElement>()
            .Select(a=>{try{return a.Current.Name??"";}catch(ElementNotAvailableException){return "";}}).ToArray());
        async Task Turn(int pages,string words,string skill,Func<Task<bool>> right){
            try{
                await Open(pages);
                StopSession();EndTurn();ResetTurns();ClearQueuedSpeech();ForgetWindowsTurn();
                mic.Cancel();mic=new();live=mic;previous=TalkProbe.Window;Answer.Text="";question="";asked=0;TalkProbe.Skill="";
                recent=lastLive=earlyDone=echo="";issuedAt=echoEnd=0;negativeUntil=0;pendingChoice=null;lastSpoken=null;standby=false;Navigate.IsChecked=true;
                lock(turnLog)turnLog.Clear();lock(TalkProbe.Marks)TalkProbe.Marks.Clear();var clock=Stopwatch.StartNew();Say(words);await Idle();double took=clock.Elapsed.TotalSeconds;
                bool ok=false;for(int i=0;i<12 && !(ok=await right());i++)await Task.Delay(400);
                ok&=skill=="*" || TalkProbe.Skill==skill;
                log.WriteLine((ok?"PASS ":"FAIL ")+$"“{words}” in {took:0.0} s, skill {(TalkProbe.Skill==""?"none":TalkProbe.Skill)}, questions {asked}{(asked>0?" “"+question+"”":"")}, title “{Title()}” · “{Answer.Text}”");
                if(!ok && pages<0)log.WriteLine("    page says "+string.Join(" / ",(await Seen()).Where(n=>n.StartsWith("caught") || n=="nothing yet"))+", front "+Title());
                // Where the time went, without words from the screen.
                if(took>2)lock(turnLog)foreach(string line in turnLog.TakeLast(14))log.WriteLine("    "+line);
                if(took>1)lock(TalkProbe.Marks)log.WriteLine("    marks "+string.Join(", ",TalkProbe.Marks.Take(40)));
                if(ok)passed++;else failed++;
            }catch(Exception e){failed++;log.WriteLine($"FAIL “{words}” {e.GetType().Name} {e.Message}");}
        }
        Func<Task<bool>> Titled(string pattern)=>()=>Task.FromResult(Regex.IsMatch(Title(),pattern,RegexOptions.IgnoreCase));
        Func<Task<bool>> There(string text)=>async ()=>(await Seen()).Any(n=>n.Contains(text,StringComparison.OrdinalIgnoreCase));
        // Edge shows these in a small window without a title.
        Func<Task<bool>> Shows(string title,string inside)=>async ()=>Regex.IsMatch(Title(),title,RegexOptions.IgnoreCase) || Title()!="Page one" && await There(inside)();
        try{
            // Any way that does it is right for "*": GODVIEW already knew some of these without skills.
            await Turn(1,"Show my history.","browser.history",Shows("history","Delete browsing data"));
            await Turn(1,"Can you show me my downloads, please?","browser.downloads",Shows("download","Open downloads folder"));
            await Turn(3,"Go to the last tab.","*",Titled("Page three"));
            await Turn(3,"Move this tab to the right.","browser.tab-right",Titled("Page one"));
            await Turn(1,"Zoom in.","*",There("zoom 110"));
            await Turn(1,"Open the find bar.","browser.find",()=>Task.Run(()=>AutomationElement.FocusedElement?.Current.Name?.Contains("Find",StringComparison.OrdinalIgnoreCase)==true));
            await Turn(1,"Scroll to the bottom.","*",There("at the bottom"));
            await Turn(1,"Open my bookmarks.","browser.bookmarks",Shows("^(bookmarks|favorites)","Search favorites"));
            await Turn(1,"Open the developer tools.","browser.developer-tools",async ()=>await There("Elements")() || await There("Open DevTools")());
            await Turn(1,"How do I open my history?","",()=>Task.FromResult(Title().StartsWith("Page one") && Answer.Text.Contains("Ctrl+H")));
            // A page that takes every shortcut for itself, as an online spreadsheet does. It writes down what it caught.
            await Turn(-1,"Bookmark all tabs.","browser.bookmark-all",Titled("all tabs"));
            await Turn(-1,"Show my history.","browser.history",Shows("history","Delete browsing data"));
            await Turn(-1,"Save this page.","browser.save-page",Titled("^Save As"));
            await Turn(-1,"Open my bookmarks.","browser.bookmarks",Shows("^(bookmarks|favorites)","Search favorites"));
            await Turn(1,"Don't show my history.","",Titled("Page one"));
            await Turn(1,"I love looking at my history.","",Titled("Page one"));
        }catch(Exception e){failed++;log.WriteLine("FAIL trial "+e);}
        log.WriteLine($"Passed {passed}, failed {failed}");
        if(failed>0)Environment.ExitCode=1;
        log.WriteLine("END OF TALK TRIAL");
    }
}
