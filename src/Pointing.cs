using System;
using System.Drawing;

namespace DrewOrbit;

public static partial class Desktop{
    internal sealed partial record Pointing(IntPtr Window,Point Cursor,Rectangle Area,long At,uint Process,string Title){
        internal bool SameWindow(IntPtr window,uint process,string title,Rectangle area)=>
            Window!=0 && Window==window && Process!=0 && Process==process && Title==title &&
            Area==area && Area.Contains(Cursor);

        internal bool Matches(Pointing? observed)=>
            observed!=null && SameWindow(observed.Window,observed.Process,observed.Title,observed.Area) &&
            observed.At>=At && observed.At-At<8000 && Area.Contains(observed.Cursor) &&
            Math.Abs((long)Cursor.X-observed.Cursor.X)<=6 && Math.Abs((long)Cursor.Y-observed.Cursor.Y)<=6 &&
            WithinQueuedControl(observed.Cursor);
    }
}
