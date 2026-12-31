using System;
using System.Linq;

namespace DrewOrbit;

// Captions follow the window the person is working in. A caption that is still
// showing stays on its display, so a line never jumps while it is being read.
internal sealed class CaptionPlace{
    string shown="";
    int state=-1;
    internal string Choose(string? working,string main,string[] displays,bool visible,int next){
        bool stay=visible && next==state && displays.Contains(shown);
        if(!stay)shown=working!=null && displays.Contains(working)?working:main;
        state=next;
        return shown;
    }
}
