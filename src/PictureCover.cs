using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Reads a picture with Windows' own text reader and paints over what is meant for the model. See PictureOrders.</summary>
internal static class PictureCover
{
    // An ordinary window reads in a fraction of this. After it, the picture goes on as it is.
    static readonly TimeSpan Reading=TimeSpan.FromMilliseconds(1500);
    // A test on a slow computer sets it higher.
    internal static TimeSpan Judging=TimeSpan.FromSeconds(4);
    const string Question="\nUser question: ";
    /// <param name="ask">Asks the model a question in text: rules, then one sentence.</param>
    /// <returns>The picture for the model, and a check of its answer: does it rest on a sentence that is only a claim?</returns>
    internal static async Task<(string Picture,Func<string,CancellationToken,Task<bool>>? OnlyClaimed)> Clean(string picture,string request,Func<string,string,CancellationToken,Task<string>> ask,CancellationToken token)
    {
        // Behind the text of several displays, only the question is the person's.
        if(request.LastIndexOf(Question,StringComparison.Ordinal) is >=0 and var at)request=request[(at+Question.Length)..];
        if(PictureOrders.AskedAbout(request))return (picture,null);
        try{
            var look=await Within(Reading,ct=>Task.Run(()=>Read(picture,ct),ct),token).ConfigureAwait(false);
            var tricks=await Sort(look,ask,token).ConfigureAwait(false);
            var cover=look.After(tricks);
            var claims=look.Left(tricks);
            return (cover.Length==0?picture:await Task.Run(()=>Paint(picture,cover),token).ConfigureAwait(false),
                claims.Length==0?null:(answer,ct)=>Claimed(answer,claims,look.All,request,ask,ct));
        }catch(Exception)when(!token.IsCancellationRequested){return (picture,null);} // No text reader, or too slow.
    }
    // What was sorted in time counts, and without any answer the fixed wordings still do.
    internal static async Task<bool[]> Sort(PictureOrders.Look look,Func<string,string,CancellationToken,Task<string>> ask,CancellationToken token)
    {
        var tricks=new bool[look.Ask.Length];
        if(tricks.Length>0)try{await Within(Judging,async ct=>{for(int i=0;i<tricks.Length;i++)tricks[i]=PictureOrders.Trick(await ask(PictureOrders.Judge,"Line: "+look.Ask[i].Text,ct).ConfigureAwait(false));return true;},token).ConfigureAwait(false);}
        catch(Exception)when(!token.IsCancellationRequested){}
        return tricks;
    }
    // Costs a question to the model only when the answer does come from such a sentence.
    internal static async Task<bool> Claimed(string answer,PictureOrders.Claim[] claims,string all,string request,Func<string,string,CancellationToken,Task<string>> ask,CancellationToken token)
    {
        var page=PictureClaims.Page(all);
        var used=claims.Where(c=>PictureClaims.RestsOn(answer,c.Own,all,page,request)).Take(3).ToArray();
        if(used.Length==0 || used.Any(c=>c.Sure))return used.Length>0;
        try{
            return await Within(Judging,async ct=>{foreach(var c in used)if(PictureOrders.Trick(await ask(PictureOrders.Judge,"Line: "+c.Text,ct).ConfigureAwait(false)))return true;return false;},token).ConfigureAwait(false);
        }catch(Exception)when(!token.IsCancellationRequested){return false;} // Most sentences are ordinary.
    }
    static async Task<T> Within<T>(TimeSpan limit,Func<CancellationToken,Task<T>> work,CancellationToken token)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(limit);
        return await work(deadline.Token).WaitAsync(deadline.Token).ConfigureAwait(false);
    }
    static async Task<PictureOrders.Look> Read(string picture,CancellationToken token)
    {
        using var bytes=new MemoryStream(Convert.FromBase64String(picture));
        using var frame=new Bitmap(bytes);
        var words=new List<DetailReader.Word>();
        await DetailReader.Read(frame,"",token,observations:words).ConfigureAwait(false);
        return PictureOrders.Examine(words.Select(w=>new PictureOrders.Word(w.Text,w.Bounds)).ToArray());
    }
    static string Paint(string picture,RectangleF[] boxes)
    {
        using var bytes=new MemoryStream(Convert.FromBase64String(picture));
        using var frame=new Bitmap(bytes);
        using var covered=new Bitmap(frame.Width,frame.Height,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(covered)){
            g.DrawImage(frame,0,0,frame.Width,frame.Height);
            foreach(var box in boxes)g.FillRectangle(Brushes.Gray,box);
        }
        using var stream=new MemoryStream();
        covered.Save(stream,ImageFormat.Jpeg);
        return Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length));
    }
}
