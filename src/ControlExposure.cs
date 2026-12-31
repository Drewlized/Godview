using System;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace DrewOrbit;
public static partial class Desktop {
    // A dialog role alone is untrusted and says nothing about stacking.
    // Confirm that its center resolves to the dialog or one of its children.
    static void NoteDialog(View view,AutomationElement dialog,System.Windows.Rect rect){
        if(view.DialogVisible || view.DialogProbes++>=4)return;
        try{
            var p=PhysicalActionPoint(rect,null);
            if(!view.Bounds.Contains(p) || TopAt(p)!=view.Window)return;
            OwnBar.StepAside(OwnBar.Over(p));
            var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
            for(int depth=0;hit!=null && depth<16;depth++){
                if(Automation.Compare(hit,dialog)){view.DialogVisible=true;return;}
                hit=TreeWalker.RawViewWalker.GetParent(hit);
            }
        }catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException){}
    }

    // A covered control can still be enabled, on screen and named exactly.
    // Never substitute the covering control. The reply says its name, shortened and in quotation marks.
    static string ConfirmDirectClick(IntPtr h,View? view,string id,out string reason){
        reason="The control changed while I was looking. Please ask again.";
        if(view==null)return "";
        try{
            var item=ResolveItem(h,id,0,0,view);
            if(item==null || !Unchanged(item))return "";
            var point=BesideBubble(h,item.Element,ActionPoint(item.Element));
            // The strict rule for a link under an empty layer runs only after every normal try was refused.
            if(!Settled(()=>Unchanged(item) && OwnsPoint(h,item,point) && Receives(item.Element,point)) &&
               !(Unchanged(item) && OwnsPoint(h,item,point) && LinkUnderLayer(h,item.Element,point,view.DialogVisible,default))){
                reason=view.DialogVisible
                    ?"A dialog is open and the requested control is blocked. Which option in the dialog do you want?"
                    :Covering(h,point,node:item.Element);
                return "";
            }
            if(!Unchanged(item) || !ReferenceEquals(view,RequireView(h)))return "";
            reason="";
            return id;
        }catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException){return "";}
    }
}
