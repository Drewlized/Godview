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
    internal const int Rows=5,SpotCount=Rows*Rows;
    internal readonly record struct Facts(bool OrdinaryLink,bool DialogOpen,bool WordsShown,bool SameAddress,
        bool PlainLayer,double PageShare,bool Followed,int SpotsOnLayer,bool Gap=false);
    internal static bool NeedsSpots(double pageShare)=>!(pageShare<=.5);
    internal static bool Allow(Facts f)=>f.OrdinaryLink && !f.DialogOpen && f.WordsShown &&
        (f.SameAddress || f.Gap || f.PlainLayer && !f.Followed && (!NeedsSpots(f.PageShare) || f.SpotsOnLayer==SpotCount));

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
        return found*4>=wanted.Length*3;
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
    }
}
