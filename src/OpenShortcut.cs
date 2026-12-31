using System;
using System.Globalization;
using System.Linq;

namespace DrewOrbit;

// The keys that open Godview from any app. Mods uses the values of RegisterHotKey:
// 1 Alt, 2 Ctrl, 4 Shift, 8 Windows. Pure code.
internal sealed record OpenShortcut(uint Mods,uint Key){
    internal static OpenShortcut? Read(string? saved){
        var part=(saved??"").Split(':');
        return part.Length==2 && uint.TryParse(part[0],NumberStyles.None,CultureInfo.InvariantCulture,out uint mods) && uint.TryParse(part[1],NumberStyles.None,CultureInfo.InvariantCulture,out uint key) &&
            new OpenShortcut(mods,key) is var found && found.Problem()==null?found:null;
    }
    internal string Saved=>FormattableString.Invariant($"{Mods}:{Key}");
    bool Function=>Key is >=0x70 and <=0x87;
    // Why these keys would get in the way of something else, or null when they are fine.
    internal string? Problem(){
        if((Mods&~7u)!=0)return "Windows keeps shortcuts with the Windows key for itself. Use Ctrl, Alt or Shift.";
        if(Name==null)return "I can’t use that key. Try a letter, a number or F1 to F12.";
        if(Mods==1 && Key==0x73 || Mods==5 && Key==0x73)return "Alt + F4 closes windows. Choose other keys.";
        if(Mods==0 || !Function && uint.PopCount(Mods)<2)return "Hold two of Ctrl, Alt and Shift with that key, so it doesn’t clash with other apps.";
        if((Mods==3) && (Edition.HoldKeys.Any(k=>k.Code==Key) || Key==Edition.CameraKey))return $"Godview already uses {Label} for something else. Choose other keys.";
        return null;
    }
    string? Name=>Key switch{
        >=0x30 and <=0x39 or >=0x41 and <=0x5A=>((char)Key).ToString(),
        >=0x70 and <=0x87=>"F"+(Key-0x6F),
        >=0x60 and <=0x69=>"Number pad "+(Key-0x60),
        0x20=>"Space",0x21=>"Page Up",0x22=>"Page Down",0x23=>"End",0x24=>"Home",0x2D=>"Insert",
        0x25=>"Left",0x26=>"Up",0x27=>"Right",0x28=>"Down",
        _=>null};
    internal string Label=>string.Join(" + ",new[]{(Mods&2)!=0?"Ctrl":"",(Mods&1)!=0?"Alt":"",(Mods&4)!=0?"Shift":"",Name??"?"}.Where(x=>x!=""));
}
