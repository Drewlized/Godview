using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Automation;
namespace DrewOrbit;
// Reads the names in the window for WindowRisk.cs. Only for a name that sounds like an act, so an ordinary press costs nothing.
public static partial class Desktop
{
    // The same button is looked at twice, first for whether it may go by itself and then for the question.
    static (IntPtr Window,string Title,string Page,string Name,bool Stake,long At) stakeSeen;
    static bool AtStake(View view,Item item)
    {
        // Links aren't covered. Some older admin pages use them for "Resend" or "Unban".
        string act=Shown(item);
        if(item.Kind is not ("Button" or "MenuItem" or "SplitButton") || !WindowRisk.Acts(act))return false;
        try{
            string program=ProcessName(view.Pid),page=view.Page?.Address??CurrentPage(view.Window)?.Address??"";
            var last=stakeSeen;
            if(last.Window==view.Window && last.Title==view.Title && last.Page==page && last.Name==act && Environment.TickCount64-last.At<1500)return last.Stake;
            var names=view.Items.Concat(view.Captions).Where(i=>!ReferenceEquals(i,item)).Select(i=>(i.Kind,Named(i))).ToList();
            bool stake=WindowRisk.Matters(act,WindowRisk.Shows(names,view.Title,program,page));
            if(!stake){
                // A page can have tens of thousands of parts, and "stop" can't end this read. So only what is on screen, and not for long.
                bool web=view.Page!=null;var window=view.Window;
                bool read=InTime.Ask(window,400,()=>{
                    try{return OnScreen(window,web);}catch(Exception e)when(TextGone(e)){return null;}
                },out var onScreen);
                // Not read in time, or not at all: one question.
                stake=!read || onScreen is not {} more || WindowRisk.Matters(act,WindowRisk.Shows(names.Concat(more),view.Title,program,page));
            }
            stakeSeen=(view.Window,view.Title,page,act,stake,Environment.TickCount64);
            return stake;
        }catch(Exception e)when(TextGone(e)){return true;} // Not read, so one question.
    }
    static List<(string Kind,string Name)> OnScreen(IntPtr window,bool web)
    {
        var names=new List<(string,string)>();
        var cache=new CacheRequest();cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ControlTypeProperty);
        using(cache.Activate()){
            var root=(web?WebPage(window):null)??AutomationElement.FromHandle(window);
            var seen=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new NotCondition(new PropertyCondition(AutomationElement.NameProperty,"")));
            foreach(AutomationElement a in root.FindAll(TreeScope.Descendants,seen)){
                names.Add((a.Cached.ControlType?.ProgrammaticName.Replace("ControlType.","")??"Group",a.Cached.Name??""));
                if(names.Count>WindowRisk.Most)break; // One more than is read, so it is known that some are missing.
            }
        }
        return names;
    }
}
