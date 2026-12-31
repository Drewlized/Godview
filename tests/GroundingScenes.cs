using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Automation=System.Windows.Automation.AutomationProperties;
using Forms=System.Windows.Forms;
using Media=System.Windows.Media;
using Wpf=System.Windows.Controls;

namespace DrewOrbit;

// The windows used by Grounding.cs. They know nothing about the expected outcome.
internal static partial class Grounding {
    interface IScenes{
        void Run(Action ready);
        void Post(Action work);
        nint Open(string scene);
        void Change();
        string At(int x,int y);
        string Clicks();
    }
    static void Serve(IScenes scenes){
        Console.InputEncoding=Console.OutputEncoding=new UTF8Encoding(false);
        var input=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false));
        var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true};
        scenes.Run(()=>new Thread(()=>{
            while(input.ReadLine() is {} line){
                var parts=line.Split(' ');
                string reply="";
                scenes.Post(()=>{
                    try{
                        reply=parts[0] switch{
                            "open"=>scenes.Open(parts[1]).ToString(),
                            "at"=>scenes.At(int.Parse(parts[1]),int.Parse(parts[2])),
                            "clicks"=>scenes.Clicks(),
                            "change"=>Changed(),
                            _=>throw new Exception("Unknown request")
                        };
                    }catch(Exception e){reply="error "+e.Message.ReplaceLineEndings(" ");}
                });
                // Let layout, painting and automation settle before the parent looks.
                scenes.Post(()=>{});
                if(parts[0] is "open" or "change"){Thread.Sleep(60);scenes.Post(()=>{});}
                output.WriteLine(reply);
            }
            Environment.Exit(0);
        }){IsBackground=true}.Start());
        string Changed(){scenes.Change();return "ok";}
    }

    sealed class FormScenes:IScenes{
        readonly List<string> clicks=new();
        readonly Forms.Control host=new();
        Forms.Form form=null!;
        Forms.Form? note;
        Forms.ContextMenuStrip? menu;
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint h,int field,ref int value,int size);
        Action change=()=>{};
        bool live;
        void Hit(string id){if(live)clicks.Add(id);}
        public void Run(Action ready){
            _=host.Handle;
            host.BeginInvoke(ready);
            Forms.Application.Run();
        }
        public void Post(Action work)=>host.Invoke(work);
        public string Clicks()=>string.Join(",",clicks);
        public void Change()=>change();
        public string At(int x,int y){
            Forms.Control c=form;
            while(c.GetChildAtPoint(c.PointToClient(new Point(x,y)),Forms.GetChildAtPointSkip.Invisible) is {} inner)c=inner;
            return c.Name;
        }
        Forms.Button Button(string id,string text,int x,int y,int w=130,int h=40,Forms.Control? parent=null){
            var b=new Forms.Button{Name=id,Text=text,Bounds=new(x,y,w,h)};
            b.Click+=(_,_)=>Hit(id);
            (parent??form).Controls.Add(b);
            return b;
        }
        Forms.Label Label(string text,int x,int y,int w=90,Forms.Control? parent=null){
            var l=new Forms.Label{Text=text,Bounds=new(x,y,w,24),Name="label-"+text};
            (parent??form).Controls.Add(l);
            return l;
        }
        Forms.TextBox Box(string id,int x,int y){
            var b=new Forms.TextBox{Name=id,Bounds=new(x,y,180,24)};
            form.Controls.Add(b);
            return b;
        }
        public nint Open(string scene){
            live=false;clicks.Clear();change=()=>{};
            // Disposing a window that automation has read stalls for two seconds.
            form?.Hide();note?.Hide();menu?.Close();
            form=new Forms.Form{Text="Unfamiliar "+scene,Location=new(60,60),ClientSize=new(700,420),
                StartPosition=Forms.FormStartPosition.Manual,AutoScaleMode=Forms.AutoScaleMode.None};
            Build(scene);
            form.Show();form.Update();
            Forms.Application.DoEvents();
            live=true;
            return form.Handle;
        }
        void Build(string scene){
            switch(scene){
                case "twins":
                    Button("details-1","Details",220,40);Button("details-2","Details",420,40);
                    change=()=>{Button("details-0","Details",20,40);form.Refresh();};
                    break;
                case "rows":
                    foreach(var (n,i) in new[]{"Alpha","Beta","Gamma"}.Select((n,i)=>(n,i))){
                        Label(n,30,46+i*60);Button("rename-"+n.ToLowerInvariant(),"Rename",160,40+i*60);
                    }
                    break;
                case "groups":
                    foreach(var (n,i) in new[]{"Billing","Shipping"}.Select((n,i)=>(n,i))){
                        var g=new Forms.GroupBox{Text=n,Bounds=new(20+i*330,20,310,150)};
                        form.Controls.Add(g);
                        Button("edit-"+n.ToLowerInvariant(),"Edit",30,50,parent:g);
                    }
                    var titled=form.Controls.OfType<Forms.GroupBox>().ToArray();
                    change=()=>{(titled[0].Text,titled[1].Text)=(titled[1].Text,titled[0].Text);form.Refresh();};
                    break;
                case "saves":
                    Button("save-as","Save as",20,40);Button("autosave","Autosave",170,40);Button("save","Save",320,40);
                    break;
                case "saves-off":
                    Button("save-as","Save as",20,40);Button("save","Save",320,40).Enabled=false;
                    break;
                case "reports-off":
                    Button("report-history","Report history",20,40);Button("report","Report",220,40).Enabled=false;
                    Button("forecast","Forecast",420,40).Enabled=false;
                    var locked=new Forms.GroupBox{Text="Closed area",Bounds=new(20,120,300,120),Enabled=false};
                    form.Controls.Add(locked);Button("locked","Locked",20,40,parent:locked);
                    break;
                case "reports-hidden":
                    Button("archive-options","Archive options",20,40);
                    var hidden=Panel(20,120,300,120);
                    Button("archive","Archive",10,600,parent:hidden);
                    break;
                case "loose":
                    Button("layers-panel","Layers panel",20,40);
                    Button("ruler-marks","Ruler marks",220,40);Button("ruler-units","Ruler units",420,40);
                    break;
                case "steps":
                    Button("step-10","Step 10",20,40);Button("step-1","Step 1",220,40);Button("step-12","Step 12",420,40);
                    break;
                case "signs":
                    Button("contrast-down","Contrast -",20,40);Button("contrast-up","Contrast +",220,40).Enabled=false;
                    Button("zoom-in","Zoom +",20,120);Button("zoom-out","Zoom -",220,120);
                    break;
                case "long":
                    foreach(var (n,i) in new[]{"autumn","spring"}.Select((n,i)=>(n,i)))
                        Button("long-"+n,"Weekly summary of regional shipping totals and returned parcels for the northern depots in "+n,20,40+i*80,640,50);
                    break;
                case "words":
                    Button("terms","Terms and conditions",20,40,200);Button("dont-keep","Don't keep",240,40);Button("keep","Keep",400,40);
                    Button("new-tab","New tab",20,120);
                    break;
                case "spoken":
                    // Names as the screen prints them. The requests arrive the way speech writes them.
                    Button("privacy","Privacy && security",20,40,200);Button("ok","OK",240,40);Button("login","Log in",400,40);
                    Button("checkout","Checkout",20,120);Button("dont-save","Don't save",180,120);Button("save","Save",340,120);Button("close","Close",500,120);
                    Button("more","Settings and more (Alt+F)",20,200,260);Button("got-it","Okay, got it",300,200,160);Button("whats-new","What's new",480,200);
                    break;
                case "dont-two":
                    // The same name twice: not sure which one is meant.
                    Button("dont-a","Don't save",20,40);Button("dont-b","Don't save",180,40);Button("cancel","Cancel",340,40);
                    break;
                case "dont-off":
                    Button("dont-save","Don't save",20,40).Enabled=false;Button("save","Save",180,40);Button("cancel","Cancel",340,40);
                    break;
                case "fields":
                    Label("Email",20,40);Box("box-email",120,36);Label("Phone",20,90);Box("box-phone",120,86);
                    break;
                case "fields-order":
                    // Added out of order, so the inherited names point at the wrong boxes.
                    Label("Phone",20,90);Label("Email",20,40);Box("box-phone",120,86);Box("box-email",120,36);
                    break;
                case "scrolled":
                    var panel=Panel(20,20,300,200);
                    for(int i=1;i<=40;i++)Button("row-"+i,"Row "+i,10,i*50-45,150,36,panel);
                    // Only the top third of this one is inside the visible part.
                    Button("edge","Edge",170,186,90,42,panel);
                    break;
                case "list":
                    var list=new Forms.ListBox{Name="countries",Bounds=new(20,20,220,150)};
                    list.Items.AddRange(["Chile","Norway","Peru","Spain","Togo","Ghana","Kenya","Laos","Mali","Nepal","Oman","Qatar","Samoa","Tonga","Yemen","Zambia"]);
                    list.SelectedIndexChanged+=(_,_)=>Hit("item-"+list.SelectedItem);
                    form.Controls.Add(list);
                    break;
                case "risky":
                    var risky=new Forms.ListBox{Name="choices",Bounds=new(20,20,260,190)};
                    risky.Items.AddRange(RiskyLabels);risky.Items.AddRange(PlainLabels);
                    risky.SelectedIndexChanged+=(_,_)=>Hit("item-"+risky.SelectedItem);
                    form.Controls.Add(risky);
                    break;
                case "tabs":
                    var tabs=new Forms.TabControl{Bounds=new(20,20,400,200)};
                    foreach(var n in new[]{"Overview","Reports"})tabs.TabPages.Add(n);
                    Button("calibrate","Calibrate",20,40,parent:tabs.TabPages[1]);
                    tabs.SelectedIndexChanged+=(_,_)=>Hit("tab-"+tabs.SelectedTab!.Text);
                    form.Controls.Add(tabs);
                    Button("reports-button","Reports",480,40);
                    break;
                case "menus":case "menus-open":
                    var bar=new Forms.MenuStrip();
                    var file=new Forms.ToolStripMenuItem("&File");
                    file.DropDownItems.Add("&Export").Click+=(_,_)=>Hit("menu-Export");
                    file.DropDownOpening+=(_,_)=>Hit("menu-File");
                    bar.Items.Add(file);bar.Items.Add(new Forms.ToolStripMenuItem("&View"));
                    var tools=new Forms.ToolStrip();
                    var refresh=new Forms.ToolStripButton("Refresh view");
                    refresh.Click+=(_,_)=>Hit("tool-refresh");
                    tools.Items.Add(refresh);
                    form.Controls.Add(tools);form.Controls.Add(bar);form.MainMenuStrip=bar;
                    if(scene=="menus-open"){
                        var side=menu=new(){AutoClose=false};
                        side.Items.Add("&Publish draft").Click+=(_,_)=>Hit("menu-Publish");
                        form.Shown+=(_,_)=>side.Show(form,new Point(200,150));
                    }
                    break;
                case "tree":
                    var tree=new Forms.TreeView{Bounds=new(20,20,260,240)};
                    foreach(var n in new[]{"Home","Work"})tree.Nodes.Add(n).Nodes.Add("Inbox");
                    tree.Nodes[1].Nodes.Add("Drafts");
                    tree.ExpandAll();
                    tree.AfterSelect+=(_,e)=>Hit("node-"+(e.Node!.Text=="Inbox"?e.Node.Parent!.Text+"/":"")+e.Node.Text);
                    form.Controls.Add(tree);
                    break;
                case "grid":
                    var grid=new Forms.DataGridView{Bounds=new(20,20,420,200),AllowUserToAddRows=false,ReadOnly=true};
                    grid.Columns.Add("city","City");grid.Columns.Add("state","State");
                    grid.Rows.Add("Oslo","Open");grid.Rows.Add("Kyoto","Open");grid.Rows.Add("Lima","Closed");
                    form.Shown+=(_,_)=>grid.ClearSelection();
                    grid.SelectionChanged+=(_,_)=>{
                        if(grid.SelectedCells.Count==1)Hit("cell-"+grid.SelectedCells[0].Value);
                    };
                    form.Controls.Add(grid);
                    break;
                case "rtl":
                    form.RightToLeft=Forms.RightToLeft.Yes;form.RightToLeftLayout=true;
                    Button("he-save-as","\u05e9\u05de\u05d5\u05e8 \u05d1\u05e9\u05dd",20,40);Button("he-save","\u05e9\u05de\u05d5\u05e8",220,40);
                    Button("ar-save-as","\u062d\u0641\u0638 \u0628\u0627\u0633\u0645",20,120);Button("ar-save","\u062d\u0641\u0638",220,120);
                    // A mirrored form lays x out from the right edge.
                    Button("he-right","\u05e4\u05e8\u05d8\u05d9\u05dd",20,200);Button("he-left","\u05e4\u05e8\u05d8\u05d9\u05dd",420,200);
                    break;
                case "cjk":
                    Button("cjk-save-as","\u53e6\u5b58\u4e3a",20,40);Button("cjk-save","\u4fdd\u5b58",220,40);
                    Button("cjk-yes","\u662f",20,120);Button("cjk-no","\u5426",220,120);
                    // Chinese and Japanese menus print the access key after the name.
                    Button("cjk-open","\u6253\u5f00(&O)...",20,200);
                    // The same letter written as O followed by a combining mark.
                    Button("de-open","O\u0308ffnen",220,200);
                    break;
                case "hindi":case "hindi-one":
                    Button("hi-think","\u0938\u094b\u091a",20,40);
                    if(scene=="hindi")Button("hi-list","\u0938\u0942\u091a\u0940",220,40);
                    break;
                case "accels":
                    Button("accel-forecast","Fore&cast",20,40);Button("accel-fish","Fish && Chips",220,40);
                    // Some apps publish the raw caption, mark included.
                    Button("accel-export","E&xport",420,40).AccessibleName="E&xport";
                    break;
                case "noted":case "noted-big":case "noted-cloaked":
                    note=new Forms.Form{FormBorderStyle=Forms.FormBorderStyle.None,ShowInTaskbar=false,TopMost=true,StartPosition=Forms.FormStartPosition.Manual,
                        Bounds=scene=="noted"?new(700,460,60,40):new(80,80,600,400)};
                    if(scene=="noted-cloaked"){int on=1;if(DwmSetWindowAttribute(note.Handle,13,ref on,4)!=0)throw new Exception("Could not cloak");}
                    form.Shown+=(_,_)=>note.Show();
                    break;
                case "solo":
                    var moving=Button("forecast","Forecast",20,40);
                    Button("other","Radar",420,40);
                    change=()=>{moving.Left+=200;form.Refresh();};
                    break;
                case "solo-risky":
                    var lasting=Button("delete","Delete report",20,40);
                    var adding=Button("cart","Add to cart",20,100);
                    Button("other","Radar",420,40);
                    change=()=>{lasting.Left+=200;adding.Left+=200;form.Refresh();};
                    break;
                case "solo-far":
                    // Further than a page pushes a control.
                    var jumping=Button("forecast","Forecast",20,40);
                    Button("other","Radar",420,40);
                    change=()=>{jumping.Top+=320;form.Refresh();};
                    break;
                case "renamed":
                    var renamed=Button("forecast","Forecast",20,40);
                    change=()=>{renamed.Text="Dismiss";form.Refresh();};
                    break;
                case "swapped":
                    var one=Button("forecast","Forecast",20,40);var two=Button("other","Radar",220,40);
                    change=()=>{(one.Text,two.Text)=(two.Text,one.Text);form.Refresh();};
                    break;
                case "disabled":
                    var off=Button("forecast","Forecast",20,40);
                    change=()=>{off.Enabled=false;form.Refresh();};
                    break;
                case "cover-most":
                    Button("forecast","Forecast",20,40,200,60);
                    Cover(40,30,300,90);
                    break;
                case "cover-all":
                    Button("forecast","Forecast",20,40,200,60);
                    Cover(10,30,300,90);
                    break;
                case "cover-dot":
                    Button("forecast","Forecast",20,40,200,60);
                    change=()=>{Cover(105,58,30,22);form.Refresh();};
                    break;
                case "switches":
                    var ruler=new Forms.CheckBox{Text="Show ruler",Bounds=new(20,40,160,30)};
                    ruler.CheckedChanged+=(_,_)=>Hit("check-ruler");
                    form.Controls.Add(ruler);
                    foreach(var (n,i) in new[]{"Landscape","Portrait"}.Select((n,i)=>(n,i))){
                        var r=new Forms.RadioButton{Text=n,Checked=i==0,Bounds=new(20+i*160,100,150,30)};
                        r.CheckedChanged+=(_,_)=>{if(r.Checked)Hit("radio-"+n);};
                        form.Controls.Add(r);
                    }
                    break;
                default:throw new Exception("No scene "+scene);
            }
        }
        Forms.Panel Panel(int x,int y,int w,int h){
            var p=new Forms.Panel{Bounds=new(x,y,w,h),AutoScroll=true};
            form.Controls.Add(p);
            return p;
        }
        void Cover(int x,int y,int w,int h){
            var c=new Forms.Label{Text="Offer",Bounds=new(x,y,w,h),BackColor=Color.Gold};
            c.Click+=(_,_)=>Hit("cover");
            form.Controls.Add(c);
            c.BringToFront();
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern nint SetOwner(nint window,int field,nint owner);
    // A link with printed text that only the raw automation view contains.
    sealed class Card:Wpf.Border{
        internal Card(){Background=Media.Brushes.Navy;Child=new Printed{Text="3:15",Foreground=Media.Brushes.White,Width=60,Height=20};}
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()=>new Peer(this);
        sealed class Peer(Card card):System.Windows.Automation.Peers.FrameworkElementAutomationPeer(card){
            protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore()=>System.Windows.Automation.Peers.AutomationControlType.Hyperlink;
            protected override string GetNameCore()=>"Harbour at dawn";
            protected override bool IsControlElementCore()=>true;
        }
    }
    sealed class Printed:Wpf.TextBlock{
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()=>new Peer(this);
        sealed class Peer(Printed text):System.Windows.Automation.Peers.TextBlockAutomationPeer(text){
            protected override bool IsControlElementCore()=>false;
        }
    }
    sealed class WpfScenes:IScenes{
        readonly List<string> clicks=new();
        System.Windows.Window window=null!;
        System.Windows.Application app=null!;
        Wpf.Canvas canvas=null!;
        Action change=()=>{},shown=()=>{};
        bool live;
        void Hit(string id){if(live)clicks.Add(id);}
        public void Run(Action ready){
            app=new(){ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
            app.Startup+=(_,_)=>ready();
            app.Run();
        }
        public void Post(Action work){
            app.Dispatcher.Invoke(work);
            app.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
        }
        public string Clicks()=>string.Join(",",clicks);
        public void Change(){change();window.UpdateLayout();}
        public string At(int x,int y){
            var hit=window.InputHitTest(window.PointFromScreen(new(x,y))) as System.Windows.DependencyObject;
            for(;hit!=null;hit=Media.VisualTreeHelper.GetParent(hit))
                if(hit is System.Windows.FrameworkElement{Tag:string id})return id;
            return "";
        }
        T Put<T>(T e,double x,double y,double w=130,double h=40) where T:System.Windows.FrameworkElement{
            e.Width=w;e.Height=h;
            Wpf.Canvas.SetLeft(e,x);Wpf.Canvas.SetTop(e,y);
            canvas.Children.Add(e);
            return e;
        }
        Wpf.Button Make(string id,object content){
            var b=new Wpf.Button{Content=content,Tag=id};
            b.Click+=(_,e)=>{Hit(id);e.Handled=true;};
            return b;
        }
        void Text(string text,double x,double y)=>Put(new Wpf.TextBlock{Text=text},x,y,90,24);
        void Field(string id,double x,double y,double w=180)=>Put(new Wpf.TextBox{Tag=id},x,y,w,26);
        public nint Open(string scene){
            live=false;clicks.Clear();change=shown=()=>{};
            window?.Close();
            canvas=new();
            window=new(){Title="Unfamiliar "+scene,Width=720,Height=460,Left=60,Top=60,Content=canvas,ShowActivated=false};
            Build(scene);
            window.Show();window.UpdateLayout();
            shown();
            window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.Loaded);
            live=true;
            return new System.Windows.Interop.WindowInteropHelper(window).Handle;
        }
        sealed record City(string Name,string State);
        static readonly City[] cities=[new("Oslo","Open"),new("Kyoto","Open"),new("Lima","Closed")];
        void Build(string scene){
            switch(scene){
                case "wpf-groups":
                    foreach(var (n,i) in new[]{"Billing","Shipping"}.Select((n,i)=>(n,i)))
                        Put(new Wpf.GroupBox{Header=n,Content=Make("edit-"+n.ToLowerInvariant(),"Edit")},20+i*330,20,300,120);
                    break;
                case "wpf-nested":
                    var outer=new Wpf.ListBox();
                    foreach(var n in new[]{"Invoices","Receipts"}){
                        var item=new Wpf.ListBoxItem{Content=Make(n.ToLowerInvariant()+"-button",n),Tag=n.ToLowerInvariant()+"-row"};
                        Automation.SetName(item,n);
                        item.Selected+=(_,_)=>Hit(n.ToLowerInvariant()+"-row");
                        outer.Items.Add(item);
                    }
                    Put(outer,20,20,240,120);
                    break;
                case "wpf-fields":
                    Text("Email",20,24);Field("box-email",120,20);
                    Text("Phone",20,74);Field("box-phone",120,70);
                    Text("Notes",380,20);Field("box-notes",380,44);
                    Field("box-city",120,120);Automation.SetName(canvas.Children[^1],"City");
                    // One caption and two boxes on its row: there is no single answer.
                    Text("Range",20,204);Field("box-from",120,200,80);Field("box-to",210,200,80);
                    break;
                case "wpf-fields-rtl":
                    // Mirrored form in two columns: each caption is to the right of its box.
                    Text("\u05e9\u05dd",560,24);Field("box-name",370,20);
                    Text("\u05d8\u05dc\u05e4\u05d5\u05df",250,24);Field("box-phone",60,20);
                    break;
                case "wpf-combo":
                    var combo=Put(new Wpf.ComboBox{Tag="combo-country"},120,20,180,26);
                    Automation.SetName(combo,"Country");
                    combo.Items.Add("Chile");combo.Items.Add("Norway");
                    combo.DropDownOpened+=(_,_)=>Hit("combo-country");
                    break;
                case "wpf-list":
                    var list=new Wpf.ListBox{Tag="countries"};
                    foreach(var n in new[]{"Chile","Norway","Peru","Spain","Togo"}.Concat(Enumerable.Range(1,60).Select(i=>"Place "+i)).Append("Zambia"))list.Items.Add(n);
                    Wpf.VirtualizingPanel.SetVirtualizationMode(list,Wpf.VirtualizationMode.Recycling);
                    list.SelectionChanged+=(_,_)=>Hit("item-"+list.SelectedItem);
                    Put(list,20,20,220,150);
                    change=()=>list.ScrollIntoView("Place 40");
                    break;
                case "wpf-tabs":
                    var tabs=new Wpf.TabControl();
                    foreach(var n in new[]{"Overview","Reports"})tabs.Items.Add(new Wpf.TabItem{Header=n,Content=new Wpf.TextBlock{Text=n+" page"}});
                    tabs.SelectionChanged+=(_,_)=>Hit("tab-"+((Wpf.TabItem)tabs.SelectedItem).Header);
                    Put(tabs,20,20,400,200);
                    Put(Make("reports-button","Reports"),480,40);
                    break;
                case "wpf-menus":case "wpf-menus-open":
                    var menu=new Wpf.Menu();
                    var file=new Wpf.MenuItem{Header="_File"};
                    var export=new Wpf.MenuItem{Header="_Export"};
                    export.Click+=(_,_)=>Hit("menu-Export");
                    file.SubmenuOpened+=(_,_)=>Hit("menu-File");
                    file.Items.Add(export);menu.Items.Add(file);menu.Items.Add(new Wpf.MenuItem{Header="_View"});
                    Put(menu,0,0,700,26);
                    if(scene=="wpf-menus-open"){
                        // A bar menu closes at once without a foreground window. This one stays.
                        var side=new Wpf.ContextMenu{StaysOpen=true,PlacementTarget=canvas,Placement=Wpf.Primitives.PlacementMode.Center};
                        var item=new Wpf.MenuItem{Header="_Publish draft"};
                        item.Click+=(_,_)=>Hit("menu-Publish");
                        side.Items.Add(item);canvas.ContextMenu=side;
                        shown=()=>{
                            side.IsOpen=true;
                            // WPF makes the app window own the menu, but only in the foreground.
                            SetOwner(((System.Windows.Interop.HwndSource)System.Windows.PresentationSource.FromVisual(side)).Handle,-8,
                                new System.Windows.Interop.WindowInteropHelper(window).Handle);
                        };
                        window.Closed+=(_,_)=>side.IsOpen=false;
                    }
                    break;
                case "wpf-grid":
                    var grid=new Wpf.DataGrid{IsReadOnly=true,SelectionUnit=Wpf.DataGridSelectionUnit.Cell,ItemsSource=cities};
                    grid.SelectedCellsChanged+=(_,_)=>{
                        if(grid.SelectedCells.Count==1)Hit("cell-"+((string)grid.SelectedCells[0].Column.Header=="Name"?
                            ((City)grid.SelectedCells[0].Item).Name:((City)grid.SelectedCells[0].Item).Name+"/"+((City)grid.SelectedCells[0].Item).State));
                    };
                    Put(grid,20,20,420,200);
                    break;
                case "wpf-listview":
                    var columns=new Wpf.GridView();
                    foreach(var n in new[]{"Name","State"})columns.Columns.Add(new(){Header=n,Width=160,DisplayMemberBinding=new System.Windows.Data.Binding(n)});
                    var view=new Wpf.ListView{View=columns,ItemsSource=cities};
                    view.SelectionChanged+=(_,_)=>Hit("row-"+((City)view.SelectedItem).Name);
                    Put(view,20,20,420,200);
                    break;
                case "wpf-card":Put(new Card(),20,20,240,160);break;
                case "wpf-accels":
                    Put(Make("accel-forecast","_Forecast"),20,20);Put(Make("accel-radar","_Radar"),220,20);
                    break;
                case "wpf-renamed":
                    var renamed=Put(Make("forecast","Forecast"),20,20);
                    change=()=>renamed.Content="Dismiss";
                    break;
                case "wpf-cover-most":Covered(40,10,300,90,true);break;
                case "wpf-cover-all":Covered(10,10,300,90,true);break;
                case "wpf-cover-panel":
                    Put(Make("forecast","Forecast"),20,20,200,60);
                    Put(new Wpf.UserControl{Background=Media.Brushes.Gold,Content=Make("cover","Allow")},10,10,300,90);
                    break;
                case "wpf-cover-ghost":Covered(10,10,300,90,false);break;
                case "wpf-cover-late":
                    Put(Make("forecast","Forecast"),20,20,200,60);
                    change=()=>Cover(10,10,300,90,true);
                    break;
                case "wpf-cover-popup":
                    var under=Put(Make("forecast","Forecast"),20,20,200,60);
                    var note=new Wpf.Border{Background=Media.Brushes.Gold,Width=30,Height=20};
                    note.MouseLeftButtonUp+=(_,_)=>Hit("cover");
                    var popup=new Wpf.Primitives.Popup{PlacementTarget=under,Placement=Wpf.Primitives.PlacementMode.Center,Child=note,StaysOpen=true};
                    canvas.Children.Add(popup);
                    change=()=>popup.IsOpen=true;
                    window.Closed+=(_,_)=>popup.IsOpen=false;
                    break;
                default:throw new Exception("No scene "+scene);
            }
        }
        void Covered(double x,double y,double w,double h,bool solid){
            Put(Make("forecast","Forecast"),20,20,200,60);
            Cover(x,y,w,h,solid);
        }
        void Cover(double x,double y,double w,double h,bool solid){
            var c=Put(new Wpf.Border{Background=Media.Brushes.Gold,Opacity=solid?1:.3,IsHitTestVisible=solid},x,y,w,h);
            c.MouseLeftButtonUp+=(_,_)=>Hit("cover");
        }
    }
}
