using System.Drawing;
using DrewOrbit;

Desktop.Choice[] controls=[new("Settings A"),new("Settings B"),new("Save")];
string? Unexpected()=>throw new Exception("Unexpected history lookup");
void Check(bool pass){
    if(!pass)throw new Exception("Unexpected arrow selection");
}
Check(Desktop.MatchGuide(controls,"Settings",Unexpected)==null);
Check(Desktop.MatchGuide(controls,"Settings A",Unexpected)==controls[0]);
Check(Desktop.MatchGuide(controls,"Store",()=>"Save")==controls[2]);
Check(Desktop.MatchGuide(controls,"Store",()=>"Missing")==null);
Check(Desktop.MatchGuide([..controls,new("Save")],"Store",()=>"Save")==null);
Check(Desktop.MatchGuide(controls,"Store")==null);
Console.WriteLine("PASS 6 guide decisions");

var reviewed=new { Window=7, Title="Editor" };
var replaced=new { Window=7, Title="Editor" };
InspectionGuard.RequireSame(reviewed,reviewed);
InspectionGuard.RequireSame(null,replaced);
foreach(object? stale in new object?[]{replaced,null}){
    try{
        InspectionGuard.RequireSame(reviewed,stale);
        throw new Exception("Stale inspection accepted");
    }catch(InvalidOperationException){}
}
Console.WriteLine("PASS inspection identity, replacement, invalidation and optional binding");

var announcedPoint=new System.Drawing.Point(-210,68);
InspectionGuard.RequirePointer(announcedPoint,announcedPoint);
foreach(var observed in new System.Drawing.Point?[]{null,new(-209,68),new(-210,69)}){
    try{
        InspectionGuard.RequirePointer(announcedPoint,observed);
        throw new Exception("Accepted missing or moved pointer");
    }catch(InputTakeoverException){}
}
Console.WriteLine("PASS stationary, unavailable, horizontal and vertical pointer checks");

int positions=0;
foreach(var area in new Rectangle[]{new(-1920,-50,1920,1040),new(0,0,320,180),new(-120,0,120,160),new(10,20,449,199)}){
    foreach(int x in new[]{area.Left,area.Left+area.Width/2,area.Right-1})
    foreach(int y in new[]{area.Top,area.Top+area.Height/2,area.Bottom-1}){
        var target=new Point(x,y);
        var frame=GuideLayout.Frame(target,area,area);
        Check(area.Contains(frame) && frame.Contains(target));
        var tip=new Point(x-frame.Left,y-frame.Top);
        var plate=GuideLayout.Plate(tip,frame.Size);
        Check(new Rectangle(Point.Empty,frame.Size).Contains(plate) && !plate.Contains(tip));
        positions++;
    }
}
// The same picture, twice as large, on a display with 200% scaling.
var wide=new Rectangle(1920,-300,3840,2160);
foreach(var target in new Point[]{new(3000,500),new(1920,-300),new(5759,1859)}){
    var frame=GuideLayout.Frame(target,wide,wide,2);var tip=new Point(target.X-frame.Left,target.Y-frame.Top);
    var plate=GuideLayout.Plate(tip,frame.Size,2);
    Check(frame.Size==new Size(900,400) && wide.Contains(frame) && frame.Contains(target) && plate.Size==new Size(528,80) && !plate.Contains(tip));
}
Console.WriteLine("PASS guide size at 200% scaling");
var display=new Rectangle(0,0,800,600);
Check(GuideLayout.Frame(new(400,580),new(0,0,800,560),display).Contains(400,580));
Check(GuideLayout.Frame(new(-1,0),display,display).IsEmpty);
Check(GuideLayout.Frame(new(0,0),new(0,0,119,150),display).IsEmpty);
Console.WriteLine($"PASS {positions} guide positions plus taskbar, missing screen and undersized area");

namespace DrewOrbit{
    public static partial class Desktop{
        internal sealed record Choice(string Label);
        // Isolate history policy from Windows control discovery and label normalization.
        static int LabelScore(string query,string label)=>query==label?4:label.StartsWith(query+" ")?3:0;
    }
}
