using System;
using System.Drawing;

namespace DrewOrbit;

// One look of the floating reply. Times are milliseconds at speed 1. Sizes are
// multiples of the text size, so they follow the scale of the display.
internal sealed record ReplyLook(string Name){
    internal double Appear{get;init;}=200;      // The circle grows.
    internal double Letters{get;init;}=42;      // Letters a second.
    internal double Fade{get;init;}=240;        // Each letter fades in.
    internal double Turn{get;init;}=160;        // The circle moves on to the next line.
    internal double Rest{get;init;}=1200;       // It rests at the end of the text.
    internal double Shrink{get;init;}=100;      // It shrinks away. The text stays.
    internal double Wipe{get;init;}=180;        // The text is wiped away from left to right.
    internal double Travel{get;init;}=500;      // The circle glides to a new place.
    internal double Arc{get;init;}=.14;         // Bend of that way, as a part of its length.
    internal double Arrow{get;init;}=350;     // Drawing an arrow,
    internal double Ring{get;init;}=400;      // or a ring.
    internal double Circle{get;init;}=.86;      // Width of the circle.
    internal double Rim{get;init;}=.1;          // Its light edge.
    internal double Core{get;init;}=.33;        // Width of its light center,
    internal double Open{get;init;}=.33;        // and while it writes.
    internal int Tail{get;init;}=5;             // Dots that follow it.
    // The circle arrives black and opens into a ring. The plate grows out of that ring,
    // and the circle writes from inside it, a little smaller with every letter. At the
    // end it slides out to the right, held by a neck that thins and snaps after Leave.
    // Its light center closes. It goes a little too far, drifts back and rests there.
    internal bool Slides{get;init;}
    internal double Opens{get;init;}            // From the arrival until the first letter.
    internal double RingOut{get;init;}          // Width of the open ring.
    internal double Leave{get;init;}=170;
    internal double Settle{get;init;}=350;
    internal Color Plate{get;init;}             // Empty for text without a background.
    internal Color Dot{get;init;}=ReplyStyle.Dark;
    internal Color Center{get;init;}=Color.White;
    internal Color Text{get;init;}=ReplyStyle.Dark;
    internal Color Halo{get;init;}              // Edge around the letters. Keeps them readable on anything.
    internal double Corner{get;init;}
    internal double Side{get;init;}=.15;
    internal double Top{get;init;}=.1;
    internal Color Stroke{get;init;}=Color.FromArgb(255,46,126);
    internal double Line{get;init;}=.16;        // Thickness of a ring or arrow.

    // Only movement gets faster or slower. The time to read stays the same.
    internal ReplyLook At(double speed){
        double s=double.IsFinite(speed)?Math.Clamp(speed,ReplyStyle.Slowest,ReplyStyle.Fastest):1;
        return this with{Appear=Appear/s,Letters=Letters*s,Fade=Fade/s,Turn=Turn/s,Rest=Rest/s,Shrink=Shrink/s,
            Wipe=Wipe/s,Travel=Travel/s,Opens=Opens/s,Leave=Leave/s,Settle=Settle/s,Arrow=Arrow/s,Ring=Ring/s};
    }
}
// Everything about the look and the timing of the floating reply is in this file.
internal static class ReplyStyle{
    internal static readonly Color Dark=Color.FromArgb(6,34,46);
    internal static readonly ReplyLook Trail=new("Trail"){Halo=Color.White};
    // The background is solid black and sits close around the words. Both looks have
    // the values of the approved page "Floating reply styles". They are finished.
    internal static readonly ReplyLook Ink=new("Ink"){
        Slides=true,Appear=120,Opens=250,RingOut=1.33,Letters=57,Fade=30,Turn=120,Leave=230,Settle=420,Rest=1000,Wipe=150,Travel=450,
        Circle=.84,Rim=0,Core=.46,Open=.77,Tail=0,Dot=Color.Black,Plate=Color.Black,Text=Color.White,Corner=.84,Side=.6,Top=.18,
        Stroke=Color.FromArgb(255,210,63),Line=.18};
    internal static readonly ReplyLook[] Looks=[Trail,Ink];
    // Steps for "bigger" and "smaller".
    internal static readonly double[] Sizes=[.75,1,1.3,1.7,2.2];
    // Dark: for text with a light edge. Light: for text on black.
    internal static readonly (string Name,Color Dark,Color Light)[] Colors=[
        ("red",Color.FromArgb(196,20,32),Color.FromArgb(255,96,96)),("orange",Color.FromArgb(184,78,0),Color.FromArgb(255,160,64)),
        ("yellow",Color.FromArgb(255,221,51),Color.FromArgb(255,225,77)),("green",Color.FromArgb(10,112,52),Color.FromArgb(92,224,128)),
        ("blue",Color.FromArgb(20,74,200),Color.FromArgb(110,170,255)),("purple",Color.FromArgb(110,40,180),Color.FromArgb(196,150,255)),
        ("pink",Color.FromArgb(200,24,110),Color.FromArgb(255,130,190)),("brown",Color.FromArgb(110,62,24),Color.FromArgb(214,160,112)),
        ("gray",Color.FromArgb(82,88,96),Color.FromArgb(190,196,204)),("white",Color.White,Color.White),("black",Color.Black,Color.Black)];
    internal const double Slowest=.25,Fastest=2;

    internal const string Face="Segoe UI Semibold";
    internal const float Font=18;           // Text size in pixels on a display at 100%.
    internal const double Row=1.32;         // Height of a line.
    internal const double Capital=.7;       // Height of a capital letter in this face.
    // Text sizes of an even number of pixels. Then small letters are exactly half as
    // high, and their tops and bottoms fall between two pixels. They stay sharp.
    internal static double Crisp(double scale)=>Math.Max(4,Math.Round(Font*scale/2,MidpointRounding.AwayFromZero))*2/Font;
    // Whole pixels, with as much space above a capital as below the line it stands on.
    internal static int RowHeight(double em){
        int row=(int)Math.Round(Row*em);
        return (row+(int)Math.Round(Capital*em))%2==0?row:Row*em>row?row+1:row-1;
    }
    // From the top of a line to where its letters stand.
    internal static int Baseline(double em)=>(RowHeight(em)+(int)Math.Round(Capital*em))/2;
    internal const double Ahead=.5;         // The circle runs this far ahead of the letters.
    internal const double Gap=.45;          // It rests this far from the plate it slid out of,
    internal const double Overshoot=.14;    // after going past that place by this much.
    internal const double Farthest=350/650d;// Part of its way out at which it is there.
    internal const double Written=1.12;     // Size of the circle at the last letter.
    internal const double Stop=100;         // "Stop" and an interruption: everything fades.
    internal const double TailStep=33;      // Time between two dots of the tail.
    // Changing a reply that is on the screen
    internal const double Resize=350,Carry=600,Restyle=450;
    // Reading
    internal const double LongPace=24;      // Letters a second for a very long reply.
    internal const int ShortReply=160,LongReply=400; // Letters. The speed changes evenly in between.
    internal const double ReadLetters=15;   // Letters a second that a person reads with ease.
    // How long a still pointer on the words keeps them.
    internal const long Reading=30000;
    internal const double HoldLeast=2600,HoldMost=26000;
    // Place. Pixels on a display at 100%.
    internal const double Widest=18.5;      // Widest reply, as a multiple of the text size.
    internal const int Lines=5,Pages=80;    // Longer replies continue in the same place, to their end.
    internal const double Margin=18,Bottom=96,Away=30;
    internal const double Target=30;        // Half the size of the ring around a pointed-at thing.
}
