using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Open YouTube." and then somebody across the table: "Did you feed the dog yet?" In a quiet room the second voice follows
// after a pause and is much softer. It compares loudness inside one sentence only, and doesn't know or keep anyone's voice.
// It only finds the part that may be the person's own. The words decide whether the rest is left out.
internal static class Beside{
    const int Block=512; // 32 ms at 16 kHz.
    /// <summary>Where the clearly louder part begins and ends, in samples, or null when all of it is about as loud.</summary>
    internal static (int From,int To,bool Far)? Louder(float[] sound){
        int n=sound.Length/Block;if(n<30)return null;
        var level=new double[n];
        for(int i=0;i<n;i++){double s=0;for(int j=i*Block;j<(i+1)*Block;j++)s+=sound[j]*sound[j];level[i]=Math.Sqrt(s/Block);}
        // The third loudest: a click or a cough alone is no voice.
        double top=level.OrderDescending().ElementAt(2),still=Math.Max(.0015,top*.04);
        // Parts between pauses of a third of a second.
        var parts=new List<(int From,int To,double Loud)>();int begin=-1,last=-1;
        void End(){
            if(begin<0)return;
            var part=level[begin..(last+1)].OrderDescending().ToArray();
            if(part.Length>=6)parts.Add((begin,last,part[part.Length/4])); // The louder words, not one loud moment.
            begin=-1;
        }
        for(int i=0;i<n;i++){
            if(level[i]<still){if(begin>=0 && i-last>=11)End();continue;}
            if(begin<0)begin=i;last=i;
        }
        End();
        // A person's own next sentence is often a little softer. A third as loud is somebody farther away.
        if(parts.Count<2)return null;double most=parts.Max(p=>p.Loud);
        int first=parts.FindIndex(p=>p.Loud>=most*.58),final=parts.FindLastIndex(p=>p.Loud>=most*.58);
        if(first<0 || first==0 && final==parts.Count-1)return null;
        bool far=parts.Where((_,i)=>i<first || i>final).All(p=>p.Loud<most*.33);
        return (Math.Max(0,parts[first].From-6)*Block,Math.Min(n,parts[final].To+8)*Block,far);
    }
    /// <summary>The live words of the louder part, or null when the rest may belong to the request.</summary>
    internal static string? Own(string live,string all,string own,bool far){
        string[] Split(string text)=>Regex.Replace(text.ToLowerInvariant().Replace("'","").Replace("\u2019",""),@"[^\p{L}\p{N}]+"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries);
        string[] whole=Split(all),mine=Split(own),quick=live.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(mine.Length<2 || mine.Length>=whole.Length || StillOpen.Wait(own)>0 || SpokenRepair.Dangling(own))return null;
        int at=Enumerable.Range(0,whole.Length-mine.Length+1).Where(i=>whole.AsSpan(i,mine.Length).SequenceEqual(mine)).DefaultIfEmpty(-1).First();
        if(at<0)return null;
        string before=string.Join(' ',whole[..at]),after=string.Join(' ',whole[(at+mine.Length)..]);
        // More of the same request, a correction or a no, however softly it is said.
        const string goes=@"^(?:and|or|but|then|also|no|nope|not|dont|do not|never|wait|hold|stop|cancel|actually|sorry|scratch|scrap|forget|i mean|instead|please|to|for|from|with|without|in|on|at|by|of|as|until|after|before|about|called|named|make|that says|which|who|because|if|when|tomorrow|today|tonight|every|next|percent|\d+|(?:the|this|that) (?:one|other|old|new|first|second|last)\b.*)\b";
        // Any way to take it back, also when only the quick reader has it. A soft "stop" is easily misread.
        const string back=@"\b(?:no|nah|nope|not|dont|do not|never|nevermind|wait|stop|stopped|stob|cancel|halt|hang on|hold on|quit|abort|undo|oops|whoops|wrong|leave (?:it|that|this)|enough|quiet|hush|pause|go back|i mean|i meant|meant|rather|instead)\b";
        if(Regex.IsMatch(before+" "+after,back) || Regex.IsMatch(string.Join(' ',Split(live)),back) && !Regex.IsMatch(string.Join(' ',mine),back))return null;
        // One or two soft words are more often the person's own than a sentence of somebody else.
        if(whole.Length-mine.Length<3)return null;
        // What is written or sent can go on with any words. And what deletes, closes or sends keeps every word for the usual checks.
        if(Regex.IsMatch(string.Join(' ',mine),@"\b(?:type|write|dictate|insert|say|note|text|message|tell|reply|answer|post|comment|email|send|delete|remove|erase|close|quit|buy|order|pay)\b"))return null;
        if(Regex.IsMatch(after,goes))return null;
        // A softer request can be the person's own next one: "Mute the sound. Open my email."
        if(!far && (SpokenRepair.Asks(before) || SpokenRepair.Asks(after)))return null;
        // In front, only a sentence of its own. "Godview" or "can you" belong to the request.
        if(before.Length>0 && (at<3 || !Regex.IsMatch(all,@"[.!?]\s+"+Regex.Escape(own.Split(' ')[0])+@"\b",RegexOptions.IgnoreCase) || Regex.IsMatch(before,@"^(?:(?:hey|ok|okay) )?(?:godview|orbit)\b|\b(?:to|the|a|and|for|you)$")))return null;
        int skip=Math.Min(at,quick.Length-1),drop=Math.Min(whole.Length-at-mine.Length,quick.Length-1-skip);
        return string.Join(' ',quick[skip..(quick.Length-drop)]);
    }
}
