using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What code can do with a text by itself, so that a small model never has to write a whole text again: put lines in order, take a part out, make a name the same everywhere.</summary>
internal static class JobText
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex amount=new(@"(?<![\p{L}\d.,])-?\d{1,3}(?:[ ,.]\d{3})*(?:[.,]\d{1,2})?(?![\d\p{L}])|(?<![\p{L}\d])-?\d+(?:[.,]\d+)?(?![\d\p{L}])",Loose);
    /// <summary>The number a line is about: its last one, such as the price in "Lamp 24.90".</summary>
    internal static decimal? Amount(string line){
        var all=amount.Matches(line);if(all.Count==0)return null;
        string n=all[^1].Value.Replace(" ","");
        n=Regex.IsMatch(n,@"[.,]\d{1,2}$")?Regex.Replace(n[..(n.LastIndexOfAny(['.',','])+1)],"[.,]","")+"."+n[(n.LastIndexOfAny(['.',','])+1)..]:Regex.Replace(n,"[.,]","");
        return decimal.TryParse(n,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var v)?v:null;
    }
    static (int Start,string Text)[] Lines(string text){
        var found=new List<(int,string)>();int at=0;
        foreach(string line in text.Split('\n')){found.Add((at,line.TrimEnd('\r')));at+=line.Length+1;}
        return [..found];
    }
    /// <summary>The same lines in another order. A title above the list and empty lines around it stay where they are. Null with the reason when the lines are no plain list.</summary>
    internal static TextChange[]? Sorted(string text,bool byNumber,bool down,out string why){
        why="";
        var lines=Lines(text);
        bool Item((int Start,string Text) l)=>l.Text.Trim()!="" && (!byNumber || Amount(l.Text)!=null);
        int first=Array.FindIndex(lines,l=>Item(l)),last=Array.FindLastIndex(lines,l=>Item(l));
        // "Shopping list" and an empty line above it is a title, also when it is sorted by name.
        if(!byNumber && first>=0 && first+1<lines.Length && lines[first+1].Text.Trim()=="" && lines.Skip(first+2).Any(Item))first=Array.FindIndex(lines,first+1,l=>Item(l));
        if(first<0 || last-first<1){why="I can’t find a list to sort here.";return null;}
        // "Shopping list:" right above the list is its title too.
        if(!byNumber && first<last && lines[first].Text.TrimEnd().EndsWith(':'))first++;
        var list=lines[first..(last+1)];
        if(list.Length<2){why="I can’t find a list to sort here.";return null;}
        // "  whole" under "milk" belongs to it, and would end up under something else.
        static int Deep(string l)=>l.Length-l.TrimStart().Length;
        if(list.FirstOrDefault(l=>l.Text.Trim()!="" && Deep(l.Text)>Deep(list[0].Text)) is {Text:not null} under){why=$"“{Short(under.Text)}” belongs to the line above it, so I can’t sort these lines without mixing them up. I changed nothing.";return null;}
        // "1. milk, 2. eggs": the numbers count the lines. They stay, and what stands behind them is put in order.
        string[] counts=[..list.Select(l=>Regex.Match(l.Text,@"^\s*\d{1,3}[.)]\s+").Value)];
        if(counts.Select((c,i)=>c!="" && int.Parse(Regex.Match(c,@"\d+").Value,CultureInfo.InvariantCulture)==i+int.Parse(Regex.Match("0"+counts[0],@"\d+").Value,CultureInfo.InvariantCulture)).All(x=>x))
            list=[..list.Select((l,i)=>(l.Start+counts[i].Length,l.Text[counts[i].Length..]))];
        if(list.FirstOrDefault(l=>!Item(l)) is {Text:not null} odd){why=odd.Text.Trim()==""?"The list has empty lines in between, so I can’t tell what belongs together. I changed nothing.":$"“{Short(odd.Text)}” has no number, so I can’t sort these lines by it. I changed nothing.";return null;}
        if(byNumber && list.FirstOrDefault(l=>Regex.IsMatch(l.Text.Trim(),@"^(?:sum|(?:grand )?total|subtotal|altogether)\b",Loose)) is {Text:not null} total){why=$"There is a total in between (“{Short(total.Text)}”), so I changed nothing.";return null;}
        var order=byNumber?(down?list.OrderByDescending(l=>Amount(l.Text)):list.OrderBy(l=>Amount(l.Text))):down?list.OrderByDescending(l=>l.Text.Trim(),StringComparer.CurrentCultureIgnoreCase):list.OrderBy(l=>l.Text.Trim(),StringComparer.CurrentCultureIgnoreCase);
        var now=order.Select(l=>l.Text).ToArray();
        return [..list.Select((l,i)=>new TextChange(l.Start,l.Text.Length,now[i])).Where((c,i)=>c.New!=list[i].Text)];
    }
    internal static string Changed(string text,TextChange[] changes)
    {
        foreach(var c in changes.OrderByDescending(c=>c.Start))text=text[..c.Start]+c.New+text[(c.Start+c.Length)..];
        return text;
    }
    static string Short(string s){s=s.Trim();return s.Length>40?s[..40]+"…":s;}

    // "Mr. Hall", "e.g." and "3.50" end no sentence.
    static readonly Regex ends=new(@"[.!?…]+[""”’)\]]*(?=\s|$)",Loose);
    static readonly Regex shortened=new(@"\b(?:mr|mrs|ms|dr|prof|st|no|nr|vs|e\.g|i\.e|etc|approx|[A-Z])\.$",Loose);
    /// <summary>Where the sentences of a text are. A line without an end mark, such as a greeting or a name, is no sentence.</summary>
    internal static (int Start,int Length)[] Sentences(string text){
        var found=new List<(int,int)>();
        foreach(var (start,line) in Lines(text)){
            int from=0;
            foreach(Match m in ends.Matches(line)){
                if(m.Index+m.Length<line.Length && shortened.IsMatch(line[..(m.Index+1)]))continue;
                while(from<m.Index && char.IsWhiteSpace(line[from]))from++;
                found.Add((start+from,m.Index+m.Length-from));from=m.Index+m.Length;
            }
        }
        return [..found];
    }
    /// <summary>"The last sentence", "the first two lines", or words that are in the text exactly once. Takes the space around it along, never a line break that others need.</summary>
    internal static TextChange[]? Removed(string text,string what,out string why){
        why="";
        var said=Regex.Match(what.Trim(),@"^(?:the )?(?<which>first|last)(?: (?<n>\d|one|two|three|four|five))? (?<unit>sentences?|lines?|paragraphs?)$",Loose);
        if(!said.Success){
            // Whole words only: "ham" is no part of "hamster".
            what=what.Trim();
            var found=what.Length<2?[]:Regex.Matches(text,(char.IsLetterOrDigit(what[0])?@"(?<![\p{L}\p{N}])":"")+Regex.Escape(what)+(char.IsLetterOrDigit(what[^1])?@"(?![\p{L}\p{N}])":""),Loose).Select(m=>m.Index).ToArray();
            int at=found.Length>0?found[0]:-1;
            if(at<0){why=$"I can’t find “{Short(what)}” in the text, so I changed nothing.";return null;}
            if(found.Length>1){why=$"“{Short(what)}” is in the text more than once, so I changed nothing. Which one do you mean?";return null;}
            // "The total" is the line with its number, not the word alone.
            int from=text.LastIndexOf('\n',Math.Max(0,at-1))+1,to=text.IndexOf('\n',at);if(to<0)to=text.Length;
            string rest=text[(at+what.Length)..to];
            if(text[from..at].Trim()=="" && rest.Any(char.IsDigit) && Regex.IsMatch(rest,@"^[\s:=\d.,€£$¥-]+$"))return [Tidy(from,to-from-(text[from..to].EndsWith('\r')?1:0))];
            // The only thing behind a dash or a dot: the mark goes with it.
            if(Regex.IsMatch(text[from..at],@"^\s*[-*•·]\s+$") && rest.Trim()=="")return [Tidy(from,to-from-(text[from..to].EndsWith('\r')?1:0))];
            return [Tidy(at,what.Length)];
        }
        int n=said.Groups["n"].Value.ToLowerInvariant() switch{""=>1,"one"=>1,"two"=>2,"three"=>3,"four"=>4,"five"=>5,var d=>int.Parse(d,CultureInfo.InvariantCulture)};
        string unit=said.Groups["unit"].Value.ToLowerInvariant();
        var parts=unit[0]=='s'?Sentences(text):unit[0]=='l'?[..Lines(text).Where(l=>l.Text.Trim()!="").Select(l=>(l.Start,l.Text.Length))]:[..Regex.Matches(text,@"\S[^\n]*(?:\n(?!\s*\n)[^\n]*\S[^\n]*)*").Select(m=>(m.Index,m.Length))];
        if(parts.Length<n){why=$"I can’t find {(n==1?"a":n.ToString(CultureInfo.InvariantCulture))} {unit} here, so I changed nothing.";return null;}
        bool last=said.Groups["which"].Value.Equals("last",StringComparison.OrdinalIgnoreCase);
        // They stand side by side, so they go as one piece.
        var gone=last?parts[^n..]:parts[..n];return [Tidy(gone[0].Item1,gone[^1].Item1+gone[^1].Item2-gone[0].Item1)];
        TextChange Tidy(int start,int length){
            int end=start+length;bool before=start==0 || text[start-1]=='\n',after=end>=text.Length || text[end] is '\n' or '\r';
            // Alone on its line: the line goes too. In a line: one space goes with it.
            if(before && after){
                if(end<text.Length){end+=text[end]=='\r' && end+1<text.Length && text[end+1]=='\n'?2:1;}
                else if(start>0){start--;if(start>0 && text[start-1]=='\r')start--;}
            }
            else if(!before && char.IsWhiteSpace(text[start-1]) && (after || char.IsWhiteSpace(text[end]) || char.IsPunctuation(text[end]))){while(start>0 && text[start-1] is ' ' or '\t')start--;}
            else if(before)while(end<text.Length && text[end] is ' ' or '\t')end++;
            return new(start,end-start,"");
        }
    }

    /// <summary>How many letters differ, up to 3. Two letters that changed places count once.</summary>
    internal static int Distance(string a,string b){
        a=a.ToLowerInvariant();b=b.ToLowerInvariant();if(Math.Abs(a.Length-b.Length)>2)return 3;
        var d=new int[a.Length+1,b.Length+1];
        for(int i=0;i<=a.Length;i++)d[i,0]=i;
        for(int j=0;j<=b.Length;j++)d[0,j]=j;
        for(int i=1;i<=a.Length;i++)for(int j=1;j<=b.Length;j++){
            d[i,j]=Math.Min(Math.Min(d[i-1,j]+1,d[i,j-1]+1),d[i-1,j-1]+(a[i-1]==b[j-1]?0:1));
            if(i>1 && j>1 && a[i-1]==b[j-2] && a[i-2]==b[j-1])d[i,j]=Math.Min(d[i,j],d[i-2,j-2]+1);
        }
        return Math.Min(3,d[a.Length,b.Length]);
    }
    /// <summary>
    /// The places where a word is written almost like the right one. One letter may differ in a word of five and more, two from eight on. "Rodriguez's" keeps its ending,
    /// and a plural or another form that only adds an ending is no mistake.
    /// </summary>
    internal static TextChange[] Spelled(string text,string right){
        int may=right.Length>=8?2:right.Length>=5?1:0;
        return [..Regex.Matches(text,@"[\p{L}]+(?:-[\p{L}]+)*").Where(m=>{
            string w=m.Value;
            if(w.Equals(right,StringComparison.OrdinalIgnoreCase) || char.ToLowerInvariant(w[0])!=char.ToLowerInvariant(right[0]))return false;
            if(w.StartsWith(right,StringComparison.OrdinalIgnoreCase) || right.StartsWith(w,StringComparison.OrdinalIgnoreCase) && right.Length-w.Length>1)return false;
            return Distance(w,right)<=may;
        }).Select(m=>new TextChange(m.Index,m.Length,m.Value.Length>1 && m.Value.All(char.IsUpper)?right.ToUpperInvariant():right))];
    }

    static readonly string[] months="january february march april may june july august september october november december".Split(' ');
    internal static int Month(string word)=>word.Length<3?0:Array.FindIndex(months,m=>m.Equals(word,StringComparison.OrdinalIgnoreCase) || word.Length==3 && m.StartsWith(word,StringComparison.OrdinalIgnoreCase))+1;
    /// <summary>"Days until 15 March": the next one from today, or the one of the year that was said.</summary>
    internal static (int Days,DateTime Day)? Until(string said,DateTime today){
        var m=Regex.Match(said.Trim(),@"^days? (?:until|till|to|before) (?:the )?(?:(?<d>\d{1,2})(?:st|nd|rd|th)?(?: of)? (?<m>[a-z]+)|(?<m>[a-z]+) (?<d>\d{1,2})(?:st|nd|rd|th)?|(?<y>\d{4})-(?<mm>\d{2})-(?<d>\d{2}))(?:,? (?<y>\d{4}))?$",Loose);
        if(!m.Success)return null;
        int day=int.Parse(m.Groups["d"].Value,CultureInfo.InvariantCulture),month=m.Groups["mm"].Success?int.Parse(m.Groups["mm"].Value,CultureInfo.InvariantCulture):Month(m.Groups["m"].Value),year=m.Groups["y"].Success?int.Parse(m.Groups["y"].Value,CultureInfo.InvariantCulture):0;
        if(month is 0 or >12 || day is 0 or >31)return null;
        for(int y=year>0?year:today.Year;y<=(year>0?year:today.Year+8);y++){
            if(day>DateTime.DaysInMonth(y,month))continue; // 29 February.
            var then=new DateTime(y,month,day);
            if(then>=today.Date || year>0)return ((then-today.Date).Days,then);
        }
        return null;
    }
}
