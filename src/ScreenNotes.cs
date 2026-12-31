using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// What can be read in one window, as numbered rows from top to bottom. Built from the
// window's own controls first and from the text reader for the rest. It lives in memory
// for one question and is never written to a log or to disk.
internal sealed class ScreenNotes
{
    internal sealed record Control(string Kind,string Name,string Value,string Help,bool Secret,bool? On,bool Selected,Rectangle Box,bool Dialog=false);
    internal sealed record Word(string Text,Rectangle Box);
    internal sealed record Piece(string Kind,string Text,string Value,string State,string Help,Rectangle Box,bool Front=false,bool Side=false,int Pane=0,bool Read=false,bool Cell=false){
        internal bool Named=>Text.Length>0 || Value.Length>0;
        internal string Line(){
            var line=new StringBuilder();
            string what=Kind switch{
                "Button" or "SplitButton"=>State.Length>0 && State is "on" or "off"?"switch":"button","CheckBox"=>"checkbox","RadioButton"=>"option","TabItem"=>"tab","Edit"=>"box","ComboBox"=>"list box",
                "Image"=>"picture","MenuItem"=>"menu item","ProgressBar"=>"progress bar","Slider"=>"slider",_=>""};
            if(State is "on" or "off" && Text.Length>0)return $"{Text}: {State} ({what})"+(Help.Length>0?" - "+Help:"");
            if(what.Length>0)line.Append(State.Length>0?$"({what}, {State}) ":$"({what}) ");
            line.Append(Text.Length>0?Text:Value.Length>0?"":Kind=="Image"?"no description":Kind=="Edit"?"empty":"no name");
            if(Value.Length>0 && Value!=Text)line.Append(Text.Length>0?": ":"").Append(Value);
            if(what.Length==0 && State.Length>0)line.Append($" ({State})");
            if(Help.Length>0)line.Append(" - ").Append(Help);
            return line.ToString();
        }
    }
    internal required string Title {get;init;}
    internal required Rectangle Area {get;init;}
    internal required Piece[][] Rows {get;init;}
    // The same pieces as they stand beside each other, before cards are told apart. Comparing needs these.
    internal required Piece[][] Grid {get;init;}
    internal Rectangle? Dialog {get;private init;}
    internal bool Hidden {get;private init;}         // A password or a protected area was left out.
    internal bool Empty=>Rows.Length==0;
    internal IEnumerable<Piece> Pieces=>Rows.SelectMany(r=>r);

    static string Plain(string s)=>Regex.Replace(s,@"[\s\u200b\u00a0]+"," ").Trim();
    static long Size(Rectangle r)=>(long)Math.Max(0,r.Width)*Math.Max(0,r.Height);
    static double Within(Rectangle inner,Rectangle outer)=>Size(inner)==0?0:Size(Rectangle.Intersect(inner,outer))/(double)Size(inner);
    static readonly string[] Holders=["Button","SplitButton","Hyperlink","CheckBox","RadioButton","TabItem","ListItem","TreeItem","MenuItem","Edit","ComboBox"];

    internal static ScreenNotes Build(string title,Rectangle area,IEnumerable<Control> controls,IEnumerable<Word> words,IReadOnlyList<Rectangle>? black=null){
        var all=controls.Where(c=>Size(Rectangle.Intersect(c.Box,area))>0).ToArray();
        var secrets=all.Where(c=>c.Secret).Select(c=>c.Box).Concat(black??[]).ToArray();
        bool Kept(Rectangle box)=>!secrets.Any(s=>Within(box,s)>.5);
        Rectangle? dialog=all.Where(c=>c.Dialog && Size(c.Box)<Size(area)*.9).OrderBy(c=>Size(c.Box)).Select(c=>(Rectangle?)c.Box).FirstOrDefault();
        var pieces=new List<Piece>();
        var holders=all.Where(c=>!c.Secret && c.Name.Length>0 && Holders.Contains(c.Kind)).ToArray();
        var chosen=all.Where(c=>c.Selected && (c.Kind=="DataItem" || Plain(c.Name).Length==0)).Select(c=>c.Box).ToArray();
        foreach(var c in all){
            string name=Plain(c.Name),value=Plain(c.Value);
            if(c.Dialog)continue;
            if(c.Secret){pieces.Add(new("Edit",name,"hidden","","",c.Box));continue;}
            if(!Kept(c.Box))continue;
            // The window's own frame buttons say nothing about what is in it.
            if(c.Kind=="Button" && c.Box.Top<area.Top+48 && c.Box.Right>area.Right-190 && name is "Minimize" or "Maximize" or "Close" or "Restore")continue;
            if(c.Kind is "Group" or "Pane" or "DataItem" or "Window" or "Document" or "ToolBar" or "TitleBar" or "Separator" && name.Length==0)continue;
            if(c.Box.Bottom<area.Top+48 && name==Plain(title))continue;
            // A table row repeats the words of its cells.
            // A cell of a table with a button or a box in it is that button.
            if(c.Kind=="DataItem" && all.Any(t=>(t.Kind=="Text" || Holders.Contains(t.Kind) && Plain(t.Name)==name) && Within(t.Box,c.Box)>.8))continue;
            if(c.Kind=="Text"){
                if(name.Length==0 || name.Length<3 && !name.Any(char.IsLetterOrDigit))continue;
                // The words on a button are the button.
                if(holders.Any(h=>Within(c.Box,Rectangle.Inflate(h.Box,2,2))>.8 && (Plain(h.Name)+"\n"+Plain(h.Value)).Contains(name,StringComparison.OrdinalIgnoreCase)))continue;
            }
            if(name.Length==0 && value.Length==0 && c.Kind is not ("Button" or "Image" or "Edit" or "ComboBox"))continue;
            string state=c.On is bool on?on?"on":"off":"";
            if(c.Selected && name.Length>0 || c.Kind=="Text" && chosen.Any(r=>Within(c.Box,r)>.8))state=state.Length>0?state+", selected":"selected";
            // A name repeated as its own value or hint says it once.
            string help=Plain(c.Help);if(help.Equals(name,StringComparison.OrdinalIgnoreCase))help="";
            // A browser tells a plain cell as one piece, without the text in it.
            pieces.Add(new(c.Kind=="DataItem" && value.Length==0?"Text":c.Kind,name,value==name?"":value,state,help,c.Box,dialog is {} d && Within(c.Box,d)>.8,Cell:c.Kind=="DataItem"));
        }
        // Words already known, and the marks inside small buttons that a text reader takes for letters.
        var written=pieces.Where(p=>p.Named && p.Kind!="Image" || p.Kind=="Button" && p.Box.Height<70).Select(p=>Rectangle.Inflate(p.Box,3,3)).ToArray();
        // A label right beside its own switch is one thing.
        foreach(var s in pieces.Where(p=>p.State is "on" or "off" && p.Text.Length>0).ToArray())
            pieces.RemoveAll(t=>t.Kind=="Text" && t.Text==s.Text && Math.Abs(Middle(t.Box)-Middle(s.Box))<20);
        // The same words twice in the same place come from an element inside another.
        pieces=pieces.GroupBy(p=>(p.Text,p.Value,p.Box.Left/6,p.Box.Top/6)).Select(g=>g.OrderByDescending(p=>p.Kind!="Text").First()).ToList();
        foreach(var line in Lines(words.Where(w=>Kept(w.Box) && !written.Any(b=>Within(w.Box,b)>.6))))
            // Marks that a text reader makes out of icons are not words.
            if((line.Text.Count(char.IsLetterOrDigit)>=3 || line.Text.Any(char.IsDigit) || line.Text.Length==2 && line.Text.All(char.IsUpper)) && line.Text.Count(char.IsLetterOrDigit)*2>line.Text.Count(c=>!char.IsWhiteSpace(c)) && !(line.Box.Bottom<area.Top+48 && Plain(title).Contains(line.Text)))
                pieces.Add(new("Text",line.Text,"","","",line.Box,dialog is {} d && Within(line.Box,d)>.8,Read:true));
        var grid=Named(Arrange(Columns(Aside(pieces,area),area)));
        return new ScreenNotes{Title=Plain(title),Area=area,Dialog=dialog,Hidden=secrets.Length>0,Grid=grid,Rows=Cards(Month(grid))};
    }
    /// <summary>The same window without some words. Every other piece keeps its place.</summary>
    internal ScreenNotes With(string title,Func<int,int,Piece?> piece){
        // The rows before cards were made hold the same pieces, so they lose the same words.
        var now=new Dictionary<Piece,Piece?>(ReferenceEqualityComparer.Instance);
        for(int r=0;r<Rows.Length;r++)for(int c=0;c<Rows[r].Length;c++)now[Rows[r][c]]=piece(r,c);
        Piece[][] Left(Piece[][] rows)=>rows.Select(row=>row.Select(p=>now.TryGetValue(p,out var left)?left:p).OfType<Piece>().ToArray()).Where(row=>row.Length>0).ToArray();
        return new(){Title=title,Area=Area,Dialog=Dialog,Hidden=Hidden,Grid=Left(Grid),Rows=Left(Rows)};
    }
    static double Middle(Rectangle r)=>r.Top+r.Height/2d;
    // Words into lines, cut where a gap is too wide for a space.
    static IEnumerable<(string Text,Rectangle Box)> Lines(IEnumerable<Word> words){
        var open=new List<List<Word>>();
        foreach(var w in words.OrderBy(w=>w.Box.Left)){
            var row=open.Where(l=>{var last=l[^1].Box;double tall=Math.Max(last.Height,w.Box.Height);
                return Math.Abs(Middle(last)-Middle(w.Box))<tall*.45 && w.Box.Left-last.Right<tall*1.1 && w.Box.Left-last.Right>-tall;}).MinBy(l=>Math.Abs(Middle(l[^1].Box)-Middle(w.Box)));
            if(row==null)open.Add([w]);else row.Add(w);
        }
        return open.Select(l=>(string.Join(" ",l.Select(w=>w.Text)),l.Select(w=>w.Box).Aggregate(Rectangle.Union)));
    }
    // The list of places down the left side of many programs is not part of the rows beside it. Read across, its words
    // would end up in the middle of a message.
    static List<Piece> Aside(List<Piece> pieces,Rectangle area){
        var back=pieces.Where(p=>!p.Front).ToArray();
        var list=back.Where(p=>p.Kind is "Button" or "Hyperlink" or "ListItem" or "TabItem" or "TreeItem" or "RadioButton" && p.Text.Length>0 && p.Box.Left<area.Left+area.Width*.12 && p.Box.Right<area.Left+area.Width*.3).ToArray();
        if(list.Length<3)return pieces;
        int top=list.Min(p=>p.Box.Top),bottom=list.Max(p=>p.Box.Bottom),edge=list.Max(p=>p.Box.Right);
        var beside=back.Where(p=>!list.Contains(p) && p.Box.Bottom>top && p.Box.Top<bottom).ToArray();
        // Something runs across the edge, or the rows match and it is the first column of a table.
        if(beside.Length<2 || beside.Any(p=>p.Box.Left<edge && p.Box.Right>edge) || beside.Count(p=>p.Box.Left>=edge)<2 ||
            list.Count(p=>beside.Any(q=>q.Box.Left>=edge && Math.Abs(Middle(p.Box)-Middle(q.Box))<=2))>list.Length*.6)return pieces;
        return pieces.Select(p=>!p.Front && p.Box.Right<=edge && p.Box.Bottom>top && p.Box.Top<bottom?p with{Side=true}:p).ToList();
    }
    // Every column gets its own rows. A message box in front is taken apart on its own.
    static List<Piece> Columns(List<Piece> pieces,Rectangle area){
        var result=new List<Piece>();int pane=0;
        foreach(var group in pieces.GroupBy(p=>(p.Front,p.Side)).OrderBy(g=>g.Key.Front?0:1).ThenBy(g=>g.Key.Side?1:0))
            foreach(var (part,side) in ScreenPanes.Cut(group.ToList(),group.Key.Front?group.Select(p=>p.Box).Aggregate(Rectangle.Union):area)){
                result.AddRange(part.Select(p=>p with{Pane=pane,Side=p.Side || side}));pane++;
            }
        return result;
    }
    static Piece[][] Arrange(List<Piece> pieces){
        var rows=new List<List<Piece>>();
        foreach(var p in pieces.OrderBy(p=>p.Pane).ThenBy(p=>Middle(p.Box)).ThenBy(p=>p.Box.Left)){
            var row=rows.Count==0?null:rows[^1];
            if(row!=null && row[0].Pane==p.Pane && Math.Abs(Middle(row[0].Box)-Middle(p.Box))<=Math.Max(5,Math.Min(row[0].Box.Height,p.Box.Height)*.4))row.Add(p);
            else rows.Add([p]);
        }
        return rows.Select(r=>r.OrderBy(p=>p.Box.Left).ToArray()).ToArray();
    }
    // A name on two lines in the first column stands above and below the middle of its row. Both lines belong to that row.
    static Piece[][] Named(Piece[][] rows){
        var tables=rows.GroupBy(r=>r[0].Pane).SelectMany(g=>ScreenPanes.Tables(g.SelectMany(r=>r).ToList()).Select(t=>(Pane:g.Key,t.From,t.To,t.Top,t.Bottom))).ToArray();
        if(tables.Length==0)return rows;
        var result=rows.Select(r=>r.ToList()).ToList();
        foreach(var t in tables){
            bool Inside(List<Piece> r)=>r[0].Pane==t.Pane && Middle(r[0].Box)>t.Top+2 && Middle(r[0].Box)<=t.Bottom+30;
            var cells=result.Where(r=>Inside(r) && r.Count(p=>p.Box.Left>=t.To-14)>=2 && Middle(r[0].Box)<=t.Bottom).ToArray();
            foreach(var name in result.Where(r=>Inside(r) && !cells.Contains(r) && r.All(p=>p.Kind is "Text" or "Hyperlink" && Math.Abs(p.Box.Left-t.From)<=14)).ToArray()){
                var row=cells.MinBy(r=>Math.Abs(Middle(r[^1].Box)-Middle(name[0].Box)));
                if(row==null || Math.Abs(Middle(row[^1].Box)-Middle(name[0].Box))>26)continue;
                // In reading order: the upper line of the name, the lower one, then the cells.
                int at=row.FindIndex(p=>p.Box.Left>=t.To-14 || Middle(p.Box)>Middle(name[0].Box));
                row.InsertRange(at<0?row.Count:at,name);result.Remove(name);
            }
        }
        return result.Select(r=>r.ToArray()).ToArray();
    }
    // Small cards side by side: a name, and below it what belongs to it. Read across, a line that one card lacks
    // would move to its neighbor. Lines this close together are cards. A table gives its rows more room.
    static Piece[][] Cards(Piece[][] rows){
        var result=new List<Piece[]>();
        for(int i=0;i<rows.Length;){
            if(Blocks(rows,i,out int after) is {} blocks){result.AddRange(blocks);i=after;continue;}
            if(Beside(rows,i,out int under) is {} beside){result.AddRange(beside);i=under;continue;}
            if(Tiles(rows,i,out int below) is {} tiles){result.AddRange(tiles);i=below;continue;}
            var top=rows[i];int end=i+1;
            bool Fits(Piece[] row,Piece[] above)=>row[0].Pane==top[0].Pane && row[0].Front==top[0].Front && row.All(p=>p.Kind=="Text" && !p.Cell) &&
                row.Min(p=>p.Box.Top)-above.Max(p=>p.Box.Bottom)<=Math.Min(9,row.Min(p=>p.Box.Height)*.55) && row.Select(Column).ToArray() is var at && at.All(n=>n>=0) && at.Distinct().Count()==at.Length;
            int Column(Piece p)=>Array.FindIndex(top,t=>Math.Abs(t.Box.Left-p.Box.Left)<=5 || Math.Abs(t.Box.Left+t.Box.Right-p.Box.Left-p.Box.Right)<=8);
            if(top.Length is >1 and <9 && top.All(p=>p.Kind=="Text" && !p.Cell && p.Text.Any(char.IsLetter)))while(end<rows.Length && end-i<5 && Fits(rows[end],rows[end-1]))end++;
            // Whole lines on both sides read well as they are.
            bool cards=end-i>1 && rows.Skip(i+1).Take(end-i-1).Any(r=>r.Length<top.Length) && !(end<rows.Length && end-i==5 && Fits(rows[end],rows[end-1]));
            if(!cards){result.Add(top);i++;continue;}
            for(int c=0;c<top.Length;c++)result.Add(rows.Skip(i).Take(end-i).SelectMany(r=>r.Where(p=>Column(p)==c)).ToArray());
            i=end;
        }
        return result.ToArray();
    }
    static bool Figure(Piece p)=>p.Kind=="Text" && p.Text.Length<=16 && p.Text.Any(char.IsDigit) && p.Text.Count(char.IsLetter)<=3;
    // A month: seven columns, and in each week the numbers of the days with what happens right below. Each day becomes a row of its own.
    static Piece[][] Month(Piece[][] rows){
        static bool Day(Piece p)=>p.Kind is "Text" or "Button" or "Hyperlink" && Regex.IsMatch(p.Text,@"^(?:[1-9]|[12]\d|3[01])$");
        // The days of a week follow each other. An event may stand level with them.
        Piece[] Week(Piece[] r)=>r.Where(Day).OrderBy(p=>p.Box.Left).ToArray() is {Length:7} d && r.Length<=12 && d.Zip(d.Skip(1)).All(x=>int.Parse(x.Second.Text)==int.Parse(x.First.Text)+1 || x.Second.Text=="1" && int.Parse(x.First.Text)>=28) ?d:[];
        var weeks=Enumerable.Range(0,rows.Length).Where(i=>Week(rows[i]).Length==7).ToArray();
        if(weeks.Length<3 || weeks.Skip(1).Any(i=>rows[i][0].Pane!=rows[weeks[0]][0].Pane))return rows;
        var result=rows.Take(weeks[0]).ToList();double high=weeks.Zip(weeks.Skip(1)).Average(x=>rows[x.Second][0].Box.Top-rows[x.First][0].Box.Top);
        // A week that wasn't recognized would give its entries to the week above. And a small month to pick a date from has no entries.
        if(weeks.Zip(weeks.Skip(1)).Any(x=>Math.Abs(rows[x.Second][0].Box.Top-rows[x.First][0].Box.Top-high)>high*.35))return rows;
        // A list beside a small month isn't in the month.
        int from=rows[weeks[0]].Where(Day).Min(p=>p.Box.Left),last=rows[weeks[0]].Where(Day).Max(p=>p.Box.Left);double wide=(last-from)/6d;
        if(rows.Skip(weeks[0]).Take(weeks[^1]-weeks[0]+1).SelectMany(r=>r).Any(p=>p.Box.Left>last+wide || p.Box.Right<from-wide/2))return rows;
        // Where a cell begins. The numbers of one digit and those of two tell whether they stand at the left, in the middle or at the
        // right of their cell. The entries have to begin where that says. If they don't, the month stays as it was: a wrong day is
        // worse than no answer.
        var columns=Enumerable.Range(0,7).Select(c=>weeks.Select(w=>Week(rows[w])[c].Box).ToArray()).ToArray();
        double Spread(Func<Rectangle,double> at)=>columns.Average(c=>c.Max(at)-c.Min(at));
        double left=Spread(b=>b.Left),middle=Spread(b=>b.Left+b.Width/2d),right=Spread(b=>b.Right),least=Math.Min(left,Math.Min(middle,right));
        var one=columns[0][0];bool flush=left<=least+1.5;
        double start=flush?one.Left-wide*.08:middle<=least+1.5?one.Left+one.Width/2d-wide/2:one.Right-wide*.96;
        double Into(Piece p)=>(p.Box.Left-start)/wide;
        var below=weeks.SelectMany((w,k)=>rows.Skip(w).Take((k+1<weeks.Length?weeks[k+1]:rows.Length)-w).Where(r=>r[0].Pane==rows[w][0].Pane && r[0].Box.Top<rows[w][0].Box.Top+high-4).SelectMany(r=>r).Where(p=>!Day(p) && p.Text.Any(char.IsLetter))).ToArray();
        if(below.Length==0 || below.Count(p=>Into(p)-Math.Floor(Into(p)+.02) is var f && f<=(flush?.14:.2))<below.Length*.8)return rows;
        int entries=0;
        for(int w=0;w<weeks.Length;w++){
            var days=Week(rows[weeks[w]]);int next=w+1<weeks.Length?weeks[w+1]:rows.Length;double pitch=(days[6].Box.Left-days[0].Box.Left)/6d;
            var cells=days.Select(d=>new List<Piece>{d}).ToArray();var after=new List<Piece[]>();
            for(int i=weeks[w];i<next;i++){
                bool inside=rows[i][0].Pane==days[0].Pane && rows[i][0].Box.Top<days[0].Box.Top+high-4;
                if(!inside){after.Add(rows[i]);continue;}
                foreach(var p in rows[i].Where(p=>!days.Contains(p)))
                    cells[Math.Clamp((int)Math.Floor(Into(p)+.02),0,6)].Add(p);
            }
            entries+=cells.Count(c=>c.Skip(1).Any(p=>p.Text.Any(char.IsLetter)));
            result.AddRange(cells.Select(c=>c.ToArray()));result.AddRange(after);
        }
        return entries>1?result.ToArray():rows;
    }
    static bool Mark(Piece p)=>p.Kind=="Image" && !p.Named;
    // Whole cards side by side, such as people with their numbers: the same arrangement again and again at the same distance.
    // Read across, nobody can tell whose number it is. Each card becomes one row.
    static Piece[][]? Blocks(Piece[][] rows,int i,out int end){
        end=i+1;
        Piece[] Real(int r)=>rows[r].Where(p=>!Mark(p)).OrderBy(p=>p.Box.Left).ToArray();
        // In how many parts of the same build this row falls, and how far apart they stand.
        (int Parts,int Each,double Pitch)? Build(Piece[] r,int parts=0){
            for(int k=Math.Min(6,r.Length);k>1;k--){
                if(parts>0 && k!=parts || r.Length%k!=0)continue;
                int each=r.Length/k;double pitch=0;bool fits=true;
                double[] Far(Piece a,Piece b)=>[b.Box.Left-a.Box.Left,(b.Box.Left+b.Box.Right-a.Box.Left-a.Box.Right)/2d,b.Box.Right-a.Box.Right];
                // The first pieces give the distance, and all others have to keep it by an edge or by their middle.
                foreach(double p in Far(r[0],r[each])){
                    fits=p>=150;
                    for(int c=0;c+1<k && fits;c++)for(int e=0;e<each && fits;e++)
                        // Behind a longer number the next word stands further right. With three cards their beginnings are proof enough.
                        fits=Far(r[c*each+e],r[(c+1)*each+e]).Any(f=>Math.Abs(f-p)<=5) || k>2 && e>0 && r[c*each+e].Box.Right-r[c*each].Box.Left<p && r[(c+1)*each+e].Box.Right-r[(c+1)*each].Box.Left<p;
                    if(fits){pitch=p;break;}
                }
                if(fits)return (k,each,pitch);
            }
            return null;
        }
        var first=Real(i);
        if(first.Length is <2 or >18 || Build(first) is not {} build)return null;
        int parts=build.Parts,strict=1,rich=build.Each>1?1:0;var edges=new int[parts-1];
        var lefts=Enumerable.Range(1,parts-1).Select(c=>first[c*build.Each].Box.Left).ToArray();var rights=Enumerable.Range(0,parts-1).Select(c=>first[(c+1)*build.Each-1].Box.Right).ToArray();
        double most=0;var each=new List<int>{build.Each};
        for(;end<rows.Length && end-i<14;end++){
            var r=Real(end);var above=rows[end-1];
            if(rows[end][0].Pane!=rows[i][0].Pane || rows[end][0].Front!=rows[i][0].Front)break;
            if(r.Length==0)continue;
            double gap=rows[end].Min(p=>p.Box.Top)-above.Max(p=>p.Box.Bottom);
            var here=Build(r,parts);
            if(gap>90 || end-i>1 && here is {} again && again.Each==build.Each && gap>=24 && gap>most*1.35)break;
            if(here is {} found && Math.Abs(found.Pitch-build.Pitch)<=6){
                strict++;
                // A card has each kind of line once, except for numbers right above their names. A line that comes again is a table or a list.
                if(found.Each>1){rich++;if(each.Contains(found.Each) && !(each[^1]==found.Each && each.Count(n=>n==found.Each)==1 && r.All(Figure)!=Real(end-1).All(Figure)))return null;}
                each.Add(found.Each);
                for(int c=0;c<parts-1;c++){lefts[c]=Math.Min(lefts[c],r[(c+1)*found.Each].Box.Left);rights[c]=Math.Max(rights[c],r[(c+1)*found.Each-1].Box.Right);}
            }
            else if(r.Length>parts*3 || r.Any(p=>p.Box.Width>build.Pitch))break;
            most=Math.Max(most,gap);
        }
        // Two lines are enough when one is all numbers and the other all names.
        bool two=end-i>=2 && strict>=2 && rich==1 && (Real(i).All(Figure) && !Real(i+1).Any(Figure) || Real(i+1).All(Figure) && !Real(i).Any(Figure));
        if(rich==0 || !two && (strict<3 || end-i<3))return null;
        for(int c=0;c<parts-1;c++){if(lefts[c]<=rights[c])return null;edges[c]=(lefts[c]+rights[c])/2;}
        var lines=rows[i..end];
        if(lines.SelectMany(l=>l).Any(p=>edges.Any(e=>p.Box.Left<e-6 && p.Box.Right>e+6)))return null;
        int In(Piece p)=>edges.Count(e=>p.Box.Left+p.Box.Right>e*2);
        return Enumerable.Range(0,parts).Select(c=>{
            var card=new List<Piece>();
            for(int l=0;l<lines.Length;l++){
                var part=lines[l].Where(p=>In(p)==c).ToArray();
                // Numbers over their names: each name first, then its number. With names above them, too, nobody knows which ones they are.
                bool headed=l>0 && lines[l-1].Where(p=>In(p)==c).ToArray() is var over && over.Length==part.Length && over.All(p=>p.Kind=="Text" && !Figure(p));
                if(!headed && l+1<lines.Length && part.Length>1 && part.All(Figure) && lines[l+1].Where(p=>In(p)==c).ToArray() is var names && names.Length==part.Length && names.All(p=>p.Kind=="Text" && !Figure(p))){
                    card.AddRange(names.Zip(part).SelectMany(x=>new[]{x.First,x.Second}));l++;continue;
                }
                card.AddRange(part);
            }
            return card.ToArray();
        }).Where(r=>r.Length>0).ToArray();
    }
    // Small cards side by side. Either each has a picture beside its two lines, or each has a name with a choice beside it and its number
    // right below. The number may have its change beside it, and not every one does.
    static Piece[][]? Beside(Piece[][] rows,int i,out int end){
        end=i+1;
        static Piece[] Real(Piece[] r)=>r.Where(p=>!Mark(p)).OrderBy(p=>p.Box.Left).ToArray();
        static bool Even(double[] at)=>at.Length>2 && at.Zip(at.Skip(1)).Select(x=>x.Second-x.First).ToArray() is var d && d.All(x=>x>=120 && Math.Abs(x-d[0])<=5);
        static int Gap(Piece[] a,Piece[] b)=>b.Min(p=>p.Box.Top)-a.Max(p=>p.Box.Bottom);
        var top=Real(rows[i]);
        if(top.Length is <3 or >12 || top.Any(p=>p.Kind is not ("Text" or "Hyperlink" or "Button")))return null;
        // What stands left of the cards, such as a menu, stays a row of its own.
        for(int skip=0;skip<2 && top.Length-skip>2;skip++){
            var first=top[skip..];
            if(first.Length<=6 && Even(first.Select(p=>(double)p.Box.Left).ToArray())){
                int j=i+1;
                while(j<rows.Length && j-i<4 && (Real(rows[j]).Length==0 || Real(rows[j]) is [{Text.Length:<3}]))j++;
                if(j>=rows.Length || rows[j][0].Pane!=rows[i][0].Pane)continue;
                var low=Real(rows[j]);
                if(low.Length!=first.Length || Gap(first,low) is <-2 or >14 || !low.Zip(first).All(x=>Math.Abs(x.First.Box.Left-x.Second.Box.Left)<=5))continue;
                // The picture is as high as both lines. That is what makes a card of them, and not two rows of a table.
                var marks=rows.Skip(Math.Max(0,i-1)).Take(j-i+3).SelectMany(r=>r).Where(Mark).ToArray();
                if(!first.Zip(low).All(x=>marks.Any(m=>m.Box.Right<=x.First.Box.Left+2 && x.First.Box.Left-m.Box.Right<40 && m.Box.Top<=x.First.Box.Top+x.First.Box.Height/2 && m.Box.Bottom>=x.Second.Box.Top+x.Second.Box.Height/2)))continue;
                end=j+1;
                return [..skip>0?new[]{top[..skip]}:[],..first.Zip(low).Select(x=>new[]{x.First,x.Second}),..rows[(i+1)..j].Select(Real).Where(r=>r.Length>0)];
            }
        }
        if(top.Length%2!=0 || top.Length<6 || i+1>=rows.Length || rows[i+1][0].Pane!=rows[i][0].Pane)return null;
        var names=top.Where((_,k)=>k%2==0).ToArray();var next=Real(rows[i+1]);
        if(!Even(names.Select(p=>(double)p.Box.Left).ToArray()) || names.Any(Figure) || next.Length==0 || Gap(top,next) is <-6 or >20 || next.Length<names.Length || next.Length>names.Length*2)return null;
        // The same choice in each, such as "Last 7 days".
        if(top.Where((_,k)=>k%2==1).Select(p=>p.Text).Distinct().Count()!=1)return null;
        int In(Piece p)=>Math.Max(0,names.Count(n=>n.Box.Left<=p.Box.Left+5)-1);
        if(!names.All(n=>next.Any(p=>Figure(p) && Math.Abs(p.Box.Left-n.Box.Left)<=5)) || next.Any(p=>!Figure(p)))return null;
        var cards=names.Select((n,k)=>new List<Piece>{n,top[k*2+1]}).ToArray();
        foreach(var p in next)cards[In(p)].Add(p);
        double pitch=names[1].Box.Left-names[0].Box.Left;
        for(end=i+2;end<rows.Length && end-i<6;end++){
            var r=Real(rows[end]);
            if(rows[end][0].Pane!=rows[i][0].Pane || r.Length==0 || r.Length>=names.Length || Gap(rows[end-1],rows[end])>24 || r.Any(p=>p.Box.Width>pitch))break;
            foreach(var p in r)cards[In(p)].Add(p);
        }
        return cards.Select(c=>c.ToArray()).ToArray();
    }
    // Number tiles side by side, as on a dashboard: a name, its number right below or above, perhaps a remark. Read across,
    // the model has to count to know which number belongs to which name.
    static Piece[][]? Tiles(Piece[][] rows,int i,out int end){
        end=i+1;
        Piece[] Texts(Piece[] r)=>r.Where(p=>p.Kind=="Text").OrderBy(p=>p.Box.Left).ToArray();
        bool Line(Piece[] r)=>r[0].Pane==rows[i][0].Pane && r[0].Front==rows[i][0].Front && Texts(r).Length is >1 and <9 && r.All(p=>p.Kind=="ProgressBar" || p.Kind=="Text" && !p.Cell && p.Text.Length<=40);
        bool Number(Piece p)=>p.Text.Length<=16 && p.Text.Any(char.IsDigit) && p.Text.Count(char.IsLetter)<=3;
        // One price of several can be a word: "Custom", "Free".
        bool Numbers(Piece[] r)=>Texts(r) is var t && t.All(p=>Number(p) || p.Text.Length<=12 && !p.Text.Contains(' ')) && t.Count(Number)*2>t.Length;
        bool Same(Piece a,Piece b)=>Math.Abs(a.Box.Left-b.Box.Left)<=5 || Math.Abs(a.Box.Left+a.Box.Right-b.Box.Left-b.Box.Right)<=8;
        int Gap(Piece[] above,Piece[] below)=>below.Min(p=>p.Box.Top)-above.Max(p=>p.Box.Bottom);
        bool Near(Piece[] above,Piece[] below)=>below[0].Pane==above[0].Pane && Gap(above,below)<=Math.Min(22,Math.Max(above.Max(p=>p.Box.Height),below.Max(p=>p.Box.Height))*.6);
        if(!Line(rows[i]))return null;
        var top=Texts(rows[i]);
        while(end<rows.Length && end-i<6 && Near(rows[end-1],rows[end]) && Line(rows[end]) && Texts(rows[end]) is var t && t.Length==top.Length && t.Zip(top).All(x=>Same(x.First,x.Second)))end++;
        // One line of numbers, and nothing right below that belongs to it. Two such lines are a table.
        var lines=rows[i..end];
        if(lines.Length is <2 or >5 || lines.Count(Numbers)!=1 || end<rows.Length && Near(rows[end-1],rows[end]) || i>0 && Near(rows[i-1],rows[i]) && rows[i-1].Length>1)return null;
        if(Numbers(lines[0]))(lines[0],lines[1])=(lines[1],lines[0]);
        // What stands beside a number, as its bar, belongs to the tile it is in.
        return top.Select((n,k)=>lines.SelectMany(r=>r.Where(p=>p.Kind=="Text"?Texts(r)[k]==p:p.Box.Left>=n.Box.Left && (k+1==top.Length || p.Box.Left<top[k+1].Box.Left))).ToArray()).ToArray();
    }
    // The bar belongs to the answer's own form, so a page can't write a finished answer.
    static string Unbarred(string text)=>text.Replace('|','/');
    // The numbered rows for the model. A long window keeps the rows that share words with
    // the question and their neighbors, everything in an open dialog, then fills from the top.
    internal const int MostLetters=6500;
    static readonly HashSet<string> Common=["the","and","for","this","that","these","those","what","which","who","how","does","say","about","with","from","can","you","tell","read","mean","means","where","when","there","here","are","was"];
    internal string Text(string question=""){
        // Long entries beside each other, as in a calendar, stand on their own.
        var asked=Regex.Matches(question.ToLowerInvariant(),@"[\p{L}\p{N}]{3,}").Select(m=>m.Value).Where(w=>!Common.Contains(w)).ToHashSet();
        var lines=Rows.Select(r=>string.Join(r.Count(p=>p.Kind is "Button" or "ListItem" && p.Text.Length>24)>1?"\n":" | ",Told(r).Select(p=>Short(Unbarred(p.Line()))))).ToArray();
        var keep=new SortedSet<int>();int letters=0;
        void Keep(int i){if(i>=0 && i<lines.Length && letters+lines[i].Length<=MostLetters && keep.Add(i))letters+=lines[i].Length+5;}
        for(int i=0;i<lines.Length;i++)if(Rows[i][0].Front)Keep(i);
        if(lines.Sum(l=>l.Length+5)>MostLetters)
            foreach(int i in Enumerable.Range(0,lines.Length).Where(i=>asked.Any(w=>lines[i].Contains(w,StringComparison.OrdinalIgnoreCase))))for(int k=i-2;k<=i+2;k++)Keep(k);
        for(int i=0;i<lines.Length;i++)Keep(i);
        for(int i=0;i<lines.Length;i++)if(Lacking(i) is {Length:>0} lacks)lines[i]+=" | "+lacks;
        // One such row is a sum or a remark. Two or more are a timetable.
        var headed=Enumerable.Range(0,lines.Length).Select(i=>(i,said:Headed(i))).Where(x=>x.said!=null).ToArray();
        if(headed.Length>1)foreach(var (i,said) in headed)lines[i]=Short(said!);
        var text=new StringBuilder("Window: "+Short(Unbarred(Title))+"\n");
        bool? front=null;int pane=-1;bool side=false;
        foreach(int i in keep){
            if(Dialog!=null && front!=Rows[i][0].Front){front=Rows[i][0].Front;text.Append(front==true?"In front, a message box:\n":"Behind it:\n");}
            // A column at the side says so. Its words belong together and not to the rows beside it.
            if(Rows[i][0].Pane!=pane){if(pane>=0 && Rows[i][0].Side)text.Append("In a column beside it:\n");else if(side)text.Append("Below that:\n");pane=Rows[i][0].Pane;side=Rows[i][0].Side;}
            text.Append(lines[i]).Append('\n');
        }
        if(keep.Count<lines.Length)text.Append($"({lines.Length-keep.Count} more rows are not listed.)\n");
        if(Hidden)text.Append("(A hidden password or a protected part was left out on purpose.)\n");
        return text.ToString();
    }
    // A small picture without a name says nothing, and a page has dozens of them.
    static IEnumerable<Piece> Told(Piece[] row)=>row.Any(p=>!Mark(p))?row.Where(p=>!Mark(p) || p.Box.Height>=90):row;
    // An empty cell says so. Otherwise the value of the row above seems to fill it.
    string Lacking(int row){
        var cells=Rows[row];
        if(cells.Length<2 || cells.Any(p=>p.Kind is not ("Text" or "Button")) || cells.Count(p=>p.Kind=="Text")<2)return "";
        for(int h=row-1;h>=0 && h>=row-40 && Rows[h][0].Pane==cells[0].Pane;h--){
            // A wide gap ends the table.
            if(Rows[h+1].Min(p=>p.Box.Top)-Rows[h].Max(p=>p.Box.Bottom)>Rows[h+1].Max(p=>p.Box.Height)*2)return "";
            var heads=Rows[h];
            if(heads.Length<4 || heads.Length<=cells.Length || heads.Any(p=>p.Kind!="Text" || p.Text.Length>24 || p.Text.Any(char.IsDigit)))continue;
            // Only below headings that the other rows fill, and only one or two empty ones.
            bool Filled(Piece head,Piece[] r)=>r.Any(p=>p.Box.Left<NextLeft(head) && p.Box.Right>head.Box.Left+(p.Cell?8:-6)); // Whole cells touch each other.
            int NextLeft(Piece head)=>heads.Where(o=>o.Box.Left>head.Box.Left).Select(o=>o.Box.Left).DefaultIfEmpty(int.MaxValue).Min()-4;
            var body=Rows.Skip(h+1).TakeWhile(r=>r[0].Pane==cells[0].Pane).ToArray();
            var none=heads.Where(o=>!Filled(o,cells)).ToArray();
            if(none.Length==0 || none.Length>(heads.Length>5?2:1) || Math.Abs(cells[0].Box.Left-heads[0].Box.Left)>14)return "";
            none=none.Where(o=>body.Count(r=>r.Length>=heads.Length-2 && Filled(o,r))*2>body.Count(r=>r.Length>=heads.Length-2)).ToArray();
            return none.Length==0?"":"("+string.Join(", ",none.Select(o=>"no "+o.Text))+")";
        }
        return "";
    }
    // In a timetable many cells are empty. What is there says which heading it stands under, or it seems to belong to the wrong day.
    string? Headed(int row){
        var cells=Rows[row];
        if(cells.Length<2 || cells.Any(p=>p.Kind!="Text"))return null;
        for(int h=row-1;h>=0 && h>=row-40 && Rows[h][0].Pane==cells[0].Pane;h--){
            if(Rows[h+1].Min(p=>p.Box.Top)-Rows[h].Max(p=>p.Box.Bottom)>Rows[h+1].Max(p=>p.Box.Height)*2)return null;
            var heads=Rows[h];
            if(heads.Length<4 || heads.Any(p=>p.Kind!="Text" || p.Text.Length is <2 or >24 || p.Text.Any(char.IsDigit)))continue;
            int Under(Piece p)=>Array.FindIndex(heads,o=>Math.Abs(o.Box.Left-p.Box.Left)<=6 || Math.Abs(o.Box.Left+o.Box.Right-p.Box.Left-p.Box.Right)<=12);
            // The first cell names the row. It may stand below no heading at all.
            var at=cells.Select(Under).ToArray();
            if(at.Skip(1).Any(k=>k<0) || at.Skip(1).Distinct().Count()!=at.Length-1 || heads.Length-at.Count(k=>k>=0)<2 || at[0]>0)return null;
            return string.Join(" | ",cells.Select((p,k)=>k==0?Unbarred(p.Line()):Unbarred(heads[at[k]].Text+": "+p.Line())));
        }
        return null;
    }
    static string Short(string s)=>s.Length>600?s[..600]+"…":s;
    internal Piece? At(Point p)=>Pieces.Where(x=>x.Box.Contains(p)).OrderBy(x=>Size(x.Box)).FirstOrDefault()
        ??Pieces.Where(x=>Rectangle.Inflate(x.Box,6,6).Contains(p)).OrderBy(x=>Size(x.Box)).FirstOrDefault();
    static string Key(string s)=>" "+Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim()+" ";
    // What an answer talks about: the name it says first, or else the piece whose words it uses most.
    // Sure is false while a few more words could still change that.
    internal (Rectangle Box,string Label,bool Sure)? Place(string answer){
        string said=Key(answer);
        var all=Pieces.Where(p=>p.Text.Length>1 && p.Kind!="Image").ToArray();
        var named=all.Where(p=>p.Text.Length>3 && char.IsLetter(p.Text[0])).GroupBy(p=>p.Text).Where(g=>g.Count()==1).Select(g=>g.First())
            .Select(p=>(p,at:said.IndexOf(Key(p.Text),StringComparison.Ordinal))).Where(x=>x.at>=0).OrderBy(x=>x.at).ThenByDescending(x=>x.p.Text.Length).Select(x=>x.p).FirstOrDefault();
        static string[] Terms(string s)=>s.Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>w.Length>2 && !Common.Contains(w) || w.Any(char.IsDigit)).Distinct().ToArray();
        var words=Terms(said);
        // A message in front is what an answer about it means, not a word that also stands behind it.
        var best=all.Select(p=>(p,n:Terms(Key(p.Text+" "+p.Value)).Count(words.Contains)+(p.Front?.5:0))).Where(x=>x.n>=1).OrderByDescending(x=>x.n).ThenBy(x=>x.p.Text.Length).FirstOrDefault();
        if(named!=null && !(best.p is {Front:true} && !named.Front) && !(best.n>=4 && best.p!=named && Terms(Key(named.Text)).Length<2))return (named.Box,named.Text,true);
        return best.p==null?null:(best.p.Box,best.p.Text.Length<=40?best.p.Text:"",best.n>=3);
    }
}
