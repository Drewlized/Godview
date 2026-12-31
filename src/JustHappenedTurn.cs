using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup{
    // The words go into the answer and nowhere else. Neither the step log nor the task history holds them.
    string? JustTurn(string q)=>JustHappened.Mine.On && LiveScreen.On?JustHappened.Mine.Answer(Actions.CommandText(q),Now,conversation.LastDid):null;
}
public static partial class Desktop{
    // The words of the window in front, with what stays out already gone. The picture is the one that was just read, so its words are known.
    static async Task NoteFront(nint h,Func<bool> same,CancellationToken token){
        long at=Environment.TickCount64;
        nint program=FastDesk.OwnerOf(h);
        bool box=program!=h || AutomationClass(h)=="#32770";
        string app=ReadWindow(program)?.App??ReadWindow(h)?.App??"";
        var reading=await ScreenReader.Read(h,null,token).ConfigureAwait(false);
        // Another page can have come while it was read. Then nothing of it is kept.
        if(!same() || await MayBePrivate(h,token).ConfigureAwait(false) || await ShowsSecret(h,token).ConfigureAwait(false) || !same())return;
        JustHappened.Mine.Add(JustHappened.From(reading.Notes,at,h,program,app,box,reading.Secrets.Length>0));
    }
}
