using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
namespace DrewOrbit;

/// <summary>Which displays show a full-screen game or film, and when Godview may still appear there.</summary>
internal static class FullScreen{
    // Front to back. Zoomed: maximized, with the frame of a normal window. Ghost: clicks go through it or it never
    // takes the keyboard, such as the overlay of a chat or recording program. Fills: Windows itself says that it fills the display.
    internal readonly record struct Seen(Rectangle Box,bool Zoomed=false,bool Ghost=false,bool Fills=false);

    internal static bool Covers(Seen w,Rectangle display)=>w.Box.IntersectsWith(display) && (w.Fills || !w.Zoomed && Exactly(w.Box,display));
    // A maximized window sticks out on every side. A full-screen one fits, give or take a pixel.
    static bool Exactly(Rectangle w,Rectangle d)=>
        Math.Abs(w.Left-d.Left)<=2 && Math.Abs(w.Top-d.Top)<=2 && Math.Abs(w.Right-d.Right)<=2 && Math.Abs(w.Bottom-d.Bottom)<=2;

    internal static Rectangle[] On(IEnumerable<Rectangle> displays,IReadOnlyList<Seen> windows)=>displays.Where(d=>{
        foreach(var w in windows){
            if(w.Ghost)continue;
            if(Covers(w,d))return true;
            // A small window in front leaves the film the film. A big one means the person works there.
            var part=Rectangle.Intersect(w.Box,d);
            if((long)part.Width*part.Height*3>=(long)d.Width*d.Height)return false;
        }
        return false;
    }).ToArray();

    internal static bool Hidden(Rectangle thing,IEnumerable<Rectangle> quiet)=>quiet.Any(q=>q.IntersectsWith(thing));

    // The person talked, typed or pressed a key for Godview. It may show what it does, and for a minute what comes of it.
    internal const int Moment=8000,Task=60000;
    // An open question stays in sight until it is closed. Otherwise a "yes" to somebody in the room could answer it unseen.
    internal static bool Talking(long since,bool busy,bool asks=false)=>asks || since>=0 && (since<Moment || busy && since<Task);

    // The bar stays where the pointer is, or goes to a display without a film. -1 when there is none.
    internal static int Home(int pointer,int last,IReadOnlyList<Rectangle> displays,IReadOnlyCollection<Rectangle> quiet){
        bool Free(int i)=>i>=0 && i<displays.Count && !quiet.Contains(displays[i]);
        if(Free(pointer))return pointer;
        if(Free(last))return last;
        for(int i=0;i<displays.Count;i++)if(Free(i))return i;
        return -1;
    }

    /// <summary>A film counts at the first look, and is over only when two looks in a row say so.</summary>
    internal sealed class Watch{
        Rectangle[] last=[];
        internal Rectangle[] Now{get;private set;}=[];
        /// <summary>One was not there at the last look. The next look decides, so that one should come soon.</summary>
        internal bool Ending=>Now.Except(last).Any();
        /// <summary>Returns the displays where one just began.</summary>
        internal Rectangle[] Look(Rectangle[] seen){
            var began=seen.Except(Now).ToArray();
            Now=seen.Union(Now.Intersect(last)).ToArray();
            last=seen;
            return began;
        }
    }
}
