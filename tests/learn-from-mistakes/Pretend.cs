using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

internal static class Pretend
{
    internal static bool Password,Private;
    internal static readonly HashSet<string> Gone=[];
    internal static void Fresh(){Password=Private=false;Gone.Clear();}
    static readonly (string Kind,string Name)[] all=[("Button","Export"),("Button","Print preview"),("Button","Preview pane"),("Button","Brush"),("Button","Eraser"),("Button","Rotate left"),("Button","Rotate right"),("Button","Layers"),
        ("Button","Delete layer"),("Button","Send feedback"),("Button","Buy now"),("Button","Sign in"),("MenuItem","Export"),("TabItem","notes.txt"),("Button","Frame"),("Button","Ruler")];
    internal static (string Kind,string Name)[] Shown()=>[..all.Where(c=>!Gone.Contains(c.Name)).DistinctBy(c=>c.Name)];
    // What the AI model takes for words that are no control's name.
    static readonly Dictionary<string,string> wrong=new(){["outcome"]="Print preview",["rubber"]="Brush",["preview"]="Print preview",["rotate"]="Rotate left",["measure"]="Frame",["bin layer"]="Layers",["feedback"]="Frame",["login box"]="Frame",["purchase"]="Frame",["note sheet"]="Frame"};
    internal static (string Kind,string Name,string Answer)? Press(string goal)
    {
        string said=Desktop.DirectLabel(goal);
        if(said=="")return null;
        var hit=Shown().FirstOrDefault(c=>c.Name.Equals(said,StringComparison.OrdinalIgnoreCase));
        if(hit.Name==null && wrong.TryGetValue(said,out var other))hit=Shown().FirstOrDefault(c=>c.Name==other);
        if(hit.Name==null)return ("","","Stopped · I couldn’t find “"+said+"” in this window.");
        SpokenProbe.Act("press:"+hit.Name);
        return (hit.Kind,hit.Name,"Clicked “"+hit.Name+"”.");
    }
}
