using System;
using System.Linq;
using System.Windows.Automation;
namespace DrewOrbit;

// Facts from one inspected view. DescribeView renders them for a planner to read;
// decisions use these values, since a control's name can imitate any rendered suffix.
internal sealed record SeenControl(int Id,string Kind,string Name,bool Selected=false);
internal sealed record SeenControls(object? View,SeenControl[] Items){
    internal static readonly SeenControls None=new(null,[]);
}
public static partial class Desktop{
    internal static string InspectFor(IntPtr hwnd,string goal,out SeenControls seen,System.Threading.CancellationToken ct=default)=>InspectCore(hwnd,false,goal,out seen,ct);
    static SeenControls Seen(View view)=>new(view,view.Items.Select((item,i)=>new SeenControl(i+1,item.Kind,item.Label,
        item.Element.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true)).ToArray());
}
