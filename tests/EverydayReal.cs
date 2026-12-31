using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// The same lists in programs of Windows and in the settings of Chrome. What the program shows afterwards decides,
// read by this test and not by GODVIEW. Only places that change nothing on the computer.
internal static partial class EverydayTrial{
    // Names: any of these, each at most once in a list. Shows: what the program is at now, as one of the names, or null.
    sealed record App(string Name,string File,string Arguments,string Title,string[] Names,Func<nint,string?> Shows,string? First=null,string? Address=null);
    static string? Header(nint h,ControlType kind,string[] names)=>AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty,kind),new PropertyCondition(AutomationElement.IsOffscreenProperty,false))).Cast<AutomationElement>().Select(a=>a.Current.Name).FirstOrDefault(names.Contains);
    static bool Bar(nint h)=>AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.StatusBar)).Cast<AutomationElement>().Any(a=>!a.Current.IsOffscreen && a.Current.BoundingRectangle.Height>2);

    static App[] Apps(){
        string folder=Directory.CreateDirectory("Practice files").FullName;
        for(int i=0;i<20;i++)File.WriteAllText(Path.Combine(folder,$"letter {i}.txt"),"made up");
        string text=Path.GetFullPath("made-up-2.txt");File.WriteAllText(text,"");
        string[] settings=["Bluetooth & devices","Network & internet","Personalization","Apps","Accounts","Time & language","Accessibility"],
            places=["Desktop","Downloads","Documents","Pictures","Music","Videos"],chrome=["Appearance","Downloads","Accessibility"];
        return [
            new("Settings","ms-settings:about","","Settings",settings,h=>Header(h,ControlType.Button,settings)),
            new("File Explorer","explorer.exe","\""+folder+"\"","Practice files",places,h=>places.FirstOrDefault(p=>Desktop.Name(h).StartsWith(p,StringComparison.Ordinal))),
            // Its menu entry needs the person's okay by today's rules. Then the menu is opened and the entry left alone.
            new("Notepad","notepad.exe","\""+text+"\"","made-up-2",["Status Bar"],h=>Bar(h)?"shown":"hidden","View"),
            new("7-Zip","C:\\Program Files\\7-Zip\\7zFM.exe","\""+folder+"\"","Practice files",["Details"],h=>Header(h,ControlType.HeaderItem,["Name"])==null?null:"Details","View"),
            new("Chrome settings","chrome.exe","--no-first-run --no-default-browser-check --force-renderer-accessibility --user-data-dir=\""+Path.GetFullPath("profile-real")+"\" --new-window about:blank","about:blank",chrome,
                h=>chrome.FirstOrDefault(p=>Desktop.Name(h).StartsWith("Settings - "+p,StringComparison.Ordinal)),Address:"chrome://settings/appearance")];
    }
    static int asked;
    // Which part doesn't see a control that is there.
    static async Task Why(nint h,string name){
        try{
            var desk=Desk(h);var target=new FastTarget([name.ToLowerInvariant()]);
            var found=await desk.Find(target,default);
            var may=found.There?await desk.May(new(KnownDo.Press,[name.ToLowerInvariant()]),found,default):FastMay.Lost;
            string tree=Desktop.InspectFor(h,"click "+found.Label,out _),id=Desktop.DirectClick(h,"click "+found.Label,out string unclear);
            Log($"  WHY {name}: found {found.Match} “{found.Label}” {found.Box}, may {may}, id “{id}” {unclear} {desk.Trouble}, {tree.Length} letters");
            foreach(string line in tree.Split('\n').Where(l=>l.Contains(name,StringComparison.OrdinalIgnoreCase)).Take(8))Log("    "+line.Trim());
            What(h,name);
        }catch(Exception e){Log("  WHY "+name+": "+e.GetType().Name+" "+e.Message);}
    }
    // Many requests in one window, to see whether anything is left after each.
    static async Task Same(List<Outcome> all,Random random){
        foreach(string place in new[]{"older window","newer window"}){
            using var ground=new Ground(place,"still",random.Next());
            for(int i=0;i<=120;i++){
                if(i%30==0){
                    for(int k=0;k<2;k++){GC.Collect();GC.WaitForPendingFinalizers();}
                    using var me=Process.GetCurrentProcess();
                    Log($"AFTER {i} in one {place}: {me.PrivateMemorySize64>>20} MB, {GC.GetTotalMemory(true)>>20} MB of it managed, {me.HandleCount} handles, {me.Threads.Count} threads");
                }
                var o=await Ask(ground,random);all.Add(o);
                if(!o.Right)Log((o.Wrong?"WRONG ":"back ")+place+": "+o.Text);
            }
        }
    }
    static async Task Real(List<Outcome> all,List<(bool Good,string Text)> stops,Random random,Func<bool> more){
        var apps=Apps();
        for(int round=0;more();round++)foreach(var app in apps){
            if(!more())break;
            Process? started=null;nint h=0;
            try{
                var old=Windows(app.Title);var there=Windows("");
                started=Process.Start(new ProcessStartInfo(app.File,app.Arguments){UseShellExecute=true});
                for(int i=0;i<150 && h==0;i++){Thread.Sleep(100);h=Windows(app.Title).Except(old).FirstOrDefault();}
                // A program may show its page in a window that somebody has open already. That one is not ours to use or to close.
                if(there.Contains(h)){h=0;started?.Dispose();started=null;Log("  "+app.Name+": it uses a window that was open before, so it is left out.");continue;}
                if(h==0)throw new Exception("no window");
                Thread.Sleep(3000);Front(h);
                if(app.Address!=null && GetForegroundWindow()==h){System.Windows.Forms.SendKeys.SendWait("^l");Thread.Sleep(300);System.Windows.Forms.SendKeys.SendWait(app.Address+"{ENTER}");Thread.Sleep(3500);}
                for(int i=0;i<6 && more();i++){
                    bool cut=i==5;
                    string? was=app.Shows(h);
                    string[] want=app.First!=null?[app.First,..app.Names]:app.Names.Where(n=>n!=was).OrderBy(_=>random.Next()).Take(random.Next(2,4)).ToArray();
                    string request=(random.Next(3) switch{0=>"click "+string.Join(", then click ",want),1=>"press "+string.Join(" and then press ",want),_=>"Click "+string.Join(", then ",want)+"."}).ToLowerInvariant();
                    Front(h);Park();await Task.Delay(random.Next(20,400));
                    using var stop=new CancellationTokenSource();using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);limit.CancelAfter(45_000);
                    var at=new List<long>();FastResult? r=null;long end=0;string said;int sent=-1;
                    var work=Go(h,request,limit.Token,at);
                    if(cut){await Task.Delay(random.Next(60,1600));bool running=!work.IsCompleted;stop.Cancel();await Task.Delay(250);if(running)sent=at.Count;}
                    try{(r,_,end,said)=await work;}catch(Exception e){said=e.GetType().Name+" "+e.Message;}
                    var pressed=lastPressed.ToArray();
                    bool order=pressed.Length<=want.Length && pressed.SequenceEqual(want.Take(pressed.Length)),finished=r is {Finished:true};
                    // The last press may still be on its way, and then the program shows it a little later.
                    string? shows=null,due=pressed.Length==0?was:app.Name=="Notepad"?pressed.Length<2?was:was=="shown"?"hidden":"shown":app.First!=null && pressed.Length<2?null:pressed[^1];
                    for(int t=0;t<25;t++){await Task.Delay(120);shows=app.Shows(h);if(due==null || shows==due)break;}
                    bool wrong=!order || finished && pressed.Length!=want.Length || due!=null && shows!=due && (finished || pressed.Length==0 && was!=null);
                    string told=$"“{request}”, pressed: {(pressed.Length==0?"nothing":string.Join(", ",pressed))}, shows {shows??"nothing known"} after {was??"nothing known"}. {said}";
                    if(cut){
                        bool good=!wrong && (sent<0 || at.Count<=sent);
                        stops.Add((good,(sent<0?"over before":"cut")+" in "+app.Name));
                        if(!good)Log($"WRONG after stop, {app.Name}: {told}");
                    }else{
                        var o=new Outcome(app.Name,"real",!wrong && finished,!wrong && !finished,wrong,at.Count>0?at[0]:0,end,told);all.Add(o);
                        if(o.Back && pressed.Length==0 && asked++<4)await Why(h,want[0]);
                        if(!o.Right || o.First>1000)Log($"{(o.Wrong?"WRONG":o.Back?"back":"slow "+o.First+" ms")} {app.Name}: {told}");
                    }
                    // An open menu would be in the way of the next one.
                    if(app.First!=null && GetForegroundWindow()==h)for(int k=0;k<2;k++){keybd_event(27,0,0,0);keybd_event(27,0,2,0);Thread.Sleep(150);}
                }
            }catch(Exception e){all.Add(new(app.Name,"real",false,true,false,0,0,e.GetType().Name));Log($"  {app.Name}: {e.GetType().Name} {e.Message}");}
            finally{
                if(h!=0){PostMessage(h,0x10,0,0);Thread.Sleep(900);}
                try{if(app.Name!="File Explorer" && started is {HasExited:false})started.Kill(true);}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
                started?.Dispose();
            }
        }
    }
}
