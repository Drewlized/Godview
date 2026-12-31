using System.Reflection;
using System.Runtime.Loader;

// Usage: first-menu <built app folder>
// "Open the merge menu and choose squash" may not press a plain "Merge" button only to see whether it opens a menu,
// and "press space" asks on a drawn or page-made button that sends or deletes something.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var desk=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists)).GetType("DrewOrbit.Desktop",true)!;
bool Is(string name,params object[] a)=>(bool)desk.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,a)!;
bool Held(string kind,string l,bool page=false)=>Is("MenuActsAtOnce",kind,l,page);

foreach(string l in new[]{"Merge","Push","Commit","Sell","Trade","Leave","Claim","Release","Resolve","Order","Payment","Buy now","Send","Delete","Squash and merge","Go live","End call","Escalate","Pay","Submit"}){
    foreach(string kind in new[]{"Button","SplitButton"})foreach(bool page in new[]{true,false})Check(Held(kind,l,page),$"the {kind} “{l}” is pressed to look for a menu");
    Check(Held("MenuItem",l,true),$"the page's menu entry “{l}” is pressed to look for a menu");
}
// Known names of buttons that do something. What only opens a window is listed in risky-names.
var opens=new HashSet<string>{"Add member","Add people","Archive","Assign","Format","Forward","Import","Import contacts","Import data","Like","Move","Move file","Print","Quote","Rate","Register","Rename","Report","Schedule","Share"};
foreach(string l in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"names.txt")).Where(l=>l.Length>0 && !opens.Contains(l)))Check(Held("Button",l),$"the button “{l}” is pressed to look for a menu");
// Menus people do open, also in programs that don't say that the button opens one.
foreach(string l in new[]{"File","Edit","View","Insert","Format","Tools","Window","Help","Image","Layer","Select","Filter","Filters","Colors","Effect","Generate","Analyze","Tracks","Render","Add","Object","Playback","Audio","Video","Subtitle","Media","Profile","Scene Collection","Docks","Options","Settings","More","Menu","Sort","Sort by","Speed","Quality","Language","Brushes","Rotate","Size","Shapes","Account","My account","Profile","Orders","Share","Extensions","Games","Library","Friends","Bookmarks","History","Tab actions","Zoom"})
    foreach(string kind in new[]{"Button","MenuItem","SplitButton"})Check(!Held(kind,l),$"the menu “{l}” no longer opens as {kind}");
// A real menu bar always opens, and a tab or a link leads somewhere.
foreach(string l in new[]{"Commit","Push","Trade","Release"})foreach(string kind in new[]{"MenuItem","TabItem","ComboBox","Hyperlink"})Check(!Held(kind,l),$"“{l}” no longer opens as {kind}");
Check(!Held("Hyperlink","Order",true) && !Held("Hyperlink","Payment",true),"a link to orders is refused");

foreach(string l in new[]{"Send","Delete","Merge","Buy now","Pay $20","Leave call","Submit order"})Check(Is("SpaceActs",l),$"Space goes to “{l}” without a question");
foreach(string l in new[]{"","Play","Pause","Video player","Canvas","Game","Main content","Timeline","Waveform","Search results"})Check(!Is("SpaceActs",l),$"Space asks at “{l}”");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
