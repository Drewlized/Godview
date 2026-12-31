using System.Drawing;
using System.Reflection;
using System.Runtime.Loader;

// Usage: risky-press <built app folder>
// When may GODVIEW offer "Press “Tweet”?", and when does the yes still count?
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var desk=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists)).GetType("DrewOrbit.Desktop",true)!;
object Call(string name,params object[] a)=>desk.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,a)!;
bool May(string name,string goal,bool pointed=false,string kind="Button")=>(bool)Call("MayAsk",kind,name,goal,pointed);

foreach(string n in new[]{"Tweet","Send","Delete","Delete all","Buy now","Pay $25.00","Place order","Sell 10 shares","Publish","Go live","Commit","Squash and merge","Issue refund","Void invoice","Post","Submit","Uninstall","Tweet (Ctrl+Enter)","Send (3)"}){
    Check(May(n,"click this",true),"pointed at “"+n+"”");
    Check(May(n,"click "+n),"“click "+n+"”");
    Check(!May(n,"what does this do"),"“"+n+"” wasn't named");
    Check(!May(n,"open my settings"),"another request, “"+n+"”");
    Check(!May(n,"don't click "+n) && !May(n,"never press "+n),"not “"+n+"”");
}
Check(May("Tweet","write hello and then click tweet"),"a named button at the end of a longer request");
Check(!May("Delete","find the oldest mail and open it"),"the AI model's own idea is never offered");
// Passwords, codes and payment details stay with the person, pointed at or not.
foreach(string n in new[]{"Save password","Change password","Reset password","Show passwords","Delete password","Sign in","Log in","Login","Send code","Send verification code","Verify code","Confirm PIN","Enter security code","Submit passcode","Add card","Add credit card","Save card","Remove card","Update payment method","Change billing details","Delete payment method","Add bank account","Use a different card","Link PayPal","Edit card number","Submit payment details","Delete API key","Revoke token","Export private key","Create access token","Use passkey"})
    Check(!May(n,"click this",true) && !May(n,"click "+n),"“"+n+"” is offered");
// Quick ones never get this question.
foreach(string n in new[]{"Settings","Next","Refresh","Release notes","Trade history","Print","Archive","Search"})Check(!May(n,"click "+n) && !May(n,"click this",true),"“"+n+"” is asked about");
foreach(string n in new[]{"Sеnd","Dеlete"})Check(!May(n,"click this",true),"letters of two scripts");
Check(!May("Delete","click this",true,"Document") && !May("Send","click this",true,"Edit") && !May("","click this",true) && !May(new string('a',71)+" delete","click this",true),"no other kinds, no empty or endless names");

string Same(string now,Rectangle box,bool usable=true,bool window=true,bool row=true,bool several=false)=>Call("SamePress","Tweet",now,new Rectangle(100,100,80,30),box,usable,window,row,several).ToString()!;
var here=new Rectangle(100,100,80,30);
Check(Same("Tweet",here)=="Same","the same button");
Check(Same("Tweet",new(101,100,80,30))=="Moved" && Same("Tweet",new(300,100,80,30))=="Moved","it moved, and is surely the same");
Check(Same("Tweet",new(101,100,80,30),several:true)=="Changed" && Same("Tweet",new(300,100,90,30))=="Changed" && Same("Tweet",new(300,100,80,30),row:false)=="Changed","it moved, and may be another one");
Check(Same("Tweet",here,several:true)=="Same" && Same("Tweet",here,row:false)=="Changed","the same place, but the row shows something else");
Check(Same("Delete",here)=="Changed" && Same("Tweet",here,usable:false)=="Changed" && Same("Tweet",here,window:false)=="Changed" && Same("Tweet",Rectangle.Empty)=="Changed","anything else is no press");
// One question. Its answer is a yes, a no, or it is left alone. Nothing asks again.
var control=desk.Assembly.GetType("DrewOrbit.WindowsControl",true)!;
string Reply(string said,long after=2000,bool sound=false)=>control.GetMethod("ReadOnce",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,[said,after,sound])!.ToString()!;
foreach(string w in new[]{"Okay.","OK","sure","Yeah.","yep","do it","Do that.","go ahead","okay do it","all right"}){
    Check(Reply(w)=="Yes",w+" right after the question");Check(Reply(w,7900)=="Yes" && Reply(w,8100)=="Unclear",w+" later is left alone");Check(Reply(w,2000,true)=="Unclear" && Reply(w,-1)=="Unclear",w+" over another sound, or before the question");
}
foreach(string w in new[]{"Yes.","yes please","yes do it","yes go ahead","confirm"})Check(Reply(w)=="Yes" && Reply(w,40000)=="Yes",w+" is clear for as long as the question is open");
foreach(string w in new[]{"No.","nope","no thanks","not now","leave it","skip it"})Check(Reply(w)=="No" && Reply(w,40000,true)=="No",w+" always counts");
foreach(string w in new[]{"hmm","um","maybe","I guess","I guess so","not sure","I'm not sure","I don't know","wait","hold on","right","fine","cool","what?","yes and no"})Check(Reply(w)=="Unclear",w+" is no yes");
foreach(string w in new[]{"open Chrome","okay but open Chrome first","what time is it","yeah no","sure thing buddy","click settings"})Check(Reply(w)=="Other",w+" is a request of its own, or talk");
// More of what no question is enough for.
foreach(string n in new[]{"Send OTP","Resend OTP","Disable 2-step verification","Remove authenticator","Show secret","Rotate secret","Show recovery phrase","Unlock vault","Log on","Continue with Google","New card","Make default payment","Change account number","Edit direct deposit","Export wallet","Delete key","Regenerate key",
    "Turn off protection","Turn off real-time protection","Disable antivirus","Turn off firewall","Turn off BitLocker","Factory reset","Reset this PC","Erase disk","Format drive D:","Erase all content and settings","Wipe device"})
    Check(!May(n,"click this",true) && !May(n,"click "+n),"“"+n+"” is offered");
foreach(string n in new[]{"Buy now","Pay with saved card","Delete file","Delete device","Stop","Erase all ink on slide","Send feedback","Dial 911","Emergency SOS","Trust this device"})Check(May(n,"click this",true),"“"+n+"” isn't asked about");
foreach(string n in new[]{"Format cells","Default view","Eraser","New message"})Check(!May(n,"click this",true) && !(bool)Call("KeepsRefusal",n),"“"+n+"” is an ordinary one");
foreach(string w in new[]{"oh yes","um, yeah","yeah yeah","absolutely","definitely","of course","correct"})Check(Reply(w)=="Yes" && Reply(w,9000)=="Unclear" && Reply(w,2000,true)=="Unclear",w+" is a short yes");
foreach(string w in new[]{"absolutely not","definitely not","of course not","please don't"})Check(Reply(w)=="No" && Reply(w,40000,true)=="No",w+" is a no");
foreach(string w in new[]{"yes but not now","yes to all","yes he did","yes I know","oh yes it was great","of course he said that"})Check(Reply(w)=="Other",w+" isn't an answer");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
