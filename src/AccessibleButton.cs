using System;
using System.Drawing;
using System.Runtime.InteropServices;
namespace DrewOrbit;
public static partial class Desktop {
    [DllImport("oleacc.dll")]
    static extern int AccessibleObjectFromPoint(Point point,[MarshalAs(UnmanagedType.Interface)]out Accessibility.IAccessible element,[MarshalAs(UnmanagedType.Struct)]out object child);
    [DllImport("oleacc.dll")]
    static extern int WindowFromAccessibleObject(Accessibility.IAccessible element,out nint window);
    static bool AccessibleButton(nint host,Item item,Action commit,System.Threading.CancellationToken token,Action<bool>? input){
        if(item.Label.Length==0 || item.Label.Length>60 || item.Kind is not ("Button" or "Hyperlink") || Sensitive(item.Label))return false;
        return AccessibleActivation(host,item,item.Kind=="Hyperlink"?30:43,commit,token,input);
    }
    static bool AccessibleActivation(nint host,Item item,int expectedRole,Action commit,System.Threading.CancellationToken token,Action<bool>? input){
        var point=ActionPoint(item.Element);
        Accessibility.IAccessible element;
        object child;
        try{
            if(AccessibleObjectFromPoint(point,out element,out child)!=0 || element==null || child is not int id || id<0)return false;
            for(int depth=0;depth<16;depth++){
                if(element.get_accRole(child) is int roleHere && roleHere==expectedRole)break;
                var hit=element.accHitTest(point.X,point.Y);
                if(hit is Accessibility.IAccessible inner){element=inner;child=0;continue;}
                if(hit is int childId)child=childId;
                break;
            }
            for(int up=0;up<3 && element.get_accRole(child) is int textRole && textRole==41;up++){
                if(child is int k && k!=0){child=0;continue;}
                if(element.accParent is not Accessibility.IAccessible parent)break;
                element=parent;child=0;
            }
            if(WindowFromAccessibleObject(element,out var owner)!=0 || GetAncestor(owner,2)!=host)return false;
            if(element.get_accRole(child) is not int role || role!=expectedRole || element.get_accName(child)!=item.Label)return false;
            if(element.get_accState(child) is not int state || (state & 0x18001)!=0)return false;
            element.accLocation(out var x,out var y,out var width,out var height,child);
            if(new System.Windows.Rect(x,y,width,height)!=item.Rect)return false;
        }catch(COMException){return false;}catch(NotImplementedException){return false;}
        commit();
        token.ThrowIfCancellationRequested();
        PressThrough(host,()=>element.accDoDefaultAction(child),token);
        // Providers can enqueue activation and return before the UI thread handles it.
        // Recheck user ownership and require a responsive target before continuation.
        if(input!=null){
            input(true);
            if(token.WaitHandle.WaitOne(120))token.ThrowIfCancellationRequested();
            input(true);
        }
        if(ButtonMessage(host,0,0,0,0x22,1200,out _)==0)
            throw Error("The app has not responded yet. I stopped without repeating the click.");
        token.ThrowIfCancellationRequested();
        return true;
    }
}
