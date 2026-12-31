using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Words of one line of a menu that stand close together, such as "Scale Image...". The key behind an entry is a part of its own.</summary>
internal readonly record struct DrawnLabel(string Text,RectangleF Box)
{
    /// <summary>The picture reader takes the small ring of "Rotate 90°" for a zero or an o.</summary>
    internal static string Degrees(string text)=>System.Text.RegularExpressions.Regex.Replace(text,@"(?i)(?<=\b(?:rotate|rotation|turn)\b.*)\b(45|90|180|270)[0oº](?![\p{L}\p{N}])","$1°");
    internal static DrawnLabel[] Join(IEnumerable<DrawnLabel> words)
    {
        var rows=new List<List<DrawnLabel>>();
        foreach(var w in words.Where(w=>w.Text.Trim()!="" && w.Box.Height>0).OrderBy(w=>w.Box.Top+w.Box.Height/2)){
            float mid=w.Box.Top+w.Box.Height/2;
            // Letters without a stem make a lower box, so the middle decides.
            var row=rows.LastOrDefault();
            if(row!=null && Math.Abs(row.Average(o=>o.Box.Top+o.Box.Height/2)-mid)<Math.Max(row.Max(o=>o.Box.Height),w.Box.Height)*.5f)row.Add(w);
            else rows.Add([w]);
        }
        var all=new List<DrawnLabel>();
        foreach(var row in rows){
            float height=row.Max(w=>w.Box.Height);DrawnLabel? now=null;
            foreach(var w in row.OrderBy(w=>w.Box.Left)){
                if(now is {} have && w.Box.Left-have.Box.Right<height*.75f)now=new(have.Text+" "+w.Text.Trim(),RectangleF.Union(have.Box,w.Box));
                else{if(now is {} done)all.Add(done);now=new(w.Text.Trim(),w.Box);}
            }
            if(now is {} rest)all.Add(rest);
        }
        return all.ToArray();
    }
    /// <summary>The name in the menu bar. Only a row that has some of the usual menus is one, so a word elsewhere is never taken for a menu.</summary>
    internal static DrawnLabel? InBar(string said,DrawnLabel[] words)
    {
        foreach(var first in words.OrderBy(w=>w.Box.Top)){
            float mid=first.Box.Top+first.Box.Height/2;
            var row=words.Where(w=>Math.Abs(w.Box.Top+w.Box.Height/2-mid)<Math.Max(w.Box.Height,first.Box.Height)*.6f).ToArray();
            if(row.Select(w=>MenuRequest.Label(w.Text)).Distinct().Count(w=>Regex.IsMatch(w,"^(?:file|edit|view|tools|windows?|help?|select|image|insert|format|options)$"))<3)continue;
            // Two words can be one menu. The last letter can be lost, as in "Hel".
            var hits=row.Concat(Join(row)).Where(w=>MenuRequest.Fits(said,w.Text)>=2 || said.Length>3 && w.Text.Length==said.Length-1 && said.StartsWith(w.Text,StringComparison.OrdinalIgnoreCase)).ToArray();
            return hits.Length>0 && hits.All(h=>h.Box.IntersectsWith(hits[0].Box))?hits[0]:null;
        }
        return null;
    }
}
