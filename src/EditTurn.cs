using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>"Select the second paragraph", "make the title bold", "fix the spelling here". Null means "not mine, carry on".</summary>
public partial class Popup
{
    async Task<string?> EditTurn(string q,IntPtr target,CancellationToken token)
    {
        if(EditRequest.Read(Actions.CommandText(q)) is not {} ask)return null;
        Desktop.TextSpot? spot=null;
        if(target!=0)
            try{spot=await Task.Run(()=>Desktop.ReadTextSpot(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
            catch(Exception e)when(e is TimeoutException or System.Windows.Automation.ElementNotAvailableException or System.Runtime.InteropServices.COMException){}
        // "Make it bold" and "put this at the top" can mean the floating answer or a window. They are about text only with text selected.
        if(spot==null)return ask.Part.Unit is "sentence" or "paragraph" or "word"?"Click in the text first, then say it again.":null;
        if(spot.Refuse!=null)return ask.Selection?null:spot.Refuse;
        var plan=await Task.Run(()=>TextEdit.Plan(ask,spot.Text,spot.Start,spot.Length,Spelling.Check),token);
        if(plan==null)return null;
        if(plan.Refuse!=null)return plan.Refuse;
        async Task<string> Run(CancellationToken ct){
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            UndoLog.Begin(TaskHistoryRules.Keep(q).Text);
            string done=await Task.Run(()=>ask.Act==EditAct.Style?Desktop.StyleText(spot,plan,ask,ct,RequireReadyToDispatch):Desktop.EditText(spot,plan,ct,RequireReadyToDispatch),ct);
            // Only when all of it was done.
            return done==plan.Done && ask.Act is not (EditAct.Style or EditAct.Select)?done+BeforeAfter.Of(plan.Before,plan.Changes):done;
        }
        if(ask.Act==EditAct.Select)return await Run(token);
        return await Everyday(q,plan.Question,plan.Say,"Change it",Run,token);
    }
}
