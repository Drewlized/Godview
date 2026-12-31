using System;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;
public static partial class Desktop {
    static bool ReferenceStable(View view,Item target){
        if(view.Reference is not {} text || target!=view.Named)return true;
        var c=text.Element.Current;
        return !c.IsOffscreen && !c.IsPassword && c.BoundingRectangle==text.Rect && Clean(c.Name,300)==text.Label;
    }
    const string NoWords="I cannot see that reference text.",NoControl="I could not verify one matching control near that text.";
    internal static bool NothingBeside(string reason)=>reason is NoWords or NoControl;
    static Match NearbyMatch(string goal)=>Regex.Match(Words(Actions.CommandText(goal)),@"^(?:click|tap|press|select|choose|open|pick)(?: on)? (?:the )?(.+?)(?: button| link)? (next to|beside|to the right of|to the left of|under|below|above) (?:the )?(.{2,140})$");
    static bool ContextualTarget(View view,string goal,out string id,out string reason){
        id=reason="";
        var m=NearbyMatch(goal);
        if(!m.Success)return false;
        string label=ControlName(m.Groups[1].Value),relation=m.Groups[2].Value,phrase=m.Groups[3].Value;
        var anchors=view.Captions.Where(c=>(" "+Words(c.Label)+" ").Contains(" "+phrase+" ")).ToArray();
        // The words can also be the title of a group, which is not text of its own.
        if(anchors.Length==0 && relation=="under" && PlacedTarget(view,goal,label+" under "+phrase,out id,out reason))return true;
        if(anchors.Length!=1){
            reason=anchors.Length==0?NoWords:"That reference appears more than once. Which row?";
            return true;
        }
        var anchor=anchors[0];var a=anchor.Rect;
        bool Fits(Item i){
            var b=i.Rect;
            var overlap=System.Windows.Rect.Intersect(a,b);
            if(!overlap.IsEmpty && overlap.Width>2 && overlap.Height>2)return false;
            bool row=b.Bottom>a.Top && b.Top<a.Bottom && Math.Max(a.Left-b.Right,b.Left-a.Right)<=Math.Max(250,view.Bounds.Width*.4);
            bool column=b.Right>a.Left && b.Left<a.Right && Math.Max(a.Top-b.Bottom,b.Top-a.Bottom)<=Math.Max(120,a.Height*3);
            return relation switch{
                "next to" or "beside"=>row,
                "to the right of"=>row && b.Left>=a.Right,
                "to the left of"=>row && b.Right<=a.Left,
                "under" or "below"=>column && b.Top>=a.Bottom,
                "above"=>column && b.Bottom<=a.Top,_=>false
            };
        }
        var candidates=view.Items.Where(i=>i.Kind is "Button" or "Hyperlink" or "MenuItem" or "Edit" or "ComboBox")
            .Where(i=>ControlName(i.Label)==label && Fits(i)).Take(2).ToArray();
        if(candidates.Length!=1){
            // Only when none fits may the picture be tried. Of two it can't say which one is meant.
            reason=candidates.Length==0?NoControl:"More than one matching control is near that text. Point at the one you want and say “click this”.";return true;
        }
        var selected=candidates[0];
        view.Named=selected;view.NamedGoal=goal;view.Reference=anchor;
        if(!ReferenceStable(view,selected)||!Unchanged(selected)){reason="The row changed. Please try again.";return true;}
        id=(view.Items.IndexOf(selected)+1).ToString();return true;
    }
}


