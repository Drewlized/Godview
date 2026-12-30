using System.Diagnostics;
using DrewOrbit;

// A stand-in app starts a stand-in engine, then is ended the way Task Manager ends it.
if(args is ["engine"]){Thread.Sleep(60000);return 0;}
Process Self(params string[] a)=>Process.Start(new ProcessStartInfo(Environment.ProcessPath!,a){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})!;
if(args is ["app",var mode]){
    using var engine=Self("engine");
    bool bound=mode=="bound" && EngineJob.Bind(engine);
    Console.WriteLine(engine.Id+" "+bound);Console.Out.Flush();
    Thread.Sleep(60000);return 0;
}
int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
foreach(string kind in new[]{"unbound","bound"}){
    using var app=Self("app",kind);
    var line=(await app.StandardOutput.ReadLineAsync())!.Split(' ');
    using var engine=Process.GetProcessById(int.Parse(line[0]));
    if(kind=="bound")Check(line[1]=="True","the engine joins the job");
    app.Kill();app.WaitForExit();
    bool ended=engine.WaitForExit(3000);
    Check(ended==(kind=="bound"),kind=="bound"?"the engine ends with a killed app":"without the job the engine is left behind");
    if(!ended){engine.Kill();engine.WaitForExit();}
}
return failed;
