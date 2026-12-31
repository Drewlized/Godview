using System.Drawing;
using System.Windows.Automation;
using DrewOrbit;

int passed=0,failed=0,id=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
AutomationElement Doc(string address,int after,Rectangle box,params AutomationElement[] parts)=>new(){Kind=ControlType.Document,Address=address,After=after,Box=box,In=[..parts],Id=++id};
AutomationElement Words(int after=0)=>new(){Name="Hello",After=after,Id=++id};
AutomationElement Secret(int after=0)=>new(){Kind=ControlType.Edit,Password=true,After=after,Id=++id};
Rectangle page=new(0,100,1000,700),frame=new(100,300,400,200),half=new(0,100,500,700),other=new(500,100,500,700);
void Window(params AutomationElement[] parts){AutomationElement.Window=new(){In=[..parts]};AutomationElement.Asked=0;AutomationElement.Fault=null;AutomationElement.Reads=AutomationElement.Slow=0;Desktop.Parts=[];Desktop.Web=true;}
// As MayLeave asks.
async Task<bool> Leaves(int ms=1500)=>await new BoundedReader().TryRead(stop=>Desktop.ShowsPassword(7,stop)?"yes":"no",TimeSpan.FromMilliseconds(ms),default)=="no";

Window(Doc("https://a.test/login",250,page,Words(),Secret()));
Check(!await Leaves(),"sign-in page, first question to a new browser");
Check(!await Leaves(),"sign-in page, second question");
Window(Doc("https://a.test/",250,page,Words()));
Check(await Leaves(),"ordinary page, allowed at the first question once its controls came");
Window(Doc("https://a.test/",99999,page,Words()));
Check(!await Leaves(500),"no controls in time");
Window(Doc("",0,page,Words()));Check(!await Leaves(500),"a page without an address is only a place for one");
Window(Doc("https://a.test/",0,page));Check(!await Leaves(500),"a page with nothing in it");
Window(Doc("chrome://panel/",0,new(900,100,100,700),Words()),Doc("https://a.test/",99999,page,Secret()));
Check(!await Leaves(500),"only the small panel beside the page has answered");
// The frame's outer part belongs to the page. What is in it comes by itself.
Window(Doc("https://a.test/",100,page,Words(),Doc("",100,frame,Doc("https://b.test/",700,frame,Secret()))));
Check(!await Leaves(),"password box in a frame that comes later");
Window(Doc("https://a.test/",100,page,Words(),Doc("",100,frame,Doc("https://b.test/",99999,frame,Secret()))));
Check(!await Leaves(700),"a frame that never answers");
Window(Doc("https://a.test/",100,page,Words(),Doc("",100,frame,Doc("https://b.test/",400,frame,Words()))));
Check(await Leaves(),"ordinary page with an ordinary frame");
Window(Doc("https://a.test/",0,page,Words(),Doc("",0,frame,Doc("about:blank",0,frame))));
Check(!await Leaves(600),"an empty frame may still be loading");
await Task.Delay(1700);Check(await Leaves(),"an empty frame that stays empty is an empty place");
Window(Doc("https://a.test/",0,page,Words(),Doc("",0,new(1,1,1,1))));Check(await Leaves(),"a counter of one pixel doesn't hold it up");
Window(Doc("https://a.test/",0,half,Words()),Doc("https://b.test/",99999,other,Secret()));
Desktop.Parts=[("Chrome_RenderWidgetHostHWND",half),("Chrome_RenderWidgetHostHWND",other)];
Check(!await Leaves(600),"two pages side by side, one hasn't answered");
Window(Doc("https://a.test/",0,page,Words(),new AutomationElement{Kind=ControlType.Edit,Name="Your password"}));
Check(!await Leaves(),"a password box that shows its password");
Window(Doc("https://a.test/",0,page,Words()));AutomationElement.Fault=new InvalidOperationException();
Check(!await Leaves(300),"an error is no answer");
Window(Words());Desktop.Web=false;AutomationElement.Asked=1;Check(await Leaves(),"a program without a page is asked once, as before");
Window(Secret());Desktop.Web=false;AutomationElement.Asked=1;Check(!await Leaves(),"a program with a password box");

// As ScreenReader.Controls reads a window: everything at once, the documents with it.
var anything=new PropertyCondition(AutomationElement.IsOffscreenProperty,false);
Task<List<AutomationElement>?> Read()=>new BoundedReader().TryRead(stop=>Desktop.ReadWithPage(7,stop,()=>AutomationElement.Window.FindAll(TreeScope.Descendants,anything),
    all=>all.Where(e=>e.Kind==ControlType.Document).Select(e=>new PageControls.Doc("",e.Address,true,e.Box)).ToArray()),TimeSpan.FromMilliseconds(900),default);
Window(Doc("https://a.test/",0,page,Words(),Secret()));AutomationElement.Asked=1;AutomationElement.Slow=600;
Check(await Read() is {Count:3} && AutomationElement.Reads==1,"a page that is there costs exactly one read, also a slow one");
Window(Doc("https://a.test/login",250,page,Words(),Secret()));
Check(await Read() is {} late && late.Any(e=>e.Password),"an empty first answer is read again, with its password box");
Window(Doc("https://a.test/login",99999,page,Secret()));Check(await Read()==null,"a page that never comes is not read, and not taken as one without a password");
Window(Doc("",0,page,Words()));AutomationElement.Asked=1;Check(await Read()==null,"a page without an address is not there yet");
Window(Words());Desktop.Web=false;AutomationElement.Asked=1;Check(await Read()!=null && AutomationElement.Reads==1,"a program costs one read as before");
Console.WriteLine($"{passed} passed, {failed} failed");return failed;
