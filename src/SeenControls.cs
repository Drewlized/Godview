using System;
using System.Linq;
using System.Windows.Automation;
namespace DrewOrbit;

// Facts from one inspected view. DescribeView renders them for a planner to read;
// decisions use these values, since a control's name can imitate any rendered suffix.
internal sealed record SeenControl(int Id,string Kind,string Name,bool Selected=false,bool WindowOwn=false);
internal sealed record SeenControls(object? View,SeenControl[] Items){
    internal static readonly SeenControls None=new(null,[]);
    /// <summary>Everything that was read, one line each, with on, off and selected. The text for the planner leaves out what
    /// does not fit, and on a web page also the states. Only for telling whether something changed.</summary>
    internal string Facts="";
    internal string[] Texts=[];
}
public static partial class Desktop{
    internal static string InspectFor(IntPtr hwnd,string goal,out SeenControls seen,System.Threading.CancellationToken ct=default)=>InspectCore(hwnd,false,goal,out seen,ct);
    static SeenControls Seen(View view)=>new(view,view.Items.Select((item,i)=>new SeenControl(i+1,item.Kind,item.Label,
        item.Element.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true,view.WindowOwn.Contains(i+1))).ToArray()){
        Texts=[..view.Captions.Select(c=>c.Label)],
        Facts=string.Join("\n",view.Items.Select(i=>"· "+i.Kind+" "+i.Label+
            (i.Element.GetCachedPropertyValue(TogglePattern.ToggleStateProperty,true) is ToggleState state?" ["+state+"]":"")+
            (i.Element.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true?" [selected]":"")).Concat(view.Captions.Select(c=>"· "+c.Label)))};
}
