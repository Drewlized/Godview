using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace DrewOrbit;
public static partial class Desktop {
    // Lists the children of one element at a time, in the order the tree walker gives.
    // Chromium answers one request for all of them about as fast as for a single one.
    // Other frameworks spend their time inside the app, where one request saves little
    // and cannot be stopped halfway, so they are still read item by item.
    sealed class ChildReader(CacheRequest facts,Func<bool> late){
        // One request cannot be interrupted. After a slow one, go back to single steps.
        internal const int SlowRequest=400;
        readonly CacheRequest together=WithChildren(facts);
        bool single;
        internal int Requests{get;private set;}
        static CacheRequest WithChildren(CacheRequest facts){
            var all=facts.Clone();all.TreeScope=TreeScope.Children;return all;
        }
        internal IEnumerable<AutomationElement> Read(AutomationElement parent,bool strip,bool bulk){
            if(bulk && !single){
                AutomationElement[]? found=null;
                var clock=Stopwatch.StartNew();
                try{++Requests;found=parent.GetUpdatedCache(together).CachedChildren.Cast<AutomationElement>().ToArray();}
                catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException){}
                single=found==null || clock.ElapsedMilliseconds>SlowRequest;
                if(found!=null)return found;
                if(late())return [];
            }
            return Children(TreeWalker.ControlViewWalker,parent,strip,facts);
        }
    }
    // Browsers, and apps built on the same engine. The class name is local to Windows.
    static bool Chromium(IntPtr h){
        var name=new StringBuilder(80);
        return h!=0 && GetClassName(h,name,name.Capacity)>0 && name.ToString().StartsWith("Chrome_",StringComparison.Ordinal);
    }
    /// <summary>Discord, Spotify, Slack and VS Code are one page inside a small frame of buttons, and everything in them is in that
    /// page. Only a page that was read already is left out, and the text of an ordinary document.</summary>
    static bool UnreadPage(AutomationElement document,AutomationElement? read,bool chromium)=>chromium && (read==null || !Automation.Compare(document,read));
    // A window inside another can belong to a different framework.
    static bool Chromium(AutomationElement element,bool parent)=>element.Cached.NativeWindowHandle is var h && h!=0?Chromium((IntPtr)h):parent;
}
