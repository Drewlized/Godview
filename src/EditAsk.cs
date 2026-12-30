using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    /// <summary>One step that waits for a clear yes on the next turn.</summary>
    sealed record EverydayAsk(string Question,Func<CancellationToken,Task<string>> Run);
    // Automatic actions off always waits for the button. Otherwise a question waits for a spoken or typed yes.
    async Task<string> Everyday(string q,string? question,string summary,string button,Func<CancellationToken,Task<string>> run,CancellationToken token)
    {
        if(Navigate.IsChecked!=true)await Review(q,question??summary,button,token);
        else if(question!=null){Ask(new(null,0,null,false,Each:new(question,run)),45);return question;}
        return await run(token);
    }
    async Task<string?> EverydayReply(string cmd,WindowsOpen open,CancellationToken token)
    {
        if(open.Each is not {} each)return null;
        // "Okay" can only mean that the question was heard. Ask it again.
        if(WindowsControl.Heard(cmd)){Ask(open,45);return each.Question;}
        if(WindowsControl.YesNo(cmd) is not bool agreed)return null;
        return agreed?await each.Run(token):"Okay. I left it alone.";
    }
}
