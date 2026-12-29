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
        foreach(var (cmd,expected) in new (string,string?)[] {
            ("search this site for alpine lakes","alpine lakes"),
            ("search for alpine lakes in the address bar",null),
            ("search here for C++","C++"),
            ("search this site for lakes then open the first link",null),
            ("do not search this site for lakes",null),
            ("search for alpine lakes in a new tab",null),
            ("search for polar bears instead of lakes",null)
        }) {
            string? got=Desktop.PageQuery(Actions.CommandText(cmd));
            Check("PageQuery",got==expected,$"command={cmd} expected={expected??"<none>"} actual={got??"<none>"}");
        }
        foreach(var cmd in new[]{"busca lagos en esta página","busca en Wikipedia lagos","no busques lagos","go to the second tab then search for lakes","switch to tab -1 then refresh","switch to tab two then go back","switch to tab two, actually three, then search for lakes"})
            Console.WriteLine($"OBSERVE only command={cmd} page={Desktop.PageQuery(Actions.CommandText(cmd))??"<none>"} wiki={Desktop.WikiTerm(cmd,true)??"<none>"}");
        Check("explicit new tab", Desktop.PageIntent("open the first link in a new tab")==null, "excluded from same-tab parser");
    }

    static void ExtendedQueries()
    {
        foreach(var (command,active,wiki,site) in new (string,bool,string?,string?)[] {
            ("search Wikipedia for -3.5 °C",false,"-3.5 °C",null),
            ("search Wikipedia for “then open Google”",true,"“then open Google”",null),
            ("could you search this site for C++  中文?",true,null,"C++  中文?"),
            ("search for +42  and  -7",false,null,"+42  and  -7"),
            ("busca en Wikipedia océanos",false,"océanos",null),
            ("busca lagos en esta página",true,null,"lagos"),
            ("¿podrías buscar en este sitio café?",false,null,"café?"),
            ("no busques lagos",true,null,null),
            ("search GitHub for bugs",true,null,null),
            ("search this site for lakes in a new tab",true,null,null),
            ("search for lakes in the Library tab",true,null,null),
            ("search for lakes, actually glaciers",true,null,null),
            ("search for lakes and open the first link",true,null,null),
            ("search for lakes in the address bar",false,null,null),
            ("search this site for “instead of”",false,null,"“instead of”"),
            ("open Wikipedia",true,null,null)
        }){
            var w=Desktop.WikiTerm(command,active);
            var p=Desktop.PageQuery(command);
            Check("ExtendedScope",w==wiki && p==site,$"command={command} wiki={w??"<none>"} site={p??"<none>"}");
        }
    }

    static async Task Serve(HttpListener listener)
    {
        while (listener.IsListening) {
            var c = await listener.GetContextAsync();
            var path = c.Request.Url!.AbsolutePath;
            string query = c.Request.QueryString["q"] ?? "";
            hits.Enqueue((path, query));
            if(path is "/redirector" or "/continue"){
                c.Response.Redirect((path=="/continue"?"/answer?q=":"/wrong?q=")+Uri.EscapeDataString(query));
                c.Response.Close();
                continue;
            }
            string input = "<input name=q aria-label='Search' type=search autocomplete=off value='" +
                (path=="/replace" ? "old query" : "") + "'>";
            string form = "<form role=search action='/answer'>" + input + "<button>Search</button></form>";
            string link = "<a href='/destination'>Alpine lake article</a>";
            string body = path switch {
                "/wp-ok" or "/wp-cancel" => form,
                "/wp-two" => form+form,
                "/wp-redirect" => form.Replace("/answer","/redirector"),
                "/wp-tab" => form.Replace("role=search","role=search target=_blank"),
                "/wp-retry" => form+"<script>document.querySelector('input').oninput=e=>e.target.value='overwritten'</script>",
                "/wp-stale" => form+"<script>document.querySelector('input').oninput=e=>e.target.replaceWith(e.target.cloneNode())</script>",
                "/wp-reload" => form+"<script>document.querySelector('input').oninput=()=>{if(!sessionStorage.once){sessionStorage.once=1;location.reload()}}</script>",
                "/stationary" => form+"<script>document.querySelector('form').onsubmit=e=>{e.preventDefault();document.body.innerHTML='<h1>Fresh results for alpine lakes C++</h1>';navigator.sendBeacon('/fresh')}</script>",
                "/legitimate" => form.Replace("/answer","/continue"),
                "/cancel" or "/latecancel" or "/repeat" => form,
                "/ambiguous" => form+form,
                "/redirect" => form.Replace("/answer","/redirector"),
                "/other-tab" => form.Replace("role=search","role=search target=_blank"),
                "/no-effect" => form.Replace("<form ", "<form onsubmit='return false' "),
                "/suggestion" => form+"<script>document.querySelector('input').oninput=e=>e.target.value='suggested'</script>",
                "/focus-change" => form+"<input id=other aria-label=Comments><script>document.querySelector('input').oninput=()=>document.getElementById('other').focus()</script>",
                "/delayed" => form+"<script>document.querySelector('form').onsubmit=e=>{e.preventDefault();setTimeout(()=>e.target.submit(),350)}</script>",
                "/dynamic" => form+"<script>document.querySelector('form').onsubmit=e=>{e.preventDefault();document.body.innerHTML='<h1>Results</h1>';history.pushState({},'', '/answer?'+new URLSearchParams(new FormData(e.target)))}</script>",
                "/cancelled-followup" => form,
                "/wrong" => "<h1>Unrelated destination</h1>",
                "/wiki" => "<h1>Wikipedia-style fixture</h1>"+form,
                "/replace" => "<h1>Search results</h1>"+form+link,
                "/events" => EventProbe.Page,
                "/journal" or "/reverse" => "<aside>Unfamiliar journal</aside>"+form,
                "/missing" => "<h1>No search here</h1>"+link,
                "/below" => "<div style='height:150vh'>Long page</div>"+link,
                "/duplicate" => link+"<a href='/wrong'>Alpine lake article</a>",
                "/answer" => "<h1>Results for "+WebUtility.HtmlEncode(query)+"</h1>",
                "/destination" => "<h1>Alpine lake article</h1>",
                _ => ""
            };
            string html = "<meta charset=utf-8><title>Scope "+path+"</title><style>body{margin:28px;font:18px system-ui} input{width:220px}a{display:block;padding:18px}</style>"+body+
                "<script>document.addEventListener('focusin',e=>navigator.sendBeacon('/focus?q='+e.target.tagName));"+
                "document.addEventListener('submit',e=>navigator.sendBeacon('/submit?q='+encodeURIComponent(new FormData(e.target).get('q'))));"+
                "document.addEventListener('input',e=>navigator.sendBeacon('/typed?q='+encodeURIComponent(e.target.value)));"+
                (path.StartsWith("/wp-") ? "document.addEventListener('input',e=>navigator.sendBeacon('/entry?q='+encodeURIComponent(e.target.value)),true);" : "")+"</script>";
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
        if(!SpinWait.SpinUntil(()=>Title(path),45000)) throw new Exception("Chrome fixture unavailable");
        var h=chrome.MainWindowHandle;
        Desktop.Focus(h);
        Thread.Sleep(650);
        if(mode=="reverse"){Discovery.Compare(h,true);return;}
        if(mode=="events"){
            EventProbe.Compare(h,id=>hits.Count(e=>e.Path=="/marker" && e.Value==id.ToString()));
            return;
        }
        if(mode=="journal") Discovery.Compare(h);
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
        if(mode.StartsWith("wp-",StringComparison.Ordinal)){
            const string term="alpine lakes";
            int validations=0;
            bool caught=false;
            Desktop.WikiProbe.Origin=root;
            Desktop.WikiProbe.AfterValidation=()=>{
                if(++validations==2 && mode=="wp-cancel") timeout.Cancel();
            };
            try { result=Desktop.WikiProbe.SearchWiki(h,term,ct); }
            catch(OperationCanceledException) when(mode=="wp-cancel"){caught=true;}
            finally { Desktop.WikiProbe.AfterValidation=null; }
            Thread.Sleep(400);
            var after=Desktop.ScopeState(h);
            int writes=hits.Count(e=>e.Path=="/entry");
            int submits=hits.Count(e=>e.Path=="/submit");
            int answers=hits.Count(e=>e.Path=="/answer");
            bool same=after.Tab==before.Tab && Tabs(h)==1;
            bool success=result.StartsWith("Found ");
            bool exact=hits.Where(e=>e.Path is "/entry" or "/submit" or "/answer" or "/wrong").All(e=>e.Value==term)
                && hits.Count(e=>e.Path=="/typed")==writes
                && hits.Where(e=>e.Path=="/typed").All(e=>e.Value==(mode=="wp-retry"?"overwritten":term));
            ok=exact && (mode switch {
                "wp-ok" => success && same && writes==1 && submits==1 && answers==1 && after.Url==root+"/answer?q=alpine+lakes",
                "wp-redirect" => !success && same && writes==1 && submits==1 && answers==0 && Title("/wrong") && hits.Count(e=>e.Path=="/wrong")==1,
                "wp-tab" => !success && Tabs(h)==2 && after.Tab!=before.Tab && writes==1 && submits==1 && answers==1,
                "wp-two" => !success && same && after==before && writes==0 && submits==0 && answers==0,
                "wp-cancel" => caught && validations==2 && same && after==before && writes==1 && submits==0 && answers==0,
                "wp-reload" => !success && same && after==before && hits.Count(e=>e.Path==path)==1 && writes==1 && submits==0 && answers==0,
                _ => !success && same && after==before && writes==1 && submits==0 && answers==0
            });
            result+=$" validations={validations} caught={caught} same={same} selected={after.Url}";
        } else if(mode=="newtab"){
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
            int guards=0;
            long[] stages=new long[5];
            int cancellationGuard=0;
            long cancellationAt=-1;
            long caughtAt=-1;
            void Guard(){
                guards++;
                if(guards<=stages.Length)stages[guards-1]=timer.ElapsedMilliseconds;
                if((mode=="latecancel" && guards==3) || (mode=="cancelled-followup" && guards==4)){
                    cancellationGuard=guards;
                    cancellationAt=timer.ElapsedMilliseconds;
                    timeout.Cancel();
                }
            }
            try {
                result=Desktop.InPage(h,query,ct,guard:Guard);
                if(mode=="repeat"){
                    if(!SpinWait.SpinUntil(()=>Title("/answer"),2500))throw new Exception("First search missing");
                    Desktop.Navigate(h,"back",ct);
                    if(!SpinWait.SpinUntil(()=>Title(path),3000))throw new Exception("Failed to restore source");
                    result+=" | "+Desktop.InPage(h,query,ct);
                }
            }
            catch(OperationCanceledException) when(mode is "cancel" or "latecancel" or "cancelled-followup"){cancelled=true;caughtAt=timer.ElapsedMilliseconds;}
            catch(InvalidOperationException e) when(mode is "missing" or "focus-change" or "suggestion"){result=e.Message;}
            Console.WriteLine($"STAGES {mode} firstCallGuardOffsetsMs=[{string.Join(",", stages.Take(Math.Min(guards,5)))}] methodMs={timer.ElapsedMilliseconds} cancellationToCatchMs={(cancellationAt>=0 && caughtAt>=0 ? caughtAt-cancellationAt : -1)}");
            if(mode is "latecancel" or "cancelled-followup" or "focus-change" or "suggestion" or "ambiguous"){
                Thread.Sleep(300);
                ok=Desktop.ScopeState(h)==before && Tabs(h)==1 &&
                    !hits.Any(e=>e.Path is "/submit" or "/answer") &&
                    (mode switch {
                        "latecancel" => cancelled && cancellationGuard==3 && !hits.Any(e=>e.Path=="/typed"),
                        "cancelled-followup" => cancelled && cancellationGuard==4 && hits.Count(e=>e.Path=="/typed")==1,
                        "ambiguous" => !hits.Any(e=>e.Path=="/typed") && result.Contains("multiple"),
                        _ => hits.Any(e=>e.Path=="/typed") && result.Contains("couldn’t verify")
                    });
                result+=$" guards={guards} cancellationGuard={cancellationGuard}";
            } else if(mode is "redirect" or "other-tab" or "no-effect" or "dynamic" or "stationary"){
                Thread.Sleep(350);
                var observed=Desktop.ScopeState(h);
                bool same=observed.Tab==before.Tab && Tabs(h)==1;
                bool reported=result.StartsWith("Opened search results");
                bool one=hits.Count(e=>e.Path=="/submit" && e.Value==query)==1;
                ok=one && (mode switch {
                    "redirect" => same && !reported && Title("/wrong") && hits.Count(e=>e.Path=="/wrong")==1,
                    "other-tab" => !reported && Tabs(h)==2 && hits.Count(e=>e.Path=="/answer")==1,
                    "stationary" => reported && same && observed.Url==before.Url && hits.Count(e=>e.Path=="/fresh")==1 &&
                        AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Fresh results for alpine lakes C++"))!=null,
                    "no-effect" => !reported && same && observed.Url==before.Url && !hits.Any(e=>e.Path=="/answer"),
                    _ => reported && same && observed.Url==root+"/answer?q=alpine+lakes+C%2B%2B" &&
                         AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Results"))!=null
                });
                result+=$" selected={observed.Url} same={same} tabCount={Tabs(h)}";
            } else if(mode is "missing" or "cancel"){
                Thread.Sleep(300);
                ok=Desktop.ScopeState(h)==before && Tabs(h)==1 && Bar()==original && (mode!="cancel" || cancelled) &&
                    !hits.Any(e=>e.Path is "/typed" or "/submit" or "/answer");
            } else {
                bool reached=SpinWait.SpinUntil(()=>Title("/answer"),2500);
                var after=Desktop.ScopeState(h);
                int expected=mode=="repeat"?2:1;
                ok=result.StartsWith("Opened search results") && reached && after.Tab==before.Tab && Tabs(h)==1 &&
                    after.Url==root+"/answer?q="+(mode=="legitimate" ? Uri.EscapeDataString(query) : "alpine+lakes+C%2B%2B") &&
                    (mode!="legitimate" || hits.Count(e=>e.Path=="/continue" && e.Value==query)==1) &&
                    hits.Count(e=>e.Path=="/submit")==expected && hits.Count(e=>e.Path=="/answer")==expected &&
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
        bool experimentFailure=false;
        foreach(var mode in new[]{"wiki","replace","journal","missing","cancel","below","duplicate","newtab","redirect","other-tab","no-effect","dynamic","ambiguous","suggestion","focus-change","latecancel","cancelled-followup","delayed","repeat","legitimate","stationary","wp-ok","wp-two","wp-redirect","wp-tab","wp-cancel","wp-retry","wp-stale","wp-reload","reverse","events"}){
            var profile=Path.Combine(@"C:\Users",user,"AppData","Local",Guid.NewGuid().ToString("N"));
            var start=new ProcessStartInfo(args[0]){UseShellExecute=false,UserName=user,Domain=Environment.MachineName,PasswordInClearText=password,LoadUserProfile=true,WorkingDirectory=Path.GetDirectoryName(args[0])!};
            foreach(var arg in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check","--disable-background-networking","--force-renderer-accessibility","--disable-features=Translate","--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1","--window-size=850,620",root+"/"+mode})start.ArgumentList.Add(arg);
            using var chrome=Process.Start(start)!;
            try {Run(chrome,root,mode);if(serving.IsFaulted)throw serving.Exception!;}
            catch(Exception e){
                if(mode is "events" or "reverse"){
                    experimentFailure=true;
                    Console.WriteLine($"EXPERIMENT ERROR {mode} {e}");
                }else Check(mode,false,e.ToString());
            }
            finally {
                if(!chrome.HasExited)chrome.Kill(true);
                chrome.WaitForExit(5000);
                try{Directory.Delete(profile,true);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        Console.WriteLine($"ORIGINAL passed={passed} failed={failed}");
        ExtendedQueries();
        Console.WriteLine($"SUMMARY passed={passed} failed={failed}");
        return failed==0 && !experimentFailure?0:1;
    }
}
