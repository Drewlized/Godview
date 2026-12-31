using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    /// <summary>"Scroll to the prices", "back to the top". Null when the words are about something else, or when another way should try.</summary>
    async Task<string?> ScrollPlaceTurn(string q,IntPtr target,CancellationToken token)
    {
        if(PlaceWish.Read(q) is not {} wish || Navigate.IsChecked!=true || target==0 || Intent.IsDiscussion(q))return null;
        var (own,video,web,writing)=await Task.Run(()=>(Desktop.OwnPlacesIn(target),Desktop.PlayerWindow(target),Desktop.Browser(target) || Desktop.PageApp(target),Desktop.WritingIn(target)),token);
        // "Skip to the end" is about the video, "go to the end" about the text that is being written.
        if(own || !wish.Sure && video || wish.To is "top" or "bottom" && writing)return null;
        State(2,"Scrolling");
        await TaskCheckpoint(token);
        if(wish.To is "top" or "bottom" or "middle" or "back"){
            if(await Uncovered(target,token,()=>Desktop.PlaceEdge(target,wish,token,RequireReadyToDispatch)) is string moved)return moved;
            // This window only knows the keys for it. They are checked like any other key.
            return wish.To is "top" or "bottom" && wish.Part==""?await KeyTurn(q,wish.To=="top"?new("Ctrl+Home",36,true):new("Ctrl+End",35,true),target,token):"This window doesn\u2019t say how far it is scrolled, so I can\u2019t do that here.";
        }
        var view=await Desktop.ReadPlaces(target,token);
        if(view==null)return null;
        int at;bool strong=true;
        if(wish.To is "next" or "previous"){
            at=PlaceText.Next(wish.To=="next",view.Spots,view.High);
            if(at<0)return view.Spots.Any(s=>s.Kind=="heading")?wish.To=="next"?"There\u2019s no further heading on this page.":"There\u2019s no heading before this one.":null;
        }
        else{
            (at,strong)=PlaceText.Find(wish,view.Spots);
            if(!strong && !web && await Uncovered(target,token,()=>Desktop.PlaceInText(target,wish.Name,token,RequireReadyToDispatch)) is string there)return there;
            // No heading has these words. The model on this PC may know which one is meant. It only reads the headings.
            if(!strong && !check){
                int meant=await PlacePick.Pick(q,view.Spots,brain.FastKind,token);
                token.ThrowIfCancellationRequested();
                if(meant>=0)at=meant;
            }
            // "Skip to content" and "go to the opinion section" can mean a link to press. That is for the ordinary way.
            if(at>=0 && !wish.Sure && view.Spots[at].Kind is "link" or "button")return null;
            if(at<0)return wish.Sure && web && view.Spots.Length>=8?$"I can\u2019t find \u201c{wish.Name}\u201d in what this page has loaded, so I didn\u2019t scroll.":null;
        }
        return await Uncovered(target,token,()=>Desktop.BringPlace(target,view,at,token,RequireReadyToDispatch));
    }
}
