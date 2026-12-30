using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;
// Does Godview's "is anything in front" check agree with a real Chrome page?
// Runs on a private desktop with an empty profile and a made-up local page.
internal static class HitTest{
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    const string Page="""
<!doctype html><title>Hit fixture</title><style>
body{margin:12px;font:16px sans-serif}.row{display:flex;flex-wrap:wrap;gap:10px}
.card{position:relative;width:190px}.thumb{display:block;position:relative;height:90px;background:#246}
.thumb img{width:100%;height:100%}.shade{position:absolute;inset:0;background:linear-gradient(transparent,#0006)}
.pass{pointer-events:none}.time{position:absolute;right:4px;bottom:4px;background:#000;color:#fff;font-size:12px}
.grow{transition:transform .2s;will-change:transform}.grow:hover{transform:scale(1.03)}
.wrap{width:150px}.front{position:absolute;inset:0;background:#fff}
</style><nav><a href="#home">Home link</a> <a href="#news"><b>News</b> link</a> <button>Plain button</button> <button><span><svg width=16 height=16><rect width=16 height=16 /></svg></span> Icon button</button></nav>
<div class=wrap>Text before <a href="#two">a link that runs over two lines</a> text after it here</div>
<div class=row id=r></div><script>
const png='data:image/svg+xml,'+encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="190" height="90"><rect width="190" height="90" fill="teal"/></svg>');
let h='';for(let i=1;i<=8;i++)h+=`<div class="card grow"><a class=thumb href="#v${i}" aria-label="Video ${i}"><img alt="" src='${png}'><div class="shade pass"></div><span class=time>1:0${i}</span></a><h3><a href="#t${i}"><span>Title ${i}</span></a></h3></div>`;
h+=`<div class=card><a class=thumb href="#layer" aria-label="Layered video"><img alt="" src='${png}'></a><div class=shade style="height:90px"></div></div>`;
h+=`<div class=card><a class=thumb href="#hidden" aria-label="Hidden video"></a><div class=front><button style="width:100%;height:100%">Cookie notice</button></div></div>`;
r.innerHTML=h;setInterval(()=>{document.title='Hit fixture'},500);
</script>
""";
    delegate bool Each(nint h,nint l);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    static nint Shown(){
        nint found=0;
        EnumWindows((h,_)=>{var t=new StringBuilder(80);GetWindowText(h,t,80);if(IsWindowVisible(h) && t.ToString().StartsWith("Hit fixture")){found=h;return false;}return true;},0);
        return found;
    }
    static string Windows(){
        var all=new List<string>();
        EnumWindows((h,_)=>{var c=new StringBuilder(80);var t=new StringBuilder(80);GetClassName(h,c,80);GetWindowText(h,t,80);if(c.ToString().StartsWith("Chrome"))all.Add(c+"/"+t+"/"+IsWindowVisible(h));return true;},0);
        return string.Join("; ",all);
    }
    [STAThread] static int Main(){
        Process? chrome=null;string profile=Path.GetFullPath("profile");
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) || !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            File.WriteAllText("page.html",Page);
            var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Google\Chrome\Application\chrome.exe")){UseShellExecute=false};
            foreach(var arg in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check","--disable-background-networking","--disable-sync","--disable-component-update",
                "--force-renderer-accessibility","--disable-features=Translate","--window-position=10,10","--window-size=1100,800",new Uri(Path.GetFullPath("page.html")).AbsoluteUri})start.ArgumentList.Add(arg);
            chrome=Process.Start(start)!;
            nint h=0;
            if(!SpinWait.SpinUntil(()=>{Thread.Sleep(100);chrome.Refresh();h=Shown();return h!=0;},30000))throw new Exception("Chrome did not show the page. exited="+chrome.HasExited+" windows: "+Windows());
            Thread.Sleep(2500);
            var root=AutomationElement.FromHandle(h);
            var kinds=new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
            AutomationElement[] Find(){
                var page=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
                return page==null?[]:page.FindAll(TreeScope.Descendants,kinds).Cast<AutomationElement>().Where(x=>!x.Current.IsOffscreen).ToArray();
            }
            AutomationElement[] items=[];
            SpinWait.SpinUntil(()=>{Thread.Sleep(200);items=Find();return items.Length>=20;},15000);
            Log("controls "+items.Length);
            var first=new Dictionary<string,int>();var settled=new Dictionary<string,int>();int rounds=12;
            var random=new Random(7);
            for(int round=0;round<rounds;round++)foreach(var item in items.OrderBy(_=>random.Next())){
                string label=item.Current.Name;var p=Desktop.ActionPoint(item);
                if(Desktop.TopAt(p)!=h){Log("other window at "+label);continue;}
                if(!Desktop.ReceivesNow(item,p))first[label]=first.GetValueOrDefault(label)+1;
                if(!Desktop.Receives(item,p))settled[label]=settled.GetValueOrDefault(label)+1;
            }
            foreach(var item in items){string l=item.Current.Name;Log($"{l}: refused on first read {first.GetValueOrDefault(l)}/{rounds}, after rereading {settled.GetValueOrDefault(l)}/{rounds}");}
            bool ok=items.Length>=20 && items.Select(x=>x.Current.Name).Where(l=>l is not ("Layered video" or "Hidden video")).All(l=>settled.GetValueOrDefault(l)==0) && settled.GetValueOrDefault("Hidden video")==rounds;
            Log(ok?"PASS hit test":"FAIL hit test");
            return ok?0:1;
        }catch(Exception e){Log("FAIL "+e);return 1;}
        finally{if(chrome!=null){try{if(!chrome.HasExited)chrome.Kill(true);chrome.WaitForExit(8000);}catch(InvalidOperationException){}Thread.Sleep(800);try{Directory.Delete(profile,true);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}}
    }
}
