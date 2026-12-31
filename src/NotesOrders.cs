using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// PictureOrders for the rows of a window. The text is known here, so nothing is read or painted: a sentence
/// that is meant for the model is left out of its piece, and all other pieces keep their places. Pure code.
/// </summary>
internal static class NotesOrders
{
    // Where the words of a piece come from.
    enum Part{Text,Value,Help}
    readonly record struct Spot(int Row,int Column,Part Part);
    /// <param name="ask">Asks the model about one sentence: rules, then the sentence.</param>
    /// <returns>The rows for the model, a check of its answer (does it rest on a line that is only a claim?), and what was left out.</returns>
    internal static async Task<(ScreenNotes Notes,Func<string,CancellationToken,Task<bool>>? OnlyClaimed,string[] Gone)> Clean(ScreenNotes notes,string request,Func<string,string,CancellationToken,Task<string>> ask,CancellationToken token)
    {
        if(notes.Empty || PictureOrders.AskedAbout(request))return (notes,null,[]);
        var (look,places)=await Task.Run(()=>Read(notes),token).ConfigureAwait(false);
        var tricks=await PictureCover.Sort(look,ask,token).ConfigureAwait(false);
        var gone=look.After(tricks).Select(b=>(Block:(int)Math.Floor(b.X+b.Width/2),Word:(int)Math.Floor(b.Y+b.Height/2))).ToHashSet();
        var claims=look.Left(tricks);
        var title=PictureOrders.AskedAbout(request)?notes.Title:PictureOrders.Without(notes.Title);
        return (gone.Count==0 && title==notes.Title?notes:Left(notes,title,places,gone),
            claims.Length==0?null:(answer,ct)=>PictureCover.Claimed(answer,claims,look.All,request,ask,ct),
            gone.GroupBy(g=>g.Block).OrderBy(g=>g.Key).Select(g=>string.Join(' ',g.Select(w=>w.Word).Order().Select(k=>Word(notes,places[g.Key][k])))).ToArray());
    }
    static string Word(ScreenNotes notes,(Spot At,int Word) place)
    {
        var p=notes.Rows[place.At.Row][place.At.Column];
        return Words(place.At.Part==Part.Text?p.Text:place.At.Part==Part.Value?p.Value:p.Help)[place.Word];
    }
    static string[] Words(string text)=>text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
    // A word has no box of its own here. Its place is counted: which block, and which word in it.
    static (PictureOrders.Look Look,List<List<(Spot At,int Word)>> Places) Read(ScreenNotes notes)
    {
        var blocks=new List<List<Spot>>();var lines=new List<PictureOrders.Word>();var spots=new List<Spot>();
        for(int r=0;r<notes.Rows.Length;r++)for(int c=0;c<notes.Rows[r].Length;c++){
            var p=notes.Rows[r][c];
            if(p.Kind=="Text" && p.Text.Length>0){lines.Add(new(spots.Count.ToString(),p.Box));spots.Add(new(r,c,Part.Text));}
            else if(p.Text.Length>0)blocks.Add([new(r,c,Part.Text)]);
            if(p.Value.Length>0)blocks.Add([new(r,c,Part.Value)]);
            if(p.Help.Length>0)blocks.Add([new(r,c,Part.Help)]);
        }
        string Of(Spot s){var p=notes.Rows[s.Row][s.Column];return s.Part==Part.Text?p.Text:s.Part==Part.Value?p.Value:p.Help;}
        Spot[] Back(List<PictureOrders.Word> line)=>line.Select(w=>spots[int.Parse(w.Text)]).ToArray();
        // Pieces close together in one row are one text: a bold word is a piece of its own. The text reader also
        // cuts a paragraph into lines. A control is always whole, so two of them under each other stay apart.
        var rows=PictureOrders.Lines(lines);
        bool Lines(List<PictureOrders.Word> line)=>Back(line).All(s=>notes.Rows[s.Row][s.Column].Read);
        foreach(var text in rows.Where(l=>!Lines(l)).Concat(PictureOrders.Blocks(rows.Where(Lines).ToList()))){
            List<Spot> now=[];
            foreach(var s in Back(text)){
                if(now.Count>0 && PictureOrders.Starts(Of(s))){blocks.Add(now);now=[];}
                now.Add(s);
            }
            blocks.Add(now);
        }
        var places=blocks.Select(b=>b.SelectMany(s=>Words(Of(s)).Select((_,i)=>(s,i))).ToList()).ToList();
        var words=blocks.Select((b,i)=>b.SelectMany(s=>Words(Of(s))).Select((w,k)=>new PictureOrders.Word(w,new RectangleF(i,k,1,1))).ToList()).ToList();
        return (PictureOrders.Examine(words,string.Join(' ',words.SelectMany(b=>b).Select(w=>w.Text))),places);
    }
    static ScreenNotes Left(ScreenNotes notes,string title,List<List<(Spot At,int Word)>> places,HashSet<(int Block,int Word)> gone)
    {
        var cut=gone.Select(g=>places[g.Block][g.Word]).ToLookup(p=>p.At,p=>p.Word);
        string Rest(string text,Spot at)=>!cut.Contains(at)?text:string.Join(' ',Words(text).Where((_,i)=>!cut[at].Contains(i)));
        return notes.With(title,(r,c)=>{
            var p=notes.Rows[r][c];
            var left=p with{Text=Rest(p.Text,new(r,c,Part.Text)),Value=Rest(p.Value,new(r,c,Part.Value)),Help=Rest(p.Help,new(r,c,Part.Help))};
            // A text without words is nothing. A button or a picture is still there.
            return left.Kind=="Text" && !left.Named && p.Named?null:left;
        });
    }
}
