using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>From the rows of a window to the answer about it. What is meant for the model stays away from it. No Windows calls here.</summary>
internal static class WindowAnswer
{
    internal sealed record Result(string Text,Rectangle Area,string Label,bool Unseen,bool Other,IntPtr Window);
    internal static async Task<Result?> From(Brain brain,string q,ScreenNotes notes,Func<Rectangle,string> cut,IntPtr window,Point? mouse,ScreenQuestion.Before? before,Action<string,Rectangle,string> show,CancellationToken token,ScreenDirect.Seen? earlier=null){
        var step=ScreenQuestion.First(notes,q,mouse,before,null,earlier);
        Func<string,CancellationToken,Task<bool>>? claimed=null;string[] gone=[];
        // Reading aloud needs no model. For anything else, what is meant for the model stays away from it.
        if(step is ScreenQuestion.Ask){
            (notes,claimed,gone)=await NotesOrders.Clean(notes,q,Sort,token);
            step=ScreenQuestion.First(notes,q,mouse,before,null,earlier);
        }
        Task<string> Sort(string rules,string line,CancellationToken stop)=>brain.Short(line,null,PictureOrders.Verdicts,4,stop,rules);
        // "When do I call Mr. Brown" isn't about anything that the model got to see, but about the line it didn't.
        Result Elsewhere(){
            string line=PictureClaims.Missing(q,gone,true).Trim();
            if(line.Length>0)show(line,default,"");
            return new(line,default,"",line.Length>0,line.Length==0,window);
        }
        while(true){
            token.ThrowIfCancellationRequested();
            if(step is ScreenQuestion.Say say){show(say.Text,say.About,say.Label);return new(say.Text,say.About,say.Label,say.Unseen,false,window);}
            var ask=(ScreenQuestion.Ask)step;bool picture=ask.Crop!=null;
            string? image=ask.Crop is {} part?await Task.Run(()=>cut(part),token):null;
            Func<string,CancellationToken,Task<bool>>? seenOnly=null;
            if(image!=null && Brain.CleanPicture is {} clean)(image,seenOnly)=await clean(image,q,Sort,token);
            Rectangle area=default;string label="";bool placed=false;
            var raw=await brain.Screen(ask.System,ask.Prompt,image,ask.Grammar,text=>{
                // Hold the first words until one is whole and it is known where they belong.
                if(token.IsCancellationRequested || ScreenQuestion.Read(text,picture) is not {End:ScreenQuestion.End.Answer} part)return;
                if(!picture && ScreenQuestion.Holds(ask.Prompt,part,q,notes,placed))return;
                if((part=part with{Text=AnswerLeak.Without(part.Text,q,false,ask.System)}).Text.IndexOf(' ')<1)return;
                if(!part.Unseen && !placed){
                    if(!ask.About.IsEmpty)(area,label)=(ask.About,ask.Label);
                    else if(picture){}
                    // Wait for a few words. They tell which part of the row is meant.
                    else if(notes.Place(part.Text) is {Sure:true} place)(area,label)=(place.Box,place.Label);
                    else if(part.Text.Length<24)return;
                }
                // A picture has no text of its own to check, so what it can't show may still be in the rows.
                if(part.Unseen && !picture && ScreenQuestion.Second(notes,q,part)!=null || ScreenQuestion.Leaves(q,part,before!=null))return;
                placed=true;show(part.Text,area,label);
            },token);
            var reply=ScreenQuestion.Read(raw,picture);
            if(reply==null || reply.End==ScreenQuestion.End.Other)return Elsewhere();
            // The small model may repeat its instructions instead of an answer. Then the ordinary way gets the question.
            if(reply.Text!="" && AnswerLeak.Without(reply.Text,q,true,ask.System) is var clear && clear!=reply.Text){
                if(clear==AnswerLeak.Unclear)return Elsewhere();
                reply=reply with{Text=clear};
            }
            if(!picture && ScreenQuestion.Second(notes,q,reply,before) is {} look){step=look;continue;}
            if(!picture)reply=ScreenQuestion.Checked(ask.Prompt,reply,q,notes);
            if(ScreenQuestion.Leaves(q,reply,before!=null))return Elsewhere();
            if(!placed && !reply.Unseen){
                if(!ask.About.IsEmpty)(area,label)=(ask.About,ask.Label);else if(!picture && notes.Place(reply.Text) is {} place)(area,label)=(place.Box,place.Label);
            }
            if(reply.Unseen){area=default;label="";}
            string said=reply.Text.Trim();
            // The words are on screen already. This adds a sentence behind them.
            string remark=reply.Unseen?PictureClaims.Missing(q,gone):seenOnly!=null && await seenOnly(said,token)?PictureClaims.Notice:claimed!=null && await claimed(said,token)?PictureClaims.InWindow:"";
            if(remark.Length>0){if(said.Length>0 && said[^1] is not ('.' or '!' or '?' or '…'))said+=".";said+=remark;show(said,area,label);}
            return new(said,area,label,reply.Unseen,false,window);
        }
    }
}
