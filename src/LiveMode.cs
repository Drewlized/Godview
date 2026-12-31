using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Live mode keeps watching, listening and acting in one window until the job is done or it is told to stop.
// This file holds what it needs from the computer, so that everything else runs and is tested without Windows.

/// <summary>One picture of the chosen window, four bytes a pixel (blue, green, red, unused). Reused between looks.</summary>
internal sealed class LiveFrame
{
    internal byte[] Pixels=[];
    internal int Width,Height;
    /// <summary>Where the picture's upper left corner is on the screen.</summary>
    internal Point Origin;
    /// <summary>When the picture was taken, on the loop's clock.</summary>
    internal long At;
    internal void Size(int width,int height){
        if(Pixels.Length!=width*height*4)Pixels=new byte[width*height*4];
        Width=width;Height=height;
    }
}
/// <summary>A control or a text that the window lists, with its place in the picture.</summary>
internal sealed record LiveControl(string Kind,string Name,Rectangle Place,bool Enabled=true)
{
    internal bool Pressable=>Kind is "Button" or "SplitButton" or "Hyperlink" or "Image" or "ListItem" or "CheckBox" or "RadioButton" or "TabItem" or "MenuItem";
}
internal interface ILiveEyes
{
    /// <summary>Takes a picture of the chosen window only. False when it can't be seen.</summary>
    bool Look(LiveFrame into);
    /// <summary>What the window lists now, or null when that couldn't be read. May take a while, so it runs beside the loop.</summary>
    IReadOnlyList<LiveControl>? Controls();
    /// <summary>Whether a click on this spot of the screen would reach the chosen window and nothing on top of it.</summary>
    bool Reaches(Point at);
    /// <summary>The control on this spot of the screen and those it lies in, read this very moment. Null when the window doesn't answer.
    /// A password field has the kind "Password".</summary>
    IReadOnlyList<LiveControl>? Under(Point at);
    /// <summary>Whether this spot is on a display and outside of what the window shows: its title bar, its edge, or beside it.
    /// Something that covers the whole page doesn't reach there, so a button that was pressed on the page can be let go there without a click.</summary>
    bool Outside(Point at);
    /// <summary>Whether letters would now be written somewhere: the cursor is in a text field, a password field, the address bar or a
    /// document. Null when Windows doesn't say. May take a while, so it runs beside the loop.</summary>
    bool? Writing();
    /// <summary>Only the controls with one of these names, which is much quicker than the whole list. Null when the window doesn't answer.</summary>
    IReadOnlyList<LiveControl>? Find(string[] names)=>Controls()?.Where(c=>names.Any(n=>n.Equals(c.Name.Trim(),StringComparison.OrdinalIgnoreCase))).ToList();
    /// <summary>What has the keyboard now. Null when Windows doesn't say, and then no key is pressed.</summary>
    LiveControl? Focus()=>null;
    /// <summary>Why this window may not be watched any more, in words for the person: a password box, a sign-in page, another site. Null while it may.</summary>
    string? Private()=>null;
    /// <summary>False from the moment another page shows until Private has looked at it. Nothing is pressed meanwhile.</summary>
    bool Cleared()=>true;
    /// <summary>Presses the control with exactly this name at this spot without the mouse. False when it isn't that one, or can't be pressed like this.</summary>
    bool Invoke(Point at,string name)=>false;
}
internal interface ILiveEars
{
    /// <summary>Sound the chosen window's program played since the last call, 16,000 samples a second, and when its last sample was played.</summary>
    int Hear(float[] into,out long at);
}
