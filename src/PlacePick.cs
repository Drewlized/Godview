using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>For a place in words that no heading has. The local model gets the headings and answers with a number. It only decides where to scroll.</summary>
internal static class PlacePick
{
    internal const int Most=60,LimitMs=4000;
    internal const string Instructions=
        "You get the headings of the page in front, from top to bottom, and the place somebody wants to read. People use their own words and rarely know the heading.\n"+
        "Answer with the number of the one heading under which a reader would find it.\n"+
        "Answer 0 when no heading fits, when it is about something else, or when you would have to guess.";
    internal const string CheckInstructions=
        "Somebody asked to be shown a part of a page, and a program picked a heading. Answer yes when a reader would look for it under exactly this heading, even if the words are different. Answer no when the heading only comes near or is about something else.";
    internal static string List(IReadOnlyList<PlaceSpot> heads)
    {
        var text=new StringBuilder(Instructions).Append("\n\nHeadings:\n0. none of these");
        for(int i=0;i<heads.Count;i++)text.Append('\n').Append(i+1).Append(". ").Append(Short(heads[i].Text));
        return text.ToString();
    }
    static string Short(string text)=>SkillPick.Tidy(text) is {Length:>90} t?t[..90]:SkillPick.Tidy(text);
    /// <summary>The number in the list of spots, or -1.</summary>
    internal static async Task<int> Pick(string request,IReadOnlyList<PlaceSpot> spots,Func<string,string,string,CancellationToken,Task<string>> ask,CancellationToken token,int limitMs=LimitMs)
    {
        var at=Enumerable.Range(0,spots.Count).Where(i=>spots[i].Kind=="heading").DistinctBy(i=>spots[i].Text).Take(Most).ToArray();
        if(at.Length==0)return -1;
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);end.CancelAfter(limitMs);
        try{
            var heads=at.Select(i=>spots[i]).ToArray();
            string wish="Wanted: "+SkillPick.Tidy(request);
            if(SkillPick.Read(await ask(List(heads),wish,SkillPick.Grammar(heads.Length),end.Token).WaitAsync(end.Token),heads.Length) is not (int n and >0))return -1;
            string sure=await ask(CheckInstructions,wish+"\nHeading: "+Short(heads[n-1].Text),SkillPick.CheckGrammar,end.Token).WaitAsync(end.Token);
            return sure.Trim()=="yes"?at[n-1]:-1;
        }
        catch(OperationCanceledException)when(!token.IsCancellationRequested){return -1;}
        catch(LateRequestException){throw;}
        catch(Exception)when(!token.IsCancellationRequested){return -1;}
    }
}
