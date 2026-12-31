using System.Reflection;

// Usage: PrivateText <published app folder>
// Reads the compiled application's rules. Nothing is searched or opened.
int passed=0;
var app=Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0],"DrewOrbit.dll")));
object? Call(string type,string name,params object?[] a)=>
    app.GetType("DrewOrbit."+type,true)!.GetMethods(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).First(m=>m.Name==name).Invoke(null,a);
bool Is(string name,params object?[] a)=>(bool)Call("PrivateText",name,a)!;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;}

foreach(var text in new[]{"sam@example.com","sam at gmail dot com","password: hunter","my password is marmalade","password hunter2","the pin is 4821","my pin code 4821",
    "order 12345678","4111 1111 1111 1111","4111-1111-1111-1111","555 010 1234","000-12-3456"})
    Check(Is("Details",text),"a real detail: "+text);
foreach(var text in new[]{"best password managers","how to reset my password","my password is not working","bank holidays","secret santa ideas","token economics","2024 and 2025 results",
    "10 downing street","pin a tab","what is 15% of 80","iphone 17 pro 256","world war 2 1939 1945"})
    Check(!Is("Details",text),"not a detail: "+text);

foreach(var text in new[]{"password hunter2","my address is on the card","sk-abcdefghijkl0123","ghp_abcdefghijklmnop1234","Tr0ub4dor&3xyz","482913","4829 1034","4111 1111 1111 1111","sam@example.com","-----BEGIN PRIVATE KEY-----\nabc"})
    Check(Is("KeepOffClipboardHistory",text),"marked for Windows: "+text);
foreach(var text in new[]{"meet me at noon","https://example.com/watch?v=abc123def456","C:\\Users\\a\\Pictures\\photo2024.png","buy milk, eggs and bread","2024","The herons nested here in 2019.","supercalifragilistic"})
    Check(!Is("KeepOffClipboardHistory",text),"left alone: "+text);
Console.WriteLine($"PASS {passed} private text checks");
