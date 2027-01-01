using DrewOrbit;
using System.Runtime.InteropServices;

int passed=0;
void Check(bool ok,string label){
    if(!ok)throw new Exception(label);
    Console.WriteLine($"PASS {label}");
    passed++;
}

static string Stop(string message)=>message;
int reads=0,checks=0,presses=0;
var guard=new PageReadGuard(true,default);
string result=guard.RunOnce(()=>{
    string link=guard.Read(()=>++reads==1?throw new COMException():"video",()=>checks++);
    guard.Activating();
    presses++;
    return link;
},Stop);
Check(result=="video" && reads==2 && checks==1 && presses==1,"one transient link read, one activation");

reads=checks=presses=0;
guard=new(true,default);
result=guard.RunOnce(()=>{
    guard.Read<int>(()=>{reads++;throw new COMException();},()=>checks++);
    presses++;
    return "unexpected";
},Stop);
Check(reads==2 && checks==1 && presses==0 && result.Contains("before opening"),"persistent link failure stops before activation");

reads=checks=presses=0;
guard=new(true,default);
result=guard.RunOnce(()=>{
    guard.Activating();
    presses++;
    return guard.Read(()=>++reads==1?throw new COMException():"verified",()=>checks++);
},Stop);
Check(result=="verified" && reads==2 && checks==1 && presses==1,"destination retry never repeats activation");

reads=checks=presses=0;
guard=new(true,default);
result=guard.RunOnce(()=>{
    guard.Read(()=>++reads==1?throw new COMException():true,()=>checks++);
    guard.Activating();
    presses++;
    return guard.Read<string>(()=>{reads++;throw new COMException();},()=>checks++);
},Stop);
Check(reads==3 && checks==1 && presses==1 && result.Contains("destination"),"shared retry budget across selection and verification");

presses=0;
guard=new(true,default);
result=guard.RunOnce<string>(()=>{guard.Activating();presses++;throw new COMException();},Stop);
Check(presses==1 && result.Contains("destination"),"ambiguous invocation failure never retries");

reads=0;
guard=new(true,default);
try{
    guard.Read<int>(()=>{reads++;throw new COMException();},()=>throw new InvalidOperationException("changed"));
    throw new Exception("ignored page change");
}catch(InvalidOperationException ex) when(ex.Message=="changed"){
    Check(reads==1,"page change prevents retry");
}

using var cancel=new CancellationTokenSource();
guard=new(true,cancel.Token);
reads=0;
try{
    guard.RunOnce(()=>guard.Read<string>(()=>{reads++;cancel.Cancel();throw new COMException();},()=>{}),Stop);
    throw new Exception("ignored cancellation");
}catch(OperationCanceledException){Check(reads==1,"cancellation prevents retry");}

reads=0;
guard=new(false,default);
try{
    guard.RunOnce(()=>guard.Read<string>(()=>{reads++;throw new COMException();},()=>{}),Stop);
    throw new Exception("unrelated request swallowed");
}catch(COMException){Check(reads==1,"unrelated requests unchanged");}
Console.WriteLine($"{passed} checks passed.");
