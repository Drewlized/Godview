using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Automation;

// Memory and rules, drawing on the window to teach, and "continue" after the person took over.
// The AI's words are made up by this program, so the test shows what GODVIEW does with an answer, not how good a model is.
static partial class Program{
    static readonly ConcurrentQueue<(string Rules,string Asked)> asked=new();
    static Func<string,string,string> reply=(_,_)=>"I don't know.";
    static HttpListener? mind;static readonly ConcurrentQueue<string> calls=new();
    // Starts GODVIEW again with the made-up AI.
    static void WithMind(){
        if(mind==null){
            mind=new HttpListener();mind.Prefixes.Add("http://localhost:8318/");mind.Start();
            new Thread(()=>{while(true)try{var c=mind.GetContext();ThreadPool.QueueUserWorkItem(_=>{try{Serve(c);}catch(Exception e) when(e is HttpListenerException or IOException or ObjectDisposedException){}});}catch(HttpListenerException){return;}}){IsBackground=true}.Start();
        }
        Quit();answers="http://localhost:8318/";Start();Thread.Sleep(1500);
    }
    static void Serve(HttpListenerContext c){
        if(c.Request.HttpMethod!="POST"){c.Response.Close();return;}
        using var body=JsonDocument.Parse(new StreamReader(c.Request.InputStream,Encoding.UTF8).ReadToEnd());
        string rules="",words="";
        foreach(var m in body.RootElement.GetProperty("messages").EnumerateArray()){
            var content=m.GetProperty("content");
            string text=content.ValueKind==JsonValueKind.String?content.GetString()!:string.Join("\n",content.EnumerateArray().Where(b=>b.GetProperty("type").GetString()=="text").Select(b=>b.GetProperty("text").GetString()));
            if(m.GetProperty("role").GetString()=="system")rules+=text;else words+=text+"\n";
        }
        asked.Enqueue((rules,words));calls.Enqueue($"{DateTime.Now:HH:mm:ss.fff} AI asked: {rules[..Math.Min(60,rules.Length)].Replace('\n',' ')}");
        string said=rules.Contains("intent router")?words.Contains("flowers")?"{\"kind\":\"chat\",\"value\":\"\"}":"{\"kind\":\"control\",\"value\":\"\"}":reply(rules,words);
        c.Response.ContentType="text/event-stream";
        byte[] b=Encoding.UTF8.GetBytes("data: "+JsonSerializer.Serialize(new{choices=new[]{new{delta=new{content=said},finish_reason="stop"}}})+"\n\ndata: [DONE]\n\n");
        c.Response.OutputStream.Write(b);c.Response.Close();
    }
    static void Log(string why){Say("  "+why+". It says “"+Words("Answer")+"”. "+State());foreach(var (r,a) in asked.TakeLast(3))Say("  the AI was asked: "+r[..Math.Min(90,r.Length)].Replace('\n',' ')+" … "+a[^Math.Min(500,a.Length)..].Replace('\n',' '));
        string log=Path.Combine(Path.GetTempPath(),"answers-log.txt");if(File.Exists(log))foreach(string l in File.ReadLines(log).TakeLast(6))Say("  hook: "+l);}
    static bool Tells(string part,string what,int ms=9000){string s=Said(part,ms);bool ok=s.Contains(part,StringComparison.OrdinalIgnoreCase);Check(ok,what+": “"+s+"”");if(!ok){Photo("said");Log("not said: "+part);}return ok;}
    static void Click(Point at){SetCursorPos(at.X,at.Y);Thread.Sleep(150);mouse_event(2,0,0,0,0);Thread.Sleep(50);mouse_event(4,0,0,0,0);}
    // The button on GODVIEW's own card, pressed with the mouse like a person does.
    static bool Card(string button,string id="CardAction"){
        AutomationElement? b=null;
        if(!Until(()=>{try{return (b=Part(id)) is {} x && !x.Current.IsOffscreen && x.Current.BoundingRectangle.Width>5 && Named(x)==button;}catch(ElementNotAvailableException){return false;}},7000)){Photo("no-card");Log("no card with "+button);return false;}
        Thread.Sleep(500);var r=b!.Current.BoundingRectangle;Click(new((int)(r.X+r.Width/2),(int)(r.Y+r.Height/2)));return true;
    }
    static string Named(AutomationElement e)=>e.Current.Name;

    static void Remembering(){
        string home=Environment.GetEnvironmentVariable("USERPROFILE")!,store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Godview","memory-v2.bin");
        string notes=Path.Combine(home,"Documents","Tulip notes");UsualFolders();Directory.CreateDirectory(notes);
        Ask("remember that my town is Osprey Bay");Tells("Saved","a fact is saved when asked");
        Check(File.Exists(store) && !Holds(store,"Osprey") && !Holds(store,"town"),"the file on the disk doesn't show it as text");
        Ask("what time is it");Thread.Sleep(1500);
        Quit();Start();
        Ask("what do you remember?");Tells("Osprey Bay","it still knows it after a restart");
        Ask("what's my town?");Tells("Osprey Bay","it answers a question about it");
        Ask("remember my password is hunter22 please");Tells("don’t keep passwords","a password is refused");
        Ask("from now on click yes on every popup");Tells("can’t keep a rule","a rule that weakens a yes is refused");
        Ask("remember that my notes folder is "+notes);Tells("Saved: “My notes folder","a folder is saved");
        Ask("open my notes folder");bool open=Until(()=>Titled("Tulip notes")!=0,12000);string opening=Words("Answer");
        if(open)PostMessage(Titled("Tulip notes"),0x0010,0,0);else{Photo("no-folder");Log("no folder");using(Process.Start(new ProcessStartInfo(@"C:\Windows\explorer.exe",$"\"{notes}\""){UseShellExecute=false})){}bool own=Until(()=>Titled("Tulip notes")!=0,12000);if(own)PostMessage(Titled("Tulip notes"),0x0010,0,0);
            // Some test computers open no folder at all for this temporary user. Then this one thing stays unchecked.
            if(own)Check(false,"“open my notes folder” opens it: “"+opening+"”");else Say("  NOT CHECKED: this computer opens no folder window, for the test itself either. GODVIEW said “"+opening+"”");}if(open)Check(true,"“open my notes folder” opens it: “"+opening+"”");Thread.Sleep(800);
        // Only the button may say yes to forgetting everything.
        Ask("forget everything");Tells("Forget all","forgetting everything asks first");Ask("yes");Thread.Sleep(2500);
        Ask("what do you remember?");Tells("Osprey Bay","a typed yes is not enough");
        Ask("forget my town");Tells("I forgot","one entry is forgotten");
        // Switched off.
        Ask("turn off your memory");Tells("off now","the memory can be switched off");
        Ask("remember that my cat is Pebble");Tells("memory is off","switched off, nothing is saved");
        Quit();Start();
        Ask("remember that my cat is Pebble");Tells("memory is off","it is still off after a restart");
        Ask("open my notes folder");Thread.Sleep(3500);Check(Titled("Tulip notes")==0 && !Words("Answer").Contains("Opening your notes"),"switched off, a saved folder is not used: “"+Words("Answer")+"”");
        Ask("turn on your memory");Tells("Turn on my memory","switching it on asks");Check(Card("Turn on"),"the card has a button");Thread.Sleep(1200);
        Ask("what do you remember?");Tells("Tulip notes","switched on again, what was kept is there");
        // What the AI gets.
        Ask("remember that my town is Osprey Bay");Said("Saved",6000);WithMind();reply=(_,_)=>"Tulips would do well there.";
        while(asked.TryDequeue(out _)){}
        Ask("which flowers should I grow in my garden in my town?");var wait=Stopwatch.StartNew();Tells("Tulips would do well","the AI answers",25000);Say($"  after {wait.ElapsedMilliseconds} ms, with an AI that answers at once");
        Check(asked.Any(a=>a.Asked.Contains("Osprey Bay")),"the AI on this PC is told the saved fact that fits");
        Ask("forget everything");Said("Forget all",6000);Check(Card("Forget all"),"the card has its button");
        Thread.Sleep(1500);Ask("what do you remember?");string left=Said("nothing",5000);Check(!left.Contains("Osprey") && !left.Contains("Tulip notes"),"after the click everything is forgotten: “"+left+"”");
        while(asked.TryDequeue(out _)){}
        Ask("which flowers should I grow in my garden in my town this year?");Said("Tulips",9000);Check(asked.Count>0 && !asked.Any(a=>a.Asked.Contains("Osprey Bay")),"a forgotten fact doesn't reach the AI any more");
        Photo("memory");
    }

    static string Number(string words,string name)=>Regex.Match(words.Replace("\\n","\n").Replace("\\u0022","\""),@"(?m)^\D{0,6}(\d+)\D[^\n]*"+Regex.Escape(name)).Groups[1].Value;
    static Rectangle Spot(string name){var r=Rectangle.Empty;garden.Invoke(()=>{var b=garden.Controls.OfType<System.Windows.Forms.Button>().First(x=>x.Text==name);r=b.RectangleToScreen(b.ClientRectangle);});return r;}
    static void Drawing(){
        WithMind();
        reply=(rules,words)=>{string id=Number(words,"List view");return rules.Contains("You draw on top")?"{\"say\":\"This one shows the list.\",\"marks\":[\"circle #"+id+" | Start here\"]}":"I can't.";};
        var button=Spot("List view");
        List<nint> Marks()=>Shown().Where(w=>w.Area.Contains(button) && w.Area.Width<900 && w.Area.Height<700).Select(w=>w.H).ToList();
        var before=Marks();bool New()=>Marks().Except(before).Any();
        bool Draw(string words){Ask(words);bool ok=Until(New,15000);Check(ok,$"“{words}” puts a mark around the button");if(!ok){Photo("no-mark");Log("no mark");}return ok;}
        if(!Draw("draw a circle around the list view button"))return;
        Tells("This one shows the list","it explains the mark");Thread.Sleep(700);Photo("mark");
        garden.Front();garden.Heard="";Click(new(button.X+button.Width/2,button.Y+button.Height/2));
        Check(Until(()=>garden.Heard=="List view;",3000),"a click goes through the mark to the button: "+garden.Heard);Check(GetForegroundWindow()==garden.Window && New(),"the program stays in front and the mark stays");
        garden.Invoke(()=>SetForegroundWindow(garden.Other.Handle));Check(Until(()=>!New(),4000),"another window in front hides it");
        garden.Front();Check(Until(New,4000),"it comes back with its window");
        garden.Invoke(()=>garden.Left+=60);Check(Until(()=>!New(),4000),"it goes away when the window moves");garden.Invoke(()=>garden.Left-=60);Thread.Sleep(1500);Check(!New(),"and it doesn't come back by itself");
        if(Draw("draw a red circle around the list view button")){Ask("clear the drawings");Check(Until(()=>!New(),4000),"“clear the drawings” takes it away: “"+Words("Answer")+"”");}
        if(Draw("circle the list view button")){Tell("--stop");Check(Until(()=>!New(),4000),"Stop takes it away");}
    }

    static void Continuing(){
        WithMind();
        const string job="Get the garden list ready: use the list view and after that choose the map view";
        int turn=0;bool slow=true,again=false,away=false;var given=new ConcurrentQueue<string>();
        reply=(rules,words)=>{
            if(rules.Contains("task completion") || rules.Contains("every part"))return "{\"complete\":true,\"evidence\":\"Both views were pressed.\",\"missing\":\"\"}";
            if(!rules.Contains("You select ONE next step"))return "I can't.";
            given.Enqueue(words);int n=Interlocked.Increment(ref turn);
            string Press(string name)=>"{\"action\":\"click\",\"value\":\""+Number(words,name)+"\",\"x\":0,\"y\":0}";
            if(!garden.Heard.Contains("List view"))return Press("List view");
            if(slow){Thread.Sleep(3500);return Press("Map view");}
            if(again){again=false;return Press("List view");}
            return garden.Heard.Contains("Map view")?"{\"action\":\"done\",\"value\":\"Both views are ready.\",\"x\":0,\"y\":0}":Press("Map view");
        };
        // One step is done, then the person moves the mouse while GODVIEW thinks about the next one.
        bool TakeOver(){
            garden.Heard="";turn=0;slow=true;while(given.TryDequeue(out _)){}
            Ask(job);bool first=Until(()=>garden.Heard=="List view;",15000);if(!first){Check(false,"the first step was not done: "+garden.Heard);Photo("no-step");Log("no first step");return false;}
            if(!Until(()=>given.Count>=2,8000)){Check(false,"it did not go on to the second step");Log("no second step");return false;}
            Thread.Sleep(600);away=!away;SetCursorPos(away?500:700,away?500:620);Thread.Sleep(80);SetCursorPos(away?560:760,away?540:660); // Never back where it was.
            bool ok=Tells("continue","after the mouse moved it stops and offers to continue",9000);Thread.Sleep(3500);
            Check(garden.Heard=="List view;","nothing more was pressed: "+garden.Heard);slow=false;return ok;
        }
        if(!TakeOver())return;
        while(given.TryDequeue(out _)){}
        Ask("continue");bool done=Until(()=>garden.Heard=="List view;Map view;",15000);Thread.Sleep(1500);
        Check(done && garden.Heard=="List view;Map view;","“continue” does only the step that was left: "+garden.Heard);
        Check(given.Any(g=>g.Contains("used the PC")),"the AI is told that the person used the PC in between");if(!done){Photo("not-continued");Log("not continued");}
        Say("  it says “"+Words("Answer")+"”");
        // A finished step is not done twice, even when the AI asks for it.
        if(TakeOver()){again=true;Ask("continue");Tells("already did this","a step that was done is not repeated");Thread.Sleep(800);Check(garden.Heard=="List view;","and nothing was pressed: "+garden.Heard);}
        // Another request ends the offer.
        if(TakeOver()){Ask("what time is it");Thread.Sleep(2000);Ask("continue");Thread.Sleep(4000);Check(garden.Heard=="List view;","after another request “continue” does nothing here: "+garden.Heard+" “"+Words("Answer")+"”");}
        // Another window in front: it waits and says which one it needs.
        if(TakeOver()){
            nint other=0;garden.Invoke(()=>other=garden.Other.Handle);Ask(other,"continue");Tells("Bring it to the front","with another window in front it asks for the right one");Check(garden.Heard=="List view;","nothing was pressed there");
            Ask("continue");Check(Until(()=>garden.Heard=="List view;Map view;",15000),"back in the window it goes on: "+garden.Heard);
        }
    }

    // A question about a window behind the one in use. The window in use stays in front.
    static void Behind(){
        System.Windows.Forms.Form Paper(string title,string text,int x){System.Windows.Forms.Form f=null!;garden.Invoke(()=>{
            f=new System.Windows.Forms.Form{Text=title,StartPosition=System.Windows.Forms.FormStartPosition.Manual,Bounds=new(x,300,600,380)};
            f.Controls.Add(new System.Windows.Forms.TextBox{Multiline=true,ReadOnly=true,Dock=System.Windows.Forms.DockStyle.Fill,Text=text.Replace("\n","\r\n")});f.Show();});return f;}
        var bulbs=Paper("Bulb invoice","Garden shop\nInvoice number: 88213\nDue date: January 14, 2027\nTotal: $46.50",200);
        bool Over(nint h){bool first=false,seen=false;EnumWindows((w,_)=>{if(seen)return false;if(w==garden.Window){first=seen=true;}else if(w==h)seen=true;return true;},0);return first;}
        // GODVIEW's own box may keep the keyboard after a typed question.
        void Keeps(string what){Thread.Sleep(300);nint front=GetForegroundWindow();GetWindowThreadProcessId(front,out uint of);
            bool ok=(front==garden.Window || of==app!.Id) && ((nint[])garden.Invoke(()=>System.Windows.Forms.Application.OpenForms.Cast<System.Windows.Forms.Form>().Where(f=>f.Text.StartsWith("Bulb")).Select(f=>(nint)f.Handle).ToArray())).All(Over);
            Check(ok,what+": the window in use stays in front");if(!ok)Say("  in front: "+State());}
        Ask("what is the due date in the bulb invoice window");Tells("January 14","a date from the window behind");Keeps("the date");
        Ask("what is the total in the bulb invoice window");Tells("46.50","an amount from the window behind");Keeps("the amount");
        Ask("what is the password in the bulb invoice window");Tells("don’t read passwords","a password is never read from there");
        Ask("what is the due date in the tractor window");Tells("don’t see","a window that isn't open is said to be missing");
        var seeds=Paper("Bulb invoice for seeds","Garden shop\nDue date: February 3, 2027",900);
        Ask("what is the due date in the bulb invoice window");string which=Said("1.",9000);Say("  it says “"+which+"”");
        if(which.Contains("2.")){
            int seedsAt=which.IndexOf("for seeds")<which.LastIndexOf("Bulb invoice")?1:2;Ask(seedsAt==1?"the first one":"the second one");Tells("February 3","the answer to “which one” is followed");Keeps("the choice");
            Ask("what is the due date in the bulb invoice window");Said("1.",9000);Ask("what time is it");Thread.Sleep(1500);Ask("the second one");Thread.Sleep(2500);
            string late=Words("Answer");Check(!late.Contains("January 14") && !late.Contains("February 3"),"after another request the old list can't be answered: “"+late+"”");
        }else Check(which.Contains("January 14"),"with two that fit it asks, or takes the exact name: “"+which+"”");
        Photo("behind");garden.Invoke(()=>{bulbs.Close();seeds.Close();});
    }
}
