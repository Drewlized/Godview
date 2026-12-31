using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Compares the numbers in a window exactly. Small models are often wrong about which of
// three prices is the lowest, so they get the result and only have to say it.
internal static class ScreenFacts
{
    const RegexOptions I=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Asks=new(@"\b(?:which|compare|difference|cheap\w*|most|least|best|better|worst|worse|more|less|fewer|fewest|first|last|before|after|\p{L}{3,}(?:er|est))\b",I);
    static readonly Regex Price=new(@"\b(?:cheap\w*|price|prices|costs?|expensive|afford\w*)\b",I);
    internal readonly record struct Value(string Kind,double Amount);
    const string Months="jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec";
    static double Number(string s)=>double.Parse(s.Replace(",",""),CultureInfo.InvariantCulture);
    const string N=@"(?<n>\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?)";
    internal static Value? Read(string text){
        text=text.Trim();
        if(text.Length is 0 or >60)return null;
        Match m;
        if((m=Regex.Match(text,@"(?<c>[$€£¥])\s?"+N+@"|"+N+@"\s?(?<c>€|£|kr|zł|USD|EUR|GBP)\b",I)).Success)
            return Regex.Matches(text,@"[$€£¥]").Count>1?null:new("money "+m.Groups["c"].Value+" "+Regex.Replace(text[(m.Index+m.Length)..].ToLowerInvariant(),@"[^\p{L}]+"," ").Trim(),Number(m.Groups["n"].Value));
        if((m=Regex.Match(text,@"^\D{0,20}?"+N+@"\s?(?<u>[KMGT]?B)\b(?!.*\d\s?[KMGT]?B\b)")).Success)
            return new("size",Number(m.Groups["n"].Value)*Math.Pow(1000,"BKMGT".IndexOf(m.Groups["u"].Value.Length==1?'B':m.Groups["u"].Value[0])));
        if((m=Regex.Match(text,@"\b(?<d>\d{1,2})(?:st|nd|rd|th)? (?<m>"+Months+@")[a-z]*\.?(?:,? (?<y>\d{4}))?|\b(?<m>"+Months+@")[a-z]*\.? (?<d>\d{1,2})(?:st|nd|rd|th)?\b(?:,? (?<y>\d{4}))?",I)).Success){
            int month=Array.IndexOf(Months.Split('|'),m.Groups["m"].Value.ToLowerInvariant())+1;
            bool year=m.Groups["y"].Success;
            return new(year?"date":"day",(year?int.Parse(m.Groups["y"].Value):0)*372+month*31+int.Parse(m.Groups["d"].Value));
        }
        if((m=Regex.Match(text,@"^(?:(?<h>\d+(?:\.\d+)?)\s?(?:h|hr|hrs|hours?)\b)?\s?(?:(?<m>\d+(?:\.\d+)?)\s?(?:m|min|mins|minutes?)\b)?",I)).Length>0)
            return new("duration",(m.Groups["h"].Success?Number(m.Groups["h"].Value)*60:0)+(m.Groups["m"].Success?Number(m.Groups["m"].Value):0));
        if((m=Regex.Match(text,@"^(?<h>[01]?\d|2[0-3]):(?<m>[0-5]\d)\s?(?<p>am|pm)?$",I)).Success){
            int h=int.Parse(m.Groups["h"].Value);string p=m.Groups["p"].Value.ToLowerInvariant();
            return new("time",(p==""?h:h%12+(p=="pm"?12:0))*60+int.Parse(m.Groups["m"].Value));
        }
        if((m=Regex.Match(text,@"^"+N+@"\s?(?<u>%|[\p{L}/²³°]{1,14})?$")).Success){
            string unit=m.Groups["u"].Value.ToLowerInvariant();double amount=Number(m.Groups["n"].Value);
            if(unit is "g" or "kg" or "mg")return new("weight",amount*(unit=="kg"?1000:unit=="mg"?.001:1));
            if(unit is "mm" or "cm" or "m" or "km")return new("length",amount*(unit=="km"?1000:unit=="cm"?.01:unit=="mm"?.001:1));
            return new("number "+unit,amount);
        }
        return null;
    }
    // Lines such as "Price: lowest $29.50 (Fern kettle), highest $34.90 (Brook kettle)."
    internal static string For(ScreenNotes notes,string question){
        if(!Asks.IsMatch(question))return "";
        var facts=new List<string>();
        var rows=notes.Rows;
        bool Side(Rectangle a,Rectangle b)=>Math.Abs(a.Left-b.Left)<=14 || Math.Abs(a.Left+a.Width/2-b.Left-b.Width/2)<=10 || Math.Abs(a.Right-b.Right)<=6;
        static bool Label(ScreenNotes.Piece p)=>p.Text.Length is >1 and <=60 && p.Text.Any(char.IsLetter) && Read(p.Text)==null && p.Kind is not "Image";
        void Add(string head,List<(string Name,string Said,double Amount)> list,string kind){
            var given=list.DistinctBy(x=>x.Name).ToArray();
            if(given.Length<2 || given.Any(x=>x.Name.Length==0))return;
            var low=given.MinBy(x=>x.Amount);var high=given.MaxBy(x=>x.Amount);
            if(low.Amount==high.Amount){facts.Add($"{head}: the same for all, {low.Said}.");return;}
            var (least,most)=kind is "date" or "day"?("earliest","latest"):kind=="time"?("earliest","latest"):kind=="duration"?("shortest","longest"):("lowest","highest");
            // Two in the first place is worth saying.
            string Names(double amount)=>string.Join(" and ",given.Where(x=>x.Amount==amount).Select(x=>x.Name));
            facts.Add($"{head}: {most} is {Names(high.Amount)} with {high.Said}, {least} is {Names(low.Amount)} with {low.Said}.");
        }
        // Down a column. The name is the first thing in each row, and the heading is above.
        var used=new HashSet<ScreenNotes.Piece>();
        for(int r=0;r<rows.Length;r++)foreach(var start in rows[r]){
            if(used.Contains(start) || Read(start.Text) is not {} first || rows[r][0]==start || !Label(rows[r][0]))continue;
            var column=new List<(string,string,double)>();var taken=new List<ScreenNotes.Piece>();
            for(int k=r;k<rows.Length;k++){
                var cell=rows[k].FirstOrDefault(p=>Side(p.Box,start.Box));
                if(cell==null || Read(cell.Text) is not {} v || v.Kind!=first.Kind || !Label(rows[k][0]) || !Side(rows[k][0].Box,rows[r][0].Box))break;
                column.Add((rows[k][0].Text,cell.Text,v.Amount));taken.Add(cell);
            }
            if(column.Count<2)continue;
            foreach(var p in taken)used.Add(p);
            var head=r>0?rows[r-1].FirstOrDefault(p=>Side(p.Box,start.Box) && Label(p)):null;
            Add(head?.Text??Plain(first.Kind),column,first.Kind);
        }
        // Along a row, as in cards and in tables that stand on their side. The name is above.
        for(int r=1;r<rows.Length;r++){
            var values=rows[r].Where(p=>!used.Contains(p)).Select(p=>(p,v:Read(p.Text))).Where(x=>x.v!=null).ToArray();
            foreach(var group in values.GroupBy(x=>x.v!.Value.Kind).Where(g=>g.Count()>1)){
                var list=new List<(string,string,double)>();
                foreach(var (p,v) in group){
                    // The highest name in the unbroken block above this value.
                    string name="";
                    for(int k=r-1;k>=0;k--){var above=rows[k].FirstOrDefault(a=>Side(a.Box,p.Box));if(above==null)continue;if(Label(above) && rows[k].Count(Label)>=group.Count())name=above.Text;}
                    list.Add((name,p.Text,v!.Value.Amount));
                }
                Add(Label(rows[r][0]) && Read(rows[r][0].Text)==null?rows[r][0].Text:Plain(group.Key),list,group.Key);
            }
        }
        if(Price.IsMatch(question) && notes.Pieces.Count(p=>Read(p.Text) is {} v && v.Kind.StartsWith("money",StringComparison.Ordinal))<2 && !notes.Pieces.Any(p=>Regex.IsMatch(p.Text,@"\d\s?(?:€|£|kr)|[$€£¥]\s?\d")))
            return "There are no prices in this window.\n";
        return facts.Count==0?"":"Compared exactly for you:\n"+string.Join("\n",facts.Distinct().Take(8))+"\n";
    }
    static string Plain(string kind)=>kind.Split(' ')[0] switch{"money"=>"Price","size"=>"Size","date" or "day"=>"Date","duration"=>"Time needed","time"=>"Time","weight"=>"Weight","length"=>"Length",_=>kind.Contains(' ')&&kind.Length>7?kind[7..]:"Number"};
}
