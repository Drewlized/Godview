using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Spoken presses, such as "click Library" or "click Music, then click Library", end after a shorter pause than other sentences.
// What the person adds after that is one more part of the list.
public partial class Popup{
    // During a pause: when the careful reading is a list of presses for this window, and its last name is whole, the
    // sentence needn't wait as long as one that may go on. It only looks at the window. Nothing is pressed for this.
    async Task EndsWithList(SpeechDraft pause,float[] samples,CancellationToken token){
        try{
            if(!Desktop.FastDesk.PressesOn || check)return;
            string said=AssistantAddress.Body((await pause.Text.WaitAsync(token)).Trim());
            if(!FastAsked.Possible(said) || NeedsCompleteSpeech(said) || SpokenRepair.Dangling(said))return;
            var h=Desktop.Target(previous);
            if(!WordPlan(said,h) || session!=null)return;
            var idle=await Desktop.ReadyForRequest(token);
            if(idle.Window!=h || DeskFor(h,idle,null) is not {} desk)return;
            // For a list, this reading of the window also serves the plan.
            var plan=await Task.Run(()=>WordPlanner(desk,said,h).Next(said,[],token),token);
            if(plan==null || token.IsCancellationRequested || session!=null || glimpse is not {} seen)return;
            if(!FastAsked.Whole(said,seen.Screen.Controls.Select(c=>c.Name)) || (await recognizer!) is not {} ears)return;
            pause.WholeList=true;ears.WholeList=samples;listAt=Now;
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}
        // Then the sentence ends as usual.
        catch(Exception ex){Flow(phrase,"list check "+ex.GetType().Name);}
    }
    // "Then click Print", said after a list that had already begun, belongs to it.
    long listAt=-60000;
    partial void MoreOfList(ref string words){if(Now-listAt<15000)words=FastAsked.More(words);}
}
