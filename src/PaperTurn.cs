using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// "Make a shopping list from the recipe I'm holding up." The camera goes on only for these words, for a few seconds, and
/// no picture is kept. The first time since the start it asks. A list is shown before anything is added to it.
/// </summary>
public partial class Popup
{
    bool cameraAgreed;
    async Task<string?> PaperTurn(string q,string cmd,bool click,CancellationToken token)
    {
        if(Intent.IsDiscussion(q))return null;
        if(PaperRequest.InMore(cmd))return "I can read a paper out or make a list from it, but I can’t do more with it in the same sentence yet. I did nothing.";
        if(PaperRequest.Read(cmd) is not {} request)return null;
        windowsPrivate=true;
        if(cameraAgreed && !click)return await LookAtPaper(q,request,token);
        string question="Turn the camera on for a few seconds to read it? No picture is kept.";
        if(click || Navigate.IsChecked!=true){
            await Review(q,question,"Turn on",token,click);
            cameraAgreed=true;return await LookAtPaper(q,request,token);
        }
        Ask(new(null,0,null,false,Each:new(question,yes=>{cameraAgreed=true;return LookAtPaper(q,request,yes);})),45);
        return question;
    }
    async Task<string> LookAtPaper(string q,PaperRequest request,CancellationToken token)
    {
        windowsPrivate=true; // The words on a paper stay out of what the AI is told later.
        await TaskCheckpoint(token);
        State(2,"Camera on. Hold it still");
        string[] lines;
        try{lines=await Task.Run(()=>PaperLook.Read(TimeSpan.FromSeconds(25),token),token);}
        catch(InvalidOperationException e){return e.Message;}
        if(lines.Sum(l=>l.Count(char.IsLetterOrDigit))<3)return "I couldn’t read anything on it. Hold it closer, flat and in good light, then ask again.";
        if(request.List is not {} name)return "It says:\n"+PaperText.Say(lines);
        var entries=PaperText.Entries(lines);
        if(entries.Length==0)return "I can read it, but I found nothing for a list. It says:\n"+PaperText.Say(lines);
        string title=ListBook.Title(name),question=$"I read {entries.Length}:\n{string.Join("\n",entries.Select(e=>"• "+e))}\nAdd {(entries.Length==1?"it":"them")} to {title}?";
        return await Everyday(q,question,question,"Add",run=>AddFromPaper(name,entries,run),token);
    }
    static async Task<string> AddFromPaper(string name,string[] entries,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try{
            // One at a time, so that each keeps its own words. What was on the list already stays there once.
            int added=await Task.Run(()=>entries.Count(e=>lists.Do(new(ListAsk.Do.Add,name,e)).StartsWith("I added",StringComparison.Ordinal)));
            string title=ListBook.Title(name);
            return added==0?$"They were all on {title} already, or there was no room.":added==entries.Length?$"I added {added} to {title}. Say “what’s on my {name} list” to hear it.":
                $"I added {added} of {entries.Length} to {title}. The others were on it already or didn’t fit.";
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or CryptographicException or InvalidDataException or System.Text.Json.JsonException){return "I couldn’t write your list, so not everything was added.";}
    }
}
