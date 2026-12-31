using System.Drawing;
using DrewOrbit;
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}

Check(ActionNote.Box(System.Windows.Rect.Empty)==null && ActionNote.Box(null)==null && ActionNote.Box(new System.Windows.Rect(double.NaN,0,5,5))==null && ActionNote.Box(new System.Windows.Rect(1.4,2.6,10,10))==new Rectangle(1,2,11,11),"odd rectangles");
// Words
bool Secret(string s)=>s.Contains("Bank",StringComparison.OrdinalIgnoreCase);
string W(string act,string value,string description="")=>ActionWords.Step(act,value,description,Secret);
foreach(var (got,want) in new[]{
    (W("click","4","Click Button “Save as” in Untitled · Display 1"),"Pressing Save as"),(W("click","","Click 10%, 20% in Notes"),"Clicking"),
    (W("click","4","Click Button “My bank account” in Chrome"),"Clicking"),(W("click","4","Click Hyperlink “anna@example.com” in Mail"),"Clicking"),(W("click","4","Click Text “Card 4111 1111” in Shop"),"Clicking"),
    (W("type","my secret words","Type “my secret words” in Notepad"),"Typing"),(W("key","ctrl+f"),"Pressing a key"),(W("key","enter"),"Pressing Enter"),(W("key","down"),"Pressing an arrow key"),
    (W("scroll","down"),"Scrolling down"),(W("scroll","42"),"Scrolling"),(W("open","Paint"),"Opening Paint"),(W("switch","0x33","Switch to Letter to Anna"),"Changing the window"),
    (W("drag","","Drag “x”"),"Dragging"),(W("done","all"),""),(W("click","1","Click Button “A very long name that goes on and on” in App"),"Pressing A very long name that goes…"),
    (W("click","1","Click Button “Line\r\nbreak\u202E” in App"),"Pressing Line break")})Check(got==want,$"\"{got}\" instead of \"{want}\"");
Check(!W("type","hunter2","Type “hunter2” in X").Contains("hunter2"),"typed text is never shown");
Console.WriteLine($"visible-actions: {passed} passed, {failed} failed");
return failed==0?0:1;
