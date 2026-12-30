using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// "What date is in the Outlook email?" while another app is in front.
public partial class Popup
{
    // Null means that this is not such a question. Everything else stays as it was.
    async Task<string?> SourceTurn(string request,IntPtr target,CancellationToken token){
        string words=Actions.CommandText(request);
        var kind=CrossPlan.Read(words,out var plan);
        if(kind==CrossPlan.Kind.None || plan is {ReadsOnly:false})return null;
        // Secrets in the window in front are left to the rules that exist today.
        if(kind==CrossPlan.Kind.Secret)return System.Text.RegularExpressions.Regex.IsMatch(words,@"(?i)\b(?:this|current|active)\b")?null:
            "I don’t read passwords, codes, or card, account or ID numbers from other windows.";
        int? display=plan!.SourceDisplay.Length>0?Desktop.ChosenDisplay(plan.SourceDisplay,target):null;
        var cards=await Task.Run(Desktop.WindowCards,token).WaitAsync(TimeSpan.FromSeconds(3),token);
        var found=WindowChoice.Find(plan.Source,cards,display,target);
        // The window in use fits: the usual way handles it.
        if(found.Match==WindowChoice.Match.NotThis || found.Cards.Any(c=>c.Handle==target))return null;
        if(found.Match==WindowChoice.Match.None){
            // A website can be meant without being open. And the browser in front may
            // show a file whose name isn't in its title.
            if(System.Text.RegularExpressions.Regex.IsMatch(plan.Source,@"(?i)\b(?:web ?)?site\b") ||
               display==null && WindowChoice.FrontMayFit(plan.Source,cards.FirstOrDefault(c=>c.Handle==target)))return null;
            // Never answer from the window in front as if it were the one that was named.
            string[] open=[..cards.Select(c=>c.App).Distinct().Take(6)];
            return "I don’t see “"+plan.Source+"” among the open windows"+(plan.SourceDisplay.Length>0?" "+plan.SourceDisplay:"")+", so I didn’t read anything."+
                (open.Length>0?" Open now: "+string.Join(", ",open)+".":"")+" If you mean the window in front, say “this window”.";
        }
        windowsPrivate=true;
        if(found.Match==WindowChoice.Match.Several)return AskWindow(found.Cards,(card,next)=>ReadSource(plan,card,next));
        return await ReadSource(plan,found.Card!,token);
    }
    async Task<string> ReadSource(CrossPlan plan,WindowCard card,CancellationToken token){
        await TaskCheckpoint(token);
        State(2,"Reading");
        return await SourceReader.Read(plan,card,Desktop.SourceEyes,token);
    }
}
