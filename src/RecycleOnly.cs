using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace DrewOrbit;

/// <summary>Sends one file or folder to the Recycle Bin, or leaves it where it is. It never deletes for good.</summary>
internal static class RecycleOnly
{
    const uint Recycle=0x80; // TSF_DELETE_RECYCLE_IF_POSSIBLE
    /// <summary>Windows leaves the mark out for anything that would be erased: too big, or no bin on that drive.</summary>
    internal static bool Allowed(uint flags)=>(flags&Recycle)!=0;

    internal static void Send(string path){
        Exception? failure=null;
        // This Windows service works only on a single-threaded apartment.
        var worker=new Thread(()=>{try{SendCore(path);}catch(Exception e){failure=e;}}){IsBackground=true};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();worker.Join();
        if(failure!=null)throw new IOException("The Recycle Bin didn’t take it.",failure);
    }
    static void SendCore(string path){
        IFileOperation? work=null;IShellItem? item=null;
        try{
            work=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new("3ad05575-8857-4850-9277-11b85bdb8e09"),true)!)!;
            // No windows, stop at the first failure, recycle, and add it to Explorer's own undo.
            work.SetOperationFlags(0x20000000|0x100000|0x80000|0x614|0x40);
            SHCreateItemFromParsingName(path,0,typeof(IShellItem).GUID,out item);
            var guard=new Guard();
            work.DeleteItem(item,guard);
            work.PerformOperations();
            work.GetAnyOperationsAborted(out bool aborted);
            if(aborted || !guard.Asked)throw new IOException("Windows stopped before recycling.");
        }finally{
            if(item!=null)Marshal.FinalReleaseComObject(item);
            if(work!=null)Marshal.FinalReleaseComObject(work);
        }
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,IntPtr context,[MarshalAs(UnmanagedType.LPStruct)] Guid iid,[MarshalAs(UnmanagedType.Interface)] out IShellItem item);

    [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem{}
    // Every method up to the last one used, in the order of the Windows SDK.
    [ComImport,Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation{
        void Advise();void Unadvise();
        void SetOperationFlags(uint flags);
        void SetProgressMessage();void SetProgressDialog();void SetProperties();void SetOwnerWindow();
        void ApplyPropertiesToItem();void ApplyPropertiesToItems();void RenameItem();void RenameItems();
        void MoveItem();void MoveItems();void CopyItem();void CopyItems();
        void DeleteItem(IShellItem item,IFileOperationProgressSink sink);
        void DeleteItems();void NewItem();
        void PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }
    [ComImport,Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperationProgressSink{
        [PreserveSig] int StartOperations();
        [PreserveSig] int FinishOperations(int result);
        [PreserveSig] int PreRenameItem(uint flags,IntPtr item,IntPtr name);
        [PreserveSig] int PostRenameItem(uint flags,IntPtr item,IntPtr name,int result,IntPtr made);
        [PreserveSig] int PreMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name);
        [PreserveSig] int PostMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int result,IntPtr made);
        [PreserveSig] int PreCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name);
        [PreserveSig] int PostCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int result,IntPtr made);
        [PreserveSig] int PreDeleteItem(uint flags,IntPtr item);
        [PreserveSig] int PostDeleteItem(uint flags,IntPtr item,int result,IntPtr made);
        [PreserveSig] int PreNewItem(uint flags,IntPtr folder,IntPtr name);
        [PreserveSig] int PostNewItem(uint flags,IntPtr folder,IntPtr name,IntPtr template,uint attributes,int result,IntPtr made);
        [PreserveSig] int UpdateProgress(uint total,uint done);
        [PreserveSig] int ResetTimer();
        [PreserveSig] int PauseTimer();
        [PreserveSig] int ResumeTimer();
    }
    // Windows asks this before each item. An error here stops everything before that item is touched.
    sealed class Guard:IFileOperationProgressSink{
        const int Abort=unchecked((int)0x80004004);
        internal bool Asked{get;private set;}
        public int PreDeleteItem(uint flags,IntPtr item){Asked=true;return Allowed(flags)?0:Abort;}
        public int PostDeleteItem(uint flags,IntPtr item,int result,IntPtr made)=>0;
        public int StartOperations()=>0;public int FinishOperations(int result)=>0;
        // Nothing else belongs to this work.
        public int PreRenameItem(uint flags,IntPtr item,IntPtr name)=>Abort;
        public int PostRenameItem(uint flags,IntPtr item,IntPtr name,int result,IntPtr made)=>0;
        public int PreMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name)=>Abort;
        public int PostMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int result,IntPtr made)=>0;
        public int PreCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name)=>Abort;
        public int PostCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int result,IntPtr made)=>0;
        public int PreNewItem(uint flags,IntPtr folder,IntPtr name)=>Abort;
        public int PostNewItem(uint flags,IntPtr folder,IntPtr name,IntPtr template,uint attributes,int result,IntPtr made)=>0;
        public int UpdateProgress(uint total,uint done)=>0;
        public int ResetTimer()=>0;public int PauseTimer()=>0;public int ResumeTimer()=>0;
    }
}
