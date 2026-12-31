using System;
using System.Drawing;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// What Godview is doing right now, for the display only. Nothing waits for it.
// Point and Area are screen pixels. Area is the thing itself, when it is known.
internal enum ActionKind{Glide,DragStart,DragMove,DragEnd,Type}
internal readonly record struct ActionNote(ActionKind Kind,Point At,Rectangle? Area=null){
    internal static Rectangle? Box(System.Windows.Rect? area)=>area is {IsEmpty:false} r && double.IsFinite(r.X+r.Y+r.Width+r.Height) && r.Width is >=1 and <1e6 && r.Height is >=1 and <1e6?
        Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom)):null;
}

// The step of a longer job in a few words. Typed text and private names are never in them.
internal static class ActionWords{
    const int Longest=26;
    internal static string Step(string act,string value,string description,Func<string,bool> secret){
        switch(act){
            case "scroll":return value is "up" or "down" or "left" or "right"?"Scrolling "+value:"Scrolling";
            case "type":return "Typing";
            case "key":return Key(value) is {} key?"Pressing "+key:"Pressing a key";
            case "open":return Named("Opening",value,"Opening an app",secret);
            case "switch":return "Changing the window";
            case "drag":return "Dragging";
            case "double":case "double-click":return Named("Opening",Label(description),"Opening it",secret);
            case "right":case "right-click":return "Opening its menu";
            case "click":return Named("Pressing",Label(description),"Clicking",secret);
            default:return "";
        }
    }
    static string? Key(string value)=>value.ToLowerInvariant() switch{
        "enter"=>"Enter","tab" or "shift+tab"=>"Tab","esc" or "escape"=>"Esc","space"=>"Space","backspace"=>"Backspace","delete"=>"Delete","home"=>"Home","end"=>"End",
        "pageup"=>"Page Up","pagedown"=>"Page Down","left" or "right" or "up" or "down"=>"an arrow key",_=>null};
    static string Label(string description)=>Regex.Match(description,"“([^”]*)”") is {Success:true} m?m.Groups[1].Value:"";
    static string Named(string verb,string name,string plain,Func<string,bool> secret){
        name=Regex.Replace(name,@"[\p{C}\s]+"," ").Trim();
        // An address, a number or a mail address says more than the step needs.
        if(name.Length==0 || secret(name) || Regex.IsMatch(name,@"[@\\/]|\d{4}|https?:"))return plain;
        if(name.Length>Longest){
            int cut=name.LastIndexOf(' ',Longest);
            name=name[..(cut>=10?cut:Longest)].TrimEnd(' ',',','.','-','·','|')+"…";
        }
        return verb+" "+name;
    }
}
