using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>The app that owns a window, in lower case, or "" when it is gone.</summary>
    internal static string AppOf(IntPtr h)
    {
        if(h==0)return "";
        try{GetWindowThreadProcessId(h,out uint pid);return ProcessName(pid);}
        catch(Exception e)when(e is ArgumentException or InvalidOperationException){return "";}
    }
    internal static bool FolderWindow(IntPtr h)=>h!=0 && AutomationClass(h)=="CabinetWClass";
    /// <summary>Visible windows of one app, the front one first.</summary>
    internal static IntPtr[] WindowsOf(string app)=>Windows().Where(h=>AppOf(h)==app).ToArray();
}

/// <summary>
/// File Explorer through its own COM objects. Every method must run on an STA thread.
/// Object ids, method order and flags were checked against Microsoft's Win32 metadata.
/// </summary>
internal sealed class ExplorerShell:IExplorer
{
    static bool Com(Exception e)=>e is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or UnauthorizedAccessException or ArgumentException or NotImplementedException;
    static List<(nint Window,object Browser,string Title,string Folder)> Tabs()
    {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;
        var tabs=new List<(nint,object,string,string)>();
        foreach(dynamic? window in shell.Windows()){
            try{
                if(window==null)continue;
                nint h=(nint)Convert.ToInt64(window.HWND);
                if(!Desktop.FolderWindow(h))continue;
                dynamic folder=window.Document.Folder;
                string path=(string)folder.Self.Path;
                tabs.Add((h,(object)window,(string)folder.Title,path));
            }catch(Exception e)when(Com(e)){/* It closed, or it isn't a folder. */}
        }
        return tabs;
    }
    // Tabs share one window. Only the one that is in view may be used.
    static IEnumerable<(nint Window,object Browser,string Title,string Folder)> Visible()
    {
        var order=Desktop.WindowsOf("explorer");
        foreach(var group in Tabs().GroupBy(t=>t.Window).OrderBy(g=>Array.IndexOf(order,g.Key) is var i && i<0?int.MaxValue:i)){
            var tabs=group.ToArray();
            int at=Desktop.VisibleExplorerTab(Desktop.Name(group.Key),tabs.Select(t=>(t.Title,t.Folder)).ToArray());
            if(at>=0)yield return tabs[at];
            // One that is behind others is only left out.
            else if(order.Length>0 && group.Key==order[0])throw new InvalidOperationException("I couldn’t tell which File Explorer tab is in view. Open that folder in its own window first.");
        }
    }
    static string Real(string path)=>Path.IsPathFullyQualified(path) && !path.StartsWith("::") && PcFiles.Local(path) && Directory.Exists(path)?path:"";
    public ExplorerView[] Views()=>Visible().Select(t=>{
        var chosen=new List<string>();
        dynamic items=((dynamic)t.Browser).Document.SelectedItems();
        foreach(dynamic item in items){
            chosen.Add((string)item.Path);
            if(chosen.Count>5000)throw new InvalidOperationException("More than 5,000 items are selected. Select fewer and ask again.");
        }
        return new ExplorerView(t.Window,Real(t.Folder),new FoundFile(t.Title,default,default).Name,chosen.ToArray());
    }).ToArray();
    // Looks the folder up again, because the person may have moved on while a question was open.
    static dynamic Find(ExplorerView view)
    {
        foreach(var tab in Visible())
            if(tab.Window==view.Window && (view.Folder!=""?tab.Folder.Equals(view.Folder,StringComparison.OrdinalIgnoreCase):new FoundFile(tab.Title,default,default).Name==view.Title))return tab.Browser;
        throw new InvalidOperationException("That folder is no longer in view.");
    }
    static IFolderView2 View(ExplorerView view)
    {
        Marshal.ThrowExceptionForHR(Browser(view).QueryActiveShellView(out object shown));
        return (IFolderView2)shown;
    }
    static IShellBrowser Browser(ExplorerView view)
    {
        var services=(IServices)(object)Find(view);
        Guid service=new("4C96BE40-915C-11CF-99D3-00AA004AE837"),wanted=typeof(IShellBrowser).GUID;
        Marshal.ThrowExceptionForHR(services.QueryService(ref service,ref wanted,out object browser));
        return (IShellBrowser)browser;
    }

    public string[] Order(ExplorerView view)
    {
        Guid array=typeof(IShellItems).GUID;
        // Everything in the view, in the order it is shown.
        Marshal.ThrowExceptionForHR(View(view).Items(0x80000002,ref array,out object found));
        var items=(IShellItems)found;
        Marshal.ThrowExceptionForHR(items.GetCount(out uint count));
        var paths=new List<string>();
        for(uint i=0;i<Math.Min(count,5000);i++)
            if(items.GetItemAt(i,out var item)==0 && PathOf(item) is {Length:>0} path)paths.Add(path);
        return paths.ToArray();
    }
    static readonly Guid Storage=new("B725F130-47EF-101A-A5F1-02608C9EEBAC");
    public string? Sort(ExplorerView view,string column,bool down)
    {
        var shown=View(view);
        var wanted=new SortColumn{Set=Storage,Id=column switch{"name"=>10,"size"=>12,"type"=>4,"created"=>15,_=>14},Direction=down?-1:1};
        int result=shown.SetSortColumns([wanted],1);
        if(result<0)return "File Explorer didn’t accept that order for this folder.";
        var now=new SortColumn[1];
        return shown.GetSortColumns(now,1)==0 && now[0].Id==wanted.Id && now[0].Set==Storage && now[0].Direction==wanted.Direction?null:"I asked File Explorer to sort, but it kept another order.";
    }
    public string? Show(ExplorerView view,string how)
    {
        var (mode,size)=how switch{"details"=>(4,-1),"list"=>(3,-1),"tiles"=>(6,-1),"content"=>(8,-1),"small icons"=>(1,16),"medium icons"=>(1,48),"extra large icons"=>(1,256),_=>(1,96)};
        var shown=View(view);
        if(shown.SetCurrentViewModeAndIconSize(mode,size)<0)return "File Explorer didn’t accept that view for this folder.";
        return shown.GetCurrentViewMode(out uint now)==0 && (now==mode || mode==1 && now is 1 or 2 or 5)?null:"I asked File Explorer to change the view, but it kept another one.";
    }
    public void Mark(ExplorerView view,string path,bool on,bool clear)
    {
        dynamic shown=Find(view).Document;
        dynamic? item=shown.Folder.ParseName(Path.GetFileName(path));
        if(item==null)throw new InvalidOperationException("File Explorer doesn’t show it");
        shown.SelectItem(item,(on?1|8:0)|(clear?4:0));
    }
    public void Clear(ExplorerView view)
    {
        dynamic shown=Find(view).Document;
        dynamic items=shown.SelectedItems();
        // Without "select", "deselect the others" leaves nothing.
        if((int)items.Count>0)shown.SelectItem(items.Item(0),4);
    }
    public string? Place(string name)
    {
        string path=name switch{
            "downloads"=>PcFiles.Downloads(),"desktop"=>Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"documents"=>Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "pictures"=>Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"videos"=>Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"music"=>Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            "onedrive"=>Environment.GetEnvironmentVariable("OneDrive")??"",_=>""};
        return path==""?null:Path.TrimEndingDirectorySeparator(path);
    }

    // While results are shown, the window no longer says which folder they come from.
    static readonly Dictionary<nint,(string Folder,string Title)> searches=[];
    /// <summary>The documented address of a search in one folder. Everything the person said is escaped.</summary>
    internal static string SearchAddress(string folder,string words)=>"search-ms:query="+Uri.EscapeDataString(words)+"&crumb=location:"+Uri.EscapeDataString(folder)+"&displayname="+Uri.EscapeDataString("“"+words+"” in "+Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)));
    public string Searched(ExplorerView view)=>searches.TryGetValue(view.Window,out var at) && at.Title==view.Title && Directory.Exists(at.Folder)?at.Folder:"";
    /// <summary>Goes there in the window that is open. False when File Explorer doesn't take it that way.</summary>
    static bool GoTo(ExplorerView view,string address)
    {
        Marshal.ThrowExceptionForHR(SHParseDisplayName(address,0,out nint list,0,out _));
        // 1 is the same window. Asked by its address, File Explorer shows a search in another one.
        try{return Browser(view).BrowseObject(list,1)>=0;}catch(Exception e)when(Com(e)){return false;}finally{Marshal.FreeCoTaskMem(list);}
    }
    /// <summary>A title with exactly these words, not one from an earlier search such as "pancakes" for "cake".</summary>
    internal static bool TitleOf(string title,string words)=>title.Equals(words,StringComparison.OrdinalIgnoreCase) || title.Contains("“"+words+"”",StringComparison.OrdinalIgnoreCase) || title.StartsWith(words+" - ",StringComparison.OrdinalIgnoreCase);
    public (string? Why,bool Nothing) Search(ExplorerView view,string words)
    {
        var at=Searched(view)==view.Folder?view with{Folder=""}:view;
        dynamic tab=Find(at);string address=SearchAddress(view.Folder,words);
        var before=Tabs().Select(t=>t.Window).ToHashSet();
        bool here=GoTo(at,address);
        if(!here)tab.Navigate(address);
        long began=Environment.TickCount64;
        for(long end=began+6000;Environment.TickCount64<end;System.Threading.Tasks.Task.Delay(150).Wait()){
            if(here && Environment.TickCount64-began>2000){here=false;tab.Navigate(address);}
            // The same window, or a new one when Windows prefers that. Results have no ordinary folder.
            var shown=Tabs().FirstOrDefault(t=>Real(t.Folder)=="" && TitleOf(t.Title,words) && (t.Window==view.Window || !before.Contains(t.Window)));
            if(shown.Window==0)continue;
            // Windows gives the number of a closed window to another one later.
            foreach(var old in searches.Keys.Where(w=>!Desktop.StillOpen(w)).ToArray())searches.Remove(old);
            searches[shown.Window]=(view.Folder,new FoundFile(shown.Title,default,default).Name);
            if(shown.Window!=view.Window && !Desktop.WatchShow(shown.Window))return ("The results are open, behind your other windows.",false);
            // Results come in one after another. Without one in this time, the person hears it, and the search goes on.
            for(long wait=Environment.TickCount64+2500;Environment.TickCount64<wait;System.Threading.Tasks.Task.Delay(150).Wait())
                try{if((int)((dynamic)shown.Browser).Document.Folder.Items().Count>0)return (null,false);}catch(Exception e)when(Com(e)){}
            return (null,true);
        }
        return ("I asked File Explorer to search, but I can’t see the results yet.",false);
    }
    public string? Properties(ExplorerView view,string? path)
    {
        dynamic? item;
        // Results have no folder of their own, so the item is asked from the folder where it really is.
        if((path==null?view.Folder!="" && Searched(view)==view.Folder:view.Folder=="") && (path??view.Folder) is var real && (File.Exists(real) || Directory.Exists(real))){
            // Through the window itself, so that File Explorer opens the box and it stays when GODVIEW closes.
            dynamic shell=Find(view with{Folder=""}).Document.Application;
            item=path==null?shell.NameSpace(real)?.Self:shell.NameSpace(Path.GetDirectoryName(real))?.ParseName(Path.GetFileName(real));
        }
        else{
            dynamic folder=Find(view).Document.Folder;
            item=path==null?folder.Self:folder.ParseName(Path.GetFileName(path));
        }
        if(item==null)return "File Explorer doesn’t show it any more.";
        static nint[] Boxes()=>Desktop.WindowsOf("explorer").Where(h=>Desktop.AutomationClass(h)=="#32770").ToArray();
        var before=Boxes();
        // File Explorer opens it itself, so it stays when GODVIEW closes. The verb's name is the same in every language.
        item.InvokeVerb("properties");
        for(long end=Environment.TickCount64+6000;Environment.TickCount64<end;System.Threading.Tasks.Task.Delay(100).Wait())
            if(Boxes().Except(before).FirstOrDefault() is not 0 and var box)return Desktop.WatchShow(box)?null:"The properties are open, behind your other windows.";
        return "I asked File Explorer for the properties, but I can’t see them yet.";
    }

    public string? OpenFolder(string folder)=>new WatchEyes().OpenFolder(folder);
    public string? OpenFile(string path)=>new WatchEyes().OpenFile(path);
    const uint Quiet=0x4|0x10|0x400,Recycled=0x80000,StopEarly=0x100000,CanUndo=0x20000000;
    public string Recycle(string path)
    {
        Guid kind=typeof(IShellItem).GUID;
        Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path,0,ref kind,out var item));
        var work=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new("3AD05575-8857-4850-9277-11B85BDB8E09"),true)!)!;
        try{
            Marshal.ThrowExceptionForHR(work.SetOperationFlags(Quiet|Recycled|StopEarly|CanUndo));
            var guard=new BinOnly();
            Marshal.ThrowExceptionForHR(work.DeleteItem(item,guard));
            int result=work.PerformOperations();
            if(guard.Refused)throw new InvalidOperationException("this drive has no Recycle Bin for it, and I don’t delete for good");
            if(result<0)Marshal.ThrowExceptionForHR(result);
            if(work.GetAnyOperationsAborted(out bool aborted)<0 || aborted || guard.Result<0)throw new InvalidOperationException("Windows did not move it");
            return guard.Bin;
        }finally{Marshal.FinalReleaseComObject(work);}
    }
    static string PathOf(IShellItem item)
    {
        if(item.GetDisplayName(0x80058000,out nint text)!=0)return "";
        try{return Marshal.PtrToStringUni(text)??"";}finally{Marshal.FreeCoTaskMem(text);}
    }
    /// <summary>Windows says before each deletion whether the Recycle Bin will take it. An error here cancels the deletion.</summary>
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    sealed class BinOnly:IProgress
    {
        internal bool Refused;internal int Result;internal string Bin="";
        public int PreDeleteItem(uint flags,IShellItem item){if((flags&0x80)!=0)return 0;Refused=true;return unchecked((int)0x80004004);}
        public int PostDeleteItem(uint flags,IShellItem item,int result,IShellItem? made){Result=result;if(result>=0 && made!=null)Bin=PathOf(made);return 0;}
        public int StartOperations()=>0;public int FinishOperations(int result)=>0;
        public int PreRenameItem(uint f,IShellItem i,string? n)=>0;public int PostRenameItem(uint f,IShellItem i,string? n,int r,IShellItem? m)=>0;
        public int PreMoveItem(uint f,IShellItem i,IShellItem d,string? n)=>0;public int PostMoveItem(uint f,IShellItem i,IShellItem d,string? n,int r,IShellItem? m)=>0;
        public int PreCopyItem(uint f,IShellItem i,IShellItem d,string? n)=>0;public int PostCopyItem(uint f,IShellItem i,IShellItem d,string? n,int r,IShellItem? m)=>0;
        public int PreNewItem(uint f,IShellItem d,string? n)=>0;public int PostNewItem(uint f,IShellItem d,string? n,string? t,uint a,int r,IShellItem? m)=>0;
        public int UpdateProgress(uint total,uint done)=>0;public int ResetTimer()=>0;public int PauseTimer()=>0;public int ResumeTimer()=>0;
    }

    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHParseDisplayName(string name,nint context,out nint list,uint ask,out uint got);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path,nint context,ref Guid kind,out IShellItem item);
    [StructLayout(LayoutKind.Sequential)] internal struct SortColumn{public Guid Set;public uint Id;public int Direction;}

    [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServices{[PreserveSig] int QueryService(ref Guid service,ref Guid kind,[MarshalAs(UnmanagedType.IUnknown)] out object found);}
    [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellBrowser{
        void GetWindow();void ContextSensitiveHelp();void InsertMenusSB();void SetMenuSB();void RemoveMenusSB();void SetStatusTextSB();void EnableModelessSB();
        void TranslateAcceleratorSB();[PreserveSig] int BrowseObject(nint list,uint how);void GetViewStateStream();void GetControlWindow();void SendControlMsg();
        [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);}
    // Only the methods in use have real parameters. The others keep the order.
    [ComImport,Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFolderView2{
        [PreserveSig] int GetCurrentViewMode(out uint mode);void SetCurrentViewMode();void GetFolder();void Item();void ItemCount();
        [PreserveSig] int Items(uint which,ref Guid kind,[MarshalAs(UnmanagedType.IUnknown)] out object items);
        void GetSelectionMarkedItem();void GetFocusedItem();void GetItemPosition();void GetSpacing();void GetDefaultSpacing();void GetAutoArrange();void SelectItem();void SelectAndPositionItems();
        void SetGroupBy();void GetGroupBy();void SetViewProperty();void GetViewProperty();void SetTileViewProperties();void SetExtendedTileViewProperties();void SetText();
        void SetCurrentFolderFlags();void GetCurrentFolderFlags();void GetSortColumnCount();
        [PreserveSig] int SetSortColumns([MarshalAs(UnmanagedType.LPArray,SizeParamIndex=1)] SortColumn[] columns,int count);
        [PreserveSig] int GetSortColumns([Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=1)] SortColumn[] columns,int count);
        void GetItem();void GetVisibleItem();void GetSelectedItem();void GetSelection();void GetSelectionState();void InvokeVerbOnSelection();
        [PreserveSig] int SetCurrentViewModeAndIconSize(int mode,int size);}
    [ComImport,Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItems{
        void BindToHandler();void GetPropertyStore();void GetPropertyDescriptionList();void GetAttributes();
        [PreserveSig] int GetCount(out uint count);[PreserveSig] int GetItemAt(uint index,out IShellItem item);}
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItem{void BindToHandler();void GetParent();[PreserveSig] int GetDisplayName(uint form,out nint name);}
    [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation{
        void Advise();void Unadvise();[PreserveSig] int SetOperationFlags(uint flags);void SetProgressMessage();void SetProgressDialog();void SetProperties();void SetOwnerWindow();
        void ApplyPropertiesToItem();void ApplyPropertiesToItems();void RenameItem();void RenameItems();void MoveItem();void MoveItems();void CopyItem();void CopyItems();
        [PreserveSig] int DeleteItem(IShellItem item,IProgress sink);void DeleteItems();void NewItem();[PreserveSig] int PerformOperations();
        [PreserveSig] int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);}
    [ComImport,Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IProgress{
        [PreserveSig] int StartOperations();[PreserveSig] int FinishOperations(int result);
        [PreserveSig] int PreRenameItem(uint flags,IShellItem item,[MarshalAs(UnmanagedType.LPWStr)] string? name);
        [PreserveSig] int PostRenameItem(uint flags,IShellItem item,[MarshalAs(UnmanagedType.LPWStr)] string? name,int result,IShellItem? made);
        [PreserveSig] int PreMoveItem(uint flags,IShellItem item,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string? name);
        [PreserveSig] int PostMoveItem(uint flags,IShellItem item,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string? name,int result,IShellItem? made);
        [PreserveSig] int PreCopyItem(uint flags,IShellItem item,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string? name);
        [PreserveSig] int PostCopyItem(uint flags,IShellItem item,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string? name,int result,IShellItem? made);
        [PreserveSig] int PreDeleteItem(uint flags,IShellItem item);
        [PreserveSig] int PostDeleteItem(uint flags,IShellItem item,int result,IShellItem? made);
        [PreserveSig] int PreNewItem(uint flags,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string? name);
        [PreserveSig] int PostNewItem(uint flags,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string? name,[MarshalAs(UnmanagedType.LPWStr)] string? template,uint attributes,int result,IShellItem? made);
        [PreserveSig] int UpdateProgress(uint total,uint done);[PreserveSig] int ResetTimer();[PreserveSig] int PauseTimer();[PreserveSig] int ResumeTimer();}
}
