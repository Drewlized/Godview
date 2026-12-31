using System.Globalization;using System.Net;using System.Text.RegularExpressions;
using DrewOrbit;

/// <summary>A made-up sheet that behaves as the real page did on Windows: a name box, copies in HTML, pasted lines, and its own undo.</summary>
sealed class MadeUpPage:ISheetPage
{
    internal Dictionary<(int,int),string> In=[];internal int Rows=50,Cols=8;internal bool OnlyLook,Comma;internal HashSet<int> Hidden=[];internal (Area At,bool On) Merged;
    internal List<string> Did=[];internal int Held;internal string Clipboard="mine";
    readonly Stack<Dictionary<(int,int),string>> undo=[],redo=[];
    Area chosen=new(1,1,1,1);
    public nint Window=>7;public string Book=>"Budget";public string Key{get;set;}="https://docs.google.com/spreadsheets/d/aaaaaaaaaaaaaaaaaaaaaaaa#gid=0";
    public string At=>chosen.ToString();
    /// <summary>The person's last change was on another sheet of the file. Undo goes there, and this one is out of sight.</summary>
    /// <summary>"Stop" as the real page looks at it: before every key, until something was changed.</summary>
    internal bool Stopped;bool changed;void Look(){if(Stopped && !changed)throw new OperationCanceledException();}
    internal Action<string>? Going;
    internal bool OtherSheetLast,Away,HideOnUndo,Percent;internal string Raws(int r,int c)=>Raw(r,c);
    public bool Go(string cells){Going?.Invoke(cells);Look();if(Away)throw new InvalidOperationException("another sheet came to the front, so I stopped");if(Area.Parse(cells) is not {} a || a.Row2>Rows || a.Col2>Cols)return false;chosen=a;return true;}
    string Raw(int r,int c)=>In.GetValueOrDefault((r,c),"");
    double Value(int r,int c)=>GoogleSheet.Number(Show(r,c),Comma?',':'.')??0;
    internal string Show(int r,int c)
    {
        string raw=Raw(r,c);
        if(raw.StartsWith('\''))return raw[1..];
        if(!raw.StartsWith('='))return raw;
        if(Regex.Match(raw,@"^=(SUM|AVERAGE)\((\w+:\w+)\)$") is {Success:true} m && Area.Parse(m.Groups[2].Value) is {} a){var all=new List<double>();for(int y=a.Row1;y<=a.Row2;y++)for(int x=a.Col1;x<=a.Col2;x++)if(Show(y,x)!="")all.Add(Value(y,x));return Text(m.Groups[1].Value=="SUM"?all.Sum():all.Average());}
        if(Regex.Match(raw,@"^=(\w+)\*([\d.]+)$") is {Success:true} t && Area.Parse(t.Groups[1].Value) is {} one)return Text(Value(one.Row1,one.Col1)*double.Parse(t.Groups[2].Value,CultureInfo.InvariantCulture));
        return "#ERROR!";
    }
    string Text(double n)=>Math.Round(n,6).ToString("0.######",CultureInfo.InvariantCulture).Replace('.',Comma?',':'.');
    public string Copy()
    {
        Clipboard="copied";
        string html;
        if(chosen.Count==1)html="<style>td {border}</style><span data-sheets-root=\"1\" style=\"font-size:10pt\">"+WebUtility.HtmlEncode(Show(chosen.Row1,chosen.Col1))+"</span>";
        else{
            html="<google-sheets-html-origin><style type=\"text/css\"><!--td {border: 1px solid #ccc;}br {x:y;}--></style><table><colgroup><col width=\"120\"/></colgroup><tbody>";
            for(int r=chosen.Row1;r<=chosen.Row2;r++){
                if(Hidden.Contains(r))continue;
                html+="<tr>";
                for(int c=chosen.Col1;c<=chosen.Col2;c++){
                    if(Merged.On && Merged.At.Has(r,c)){if(r==Merged.At.Row1 && c==Merged.At.Col1)html+=$"<td colspan=\"{Merged.At.Cols}\" rowspan=\"{Merged.At.Rows}\">{WebUtility.HtmlEncode(Show(r,c))}</td>";continue;}
                    html+="<td style=\"font-weight:bold;\">"+WebUtility.HtmlEncode(Show(r,c)).Replace("\n","<br/>")+"</td>";
                }
                html+="</tr>";
            }
            html+="</tbody></table>";
        }
        return "Version:0.9\r\nStartHTML:0000000105\r\n<html>\r\n<body>\r\n<!--StartFragment-->"+html+"<!--EndFragment-->\r\n</body>\r\n</html>";
    }
    void Change(Action act){Look();changed=true;Did.Add("change "+chosen);if(OnlyLook)return;undo.Push(new(In));redo.Clear();act();}
    void Set(int r,int c,string v){if(v=="")In.Remove((r,c));else In[(r,c)]=v;}
    internal void Person(int r,int c,string v){undo.Push(new(In));redo.Clear();Set(r,c,v);}
    public void Paste(string text)=>Change(()=>{
        var lines=text.Split('\n');
        for(int r=0;r<lines.Length;r++){var cells=lines[r].Split('\t');for(int c=0;c<cells.Length;c++){string v=cells[c];if(v.StartsWith('"') && v.EndsWith('"') && v.Length>1)v=v[1..^1].Replace("\"\"","\"");
            // A German sheet reads "2.5" as a date.
            if(Comma && Regex.IsMatch(v,@"^\d+\.\d+$"))v=v.Replace('.','/');
            if(Percent && Regex.IsMatch(v,@"^\d+$"))v+="%";
            Set(chosen.Row1+r,chosen.Col1+c,v);}}
    });
    public void Press(SheetKey key)
    {
        Did.Add(key.ToString());
        switch(key){
            case SheetKey.Last:chosen=new(Rows,Cols,Rows,Cols);break;
            case SheetKey.Delete:Change(()=>{for(int r=chosen.Row1;r<=chosen.Row2;r++)for(int c=chosen.Col1;c<=chosen.Col2;c++)In.Remove((r,c));});break;
            case SheetKey.Fill:Change(()=>{for(int r=chosen.Row1+1;r<=chosen.Row2;r++)for(int c=chosen.Col1;c<=chosen.Col2;c++)Set(r,c,ExcelJobs.Shift(Raw(chosen.Row1,c),r-chosen.Row1));});break;
            case SheetKey.Undo when OtherSheetLast:Away=true;OtherSheetLast=false;break;
            case SheetKey.Redo when Away:Away=false;OtherSheetLast=true;break;
            case SheetKey.Undo:if(undo.Count>0){redo.Push(In);In=undo.Pop();chosen=new(1,1,1,1);if(HideOnUndo)Hidden.Add(2);}break;
            case SheetKey.Redo:if(redo.Count>0){undo.Push(In);In=redo.Pop();}break;
        }
    }
    public string Bar()=>Raw(chosen.Row1,chosen.Col1);
    sealed class Kept(Action end):IDisposable{public void Dispose()=>end();}
    public IDisposable Hold(){Held++;string was=Clipboard;return new Kept(()=>{Held--;Clipboard=was;});}
    internal string All(){int rows=In.Count==0?0:In.Keys.Max(k=>k.Item1),cols=In.Count==0?0:In.Keys.Max(k=>k.Item2);return string.Join(" / ",Enumerable.Range(1,rows).Select(r=>string.Join("|",Enumerable.Range(1,cols).Select(c=>Raw(r,c)))));}
}
namespace DrewOrbit{static class DirectTurns{internal static Func<string,string?>? StampOf=null;}}
