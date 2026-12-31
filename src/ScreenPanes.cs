using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Many windows show several columns side by side: a list of accounts, a table, an advert. Read straight across,
// the words of one end up in the rows of another, and a price gets the wrong name. So the columns are taken apart first.
// Columns whose rows line up belong together, as in a table. No Windows calls here.
internal static class ScreenPanes
{
    static double Middle(Rectangle r)=>r.Top+r.Height/2d;
    // The groups in reading order. Of two columns the wider one comes first, and Side marks the other.
    internal static List<(List<ScreenNotes.Piece> Pieces,bool Side)> Cut(List<ScreenNotes.Piece> pieces,Rectangle area){
        var result=new List<(List<ScreenNotes.Piece>,bool)>();
        Go(pieces,false,0);
        return result;
        void Go(List<ScreenNotes.Piece> set,bool side,int depth){
            if(set.Count==0)return;
            if(depth>6 || set.Count<6 || Best(set,area) is not {} cut){result.Add((set,side));return;}
            var left=set.Where(p=>cut.In(p) && p.Box.Right<=cut.X+1).ToList();
            var right=set.Where(p=>cut.In(p) && p.Box.Right>cut.X+1).ToList();
            var rest=set.Where(p=>!cut.In(p)).ToList();
            static int Wide(List<ScreenNotes.Piece> s)=>s.Max(p=>p.Box.Right)-s.Min(p=>p.Box.Left);
            bool rightFirst=Wide(right)>Wide(left);
            Go(rest.Where(p=>Middle(p.Box)<cut.Top).ToList(),side,depth+1);
            Go(rightFirst?right:left,side,depth+1);
            Go(rightFirst?left:right,true,depth+1);
            Go(rest.Where(p=>Middle(p.Box)>=cut.Top).ToList(),side,depth+1);
        }
    }
    readonly record struct Gutter(int X,double Top,double Bottom){internal bool In(ScreenNotes.Piece p)=>Middle(p.Box)>=Top && Middle(p.Box)<=Bottom;}
    static Gutter? Best(List<ScreenNotes.Piece> set,Rectangle area){
        (Gutter Cut,double Score)? best=null;var tables=Tables(set);
        foreach(int x in set.Select(p=>p.Box.Right).Distinct()){
            // What runs across ends the gap. Between two of those there can be a gap from top to bottom.
            var ends=new List<double>{area.Top-1};
            foreach(var p in set.Where(p=>p.Box.Left<x-1 && p.Box.Right>x+1).OrderBy(p=>p.Box.Top)){ends.Add(Middle(p.Box));}
            ends.Add(area.Bottom+1);
            for(int i=0;i+1<ends.Count;i++){
                if(ends[i+1]-ends[i]<area.Height*.15)continue;
                var band=set.Where(p=>Middle(p.Box)>ends[i] && Middle(p.Box)<ends[i+1]).ToArray();
                var left=band.Where(p=>p.Box.Right<=x+1).ToArray();var right=band.Where(p=>p.Box.Right>x+1).ToArray();
                if(left.Length<3 || right.Length<3 || right.Min(p=>p.Box.Left)-left.Max(p=>p.Box.Right)<10)continue;
                if(tables.Any(t=>x>=t.From && x<t.To && ends[i]<t.Bottom && ends[i+1]>t.Top))continue;
                if(OneList(left,right))continue;
                var a=Lines(left);var b=Lines(right);
                if(a.Length<3 || b.Length<3)continue;
                double top=Math.Max(a[0].Top,b[0].Top),bottom=Math.Min(a.Max(r=>r.Bottom),b.Max(r=>r.Bottom));
                if(bottom-top<area.Height*.15)continue;
                // Only where both columns are there can their rows line up.
                var seen=a.Where(r=>Middle(r)>=top-4 && Middle(r)<=bottom+4).ToArray();var other=b.Where(r=>Middle(r)>=top-4 && Middle(r)<=bottom+4).ToArray();
                if(seen.Length<2 || other.Length<2)continue;
                int fewer=Math.Min(seen.Length,other.Length);
                double level=seen.Count(r=>other.Any(o=>Math.Abs(Middle(o)-Middle(r))<=3))/(double)fewer;
                if(level>.55)continue;
                // Messages of two people take turns. They are one column, not two.
                double beside=(seen.Length<=other.Length?seen.Count(r=>other.Any(o=>o.Top<r.Bottom && o.Bottom>r.Top)):other.Count(r=>seen.Any(o=>o.Top<r.Bottom && o.Bottom>r.Top)))/(double)fewer;
                if(beside<.25)continue;
                // A column has an edge or a middle that its lines share. Loose words at the side don't.
                // A panel with several lists has more edges. Then its rows have to be clearly out of step with those beside it.
                double least=level<.35 && a.Length>=12?.3:.4;
                if(Shared(left)<least || Shared(right)<.4)continue;
                double score=(bottom-top)*(1-level);
                if(best==null || score>best.Value.Score+.5)best=(new(x,Math.Min(band.Min(p=>Middle(p.Box)),ends[i]+1),ends[i+1]-.01),score);
            }
        }
        return best?.Cut;
    }
    // A list with a date or a number at the far right of each line is one list, however wide the gap is. What stands further out,
    // such as a menu at the left, must not hide that.
    static bool OneList(ScreenNotes.Piece[] left,ScreenNotes.Piece[] right){
        var next=right.MinBy(p=>p.Box.Left)!;
        // The first piece on the right may be a button above the list.
        foreach(var edge in right.Where(p=>p.Kind=="Text" && p.Text.Length<=16 && p.Text.Any(char.IsDigit) && p.Box.Left<next.Box.Left+90).Take(12)){
            var values=right.Where(p=>(Math.Abs(p.Box.Left-edge.Box.Left)<=2 || Math.Abs(p.Box.Right-edge.Box.Right)<=2) && p.Kind=="Text" && p.Text.Length<=16 && p.Text.Any(char.IsDigit)).ToArray();
            if(values.Length<4)continue;
            // Beside each value the nearest words on its line. They begin below each other.
            var names=values.Select(v=>left.Where(n=>n.Kind=="Text" && Math.Abs(Middle(n.Box)-Middle(v.Box))<=3).MaxBy(n=>n.Box.Right)).OfType<ScreenNotes.Piece>().ToArray();
            if(names.Length>=values.Length*.8 && names.Any(o=>names.Count(n=>Math.Abs(n.Box.Left-o.Box.Left)<=4)>=Math.Max(4,values.Length*.8)))return true;
        }
        return false;
    }
    // A name on two lines beside a row of numbers is still the first column of a table, though no line of it is level with the row.
    // The headings tell: the first one stands above names, the others above cells, and each row of cells has a name beside it.
    internal static List<(int From,int To,double Top,double Bottom)> Tables(List<ScreenNotes.Piece> set){
        var found=new List<(int,int,double,double)>();
        var lines=new List<List<ScreenNotes.Piece>>();
        foreach(var p in set.OrderBy(p=>Middle(p.Box))){
            if(lines.Count>0 && Math.Abs(Middle(lines[^1][0].Box)-Middle(p.Box))<=5)lines[^1].Add(p);else lines.Add([p]);
        }
        for(int h=0;h<lines.Count;h++){
            var all=lines[h].OrderBy(p=>p.Box.Left).ToArray();
            for(int first=0;first+3<all.Length;first++){
                var heads=all[first..];
                if(heads.Take(4).Any(p=>p.Kind!="Text" || p.Text.Length is <2 or >24 || p.Text.Any(char.IsDigit)))continue;
                bool Cell(ScreenNotes.Piece p,ScreenNotes.Piece head)=>Math.Abs(p.Box.Left-head.Box.Left)<=14 || Math.Abs(p.Box.Right-head.Box.Right)<=14;
                var rows=lines.Skip(h+1).Where(l=>heads.Skip(1).Count(o=>l.Any(p=>Cell(p,o)))>=3).ToArray();
                if(rows.Length<3)continue;
                double pitch=(Middle(rows[^1][0].Box)-Middle(rows[0][0].Box))/(rows.Length-1);
                int named=rows.Count(l=>set.Any(p=>Math.Abs(p.Box.Left-heads[0].Box.Left)<=6 && Math.Abs(Middle(p.Box)-Middle(l[0].Box))<=Math.Min(pitch*.4,24)));
                if(named<rows.Length*.8)continue;
                found.Add((heads[0].Box.Left,heads[1].Box.Left,Middle(heads[0].Box)-1,rows[^1].Max(p=>p.Box.Bottom)));break;
            }
        }
        return found;
    }
    static double Shared(ScreenNotes.Piece[] set){
        var lines=Lines(set);
        return Math.Max(lines.Max(r=>lines.Count(o=>Math.Abs(o.Left-r.Left)<=8)),lines.Max(r=>lines.Count(o=>Math.Abs(o.Left+o.Width/2-r.Left-r.Width/2)<=8)))/(double)lines.Length;
    }
    // One box for each line of a column.
    static Rectangle[] Lines(ScreenNotes.Piece[] set){
        var rows=new List<Rectangle>();
        foreach(var p in set.OrderBy(p=>Middle(p.Box))){
            if(rows.Count>0 && Math.Abs(Middle(rows[^1])-Middle(p.Box))<=5)rows[^1]=Rectangle.Union(rows[^1],p.Box);
            else rows.Add(p.Box);
        }
        return rows.OrderBy(r=>r.Top).ToArray();
    }
}
