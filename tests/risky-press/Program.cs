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

string Same(string now,Rectangle box,bool usable=true,bool window=true)=>Call("SamePress","Tweet",now,new Rectangle(100,100,80,30),box,usable,window).ToString()!;
var here=new Rectangle(100,100,80,30);
Check(Same("Tweet",here)=="Same","the same button");
Check(Same("Tweet",new(101,100,80,30))=="Moved" && Same("Tweet",new(300,100,80,30))=="Moved","moved, even a little, is a new question");
Check(Same("Delete",here)=="Changed" && Same("Tweet",here,usable:false)=="Changed" && Same("Tweet",here,window:false)=="Changed" && Same("Tweet",Rectangle.Empty)=="Changed","anything else is no press");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
