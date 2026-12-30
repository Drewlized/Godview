using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Rules for a place that can only be seen in the picture. Nothing here reads a window or sends input.
internal static class PictureSpot
{
    internal const int Across=32,Down=16,Size=Across*Down*3;
    // Average red, green and blue of a grid around the spot, because a red and a brown icon can be equally bright. Small enough to notice another icon,
    // coarse enough to ignore the noise of a compressed picture.
    internal static bool Same(byte[] before,byte[] now){
        if(before.Length!=Size || now.Length!=before.Length)return false;
        int sum=0,most=0;
        for(int i=0;i<before.Length;i++){int d=Math.Abs(before[i]-now[i]);sum+=d;most=Math.Max(most,d);}
        return most<=24 && sum<=3*before.Length;
    }
    internal static bool Empty(byte[] patch){
        for(int colour=0;colour<3 && colour<patch.Length;colour++){
            var one=patch.Where((_,i)=>i%3==colour);
            if(one.Max()-one.Min()>=10)return false;
        }
        return true;
    }

    // The words drawn at the spot, as one label. Words further along the same line join only when they touch.
    internal static string Label(IReadOnlyList<(string Text,RectangleF Box)> words,PointF spot)=>Joined(Group(words,spot));
    static string Joined(IEnumerable<(string Text,RectangleF Box)> group)=>string.Join(" ",group.Select(w=>w.Text.Trim()));
    static (string Text,RectangleF Box)[] Group(IReadOnlyList<(string Text,RectangleF Box)> words,PointF spot){
        int at=-1;
        for(int i=0;i<words.Count && at<0;i++)
            if(RectangleF.Inflate(words[i].Box,8,6).Contains(spot))at=i;
        if(at<0)return [];
        var line=words.Where(w=>w.Box.Top<words[at].Box.Bottom && w.Box.Bottom>words[at].Box.Top).OrderBy(w=>w.Box.Left).ToList();
        int first=line.IndexOf(words[at]),last=first;
        float gap=words[at].Box.Height*.9f;
        while(first>0 && line[first].Box.Left-line[first-1].Box.Right<=gap)first--;
        while(last<line.Count-1 && line[last+1].Box.Left-line[last].Box.Right<=gap)last++;
        return line.Skip(first).Take(last-first+1).ToArray();
    }
    // An icon without words can still sit beside its name, such as a bin next to "Delete".
    internal static string Nearby(IReadOnlyList<(string Text,RectangleF Box)> words,PointF spot)=>
        string.Join(" ",words.Where(w=>RectangleF.Inflate(w.Box,70,34).Contains(spot)).Select(w=>w.Text.Trim()));

    // Every run of up to five words on each line near the spot, and all of them together. "Merge" is
    // risky, and stays so when the text read is "Files Merge".
    internal static IReadOnlyList<string> Phrases(IReadOnlyList<(string Text,RectangleF Box)> words,PointF spot){
        var near=words.Where(w=>w.Text.Trim().Length>0 && RectangleF.Inflate(w.Box,70,34).Contains(spot)).ToList();
        // The rest of a line can finish what a near word starts, such as "Bid" and "now".
        var lines=words.Where(w=>w.Text.Trim().Length>0 && near.Any(n=>w.Box.Top<n.Box.Bottom && w.Box.Bottom>n.Box.Top)).OrderBy(w=>w.Box.Left).ToList();
        var found=new HashSet<string>{Label(words,spot),Nearby(words,spot)};
        foreach(var first in lines){
            var row=lines.Where(w=>w.Box.Left>=first.Box.Left && w.Box.Top<first.Box.Bottom && w.Box.Bottom>first.Box.Top).Take(5).ToArray();
            // A wide gap means another button, so "Delete" further along doesn't speak for this one.
            int run=1;
            while(run<row.Length && row[run].Box.Left-row[run-1].Box.Right<=row[run].Box.Height*3)run++;
            var line=row[..run];
            for(int n=1;n<=line.Length;n++)
                if(line.Take(n).Any(near.Contains))found.Add(string.Join(" ",line.Take(n).Select(w=>w.Text.Trim())));
        }
        found.Remove("");
        return found.ToArray();
    }
    // Whole names that only show something else or start and pause playback. Anything not listed is asked.
    static readonly Regex Showing=new(@"^(?:play|pause|resume|next|previous|next (?:track|song|page)|previous (?:track|song|page)|shuffle|repeat|"+
        "home|library|store|search|browse|explore|discover|settings|options|preferences|help|about|back|menu|main menu|more|more options|show more|show less|details|overview|news|community|"+
        "collections?|downloads|friends|inventory|achievements|screenshots|all games|games|music|videos|photos|albums|artists|songs|playlists|podcasts|history|favorites|favourites|recent|"+
        "recently played|queue|lyrics|full ?screen|captions|subtitles|chapters|filters|calendar|map|(?:grid|list) view)$",RegexOptions.CultureInvariant);
    static string Letters(string text)=>Regex.Replace(text.Trim(),@"\s+"," ").ToLowerInvariant();
    internal static bool Named(string label,string request)=>Letters(label)==Letters(request) && Showing.IsMatch(Letters(label));
    /// <summary>May this be clicked without a question? The words must be the whole request, harmless, and stand alone once.</summary>
    /// <param name="label">The name read closely at the spot.</param>
    /// <param name="request">What the person asked to click, as one name.</param>
    /// <param name="all">A second, separate reading of the whole window.</param>
    internal static bool Plain(string label,string request,IReadOnlyList<(string Text,RectangleF Box)> all,PointF spot){
        string name=Letters(label);
        if(!Named(label,request) || Letters(Label(all,spot))!=name)return false;
        // The same name at a second place could be the one that was meant.
        var places=all.Select(w=>Group(all,new(w.Box.Left+w.Box.Width/2,w.Box.Top+w.Box.Height/2)))
            .Where(g=>Letters(Joined(g))==name).Select(g=>(g[0].Box.Left,g[0].Box.Top)).Distinct();
        return places.Count()==1;
    }

    // Windows turns this back into a pixel by rounding down.
    internal static int Absolute(int pixel,int origin,int size)=>(int)(((long)(pixel-origin)*65536+size-1)/size);
}
