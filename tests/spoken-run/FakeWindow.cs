using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
namespace DrewOrbit;

// An imitation Chrome window in its own process: tabs, Back, an address, a page with video links.
// It reports what really happened to it, so a pass shows the action and not only the words.
internal static class FakeWindow{
    // The app's side.
    static Process? child;
    internal static nint Handle;
    static readonly AutoResetEvent answered=new(false);
    internal static void Start(){
        child=Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"chrome.exe"),"--fake-window"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!;
        Handle=nint.Parse(child.StandardOutput.ReadLine()!);
        new Thread(()=>{
            while(child.StandardOutput.ReadLine() is {} line){
                if(line=="ok")answered.Set();else Feature.Act("did:"+line);
            }
        }){IsBackground=true}.Start();
        Reset();
    }
    static void Send(string line){child!.StandardInput.WriteLine(line);answered.WaitOne(3000);}
    internal static void Reset()=>Send("reset");
    // Key presses go to the imitation only. 2 is the flag for letting go.
    internal static void Keys(IEnumerable<(int Key,int Flags)> keys)=>Send("keys "+string.Join("+",keys.Where(k=>(k.Flags&2)==0).Select(k=>k.Key)));
    internal static void Stop(){if(child==null)return;child.StandardInput.Close();if(!child.WaitForExit(3000))child.Kill();}

    // The window's side.
    sealed class Part:Canvas{
        internal AutomationControlType Kind;internal string Label="",Address="";internal bool Chosen;internal Action? Do;
        protected override AutomationPeer OnCreateAutomationPeer()=>new PartPeer(this);
        protected override void OnRender(DrawingContext d){
            base.OnRender(d);
            if(Label!="")d.DrawText(new(Label,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),14,Brushes.Black,1),new(6,6));
        }
    }
    sealed class PartPeer(Part part):FrameworkElementAutomationPeer(part),IValueProvider,IInvokeProvider,ISelectionItemProvider{
        protected override AutomationControlType GetAutomationControlTypeCore()=>part.Kind;
        protected override string GetNameCore()=>part.Label;
        protected override string GetClassNameCore()=>part.Kind==AutomationControlType.TabItem?"Tab":"Part";
        protected override bool IsControlElementCore()=>true;
        protected override bool IsOffscreenCore()=>false;
        // A private desktop has no active window, so the window keeps track of the focus itself.
        protected override bool IsKeyboardFocusableCore()=>part.Do!=null;
        protected override void SetFocusCore()=>focused=part;
        protected override bool HasKeyboardFocusCore()=>focused==part;
        public override object? GetPattern(PatternInterface p)=>
            p==PatternInterface.Value && part.Address!="" || p==PatternInterface.Invoke && part.Do!=null && part.Kind!=AutomationControlType.TabItem ||
            p==PatternInterface.SelectionItem && part.Kind==AutomationControlType.TabItem?this:null;
        string IValueProvider.Value=>part.Address;
        bool IValueProvider.IsReadOnly=>true;
        void IValueProvider.SetValue(string value)=>throw new InvalidOperationException();
        void IInvokeProvider.Invoke()=>part.Dispatcher.BeginInvoke(()=>part.Do!());
        bool ISelectionItemProvider.IsSelected=>part.Chosen;
        IRawElementProviderSimple? ISelectionItemProvider.SelectionContainer=>null;
        void ISelectionItemProvider.AddToSelection()=>throw new InvalidOperationException();
        void ISelectionItemProvider.RemoveFromSelection()=>throw new InvalidOperationException();
        void ISelectionItemProvider.Select()=>part.Dispatcher.BeginInvoke(()=>part.Do!());
    }
    const string Results="https://www.youtube.com/results?search_query=cats";
    static Window form=null!;static readonly Canvas root=new();
    static readonly List<Part> tabs=new();static readonly List<string> history=new();
    static Part? page,focused;static Part strip=null!;static bool quiet;
    static void Report(string what){if(!quiet)Console.WriteLine(what);}
    static T Put<T>(T e,double x,double y) where T:UIElement{Canvas.SetLeft(e,x);Canvas.SetTop(e,y);return e;}
    static Part Make(AutomationControlType kind,string label,double w,double h,Brush color,Action? act=null,string address="")=>
        new(){Kind=kind,Label=label,Width=w,Height=h,Background=color,Do=act,Address=address};
    static void AddTab(string name){
        Part tab=null!;
        tab=Make(AutomationControlType.TabItem,name,170,34,Brushes.LightSteelBlue,()=>Choose(tab));
        tabs.Add(tab);strip.Children.Add(Put(tab,4+(tabs.Count-1)*176,4));Choose(tab);
    }
    static void Choose(Part tab){foreach(var t in tabs)t.Chosen=t==tab;form.Title=tab.Label+" - Google Chrome";Report("tab "+tab.Label);}
    static void Show(string address){
        if(page!=null)root.Children.Remove(page);
        page=Make(AutomationControlType.Document,"Cats",980,490,Brushes.White,null,address);
        for(int i=0;i<3;i++){
            string to="https://www.youtube.com/watch?v=cats-video"+i,name=new[]{"Kittens learn to climb a tree","Ten sleepy cats in one box","A cat meets the snow"}[i];
            page.Children.Add(Put(Make(AutomationControlType.Hyperlink,name,420,90,Brushes.WhiteSmoke,()=>{Report("opened video "+(to[^1]-'0'+1));history.Add(to);Show(to);},to),60,20+i*120));
        }
        page.Children.Add(Put(Make(AutomationControlType.Button,"Next",90,34,Brushes.Gainsboro,()=>Report("pressed Next")),600,400));
        root.Children.Add(Put(page,0,84));form.UpdateLayout();
    }
    static void Reset2(){
        quiet=true;form.WindowState=WindowState.Normal;root.Children.Clear();tabs.Clear();history.Clear();page=null;
        strip=Make(AutomationControlType.Tab,"",980,42,Brushes.LightGray);root.Children.Add(Put(strip,0,0));
        root.Children.Add(Put(Make(AutomationControlType.Button,"Back",40,32,Brushes.Gainsboro,()=>{
            if(history.Count<2)return;history.RemoveAt(history.Count-1);Report("went back");Show(history[^1]);}),4,46));
        root.Children.Add(Put(Make(AutomationControlType.Button,"Reload",60,32,Brushes.Gainsboro,()=>{Report("reloaded");Show(history[^1]);}),50,46));
        AddTab("Weather");AddTab("cats - YouTube");
        history.Add("https://www.youtube.com/");history.Add(Results);Show(Results);quiet=false;
    }
    static void Pressed(string keys){
        if(keys=="17+84"){AddTab("New Tab");Report("new tab");}
        else if(keys=="17+87"){strip.Children.Remove(tabs[^1]);tabs.RemoveAt(tabs.Count-1);Report("closed tab");}
        else Report("keys "+keys);
    }
    internal static void Open(){
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        form=new Window{Title="Google Chrome",Width=1000,Height=620,Content=root,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        form.StateChanged+=(_,_)=>Report("window "+form.WindowState);
        form.ContentRendered+=(_,_)=>{
            Console.WriteLine(new System.Windows.Interop.WindowInteropHelper(form).Handle);
            new Thread(()=>{
                while(Console.ReadLine() is {} line){
                    form.Dispatcher.Invoke(()=>{if(line=="reset")Reset2();else if(line.StartsWith("keys "))Pressed(line[5..]);form.UpdateLayout();});
                    form.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
                    Console.WriteLine("ok");
                }
                form.Dispatcher.Invoke(form.Close);
            }){IsBackground=true}.Start();
        };
        new Application().Run(form);
    }
}
