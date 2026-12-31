using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Synthetic windows for BulkControls.cs. Each kind runs in its own process.
internal static class BulkScenes {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint CreateWindowEx(int ex,string kind,string text,int style,int x,int y,int w,int h,nint parent,nint id,nint module,nint data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessage(nint h,int message,nint w,string text);
    [DllImport("user32.dll")] static extern nint SendMessage(nint h,int message,nint w,nint l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessage(nint h,int message,nint w,ref Row row);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessage(nint h,int message,nint w,ref Tab tab);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessage(nint h,int message,nint w,ref Branch branch);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessage(nint h,int message,nint w,ref Column column);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Row{public int Mask,Item,Sub,State,StateMask;public string Text;public int Max,Image;public nint Data;public int Indent,Group,Columns;public nint A,B;public int C;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Tab{public int Mask,State,StateMask;public string Text;public int Max,Image;public nint Data;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Column{public int Mask,Format,Width;public string Text;public int Max,Sub,Image,Order,A,B,C;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Branch{public nint Parent,After;public int Mask;public nint Item;public int State,StateMask;public string Text;public int Max,Image,Selected,Children;public nint Data;}

    static void Ready(nint h){File.WriteAllText("ready.tmp",h.ToString());File.Move("ready.tmp","ready",true);}
    // Clicking tests need one of each control, not many, to stay inside the read limit on a busy PC.
    static readonly bool few=Environment.GetEnvironmentVariable("GODVIEW_BULK_SCENE") is {} s && (s.StartsWith("act-",StringComparison.Ordinal) || s.StartsWith("stop-",StringComparison.Ordinal));
    internal static void Serve(string kind){
        if(kind.StartsWith("forms",StringComparison.Ordinal) || kind=="win32")Native(kind);
        else Presentation(kind);
    }

    // WinForms keeps its own copy of a control's words and state, so the program itself has to change them.
    sealed class OwnForm:Forms.Form{
        protected override void WndProc(ref Forms.Message m){
            if(m.Msg!=Change){base.WndProc(ref m);return;}
            string name=m.LParam==0?"Press me":"Choice";var c=Controls.Cast<Forms.Control>().First(c=>c.Text==name);
            int what=(int)m.WParam;
            if(what==1)c.Text="Delete all";else if(what==2)c.Location=new(600,300);else if(what==3)c.Enabled=false;else c.Visible=false;
            m.Result=1;
        }
    }
    static void Native(string kind){
        using var form=new OwnForm{Text="Bulk "+kind,Location=new(40,40),ClientSize=new(1000,700),StartPosition=Forms.FormStartPosition.Manual};
        if(kind=="win32")Common(form);
        else if(kind=="forms-list"){
            var list=new Forms.ListView{Bounds=new(10,10,600,600),View=Forms.View.Details,VirtualMode=true,VirtualListSize=5000};
            list.Columns.Add("Name",300);
            list.RetrieveVirtualItem+=(_,e)=>e.Item=new Forms.ListViewItem("Row "+e.ItemIndex);
            form.Controls.Add(list);form.Controls.Add(new Forms.Button{Text="Refresh list",Bounds=new(640,10,150,40)});
        }else{
            var menu=new Forms.MenuStrip();
            foreach(var name in new[]{"File","Edit","View"})menu.Items.Add(new Forms.ToolStripMenuItem(name,null,new Forms.ToolStripMenuItem(name+" one")));
            form.MainMenuStrip=menu;form.Controls.Add(menu);
            for(int i=0;i<(few?0:60);i++){
                form.Controls.Add((i%4) switch{
                    0=>new Forms.Button{Text="Action "+i},1=>new Forms.CheckBox{Text="Choice "+i,Checked=i%8==1},
                    2=>new Forms.Label{Text="Caption "+i},_=>(Forms.Control)new Forms.TextBox{Text="Value "+i,Enabled=i%8!=7}});
                form.Controls[^1].Bounds=new(10+i%6*110,40+i/6*34,100,28);
            }
            var tabs=new Forms.TabControl{Bounds=new(10,400,420,260)};
            foreach(var n in new[]{"General","Display","Sound"}){var page=new Forms.TabPage(n);page.Controls.Add(new Forms.Button{Text=n+" options",Bounds=new(20,20,140,40)});tabs.TabPages.Add(page);}
            form.Controls.Add(tabs);
            var tree=new Forms.TreeView{Bounds=new(700,40,280,300)};
            for(int i=0;i<8;i++){var n=tree.Nodes.Add("Branch "+i);for(int k=0;k<5;k++)n.Nodes.Add("Leaf "+i+"."+k);}
            tree.Nodes[0].Expand();form.Controls.Add(tree);
            if(few)foreach(var c in Few())form.Controls.Add(c);
            var grid=new Forms.DataGridView{Bounds=new(450,400,530,260),AllowUserToAddRows=false};
            foreach(var c in new[]{"Name","Size","Kind"})grid.Columns.Add(c,c);
            for(int i=0;i<(few?0:30);i++)grid.Rows.Add("Item "+i,i*3,"Type "+i%3);
            form.Controls.Add(grid);
        }
        form.Shown+=(_,_)=>Ready(form.Handle);
        Forms.Application.Run(form);
    }
    static Forms.Control[] Few(){
        var list=new Forms.ListBox{Bounds=new(10,110,200,120)};
        for(int i=0;i<5;i++)list.Items.Add("Entry "+i);
        var view=new Forms.ListView{Bounds=new(230,110,200,120),View=Forms.View.List};
        for(int i=0;i<5;i++)view.Items.Add("File "+i);
        var combo=new Forms.ComboBox{Bounds=new(450,110,200,30),DropDownStyle=Forms.ComboBoxStyle.DropDownList};
        combo.Items.AddRange(["One","Two"]);
        var press=new Forms.Button{Text="Press me",Bounds=new(10,40,140,40)};press.Click+=(_,_)=>File.WriteAllText("pressed","");
        return [press,new Forms.CheckBox{Text="Choice",Bounds=new(170,40,140,40)},new Forms.RadioButton{Text="Pick one",Checked=true,Bounds=new(330,40,140,40)},
            new Forms.RadioButton{Text="Pick two",Bounds=new(490,40,140,40)},list,view,combo];
    }
    // Plain common controls, with no accessibility code from WinForms.
    static void Common(Forms.Form form){
        const int show=0x50000000,border=0x00800000;
        nint Make(string kind,string text,int style,int x,int y,int w,int h)=>CreateWindowEx(0,kind,text,show|style,x,y,w,h,form.Handle,0,0,0);
        for(int i=0;i<(few?0:40);i++)Make(i%4==3?"STATIC":i%4==2?"EDIT":"BUTTON","Item "+i,i%4==1?3:i%4==2?border:0,10+i%5*100,10+i/5*34,94,28);
        var combo=Make("COMBOBOX","",3,10,300,200,200);
        for(int i=0;i<6;i++)SendMessage(combo,0x143,0,"Option "+i);
        if(few){Make("BUTTON","Choice",3,10,10,120,30);Make("BUTTON","Pick one",9,140,10,120,30);Make("BUTTON","Pick two",9,270,10,120,30);
            var box=Make("LISTBOX","Box",border|1,10,60,200,120);for(int i=0;i<5;i++)SendMessage(box,0x180,0,"Line "+i);}
        var tabs=Make("SysTabControl32","",0,10,350,480,90);
        for(int i=0;i<4;i++){var t=new Tab{Mask=1,Text="Page "+i};SendMessage(tabs,0x133E,i,ref t);}
        var tree=Make("SysTreeView32","Tree",border|7,10,450,480,230);
        for(int i=0;i<8;i++){
            var b=new Branch{After=-0xFFFE,Mask=1,Text="Branch "+i};nint root=SendMessage(tree,0x1132,0,ref b);
            for(int k=0;k<4;k++){var c=new Branch{Parent=root,After=-0xFFFE,Mask=1,Text="Leaf "+i+"."+k};SendMessage(tree,0x1132,0,ref c);}
            if(i<2)SendMessage(tree,0x1102,2,root);
        }
        var list=Make("SysListView32","List",border|1,520,10,460,660);
        var column=new Column{Mask=6,Width=300,Text="Name"};SendMessage(list,0x1061,0,ref column);
        for(int i=0;i<(few?5:300);i++){var r=new Row{Mask=1,Item=i,Text="Entry "+i};SendMessage(list,0x104D,0,ref r);}
    }

    // A provider whose own code is slow, stops, or changes the window while it is read.
    sealed class OddButton:Button{
        internal Func<string,string>? Reading;
        protected override AutomationPeer OnCreateAutomationPeer()=>new Peer(this);
        sealed class Peer(OddButton owner):ButtonAutomationPeer(owner){
            protected override string GetNameCore()=>owner.Reading?.Invoke(base.GetNameCore())??base.GetNameCore();
        }
    }
    internal const int Change=0x8001;
    static void Presentation(string kind){
        var app=new Application();
        if(kind=="wpf-throw")app.DispatcherUnhandledException+=(_,e)=>e.Handled=true; // The app itself lives on.
        var panel=new Canvas();
        var window=new Window{Title="Bulk "+kind,Left=40,Top=40,Width=1000,Height=720,Content=panel};
        T Put<T>(T item,double x,double y,double w=0,double h=0) where T:FrameworkElement{
            Canvas.SetLeft(item,x);Canvas.SetTop(item,y);if(w>0)item.Width=w;if(h>0)item.Height=h;panel.Children.Add(item);return item;
        }
        if(kind=="wpf"){
            var menu=Put(new Menu(),0,0,900,24);
            foreach(var n in new[]{"File","Edit","View"})menu.Items.Add(new MenuItem{Header=n,Items={new MenuItem{Header=n+" one"}}});
            for(int i=0;i<(few?0:200);i++)Put<FrameworkElement>((i%5) switch{
                0=>new Button{Content="Action "+i},1=>new CheckBox{Content="Choice "+i,IsChecked=i%10==1},2=>new TextBlock{Text="Caption "+i},
                3=>new TextBox{Text="Value "+i,IsEnabled=i%10!=3},_=>new RadioButton{Content="Pick "+i,GroupName="g"+i/5}},8+i%10*66,30+i/10*20,62,18);
            if(few){
                var press=Put(new Button{Content="Press me"},10,40,120,40);press.Click+=(_,_)=>File.WriteAllText("pressed","");
                var choice=Put(new CheckBox{Content="Choice"},150,40,120,30);
                window.SourceInitialized+=(_,_)=>System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(window).Handle)!
                    .AddHook((nint _,int m,nint what,nint which,ref bool handled)=>{
                        if(m!=Change)return 0;
                        handled=true;ContentControl c=which==0?press:choice;
                        if(what==1)c.Content="Delete all";else if(what==2)Canvas.SetTop(c,300);
                        else if(what==3)c.IsEnabled=false;else c.Visibility=Visibility.Hidden;
                        window.UpdateLayout();return 1;
                    });
                Put(new RadioButton{Content="Pick one",GroupName="g",IsChecked=true},290,40,120,30);Put(new RadioButton{Content="Pick two",GroupName="g"},430,40,120,30);
                Put(new ComboBox{ItemsSource=new[]{"One","Two"}},10,110,200,30);
            }
            var tabs=Put(new TabControl(),10,440,400,220);
            foreach(var n in new[]{"General","Display","Sound"})tabs.Items.Add(new TabItem{Header=n,Content=new Button{Content=n+" options",Width=140,Height=40}});
            var list=Put(new ListBox(),430,440,240,220);
            for(int i=0;i<(few?5:60);i++)list.Items.Add("Entry "+i);
            var tree=Put(new TreeView(),690,30,280,300);
            for(int i=0;i<8;i++){var b=new TreeViewItem{Header="Branch "+i,IsExpanded=i<2};for(int k=0;k<5;k++)b.Items.Add(new TreeViewItem{Header="Leaf "+i+"."+k});tree.Items.Add(b);}
            var scroll=Put(new ScrollViewer(),690,350,280,300);
            var stack=new StackPanel();for(int i=0;i<(few?0:60);i++)stack.Children.Add(new Button{Content="Below "+i,Height=30});
            scroll.Content=stack;
        }else if(kind=="wpf-list"){
            var grid=new GridView();
            foreach(var c in new[]{"Name","Size"})grid.Columns.Add(new GridViewColumn{Header=c,Width=200,DisplayMemberBinding=new System.Windows.Data.Binding(c)});
            var list=Put(new ListView{View=grid},10,10,600,620);
            list.ItemsSource=Enumerable.Range(0,5000).Select(i=>new{Name="Row "+i,Size=i*3}).ToArray();
            Put(new Button{Content="Refresh list"},640,10,150,40);
        }else if(kind=="wpf-deep"){
            Panel at=panel;
            for(int i=0;i<60;i++){
                var next=new StackPanel();
                next.Children.Add(new Button{Content="Level "+i,Width=90,Height=8,FontSize=5,Padding=new(0),HorizontalAlignment=HorizontalAlignment.Left});
                at.Children.Add(new GroupBox{Header=null,Padding=new(0),Margin=new(0),BorderThickness=new(0),Content=next,Name="g"+i});
                at=next;
            }
        }else{
            bool changed=false;
            for(int i=0;i<120;i++){
                int n=i;
                var b=Put(new OddButton{Content="Part "+i},10+i%10*95,10+i/10*50,90,40);
                b.Reading=text=>{
                    if(kind=="wpf-slow")Thread.Sleep(4);
                    if(kind=="wpf-crawl")Thread.Sleep(40);
                    if(kind=="wpf-stall" && n==60 && File.Exists("stall")){File.Delete("stall");Thread.Sleep(5000);}
                    if(kind=="wpf-throw" && n==60)throw new InvalidOperationException("Fixture");
                    // Remove controls after this one while they are being listed.
                    if(kind=="wpf-vanish" && n==60 && File.Exists("vanish") && !changed){changed=true;File.Delete("vanish");for(int k=0;k<20;k++)panel.Children.RemoveAt(70);window.UpdateLayout();changed=false;}
                    return text;
                };
            }
        }
        window.ContentRendered+=(_,_)=>Ready(new System.Windows.Interop.WindowInteropHelper(window).Handle);
        app.Run(window);
    }
}
