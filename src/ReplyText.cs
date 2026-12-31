using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Breaks a reply into lines and plates. A streamed reply that grows keeps its
// earlier lines, because lines are filled from the start.
internal static class ReplyText{
    internal sealed record Row(string Text,double Width);
    internal static string Clean(string text){
        text=Regex.Replace(text.Replace("\r",""),@"(?<![\p{L}\p{N}])[*_`]{1,3}(?=\S)|(?<=\S)[*_`]{1,3}(?![\p{L}\p{N}])|(?m)^#{1,4} ","");
        text=Regex.Replace(text,@"[\p{Cc}\p{Zl}\p{Zp}-[\n]]"," ");
        text=Regex.Replace(text,@"[\u202A-\u202E\u2066-\u2069]","");
        return Regex.Replace(Regex.Replace(text,@"[ \t]+"," "),@" ?\n\s*","\n").Trim();
    }
    // Scripts whose letters join or run right to left are faded in as a whole.
    internal static bool Whole(string text)=>text.Any(c=>c is >='\u0590' and <='\u08FF' or >='\uFB1D' and <='\uFDFF' or >='\uFE70' and <='\uFEFF');
    internal static int Letters(string text)=>new StringInfo(text).LengthInTextElements;

    // lines is set while a streamed reply grows: rows that are already written stay on their page.
    internal static Row[][] Pages(string text,double widest,Func<string,double> measure,int lines=0){
        var rows=new List<Row>();
        foreach(string paragraph in text.Split('\n')){
            string line="";
            foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries)){
                string next=line.Length==0?word:line+" "+word;
                if(measure(next)<=widest){line=next;continue;}
                if(line.Length>0)rows.Add(new(line,measure(line)));
                line=word;
                // A long address, or a script without spaces.
                while(measure(line)>widest){
                    var units=StringInfo.ParseCombiningCharacters(line);
                    int low=1,high=units.Length-1;
                    if(high<1)break;
                    while(low<high){int mid=(low+high+1)/2;if(measure(line[..units[mid]])<=widest)low=mid;else high=mid-1;}
                    string part=line[..units[low]];
                    rows.Add(new(part,measure(part)));line=line[units[low]..];
                }
            }
            if(line.Length>0)rows.Add(new(line,measure(line)));
        }
        bool growing=lines>0;
        // One more line is better than waiting for a page with a few words on it.
        if(!growing)lines=rows.Count==ReplyStyle.Lines+1?rows.Count:ReplyStyle.Lines;
        var pages=rows.Chunk(lines).Take(ReplyStyle.Pages).ToArray();
        if(!growing && pages.Length>1 && pages[^1].Length==1 && rows.Count<=lines*ReplyStyle.Pages)
            (pages[^2],pages[^1])=(pages[^2][..^1],[pages[^2][^1],..pages[^1]]);
        if(rows.Count>lines*ReplyStyle.Pages){
            var last=pages[^1][^1];string cut=last.Text;
            while(cut.Length>1 && measure(cut+"…")>widest)cut=cut[..^1];
            pages[^1][^1]=new(cut.TrimEnd()+"…",measure(cut.TrimEnd()+"…"));
        }
        return pages;
    }
    // A very long reply is written at reading pace.
    internal static double Speed(int letters,ReplyLook look)=>look.Letters*(1-(1-ReplyStyle.LongPace/42)*
        Math.Clamp((letters-ReplyStyle.ShortReply)/(double)(ReplyStyle.LongReply-ReplyStyle.ShortReply),0,1));
    // How long the text stays after the last letter.
    internal static double Hold(int letters,double writing)=>
        Math.Clamp(1200+letters*1000/ReplyStyle.ReadLetters-writing*.5,ReplyStyle.HoldLeast,ReplyStyle.HoldMost);
}
