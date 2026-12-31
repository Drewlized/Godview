using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>
/// Windows' own window for opening a file, as nearly every program and every browser uses it. The path goes in as one
/// message, so no key is pressed, nothing is copied and the keyboard stays where it is.
/// </summary>
public static partial class Desktop
{
    /// <summary>The window and page the person was looking at when the question was asked.</summary>
    internal sealed record AttachPlace(IntPtr Window,string Title,PageMark? Page);
    internal static AttachPlace PlaceOf(IntPtr h)=>new(h,Name(h),CurrentPage(h));
    internal static bool StillAt(AttachPlace p)=>IsWindow(p.Window) && SameView(p.Title,Name(p.Window),p.Page,()=>CurrentPage(p.Window));

    const int NameBox=1148,OpenButton=1; // Fixed numbers of Windows. The window for saving has another box.
    [DllImport("user32.dll",EntryPoint="IsWindow")] static extern bool Exists(IntPtr h);
    [DllImport("user32.dll",EntryPoint="GetDlgItem")] static extern IntPtr DialogItem(IntPtr dialog,int id);
    [DllImport("user32.dll",EntryPoint="PostMessageW",SetLastError=true)] static extern bool Post(IntPtr h,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr SendText(IntPtr h,uint message,IntPtr w,string text,uint flags,uint timeout,out UIntPtr result);
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr ReadText(IntPtr h,uint message,IntPtr w,StringBuilder text,uint flags,uint timeout,out UIntPtr result);

    static string KindOf(IntPtr h){var b=new StringBuilder(64);GetClassName(h,b,b.Capacity);return b.ToString();}
    static IntPtr NameField(IntPtr dialog)
    {
        IntPtr box=DialogItem(dialog,NameBox);
        if(box==0)return 0;
        if(KindOf(box)=="Edit")return box;
        // A list with a text box in it, in one or two layers.
        for(int i=0;i<2 && box!=0;i++){
            if(FindWindowEx(box,0,"Edit",null) is var edit && edit!=0)return edit;
            box=FindWindowEx(box,0,"ComboBox",null);
        }
        return 0;
    }
    static bool OpensFiles(IntPtr h)=>IsWindowVisible(h) && KindOf(h)=="#32770" && NameField(h)!=0 && DialogItem(h,OpenButton)!=0;

    /// <summary>The open window for choosing a file that belongs to this window, or 0. A browser shows it from a process of its own, so the owner counts.</summary>
    internal static IntPtr FileWindow(IntPtr h)
    {
        if(h==0)return 0;
        if(OpensFiles(h))return h;
        IntPtr root=GetAncestor(h,3),found=0;
        EnumWindows((w,_)=>{
            if(w!=h && GetAncestor(w,3)==root && OpensFiles(w))found=w;
            return found==0;
        },IntPtr.Zero);
        return found;
    }
    /// <summary>Puts the path in and presses Open. Null when the window closed, otherwise a plain reason.</summary>
    internal static string? ChooseFile(IntPtr dialog,string path,Action ready,CancellationToken token)
    {
        Check(dialog);
        IntPtr field=NameField(dialog);
        if(field==0)return "That window for choosing a file has no place for a name.";
        // It fills itself while it opens, and would empty the box again.
        for(int i=0;i<40 && !IsWindowEnabled(field);i++)Pause(25);
        bool Put(){
            ready();token.ThrowIfCancellationRequested();
            if(SendText(field,0x000C,0,path,2,1500,out _)==0)return false; // Set the text.
            Pause(120);
            return Same();
        }
        bool Same(){var now=new StringBuilder(1024);return ReadText(field,0x000D,now.Capacity,now,2,1500,out _)!=0 && now.ToString()==path;}
        void Pause(int ms){if(token.WaitHandle.WaitOne(ms))token.ThrowIfCancellationRequested();}
        bool put=false;
        for(int i=0;i<4 && !put;i++)put=Put();
        if(!put)return "The window for choosing a file didn’t take the name. It is still open.";
        for(int press=0;press<2;press++){
            ready();token.ThrowIfCancellationRequested();
            // The first is what the button itself reports. The second is for a window that only listens to its button.
            if(press==0)Post(dialog,0x0111,OpenButton,DialogItem(dialog,OpenButton));
            else if(!Same() || Complaint(dialog)!=0)break;
            else Post(DialogItem(dialog,OpenButton),0x00F5,0,0);
            for(int i=0;i<60;i++){
                if(!Exists(dialog) || !IsWindowVisible(dialog))return null;
                if(i>10 && Complaint(dialog)!=0)return "Windows has a message about that file. Please look at it. The window for choosing a file is still open.";
                Pause(50);
            }
        }
        return "The window for choosing a file is still open, so nothing was attached.";
    }
    static IntPtr Complaint(IntPtr dialog)
    {
        IntPtr found=0;
        EnumWindows((w,_)=>{if(w!=dialog && IsWindowVisible(w) && KindOf(w)=="#32770" && GetWindow(w,4)==dialog)found=w;return found==0;},IntPtr.Zero);
        return found;
    }

    internal sealed record AttachLook(int Pick,string[] Labels,string[] Same,object? View,bool Asks=false);
    /// <summary>Reads the window and chooses the button for a file. Before: names that were there before a menu opened.</summary>
    internal static AttachLook LookForAttach(IntPtr h,string kind,string field,string[] terms,string[]? before,CancellationToken token)
    {
        menusToo=true;
        Inspect(h,token);
        var view=current;
        if(view==null || view.Window!=h)return new(-1,[],[],null);
        var items=view.Items.Select(i=>new AttachButton.Seen(i.Kind,i.Full.Length>0?i.Full:i.Label)).ToArray();
        var fresh=items.Select(i=>before!=null && before.Contains(i.Label)?new AttachButton.Seen("",""):i).ToArray();
        var (pick,same)=AttachButton.Choose(fresh,before!=null,kind,field,terms);
        return new(pick,items.Select(i=>i.Label).ToArray(),same.Select(i=>items[i].Label).ToArray(),view,pick>=0 && AttachButton.NeedsAsking(items[pick].Label,OpensMenu(view.Items[pick])));
    }
    static bool OpensMenu(Item item)
    {
        // The large half of a split button does its own thing.
        try{return !(item.Kind=="SplitButton" && item.Element.TryGetCurrentPattern(InvokePattern.Pattern,out _)) && item.Element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p) && ((ExpandCollapsePattern)p).Current.ExpandCollapseState!=ExpandCollapseState.LeafNode;}
        catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return false;}
    }
    internal static void PressAttach(IntPtr h,AttachLook look,Action<bool> gate,CancellationToken token)=>
        Execute(h,"click","#"+(look.Pick+1),0,0,token,true,null,gate,look.View);
    /// <summary>A file field further down the page. Only the view moves.</summary>
    internal static bool ShowAttach(IntPtr h,string kind,string field,string[] terms,CancellationToken token)
    {
        try{
            var root=Browser(h)?WebPage(h):AutomationElement.FromHandle(h);
            var all=root.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                new PropertyCondition(AutomationElement.IsOffscreenProperty,true),new PropertyCondition(AutomationElement.IsScrollItemPatternAvailableProperty,true))).Cast<AutomationElement>().Take(400).ToArray();
            token.ThrowIfCancellationRequested();
            var (pick,_)=AttachButton.Choose(all.Select(a=>new AttachButton.Seen("Button",a.Current.Name??"")).ToArray(),false,kind,field,terms);
            if(pick<0 || !all[pick].TryGetCurrentPattern(ScrollItemPattern.Pattern,out var scroll))return false;
            ((ScrollItemPattern)scroll).ScrollIntoView();
            return true;
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return false;}
    }
    /// <summary>How many places in the window show this file's name.</summary>
    /// <param name="chooser">An open window for choosing. Its own list may show the file too, and it belongs to the program behind it.</param>
    internal static int ShowsFile(IntPtr h,string file,IntPtr chooser=0)
    {
        if(chooser!=0 && !Browser(h) && ShowsFile(h,file) is >0 and var all)return Math.Max(0,all-Math.Max(0,ShowsFile(chooser,file)));
        try{
            var root=Browser(h)?WebPage(h):AutomationElement.FromHandle(h);
            var cache=new CacheRequest();cache.Add(AutomationElement.NameProperty);
            using(cache.Activate())
                return root.FindAll(TreeScope.Descendants,new NotCondition(new PropertyCondition(AutomationElement.NameProperty,""))).Cast<AutomationElement>().Take(6000)
                    .Count(a=>a.Cached.Name is {} n && n.Length<600 && AttachWords.Shows(n,file));
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){return -1;}
    }
}
