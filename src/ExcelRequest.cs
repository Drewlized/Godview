using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>A block of cells. Rows and columns count from 1.</summary>
internal readonly record struct Area(int Row1,int Col1,int Row2,int Col2)
{
    internal const int MaxRow=1048576,MaxCol=16384;
    internal int Rows=>Row2-Row1+1;
    internal int Cols=>Col2-Col1+1;
    internal long Count=>(long)Rows*Cols;
    internal bool Has(int row,int col)=>row>=Row1 && row<=Row2 && col>=Col1 && col<=Col2;
    internal static string Letters(int col){string s="";for(;col>0;col=(col-1)/26)s=(char)('A'+(col-1)%26)+s;return s;}
    internal static int Column(string letters)=>letters.ToUpperInvariant().Aggregate(0,(n,c)=>n*26+c-'A'+1);
    internal static string Cell(int row,int col)=>Letters(col)+row;
    public override string ToString()=>Count==1?Cell(Row1,Col1):Cell(Row1,Col1)+":"+Cell(Row2,Col2);
    /// <summary>Reads "B2" or "$B$2:C9".</summary>
    internal static Area? Parse(string text)
    {
        var m=Regex.Match(text.Replace("$","").Trim(),@"^([A-Za-z]{1,3})(\d{1,7})(?::([A-Za-z]{1,3})(\d{1,7}))?$");
        if(!m.Success)return null;
        int c1=Column(m.Groups[1].Value),r1=int.Parse(m.Groups[2].Value),c2=m.Groups[3].Success?Column(m.Groups[3].Value):c1,r2=m.Groups[4].Success?int.Parse(m.Groups[4].Value):r1;
        return Math.Min(r1,r2)<1 || Math.Max(r1,r2)>MaxRow || Math.Max(c1,c2)>MaxCol?null:new(Math.Min(r1,r2),Math.Min(c1,c2),Math.Max(r1,r2),Math.Max(c1,c2));
    }
}

/// <summary>Which cells: "B2:C9", "column:B", "row:5", "header:Price", "selection" or "table".</summary>
internal sealed record Cells(string Kind,string Name="",Area Area=default);
internal enum SheetVerb{Read,Formula,Stat,Write,Column,Clear,FillDown,AddColumn,AddRow,Table,Sort,Filter,Unfilter,Go,Save,New,Sheets,Size}
internal sealed record SheetJob(SheetVerb Verb)
{
    internal Cells? At{get;init;}
    internal string Text{get;init;}="";      // a value, a header, a sheet name, or the statistic
    internal string[] Values{get;init;}=[];
    internal SpokenFormula? Sum{get;init;}
    internal string Test{get;init;}="=";     // filter comparison
    internal bool? Down{get;init;}
    internal int End{get;init;}              // last row of a fill, 0 for as far as the data goes
}

/// <summary>
/// A formula in parts. A part is an operator or number as is, a cell address, or a column name that is looked up
/// in the real headers later. Nothing else can get in, so speech or cell text can't become another formula.
/// </summary>
internal sealed record SpokenFormula(string? Literal,(string Kind,string Text)[] Parts)
{
    // Only functions that calculate. WEBSERVICE, HYPERLINK, CALL and the like can reach other files or the internet.
    static readonly HashSet<string> Allowed=("SUM AVERAGE MIN MAX COUNT COUNTA COUNTBLANK COUNTIF COUNTIFS SUMIF SUMIFS AVERAGEIF AVERAGEIFS MINIFS MAXIFS MEDIAN MODE STDEV VAR IF IFS IFERROR IFNA AND OR NOT XOR TRUE FALSE SWITCH "+
        "ROUND ROUNDUP ROUNDDOWN INT TRUNC MOD ABS SIGN SQRT POWER PRODUCT SUMPRODUCT SUBTOTAL CEILING FLOOR LARGE SMALL RANK PERCENTILE QUARTILE VLOOKUP HLOOKUP XLOOKUP LOOKUP INDEX MATCH XMATCH CHOOSE ROW ROWS COLUMN COLUMNS "+
        "TODAY NOW DATE TIME YEAR MONTH DAY HOUR MINUTE SECOND WEEKDAY WEEKNUM EDATE EOMONTH DATEDIF DAYS NETWORKDAYS WORKDAY DATEVALUE LEFT RIGHT MID LEN TRIM CLEAN UPPER LOWER PROPER CONCAT CONCATENATE TEXTJOIN TEXT VALUE FIND SEARCH SUBSTITUTE REPLACE REPT EXACT "+
        "ISBLANK ISNUMBER ISTEXT ISERROR ISNA UNIQUE SORT SORTBY FILTER SEQUENCE PMT FV PV RATE NPER NPV IRR").Split(' ').ToHashSet();
    /// <summary>Why a written formula is not used, or null when it only calculates inside this workbook.</summary>
    internal static string? Refuse(string formula)
    {
        if(formula.Length is <2 or >1000 || formula[0]!='=')return "That is not a formula.";
        string f=Regex.Replace(formula,"\"(?:[^\"]|\"\")*\"","0");
        if(f.Contains('"') || Regex.IsMatch(f,@"[\[\]|\\{}@#;\r\n]|://"))return "I only write formulas that stay inside this workbook.";
        foreach(Match m in Regex.Matches(f,@"([A-Za-z_][A-Za-z0-9_.]*)\s*\("))
            if(!Allowed.Contains(m.Groups[1].Value.ToUpperInvariant()))return $"I don’t write formulas with {m.Groups[1].Value.ToUpperInvariant()}. I use the common ones that only calculate.";
        return f.Count(c=>c=='(')==f.Count(c=>c==')')?null:"The parentheses in that formula don’t match.";
    }
}

/// <summary>Reads requests about the open Excel sheet. Pure code: it looks at nothing and changes nothing.</summary>
internal static class ExcelRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static Match M(string s,string pattern)=>Regex.Match(s,pattern,Options);
    static readonly string[] Units="zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');
    static readonly string[] Tens="_ _ twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');
    const string Count=@"(?:\d{1,7}|(?:(?:one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred)(?:[ -](?=one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thir|four|fif|six|seven|eigh|nine|twen|hund))?)+)";
    // "To 5" and "in 3" are words, not cells. They count only as "cell TO5" or written together.
    const string Ref=@"(?:cell )?(?<![A-Za-z0-9$])\$?(?:[A-Za-z]{1,3}\$?\d{1,7}|(?!(?:to|in|at|is|of|by|or|as|on|an|it|my|up|do|go|no|so|we|he|me|be|if|us|am|and|the|for|row|top|add|a|i)\b)[A-Za-z]{1,2} "+Count+@"|(?<=cell )[A-Za-z]{1,2} "+Count+@"|(?<=(?:in|of|to|from|into|and|is|at) )a "+Count+@")(?![A-Za-z0-9])";
    const string Block=Ref+@"(?: ?(?:to|through|thru|until|:|-|–) ?"+Ref+")?";

    internal static int? Number(string s)
    {
        s=s.Trim().ToLowerInvariant().Replace('-',' ');
        if(int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out int n))return n;
        int total=0;
        foreach(string w in s.Split(' ',StringSplitOptions.RemoveEmptyEntries)){
            int unit=Array.IndexOf(Units,w),ten=Array.IndexOf(Tens,w);
            if(unit>=0)total+=unit;else if(ten>1)total+=ten*10;else if(w=="hundred")total=Math.Max(total,1)*100;else return null;
        }
        return s.Trim()==""?null:total;
    }
    static (int Row,int Col)? One(string s)
    {
        var m=M(s.Replace("$","").Trim(),@"^(?:cell )?([a-z]{1,3}) ?(.+)$");
        if(!m.Success || Number(m.Groups[2].Value) is not int row || row is <1 or >Area.MaxRow)return null;
        int col=Area.Column(m.Groups[1].Value);
        return col>Area.MaxCol?null:(row,col);
    }
    internal static Area? Range(string s)
    {
        var m=M(s.Trim(),"^(?:the )?(?:cells? |range |from )?(?<a>"+Ref+@")(?: ?(?:to|through|thru|until|:|-|–) ?(?<b>"+Ref+"))?$");
        if(!m.Success || One(m.Groups["a"].Value) is not {} a)return null;
        var b=m.Groups["b"].Success?One(m.Groups["b"].Value):a;
        return b is not {} e?null:new(Math.Min(a.Row,e.Row),Math.Min(a.Col,e.Col),Math.Max(a.Row,e.Row),Math.Max(a.Col,e.Col));
    }
    /// <summary>Cells the words point at. A bare name is a header only where the caller says so.</summary>
    internal static Cells? At(string s,bool header=false)
    {
        s=Regex.Replace(s.Trim(),"^(?:all of |all )?(?:the |my )?","",Options);
        if(M(s,@"^(?:(?:selected|highlighted|marked|current)(?: cells?| range| column| row| numbers?| values?)?|selection|(?:this|these|here|that|those)(?: cells?| range| numbers?| values?)?|it)$").Success)return new("selection");
        if(M(s,@"^(?:whole |entire )?(?:table|data|list)$").Success)return new("table");
        if(Range(s) is {} area)return new("cells",area.ToString(),area);
        var m=M(s,@"^(?:whole |entire )?columns? (?<a>[a-z]{1,2})(?: ?(?:to|through|-|:) ?(?<b>[a-z]{1,2}))?$");
        if(!m.Success)m=M(s,@"^(?<a>[a-z]) column$");
        if(m.Success){
            int a=Area.Column(m.Groups["a"].Value),b=m.Groups["b"].Success?Area.Column(m.Groups["b"].Value):a;
            return new("column",m.Groups["a"].Value.ToUpperInvariant(),new(1,Math.Min(a,b),Area.MaxRow,Math.Max(a,b)));
        }
        m=M(s,@"^(?:whole |entire )?row (?<n>"+Count+")$");
        if(m.Success && Number(m.Groups["n"].Value) is int row && row is >0 and <=Area.MaxRow)return new("row",row.ToString(),new(row,1,row,Area.MaxCol));
        m=M(s,@"^(?:(?<h>.{1,60}?) column|column (?:called |named )?(?<h>.{3,60}))$");
        if(m.Success)return new("header",Clean(m.Groups["h"].Value));
        return header && s.Length is >0 and <=60 && !M(s,@"\b(?:cell|row|column|sheet|file|folder)\b").Success?new("header",Clean(s)):null;
    }
    static string Clean(string s)=>Regex.Replace(s.Trim().Trim('"','“','”').Trim(),@"\s+"," ");

    internal static SheetJob? Read(string cmd,FrontApp front)
    {
        string q=Regex.Replace(cmd.Trim(),@"\s+"," ").TrimEnd('!','?').Trim();
        q=Regex.Replace(q,@"^(?:please|just|go ahead and|i (?:want|need) (?:you )?to|let['’]?s|can we) |,? (?:please|for me|thanks|thank you)$","",Options);
        if(q.Length is 0 or >500 || q.IndexOfAny(['\n','\r'])>=0)return null;
        if(!q.EndsWith("..."))q=q.TrimEnd('.');
        string body=Regex.Replace(q,@"^(?:in|on|using) (?:my |the )?(?:microsoft )?(?:excel|(?:excel )?(?:spreadsheet|workbook|sheet))(?: file)?,? | (?:in|on|to) (?:my |the |this )?(?:microsoft )?(?:excel|(?:excel )?(?:spreadsheet|workbook))(?: file| sheet)?$","",Options);
        bool named=body!=q || M(q,@"\b(?:workbook|excel (?:file|sheet))\b").Success;
        // A browser can show another spreadsheet, so there only the word Excel or workbook will do.
        if(front!=FrontApp.Excel && !(named && (front!=FrontApp.Browser || M(q,@"\b(?:excel|workbook)\b").Success)))return null;
        var job=New(q,body)??Save(body)??Structure(body)??Clear(body)??Fill(body)??Write(body)??Order(body)??Ask(body)??Go(body);
        if(job==null)return null;
        // Values may have any words in them. Everything else must not be conditional or for later.
        string outside=body;
        foreach(string part in job.Values.Append(job.Text).Where(t=>t.Length>0))outside=outside.Replace(part,"",StringComparison.OrdinalIgnoreCase);
        return M(outside,@"\b(?:unless|until|whenever|tomorrow|later|don['’]?t|do not|never|instead|every (?:time|day|week|hour))\b|\bin (?:an?|\d+) (?:seconds?|minutes?|hours?)\b|\band then\b").Success?null:job;
    }

    static SheetJob? New(string q,string body)=>M(q,@"^(?:make|create|open|start|give)(?: me)? (?:a |an )?(?:new|blank|empty)(?: blank| empty)? (?:excel |microsoft excel )?(?:workbook|spreadsheet|sheet|excel(?: file| sheet)?|file)$").Success &&
        M(q,"excel|workbook|spreadsheet").Success?new(SheetVerb.New):null;
    static SheetJob? Save(string q)=>M(q,@"^save (?:(?:the|this|my) )?(?:excel )?(?:workbook|spreadsheet|sheet|excel file|file|it|changes|my changes)$").Success?new(SheetVerb.Save):null;

    static readonly Regex Lead=new(@"^(?:put|enter|write|type|add|insert|place|set|fill(?: in)?) ",Options);
    static SheetJob? Structure(string q)
    {
        var m=M(q,@"^(?:make|turn|convert|format|change) (?<what>.+?) (?:into |as |to )?(?:a |an )(?:excel )?table$");
        if(!m.Success)m=M(q,@"^(?:make|create|insert) (?:a |an )(?:excel )?table (?:from|out of|with|for|using|around) (?<what>.+)$");
        if(m.Success)return At(m.Groups["what"].Value) is {Kind:"selection" or "table" or "cells"} at?new(SheetVerb.Table){At=at}:null;
        m=M(q,@"^(?:add|insert|make|create) (?:a |another )?(?:new )?column (?:called |named |for |titled |with the (?:name|header|title) )?(?<name>.{1,60}?)(?:,? (?:that is|that['’]s|which is|that equals|equal to|equals|with|as|for|=) (?<sum>.+))?$");
        if(m.Success){
            string name=Clean(m.Groups["name"].Value);
            if(M(name,@"^(?:to|at|in|before|after|left|right|next)\b").Success)return null;
            if(!m.Groups["sum"].Success)return new(SheetVerb.AddColumn){Text=name};
            return Formula(m.Groups["sum"].Value,true) is {} sum?new(SheetVerb.AddColumn){Text=name,Sum=sum}:null;
        }
        m=M(q,@"^(?:add|insert) (?:a |another )?(?:new )?row(?: (?:to|at|in) (?:the )?(?:end|bottom|table|end of the table|bottom of the table|data|list))?(?: with| saying|:|,) ?(?<values>.+)$");
        if(m.Success && List(m.Groups["values"].Value) is {Length:>0} values)return new(SheetVerb.AddRow){Values=values};
        return null;
    }
    static SheetJob? Clear(string q)
    {
        var m=M(q,@"^(?:clear|empty|erase|blank|wipe|delete|remove)(?: out)? (?:(?:the )?(?:contents?|values?|data|text|numbers?|everything|what is|what['’]s) (?:of|in|from) )?(?<what>.+)$");
        if(M(q,@"^(?:clear|remove|turn off|reset|undo) (?:the |all |all the )?filters?$|^(?:show|unhide) (?:all|every)(?: the| of the)? rows?$|^show everything$").Success)return new(SheetVerb.Unfilter);
        if(!m.Success || At(m.Groups["what"].Value) is not {} at)return null;
        // Removing a whole row or column moves the others. Only clearing is done here.
        bool whole=at.Kind is "column" or "row" or "header" or "table";
        if(whole && M(q,"^(?:delete|remove)").Success && !M(q,@"\b(?:contents?|values?|data|text|numbers?|everything|what is|what['’]s) (?:of|in|from)\b").Success)return null;
        return new(SheetVerb.Clear){At=at};
    }
    static SheetJob? Fill(string q)
    {
        var m=M(q,@"^(?:fill|copy|drag|extend|pull|apply)(?: (?:the |this |that )?(?:formula|value|cell))?(?: (?:in|from|of))? ?(?<cell>"+Block+@"|it|this)? ?(?:down|to the (?:bottom|end)|all the way down)(?: the (?:column|table|sheet))?(?: (?:to|through|until) (?:row )?(?<end>"+Ref+"|"+Count+"))?(?: to the (?:bottom|end))?$");
        if(!m.Success)return null;
        string cell=m.Groups["cell"].Value;int end=0;
        if(m.Groups["end"].Success){end=Range(m.Groups["end"].Value)?.Row2??Number(m.Groups["end"].Value)??0;if(end==0)return null;}
        var at=cell=="" || M(cell,"^(?:it|this)$").Success?new Cells("selection"):At(cell);
        return at is {Kind:"selection"} || at is {Area.Rows:1}?new(SheetVerb.FillDown){At=at,End=end}:null;
    }
    static SheetJob? Write(string q)
    {
        // "Fill column D with B times C"
        var m=M(q,@"^(?:fill|set|make|calculate|put)(?: in)? (?<what>(?:the )?(?:column [a-z]{1,2}|[a-z] column|.{1,60}? column|column .{3,40}?)) (?:with|to|to be|equal to|equal|equals|as|=) (?<sum>.+)$");
        if(m.Success && At(m.Groups["what"].Value) is {Kind:"column" or "header"} column && Formula(m.Groups["sum"].Value,true) is {} each)return new(SheetVerb.Column){At=column,Sum=each};

        string value="";Cells? at=null;
        const string where=@"(?:(?:cells? |the )?"+Block+@"|(?:the )?(?:selected|current|active|highlighted) cells?|this cell|these cells|the selection|here)";
        m=M(q,@"^(?:put|enter|write|type|add|insert|place|set)(?: in)? (?<value>.+?) (?:in|into|to|at|inside|for) (?<at>"+where+")$");
        if(!m.Success)m=M(q,@"^(?:set|change|make|fill|update|replace) (?<at>"+where+@") (?:to be|to|equal to|equals|equal|with|=|say|as) (?<value>.+)$");
        if(!m.Success)m=M(q,@"^(?:in|for|into) (?<at>"+where+@"),? (?:put|enter|write|type|add|insert|place|set) (?:in )?(?<value>.+)$");
        if(!m.Success)m=M(q,@"^(?<at>"+Ref+@") (?:equals|=|should be|should say|is equal to) (?<value>.+)$");
        if(!m.Success)m=M(q,@"^(?:put|enter|write|type|place) (?<value>[^ ]+(?: [^ ]+)?) (?<at>here)$");
        if(!m.Success)return null;
        value=m.Groups["value"].Value.Trim();at=At(M(m.Groups["at"].Value,"^here$").Success?"selection":m.Groups["at"].Value);
        if(at is not {Kind:"cells" or "selection"} || value.Length>400)return null;
        bool quoted=M(value,"^[\"“].*[\"”]$").Success;
        if(!quoted){
            value=Regex.Replace(value,@"^(?:the )?(?:number|value|text|words?|name|amount) (?=\S)","",Options);
            if(Formula(value,false) is {} sum)return new(SheetVerb.Write){At=at,Sum=sum};
            if(M(value,@"^(?:=|equals |(?:a |the )?formula )").Success)return null;
            // "Put a chart in B2" and "put the file in A1" ask for something else.
            if(M(value,@"^(?:it|this|that|them|these|those|(?:a|an|the|this) (?:chart|graph|picture|image|photo|link|comment|note|file|border|color|colour|check ?box|drop ?down|table|window|cursor|mouse))$").Success)return null;
            if(M(value,@"^(?:today|today['’]?s date|the date|the current date)$").Success)return new(SheetVerb.Write){At=at,Values=["@today"]};
        }
        else value=value[1..^1];
        var list=!quoted && at.Area.Count>1?List(value):[];
        return new(SheetVerb.Write){At=at,Values=list.Length>1?list:[value]};
    }
    // "Rent, 1,200 and monthly". A comma inside a number is not a separator.
    static string[] List(string s)=>Regex.Split(s.Trim(),@"\s*,(?!\d{3}(?!\d))\s*(?:and\s+)?|\s+and\s+",Options).Select(Clean).Where(x=>x.Length>0).ToArray();

    internal static readonly Dictionary<string,string> Functions=new(){["sum"]="SUM",["total"]="SUM",["average"]="AVERAGE",["mean"]="AVERAGE",["maximum"]="MAX",["max"]="MAX",["highest"]="MAX",["largest"]="MAX",["biggest"]="MAX",
        ["minimum"]="MIN",["min"]="MIN",["lowest"]="MIN",["smallest"]="MIN",["count"]="COUNTA",["number"]="COUNTA",["median"]="MEDIAN"};
    static readonly string Function="(?<fn>"+string.Join("|",Functions.Keys)+")";
    /// <summary>"The sum of B2 to B9", "B2 times 1.2", "=B2*1.2". With names, words such as Price may be headers. Null for a plain value.</summary>
    internal static SpokenFormula? Formula(string s,bool names)
    {
        s=Regex.Replace(s.Trim(),@"^(?:the |a )?formula ","",Options).Trim();
        if(s.StartsWith('='))return new(s,[]);
        bool equals=M(s,"^equals? ").Success;
        s=Regex.Replace(s,"^equals? ","",Options);
        var m=M(s,@"^(?:the )?"+Function+@"(?: value| number)? (?:of|in|from|for)(?: all)?(?: the)?(?: values in| numbers in)? (?<of>.+)$");
        if(m.Success && At(m.Groups["of"].Value,names) is {Kind:not "selection"} of)
            return new(null,[("text",Functions[m.Groups["fn"].Value.ToLowerInvariant()]+"("),("cells",m.Groups["of"].Value),("text",")")]);
        // Dashes and slashes are common in dates, codes and names, so without "equals" only words or spaced signs count.
        string spaced=equals?Regex.Replace(s,@"\s*([+*/])\s*"," $1 "):s;
        var bits=Regex.Split(spaced,@"\s+(times|multiplied by|divided by|over|plus|minus|[-+*/x×÷−])\s+",Options);
        if(bits.Length<3)return names || equals?Operand(s,names) is {Kind:not "number"} only?new(null,[only]):null:null;
        var parts=new List<(string,string)>();bool cell=false;
        for(int i=0;i<bits.Length;i++){
            if(i%2==1){parts.Add(("text",bits[i].ToLowerInvariant() switch{"times" or "multiplied by" or "x" or "×" or "*"=>"*","divided by" or "over" or "÷" or "/"=>"/","plus" or "+"=>"+",_=>"-"}));continue;}
            if(Operand(bits[i],names) is not {} operand)return null;
            cell|=operand.Kind!="number";parts.Add((operand.Kind=="number"?"text":operand.Kind,operand.Text));
        }
        // "5 plus 3" is only a sum when it was asked for as one.
        return cell || equals?new(null,parts.ToArray()):null;
    }
    static (string Kind,string Text)? Operand(string s,bool names)
    {
        s=s.Trim();
        var n=M(s,@"^(?<n>-?\d{1,3}(?:,\d{3})+(?:\.\d+)?|-?\d+(?:\.\d+)?)(?<p> ?%| percent)?$");
        if(n.Success)return ("number",n.Groups["n"].Value.Replace(",","")+(n.Groups["p"].Success?"%":""));
        if(Range(s) is {Count:1})return ("cells",s);
        if(!names){return Number(s) is int spoken && s!=""?("number",spoken.ToString(CultureInfo.InvariantCulture)):null;}
        if(M(s,"^[a-z]$").Success)return ("cells","column "+s);
        if(Number(s) is int word)return ("number",word.ToString(CultureInfo.InvariantCulture));
        return At(s,true) is {Kind:"column" or "header"}?("cells",s):null;
    }

    static SheetJob? Order(string q)
    {
        const string direction=@"(?:,? (?:from |in |with )?(?:the )?(?<dir>(?:highest|largest|biggest|newest|latest|lowest|smallest|oldest)(?: (?:first|to (?:highest|lowest|largest|smallest|biggest|newest|oldest)|on top|at the top))?|descending(?: order)?|ascending(?: order)?|a to z|z to a|high to low|low to high|alphabetically|reverse(?: order)?))?";
        var m=M(q,@"^(?:sort|order|arrange|rank)(?: (?:it|this|these|everything|(?:(?:the|my|all|this) )*(?:table|data|sheet|rows?|list|numbers|cells|spreadsheet)))? by (?:the )?(?<col>.+?)"+direction+"$");
        if(!m.Success)m=M(q,@"^(?:sort|order) (?:the )?(?<col>column .+?|[a-z] column|.{2,40}? column)"+direction+"$");
        if(m.Success && At(m.Groups["col"].Value,true) is {Kind:"column" or "header"} by){
            string dir=m.Groups["dir"].Value.ToLowerInvariant();
            bool? down=dir==""?null:Regex.IsMatch(dir,"^(?:highest|largest|biggest|newest|latest|descending|z to a|high to low|reverse)");
            return new(SheetVerb.Sort){At=by,Down=down};
        }
        m=M(q,@"^(?:filter|show(?: me)?(?: only| just)?)(?: (?:the|this|only|just|all))*(?: ?(?:rows?|table|data|list|sheet|ones))?(?: (?:to|by|where|with|for|that have|whose|so that|to show))*(?: the)? (?<col>.{1,60}?)(?: column)? (?<test>is not|isn['’]t|does not equal|is (?:more|greater|higher|larger|bigger) than|is over|is above|(?:more|greater|higher) than|over|above|is (?:less|lower|smaller) than|is under|is below|less than|under|below|is at least|at least|is at most|at most|contains|has|includes|starts with|is equal to|equals|=|is) (?<value>.{1,80})$");
        if(m.Success && At(m.Groups["col"].Value,true) is {Kind:"column" or "header"} on && !M(m.Groups["col"].Value,@"^(?:what|which|how|who|where|it|this|that)\b").Success){
            string t=m.Groups["test"].Value.ToLowerInvariant().Replace('’','\'');
            string test=t is "is not" or "isn't" or "does not equal"?"<>":t.Contains("at least")?">=":t.Contains("at most")?"<=":Regex.IsMatch(t,"more|greater|higher|larger|bigger|over|above")?">":Regex.IsMatch(t,"less|lower|smaller|under|below")?"<":t is "contains" or "has" or "includes"?"*":t=="starts with"?"^":"=";
            string value=Clean(m.Groups["value"].Value);
            if(test is ">" or "<" or ">=" or "<="){value=Regex.Replace(value,@"^\$|,(?=\d{3})| (?:dollars|euros|percent)$","",Options);if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out _)){if(Number(value) is not int n)return null;value=n.ToString(CultureInfo.InvariantCulture);}}
            return new(SheetVerb.Filter){At=on,Test=test,Text=value};
        }
        return null;
    }
    static SheetJob? Ask(string q)
    {
        const string ask=@"^(?:what(?: is|['’]s| are)|tell me|give me|show me|calculate|work out|find|get|read(?: me)?)(?: what)?";
        var m=M(q,ask+@"(?: is)?(?: the)? formula(?: is)? (?:in|of|for|behind) (?<at>.+)$");
        if(!m.Success)m=M(q,@"^(?:what|which) formula (?:is|does) (?:in )?(?<at>.+?)(?: use| have)?$");
        if(m.Success)return At(m.Groups["at"].Value) is {Kind:"cells" or "selection"} f?new(SheetVerb.Formula){At=f}:null;
        m=M(q,@"^(?:(?:what(?: is|['’]s| are)|tell me|give me|show me|calculate|work out|find|get)(?: me)? )?(?:the )?"+Function+@"(?: value| number)?(?: up)? (?:of|in|for|from) (?<at>.+)$");
        if(!m.Success)m=M(q,"^(?<fn>sum|total|average|count|add)(?: up)? (?<at>.+)$");
        if(m.Success && At(m.Groups["at"].Value,true) is {} of && !(of.Kind=="header" && m.Groups["fn"].Value.ToLowerInvariant() is "number" or "add" && of.Kind=="header")){
            string fn=m.Groups["fn"].Value.ToLowerInvariant();
            return new(SheetVerb.Stat){At=of,Text=fn=="add"?"SUM":Functions[fn]};
        }
        if(M(q,@"^(?:what|which|how many) (?:sheets|tabs|worksheets)(?: (?:are|do i have|does it have|is|in)\b.*)?$|^(?:list|show me|read) (?:the |all )*(?:sheets|worksheets)$").Success)return new(SheetVerb.Sheets);
        if(M(q,@"^how (?:many (?:rows|columns)|big|long|large)(?: (?:and columns )?(?:are|is|do|does|has)\b.*)?$|^what (?:columns|headers)(?: (?:are|do|does|is)\b.*)?$|^(?:read|list|what are|tell me) (?:the |all |me )*(?:columns|headers)(?: (?:in|of) .+)?$").Success)return new(SheetVerb.Size);
        m=M(q,@"^(?:what(?: is|['’]s)(?: (?:in|inside|the value (?:of|in|for)))?|read(?: me)?(?: out)?(?: what['’]?s in)?|tell me what(?: is|['’]s) in|show me(?: what['’]?s in)?|check) (?<at>.+)$");
        if(!m.Success)m=M(q,@"^what does (?<at>.+?) say$");
        return m.Success && At(m.Groups["at"].Value) is {} read && (read.Kind!="selection" || M(q,@"\b(?:cells?|selected|selection|range|values?|numbers?)\b").Success)?new(SheetVerb.Read){At=read}:null;
    }
    static SheetJob? Go(string q)
    {
        var m=M(q,@"^(?:go|switch|jump|move|change) to (?:the )?(?:(?<s>.{1,60}?) (?:sheet|worksheet)|(?:sheet|worksheet) (?:called |named )?(?<s>.{1,60}))$|^open (?:the )?(?:sheet|worksheet) (?:called |named )?(?<s>.{1,60})$");
        if(m.Success && !M(m.Groups["s"].Value,@"^(?:next|previous|last|first|other|new|browser|chrome|second|third)$").Success)return new(SheetVerb.Sheets){Text=Clean(m.Groups["s"].Value)};
        m=M(q,@"^(?:go to|select|jump to|highlight|move to|scroll to|show me|show) (?<at>.+)$");
        return m.Success && At(m.Groups["at"].Value) is {Kind:not "selection"} at?new(SheetVerb.Go){At=at}:null;
    }
}
