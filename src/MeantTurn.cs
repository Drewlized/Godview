using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    /// <summary>
    /// Before the AI model sorts a request, it fills in a form for the everyday kinds that the sorting doesn't know.
    /// What the form says goes through the same rules as if the person had said it in plain words. Null: it gets sorted as always.
    /// </summary>
    async Task<string?> MeantTurn(string q,IntPtr target,SpeechTurn spoken,CancellationToken token,int traceId)
    {
        if(brain.Online!=null || !MeantForm.Might(q))return null;
        string reply;
        try{reply=await brain.Short(q,null,MeantForm.Grammar,60,token,MeantForm.Rules);}
        catch(Exception e) when(!token.IsCancellationRequested && e is IOException or HttpRequestException or TimeoutException or OperationCanceledException){return null;}
        token.ThrowIfCancellationRequested();
        if(MeantForm.Read(reply,q,DateTime.Now) is not {} meant)return null;
        if(meant.Answer!=null)return meant.Answer;
        if(meant.Page is {} page){
            if(Navigate.IsChecked==true && Sensitive(q) && !QuickPage.Harmless(page.Name,q))return null;
            return await PageTurn(q,page,token,QuickPage.Harmless(page.Name,q));
        }
        string said=meant.Said!;
        string? done=await DelayTurn(said,target,nothingOpen,token) ?? await WindowsTurn(said,target,nothingOpen,token);
        if(done!=null && meant.Then is string second){
            string? also=await DelayTurn(second,target,nothingOpen,token) ?? await WindowsTurn(second,target,nothingOpen,token);
            return done.TrimEnd()+" "+(also??$"I couldn’t do the other part: {second}.");
        }
        // A plain step of the volume is one of the model's own words. With an intent given, no second form is asked for.
        return done ?? (said is "turn the volume up" or "turn the volume down"?await Understand(said,target,0,spoken,token,null,traceId,new Intent("system","volume "+said[16..])):null);
    }
}
