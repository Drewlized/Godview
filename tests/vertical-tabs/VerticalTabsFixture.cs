#define VERTICAL
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;

namespace DrewOrbit;

// An imitation browser: a page with an address, and tabs with the accessibility facts that
// Chromium, Brave and Firefox report (role, selection, position in set, size of set).
internal static class VerticalTabsFixture{
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    internal static bool On;
    static readonly List<string> failures=new();
    static Process child=null!;
    static nint window;
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static string Send(string line){child.StandardInput.WriteLine(line);return child.StandardOutput.ReadLine()??throw new Exception("The window closed");}
    [STAThread]
    static void Main(string[] args){
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Contains("--window")){FakeBrowser.Open();return;}
            On=true;
            using(child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--window"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!){
                try{window=nint.Parse(child.StandardOutput.ReadLine()!);Run();}
                finally{child.StandardInput.Close();if(!child.WaitForExit(3000))child.Kill();}
            }
            if(failures.Count>0)throw new Exception(failures.Count+" failed");
            Log("PASS vertical tabs");
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }
    const int Previous=-2,Other=-3,Next=-4,Last=-1;
    // Speak a request, or give an index. The result is the selected tab, how often anything was selected, and the answer.
    static void Expect(string what,string scene,string ask,int want,string says="",string? change=null,int at=0){
        string answer;
        Send("scene "+scene);
        int calls=0;
        void Before(){if(change!=null && ++calls==at)Send(change);}
        try{
            int index=Desktop.TabPosition(ask);if(index==0)index=Desktop.RelativeTab(ask);
            var task=Desktop.TabWork(ask);
            if(ask.StartsWith("work:")){
                string lead=ask[5..];index=Desktop.TabPosition(lead);if(index==0)index=Desktop.RelativeTab(lead);
#if VERTICAL
                answer=Desktop.RunTabWork(window,new("",index,null,false,Desktop.WayToTab(lead)),default,Before);
#else
                answer=Desktop.RunTabWork(window,new("",index,null,false),default,Before);
#endif
            }
            else if(index==0)answer="not a tab request";
#if VERTICAL
            else answer=Desktop.SwitchTab(window,index,Desktop.WayToTab(ask),default,false,Before);
#else
            else answer=Desktop.ChooseTab(window,index,default,false,Before);
#endif
        }catch(InvalidOperationException e){answer=e.Message;}
        var state=Send("state").Split(' ');
        int start=int.Parse(state[0]),now=int.Parse(state[1]),picks=int.Parse(state[2]);
        bool ok=now==(want==-3?0:want<0?start:want) && picks==(want<0||want==start?0:1) && answer.Contains(says,StringComparison.OrdinalIgnoreCase);
        Log((ok?"PASS ":"FAIL ")+what+(ok?"":$" · «{ask}» started at {start}, now {now}, picks {picks}, said «{answer}»"));
        if(!ok)failures.Add(what);
    }
    static void Run(){
        const string col="column 5 2";     // five tabs, the third is selected
        Expect("second tab in a column",col,"open the second tab",1);
        Expect("tab five",col,"tab five",4);
        Expect("last tab",col,"go to the last tab",4);
        Expect("the selected tab stays",col,"the third tab",2);
        Expect("next follows the column",col,"next tab",3);
        Expect("previous follows the column",col,"previous tab",1);
        Expect("the tab below",col,"go to the tab below",3);
        Expect("the tab above",col,"switch to the tab above",1);
        Expect("down one tab",col,"go down one tab",3);
        Expect("up a tab",col,"move up a tab",1);
        Expect("number too high",col,"tab nine",-1,"5 visible");
        Expect("left asks",col,"left tab",-1,"above or the tab below");
        Expect("right asks",col,"switch to the right tab",-1,"above or the tab below");
        Expect("to the left asks",col,"switch to the tab to the left",-1,"above or the tab below");
        Expect("rightmost asks",col,"open the rightmost tab",-1,"above or the tab below");
        Expect("counting from the left asks",col,"third tab from the left",-1,"above or the tab below");
        Expect("a column on the right of the page",col+" right","second tab",1);
        Expect("a column that starts above the page",col+" high","first tab",0);
        Expect("last, when the column starts above the page",col+" high","last tab",4);
        Expect("one tab above the page is not taken for a row",col+" high1","last tab",4);
        Expect("pinned tabs in their own container, one per row",col+" pinned2","second tab",1);
        Expect("a group in its own container",col+" group","fourth tab",3);
        Expect("two tabs, the other one","column 2 0","the other tab",1);
        Expect("other with five asks",col,"the other tab",-1,"more than two");
        Expect("tab task in a column",col,"work:fourth tab",3);
        Expect("tab task, next",col,"work:next tab",3);
        Expect("tab task, left asks",col,"work:left tab",-1,"above or the tab below");

        // Tabs out of sight.
        Expect("scrolled, still listed",col+" hidden2","second tab",-1,"hidden");
        Expect("scrolled, removed from the tree like Brave",col+" missing3","second tab",-1,"hidden");
        Expect("scrolled, next",col+" missing3","next tab",-1,"hidden");
        Expect("scrolled, last",col+" missing3","last tab",-1,"hidden");
        Expect("tab task while scrolled",col+" missing3","work:second tab",-1,"hidden");
        Expect("tab task while scrolled but listed",col+" hidden2","work:second tab",-1,"hidden");
        Expect("a list that can scroll",col+" scrolls","second tab",-1,"hidden");
        Expect("no count from the browser",col+" uncounted","second tab",-1,"confirm");
        Expect("counted in another order",col+" shuffled","second tab",-1,"confirm");
        Expect("the tree order differs from the screen",col+" reversed","second tab",-1);

        // Not one clear column.
        Expect("pinned tabs in a grid",col+" grid","second tab",-1,"unambiguous");
        Expect("a tab list inside a side panel document",col+" panel","second tab",-1);
        Expect("two selected tabs",col+" double","second tab",-1,"one selected");
        Expect("nothing selected","column 5 -1","second tab",-1,"one selected");
        Expect("a disabled tab keeps its number",col+" disabled1","second tab",-1,"disabled");
        Expect("the tab after a disabled one",col+" disabled1","fourth tab",3);

        // The list changes while the request runs.
        foreach(int at in new[]{1,2,3}){
            Expect("a tab opens, check "+at,col,"second tab",-1,"",$"add",at);
            Expect("tabs trade places, check "+at,col,"second tab",-1,"","swap 1 3",at);
            Expect("another tab is selected, check "+at,col,"fifth tab",-3,"","choose 0",at);
            Expect("the page changes, check "+at,col,"second tab",-1,"","page",at);
            Expect("tab task, tabs trade places, check "+at,col,"work:second tab",-1,"","swap 1 3",at);
        }

        // Rows are unchanged.
        Expect("row, second tab","row 5 2","second tab",1);
        Expect("row, left tab","row 5 2","left tab",1);
        Expect("row, right tab","row 5 2","right tab",3);
        Expect("row, rightmost","row 5 2","the rightmost tab",4);
        Expect("row, below asks","row 5 2","go to the tab below",-1,"next tab or the previous tab");
        Expect("row without a count","row 5 2 uncounted","second tab",1);
        Expect("row beside a page's own tabs","row 5 2 inside","second tab",1);
        Expect("row, tab task","row 5 2","work:fourth tab",3);
    }
}
internal static class FakeBrowser{
    sealed class Tab:Border{
        internal string Title="";internal int Position,Size;internal bool Away,Chosen;
        protected override AutomationPeer OnCreateAutomationPeer()=>new TabPeer(this);
    }
    sealed class TabPeer(Tab tab):FrameworkElementAutomationPeer(tab),ISelectionItemProvider{
        protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.TabItem;
        protected override string GetNameCore()=>tab.Title;
        protected override string GetClassNameCore()=>"Tab";
        protected override bool IsControlElementCore()=>true;
        protected override bool IsOffscreenCore()=>tab.Away;
        protected override int GetPositionInSetCore()=>tab.Position==0?-1:tab.Position;
        protected override int GetSizeOfSetCore()=>tab.Size==0?-1:tab.Size;
        public override object? GetPattern(PatternInterface p)=>p==PatternInterface.SelectionItem?this:null;
        bool ISelectionItemProvider.IsSelected=>tab.Chosen;
        IRawElementProviderSimple? ISelectionItemProvider.SelectionContainer=>null;
        void ISelectionItemProvider.AddToSelection()=>throw new InvalidOperationException();
        void ISelectionItemProvider.RemoveFromSelection()=>throw new InvalidOperationException();
        void ISelectionItemProvider.Select()=>tab.Dispatcher.Invoke(()=>{picks++;Choose(tab);});
    }
    sealed class Box:Canvas{
        internal AutomationControlType Kind;internal string Address="";internal bool Scrolls;
        protected override AutomationPeer OnCreateAutomationPeer()=>new BoxPeer(this);
    }
    sealed class BoxPeer(Box box):FrameworkElementAutomationPeer(box),IValueProvider,IScrollProvider{
        protected override AutomationControlType GetAutomationControlTypeCore()=>box.Kind;
        protected override string GetNameCore()=>box.Kind+" "+box.Address;
        protected override bool IsControlElementCore()=>true;
        protected override bool IsOffscreenCore()=>false;
        public override object? GetPattern(PatternInterface p)=>p==PatternInterface.Value && box.Address!="" || p==PatternInterface.Scroll && box.Scrolls?this:null;
        string IValueProvider.Value=>box.Address;
        bool IValueProvider.IsReadOnly=>true;
        void IValueProvider.SetValue(string value)=>throw new InvalidOperationException();
        bool IScrollProvider.HorizontallyScrollable=>false;
        bool IScrollProvider.VerticallyScrollable=>true;
        double IScrollProvider.HorizontalScrollPercent=>-1;
        double IScrollProvider.HorizontalViewSize=>100;
        double IScrollProvider.VerticalScrollPercent=>0;
        double IScrollProvider.VerticalViewSize=>50;
        void IScrollProvider.Scroll(System.Windows.Automation.ScrollAmount h,System.Windows.Automation.ScrollAmount v){}
        void IScrollProvider.SetScrollPercent(double h,double v){}
    }
    static Window form=null!;static readonly Canvas root=new();
    static readonly List<Tab> tabs=new();
    static Rect pageBox;static Box? page;static int picks,started,pages;static bool inside;
    static void Choose(Tab tab){foreach(var t in tabs)t.Chosen=t==tab;form.Title=tab.Title+" - Fixture";NewPage();}
    static void NewPage(){
        if(page!=null)root.Children.Remove(page);
        page=new Box{Kind=AutomationControlType.Document,Address="https://example.test/"+ ++pages,Width=pageBox.Width,Height=pageBox.Height,Background=Brushes.White};
        if(inside)page.Children.Add(Put(new Tab{Title="Page tab",Width=80,Height=24,Background=Brushes.Gray,Chosen=true},40,60));
        root.Children.Add(Put(page,pageBox.X,pageBox.Y));form.UpdateLayout();
    }
    static T Put<T>(T e,double x,double y) where T:UIElement{Canvas.SetLeft(e,x);Canvas.SetTop(e,y);return e;}
    static void Build(string[] w){
        root.Children.Clear();tabs.Clear();page=null;picks=0;
        bool column=w[0]=="column";bool Has(string x)=>w.Contains(x);
        int count=int.Parse(w[1]),selected=int.Parse(w[2]);started=selected;inside=Has("inside");
        double x0=column && Has("right")?780:0;
        pageBox=!column?new(0,80,980,500):Has("right")?new(0,80,770,500):new(210,Has("high")?130:Has("high1")?70:80,770,440);
        double y0=column?Has("high")||Has("high1")?20:90:10;
        var strip=new Box{Kind=AutomationControlType.Tab,Width=column?200:980,Height=column?460:60,Background=Brushes.LightGray,Scrolls=Has("scrolls")};
        var host=strip;
        if(Has("panel")){host=new Box{Kind=AutomationControlType.Document,Address="https://panel.test/",Width=200,Height=460};host.Children.Add(strip);}
        root.Children.Add(Put(host,x0,y0));
        // One container for each part, as Chromium and Firefox have. They don't overlap.
        Box Section(int from,int to){var s=new Box{Kind=AutomationControlType.Pane,Width=200,Height=(to-from)*42,Tag=from};strip.Children.Add(Put(s,0,5+from*42));return s;}
        int pinned=Has("pinned2")?2:0,missing=Has("missing3")?3:0;
        Box? pins=pinned>0?Section(0,pinned):null,rest=pinned>0?Section(pinned,count):null,group=null;
        for(int i=0;i<count;i++){
            var t=new Tab{Title="Page "+(char)('A'+i),Chosen=i==selected||Has("double")&&i==4,Background=Brushes.SteelBlue,
                Width=column?Has("grid")&&i<2?90:180:150,Height=36,Position=Has("uncounted")?0:i+1,Size=Has("uncounted")?0:count+missing};
            if(Has("shuffled"))t.Position=count-i;
            if(Has("disabled1") && i==1)t.IsEnabled=false;
            if(Has("hidden2") && i>=count-2){t.Away=true;}
            var into=pins!=null?i<pinned?pins:rest!:strip;
            if(Has("group") && i is (2 or 3))into=group??=Section(2,4);
            double x=column?Has("grid")&&i==1?100:5:5+i*160,y=column?5+(Has("grid")&&i>0?i-1:i)*42:5;
            if(into.Tag is int from)y-=5+from*42;
            into.Children.Add(Put(t,x,y));tabs.Add(t);
        }
        if(Has("reversed")){strip.Children.Clear();foreach(var t in tabs.AsEnumerable().Reverse())strip.Children.Add(t);}
        form.Title=(selected<0?"Page":tabs[selected].Title)+" - Fixture";NewPage();
    }
    internal static void Open(){
        form=new Window{Title="Fixture",Width=1000,Height=620,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Content=root,ShowActivated=false,
            WindowStartupLocation=WindowStartupLocation.CenterScreen};
        form.ContentRendered+=(_,_)=>{
            Console.WriteLine(new System.Windows.Interop.WindowInteropHelper(form).Handle);
            new Thread(()=>{
                while(Console.ReadLine() is {} line){
                    var w=line.Split(' ');string reply="ok";
                    form.Dispatcher.Invoke(()=>{
                        switch(w[0]){
                            case "scene":Build(w[1..]);break;
                            case "state":reply=$"{started} {tabs.FindIndex(t=>t.Chosen)} {picks}";break;
                            case "choose":Choose(tabs[int.Parse(w[1])]);break;
                            case "page":NewPage();break;
                            case "add":{
                                var t=new Tab{Title="Page Z",Background=Brushes.SteelBlue,Width=180,Height=36,Position=tabs.Count+1,Size=tabs.Count+1};
                                foreach(var o in tabs)o.Size=t.Size;
                                ((Canvas)VisualTreeHelper.GetParent(tabs[0])).Children.Add(Put(t,5,5+tabs.Count*42));tabs.Add(t);break;}
                            case "swap":{
                                Tab a=tabs[int.Parse(w[1])],b=tabs[int.Parse(w[2])];double y=Canvas.GetTop(a);
                                Canvas.SetTop(a,Canvas.GetTop(b));Canvas.SetTop(b,y);(a.Position,b.Position)=(b.Position,a.Position);break;}
                        }
                        form.UpdateLayout();
                    });
                    // Let layout and automation settle before the other process reads them.
                    form.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
                    Console.WriteLine(reply);
                }
                form.Dispatcher.Invoke(form.Close);
            }){IsBackground=true}.Start();
        };
        new Application().Run(form);
    }
}
