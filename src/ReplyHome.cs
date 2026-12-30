using System;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Remembers which display answers go to. Home stays until it is changed. Once is
// only for the request in progress.
internal sealed class ReplyHome{
    internal readonly record struct Screen(int Number,string Device,Rectangle Bounds);
    internal string? Home{get;private set;}
    internal string? Once{get;private set;}
    (string Task,long Until)? asked;
    internal void NewTurn()=>Once=null;
    // Stop, standby or "no": the open question and its request are gone.
    internal void Forget(){asked=null;Once=null;}
    // Returns a reply, or null when the request goes on, perhaps with other words.
    // select names a display's device, or throws when the words fit no single one.
    internal string? Turn(ref string q,Func<Screen[]> screens,Func<string,string?> select,Func<string,bool> aboutDisplay,long now,Func<string?>? pointed=null){
        string? Pick(string words){try{return select(words);}catch(InvalidOperationException){return null;}}
        var pending=asked;asked=null;
        var wish=ReplyDisplay.Read(q);
        if(pending is {} open && now<open.Until && ReplyDisplay.Answer(q) is {} named)wish=new(named,open.Task);
        if(wish==null){
            // A question about one display is answered there.
            if(aboutDisplay(q))Once=Pick(q);
            return null;
        }
        if(wish.Back){Home=null;return "I’ll answer where you’re working again.";}
        var all=screens();
        if(all.Length==0)return null;
        // "What is this over there": the pointer shows where.
        if(wish.Unclear && wish.Rest.Length>0 && ReplyDisplay.OnlyLooks(wish.Rest) && all.Length>1 && pointed?.Invoke() is {} under && all.Any(s=>s.Device==under)){
            Once=under;
            // "What is this" is about the thing under the pointer. "What's there" is about the display.
            if(!System.Text.RegularExpressions.Regex.IsMatch(q,@"\bwhat(?:['’]?s| is) (?:this|that)\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase))q=ReplyDisplay.Question(wish.Rest,all.First(s=>s.Device==under).Number);
            return null;
        }
        string? device=wish.Unclear?all.Length==1?all[0].Device:null:Pick(wish.Display);
        var screen=all.FirstOrDefault(s=>s.Device==device);
        if(screen.Device==null){
            // Only a question waits for the answer. Anything that does something is
            // never kept: it goes on now, in full, and meets the usual checks.
            if(wish.Rest.Length>0 && !ReplyDisplay.OnlyLooks(wish.Rest))return null;
            if(all.Length==1)return "I only see one screen.";
            asked=(wish.Rest,now+45000);
            return ReplyDisplay.Ask(all.Select(s=>(s.Number,s.Bounds)).ToArray());
        }
        // On its own it lasts. With a question it counts for that answer.
        Once=device;
        if(wish.Rest.Length>0){q=ReplyDisplay.Question(wish.Rest,screen.Number);return null;}
        if(all.Length==1)return "I’m right here.";
        Home=device;
        return "I’ll answer on display "+screen.Number+" from now on. Say “come back” to change that.";
    }
}
