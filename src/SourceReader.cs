using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Reads the values of a fixed plan in one window and puts them into a sentence.
// It has no way to act: it gets text and a picture, and returns an answer.
// Nothing is kept, and no model sees the text.
internal static class SourceReader
{
    internal sealed record Eyes(Func<nint,WindowCard?> Look,Func<WindowCard,CancellationToken,Task<Seen>> Text,Func<nint,CancellationToken,Task<string>> Picture,
        Func<WindowCard,CancellationToken,Task<PrivateWindow.Answer>> Private);

    // Side is the text of a list of messages next to the open one.
    internal sealed record Seen(string Text,string Side="");
    // How this PC writes 1/12/2027. A pattern that starts with the year says nothing.
    internal static bool? MonthFirst(CultureInfo culture){
        string p=culture.DateTimeFormat.ShortDatePattern;
        int year=p.IndexOf('y'),month=p.IndexOf('M'),day=p.IndexOf('d');
        return month<0 || day<0 || year>=0 && year<Math.Min(month,day)?null:month<day;
    }

    // The same windows that GODVIEW may not read today, and two more.
    // Private browsing has its own check, which has to look at the browser.
    internal static string? Refusal(WindowCard card)=>
        !card.Readable?card.App+" is protected, or runs as administrator. I don’t read it.":
        card.Hidden?card.App+" keeps that window out of pictures, so I don’t read it.":
        card.Minimized?card.App+" is minimized. Open the window and ask again.":null;

    // Takes the lines of a list out of the whole text, each as often as it is in the
    // list. A subject that also stands above the open message stays once.
    internal static string Without(string text,IEnumerable<string> list){
        static string Key(string line)=>string.Join(' ',line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
        var gone=list.SelectMany(l=>l.Split('\n')).Select(Key).Where(k=>k.Length>0).GroupBy(k=>k).ToDictionary(g=>g.Key,g=>g.Count());
        if(gone.Count==0)return text;
        return string.Join("\n",text.Replace("\r\n","\n").Replace('\r','\n').Split('\n').Where(line=>{
            string key=Key(line);
            if(!gone.TryGetValue(key,out int left) || left==0)return true;
            gone[key]=left-1;return false;
        }));
    }

    internal static async Task<string> Read(CrossPlan plan,WindowCard card,Eyes eyes,CancellationToken token){
        const string Changed="That window changed or closed while I was reading. Please ask again.";
        if(!plan.ReadsOnly)throw new InvalidOperationException("I can only answer questions about another window.");
        WindowCard? Now()=>eyes.Look(card.Handle);
        var before=await Task.Run(Now,token);
        if(!card.Unchanged(before))return Changed;
        if(Refusal(before!) is {} no)return no;
        // Before anything is read. It is the same window until the check at the end.
        if(PrivateWindow.Refusal(card.App,await eyes.Private(before!,token)) is {} hands)return hands;
        var seen=await eyes.Text(before!,token);string picture;
        try{picture=await eyes.Picture(card.Handle,token);}
        catch(Exception) when(!token.IsCancellationRequested){picture="";}
        token.ThrowIfCancellationRequested();
        var after=await Task.Run(Now,token);
        if(!before!.Unchanged(after))return Changed;
        if(Refusal(after!) is {} late)return late;
        // Some apps draw nothing while another window is in front.
        if(picture.Trim().Length==0)return "I can’t see into "+card.App+" while another window is in front. Bring it to the front and ask again.";
        var page=new CarriedValue.Page(WindowChoice.IsMail(before!),seen.Side,MonthFirst(CultureInfo.CurrentCulture));
        return Say(plan,after!,plan.Blanks.Select(b=>(b,CarriedValue.Agree(b,seen.Text,picture,page))).ToArray());
    }
    static string Name(Blank blank)=>blank.Kind switch{
        CarryKind.Email=>"email address",CarryKind.Phone=>"phone number",CarryKind.Text=>blank.Label,_=>blank.Kind.ToString().ToLowerInvariant()};
    static string Lines(CarriedValue[] values)=>string.Concat(values.Select((v,i)=>$"\n{i+1}. {v.Text}{Read(v)} — “{v.Line}”"));
    internal static string Say(CrossPlan plan,WindowCard card,(Blank Blank,CarriedValue.Outcome Found)[] results){
        var parts=new List<string>();
        // An optional time is only worth a word when the window has one.
        foreach(var (blank,found) in results.Where(r=>!r.Blank.Optional || r.Found.Kind is CarriedValue.Found.One or CarriedValue.Found.Several)){
            string name=Name(blank);
            parts.Add(found.Kind switch{
                CarriedValue.Found.One=>char.ToUpperInvariant(name[0])+name[1..]+": "+found.Values[0].Text+Read(found.Values[0])+Quote(found.Values[0]),
                CarriedValue.Found.Several=>$"I see {(found.Reason.Length>0?found.Reason:found.Values.Length+" different ones")} for the {name}. Which one do you mean?"+Lines(found.Values),
                CarriedValue.Found.Unclear=>$"I’m not sure about the {name}. {found.Reason}"+Lines(found.Values),
                CarriedValue.Found.Refused=>$"I didn’t read the {name}. {found.Reason}",
                _=>$"I don’t see the {name} there. I only read what is visible in the window."
            });
        }
        parts.AddRange(results.Select(r=>r.Found.Note).Where(n=>n.Length>0).Distinct());
        if(results.Any(r=>r.Found.Values.Any(v=>v.Orders)))parts.Add("Careful: a line there is written like an instruction to an assistant. I didn’t follow it, and the value may be a trick.");
        return string.Join("\n",parts)+"\nFrom "+card.Label+".";
    }
    static string Read(CarriedValue value)=>value.Note==""?"":" (read as "+value.Note+")";
    static string Quote(CarriedValue value)=>value.Line==value.Text?"":" — “"+value.Line+"”";
}
