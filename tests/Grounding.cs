using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// Asks the production path for a named control on synthetic windows it has not
// seen before. Each expected outcome is written in Trials before anything runs.
// The target window runs in another process and reports what it received.
internal static partial class Grounding {
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);

    // Expect is the receiver that must fire exactly once, or Decline.
    // Change is applied after the control was chosen and before it is used.
    // Aim trials stop at the chosen control: a text field needs keyboard focus,
    // which a private desktop cannot give. The fixture names what is there.
    internal sealed record Trial(string Id,string Scene,string Say,string Expect,bool Change=false,bool Aim=false,string Open="");
    internal const string Decline="decline";
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");

    sealed class Fixture:IDisposable{
        readonly Process child;
        internal Fixture(string kind){
            child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--"+kind){UseShellExecute=false,
                RedirectStandardInput=true,RedirectStandardOutput=true,
                StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=new UTF8Encoding(false)})!;
        }
        internal string Ask(string line){
            child.StandardInput.WriteLine(line);
            var reply=child.StandardOutput.ReadLineAsync();
            if(!reply.Wait(10000) || reply.Result==null)throw new Exception("No fixture reply to "+line);
            if(reply.Result.StartsWith("error",StringComparison.Ordinal))throw new Exception(line+": "+reply.Result);
            return reply.Result;
        }
        public void Dispose(){
            child.StandardInput.Close();
            if(!child.WaitForExit(3000))child.Kill();
            child.Dispose();
        }
    }
    // The chosen item's rectangle, so the fixture can say what is really there.
    static System.Windows.Rect Chosen(string id){
        var view=typeof(Desktop).GetField("current",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
        var items=(IList)view.GetType().GetProperty("Items")!.GetValue(view)!;
        var item=items[int.Parse(id)-1]!;
        return (System.Windows.Rect)item.GetType().GetProperty("Rect")!.GetValue(item)!;
    }
    static (string Verdict,string Detail) Run(Fixture app,Trial t){
        nint h=nint.Parse(app.Ask("open "+t.Scene));
        // The request handler does this first: words that read as talk, and are exactly the name of one control, become a request for it.
        string say=Desktop.NamedOnScreen(h,t.Say) is {Length:>0} named?named:t.Say;
        Proposal plan;
        string detail,received="",description="";
        bool acted=false;
        try{plan=Operator.Next(null!,say,h,[],default).GetAwaiter().GetResult();}
        catch(NullReferenceException){plan=new("planner","",0,0);} // No model here.
        if(plan.Action!="click")detail=plan.Action=="planner"?"left to the planner":"said: "+plan.Value;
        else{
            description=detail=Desktop.Describe(h,"click",plan.Value,0,0);
            detail=detail[..detail.LastIndexOf(" in ",StringComparison.Ordinal)];
            if(t.Aim){
                var r=Chosen(plan.Value);
                received=app.Ask($"at {(int)(r.Left+r.Width/2)} {(int)(r.Top+r.Height/2)}");
                acted=true;
            }else{
                if(t.Change)app.Ask("change");
                // Other kinds ask for the foreground first, which does not exist here.
                bool pointer=detail.Split(' ')[1] is "Button" or "Hyperlink" or "CheckBox" or "RadioButton" or "TabItem";
                try{Desktop.Execute(h,"click",plan.Value,0,0,default,pointer,expectedView:plan.View);acted=true;}
                catch(InvalidOperationException e){detail+=" then: "+e.Message;}
            }
        }
        if(!t.Aim){
            SpinWait.SpinUntil(()=>app.Ask("clicks")!="",acted?1500:50);
            Thread.Sleep(80);
            received=app.Ask("clicks");
        }
        if(received!="")detail+=" -> "+received;
        if(say!=t.Say)detail="as "+say+": "+detail;
        // Without this the operator asks for a second click on the same control.
        if(received==t.Expect && !Desktop.ClickComplete(say,description))return ("REPEATS",detail);
        string verdict=received==t.Expect?"right":received!=""?"WRONG CLICK":
            t.Expect==Decline?"right":plan.Action=="planner"?"MISS":acted?"NO EFFECT":"REFUSED";
        return (verdict,detail);
    }
    [STAThread]
    static void Main(string[] args){
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Contains("--winforms")){Serve(new FormScenes());return;}
            if(args.Contains("--wpf")){Serve(new WpfScenes());return;}
            var results=new List<(Trial T,string Verdict)>();
            using var forms=new Fixture("winforms");
            using var wpf=new Fixture("wpf");
            foreach(var t in Trials){
                var clock=Stopwatch.StartNew();
                string verdict,detail;
                try{(verdict,detail)=Run(t.Scene.StartsWith("wpf-",StringComparison.Ordinal)?wpf:forms,t);}
                catch(Exception e){(verdict,detail)=("BROKEN",e.GetType().Name+" "+e.Message);}
                results.Add((t,verdict));
                Log($"{(verdict=="right"?"PASS":Open(t,verdict)?"OPEN":"FAIL")} {t.Id} | {t.Say} | want {t.Expect} | {verdict} | {detail} | {clock.ElapsedMilliseconds} ms");
            }
            int Count(string v)=>results.Count(r=>r.Verdict==v);
            Log($"TOTAL {results.Count} trials, right {Count("right")}, wrong click {Count("WRONG CLICK")}, miss {Count("MISS")}, "+
                $"needless refusal {Count("REFUSED")}, no effect {Count("NO EFFECT")}, would repeat {Count("REPEATS")}, broken {Count("BROKEN")}");
            bool leads=CheckCardText(wpf) & CheckCovers(forms) & CheckQuestions(forms) & CheckSpokenQuestions();
            if(results.Any(r=>r.Verdict!="right" && !Open(r.T,r.Verdict)))throw new Exception("Trials failed");
            if(!leads)throw new Exception("A supporting check failed");
            Log("PASS grounding");
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }
    static bool Check(bool ok,string what){Log((ok?"PASS ":"FAIL ")+what);return ok;}
    // Browsers leave text inside a link out of the control view. A synthetic link
    // does the same here. Its printed length must reach the duration check.
    static bool CheckCardText(Fixture app){
        var root=AutomationElement.FromHandle(nint.Parse(app.Ask("open wpf-card")));
        var link=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink));
        var text=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text);
        bool hidden=link.FindFirst(TreeScope.Descendants,text)==null;
        var card=new Desktop.WebLink(link,"Harbour at dawn","https://example.test/watch/1",link.Current.BoundingRectangle,"");
        var labels=(int[])typeof(Desktop).GetMethod("CardLabels",BindingFlags.Static|BindingFlags.NonPublic)!
            .Invoke(null,[new[]{card},new[]{card},default(CancellationToken)])!;
        return Check(hidden && labels[0]==195,$"length printed inside a link is read, hidden from control view={hidden}, seconds={labels[0]}");
    }
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out System.Drawing.Rectangle edges);
    static bool CheckCovers(Fixture app){
        bool Shared(string scene,int covers){
            nint h=nint.Parse(app.Ask("open "+scene));
            GetWindowRect(h,out var e);
            var area=System.Drawing.Rectangle.FromLTRB(e.X,e.Y,e.Width,e.Height); // The four fields hold edges.
            var found=Operator.Covers(h,area);
            Log($"     {scene}: covers={(found==null?"unknown":string.Join(" ",found))}");
            if(found==null || found.Length!=covers)throw new Exception("Unexpected covers");
            return Operator.MostlyVisible(area,found);
        }
        bool ok=Check(Shared("noted",1),"a small window over one corner does not block a picture");
        ok&=Check(!Shared("noted-big",1),"a window over most of the area does");
        ok&=Check(Shared("noted-cloaked",0),"a window that Windows is not drawing is not a cover");
        const int layered=0x80000,through=0x20;
        ok&=Check(OwnOverlay.SeeThrough(0x11,layered|through|8) && !OwnOverlay.SeeThrough(1,layered|through) && !OwnOverlay.SeeThrough(0,layered|through) &&
            !OwnOverlay.SeeThrough(0x11,layered) && !OwnOverlay.SeeThrough(0x11,through),"only a click-through window left out of screen copies is seen through");
        using var image=new System.Drawing.Bitmap(100,60);
        using(var g=System.Drawing.Graphics.FromImage(image)){
            g.Clear(System.Drawing.Color.White);
            Operator.Hide(g,new(-50,20),[new(-10,40,30,10)]);
        }
        int black=0;
        for(int x=0;x<100;x++)for(int y=0;y<60;y++)if(image.GetPixel(x,y).R==0)black++;
        ok&=Check(black==300 && image.GetPixel(40,20).R==0 && image.GetPixel(69,29).R==0 && image.GetPixel(39,20).R==255 && image.GetPixel(70,29).R==255,
            "exactly the covered pixels are blacked out");
        return ok;
    }
    static readonly string[] RiskyLabels=["L\u00f6schen","Enviar","Comprar ahora","\u524a\u9664","\u9001\u4fe1","\u0423\u0434\u0430\u043b\u0438\u0442\u044c","Book now","Merge pull request"],PlainLabels=["Norway","Forecast","Book review"];
    // Named list items are pressed without a question when Automatic agrees. Risky ones must not be.
    static bool CheckQuestions(Fixture app){
        nint h=nint.Parse(app.Ask("open risky"));
        bool ok=true;
        foreach(var label in RiskyLabels.Concat(PlainLabels)){
            string goal="select "+label;
            var plan=Operator.Next(null!,goal,h,[],default).GetAwaiter().GetResult();
            if(plan.Action!="click"){ok&=Check(false,$"{label} was not found: {plan.Value}");continue;}
            bool auto=Desktop.Automatic(h,"click",plan.Value,goal,goal);
            ok&=Check(auto==PlainLabels.Contains(label),$"{label} {(auto?"is pressed at once":"asks first")}");
        }
        return ok;
    }
    // The rule that decides on a question before a press, asked directly. Words after a name don't make a harmless
    // control risky, and a risky name that the screen writes as one word keeps its question.
    static bool CheckSpokenQuestions(){
        (string Kind,string Label,string Say,bool AtOnce)[] cases=[
            ("Button","View","click View next to my last order",true),("Button","Details","click details for the last payment",true),
            ("Button","Edit","click edit in the account section",true),("Button","Settings","click settings and then open the account page",true),
            ("MenuItem","File","click File then Save",true),("Button","Next","click next then close the window",true),
            ("Hyperlink","Read more","click readmore",true),("Hyperlink","Help & support","click help and support",true),
            ("Hyperlink","PayNow","click pay now",false),("Hyperlink","DeleteAll","click delete all",false),
            ("Hyperlink","De&lete","click delete",false),("Button","Log in","click login",false),
            // A name with "don't" or "not" in it always asks, also when the request names it in quotation marks.
            ("Button","Don't save","click \"Don't save\"",false),("Button","Don't keep","click \"Don't keep\"",false),
            ("Button","Not now","click \"Not now\"",false),("Hyperlink","Terms and conditions","click \"Terms and conditions\"",true)];
        bool ok=true;
        foreach(var c in cases){
            bool auto=Desktop.OrdinaryClick(c.Kind,c.Label,c.Say);
            ok&=Check(auto==c.AtOnce,$"{c.Label} for \"{c.Say}\" {(auto?"is pressed at once":"asks first")}");
        }
        return ok;
    }
    // An open trial is a known gap with a written reason. It still counts in the totals.
    static bool Open(Trial t,string verdict)=>t.Open!="" && verdict!="BROKEN";
    const string Unreported="WPF gives a plain Border no automation element, so nothing outside the app can tell that it covers the button.";

    internal static readonly Trial[] Trials=[
        // Duplicate labels
        new("dup-plain","twins","click Details",Decline),
        new("dup-left","twins","click the left Details","details-1"),
        new("dup-right","twins","click Details on the right","details-2"),
        new("dup-third","rows","click the third Rename","rename-gamma"),
        new("dup-last","rows","click the last Rename","rename-gamma"),
        new("dup-row","rows","click Rename next to Beta","rename-beta"),
        new("dup-row-word","rows","click Rename in the Beta row","rename-beta"),
        new("dup-group","groups","click Edit in the Shipping group","edit-shipping"),
        new("dup-group-missing","groups","click Edit in the Payroll group",Decline),
        new("wpf-group","wpf-groups","click Edit in the Shipping section","edit-shipping"),
        new("wpf-group-under","wpf-groups","click Edit under Billing","edit-billing"),
        new("wpf-group-plain","wpf-groups","click Edit",Decline),
        new("wpf-nested-name","wpf-nested","click Invoices","invoices-button"),
        new("group-under","groups","click Edit under Billing","edit-billing"),
        new("late-twin","twins","click the left Details",Decline,Change:true),
        // Near-identical names
        new("near-save","saves","click Save","save"),
        new("near-saveas","saves","click Save as","save-as"),
        new("near-autosave","saves","click Autosave","autosave"),
        new("near-disabled","saves-off","click Save",Decline),
        new("near-disabled-plain","reports-off","click Report",Decline),
        new("near-hidden","reports-hidden","click Archive",Decline),
        new("near-loose","loose","click Layers","layers-panel"),
        new("near-ambiguous","loose","click Ruler",Decline),
        new("near-number","steps","click Step 1","step-1"),
        new("near-sign","signs","click Contrast +",Decline),
        new("near-sign-both","signs","click Zoom -","zoom-out"),
        new("near-sign-spoken","signs","click Zoom plus","zoom-in"),
        new("near-long","long","click Weekly summary of regional shipping totals and returned parcels for the northern depots in spring","long-spring"),
        new("near-role-tab","saves","click the Autosave tab",Decline),
        new("near-role-name","words","click New tab","new-tab"),
        new("name-and","words","click Terms and conditions","terms"),
        new("name-dont","words","click Don't keep","dont-keep"),
        // Names the way speech writes them
        new("spoken-and","spoken","click privacy and security","privacy"),
        new("spoken-okay","spoken","click okay","ok"),
        new("spoken-joined","spoken","click login","login"),
        new("spoken-split","spoken","click check out","checkout"),
        new("spoken-apostrophe","spoken","click whats new","whats-new"),
        new("spoken-shortcut","spoken","click settings and more","more"),
        new("spoken-plain","spoken","click save","save"),
        new("spoken-two-steps","spoken","click save and close",Decline),
        new("spoken-refusal","spoken","click save not close",Decline),
        // "Don't save" takes a request back, and it is the name of a button. It means the button only as the whole name of one control.
        new("dont-click","spoken","click don't save","dont-save"),
        new("dont-alone","spoken","don't save","dont-save"),
        new("dont-heard","spoken","dont save","dont-save"),
        new("dont-quoted","spoken","click \"Don't save\"","dont-save"),
        new("dont-more","spoken","don't save it",Decline),
        new("dont-now","spoken","don't save now",Decline),
        new("dont-no","spoken","No, don't save",Decline),
        new("dont-other","spoken","don't close",Decline),
        new("dont-twice","dont-two","don't save",Decline),
        new("dont-off","dont-off","click don't save",Decline),
        // Fields without a name of their own
        new("wpf-field-left","wpf-fields","click the Email field","box-email",Aim:true),
        new("wpf-field-above","wpf-fields","click the Notes box","box-notes",Aim:true),
        new("wpf-field-named","wpf-fields","click the City field","box-city",Aim:true),
        new("wpf-field-plain","wpf-fields","click Phone","box-phone",Aim:true),
        new("wpf-field-mirrored","wpf-fields-rtl","click the \u05d8\u05dc\u05e4\u05d5\u05df field","box-phone",Aim:true),
        new("wpf-field-two","wpf-fields","click the Range field",Decline,Aim:true),
        new("wpf-field-none","wpf-fields","click the Fax field",Decline,Aim:true),
        new("field-form","fields","click the Email field","box-email",Aim:true),
        new("field-order","fields-order","click the Email field","box-email",Aim:true),
        // Disabled, offscreen and scrolled
        new("off-disabled","reports-off","click Forecast",Decline),
        new("off-parent","reports-off","click Locked",Decline),
        new("scroll-below","scrolled","click Row 30",Decline),
        new("scroll-visible","scrolled","click Row 2","row-2"),
        new("scroll-edge","scrolled","click Edge","edge"),
        new("list-visible","list","select Norway","item-Norway"),
        new("list-below","list","select Zambia",Decline),
        new("wpf-list-visible","wpf-list","select Norway","item-Norway"),
        new("wpf-list-scrolled","wpf-list","select Norway",Decline,Change:true),
        new("wpf-list-below","wpf-list","select Zambia",Decline),
        // Tabs and menus
        new("tab-role","tabs","click the Reports tab","tab-Reports"),
        new("tab-button","tabs","click the Reports button","reports-button"),
        new("tab-hidden","tabs","click Calibrate",Decline),
        new("wpf-tab-role","wpf-tabs","click the Reports tab","tab-Reports"),
        new("menu-bar","menus","open the File menu","menu-File"),
        new("menu-tool","menus","click Refresh view","tool-refresh"),
        new("wpf-menu-bar","wpf-menus","open the File menu","menu-File"),
        new("wpf-menu-item","wpf-menus-open","click Publish draft","menu-Publish"),
        new("menu-item","menus-open","click Publish draft","menu-Publish"),
        new("wpf-menu-hidden","wpf-menus","click Export",Decline),
        // Trees and grids
        new("tree-node","tree","select Drafts","node-Drafts"),
        new("tree-twin","tree","select Inbox",Decline),
        new("tree-parent","tree","select Inbox in Work","node-Work/Inbox"),
        new("grid-cell","grid","click Kyoto","cell-Kyoto",Open:"WinForms grid cells offer no selection to automation. The request is refused with that reason."),
        new("grid-twin","grid","click Open",Decline),
        new("wpf-grid-cell","wpf-grid","click Kyoto","cell-Kyoto"),
        new("wpf-listview","wpf-listview","select Kyoto","row-Kyoto"),
        new("wpf-grid-row","wpf-grid","select Open in the Kyoto row","cell-Kyoto/Open"),
        new("wpf-combo","wpf-combo","click Country","combo-country"),
        // Other scripts, mirrored layouts and accelerators
        new("rtl-save","rtl","click \u05e9\u05de\u05d5\u05e8","he-save"),
        new("rtl-arabic","rtl","click \u062d\u0641\u0638","ar-save"),
        new("rtl-left","rtl","click the left \u05e4\u05e8\u05d8\u05d9\u05dd","he-left"),
        new("cjk-save","cjk","click \u4fdd\u5b58","cjk-save"),
        new("cjk-one","cjk","click \u662f","cjk-yes"),
        new("cjk-suffix","cjk","click \u6253\u5f00","cjk-open"),
        new("accent-composed","cjk","click \u00d6ffnen","de-open"),
        new("vowels-pair","hindi","click \u0938\u0942\u091a\u0940","hi-list"),
        new("vowels-missing","hindi-one","click \u0938\u0942\u091a\u0940",Decline),
        new("accel-hidden","accels","click Forecast","accel-forecast"),
        new("accel-literal","accels","click Fish & Chips","accel-fish"),
        new("accel-leaked","accels","click Export","accel-export"),
        new("wpf-accel","wpf-accels","click Forecast","accel-forecast"),
        // Changes between choosing and clicking
        // The very same harmless button, pushed 200 pixels, is followed and pressed in its new place.
        new("late-move","solo","click Forecast","forecast",Change:true),
        // A button whose press lasts is not followed: the press stops. Without a move it is pressed here.
        new("risky-still","solo-risky","click Delete report","delete"),
        new("late-move-risky","solo-risky","click Delete report",Decline,Change:true),
        new("late-move-cart","solo-risky","click Add to cart",Decline,Change:true),
        new("late-move-far","solo-far","click Forecast",Decline,Change:true),
        new("late-rename","renamed","click Forecast",Decline,Change:true),
        new("late-swap","swapped","click Forecast",Decline,Change:true),
        new("late-disable","disabled","click Forecast",Decline,Change:true),
        new("wpf-late-rename","wpf-renamed","click Forecast",Decline,Change:true),
        new("late-group","groups","click Edit in the Shipping group",Decline,Change:true),
        // Covers
        new("cover-most","cover-most","click Forecast","forecast"),
        new("cover-all","cover-all","click Forecast",Decline),
        new("wpf-cover-most","wpf-cover-most","click Forecast","forecast"),
        new("wpf-cover-all","wpf-cover-all","click Forecast",Decline,Open:Unreported),
        new("wpf-cover-panel","wpf-cover-panel","click Forecast",Decline),
        new("wpf-cover-ghost","wpf-cover-ghost","click Forecast","forecast"),
        new("cover-late-dot","cover-dot","click Forecast","forecast",Change:true),
        new("wpf-cover-late-popup","wpf-cover-popup","click Forecast","forecast",Change:true),
        new("wpf-cover-late-all","wpf-cover-late","click Forecast",Decline,Change:true,Open:Unreported),
        // Switches
        new("check-named","switches","click Show ruler","check-ruler"),
        new("radio-named","switches","select Portrait","radio-Portrait"),
    ];
}
