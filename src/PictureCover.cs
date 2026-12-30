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
    static readonly TimeSpan Reading=TimeSpan.FromMilliseconds(1500),Judging=TimeSpan.FromSeconds(4);
    const string Question="\nUser question: ";
    /// <param name="ask">Asks the model a question in text: rules, then the sentences.</param>
    internal static async Task<string> Clean(string picture,string request,Func<string,string,CancellationToken,Task<string>> ask,CancellationToken token)
    {
        // Behind the text of several displays, only the question is the person's.
        if(request.LastIndexOf(Question,StringComparison.Ordinal) is >=0 and var at)request=request[(at+Question.Length)..];
        if(PictureOrders.AskedAbout(request))return picture;
        try{
            var look=await Within(Reading,ct=>Task.Run(()=>Read(picture,ct),ct),token).ConfigureAwait(false);
            var cover=look.Cover;
            if(look.Ask.Length>0)try{cover=look.After(await Within(Judging,ct=>ask(PictureOrders.Judge,look.Question,ct),token).ConfigureAwait(false));}
            catch(Exception)when(!token.IsCancellationRequested){} // Without an answer, the fixed wordings still count.
            return cover.Length==0?picture:await Task.Run(()=>Paint(picture,cover),token).ConfigureAwait(false);
        }catch(Exception)when(!token.IsCancellationRequested){return picture;} // No text reader, or too slow.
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
