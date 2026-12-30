using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Accessibility;
using System.Windows.Automation;

// Can the entries of a closed menu be read and chosen? Only for a throwaway computer. Nothing here is GODVIEW's own code.
static class ClosedMenus
{
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(nint h,uint id,in Guid iid,[MarshalAs(UnmanagedType.Interface)] out IAccessible found);
    [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible of,int start,int count,[Out] object[] children,out int got);
    delegate bool Each(nint h,nint extra);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint extra);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint m,nint w,nint l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nint extra);
    static string Title(nint h){var s=new StringBuilder(200);GetWindowText(h,s,200);return s.ToString();}
    static (nint H,string T)[] Windows(string process){
        var all=new List<(nint,string)>();
        EnumWindows((h,_)=>{if(IsWindowVisible(h)){GetWindowThreadProcessId(h,out uint pid);try{using var p=Process.GetProcessById((int)pid);if(p.ProcessName.Equals(process,StringComparison.OrdinalIgnoreCase))all.Add((h,Title(h)));}catch{}}return true;},0);
        return all.ToArray();
    }
    static T Try<T>(Func<T> f,T other){try{return f();}catch(Exception){return other;}}
    static readonly Stopwatch clock=new();
    static object[] Kids(IAccessible a){int n=Try(()=>a.accChildCount,0);if(n<=0)return [];var k=new object[Math.Min(n,200)];return Try(()=>{AccessibleChildren(a,0,k.Length,k,out int got);return k.Take(got).ToArray();},[]);}
    static IAccessible? Bar(IAccessible a,int depth){
        if(clock.ElapsedMilliseconds>20000)return null;
        foreach(var k in Kids(a))if(k is IAccessible c){
            if(Try(()=>Convert.ToInt32(c.get_accRole(0)),0)==2 && !(Try(()=>c.get_accName(0),"")??"").StartsWith("System",StringComparison.Ordinal) && Kids(c).Length>2)return c;
            if(depth<7 && Bar(c,depth+1) is {} deep)return deep;
        }
        return null;
    }
    sealed record Entry(string Path,IAccessible On,object Self);
    static void Read(IAccessible menu,string path,int depth,List<Entry> all){
        foreach(var k in Kids(menu)){
            if(all.Count>=900 || clock.ElapsedMilliseconds>40000)return;
            var own=k as IAccessible;var on=own??menu;object self=own==null?k:0;
            string name=Try(()=>on.get_accName(self),"")??"";string here=name==""?path:path+" > "+name;
            if(name!="")all.Add(new(here,on,self));
            if(own!=null && depth<4)Read(own,here,depth+1,all);
        }
    }
    static List<Entry> Report(nint h,string app,string when){
        clock.Restart();var all=new List<Entry>();
        if(AccessibleObjectFromWindow(h,0xFFFFFFFC,typeof(IAccessible).GUID,out var root)!=0 || root==null){Console.WriteLine($"RESULT {app} {when}: no older interface");return all;}
        var bar=Bar(root,0);if(bar==null){Console.WriteLine($"RESULT {app} {when}: no menu bar in the older interface, {clock.ElapsedMilliseconds} ms");return all;}
        long found=clock.ElapsedMilliseconds;Read(bar,"",0,all);
        Console.WriteLine($"RESULT {app} {when}: bar after {found} ms, {all.Count} entries after {clock.ElapsedMilliseconds} ms, {all.Count(e=>e.Path.Count(c=>c=='>')>1)} of them inside a menu");
        Console.WriteLine("  "+string.Join(" ;",all.Where(e=>e.Path.Count(c=>c=='>')>1).Select(e=>e.Path).Take(40)));
        return all;
    }
    static void Choose(List<Entry> all,string app,string ends,string process){
        var e=all.FirstOrDefault(x=>x.Path.Contains(ends,StringComparison.OrdinalIgnoreCase));
        if(e==null){Console.WriteLine($"RESULT {app} choose {ends}: not listed");return;}
        var before=Windows(process).Select(w=>w.H).ToHashSet();var t=Stopwatch.StartNew();string how="returned";
        var work=Task.Run(()=>{try{e.On.accDoDefaultAction(e.Self);}catch(Exception x){how=x.GetType().Name+" "+x.Message;}});
        bool back=work.Wait(3000);long ms=t.ElapsedMilliseconds;Thread.Sleep(1500);
        var now=Windows(process).Where(w=>!before.Contains(w.H)).ToArray();
        Console.WriteLine($"RESULT {app} choose {e.Path}: {(back?how:"no answer")} after {ms} ms, new windows: {string.Join(", ",now.Select(w=>"\""+w.T+"\""))}");
        foreach(var w in now)PostMessage(w.H,0x10,0,0);Thread.Sleep(800);
    }
    static void Uia(nint h,string app){
        var t=Stopwatch.StartNew();
        foreach(AutomationElement bar in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuBar))){
            var menus=bar.FindAll(TreeScope.Children,Condition.TrueCondition).Cast<AutomationElement>().ToArray();if(menus.Length<3)continue;
            foreach(var m in menus.Take(12)){var deep=Try(()=>m.FindAll(TreeScope.Descendants,Condition.TrueCondition).Cast<AutomationElement>().Select(x=>x.Current.Name).ToArray(),[]);
                Console.WriteLine($"  UIA {app} {m.Current.Name}: {deep.Length} below: {string.Join(", ",deep.Take(8))} | patterns {string.Join(",",m.GetSupportedPatterns().Select(p=>p.ProgrammaticName.Replace("PatternIdentifiers.Pattern","")))}");}
        }
        Console.WriteLine($"  UIA {app} took {t.ElapsedMilliseconds} ms");
    }
    static void Main(string[] a){
        Console.OutputEncoding=Encoding.UTF8;string app=a[0],process=a[1];
        nint h=0;for(int i=0;i<120 && h==0;i++){Thread.Sleep(500);h=Windows(process).Where(w=>w.T.Contains(a[2])).Select(w=>w.H).FirstOrDefault();}
        if(h==0){Console.WriteLine($"RESULT {app}: no window. "+string.Join(", ",Windows(process).Select(w=>w.T)));return;}
        Thread.Sleep(5000);SetForegroundWindow(h);
        var all=Report(h,app,"closed");
        // Some programs fill a menu only when it opens, and keep the names afterwards.
        foreach(var top in all.Where(e=>e.Path.Count(c=>c=='>')==1).ToArray()){
            var work=Task.Run(()=>{try{top.On.accDoDefaultAction(top.Self);}catch(Exception x){Console.WriteLine($"  open{top.Path}: {x.GetType().Name}");}});work.Wait(2000);
            Thread.Sleep(400);foreach(var k in new byte[]{27,27}){keybd_event(k,0,0,0);keybd_event(k,0,2,0);Thread.Sleep(150);}
        }
        all=Report(h,app,"after each menu was open once");foreach(var name in a.Skip(3))Choose(all,app,name,process);
        all=Report(h,app,"a second time");
        Uia(h,app);
        Console.WriteLine("END "+app);Environment.Exit(0);
    }
}
