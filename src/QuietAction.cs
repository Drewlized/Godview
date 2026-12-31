using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace DrewOrbit;
// UI Automation moves the keyboard focus to a control before it acts on it. When
// the window is not in front the focus never arrives, and every action waits two
// seconds for it. The newer client can act without that step, and leaves the
// person's focus where it was. The managed client has no such setting.
internal sealed unsafe class QuietAction:IDisposable{
    [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid type,nint outer,int context,in Guid wanted,out nint made);
    [DllImport("oleaut32.dll")] static extern int SafeArrayDestroy(nint array);
    static readonly Guid client=new("e22ad333-b25f-460c-83d0-0581107395c9"),second=new("34723aff-0c9d-49d0-9896-7ab52df8cd8a");
    static void* Slot(nint made,int index)=>(*(void***)made)[index];
    static void Free(nint made){if(made!=0)Marshal.Release(made);}
    // The setting belongs to the client object, so it must outlive the action.
    nint owner,action;
    QuietAction(nint owner,nint action){this.owner=owner;this.action=action;}

    static readonly object gate=new();
    static nint reader,window,root;
    // Windows keeps one node for each control in this program, with the settings of
    // whichever client reached it first. So meet a window here before the managed
    // client reads it, and hold on to it. Without this the action still works, slowly.
    internal static void Meet(nint target){
        lock(gate){
            if(target==window && root!=0)return;
            if(reader==0){
                if(CoCreateInstance(client,0,1,second,out var made)<0)return;
                if(!NoFocus(made)){Free(made);return;}
                // These settings reach the managed reads too. Without a longer wait, a
                // window that has stopped looks like one with no controls after two seconds.
                Wait(made,61);Wait(made,63); // put_ConnectionTimeout, put_TransactionTimeout
                reader=made;
            }
        }
        // Outside the lock: a stalled window must not hold up reads of other windows.
        nint found=0;
        if(((delegate* unmanaged[Stdcall]<nint,nint,nint*,int>)Slot(reader,6))(reader,target,&found)<0)return; // ElementFromHandle
        lock(gate){Free(root);root=found;window=target;}
    }
    static void Wait(nint uia,int slot)=>((delegate* unmanaged[Stdcall]<nint,uint,int>)Slot(uia,slot))(uia,20000);
    static bool NoFocus(nint uia)=>((delegate* unmanaged[Stdcall]<nint,int,int>)Slot(uia,59))(uia,0)>=0; // put_AutoSetFocus

    // Finds the same control for the newer client. Only an equal runtime ID counts.
    // Null means it was not found, and the caller uses the ordinary action.
    internal static QuietAction? For(AutomationElement target,Point point,AutomationPattern pattern){
        Guid wanted;
        if(pattern==InvokePattern.Pattern)wanted=new("fb377fbe-8ea6-46d5-9c73-6499642d3059");
        else if(pattern==TogglePattern.Pattern)wanted=new("94cf8058-9b8d-4ab9-8bfd-4cd0a33c8c70");
        else if(pattern==SelectionItemPattern.Pattern)wanted=new("a8efa66a-0fda-421a-9194-38021f3578ea");
        else if(pattern==ExpandCollapsePattern.Pattern)wanted=new("619be086-1f4e-4ee4-bafa-210128738730");
        else return null;
        var id=target.GetRuntimeId();
        if(id==null || id.Length==0)return null;
        nint uia=0,walker=0,node=0,found=0;
        try{
            if(CoCreateInstance(client,0,1,second,out uia)<0)return null;
            if(!NoFocus(uia) ||
                ((delegate* unmanaged[Stdcall]<nint,nint*,int>)Slot(uia,16))(uia,&walker)<0 || walker==0 || // get_RawViewWalker
                ((delegate* unmanaged[Stdcall]<nint,Point,nint*,int>)Slot(uia,7))(uia,point,&node)<0)return null; // ElementFromPoint
            for(int depth=0;depth<12 && node!=0;depth++){
                if(id.SequenceEqual(Identity(uia,node))){
                    if(((delegate* unmanaged[Stdcall]<nint,int,nint*,int>)Slot(node,16))(node,pattern.Id,&found)<0 || found==0 || // GetCurrentPattern
                        Marshal.QueryInterface(found,wanted,out var typed)<0)return null;
                    var ready=new QuietAction(uia,typed);
                    uia=0;
                    return ready;
                }
                nint parent=0;
                int seen=((delegate* unmanaged[Stdcall]<nint,nint,nint*,int>)Slot(walker,3))(walker,node,&parent); // GetParentElement
                Free(node);node=seen<0?0:parent;
            }
            return null;
        }finally{Free(found);Free(node);Free(walker);Free(uia);}
    }
    static int[] Identity(nint uia,nint node){
        nint array=0;int* items=null;int count=0;
        try{
            if(((delegate* unmanaged[Stdcall]<nint,nint*,int>)Slot(node,4))(node,&array)<0 || array==0 || // GetRuntimeId
                ((delegate* unmanaged[Stdcall]<nint,nint,int**,int*,int>)Slot(uia,43))(uia,array,&items,&count)<0)return []; // IntSafeArrayToNativeArray
            return new Span<int>(items,count).ToArray();
        }finally{if(items!=null)Marshal.FreeCoTaskMem((nint)items);if(array!=0)SafeArrayDestroy(array);}
    }
    // Invoke, Toggle, Select and Expand are each the first method of their pattern.
    // Sent once. A failure is reported and never repeated another way.
    internal void Run(){
        ObjectDisposedException.ThrowIf(action==0,this);
        int result=((delegate* unmanaged[Stdcall]<nint,int>)Slot(action,3))(action);
        if(result==unchecked((int)0x80040201))throw new ElementNotAvailableException();
        if(result==unchecked((int)0x80040200))throw new ElementNotEnabledException();
        Marshal.ThrowExceptionForHR(result);
    }
    public void Dispose(){Free(action);Free(owner);action=owner=0;}
}
