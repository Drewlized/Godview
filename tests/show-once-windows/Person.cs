using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;

// Copied into a test build by Trial.ps1. It stands in for the person: a program of its own that
// moves the real mouse, presses real keys and looks for itself at what is on the screen.
// It shares no code with the watcher or with the part that repeats a job.
static class TrialPerson{
    [StructLayout(LayoutKind.Sequential)] struct Mouse{public int X,Y,Data;public uint Flags,Time;public nuint Extra;}
    [StructLayout(LayoutKind.Sequential)] struct Board{public ushort Key,Scan;public uint Flags,Time;public nuint Extra;}
    [StructLayout(LayoutKind.Explicit)] struct Both{[FieldOffset(0)]public Mouse Mouse;[FieldOffset(0)]public Board Board;}
    [StructLayout(LayoutKind.Sequential)] struct Input{public uint Kind;public Both Data;}
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    [StructLayout(LayoutKind.Sequential)] struct Spot{public int X,Y;}
    delegate bool Each(IntPtr h,IntPtr l);
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] all,int size);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int high,uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int how);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Spot p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int what,out int value,int size);

    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,uint m,out int from,out int to,uint how,uint ms,out IntPtr result);
    // After word wrap is switched, Notepad's field has no text pattern. The old question works in every such field.
    static string Marked(AutomationElement e){
        IntPtr h=e.Current.NativeWindowHandle;
        if(h==0 || !e.TryGetCurrentPattern(ValuePattern.Pattern,out var v) || SendMessageTimeout(h,0xB0,out int from,out int to,2,2000,out _)==0)return "?";
        string text=((ValuePattern)v).Current.Value;
        return from>=0 && from<=to && to<=text.Length?text[from..to]:"?";
    }
    static string Title(IntPtr h){var b=new StringBuilder(300);GetWindowText(h,b,300);return b.ToString();}
    static string Kind(IntPtr h){var b=new StringBuilder(200);GetClassName(h,b,200);return b.ToString();}
    static List<IntPtr> Windows(){
        var all=new List<IntPtr>();
        EnumWindows((h,_)=>{if(IsWindowVisible(h) && !(DwmGetWindowAttribute(h,14,out int off,4)==0 && off!=0))all.Add(h);return true;},0);
        return all;
    }
    static IntPtr Window(string title)=>Windows().FirstOrDefault(h=>Title(h).Contains(title,StringComparison.OrdinalIgnoreCase));
    static void Send(params Input[] all){if(SendInput((uint)all.Length,all,Marshal.SizeOf<Input>())!=all.Length)throw new Exception("Windows refused the input, error "+Marshal.GetLastWin32Error());}
    static Input Button(uint flags)=>new(){Data=new(){Mouse=new(){Flags=flags}}};
    static Input Stroke(ushort key,ushort scan,uint flags)=>new(){Kind=1,Data=new(){Board=new(){Key=key,Scan=scan,Flags=flags}}};
    static void Move(int x,int y){
        GetCursorPos(out var from);
        for(int i=1;i<=12;i++){
            int at=from.X+(x-from.X)*i/12,down=from.Y+(y-from.Y)*i/12;
            Send(new Input{Data=new(){Mouse=new(){X=(int)((at*65536L+GetSystemMetrics(0)-1)/GetSystemMetrics(0)),Y=(int)((down*65536L+GetSystemMetrics(1)-1)/GetSystemMetrics(1)),Flags=0x8001}}});
            Thread.Sleep(12);
        }
        // Windows is behind now and then.
        var now=default(Spot);
        for(int i=0;i<40;i++){if(GetCursorPos(out now) && Math.Abs(now.X-x)<=2 && Math.Abs(now.Y-y)<=2)return;Thread.Sleep(25);if(i%10==9)SetCursorPos(x,y);}
        throw new Exception($"The mouse is at {now.X},{now.Y}, not at {x},{y}");
    }
    static void Click(bool right=false,int times=1){
        for(int i=0;i<times;i++){Send(Button(right?8u:2u));Thread.Sleep(45);Send(Button(right?16u:4u));Thread.Sleep(70);}
    }
    static bool Front(IntPtr h){
        for(int i=0;i<8 && GetForegroundWindow()!=h;i++){
            // Windows lets the program with the last input choose. Alt alone does nothing else here.
            Send(Stroke(18,0,0),Stroke(18,0,2));SetForegroundWindow(h);Thread.Sleep(150);
        }
        return GetForegroundWindow()==h;
    }
    static string Role(AutomationElement e)=>e.Current.ControlType.ProgrammaticName.Replace("ControlType.","");
    // Menus and dialogs are windows of their own, of the same program.
    static IEnumerable<IntPtr> Places(IntPtr h){
        yield return h;
        GetWindowThreadProcessId(h,out uint pid);
        foreach(var other in Windows()){
            GetWindowThreadProcessId(other,out uint owner);
            if(other!=h && (owner==pid || Kind(other) is "#32768" or "Xaml_WindowedPopupClass"))yield return other;
        }
    }
    static AutomationElement? Find(string title,string role,string name,int ms){
        long begun=Environment.TickCount64;
        for(long until=begun+ms;;Thread.Sleep(150)){
            try{
                var h=Window(title);bool scroll=Environment.TickCount64-begun>2500;
                if(h!=0)foreach(var place in Places(h)){
                    Condition what=name.EndsWith('*') || name==""?Condition.TrueCondition:new PropertyCondition(AutomationElement.NameProperty,name);
                    foreach(AutomationElement e in AutomationElement.FromHandle(place).FindAll(TreeScope.Descendants,what)){
                        if(role!="" && !role.Split('|').Contains(Role(e)) || name.EndsWith('*') && !(e.Current.Name??"").StartsWith(name[..^1],StringComparison.OrdinalIgnoreCase))continue;
                        var r=e.Current.BoundingRectangle;
                        if(!e.Current.IsOffscreen && !r.IsEmpty && r.Width>1 && r.Height>1)return e;
                        if(scroll && e.TryGetCurrentPattern(ScrollItemPattern.Pattern,out var s))((ScrollItemPattern)s).ScrollIntoView();
                    }
                }
            }catch(Exception x) when(x is NullReferenceException or ElementNotAvailableException or COMException or InvalidOperationException or ArgumentException){}
            if(Environment.TickCount64>=until)return null;
        }
    }
    // A fifth word is the group that the control is in.
    static AutomationElement Need(string[] a,int ms=12000){
        var found=a.Length<5?Find(a[1],a[2],a[3],ms):Find(a[1],"Group",a[4],ms)?.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,a[3]));
        return found??throw new Exception($"no {a[2]} “{a[3]}” in “{a[1]}”");
    }
    static void Point(AutomationElement e,int most=70){
        var r=e.Current.BoundingRectangle;
        // A long row is pressed near its start, where its name is.
        int x=(int)(r.X+Math.Min(r.Width/2,most)),y=(int)(r.Y+r.Height/2);
        Move(x,y);Thread.Sleep(420); // A person looks before pressing.
        var under=AutomationElement.FromPoint(new System.Windows.Point(x,y));
        for(var n=under;n!=null;n=TreeWalker.RawViewWalker.GetParent(n))if(Automation.Compare(n,e))return;
        for(var n=e;n!=null;n=TreeWalker.RawViewWalker.GetParent(n))if(Automation.Compare(n,under))return;
        throw new Exception($"{Role(e)} “{e.Current.Name}” is covered by {Role(under)} “{under.Current.Name}”");
    }
    static string Act(string[] a){
        switch(a[0]){
            // A new account is still being prepared for a while after it signs in.
            case "ready":for(int i=0;i<200 && GetShellWindow()==0;i++)Thread.Sleep(250);Thread.Sleep(int.Parse(a[1]));return GetShellWindow()!=0?"yes":"no";
            case "screen":return GetSystemMetrics(0)+"x"+GetSystemMetrics(1);
            case "start":{
                var info=new ProcessStartInfo(a[1]){UseShellExecute=true}; // Not a child: what it prints must not mix with the answers here.
                foreach(string more in a.Skip(2))info.ArgumentList.Add(more);
                using(Process.Start(info)){}return "";}
            case "window":{
                for(long until=Environment.TickCount64+int.Parse(a[2]);Window(a[1])==0;Thread.Sleep(150))if(Environment.TickCount64>until)throw new Exception("no window “"+a[1]+"”");
                var h=Window(a[1]);
                if(!Front(h))throw new Exception("“"+a[1]+"” doesn’t come to the front");
                Thread.Sleep(500);return Title(h);}
            case "place":{var h=Window(a[1]);ShowWindow(h,9);SetWindowPos(h,0,int.Parse(a[2]),int.Parse(a[3]),int.Parse(a[4]),int.Parse(a[5]),0x14);Thread.Sleep(400);GetWindowRect(h,out var r);return $"{r.L},{r.T},{r.R-r.L},{r.B-r.T}";}
            case "front":return Title(GetForegroundWindow());
            case "title":return Window(a[1])!=0?Title(Window(a[1])):"";
            case "titles":return string.Join(" | ",Windows().Select(h=>Title(h)+" ["+Kind(h)+"]").Where(t=>!t.StartsWith(" [")));
            case "close":{foreach(var h in Windows().Where(h=>Title(h).Contains(a[1],StringComparison.OrdinalIgnoreCase)))PostMessage(h,0x10,0,0);Thread.Sleep(700);return "";}
            case "click":Point(Need(a));Click();Thread.Sleep(650);return "";
            // One more file with the Ctrl key held, and a file dropped on a folder.
            case "also":Point(Need(a));Send(Stroke(17,0,0));Thread.Sleep(60);Click();Send(Stroke(17,0,2));Thread.Sleep(650);return "";
            case "drag":{
                var to=Need([a[0],a[1],a[4],a[5]]).Current.BoundingRectangle;
                // Beside a short name a drag only draws a frame.
                Point(Need(a[..4]),42);
                Send(Button(2));Thread.Sleep(300);Move((int)(to.X+Math.Min(to.Width/2,42)),(int)(to.Y+to.Height/2));Thread.Sleep(500);Send(Button(4));Thread.Sleep(1200);return "";}
            case "double":Point(Need(a));Click(false,2);Thread.Sleep(900);return "";
            case "right":Point(Need(a));Click(true);Thread.Sleep(650);return "";
            case "wiggle":{GetCursorPos(out var p);for(int i=0;i<int.Parse(a[1]);i++){Send(new Input{Data=new(){Mouse=new(){X=i%2==0?9:-9,Y=4,Flags=1}}});Thread.Sleep(20);}return "";}
            case "type":foreach(char c in a[1]){Send(Stroke(0,c,4),Stroke(0,c,6));Thread.Sleep(38);}Thread.Sleep(500);return "";
            case "key":{
                ushort key=a[1] switch{"Enter"=>13,"Esc"=>27,"Tab"=>9,"F2"=>113,"F5"=>116,"Delete"=>46,_=>(ushort)a[1][^1]};bool ctrl=a[1].StartsWith("Ctrl+");
                if(ctrl)Send(Stroke(17,0,0));Thread.Sleep(30);Send(Stroke(key,0,0));Thread.Sleep(60);Send(Stroke(key,0,2));Thread.Sleep(30);if(ctrl)Send(Stroke(17,0,2));
                Thread.Sleep(600);return "";}
            case "has":return Find(a[1],a[2],a[3],int.Parse(a[4]))!=null?"yes":"no";
            case "text":{var e=Need(a);return e.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?((ValuePattern)v).Current.Value:e.TryGetCurrentPattern(TextPattern.Pattern,out var t)?((TextPattern)t).DocumentRange.GetText(2000):"";}
            case "selected":{var e=Need(a);return e.TryGetCurrentPattern(TextPattern.Pattern,out var t)?string.Concat(((TextPattern)t).GetSelection().Select(r=>r.GetText(200))):Marked(e);}
            case "on":{var e=Need(a);return e.TryGetCurrentPattern(TogglePattern.Pattern,out var t)?((TogglePattern)t).Current.ToggleState.ToString():e.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s)?((SelectionItemPattern)s).Current.IsSelected?"On":"Off":"?";}
            case "view":{var e=Need(a);return e.TryGetCurrentPattern(MultipleViewPattern.Pattern,out var v)?((MultipleViewPattern)v).GetViewName(((MultipleViewPattern)v).Current.CurrentView):"?";}
            // Only made-up windows are looked at, and only when something went wrong.
            case "dump":{
                var h=Window(a[1]);if(h==0)return "no window; "+Act(["titles"]);
                var focus=AutomationElement.FocusedElement;
                return "keyboard in "+(focus==null?"nothing":Role(focus)+" “"+focus.Current.Name+"”")+"; "+string.Join("; ",Places(h).SelectMany(p=>AutomationElement.FromHandle(p).FindAll(TreeScope.Descendants,Condition.TrueCondition).Cast<AutomationElement>())
                    .Where(e=>!e.Current.IsOffscreen && e.Current.Name?.Length is >0 and <60).Take(70).Select(e=>Role(e)+" “"+e.Current.Name+"”"));}
        }
        throw new Exception("unknown "+a[0]);
    }
    internal static void Run(){
        Console.InputEncoding=Console.OutputEncoding=new UTF8Encoding(false);
        while(Console.In.ReadLine() is {} line){
            string reply;
            try{reply="+"+Act(JsonSerializer.Deserialize<string[]>(line)!);}
            catch(Exception e){reply="-"+(e.GetType()==typeof(Exception)?e.Message:e.GetType().Name+" "+e.Message);}
            Console.Out.WriteLine(JsonSerializer.Serialize(reply));Console.Out.Flush();
        }
    }
}
