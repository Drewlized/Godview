using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>Null when this step needs no second look.</summary>
    internal static async Task<Sight?> LookAgain(IntPtr h,Proposal plan,CancellationToken token)
    {
        if(!plan.Chosen || plan.Value.Length==0)return null;
        bool needed=await Task.Run(()=>LookTwice.Needed(plan.Chosen,plan.Action,plan.Value,()=>{
            var view=RequireView(h);
            // The address was read together with the controls, so this asks the browser nothing new.
            return Familiar.Knows(ProcessName(view.Pid),view.Title,view.Page?.Address??"");
        }),token);
        return needed?await LookTwice.Within(()=>ReadAgain(h,plan.Value),LookTwice.MostMs,token):null;
    }
    // One question to the app, for this name and kind only. A full inspection can take over a second and would
    // replace the view whose numbers the plan uses.
    static Sight ReadAgain(IntPtr h,string value)
    {
        try{
            var view=RequireView(h);
            if(ResolveItem(h,value,0,0,view) is not {} item)return Sight.Unsure;
            string name;ControlType type;
            try{var c=item.Element.Cached;name=c.Name??"";type=c.ControlType;}
            // A control that was found from a point carries no stored values.
            catch(InvalidOperationException){var c=item.Element.Current;name=c.Name??"";type=c.ControlType;}
            if(Clean(name,72)!=item.Label)return Sight.Gone;
            var roots=OpenMenus(h).Append(h).Select(AutomationElement.FromHandle).ToArray();
            var fits=new AndCondition(new PropertyCondition(AutomationElement.NameProperty,name),
                new PropertyCondition(AutomationElement.ControlTypeProperty,type),
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                new PropertyCondition(AutomationElement.IsEnabledProperty,true));
            var found=new List<Spot>();
            var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
            cache.Add(AutomationElement.BoundingRectangleProperty);
            using(cache.Activate())
                foreach(var root in roots)
                    foreach(AutomationElement a in root.FindAll(TreeScope.Descendants,fits)){
                        var r=a.Cached.BoundingRectangle;
                        // The first reading leaves these out as well.
                        if(!r.IsEmpty && r.Width>=3 && r.Height>=3)found.Add(new(item.Kind,name,r.Left,r.Top,r.Width,r.Height));
                    }
            int before=view.Items.Count(i=>i.Kind==item.Kind && i.Label==item.Label && i.Full==item.Full);
            var rect=item.Rect;
            return LookTwice.Compare(new(item.Kind,name,rect.Left,rect.Top,rect.Width,rect.Height),before,found);
        }
        catch(ElementNotAvailableException){return Sight.Gone;}
        catch(Exception e) when(e is InvalidOperationException or COMException or ArgumentException or TimeoutException){return Sight.Unsure;}
    }
}
