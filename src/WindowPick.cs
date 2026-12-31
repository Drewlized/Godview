using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Holds the numbered question for one turn. The next request either answers it
// or drops it, so an old list can never catch a later "two".
public partial class Popup
{
    internal sealed record WindowPick(WindowCard[] Cards,Func<WindowCard,CancellationToken,Task<string>> Then,long Until,SourceReader.Reply? Values=null);
    // Now: the question that was open when this turn began.
    WindowPick? windowPick,windowPickNow;
    // A typed request clears the open questions after its turn began. It still answers its own.
    partial void DropWindowPick(bool next){if(next)windowPickNow=windowPick;windowPick=null;}
    // "The first one" answers the open list, so the conversation before it must not read those words first.
    bool AnswersWindowPick(string q)=>windowPickNow is {} p && Now<p.Until &&
        (p.Values is {} v?SourceReader.Chosen(Actions.CommandText(q),v.Open):WindowChoice.Answer(Actions.CommandText(q),p.Cards))!=null;
    WindowPick? TakeWindowPick(){
        var pick=windowPickNow;windowPickNow=null;
        return pick!=null && Now<pick.Until?pick:null;
    }
    string AskWindow(WindowCard[] cards,Func<WindowCard,CancellationToken,Task<string>> then){
        DropWindowsQuestion();
        windowPick=new(cards,then,Now+45000);
        return WindowChoice.Question(cards);
    }
    // A switch that fits several windows used to end there.
    void KeepWindowChoice(Exception failure,string request){
        if(failure is WindowChoice.NeededException needed)AskWindow(needed.Cards,(card,token)=>SwitchTo(request,card,token));
    }
    async Task<string?> WindowPicked(string words,WindowPick pick,IntPtr near,CancellationToken token){
        if(pick.Values is {} values){
            if(SourceReader.Chosen(Actions.CommandText(words),values.Open) is not int one)return null;
            if(one==WindowChoice.Everything){windowPick=pick with{Until=Now+45000};return "I can only take one. Say its number.";}
            return one<0?"Okay. None of those.":SourceReader.Picked(values,one);
        }
        int? display=null;
        try{display=Desktop.ChosenDisplay(words,near);}catch(InvalidOperationException){}
        if(WindowChoice.Answer(Actions.CommandText(words),pick.Cards,display) is not int index)return null;
        if(index==WindowChoice.Everything){AskWindow(pick.Cards,pick.Then);return "I can only take one. Say its number.";}
        if(index<0)return "Okay. I left those windows alone.";
        var card=pick.Cards[index];
        var now=await Task.Run(()=>Desktop.WindowCardOf(card.Handle),token).WaitAsync(TimeSpan.FromSeconds(3),token);
        if(now is {Readable:false})return "I can’t use "+now.App+" now. "+now.Why;
        if(!card.Unchanged(now))return "That window changed or closed. Please ask again.";
        return await pick.Then(now!,token);
    }
    async Task<string> SwitchTo(string request,WindowCard card,CancellationToken token){
        if(Navigate.IsChecked!=true)await Review(request,"Switch to "+card.Label+"?","Switch",token);
        await TaskCheckpoint(token);
        State(2,"Switching");
        await Task.Run(()=>{
            token.ThrowIfCancellationRequested();
            if(!card.Unchanged(Desktop.WindowCardOf(card.Handle)))throw new InvalidOperationException("That window changed or closed. Please ask again.");
            RequireReadyToDispatch();
            Desktop.Focus(card.Handle);
        },token);
        previous=card.Handle;
        return "Switched to "+card.Label+". If there was more to do, ask for it now.";
    }
}
