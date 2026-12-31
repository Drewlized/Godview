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
        const string Secret="I don’t read passwords, codes, or card, account or ID numbers from other windows. For a booking, ask for the booking number.";
        // Secrets in the window in front are left to the rules that exist today.
        if(kind==CrossPlan.Kind.Secret && (plan==null || WindowChoice.PointsAtFront(plan.Source)))
            return System.Text.RegularExpressions.Regex.IsMatch(words,@"(?i)\b(?:this|current|active)\b")?null:Secret;
        int? display=plan!.SourceDisplay.Length>0?Desktop.ChosenDisplay(plan.SourceDisplay,target):null;
        WindowCard[] cards;
        try{cards=await Task.Run(Desktop.WindowCards,token).WaitAsync(TimeSpan.FromSeconds(3),token);}
        catch(TimeoutException){return kind==CrossPlan.Kind.Other?null:"Windows took too long to list the open windows, so I didn’t read anything. Please ask again.";}
        var found=WindowChoice.Find(plan.Source,cards,display,target);
        if(kind==CrossPlan.Kind.Secret)return found.Cards.Any(c=>c.Handle==target)?null:Secret;
        // A question about a window behind that needs more than looking up a value.
        // Without this, the window in front would be asked.
        if(kind==CrossPlan.Kind.Other)
            return found.Cards.Length==0 || found.Cards.Any(c=>c.Handle==target)?null:
                "I can only look up a date, time, amount, number, email address, phone number, link or labeled text in a window behind the one in use. Bring "+found.Cards[0].App+" to the front and ask again.";
        // The window in use fits: the usual way handles it.
        if(found.Match==WindowChoice.Match.NotThis || found.Cards.Any(c=>c.Handle==target))return null;
        if(found.Match==WindowChoice.Match.None){
            // A website can be meant without being open. And the browser in front may
            // show a file whose name isn't in its title.
            if(WindowChoice.Papers(plan.Source) || System.Text.RegularExpressions.Regex.IsMatch(plan.Source,@"(?i)\b(?:web ?)?site\b") ||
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
        var reply=await SourceReader.Read(plan,card,Desktop.SourceEyes,token);
        // The values stay for one answer, at most 45 seconds.
        if(reply.Open.Length>1){DropWindowsQuestion();windowPick=new([card],(_,_)=>Task.FromResult(""),Now+45000,reply);}
        return reply.Text;
    }
}
