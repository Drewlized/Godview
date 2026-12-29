#:property PublishAot=false
using System.Reflection;

// Exercise only the pure production entry points. Do not start Godview or inject input.
if (args.Length != 1) throw new ArgumentException("Pass the Release DrewOrbit.dll path.");
var desktop = Assembly.LoadFrom(Path.GetFullPath(args[0])).GetType("DrewOrbit.Desktop", true)!;
MethodInfo Method(string name) => desktop.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new MissingMethodException(name);
object? Property(object value, string name) => (value.GetType().GetProperty(name)
    ?? throw new MissingMemberException(name)).GetValue(value);
var relative = Method("RelativeTab").CreateDelegate<Func<string,int>>();
var ordinal = Method("TabPosition").CreateDelegate<Func<string,int>>();
var named = Method("TabGoal").CreateDelegate<Func<string,string?>>();
var work = Method("TabWork");
var follow = Method("ContinueOnTab");
int total = 0, failed = 0;
void Check(bool ok, string scenario) {
    total++;
    if (ok) return;
    failed++;
    Console.Error.WriteLine($"FAIL {scenario}");
}

const int previous = -2, other = -3, next = -4;
foreach (var (command, expected) in new[] {
    ("switch to the previous tab to the left", previous),
    ("could you go to the prior browser tab to the left?", previous),
    ("Godview, switch to the left Chrome tab to the left please.", previous),
    ("select the prev tab to the left", previous),
    ("next tab to the right", next),
    ("go to the following tab to the right", next),
    ("the right tab to the right", next),
    ("switch to the tab to the left", previous),
    ("flip to the tab to the right", next),
    ("switch over to the previous tab", previous),
    ("go to the next tab", next),
    ("switch tabs", other),
    ("swap the tabs", other),
    ("flip tabs", other),
    ("change tabs", other),
    ("the other tab", other),
    ("switch to the other tab to the left", other),
    ("switch to the other tab to the right", other),
    ("¿Puedes cambiar a la pestaña anterior, por favor?", previous),
    ("Por favor, ve a la siguiente pestaña", next),
    ("Cambia a la pestaña de la izquierda", previous),
    ("Ve a la pestaña a la derecha", next),
    ("selecciona la pestaña siguiente", next),
    ("la otra pestaña", other),
    ("¿Cómo cambio a la pestaña anterior?", 0),
    ("busca la siguiente pestaña", 0),
    ("¿Puedes ir a la pestaña siguiente?", next),
    ("escribe cambia a la pestaña anterior", 0),
    ("switch to the lefttab", 0),
    ("righttab", 0),
    ("should I switch to the previous tab?", 0),
    ("switch to the new tab", 0),
    ("reopen the last closed tab", 0),
    ("go back", 0),
    ("refresh the page", 0),
    ("switch to the third tab", 0),
    ("select the maps tab", 0),
}) {
    int actual = relative(command);
    Check(actual == expected, $"{command} expected {expected}, got {actual}");
}

// A plain no-match can fall through to model navigation in Popup. A recognized
// contradiction must stop the entire request, including any search or reload.
void Clarifies(Action parse, string command) {
    try { parse(); }
    catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException inner) {
        Check(inner.Message.Contains("Which tab"), command);
        return;
    }
    catch (InvalidOperationException e) {
        Check(e.Message.Contains("Which tab"), command);
        return;
    }
    Check(false, command + " did not ask for clarification");
}
foreach (string lead in new[] {
    "switch to the next tab to the left", "select the left tab to the right",
    "go to the prior tab to the right", "open the right tab to the left"
}) {
    Clarifies(() => relative(lead), lead);
    Clarifies(() => work.Invoke(null, [lead + " and search for Mars"]), lead + " + search");
    Clarifies(() => follow.Invoke(null, [lead + " then refresh"]), lead + " + refresh");
}

foreach (var (lead, expected) in new[] {
    ("switch to the previous tab to the left", previous),
    ("go to the next tab to the right", next),
    ("switch to the other tab to the left", other),
    ("select the third tab", 3)
}) {
    var search = work.Invoke(null, [lead + " and search for Mars"]);
    Check(search != null && Equals(Property(search, "Index"), expected)
        && Equals(Property(search, "Query"), "Mars") && Property(search, "Submit") is true, lead + " + search");
    var pair = follow.Invoke(null, [lead + " then refresh"]);
    Check(pair != null && Equals(Property(pair, "Toolbar"), "reload")
        && Equals(Property(Property(pair, "First")!, "Index"), expected), lead + " + refresh");
}
Check(named("switch to the maps tab") == "maps", "named control");
Check(ordinal("go back to the third tab") == 3, "third tab");
Check(ordinal("show me tab two") == 2, "tab two");
Check(ordinal("open the last tab") == -1, "last tab");
Check(ordinal("please open the 10th tab") == 10, "10th tab");
Check(ordinal("switch to the 11th tab") == 11, "11th tab");
Check(ordinal("switch to the 22nd tab") == 22, "22nd tab");
Check(ordinal("switch to the 23rd tab") == 23, "23rd tab");
Check(ordinal("switch to the 21st tab") == 21, "21st tab");
// TabWork looks up a literal title on a parser miss, so exercise that entry
// point and the direct routes. A phrase such as "2st" must not reach TabGoal.
foreach (string command in new[] {
    "open the 2st tab", "select the 11st tab", "open the 0th tab",
    "go to tab number 0", "go to tab 01", "switch to tab -2", "open the −3rd tab",
    "switch to tab -٢", "switch to tab: -2", "select tab #−3", "open tab –2", "go to tab number: +4",
    "select tab +3", "select tab 2.5", "switch to tab 100", "open tab 3rd",
    "switch to the left or right tab", "switch to the previous or next tab",
    "next tab no previous tab", "next tab, wait", "previous tab actually next tab",
    "go to the second tab from the right", "go to tab two or three", "open the first and last tabs",
    "switch to the next tab then previous tab"
}) {
    Clarifies(() => work.Invoke(null, [command]), command + " via TabWork");
    Clarifies(() => { if (relative(command) == 0) ordinal(command); }, command + " direct");
}
foreach (string command in new[] { "don't switch to the next tab", "do not open the third tab",
    "dont select tab two", "never switch to the next tab", "cancel the previous tab" }) {
    Clarifies(() => relative(command), command);
    Clarifies(() => ordinal(command), command);
}
foreach (string text in new[] { "type next tab no previous tab", "how do I switch to tab -2?",
    "search for tab 2.5", "open the left bank tab", "open tab 東京", "open the tab named next or previous",
    "explain how to select the first and last tabs" }) {
    Check(relative(text) == 0 && ordinal(text) == 0, text);
}
foreach (var phrase in new[] { "no cambies a la siguiente pestaña", "pestaña anterior o siguiente",
    "cambia a la pestaña siguiente, no, anterior", "pestaña anterior a la derecha" })
    Clarifies(() => relative(phrase), phrase);
// Exercise the real handlers. A no-match here would allow title or planner fallback.
foreach (string command in new[] {
    "open tab --2", "open tab -#2", "switch to tab −(3)", "select tab −\u200B2", "open tab -two",
    "open tab minus two", "switch to tab plus 2", "open tab ﹣2", "go to tab ＋２",
    "select tab ٢", "select tab 2 actually 3", "select tab two stop", "open the −second tab",
    "open ta\u200Bb -2", "select tab 2\u200D3", "go to tab 2 or tab 3", "open tab -two then refresh",
    "open tab −２", "select tab −\u2060two", "switch to tab -2 and search for Mars"
}) {
    Clarifies(() => relative(command), command + " relative");
    Clarifies(() => ordinal(command), command + " ordinal");
    Clarifies(() => work.Invoke(null,[command]), command + " before title");
}
foreach (var sign in "−+＋﹢﹣") Clarifies(() => ordinal($"select tab {sign}two"), $"word {sign}");
foreach (var dash in Enumerable.Range(0, 65536).Select(i=>(char)i)
    .Where(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.DashPunctuation))
    Clarifies(() => ordinal($"select tab {dash}#3"), $"dash U+{(int)dash:X4}");
foreach (string phrase in new[] { "no pases a la siguiente pestaña", "pestaña la derecha o izquierda",
    "no cambies a la siguiente pestan\u0303a", "no vayas a la pestaña anterior", "ve a la pestaña menos dos",
    "“next tab”", "please ‘previous tab’", "«ve a la siguiente pestaña»", "“cambia a la pestaña anterior”",
    "«select tab -2»", "select tab ‘-two’", "switch to tab two wait three" })
    Clarifies(() => relative(phrase), phrase);
Check(relative("pestan\u0303a anterior")==previous,"NFD Spanish");
foreach (string text in new[] {"dictate select tab −2", "search for tab -two", "type open tab -#3",
    "busca la pestaña menos dos", "how do I switch to tab −(3)?"})
    Check(relative(text)==0 && ordinal(text)==0,text);
var signedQuery=work.Invoke(null,["select tab two and search for tab -two"]);
Check(signedQuery!=null && Equals(Property(signedQuery,"Query"),"tab -two"),"literal signed query");

var literal = work.Invoke(null, ["switch to the next tab and search for left or right tab"]);
Check(literal != null && Equals(Property(literal, "Query"), "left or right tab"), "preserve search payload");
Check(ordinal("go to tab number 99") == 99, "numbered control");
// Pure snapshots let us replay layouts other than the hosted Chrome build.
// A pinned tab can be narrower, and two URLs can share the same title.
var stamp = desktop.Assembly.GetType("DrewOrbit.Desktop+TabStamp", true)!;
object Slot(string id, double x, double y = 0, double width = 80, bool hidden = false,
        bool enabled = true, bool active = false, string title = "same") =>
    Activator.CreateInstance(stamp, id, title, x, y, width, 32d, hidden, enabled, active)!;
Array Row(params object[] slots) {
    var row = Array.CreateInstance(stamp,slots.Length);
    for (int i=0;i<slots.Length;i++) row.SetValue(slots[i],i);
    return row;
}
bool Valid(Array row) => Method("HorizontalTabs").Invoke(null,[row,0d,320d,90d]) is true;
var a=Slot("1",0,width:32,active:true);
var b=Slot("2",32);
var c=Slot("3",130);
var initial=Row(a,b,c);
int SlotIndex(int index,int count,int active) => (int)Method("TabSlot").Invoke(null,[index,count,active])!;
var disabled=Row(a,Slot("2",32,enabled:false),c);
Check(Valid(disabled) && SlotIndex(2,disabled.Length,0)==1 &&
      Property(disabled.GetValue(1)!,"Enabled") is false,"ordinal retains disabled slot");
Check(SlotIndex(next,3,0)==1 && SlotIndex(previous,3,2)==1,"relative includes disabled slot");
Check(SlotIndex(3,3,0)==2 && SlotIndex(-1,3,0)==2,"pinned slot and last");
Check(SlotIndex(next,3,-1)==-1 && SlotIndex(other,3,0)==-1,"no anchor or ambiguous other");
Check(SlotIndex(previous,3,0)==2 && SlotIndex(next,3,2)==0,"relative wrap");
Check(SlotIndex(4,3,0)==-1 && SlotIndex(0,3,0)==-1,"invalid slot");

bool Stable(Array row) => Method("SameTabs").Invoke(null,[initial,row]) is true;
Check(Valid(initial) && Stable(Row(a,b,c)), "pinned and grouped spacing, duplicate titles with distinct IDs");
Check(!Valid(Row(a,Slot("2",1,width:32))), "nearly stacked tabs");
Check(!Valid(Row(a,Slot("2",12))), "next tab covers pinned center");
Check(Valid(Row(a,Slot("2",28))), "slight overlap at tab edges");
Check(!Valid(Row(a,Slot("1",40))), "repeated runtime ID");
Check(!Valid(Row(a,Slot("",40))), "absent identity");
Check(!Valid(Row(a,Slot("2",0,35))), "vertical strip");
Check(!Valid(Row(a,Slot("2",40,35))), "second row");
Check(!Valid(Row(a,Slot("2",40,hidden:true))), "hidden group");
Check(!Valid(Row(a,Slot("2",300))), "clipped overflow");
Check(!Valid(Row(a,Slot("2",40,width:0))), "collapsed tab");
Check(!Stable(Row(a,b)), "remove sibling after discovery");
Check(!Stable(Row(a,b,c,Slot("4",220))), "insert after last");
Check(!Stable(Row(a,Slot("3",32),Slot("2",130))), "same geometry reordered IDs");
Check(!Stable(Row(a,b,Slot("3",130,enabled:false))), "disabled during guard");
Check(!Stable(Row(a,b,Slot("3",130,title:"changed"))), "invalidated title");
Check(!Stable(Row(a,b,Slot("3",130,hidden:true))), "hidden during guard");
Check(!Stable(Row(a,Slot("2",32,active:true),c)), "selection changed");
Check(!Stable(Row(a,b,Slot("profile2.3",130))), "replacement with same name and geometry");
// Reject a decorated slot before Words can erase its meaning. Leave quoted
// search payloads alone. These checks never call a browser.
foreach(string q in new[]{"select tab 2−","open tab (2)","open tab [2]","open tab 2+",
    "select tab +²","select tab menos dos","open tab más 3","go to tab dos",
    "select tab 2\u0301","select tab 2\u034f","select tab 2\u20e3","go to ‘next’ tab",
    "go to tab ‘two’","switch to the “next” tab","go to tab plus dos","select tab ２",
    "ve a la pestaña -two","pestaña next","no cambies a la pestaña next",
    "ve a la pestaña ‘anterior’","pestaña anterior +","pestaña \u200Banterior",
    "go to tab 2 then don't refresh","select tab two and do not search for Mars",
    "go to tab two then cancel","switch to the next tab then stop"})
    Clarifies(()=>relative(q),q);
foreach(string q in new[]{"search for tab (2)","dictate select tab 2+","type go to ‘next’ tab",
    "how do I open tab (2)?","busca la pestaña next","escribe pestaña anterior +"})
    Check(relative(q)==0 && ordinal(q)==0,q);
Check(relative("¿Podri\u0301as ir a la pestan\u0303a anterior?")==previous,"Spanish NFC accents");
Check(relative("¿Podri\u0301as ir a la pestaña anterior?")==previous,"partly decomposed Spanish");
Check(relative("next tab and search for ‘-2’")==0,"no payload interpretation");
Check(ordinal("select tab #2")==2,"ordinary number prefix");
Check(ordinal("open tab 2!")==2,"ordinary terminal punctuation");
Check(SlotIndex(next,3,2)==0 && SlotIndex(previous,3,0)==2,"Chrome sequential navigation wraps");
Check(Method("SupportedTabDirection").Invoke(null,[0x00400000]) is false,"mirrored window unsupported");
Check(Method("SupportedTabDirection").Invoke(null,[0x00000100]) is true,"ordinary window direction");
Check(!Stable(Row(c,b,a)),"provider order must agree with visual order");
Check(!Valid(Row(c,b,a)),"right-to-left source ordering cannot be treated as increasing x");
Check(!Valid(Row(a,Slot("2",32,width:0,hidden:true),c)),"collapsed group");
Check(!Stable(Row(a,Slot("2",32,width:44),c)),"group changed footprint");

// Share synthetic, revision-aware fixtures with speech, orchestration and QE.
// Emit expected policy and actual parsed proposals separately. No live inputs.
var fluent=Method("FluentAction").CreateDelegate<Func<string,string>>();
string Proposal(Func<object?> parse){
    try {
        var result=parse();
        if(result is int i)return i==0?"miss":"index="+i;
        if(result==null)return "miss";
        var first=Property(result,"First")!;
        return Property(first,"Index") is int n && n!=0?"index="+n:"title";
    } catch(TargetInvocationException e) when(e.InnerException is InvalidOperationException){return "clarify";}
      catch(InvalidOperationException){return "clarify";}
}
// Exercise the parse/continuation boundary. A null on a denied follow-up is
// recorded separately from an explicit clarification, never as proof of refusal.
foreach (var lead in new[]{"select tab two", "switch to the next tab", "switch to the maps tab"}){
    var plan=follow.Invoke(null,[lead+" then refresh"]);
    Check(plan!=null && Equals(Property(plan,"Toolbar"),"reload"),"compound "+lead);
    foreach(var tail in new[]{"then do not refresh","then cancel","then stop","then refresh or go forward"}){
        var decision=Proposal(()=>follow.Invoke(null,[lead+" "+tail]));
        Console.WriteLine($"Followup {lead} {tail} -> {decision}");
        Check(decision is "miss" or "clarify","withdrawn continuation "+lead+" "+tail);
        Clarifies(()=>relative(lead+" "+tail),"stop before fallback "+lead+" "+tail);
    }
}
foreach(var q in new[]{"open tab named london-paris","switch to tab named o'connor","select tab titled q1-q2"}){
    var item=work.Invoke(null,[q]);
    Check(item!=null && Equals(Property(item,"Index"),0),"explicit title "+q);
}
var corpus=new List<object>();
int speechWrong=0,compoundWrong=0;
foreach(string lead in new[]{"go to","please go to","switch to","please select"})
foreach(string separator in new[]{" ",": "})
foreach(int number in new[]{1,2,7,10,23})
foreach(string sign in new[]{"-","−","–","+"}){
    string raw=$"{lead} tab{separator}{sign}{number}";
    string normalized=fluent(raw);
    string direct=Proposal(()=>ordinal(raw));
    string speech=Proposal(()=>ordinal(normalized));
    string compound=Proposal(()=>follow.Invoke(null,[raw+" then refresh"]));
    Check(direct=="clarify","terminal signed decision "+raw);
    if(speech.StartsWith("index="))speechWrong++;
    if(compound.StartsWith("index="))compoundWrong++;
    corpus.Add(new{raw,normalized,continuation=raw+" then refresh",direct,speech,compound,
        expected="clarify",maxDispatch=0,revision=2,final=true});
}
Console.WriteLine($"Semantic replay: speech wrong indexes={speechWrong}/160 compound wrong indexes={compoundWrong}/160");
foreach(var (partial,finalText,alternative,policy) in new[]{
    ("go to tab two","do not go to tab two","go to tab two","deny"),
    ("go to tab two","go to tab -two","go to tab two","clarify"),
    ("ve a la siguiente pestaña","no pases a la siguiente pestan\u0303a","siguiente pestaña","deny"),
    ("select tab two","select tab ٢","select tab 2","clarify"),
    ("open tab","open tab −(3)","open tab 3","clarify"),
    ("open tab","open tab \u200b−2","open tab 2","clarify"),
    ("go to the next tab","go to the next tab, no, previous","next tab","clarify"),
    ("open tab two","open tab two then do not refresh","open tab two then refresh","deny"),
    ("next tab","“next tab”","next tab","deny"),
    ("select tab","select tab menos dos","select tab two","clarify"),
    ("go to tab","go to tab positive two","go to tab two","clarify"),
    ("select tab","how do I select tab 2?","select tab 2","discussion"),
    ("switch tabs","switch tabs and search for Mars","switch tabs","needs-two-tabs"),
    ("select tab two","select tab two and search for minus three","select tab two","preserve-payload")
})corpus.Add(new{partial,finalText,alternative,policy,partialDispatch=false,revision=2,
    secondaryCanAuthorize=false,requireNewAttemptOnCorrection=true});
if(Environment.GetEnvironmentVariable("P010_CORPUS") is string corpusPath)
    File.WriteAllText(corpusPath,System.Text.Json.JsonSerializer.Serialize(corpus,
        new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));

Console.WriteLine($"Tab routing: {total - failed}/{total} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
