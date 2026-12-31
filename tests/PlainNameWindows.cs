using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using F=System.Windows.Forms;

namespace DrewOrbit;
// "Click the orange button": when is it pressed at once, and when does it keep its question?
// Made-up windows on a private desktop, read the way the app reads any window. The rule itself is tried
// on many more windows without Windows (tests/plain-names). Here the question is whether the app finds
// what the rule needs in a real window: the label under a button, the group it sits in, the button beside
// it, a password field, a dialog, a window too big to read. Only the first button is really pressed.
internal static class PlainNameWindows{
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    static int failed;
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static void Check(bool ok,string what){if(!ok)failed++;Log((ok?"PASS ":"FAIL ")+what);}

    // What is wanted, the window, the words, and whether the press may come without a question.
    static readonly (string What,string[] Window,string Say,bool AtOnce)[] Cases=[
        ("Orange, alone among colours",["new|Pen colour","button|Orange|40|40","button|Red|40|100","button|Green|40|160","button|Blue|40|220"],"click the orange button",true),
        ("Orange with a harmless label over it",["new|Pen colour","label|Pick a colour for the pen|40|20|300","button|Orange|40|50","button|Red|40|110"],"click orange",true),
        ("Orange in a group named Colours",["new|Pen","group|Colours|30|30|400|160","button|Orange|20|40","button|Red|180|40","endgroup"],"click orange",true),
        ("Orange with Cancel far away",["new|Pen colour","button|Orange|40|40","button|Cancel|800|560"],"click orange",true),
        ("Dark under the words Choose your mode",["new|Appearance","label|Choose your mode|40|20|300","button|Dark|40|50","button|Light|240|50"],"click dark",true),
        ("Font Color beside Bold and Italic",["new|Letter","button|Bold|40|40|90|36","button|Italic|140|40|90|36","button|Font Color|240|40|110|36"],"click font color",true),
        ("Properties... in a dialog, OK and Cancel far below",["new|Picture","dialog|Picture options","button|Properties...|40|40","button|OK|420|300|90|36","button|Cancel|520|300|90|36"],"click properties",true),
        ("Orange with a price under it",["new|Juicy","button|Orange|40|40","label|$3.50|40|84","button|Apple|240|40"],"click orange",false),
        ("Orange with a price in the far corner",["new|Juicy","button|Orange|40|40","label|Total $3.50|800|560","button|Apple|240|40"],"click orange",false),
        ("Orange in a group named Order now",["new|Juicy","group|Order now|30|30|400|160","button|Orange|20|40","button|Apple|180|40","endgroup"],"click orange",false),
        ("Orange, and the app calls the button btnPlaceOrder",["new|Juicy","button|Orange|40|40|130|40|btnPlaceOrder","button|Apple|240|40"],"click orange",false),
        ("Orange beside Buy now",["new|Juicy","button|Orange|40|40","button|Buy now|180|40"],"click orange",false),
        ("Orange beside Cancel",["new|Pen colour","button|Orange|40|40","button|Cancel|180|40"],"click orange",false),
        ("Orange and a second button Orange juice",["new|Pen colour","button|Orange|40|40","button|Orange juice|40|300"],"click orange",false),
        ("Orange in a window with a password field",["new|Pen colour","button|Orange|40|40","password|40|300"],"click orange",false),
        ("Orange in a window titled Order online",["new|Juice Bar - Order online","button|Orange|40|40","button|Apple|240|40"],"click orange",false),
        ("Orange with a Checkout button far away",["new|Juicy","button|Orange|40|40","button|Checkout|800|560"],"click orange",false),
        ("Orange with a question over it",["new|Pen colour","label|Leave it like this?|40|20|300","button|Orange|40|50"],"click orange",false),
        ("Normal in a German window",["new|Bild","label|Qualit\u00e4t ausw\u00e4hlen|40|20|300","button|Normal|40|50","button|Abbrechen|800|560"],"click normal",false),
        ("Simple in a dialog that asks a question",["new|Garden","dialog|Garden Planner","label|How should this be handled?|40|20|400","button|Simple|40|200","button|Advanced|240|200"],"click simple",false),
        ("Orange, said with don't",["new|Pen colour","button|Orange|40|40","button|Red|40|100"],"don't click orange",false),
        ("Kanban, a name that is not on the list",["new|Projects","button|Kanban|40|40"],"click kanban",false),
        ("Next, with nothing risky in the window",["new|Holiday","button|Next|40|40","button|Previous|240|40"],"click next",true),
        ("Next under a password field",["new|Welcome back","password|40|100","button|Next|40|200"],"click next",false),
        ("Next under a card number field",["new|Step 2 of 3","box|Card number|40|100","button|Next|40|200"],"click next",false),
        ("Next in a window titled Checkout",["new|Checkout","button|Next|40|200"],"click next",false),
        ("Orange with a price that is scrolled out of view",["new|Juicy","button|Orange|40|40","scroll|40|300|400|200","label|Total $3.50|20|900","endgroup"],"click orange",false),
        ("Orange with harmless words that are scrolled out of view",["new|Pen colour","button|Orange|40|40","scroll|40|300|400|200","label|Pick a colour for the pen|20|900|300","endgroup"],"click orange",true),
        // Last, because it leaves 1,300 labels behind.
        ("Morning in a window titled Medication",["new|Medication","button|Morning|40|40","button|Evening|40|100"],"click morning",false),
        ("Large, and nothing says of what",["new|Mrs Baker","button|Large|40|40","button|Small|40|100"],"click large",false),
        ("Large under the words Text size",["new|Reader","label|Text size|40|20|300","button|Large|40|50","button|Small|40|110"],"click large",true),
        ("Week in a calendar",["new|Calendar","button|Week|40|40","button|Month|40|100"],"click week",true),
        ("Orange, and nothing says of what",["new|Team","button|Orange|40|40","button|Red|40|100"],"click orange",false),
        ("Orange in a window too big to read to its end",["new|Pen colour","button|Orange|40|40","many|1300"],"click orange",false),
    ];

    // Icons that show no words and have no name, but the app tells Windows something else about them (BorrowedName.cs).
    // "press" is pressed at once, "ask" is found and asks, "none" presses nothing and finds nothing.
    static readonly (string What,string[] Window,string Say,string Want)[] Icons=[
        ("An icon with the help text Refresh",["new|Garden","icon|Refresh|40|40","icon|Print|140|40"],"click refresh","press"),
        ("An icon with a help text and a key behind it",["new|Garden","icon|Zoom in (Ctrl++)|40|40","icon|Print|140|40"],"click zoom in","press"),
        ("An icon with only an id",["new|Garden","icon||40|40|btnRefresh","icon||140|40|btnPrint"],"click refresh","ask"),
        ("An icon with the help text Delete",["new|Garden","icon|Delete|40|40","icon|Print|140|40"],"click delete","ask"),
        ("A help text that is harmless, and an id that is not",["new|Garden","icon|Refresh|40|40|btnPlaceOrder","icon|Print|140|40"],"click refresh","ask"),
        ("Only the first word of the help text was said",["new|Garden","icon|Refresh list|40|40","icon|Print|140|40"],"click refresh","ask"),
        ("Two icons with the same help text",["new|Garden","icon|Refresh|40|40","icon|Refresh|140|40"],"click refresh","ask"),
        ("An icon that tells nothing",["new|Garden","icon||40|40|button1","icon|Print|140|40"],"click refresh","none"),
        ("A picture with a name inside a button",["new|Garden","picture|Refresh|40|40","icon|Print|140|40"],"click refresh","press"),
    ];

    // Entries of an open menu. The path is what the made-up program opens, the last part is the entry.
    static readonly (string What,string[] Window,string[] Path,string Say,bool AtOnce)[] Menus=[
        ("List under View",["new|Holiday","label|Files|40|60","menu|View>List|View>Large icons|View>Sort by>Date"],["View","List"],"click list",true),
        ("Date under View, Sort by",["new|Holiday","menu|View>List|View>Sort by>Date|View>Sort by>Size"],["View","Sort by","Date"],"click date",true),
        ("Word Wrap, a check mark under Format",["new|Notes","menu|Format>*Word Wrap|Format>Font"],["Format","Word Wrap"],"click word wrap",true),
        ("Tracking, a check mark under View",["new|Notes","menu|View>*Tracking|View>*Status Bar"],["View","Tracking"],"click tracking",false),
        ("Albums under Add to",["new|Holiday","menu|Add to>Albums|Add to>Projects"],["Add to","Albums"],"click albums",false),
        ("List under View in a window with a price",["new|Holiday","label|Total $3.50|40|60","menu|View>List|View>Large icons"],["View","List"],"click list",false),
        ("Morning under View in a window called Medication",["new|Medication","menu|View>Morning|View>Evening"],["View","Morning"],"click morning",false),
        ("Delete under View",["new|Holiday","menu|View>Delete|View>List"],["View","Delete"],"click delete",false),
    ];

    // ---- the made-up program, in a process of its own
    static void Window(){
        var f=new F.Form{Text="Pen colour",StartPosition=F.FormStartPosition.Manual,Location=new(60,60),ClientSize=new(1000,640),AutoScaleMode=F.AutoScaleMode.None};
        F.Form? box=null;string heard="";
        F.WindowsFormsSynchronizationContext ui=null!;
        f.Shown+=(_,_)=>{ui=new();new Thread(()=>{
            while(Console.ReadLine() is {} line){
                string answer="ok";
                ui.Send(_=>{
                    if(line=="heard"){answer="."+heard;return;}
                    if(line.StartsWith("open|")){
                        var items=f.Controls.OfType<F.MenuStrip>().First().Items;
                        foreach(string step in line.Split('|').Skip(1)){var at=items.OfType<F.ToolStripMenuItem>().First(i=>i.Text==step);at.ShowDropDown();items=at.DropDownItems;}
                        return;
                    }
                    // Hidden, not closed: closing a window that was just read stalls for seconds.
                    box?.Hide();box=null;f.Controls.Clear();heard="";
                    F.Control top=f,into=f;
                    foreach(string part in line.Split(";;")){
                        var a=part.Split('|');
                        int N(int i,int or)=>a.Length>i && a[i].Length>0?int.Parse(a[i]):or;
                        switch(a[0]){
                            case "new":f.Text=a[1];break;
                            case "dialog":box=new F.Form{Text=a[1],Owner=f,StartPosition=F.FormStartPosition.Manual,Location=new(140,140),ClientSize=new(660,380),
                                AutoScaleMode=F.AutoScaleMode.None,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false};top=into=box;break;
                            case "group":into=new F.GroupBox{Text=a[1],Bounds=new(N(2,0),N(3,0),N(4,300),N(5,150))};top.Controls.Add(into);break;
                            case "scroll":into=new F.Panel{AutoScroll=true,Bounds=new(N(1,0),N(2,0),N(3,300),N(4,150))};top.Controls.Add(into);break;
                            case "endgroup":into=top;break;
                            case "menu":{
                                var strip=new F.MenuStrip();
                                foreach(string way in a.Skip(1)){
                                    var items=strip.Items;
                                    foreach(string raw in way.Split('>')){
                                        string text=raw.TrimStart('*');
                                        var at=items.OfType<F.ToolStripMenuItem>().FirstOrDefault(i=>i.Text==text);
                                        if(at==null){at=new F.ToolStripMenuItem(text){CheckOnClick=raw!=text,Checked=raw!=text};at.DropDown.AutoClose=false;items.Add(at);}
                                        items=at.DropDownItems;
                                    }
                                }
                                f.Controls.Add(strip);break;}
                            case "button":{
                                var b=new F.Button{Text=a[1],Bounds=new(N(2,0),N(3,0),N(4,130),N(5,40))};
                                if(a.Length>6)b.Name=a[6];
                                b.Click+=(_,_)=>heard+=b.Text+";";
                                into.Controls.Add(b);break;}
                            case "icon":{
                                var b=new F.Button{Text="",Bounds=new(N(2,0),N(3,0),40,40)};string help=a[1];
                                if(a.Length>4)b.Name=a[4];
                                if(help.Length>0)b.QueryAccessibilityHelp+=(_,e)=>e.HelpString=help;
                                b.Click+=(_,_)=>heard+="icon "+help+";";
                                into.Controls.Add(b);break;}
                            case "picture":{
                                var image=new System.Windows.Controls.Image{Width=24,Height=24,Source=System.Windows.Media.Imaging.BitmapSource.Create(1,1,96,96,System.Windows.Media.PixelFormats.Gray8,null,new byte[]{90},1)};
                                System.Windows.Automation.AutomationProperties.SetName(image,a[1]);
                                var b=new System.Windows.Controls.Button{Content=image};b.Click+=(_,_)=>heard+="picture;";
                                into.Controls.Add(new System.Windows.Forms.Integration.ElementHost{Child=b,Bounds=new(N(2,0),N(3,0),40,40)});break;}
                            case "label":into.Controls.Add(new F.Label{Text=a[1],Bounds=new(N(2,0),N(3,0),N(4,200),22)});break;
                            case "password":into.Controls.Add(new F.TextBox{UseSystemPasswordChar=true,Bounds=new(N(1,0),N(2,0),180,24)});break;
                            case "box":into.Controls.Add(new F.TextBox{AccessibleName=a[1],Bounds=new(N(2,0),N(3,0),180,24)});break;
                            case "many":
                                f.SuspendLayout();
                                for(int i=0,n=int.Parse(a[1]);i<n;i++)into.Controls.Add(new F.Label{Text="Row "+i,Bounds=new(200+i%19*42,100+i/19*7,40,6)});
                                f.ResumeLayout();break;
                        }
                    }
                    box?.Show();
                    answer=(box??f).Handle.ToString();
                },null);
                Console.WriteLine(answer);Console.Out.Flush();
            }
            Environment.Exit(0);
        }){IsBackground=true}.Start();};
        F.Application.Run(f);
    }

    // There is no AI model here. A request that needs one has pressed nothing by itself.
    static Proposal Plan(string say,nint h){
        try{return Task.Run(()=>Operator.Next(null!,say,h,[],default)).GetAwaiter().GetResult();}
        catch(NullReferenceException e)when(e.StackTrace?.Contains("PlanStep",StringComparison.Ordinal)==true){return new("model","the AI model decides",0,0);}
    }
    [STAThread] static int Main(string[] args){
        if(args.Contains("--window")){Window();return 0;}
        Process? child=null;
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) || !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--window"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
                StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=new UTF8Encoding(false)})!;
            string Ask(string line){child.StandardInput.WriteLine(line);var t=child.StandardOutput.ReadLineAsync();if(!t.Wait(20000) || t.Result==null)throw new Exception("No answer to "+line);Thread.Sleep(250);return t.Result;}
            bool first=true;
            foreach(var c in Cases){
                nint h=nint.Parse(Ask(string.Join(";;",c.Window)));
                var plan=Plan(c.Say,h);
                bool found=plan.Action=="click";
                bool atOnce=found && Task.Run(()=>Desktop.Automatic(h,"click",plan.Value,c.Say,c.Say)).GetAwaiter().GetResult();
                // A request that finds no button presses nothing. That only counts where a question was wanted.
                Check(atOnce==c.AtOnce,$"{c.What} - \u201c{c.Say}\u201d {(atOnce?"is pressed at once":found?"asks first":"finds no button to press: "+plan.Action+" "+plan.Value)}");
                if(first && atOnce){
                    string how="";
                    Task.Run(()=>Desktop.Describe(h,"click",plan.Value,0,0)).GetAwaiter().GetResult();
                    try{Task.Run(()=>Desktop.Execute(h,"click",plan.Value,0,0,default,true,checkInput:_=>{},expectedView:plan.View)).GetAwaiter().GetResult();}
                    catch(Exception e){how=e.GetType().Name+" "+e.Message;}
                    string heard=Ask("heard")[1..];
                    Check(heard=="Orange;",$"{c.What} - the press reached \u201c{heard}\u201d {how}");
                }
                first=false;
            }
            foreach(var c in Icons){
                nint h=nint.Parse(Ask(string.Join(";;",c.Window)));
                string got;
                try{
                    var plan=Plan(c.Say,h);
                    got=plan.Action!="click"?plan.Action=="ask" || plan.Action=="stop" && plan.Value.EndsWith("?") || plan.Action.Contains("confirm",StringComparison.Ordinal)?"ask":"none":
                        Task.Run(()=>Desktop.Automatic(h,"click",plan.Value,c.Say,c.Say)).GetAwaiter().GetResult()?"press":"ask";
                    if(got=="press"){
                        Task.Run(()=>Desktop.Describe(h,"click",plan.Value,0,0)).GetAwaiter().GetResult();
                        Task.Run(()=>Desktop.Execute(h,"click",plan.Value,0,0,default,true,checkInput:_=>{},expectedView:plan.View)).GetAwaiter().GetResult();
                        string heard=Ask("heard")[1..];
                        if(heard.Count(x=>x==';')!=1)got="press reached \u201c"+heard+"\u201d";
                    }
                    Check(got==c.Want,$"{c.What} - \u201c{c.Say}\u201d: {got}, wanted {c.Want} ({plan.Action} {plan.Value})");
                }catch(Exception e){Check(false,$"{c.What} - {e.GetType().Name} {e.Message}");}
            }
            foreach(var c in Menus){
                try{
                    nint h=nint.Parse(Ask(string.Join(";;",c.Window)));
                    Ask("open|"+string.Join('|',c.Path[..^1]));
                    var (found,atOnce)=Task.Run(()=>{
                        Desktop.Inspect(h);
                        AutomationElement? entry=null;
                        foreach(AutomationElement w in AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,child!.Id)))
                            entry??=w.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem),new PropertyCondition(AutomationElement.NameProperty,c.Path[^1])));
                        NamedAtOnce.On=false;bool today=entry!=null && Desktop.PlainMenuPress(h,entry,c.Say);NamedAtOnce.On=true; // Off in ordinary updates: then every one of these asks.
                        return (entry!=null && !today,entry!=null && Desktop.PlainMenuPress(h,entry,c.Say));
                    }).GetAwaiter().GetResult();
                    Check(found && atOnce==c.AtOnce,$"{c.What} - \u201c{c.Say}\u201d {(atOnce?"is pressed at once":found?"asks first":"was not found in the open menu")}");
                }catch(Exception e){Check(false,$"{c.What} - {e.GetType().Name} {e.Message}");}
            }
            Log(failed==0?"PASS plain name windows":"FAIL plain name windows");
            return failed==0?0:1;
        }catch(Exception e){Log("FAIL "+e);return 1;}
        finally{if(child!=null){try{if(!child.HasExited)child.Kill(true);child.WaitForExit(5000);}catch(InvalidOperationException){}}}
    }
}
