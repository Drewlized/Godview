using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;
namespace DrewOrbit;
// Reads the names in the window for WindowRisk.cs. Only for a name that sounds like an act, so an ordinary press costs nothing.
public static partial class Desktop
{
    static bool AtStake(View view,Item item)
    {
        if(item.Kind is not ("Button" or "MenuItem" or "SplitButton") || !WindowRisk.Acts(Shown(item)))return false;
        try{
            var names=view.Items.Concat(view.Captions).Where(i=>!ReferenceEquals(i,item)).Select(i=>(i.Kind,Named(i))).ToList();
            string page=view.Page?.Address??CurrentPage(view.Window)?.Address??"";
            if(WindowRisk.Matters(Shown(item),WindowRisk.Shows(names,view.Title,ProcessName(view.Pid),page)))return true;
            var cache=new CacheRequest();cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ControlTypeProperty);
            using(cache.Activate()){
                var root=(view.Page!=null?WebPage(view.Window):null)??AutomationElement.FromHandle(view.Window);
                foreach(AutomationElement a in root.FindAll(TreeScope.Descendants,new NotCondition(new PropertyCondition(AutomationElement.NameProperty,"")))){
                    if(names.Count>4000)break;
                    names.Add((a.Cached.ControlType?.ProgrammaticName.Replace("ControlType.","")??"Group",a.Cached.Name??""));
                }
            }
            return WindowRisk.Matters(Shown(item),WindowRisk.Shows(names,view.Title,ProcessName(view.Pid),page));
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return true;} // Not read, so one question.
    }
}
