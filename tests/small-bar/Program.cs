using System.Drawing;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DrewOrbit;

// Runs the real card rules and window placement, and reads the source for any
// path that could open the full menu by itself. It does not open a window.
int passed=0;
void Check(bool ok,string what){if(!ok)throw new Exception("FAILED: "+what);passed++;}

foreach(var text in new[]{"Thinking…","Reading controls on Display 1…","Checking the result…\nClick Button “Save”?","Opening Notepad.","Clicked Save.","No action taken.",""})
    foreach(var spoken in new[]{true,false})Check(!SmallBar.NeedsCard(text,spoken),"stays on the bar: "+text);
foreach(var text in new[]{"Recent tasks:\n1. Opened Notepad\n2. Searched for maps","Which field should I use?","Sources disagree on Time. Which value should I use?","Which window do you mean?\n1. Chrome\n2. Edge",
    "Which link do you mean? The previous browser is no longer selected.","Do you want “the red one?”"})
    foreach(var spoken in new[]{true,false})Check(SmallBar.NeedsCard(text,spoken),"gets a card: "+text);
string longReply=string.Concat(Enumerable.Repeat("The window shows a table. ",20));
Check(SmallBar.NeedsCard(longReply,false),"a long reply nobody reads aloud gets a card");
Check(!SmallBar.NeedsCard(longReply,true),"a long spoken reply does not");
Check(!SmallBar.Asks("Why is the sky blue? "+longReply),"an early question in a long reply is not waiting for an answer");
Check(SmallBar.Asks(longReply+"Should I go on?"),"a question at the end is");
Check(SmallBar.NeedsCard(new string('a',SmallBar.Caption+1),false) && !SmallBar.NeedsCard(new string('a',SmallBar.Caption),false),"the limit is what the caption holds");
Check(SmallBar.Lifetime("Which field?",false)==45000 && SmallBar.Lifetime("Which field?",true)==15000,"questions stay longer when nobody hears them");
Check(SmallBar.Lifetime("Which window?\n1. A\n2. B",true)==45000,"a list stays for the full time");
Check(SmallBar.Lifetime("Done.",false)==6000 && SmallBar.Lifetime(longReply,false)==30000,"reading time has limits");

var screens=new[]{
    ("1080p",new Rectangle(0,0,1920,1080),new Rectangle(0,0,1920,1032),1.0),
    ("4K at 150%",new Rectangle(0,0,3840,2160),new Rectangle(0,0,3840,2088),1.5),
    ("left of the main display",new Rectangle(-2560,-200,2560,1440),new Rectangle(-2560,-200,2560,1392),1.25),
    ("portrait",new Rectangle(1920,-400,1080,1920),new Rectangle(1920,-400,1080,1872),1.0),
    ("taskbar on the right",new Rectangle(0,0,1920,1080),new Rectangle(0,0,1858,1080),1.0),
    ("small laptop at 150%",new Rectangle(0,0,1366,768),new Rectangle(0,0,1366,720),1.5)};
foreach(var (name,bounds,work,scale) in screens){
    var area=new DockArea(1,bounds,work,scale);
    var (menu,_)=area.Place(424,552,true);
    Check(work.Contains(menu),name+": the menu stays on its display and off the taskbar");
    Check(work.Right-menu.Right<=12*scale+1 && work.Bottom-menu.Bottom<=12*scale+1,name+": the menu sits in the lower right corner");
    var middle=new Rectangle(work.Left+work.Width/3,work.Top+work.Height/3,work.Width/3,work.Height/3);
    if(menu.Width<work.Width/3)Check(menu.Left>=middle.Right,name+": the menu leaves the middle free");
    foreach(double height in new double[]{135,249,259,249+360}){
        var (bar,fit)=area.Place(424,height);
        Check(work.Contains(bar),name+": the bar fits at height "+height);
        Check(Math.Abs(bar.Left+bar.Width/2-(work.Left+work.Width/2))<=1,name+": the bar stays centered, card or not");
    }
    if(name!="small laptop at 150%"){
        var closed=area.Place(424,249);var open=area.Place(424,249+360);
        Check(closed.Box.Top==open.Box.Top && closed.Box.Left==open.Box.Left && closed.Fit==open.Fit,name+": opening a card does not move the bar");
    }
}

string src=Path.Combine(Path.GetDirectoryName(Here())!,"..","..","src");
var code=Directory.GetFiles(src,"*.cs").Where(f=>Path.GetFileName(f)!="Verify.cs").ToDictionary(f=>Path.GetFileName(f)!,File.ReadAllText);
string[] Lines(string pattern)=>code.SelectMany(f=>f.Value.Split('\n').Where(l=>Regex.IsMatch(l,pattern)).Select(l=>f.Key+": "+l.Trim())).ToArray();
// The New chat button and Settings exist only in the menu, the tray and the right-click menu.
var opens=Lines(@"SetMini\(false\)");
Check(opens.Length==2 && opens.All(l=>l.StartsWith("Preferences.cs")),"only New chat and Settings open the menu directly: "+string.Join(" | ",opens));
var reveals=Lines(@"(?<!void )\bReveal\((?!true)");
Check(reveals.Length==4 && reveals.All(l=>l.Contains("tray.") || l.Contains("--open") || l=="SettingsPanelTurn.cs: Reveal(false);"),"only the tray, Open menu and the panel's Full menu reveal it: "+string.Join(" | ",reveals));
Check(Lines(@"SetMini\((?!false\)|true\)|talk\)|!mini\)|bool)").Length==0,"no other way to change size");
var popup=code["Popup.cs"];
string Body(string text,string start){int i=text.IndexOf(start);Check(i>=0,start+" exists");return text[i..text.IndexOf("\n    }",i)];}
Check(!Body(popup,"void Thread(string").Contains("SetMini") && Body(popup,"void Thread(string").Contains("CardFor("),"messages and reviews use the card");
Check(!Body(popup,"async Task Review(").Contains("SetMini"),"a review never changes the size");
Check(!Body(code["Live.cs"],"catch(Exception ex)\r\n        {\r\n            if(live!=mic)".Replace("\r\n",code["Live.cs"].Contains("catch(Exception ex)\r\n        {\r\n            if(live!=mic)")?"\r\n":"\n")).Contains("SetMini"),"a microphone error stays small");
Check(Body(popup,"void Reveal(bool").IndexOf("SetMini(talk)")<Body(popup,"void Reveal(bool").IndexOf("Show();"),"the size is set before the window shows");
Check(Body(popup,"void Dismiss(").Contains("SetMini(true)"),"hiding the menu does not bring it back later");
Check(popup.Contains("if(!check)window.Opacity=0;"),"the start does not flash the menu");

var xaml=XDocument.Load(Path.Combine(src,"Popup.xaml"));
XName x=XName.Get("Name","http://schemas.microsoft.com/winfx/2006/xaml");
XElement Named(string name)=>xaml.Descendants().Single(e=>(string?)(e.Attribute(x)??e.Attribute("Name"))==name);
var pill=Named("Pill");
Check(Named("SmallCard").Ancestors().Contains(pill),"the card belongs to the bar");
foreach(var name in new[]{"CardTitle","CardText","CardAction","CardClose","CardStack"})Check(Named(name).Ancestors().Contains(Named("SmallCard")),name+" is in the card");
Check(pill.Descendants().Count(e=>(string?)e.Attribute("Click")=="TogglePanel" && (string?)e.Attribute("AutomationProperties.Name")=="Settings" && (string?)e.Attribute("ToolTip")=="Settings · Ctrl + ,")==1 && !pill.Descendants().Any(e=>(string?)e.Attribute("Click")=="Mini") && !xaml.ToString().Contains("ExpandClick"),"one clearly named button on the bar opens the small settings panel, never the big menu");
var commands=Named("Input").Descendants().Where(e=>e.Name.LocalName=="MenuItem").ToArray();
Check(commands.Any(e=>(string?)e.Attribute("Command")=="ApplicationCommands.Paste") && commands.Any(e=>(string?)e.Attribute("Click")=="ComposerNotes") && commands.Any(e=>(string?)e.Attribute("Click")=="TogglePanel"),"Quick editor keeps Paste, task notes and settings together");
Check(Named("StopKeys").Descendants().Any(e=>(string?)e.Attribute("Text")=="Esc") && Named("StopKeys").Ancestors().Contains(pill),"Quick bar exposes the Escape hint beside its controls");
foreach(var name in new[]{"CardAction","CardClose"}){
    var button=Named(name);
    Check((string?)button.Attribute("Focusable")=="True" && (string?)button.Attribute("IsTabStop")=="True",name+" is keyboard reachable");
    string? label=(string?)button.Attribute("AutomationProperties.Name");
    Check(name=="CardAction"?label?.Contains("Binding Content")==true:label=="Close card",name+" has an accessible name");
}
var tick=Body(code["SmallCard.cs"],"void CardTick(");
Check(tick.Contains("CardAction.IsKeyboardFocusWithin") && tick.Contains("CardClose.IsKeyboardFocusWithin") &&
    tick.Contains("heardOpen==null") && tick.Contains("mode!=4"),"Focused notices pause without extending approval deadlines");
// Requests are ignored while "modal" is set or the old Settings page is open. The panel sets neither.
Check(!Regex.IsMatch(code["SettingsPanelTurn.cs"],@"modal\s*=|ShowDialog|IsEnabled\s*=") && !code["SettingsPanel.xaml.cs"].Contains("ShowDialog"),"voice and typing keep working while the small panel is open");
Check(code["Live.cs"].Contains("if(action==\"--settings\")ShowPanel();"),"Settings from the taskbar opens the small panel");
Check((int)double.Parse((string)Named("SmallCard").Attribute("Width")!)<424,"the card fits the window");
var turn=code["ReplyTurn.cs"];
Check(!turn.Contains("FloatAllowed=>mini") && !code["FollowCaption.cs"].Contains("CaptionsAllowed=>mini"),"answers float beside the open window too");
Check(Body(code["FollowCaption.cs"],"void ShowWords(").Contains("if(!mini)return;"),"the open window gets no second line of heard words");
Check(Body(popup,"void SetMini(bool").Contains("MakeWay();") && !Body(popup,"void SetMini(bool").Contains("EndReply"),"opening the window ends an answer only when it covers it");
Console.WriteLine($"PASS {passed} small bar checks");
static string Here([CallerFilePath] string path="")=>path;
namespace DrewOrbit{static class LabelSurface{internal static double ScaleAt(System.Drawing.Rectangle area)=>1;}}
