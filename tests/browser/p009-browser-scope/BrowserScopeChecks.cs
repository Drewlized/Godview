using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    internal static (string Url, string Tab) ScopeState(nint h)
    {
        var doc = WebPage(h);
        return (Val(doc), CurrentTabKey(h, doc));
    }
}

internal static class BrowserScopeChecks
{
    static readonly ConcurrentQueue<(string Path,string Value)> hits = new();
    static int failed, passed;

    static void Check(string name, bool ok, string details)
    {
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name} {details}");
        if (ok) passed++; else failed++;
    }

    static void CheckQueries()
    {
        foreach (var (command, active, expected) in new (string,bool,string?)[] {
            ("In Wikipedia, search Justin Bieber.", true, "Justin Bieber"),
            ("search for polar bears", true, "polar bears"),
            ("search Wikipedia for C++", false, "C++"),
            ("Could you search Wikipedia for alpine lakes?", true, "alpine lakes"),
            ("search the web for alpine lakes", true, null),
            ("search google for alpine lakes", true, null),
            ("search github for alpine lakes", true, null),
            ("search for alpine lakes on Google", true, null),
            ("search for alpine lakes in a new tab", true, null),
            ("search for polar bears", false, null),
            ("don't search for alpine lakes", true, null),
            ("search for alpine lakes instead of glaciers", true, null),
            ("search for alpine lakes then open the first link", true, null),
            ("search for alpine lakes in the address bar", true, null)
        }) {
            var actual = Desktop.WikiTerm(command,active);
            Check("WikiTerm",actual==expected,$"active={active} command={command} expected={expected??"<none>"} actual={actual??"<none>"}");
        }
        Check("explicit new tab", Desktop.PageIntent("open the first link in a new tab")==null, "excluded from same-tab parser");
    }

    static async Task Serve(HttpListener listener)
    {
        while (listener.IsListening) {
            var c = await listener.GetContextAsync();
            var path = c.Request.Url!.AbsolutePath;
            string query = c.Request.QueryString["q"] ?? "";
            hits.Enqueue((path, query));
            string input = "<input name=q aria-label='Search' type=search autocomplete=off value='" +
                (path=="/replace" ? "old query" : "") + "'>";
            string form = "<form role=search action='/answer'>" + input + "<button>Search</button></form>";
            string link = "<a href='/destination'>Alpine lake article</a>";
            string body = path switch {
                "/cancel" => form,
                "/wiki" => "<h1>Wikipedia-style fixture</h1>"+form,
                "/replace" => "<h1>Search results</h1>"+form+link,
                "/journal" => "<aside>Unfamiliar journal</aside>"+form,
                "/missing" => "<h1>No search here</h1>"+link,
                "/below" => "<div style='height:150vh'>Long page</div>"+link,
                "/duplicate" => link+"<a href='/wrong'>Alpine lake article</a>",
                "/answer" => "<h1>Results for "+WebUtility.HtmlEncode(query)+"</h1>",
                "/destination" => "<h1>Alpine lake article</h1>",
                _ => ""
            };
            string html = "<meta charset=utf-8><title>Scope "+path+"</title><style>body{margin:28px;font:18px system-ui} input{width:220px}a{display:block;padding:18px}</style>"+body+
                "<script>document.addEventListener('submit',e=>navigator.sendBeacon('/submit?q='+encodeURIComponent(new FormData(e.target).get('q'))));"+
                "document.addEventListener('input',e=>navigator.sendBeacon('/typed?q='+encodeURIComponent(e.target.value)));</script>";
            var bytes = Encoding.UTF8.GetBytes(html);
            c.Response.ContentType="text/html; charset=utf-8";
            c.Response.ContentLength64=bytes.Length;
            c.Response.Headers["Cache-Control"]="no-store";
            try { await c.Response.OutputStream.WriteAsync(bytes); }
            catch(HttpListenerException) { }
            finally { c.Response.Close(); }
        }
    }

    static int Tabs(nint h) => AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,
        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem)).Count;

    static void Run(Process chrome, string root, string mode)
    {
        string path = "/"+mode;
        bool Title(string s) {chrome.Refresh(); return chrome.MainWindowTitle.Contains("Scope "+s);}
        if(!SpinWait.SpinUntil(()=>Title(path),15000)) throw new Exception("Chrome fixture unavailable");
        var h=chrome.MainWindowHandle;
        Desktop.Focus(h);
        Thread.Sleep(650);
        using var timeout=new CancellationTokenSource(15000);
        var ct=timeout.Token;
        if(mode is "wiki" or "journal") Desktop.Navigate(h,mode=="wiki"?"zoom in":"zoom out",ct);
        Thread.Sleep(350);
        var before=Desktop.ScopeState(h);
        int tabs=Tabs(h);
        if(before.Url!=root+path || before.Tab.Length==0 || tabs!=1) throw new Exception($"Initial document/tab mismatch url={before.Url} tabs={tabs} keyLength={before.Tab.Length}");
        hits.Clear();
        var timer=Stopwatch.StartNew();
        string result="";
        bool ok;
        if(mode=="newtab"){
            Desktop.Navigate(h,"new tab",ct);
            bool changed=SpinWait.SpinUntil(()=>Tabs(h)==2,4500);
            if(changed) Desktop.Navigate(h,"previous tab",ct);
            ok=changed && SpinWait.SpinUntil(()=>Title(path),4500) && Desktop.ScopeState(h)==before && Tabs(h)==2;
        } else if(mode is "below" or "duplicate"){
            var request=new Desktop.PageRequest("open","exact","alpine lake article",0,false);
            string Act()=>Desktop.UsePage(h,request,null,ct).Message;
            result=Act();
            ok=Desktop.ScopeState(h)==before && Tabs(h)==1 && !hits.Any(e=>e.Path is "/destination" or "/wrong");
            if(mode=="below"){
                Desktop.Navigate(h,"page down",ct);
                Thread.Sleep(600);
                result+=" | "+Act();
                ok=ok && SpinWait.SpinUntil(()=>Title("/destination"),4500) &&
                    Desktop.ScopeState(h)==(root+"/destination",before.Tab) && Tabs(h)==1 &&
                    hits.Count(e=>e.Path=="/destination")==1 && result.Contains("Opened ");
            } else ok=ok && result.Contains("several");
        } else {
            const string query="alpine lakes C++";
            var boxes=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))
                .Cast<AutomationElement>().Where(e=>e.Current.Name.Contains("address",StringComparison.OrdinalIgnoreCase)&&!e.Current.IsOffscreen).ToArray();
            if(boxes.Length!=1) throw new Exception("Unique omnibox unavailable");
            var bar=boxes[0];
            bar.SetFocus();
            if(!SpinWait.SpinUntil(()=>Automation.Compare(AutomationElement.FocusedElement,bar),1500)) throw new Exception("Cannot confirm initial omnibox focus");
            string Bar()=>((ValuePattern)bar.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
            string original=Bar();
            bool cancelled=false;
            if(mode=="cancel")timeout.Cancel();
            timer.Restart();
            try {result=Desktop.InPage(h,query,ct);}
            catch(OperationCanceledException) when(mode=="cancel"){cancelled=true;}
            catch(InvalidOperationException e) when(mode=="missing"){result=e.Message;}
            if(mode is "missing" or "cancel"){
                Thread.Sleep(300);
                ok=Desktop.ScopeState(h)==before && Tabs(h)==1 && Bar()==original && (mode!="cancel" || cancelled) &&
                    !hits.Any(e=>e.Path is "/typed" or "/submit" or "/answer");
            } else {
                bool reached=SpinWait.SpinUntil(()=>Title("/answer"),2500);
                var after=Desktop.ScopeState(h);
                ok=reached && after.Tab==before.Tab && Tabs(h)==1 &&
                    after.Url==root+"/answer?q=alpine+lakes+C%2B%2B" &&
                    hits.Count(e=>e.Path=="/submit")==1 && hits.Count(e=>e.Path=="/answer")==1 &&
                    hits.Where(e=>e.Path is "/submit" or "/answer").All(e=>e.Value==query);
                result+=" url="+after.Url;
            }
        }
        Check(mode,ok,$"elapsedMs={timer.ElapsedMilliseconds} result={result} events=[{string.Join(",",hits.Select(e=>e.Path+"="+e.Value))}]");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if(Environment.GetEnvironmentVariable("GV_RUNNER_ENVIRONMENT")!="github-hosted") return 2;
        CheckQueries();
        using var port=new TcpListener(IPAddress.Loopback,0);
        port.Start(); string root="http://127.0.0.1:"+((IPEndPoint)port.LocalEndpoint).Port;port.Stop();
        using var server=new HttpListener();server.Prefixes.Add(root+"/");server.Start();
        var serving=Serve(server);
        var user=args[1];var password=Console.ReadLine()??throw new Exception("Missing disposable account");
        foreach(var mode in new[]{"wiki","replace","journal","missing","cancel","below","duplicate","newtab"}){
            var profile=Path.Combine(@"C:\Users",user,"AppData","Local",Guid.NewGuid().ToString("N"));
            var start=new ProcessStartInfo(args[0]){UseShellExecute=false,UserName=user,Domain=Environment.MachineName,PasswordInClearText=password,LoadUserProfile=true,WorkingDirectory=Path.GetDirectoryName(args[0])!};
            foreach(var arg in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check","--disable-background-networking","--force-renderer-accessibility","--disable-features=Translate","--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1","--window-size=850,620",root+"/"+mode})start.ArgumentList.Add(arg);
            using var chrome=Process.Start(start)!;
            try {Run(chrome,root,mode);if(serving.IsFaulted)throw serving.Exception!;}
            catch(Exception e){Check(mode,false,e.ToString());}
            finally {
                if(!chrome.HasExited)chrome.Kill(true);
                chrome.WaitForExit(5000);
                try{Directory.Delete(profile,true);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        Console.WriteLine($"SUMMARY passed={passed} failed={failed}");
        return failed==0?0:1;
    }
}
