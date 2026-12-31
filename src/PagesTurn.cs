using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// More than one page of Windows Settings in a sentence.
public partial class Popup
{
    /// <summary>How long a page stays before the next one takes its place.</summary>
    static int pageLook=4000;
    long pageShown=long.MinValue/2;
    void PageShown()=>pageShown=Environment.TickCount64;
    /// <summary>Two pages among several things: the one before stays a moment. A request of its own never waits.</summary>
    async Task<bool> PageSeen(string next,CancellationToken token)=>parts is not {At:>0} || await PageLook(next,token);
    /// <summary>Waits until the page before was there long enough. False when the person began to use it.</summary>
    async Task<bool> PageLook(string next,CancellationToken token)
    {
        if(Environment.TickCount64-pageShown<pageLook)Caption(next+" comes in a moment.");
        // A key that was down before doesn't count, only a new press.
        var before=LastInput();
        for(bool down=Desktop.InputHeld();Environment.TickCount64-pageShown<pageLook;){
            await Task.Delay(30,token);
            bool now=Desktop.InputHeld();
            if(now && !down)return false;
            var after=LastInput();
            // Something came in, but no key is down and the pointer stands still: the mouse wheel.
            if(!now && !down && before is {} b && after is {} a && a.At!=b.At && a.Cursor==b.Cursor)return false;
            before=after;down=now;
        }
        await TaskCheckpoint(token);RequireReadyToDispatch();
        return true;
    }
    // Where Windows doesn't tell, such as behind its own secure screen, the pages just go on.
    static Desktop.Activity? LastInput(){try{return Desktop.Measure();}catch(InputTakeoverException){return null;}}
    // Settings has one window, so the pages come one after the other. Who already works in one keeps it.
    async Task<string> ShowPages(string q,WindowsSettings.Page[] pages,CancellationToken token)
    {
        // Without words, the plan has asked already.
        if(q!="")await AllowWindowsStep(q,"Open "+string.Join(", then ",pages.Select(p=>p.Title))+" in Settings?","Open",token);
        for(int i=0;i<pages.Length;i++){
            if(i>0 && !await PageLook(pages[i].Title,token)){
                Ask(new(null,0,pages[i..],false),45);
                return "Opened "+pages[i-1].Title+". You’re using it, so I left it open. Say “"+pages[i].Title+"” for the "+(i+1<pages.Length?"next":"other")+" one.";
            }
            State(2,"Acting");
            windows.OpenPage(pages[i].Uri);PageShown();
        }
        Ask(new(null,0,pages[..^1],false),45);
        return "Opened "+string.Join(", then ",pages.Select(p=>p.Title))+". Settings shows one page at a time. Say “"+pages[0].Title+"” to go back.";
    }
}
