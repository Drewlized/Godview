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
    "order 12345678","4111 1111 1111 1111","4111-1111-1111-1111","555 010 1234","000-12-3456",
    "password sunshine","search for password sunshine","google my bank account 48213","social security John Miller 1234","my medical record number 48213","google cvv 123"})
    Check(Is("Details",text),"a real detail: "+text);
foreach(var text in new[]{"best password managers","how to reset my password","my password is not working","bank holidays","secret santa ideas","token economics","2024 and 2025 results",
    "10 downing street","pin a tab","password manager","password reset","bank holidays 2027","best bank accounts of 2026","google password security tips","flight 1234","what is 15% of 80","iphone 17 pro 256","world war 2 1939 1945"})
    Check(!Is("Details",text),"not a detail: "+text);

foreach(var text in new[]{"password hunter2","my address is on the card","sk-abcdefghijkl0123","ghp_abcdefghijklmnop1234","Tr0ub4dor&3xyz","482913","4829 1034","4111 1111 1111 1111","sam@example.com","-----BEGIN PRIVATE KEY-----\nabc"})
    Check(Is("KeepOffClipboardHistory",text),"marked for Windows: "+text);
foreach(var text in new[]{"meet me at noon","https://example.com/watch?v=abc123def456","C:\\Users\\a\\Pictures\\photo2024.png","buy milk, eggs and bread","2024","The herons nested here in 2019.","supercalifragilistic"})
    Check(!Is("KeepOffClipboardHistory",text),"left alone: "+text);
foreach(var text in new[]{"lupus symptoms","hiv clinic near me","signs of depression","divorce lawyer","file for bankruptcy","payday loans","is my husband cheating on me","pregnancy test","immigration status","bank near me","medical records"})
    Check(Is("Private",text),"private subject: "+text);
foreach(var text in new[]{"red shoes","weather tomorrow","c++ std vector","justin bieber","funny cat videos","cheap flights to rome","how tall is everest","herons","drug store opening hours","pancake recipe"})
    Check(!Is("Private",text),"ordinary subject: "+text);

foreach(var said in new[]{"search for lupus symptoms","google lupus symptoms","look up lupus symptoms","look lupus symptoms up","Hey Orbit, can you search for lupus symptoms?",
    "open chrome and search for lupus symptoms","I want you to google lupus symptoms","could you do a google search for lupus symptoms","find lupus symptoms on Google","I have been tired, look up lupus symptoms"})
    Check(Is("AskedToSearch",said) && !Is("AskFirst",said,"lupus symptoms"),"runs straight away: "+said);
foreach(var said in new[]{"I think I might have lupus symptoms","tell me about lupus symptoms","find a site about lupus symptoms","don't search for lupus symptoms","please do not google lupus symptoms",
    "show me something on lupus symptoms","I was searching my desk and felt lupus symptoms"})
    Check(Is("AskFirst",said,"lupus symptoms"),"asks first: "+said);
Check(Is("AskFirst","google this","divorce lawyer near me"),"private words the person never said are asked about");
Check(!Is("AskFirst","find a good pancake recipe","pancake recipe"),"an ordinary search the model chose is not held up");
foreach(bool video in new[]{false,true}){
    var question=(string)Call("PrivateText","Question","lupus symptoms",video)!;
    var again=question.Split('“','”')[3];
    Check(question.Contains("haven’t searched") && !Is("AskFirst",again,"lupus symptoms"),"the suggested words run straight away: "+again);
}

string? Goal(string cmd)=>(((string text,bool photos)?)Call("Desktop","WebGoal",cmd,""))?.text;
Check(Goal("google best password managers")=="best password managers" && Goal("google bank holidays")=="bank holidays","a search they asked for uses the open browser");
Check(Goal("google password hunter2")==null && Goal("google sam@example.com")==null && Goal("google my password")==null,"details never use the open browser");
bool Tab(string q)=>Call("Desktop","TabWork",q) is {} t && t.GetType().GetProperty("Query",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.GetValue(t)!=null;
Check(Tab("go to the wikipedia tab and search for lupus symptoms"),"an asked search in a tab runs");
Check(!Tab("go to the wikipedia tab and type lupus symptoms") && !Tab("go to the wikipedia tab and search for password hunter2") && Tab("go to the wikipedia tab and find herons"),"other tab text keeps the stricter rule");
Console.WriteLine($"PASS {passed} private text checks");
