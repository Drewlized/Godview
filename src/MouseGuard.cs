using System;
using System.Drawing;
using System.IO;
using System.Threading;

namespace DrewOrbit;

/// <summary>
/// When GODVIEW is closed by force, it can't let go of the mouse button any more. So a second, tiny GODVIEW listens on a pipe while a button is
/// held. Windows closes the pipe with the first one, whatever ended it. If the last word was "hold", the button is let go here.
/// It never presses anything, and it ends by itself.
/// </summary>
internal static class MouseGuard
{
    internal const string Argument="--mouse-guard";
    /// <summary>A button that is held. Safe is where an unfinished drag goes back to, or null for a line in a drawing. Window is what lay there when it began.</summary>
    internal readonly record struct Hold(bool Right,Point? Safe,nint Window=0);
    internal static string Say(Hold? hold)=>hold is not {} h?"free":h.Safe is {} p?$"hold {(h.Right?1:0)} {p.X} {p.Y} {h.Window}":$"hold {(h.Right?1:0)}";
    internal static Hold? Hear(string line){
        var bits=line.Split(' ');
        if(bits.Length is not (2 or 5) || bits[0]!="hold" || bits[1] is not ("0" or "1"))return null;
        if(bits.Length==2)return new(bits[1]=="1",null);
        return int.TryParse(bits[2],out int x) && int.TryParse(bits[3],out int y) && nint.TryParse(bits[4],out nint window)?new(bits[1]=="1",new(x,y),window):null;
    }
    /// <summary>Reads until the pipe closes. Gives what was still held then.</summary>
    internal static Hold? Listen(TextReader pipe){
        Hold? last=null;
        try{while(pipe.ReadLine() is {} line)last=Hear(line);}catch(IOException){}
        return last;
    }
    /// <summary>The same end as in HeldButton: Esc for a drag that Windows runs, then the release, where the drag began.</summary>
    internal static bool LetGo(IMouseWire wire,Hold hold,int tries=300){
        Point? last=wire.Where();bool locked=false;
        for(int i=0;i<tries;i++){
            // After a locked PC the pointer has moved since: the person is back and has the mouse.
            var now=wire.Where();
            if(now==null)locked=true;
            else if(locked && last!=null && !MouseGesture.Near(now,last.Value))return false;
            else last=now;
            // Up already, or the person has clicked since.
            if(!wire.Down(hold.Right) && wire.Where()!=null)return true;
            // Esc goes only to the window where the drag began. If another one lies there now, the button is let go without moving.
            bool same=hold.Safe is {} p && hold.Window!=0 && wire.Under(p)==hold.Window;
            if(hold.Window!=0 && wire.Dragging(hold.Window)){wire.Cancel(hold.Window);wire.Wait(60);}
            if(wire.Send(same?hold.Safe:null,false,hold.Right) && wire.Where() is {} left){
                last=left;
                for(int look=0;look<10;look++){if(!wire.Down(hold.Right))return true;wire.Wait(5);}
            }
            // A locked PC takes no input yet.
            wire.Wait(i<10?100:1000);
        }
        return false;
    }
}
