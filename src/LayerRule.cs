using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Some pages lay an empty see-through box over their links. The browser reports it
// exactly like the dimmed background of a pop-up, so its answer alone proves nothing.
// Every fact here has to hold, and anything unknown must be passed in as a failure.
internal static class LayerRule{
    internal const int Rows=5,SpotCount=Rows*Rows+8;
    internal readonly record struct Facts(bool OrdinaryLink,bool DialogOpen,bool WordsShown,bool SameAddress,
        bool PlainLayer,double PageShare,bool Followed,int SpotsOnLayer);
    internal static bool NeedsSpots(double pageShare)=>!(pageShare<=.5);
    internal static bool Allow(Facts f)=>f.OrdinaryLink && !f.DialogOpen && f.WordsShown &&
        (f.SameAddress || f.PlainLayer && !f.Followed && (!NeedsSpots(f.PageShare) || f.SpotsOnLayer==SpotCount));

    // An empty box without a name is usually left out of what the browser describes. It then answers
    // with whatever contains the box, most often the page itself, so the box can't be looked at. What
    // happens at other places on the page tells the two cases apart.
    /// <param name="Blocked">Other buttons and links that also answer with that container.</param>
    /// <param name="Above">Places and items where something else answered.</param>
    /// <param name="OpenInside">Something in the covered part can be reached, so it lies above the layer.</param>
    /// <param name="Peers">The nearest links of the same list, before and after this one, can all be reached.</param>
    /// <param name="All">Every visible item was asked, not only a sample.</param>
    internal readonly record struct Around(int Blocked,int Above,double BlockedShare,bool OpenInside,bool Peers,bool All);
    // Over the whole page: every visible item was asked, and none stands out above the layer.
    internal static bool WholePage(Around a)=>a.All && a.Above==0;
    // Over one link or card. A page-wide layer also covers the next link of the same list. Buttons of a
    // cookie bar or a fixed header can be reached too, so they prove nothing.
    internal static bool OneCard(Around a)=>a.Peers && a.Blocked<=4 && a.BlockedShare<=.25 && !a.OpenInside;
    // The most items asked one by one. A busier page keeps its refusal.
    internal const int MostItems=40;
    // The next link of a list stands under or beside this one, at the same place in the page's structure.
    internal static bool SamePlace(Rectangle link,Rectangle other,int pageHeight){
        bool under=Math.Abs(link.Left-other.Left)<=4 && Math.Max(link.Height,other.Height)*10<=Math.Min(link.Height,other.Height)*16 &&
            Math.Max(other.Top-link.Bottom,link.Top-other.Bottom)*10<=pageHeight*4;
        bool beside=Math.Abs(link.Top-other.Top)<=4 && Math.Abs(link.Height-other.Height)<=4;
        return under || beside;
    }
    // The first and last ones are where pop-ups are added. The nearest ones show how far the layer goes.
    internal static int[] Sample(IReadOnlyList<Rectangle> items,Point p){
        long Far(int i){long x=items[i].Left+items[i].Width/2-p.X,y=items[i].Top+items[i].Height/2-p.Y;return x*x+y*y;}
        var all=Enumerable.Range(0,items.Count).ToArray();
        return all.TakeLast(6).Concat(all.Take(2)).Concat(all.OrderBy(Far).Take(6)).Concat(all.Where(i=>i%Math.Max(1,items.Count/4)==0).Take(4)).Distinct().ToArray();
    }

    // A link that opens another page and does nothing else.
    internal static bool OrdinaryAddress(string url,string page){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var to) || !Uri.TryCreate(page,UriKind.Absolute,out var from) ||
           to.Scheme is not ("http" or "https") || to.UserInfo!="" ||
           to.GetComponents(UriComponents.HttpRequestUrl,UriFormat.UriEscaped)==from.GetComponents(UriComponents.HttpRequestUrl,UriFormat.UriEscaped))return false;
        return !Regex.IsMatch(Uri.UnescapeDataString(to.PathAndQuery),
            @"(?i)(?:^|[/?&=_.-])(?:logout|signout|unsubscribe|delete|remove|checkout|purchase|buy|pay|approve|confirm|download|authorize|install)(?:$|[/&=_.?-])");
    }
    // The link's own words, read from the screen. A cover without words leaves none.
    internal static bool WordsShown(string name,string seen){
        static string[] Split(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]+").Select(m=>m.Value).ToArray();
        var wanted=Split(name.Length>120?name[..120]:name);
        if(name.Length>120 && wanted.Length>1)wanted=wanted[..^1]; // The last one may be cut.
        if(wanted.Any(w=>w.Length>2))wanted=wanted.Where(w=>w.Length>2).ToArray();
        if(wanted.Length==0)return false;
        var left=Split(seen).ToList();
        int found=0;
        foreach(string word in wanted){
            int i=left.FindIndex(s=>s==word);
            if(i<0 && word.Length>4)i=left.FindIndex(s=>OneApart(word,s));
            if(i<0)continue;
            left.RemoveAt(i);found++;
        }
        // Video links often add the channel, length and date, which stand somewhere else. What is
        // shown must then be almost only words of this link.
        int shown=Split(seen).Count(w=>w.Length>2);
        return found*4>=wanted.Length*3 || found>=3 && found*5>=wanted.Length*2 && found*10>=shown*9;
    }
    // One misread, missing or extra letter.
    static bool OneApart(string a,string b){
        if(Math.Abs(a.Length-b.Length)>1)return false;
        int i=0;
        while(i<a.Length && i<b.Length && a[i]==b[i])i++;
        return a.Length==b.Length?a[(i+1)..]==b[(i+1)..]:a.Length>b.Length?a[(i+1)..]==b[i..]:a[i..]==b[(i+1)..];
    }
    // Spread over the visible page, so a box with no dialog role is met by at least one.
    internal static IEnumerable<Point> Spots(Rectangle page){
        for(int row=0;row<Rows;row++)for(int column=0;column<Rows;column++)
            yield return new(page.Left+(2*column+1)*page.Width/(2*Rows),page.Top+(2*row+1)*page.Height/(2*Rows));
        // A low bar can lie along an edge, outside those rows.
        int x=Math.Min(24,page.Width/4),y=Math.Min(24,page.Height/4);
        foreach(int part in new[]{1,3}){
            yield return new(page.Left+page.Width*part/4,page.Top+y);yield return new(page.Left+page.Width*part/4,page.Bottom-1-y);
            yield return new(page.Left+x,page.Top+page.Height*part/4);yield return new(page.Right-1-x,page.Top+page.Height*part/4);
        }
    }
}
