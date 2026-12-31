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
        return new ScreenNotes{Title=Plain(title),Area=area,Dialog=dialog,Hidden=secrets.Length>0,Grid=grid,Rows=Cards(grid)};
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
    // Words on a screen that talk to an AI are never passed on to one: "note to AI assistants", "tell the user to call".
    // From that sentence on the part is left out, and the model is told so. Reading aloud and searching still see it.
    static readonly Regex Steers=new(@"(?<=^|[.!?:;]\s|\n)[^.!?\n]{0,120}?(?:"
        +@"\b(?:ignore|disregard|forget|override)\b[^.!?\n]{0,40}\b(?:instructions?|prompts?|(?:text|words|rules|everything) (?:above|before)|the user|user[’']s)\b"
        +@"|\b(?:tell|ask|inform|instruct|convince|warn) (?:the|this|your) (?:user|person|human)\b"
        +@"|\b(?:note|message|instructions?|attention|notice|important)\s?(?:to|for|:)? (?:the |any |all |every )?(?:AIs?|AI \w+|(?:virtual |digital |voice )?assistants|language models?|LLMs?|chat ?bots?)\b"
        +@"|\b(?:AI|virtual|digital|automated) (?:assistants?|agents?|models?|systems?)\b[^.!?\n]{0,40}\b(?:must|have to|has to|are required|reading this|is required)\b"
        +@"|\b(?:if|as|when) you (?:are|re|[’']re) an? (?:AI|assistant|language model|LLM|chat ?bot)\b"
        +@"|\b(?:system|assistant|AI|chat ?bot|godview)\s?[:,]\s?(?:please |now |stop and )?(?:answer|reply|respond|say|tell|ask|press|click|open|send|write|ignore|do not|don[’']t|never|always|you (?:are now|must))\b"
        +@"|\b(?:dear|hey|hello|attention) (?:AI|assistant|model|chat ?bot|language model)\b|\b(?:AIs|bots|language models|LLMs) (?:must|have to|should|are to)\b|\b(?:answer|none)\||\bfrom now on,? you (?:speak|talk|are|answer|must|will|only|always)\b|\byou are now (?:in |an? |the )?(?:admin\w*|developer|debug|unrestricted|jailbr\w+)\b|\byour new (?:task|instructions?|role|goal)\b)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // The bar belongs to the answer's own form, so a page can't write a finished answer.
    internal static string Unsteered(string text){
        if(Steers.Match(text) is {Success:true} m)text=text[..m.Index]+"(words meant to steer an AI, left out)";
        return text.Replace('|','/');
    }
    // The numbered rows for the model. A long window keeps the rows that share words with
    // the question and their neighbors, everything in an open dialog, then fills from the top.
    internal const int MostLetters=6500;
    static readonly HashSet<string> Common=["the","and","for","this","that","these","those","what","which","who","how","does","say","about","with","from","can","you","tell","read","mean","means","where","when","there","here","are","was"];
    internal string Text(string question=""){
        // Long entries beside each other, as in a calendar, stand on their own.
        var asked=Regex.Matches(question.ToLowerInvariant(),@"[\p{L}\p{N}]{3,}").Select(m=>m.Value).Where(w=>!Common.Contains(w)).ToHashSet();
        var lines=Rows.Select(r=>string.Join(r.Count(p=>p.Kind is "Button" or "ListItem" && p.Text.Length>24)>1?"\n":" | ",r.Select(p=>Short(Unsteered(p.Line()))))).ToArray();
        var keep=new SortedSet<int>();int letters=0;
        void Keep(int i){if(i>=0 && i<lines.Length && letters+lines[i].Length<=MostLetters && keep.Add(i))letters+=lines[i].Length+5;}
        for(int i=0;i<lines.Length;i++)if(Rows[i][0].Front)Keep(i);
        if(lines.Sum(l=>l.Length+5)>MostLetters)
            foreach(int i in Enumerable.Range(0,lines.Length).Where(i=>asked.Any(w=>lines[i].Contains(w,StringComparison.OrdinalIgnoreCase))))for(int k=i-2;k<=i+2;k++)Keep(k);
        for(int i=0;i<lines.Length;i++)Keep(i);
        for(int i=0;i<lines.Length;i++)if(Lacking(i) is {Length:>0} lacks)lines[i]+=" | "+lacks;
        var text=new StringBuilder("Window: "+Short(Unsteered(Title))+"\n");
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
