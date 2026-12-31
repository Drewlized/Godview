using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Accessibility;

namespace DrewOrbit;

/// <summary>
/// VLC, and LibreOffice after a menu was open once, tell the entries of closed menus through Windows' older reader. Then nothing has to open.
/// Whatever is unclear here is left to the walk through the open menus: an entry that is off, or that has a tick to look at.
/// </summary>
public static partial class Desktop
{
    [DllImport("oleacc.dll",EntryPoint="AccessibleObjectFromWindow")] static extern int OlderRoot(nint h,uint id,in Guid iid,[MarshalAs(UnmanagedType.Interface)] out IAccessible? found);
    [DllImport("oleacc.dll",EntryPoint="AccessibleChildren")] static extern int OlderChildren(IAccessible of,int start,int count,[Out] object[] children,out int got);

    sealed record OlderPart(IAccessible On,object Self)
    {
        internal string Name=>Ask(()=>On.get_accName(Self),"")??"";
        internal int Role=>Ask(()=>Convert.ToInt32(On.get_accRole(Self)),0);
        internal int State=>Ask(()=>Convert.ToInt32(On.get_accState(Self)),1);
        internal OlderPart[] Kids(){
            var on=On;
            if(Self is not 0)return [];
            int n=Ask(()=>on.accChildCount,0);if(n<=0)return [];
            var all=new object[Math.Min(n,200)];
            int got=Ask(()=>OlderChildren(on,0,all.Length,all,out int g)>=0?g:0,0);
            return all.Take(got).Select(k=>k is IAccessible own?new OlderPart(own,0):new OlderPart(on,k)).ToArray();
        }
        static T Ask<T>(Func<T> f,T other){try{return f();}catch(Exception e)when(e is COMException or ArgumentException or NotImplementedException or InvalidCastException or UnauthorizedAccessException or MissingMethodException){return other;}}
    }

    static MenuAnswer? OlderMenu(nint h,uint pid,MenuRequest ask,string agreed,CancellationToken ct,Action guard,MenuThing? was)
    {
        if(ask.On!=null || ask.Tab || ask.Steps[0].StartsWith('@'))return null;
        // A program that doesn't answer must not hold this up.
        T? Soon<T>(Func<Func<bool>,T> work,int most=1100){
            var look=Task.Run(()=>{var clock=Stopwatch.StartNew();return work(()=>clock.ElapsedMilliseconds>most);});
            try{return look.Wait(most+400,ct)?look.Result:default;}catch(AggregateException){return default;}
        }
        OlderPart? Root()=>OlderRoot(h,0xFFFFFFFC,typeof(IAccessible).GUID,out var root)==0 && root!=null?new(root,0):null;
        var (part,menu)=Soon(late=>Root() is {} root?OlderFind(root,ask,late):default,
            // All eleven menus of LibreOffice take longer than one.
            ask.Anywhere && AutomationClass(h).StartsWith("SALFRAME",StringComparison.Ordinal)?3000:1100);
        // LibreOffice fills a menu when it opens for the first time and keeps it then.
        if(part==null && !(ask.OwnWords && ask.Anywhere) && AutomationClass(h).StartsWith("SALFRAME",StringComparison.Ordinal)){
            var tops=Soon(late=>Root() is {} root && OlderBar(root,late) is {} bar?bar.Kids().Where(k=>k.Name!="" && (ask.Anywhere || MenuRequest.Fits(ask.Steps[0],k.Name)>=2)).Take(14).ToArray():null)??[];
            foreach(var top in tops){
                Focus(h);guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
                var before=WindowsOfProcess(pid);
                bool Open()=>WindowsOfProcess(pid).Except(before).Any(w=>AutomationClass(w).StartsWith("SALTMP",StringComparison.Ordinal));
                var open=Task.Run(()=>top.On.accDoDefaultAction(top.Self));
                try{open.Wait(1000,ct);}catch(AggregateException){continue;}
                if(!Until(Open,700,ct))continue;
                if(ct.WaitHandle.WaitOne(150))ct.ThrowIfCancellationRequested();
                for(int i=0;i<3 && Open();i++){guard();SendEscape(ct);Until(()=>!Open(),250,ct);}
            }
            // Every entry of eleven full menus takes a while to read.
            if(tops.Length>0)(part,menu)=Soon(late=>Root() is {} root?OlderFind(root,ask,late):default,4000);
        }
        if(part is not {} entry)return null;
        string label=entry.Name;
        string name=Regex.Replace(Clean(label.Split('\t')[0],60),@"(?:\s+(?:(?:Ctrl|Alt|Shift)\s*\+\s*\S.*|F\d{1,2}))$|(?:…|\.{3})$","").TrimEnd('.','…',' ');
        Focus(h);guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
        menu??="";
        if(MenuNeedsYes(label,"",ask,menu) && MenuHold(label,name,agreed,MenuLook(h,ct),was,ask.Guessed?$" in the {MenuTitle(MenuRequest.Label(menu))} menu":"",menu==""?ask.Steps[0]:menu,Name(h),ask) is {} held)return held;
        if(Check(h)!=pid || entry.Name!=label)return null;
        var press=Task.Run(()=>entry.On.accDoDefaultAction(entry.Self));
        // It answers only when the window that this opens is closed again.
        try{press.Wait(1200,ct);}// It may have been carried out all the same, so no other way chooses it again.
        catch(AggregateException){return new($"I chose “{name}”, but the program gave an error. Please check it.");}
        MenuTrip.Trace?.Invoke($"menu older “{label}” in “{menu}”");
        return new($"Chose “{name}”{(menu==""?"":$" in the {MenuTitle(MenuRequest.Label(menu))} menu")}."+MenuTrip.After(h,pid,ct,Regex.IsMatch(label,@"(?:…|\.{2,})(?:\s|$)")));
    }
    static OlderPart? OlderBar(OlderPart of,Func<bool> late,int depth=0)
    {
        const int bars=2;
        foreach(var k in of.Kids()){
            if(late())return null;
            if(k.Role==bars && !k.Name.StartsWith("System",StringComparison.Ordinal) && k.Kids().Length>2)return k;
            if(depth<5 && OlderBar(k,late,depth+1) is {} deep)return deep;
        }
        return null;
    }
    static (OlderPart? Entry,string Menu) OlderFind(OlderPart root,MenuRequest ask,Func<bool> late)
    {
        if(OlderBar(root,late) is not {} bar)return default;
        // Some give a menu one part in between that holds the entries.
        OlderPart[] Inside(OlderPart menu){var kids=menu.Kids();return kids.Length==1 && kids[0].Name=="" ?kids[0].Kids():kids;}
        var found=new List<(OlderPart,string)>();
        void All(OlderPart[] at,string said,string top,int depth){
            foreach(var k in at){
                if(late())return;
                var kids=Inside(k);string name=k.Name;
                if(kids.Length>0){if(depth<4)All(kids,said,top==""?name:top,depth+1);}
                else if(depth>0 && MenuRequest.Fits(said,name)>=2)found.Add((k,top));
            }
        }
        var at=Inside(bar);string first="";
        if(ask.Anywhere)All(at,ask.Steps[0],"",0);
        else{
            for(int step=0;step<ask.Steps.Length-1;step++){
                var names=at.Select(k=>k.Name).ToArray();
                int place=MenuRequest.Choose(ask.Steps[step],names,step>0);
                if(place<0 || late())return default;
                if(step==0)first=names[place];
                at=Inside(at[place]);
                if(at.Length==0)return default;
            }
            var last=at.Select(k=>k.Name).ToArray();
            int leaf=MenuRequest.Choose(ask.Steps[^1],last,false);
            if(leaf==-1)All(at,ask.Steps[^1],first,1);
            else if(leaf>=0 && Inside(at[leaf]).Length==0)found.Add((at[leaf],first));
        }
        MenuTrip.Trace?.Invoke($"menu older look “{string.Join(" > ",ask.Steps)}”: {found.Count}{(late()?" late":"")}{string.Concat(found.Take(4).Select(f=>$" · “{f.Item1.Name}” in “{f.Item2}” state {f.Item1.State:x}"))} · {string.Join(", ",at.Take(20).Select(k=>k.Name))}");
        // The same entry can be in two menus. One that is turned off is not the one that was meant.
        // VLC and LibreOffice say of every entry in a closed menu that it is out of sight, so there only "turned off" counts.
        int unfit=Regex.IsMatch(ask.App,@"^(?:vlc|soffice(?:\.bin)?)$",RegexOptions.IgnoreCase)?1:1|0x8000;
        if(found.Count>1)found.RemoveAll(f=>(f.Item1.State&unfit)!=0);
        if(late() || found.Count!=1 || (found[0].Item1.State&unfit)!=0)return default;
        return found[0];
    }
}
