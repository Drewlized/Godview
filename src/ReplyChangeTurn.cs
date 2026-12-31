using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using F=System.Windows.Forms;

namespace DrewOrbit;

// Changes the floating answer by voice or typing. The text itself shows the result,
// so a reply in words comes only when there is something to say.
public partial class Popup{
    (string Text,long At,Rectangle? Work)? lastFloat;
    bool replyActed;   // The last request did something in a program.
    bool replyChanged; // The last request changed the floating answer.
    bool replyTold;    // The last request was a question with a long answer.
    bool FloatsNow=>floating?.Visible==true;
    // The words of an answer are kept for a short while after they have gone, for "make
    // it bigger". An older answer never comes back.
    const long KeepsWords=30000;
    int forgetting;
    void Remember(string words,Rectangle work){lastFloat=(words,Now,work);_=Forget(++forgetting);}
    async Task Forget(int mine){
        while(mine==forgetting && lastFloat is {} last){
            if(floating?.Closed==true){lastFloat=null;return;}
            if(floating?.Visible==true)lastFloat=last with{At=Now};
            else if(Now-last.At>=KeepsWords){lastFloat=null;return;}
            await Task.Delay(1000);
        }
    }
    (string Text,long At,Rectangle? Work)? Recent=>floating?.Closed!=true && lastFloat is {} l && (floating?.Visible==true || Now-l.At<KeepsWords)?l:null;
    long askedColor;

    // "It" is the window of the last requests. It is the answer only right after a change of the answer or a long
    // answer, or when no window was opened, moved or changed in the last two minutes.
    ReplyChange.Change? ReadReplyChange(string q,bool showing,bool faded=false,int turn=0){
        bool acted=replyActed && !replyChanged;
        var change=ReplyChange.Read(q,showing,acted,faded,replyChanged);
        // "Your text" and "the answer" need no memory.
        if(change==null || ReplyChange.Read(q,showing,true,faded)!=null)return change;
        if(change.Kind==ReplyChange.Kind.Move && TwoPlaces(q,turn))return null;
        if(change.Kind is not (ReplyChange.Kind.Bigger or ReplyChange.Kind.Smaller or ReplyChange.Kind.NormalSize or ReplyChange.Kind.Move or ReplyChange.Kind.Clear) || acted || replyChanged || replyTold)return change;
        // Nothing here moves a window to a corner of the screen, but the answer can go there. Left and right may be a screen.
        if(change is {Kind:ReplyChange.Kind.Move,Value:not ("there" or "left" or "right")} && !change.Value.StartsWith("display:",StringComparison.Ordinal))return change;
        try{return conversation.Current(LookAround(Desktop.Target(previous)),true)!=null?null:change;}
        catch(Exception e)when(e is InvalidOperationException or Win32Exception){return null;}
    }

    // Null: not about the answer. Empty: done and visible.
    string? ReplyChangeTurn(string q,int turn=0){
        bool visible=FloatsNow;
        ReplyChange.Change? change=ReadReplyChange(q,visible || Recent!=null,!visible && Desktop.Target(previous)!=0,turn);
        // When the answer has gone, "move it" and "remove it" mean something else on the screen.
        if(!visible && change?.Kind is ReplyChange.Kind.Move or ReplyChange.Kind.Clear)change=ReadReplyChange(q,visible,turn:turn);
        if(change==null && Now<askedColor && ReplyChange.Color(q) is {} named)change=new(ReplyChange.Kind.Color,named);
        askedColor=0;
        if(change==null)return null;
        // Once it is gone, "it" is something else again.
        replyChanged=change.Kind!=ReplyChange.Kind.Clear;
        var next=replyChoice;Func<Size,Point>? spot=null;string? screen=null;bool move=change.Kind==ReplyChange.Kind.Move;string note="";
        switch(change.Kind){
            case ReplyChange.Kind.Clear:lastFloat=null;floating?.Clear();return "";
            case ReplyChange.Kind.AskColor:askedColor=Now+45000;return "Which color? For example red, blue, green or white.";
            case ReplyChange.Kind.Bigger:next=next with{Size=ReplyChoice.Step(next.Size,1)};if(next==replyChoice)note="That’s the biggest size.";break;
            case ReplyChange.Kind.Smaller:next=next with{Size=ReplyChoice.Step(next.Size,-1)};if(next==replyChoice)note="That’s the smallest size.";break;
            case ReplyChange.Kind.NormalSize:next=next with{Size=1};break;
            case ReplyChange.Kind.Style:next=next with{Look=change.Value!=""?change.Value:next.Look=="Trail"?"Ink":"Trail"};break;
            case ReplyChange.Kind.Color:
                next=next with{Color=change.Value};
                if(change.Value=="black" && next.Look=="Ink")note="Ink is already black, so its words stay white.";
                break;
            case ReplyChange.Kind.NormalColor:next=next with{Color=""};break;
            case ReplyChange.Kind.Faster:next=next with{Speed=Math.Round(Math.Min(DrewOrbit.ReplyStyle.Fastest,next.Speed+.25),2)};if(next==replyChoice)note="That’s the fastest.";break;
            case ReplyChange.Kind.Slower:next=next with{Speed=Math.Round(Math.Max(DrewOrbit.ReplyStyle.Slowest,next.Speed-.25),2)};if(next==replyChoice)note="That’s the slowest.";break;
            case ReplyChange.Kind.NormalSpeed:next=next with{Speed=1};break;
        }
        if(move){
            try{
                if(change.Value=="there"){
                    var p=F.Cursor.Position;screen=F.Screen.FromPoint(p).DeviceName;spot=_=>p;
                }else if(change.Value.StartsWith("display:",StringComparison.Ordinal))
                    screen=Desktop.NamedScreen(change.Value[8..],Recent is {Work:{} w}?F.Screen.FromRectangle(w).DeviceName:Here())?.Device;
            }catch(InvalidOperationException ex){return ex.Message;}
        }
        else if(next!=replyChoice && !SaveReply(next))note="I couldn’t save that, so it lasts until Godview closes.";
        try{return Restyle(change,spot,screen,move,note);}
        catch(Exception e) when(e is InvalidOperationException or Win32Exception or ExternalException or ArgumentException){
            Trace.WriteLine("Floating reply change failed: "+e.GetType().Name);EndReply();return note!=""?note:"I’ll use that for the next answer.";
        }
    }
    // Without pushing away the answer it is about.
    void SayBeside(string q,string note){
        if(floating?.Visible!=true){Thread(q,note);return;}
        Question.Text=asSaid.Show(q);Answer.Text=note;
        try{(floatingWords??=new FollowCaption()).Present(note,0,Desktop.Target(previous));}
        catch(Exception e) when(e is InvalidOperationException or Win32Exception or ExternalException){Thread(q,note);}
    }
    string Restyle(ReplyChange.Change change,Func<Size,Point>? spot,string? screen,bool move,string note){
        string again=floating?.Visible==true?floating.Text:Recent?.Text??"";
        if(again.Length==0)return note!=""?note:"This is how answers look now.";
        var place=screen!=null?Desktop.ReplyScreens().FirstOrDefault(s=>s.Device==screen):Recent is {Work:{} work}?Desktop.ReplyScreens().FirstOrDefault(s=>s.Work==work):null;
        if(move && change.Value!="there" && screen==null && place!=null){
            var (x,y)=ReplyChange.Corners(change.Value);spot=ReplyPlace.At(place.Work,place.Scale,x,y);
        }
        // Another look or size keeps the place.
        else if(!move && floating?.Corner is {} corner)spot=_=>corner;
        if(Scene(place?.Device) is not {} scene)return move?"I can’t put it there without covering something private or a full-screen app.":note;
        scene=scene with{Spot=spot,Busy=spot!=null?null:scene.Busy,Ring=move?null:scene.Ring,About=move?null:scene.About};
        floating??=NewFloating();
        (floating.Style,floating.Speed)=(replyChoice.Style,replyChoice.Speed);
        double? size=change.Kind is ReplyChange.Kind.Faster or ReplyChange.Kind.Slower or ReplyChange.Kind.NormalSpeed?null:floating.Change(replyChoice.Style,replyChoice.Size,scene,move);
        if(size==null){floating.TextSize=replyChoice.Size;if(!floating.Show(again,scene,true))return note!=""?note:"That doesn’t fit on this screen.";}
        else if(size<replyChoice.Size){SaveReply(replyChoice with{Size=size.Value});note="That’s the biggest that fits here.";}
        replyScene=scene;Remember(again,scene.Work);
        return note;
    }
}
