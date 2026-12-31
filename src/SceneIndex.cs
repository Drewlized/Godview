using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

[Flags] internal enum SceneRead{None=0,Text=1,Controls=2}
internal enum SceneMatch{Missing,Ambiguous,Unique,Stale}
internal readonly record struct SceneWord(string Text,Rectangle Box);
// Motion: the only unread parts were ones that never stop changing, such as a video.
internal readonly record struct SceneFind(SceneMatch Match,Rectangle Box,SceneRead Source,int Candidates,bool Motion);

// What is on every display now, in physical desktop pixels. A change removes
// what it touched and leaves a gap until that area is read again. A lookup
// that a gap could affect answers Stale, because one match would be a guess.
// Held in memory only. Names are never written anywhere.
internal sealed class SceneIndex(Func<string,string[]> names){
    const int MaxGaps=512,MaxBoxes=64;
    sealed record Control(string[] Names,string Kind,Rectangle Box);
    sealed record Line(SceneWord[] Words,Rectangle Box);
    sealed record Gap(Rectangle Box,long Version,long At,SceneRead Need);
    readonly object gate=new();
    readonly List<Control> controls=new();
    readonly List<Line> lines=new();
    List<Gap> gaps=new();
    Rectangle[] restless=[];
    long version,cleared;

    internal long Version{get{lock(gate)return version;}}
    internal (int Items,int Gaps) Count{get{lock(gate)return (controls.Count+lines.Count,gaps.Count);}}

    internal void Clear(){
        lock(gate){cleared=++version;controls.Clear();lines.Clear();gaps.Clear();restless=[];}
    }

    internal void Changed(IReadOnlyList<Rectangle> boxes,long nowMs){
        if(boxes.Count==0)return;
        // A capture waits for this. Read a little more rather than sort through many pieces.
        if(boxes.Count>MaxBoxes)boxes=[boxes.Aggregate(Rectangle.Union)];
        lock(gate){
            version++;
            var still=boxes.Where(b=>!Moving(b)).ToArray();
            // A blinking caret must not erase the field around it every second.
            // Lookups beside such motion carry the Motion mark instead.
            bool Hit(Rectangle r)=>still.Any(b=>b.IntersectsWith(r)) || still.Length<boxes.Count && boxes.Any(b=>b.IntersectsWith(r)) && Moving(r);
            // The unchanged part of a removed item has to be read again too.
            void Drop(Rectangle r,SceneRead kind){if(!boxes.Any(b=>b.Contains(r)))Open(new(r,version,nowMs,kind));}
            controls.RemoveAll(c=>{if(!Hit(c.Box))return false;Drop(c.Box,SceneRead.Controls);return true;});
            lines.RemoveAll(l=>{if(!Hit(l.Box))return false;Drop(l.Box,SceneRead.Text);return true;});
            foreach(var b in boxes)Open(new(b,version,nowMs,SceneRead.Text|SceneRead.Controls));
            if(gaps.Count>MaxGaps)
                gaps=gaps.GroupBy(g=>g.Need).Select(g=>new Gap(g.Select(x=>x.Box).Aggregate(Rectangle.Union),version,nowMs,g.Key)).ToList();
        }
    }
    void Open(Gap gap){
        if(gap.Box.IsEmpty)return;
        gaps.RemoveAll(g=>gap.Box.Contains(g.Box) && (g.Need&~gap.Need)==0);
        gaps.Add(gap);
    }

    internal void SetRestless(IEnumerable<Rectangle> boxes){
        var next=boxes.ToArray();
        lock(gate){if(!next.SequenceEqual(restless)){restless=next;version++;}}
    }

    // Oldest settled gap, joined with its neighbours. Empty when nothing is ready.
    internal Rectangle Next(SceneRead kind,Rectangle within,long nowMs,int quietMs){
        lock(gate){
            var ready=gaps.Where(g=>(g.Need&kind)!=0 && nowMs-g.At>=quietMs && !Moving(g.Box))
                .Select(g=>(Box:Rectangle.Intersect(g.Box,within),g.At)).Where(g=>!g.Box.IsEmpty).OrderBy(g=>g.At).Select(g=>g.Box).ToList();
            if(ready.Count==0)return Rectangle.Empty;
            var area=ready[0];
            long sum=Size(area);
            ready.RemoveAt(0);
            for(bool grew=true;grew;){
                grew=false;
                for(int i=ready.Count-1;i>=0;i--){
                    var joined=Rectangle.Union(area,ready[i]);
                    if(!Rectangle.Inflate(area,8,8).IntersectsWith(ready[i]) || Size(joined)>2*(sum+Size(ready[i])))continue;
                    sum+=Size(ready[i]);area=joined;ready.RemoveAt(i);grew=true;
                }
            }
            return area;
        }
    }

    // A read describes the moment it began. Anything that changed since stays a gap.
    internal void PublishControls(Rectangle area,long readVersion,IEnumerable<(string Name,string Kind,Rectangle Box)> found){
        // Names are prepared first, because a capture may be waiting for the lock.
        var ready=found.Select(f=>(Names:names(f.Name),f.Kind,f.Box)).ToArray();
        lock(gate){
            if(readVersion<cleared || readVersion>version)return;
            controls.RemoveAll(c=>area.IntersectsWith(c.Box));
            var seen=new HashSet<(string,string,Rectangle)>();
            foreach(var (own,kind,box) in ready){
                var visible=Rectangle.Intersect(box,area);
                if(visible.IsEmpty || Newer(visible,readVersion,SceneRead.Controls) || !seen.Add((string.Join('\n',own),kind,visible)))continue;
                controls.Add(new(own,kind,visible));
            }
            Close(area,readVersion,SceneRead.Controls);
        }
    }
    internal void PublishText(Rectangle area,long readVersion,IEnumerable<SceneWord[]> found){
        var ready=found.Select(words=>words.Select(w=>w with{Text=names(w.Text).FirstOrDefault()??""}).Where(w=>w.Text.Length>0 && !w.Box.IsEmpty).ToArray())
            .Where(words=>words.Length>0).Select(words=>new Line(words,words.Select(w=>w.Box).Aggregate(Rectangle.Union))).ToArray();
        lock(gate){
            if(readVersion<cleared || readVersion>version)return;
            var known=lines.ToArray();
            foreach(var line in ready){
                var box=line.Box;
                // Text outside the area was read only as context, and may be cut off.
                if(!area.IntersectsWith(box) || Newer(box,readVersion,SceneRead.Text))continue;
                if(known.Any(l=>{var both=Rectangle.Intersect(l.Box,box);return Size(both)*2>=Math.Min(Size(l.Box),Size(box));}))continue;
                lines.Add(line);
            }
            Close(area,readVersion,SceneRead.Text);
        }
    }
    bool Newer(Rectangle box,long readVersion,SceneRead kind)=>
        gaps.Any(g=>g.Version>readVersion && (g.Need&kind)!=0 && g.Box.IntersectsWith(box));
    void Close(Rectangle area,long readVersion,SceneRead kind){
        var next=new List<Gap>();
        foreach(var g in gaps){
            if(g.Version>readVersion || (g.Need&kind)==0 || !g.Box.IntersectsWith(area)){next.Add(g);continue;}
            foreach(var rest in Subtract(g.Box,area))next.Add(g with{Box=rest});
            if((g.Need&~kind)!=0)next.Add(g with{Box=Rectangle.Intersect(g.Box,area),Need=g.Need&~kind});
        }
        gaps=next;
    }

    // Label is already normalized. Owned says whether a point still belongs to the window being asked about.
    internal SceneFind Find(string label,Rectangle scope,Func<Point,bool> owned){
        if(label.Length==0)return new(SceneMatch.Missing,Rectangle.Empty,SceneRead.None,0,false);
        Rectangle[] hits;
        var source=SceneRead.Controls;
        bool unread,motion;
        lock(gate){
            var named=controls.Where(c=>scope.IntersectsWith(c.Box) && c.Names.Contains(label)).ToArray();
            // A list row and the one control inside it can share a name.
            hits=named.Where(o=>!(o.Kind is "ListItem" or "DataItem") || !named.Any(i=>i.Kind is "Button" or "Hyperlink" && o.Box.Contains(i.Box)))
                .Select(c=>c.Box).ToArray();
            if(hits.Length==0){
                source=SceneRead.Text;
                hits=lines.Where(l=>scope.IntersectsWith(l.Box)).SelectMany(l=>Phrases(l.Words,label)).ToArray();
            }
            var open=gaps.Where(g=>g.Box.IntersectsWith(scope)).ToArray();
            unread=open.Any(g=>!Moving(Rectangle.Intersect(g.Box,scope)));
            motion=open.Length>0 && !unread;
        }
        // Asks Windows, so it stays outside the lock.
        hits=hits.Where(b=>owned(Middle(b))).ToArray();
        if(hits.Length>1)return new(SceneMatch.Ambiguous,Rectangle.Empty,source,hits.Length,motion);
        if(unread)return new(SceneMatch.Stale,Rectangle.Empty,SceneRead.None,hits.Length,false);
        return hits.Length==1?new(SceneMatch.Unique,hits[0],source,1,motion):new(SceneMatch.Missing,Rectangle.Empty,SceneRead.None,0,motion);
    }
    static IEnumerable<Rectangle> Phrases(SceneWord[] words,string label){
        for(int start=0;start<words.Length;start++){
            string phrase="";
            for(int end=start;end<words.Length && phrase.Length<label.Length;end++){
                phrase=phrase.Length==0?words[end].Text:phrase+" "+words[end].Text;
                if(phrase!=label)continue;
                yield return words[start..(end+1)].Select(w=>w.Box).Aggregate(Rectangle.Union);
                break;
            }
        }
    }
    bool Moving(Rectangle box){
        if(restless.Length==0)return false;
        IEnumerable<Rectangle> left=[box];
        foreach(var r in restless)left=left.SelectMany(b=>Subtract(b,r)).ToArray();
        return !left.Any();
    }

    internal static Point Middle(Rectangle r)=>new(r.Left+r.Width/2,r.Top+r.Height/2);
    static long Size(Rectangle r)=>(long)r.Width*r.Height;
    internal static IEnumerable<Rectangle> Subtract(Rectangle from,Rectangle hole){
        var cut=Rectangle.Intersect(from,hole);
        if(cut.IsEmpty){yield return from;yield break;}
        if(cut.Top>from.Top)yield return Rectangle.FromLTRB(from.Left,from.Top,from.Right,cut.Top);
        if(cut.Bottom<from.Bottom)yield return Rectangle.FromLTRB(from.Left,cut.Bottom,from.Right,from.Bottom);
        if(cut.Left>from.Left)yield return Rectangle.FromLTRB(from.Left,cut.Top,cut.Left,cut.Bottom);
        if(cut.Right<from.Right)yield return Rectangle.FromLTRB(cut.Right,cut.Top,from.Right,cut.Bottom);
    }
}
