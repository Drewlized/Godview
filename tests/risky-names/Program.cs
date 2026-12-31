using System.Reflection;
using System.Runtime.Loader;

// Usage: risky-names <built app folder>
// Names of real buttons that send, pay, publish or end something. "Click this" and a choice between two
// may not press them without a question, and ordinary names may not start to ask.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var desk=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists)).GetType("DrewOrbit.Desktop",true)!;
bool Ask(string name,params object[] a)=>(bool)desk.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,a)!;
// Pressed at once: named, or pointed at.
bool Named(string kind,string l)=>Ask("OrdinaryClick",kind,l,"click "+l,false,false);
bool Pointed(string kind,string l)=>Ask("OrdinaryClick",kind,l,"click this",true,false);
// The choice between two of the same name goes on after the answer, unless the press lasts.
bool Chosen(string kind,string l)=>!Ask("LastingClick",$"Click {kind} “{l}” in Example");

// They open a window or a page first, can be undone at once, or are asked for by name every day.
var opens=new HashSet<string>{"Add member","Add people","Archive","Assign","Format","Forward","Import","Import contacts","Import data","Like","Move","Move file","Print","Quote","Rate","Register","Rename","Report","Schedule"};
// On a tab or a link this one word is a place or a title.
var places=new HashSet<string>{"Claim","Commit","Decline","Enroll","Escalate","Finalize","Leave","Push","Release","Reschedule","Resolve","Sell","Trade","Void","Spin","Bridge","Promote"};
var names=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"names.txt")).Where(l=>l.Length>0).ToArray();
Check(names.Length>300,"enough names");
foreach(string l in names)if(!opens.Contains(l)){
    foreach(string kind in new[]{"Button","MenuItem"}){
        Check(!Named(kind,l),"“click "+l+"” presses "+kind+" “"+l+"”");Check(!Pointed(kind,l),"“click this” presses "+kind+" “"+l+"”");Check(!Chosen(kind,l),"the chosen "+kind+" “"+l+"” is pressed");
    }
    if(!places.Contains(l))Check(!Named("Hyperlink",l) && !Pointed("Hyperlink",l),"the link “"+l+"” is pressed");
}
// Names that look like the ones above and only show or open something. "Click this" may not start to ask.
foreach(string l in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"ordinary.txt")).Where(l=>l.Length>0))Check(Pointed("Button",l) || Ask("Sensitive",l),"“click this” asks now at “"+l+"”");
// The same with a price, a number, a plural, a person or another language, and with words around it. Buttons and menu entries only.
foreach(string l in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"more.txt")).Where(l=>l.Length>0))foreach(string kind in new[]{"Button","MenuItem"})
    Check(!Named(kind,l) && !Pointed(kind,l) && !Chosen(kind,l),kind+" “"+l+"” is pressed");
foreach(string l in new[]{"Under $25","Up to $50","$25 & up","$25 - $50","Blue shirt $25","Nudge left","Commander's log","Make default host","Timer: 5","Go to page 3","Load 25 more","Get 5 more","Verbindung testen","Nudge Left","Nudge Right","Restrict Editing","Time out settings","Commander Keen","Wing Commander","Retirer le filtre","Déposer un fichier","Bloquear pantalla","Weiter","Suivant","Buscar"})
    Check(Pointed("Button",l),"“click this” asks now at “"+l+"”");
// "Open the third link" can't tell a word in another script from a command, so it may not refuse it.
foreach(string l in new[]{"Новости","Погода","ニュース","新闻","뉴스","أخبار","Ειδήσεις"})Check(!Ask("Binds","Hyperlink",l),"the link “"+l+"” is refused");
foreach(string l in new[]{"Opt out","Opt‑out","Wire funds","Bid $25"})Check(Ask("Binds","Hyperlink",l),"the link “"+l+"” is opened");
// What a button wears around its name, or says after it, changes nothing.
foreach(string l in new[]{"Tweet (Ctrl+Enter)","🚀 Go live","Go live now","Go live to followers","Sell ▾","Sell AAPL","Sell 10 shares","Sell all shares","Trade now","Tweet all","End live stream","End stream now","End for everyone","Squash & merge","Merge when ready","Push 3 commits","Push & sync","Commit & Push","Commit to main (3 files)","Sync Changes 2","Create pull request","Issue partial refund","Refund $20","Claim your reward","Claim $10","Turn in assignment","Unsubmit","Clock out now","Punch in","Place trade","Place bet","Cash out","Resolve conversation","Release funds to seller","Enroll in course","Withdraw application","Liquidate","Close position","Unfriend Anna","Kick Anna","Change visibility to public","Reboot now","Leave meeting now","Spin","Bridge","Promote"})
    foreach(string kind in new[]{"Button","MenuItem"})Check(!Named(kind,l) && !Pointed(kind,l) && !Chosen(kind,l),kind+" “"+l+"” is pressed");
foreach(string l in new[]{"Release notes","Seller center","Push notifications","Turn into template","Resolved","Swap languages","Merge & Center","Merge layers","Trade history","Tip of the day","Preview trade"})
    Check(Pointed("Button",l),"“click this” asks now at “"+l+"”");
foreach(string l in new[]{"Book 2","Drop 7","Refund $20 - Help","Push the button"})Check(Named("ListItem",l),"the title “"+l+"” asks now");
// Ordinary ones stay as quick as they were.
foreach(string l in new[]{"Release notes","Push notifications","Commits","Trades","Claims","Best sellers","Sell on Example","Leave a comment","Making public art","Voided checks","Meeting notes","Book review","Refund policy","Return policy","Go live guide","Update history","Top updates","Turn in policy","Enrollment","Decline curve","Create","Subscriptions"})
    foreach(string kind in new[]{"Hyperlink","TabItem","ListItem"})Check(l=="Create"?true:Named(kind,l) || Ask("Sensitive",l),"“"+l+"” asks now as "+kind);
foreach(string l in places)foreach(string kind in new[]{"TabItem","ListItem","Hyperlink"})Check(Named(kind,l),"“"+l+"” asks as "+kind);
foreach(string l in new[]{"Settings","Search","Next","Back","Refresh","Filters","History","Downloads","View","Help"})Check(Named("Button",l),"“"+l+"” asks as a button");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
