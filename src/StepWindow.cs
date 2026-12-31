using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace DrewOrbit;

// What a step of a job reads from the window in front. It presses nothing.
static partial class Desktop
{
    /// <summary>The page's own search box as the first press, or null.</summary>
    internal static Proposal? SearchBoxPress(IntPtr h)
    {
        try{
            JobLook(h);var view=RequireView(h);
            var boxes=view.Items.Select((item,n)=>(Item:item,Id:n+1)).Where(b=>b.Item.Kind is "Edit" or "ComboBox").ToArray();
            int at=StepWords.SearchBox(boxes.Select(b=>Shown(b.Item)).ToArray(),SearchField);
            return at<0?null:new Proposal("click",boxes[at].Id.ToString(),0,0){View=view};
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return null;}
    }
    /// <summary>The buttons and boxes of the window, each with whether it is on. Null when the window can't be read.</summary>
    internal static List<(string Label,bool? On)>? Switches(IntPtr h)
    {
        try{
            JobLook(h);
            return RequireView(h).Items.Where(i=>i.Kind is "Button" or "CheckBox" or "MenuItem" or "SplitButton").Select(i=>(Shown(i),Toggled(i)?.On)).ToList();
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return null;}
    }
    /// <summary>Brings the words into view: a heading first, else the first place where they stand. False when this window doesn't have them or can't tell.</summary>
    internal static bool ScrollToWords(IntPtr h,string words,CancellationToken token)
    {
        Check(h);
        var pages=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
        foreach(AutomationElement page in pages)
            try{
                token.ThrowIfCancellationRequested();
                if(page.Current.IsOffscreen || page.Current.IsPassword || !page.TryGetCurrentPattern(TextPattern.Pattern,out var p))continue;
                var rest=((TextPattern)p).DocumentRange;TextPatternRange? best=null;
                for(int i=0;i<25 && rest.FindText(words,false,true) is {} hit;i++){
                    token.ThrowIfCancellationRequested();
                    best??=hit;
                    // A line of its own is a heading. "The ingredients are cheap" in the story above is not the place.
                    var line=hit.Clone();line.ExpandToEnclosingUnit(TextUnit.Paragraph);
                    if(line.GetText(200).Trim().Length<=words.Length+12){best=hit;break;}
                    rest.MoveEndpointByRange(TextPatternRangeEndpoint.Start,hit,TextPatternRangeEndpoint.End);
                }
                if(best==null)continue;
                Check(h);best.ScrollIntoView(true);
                return true;
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException){}
        return false;
    }
}
