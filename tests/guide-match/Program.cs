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

namespace DrewOrbit{
    public static partial class Desktop{
        internal sealed record Choice(string Label);
        // Isolate history policy from Windows control discovery and label normalization.
        static int LabelScore(string query,string label)=>query==label?4:label.StartsWith(query+" ")?3:0;
    }
}
