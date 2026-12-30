using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Fetches one large file over several connections. The pieces are written to the
// partial file strictly in order, so that file is always a true beginning of the
// download. Any version of Godview can resume it, and the caller still checks the
// SHA-256 of the whole file afterwards.
internal sealed class FastTransfer(HttpClient http,string url,string name,long total)
{
    internal const long Smallest=24L*1024*1024; // Below this, one connection is as quick.
    internal int Connections=6;
    const long Memory=128L*1024*1024;
    internal int PieceBytes=2*1024*1024,LargestPiece=16*1024*1024;
    internal TimeSpan Stall=TimeSpan.FromSeconds(20),LongestPause=TimeSpan.FromSeconds(15);
    // A connection that stays away for about five minutes ends the transfer. Tries are
    // counted, not minutes, so a PC that slept for a night continues where it was.
    internal int Tries=25;

    sealed class NoRanges:Exception;
    sealed class Piece(long from,byte[] bytes){
        internal readonly long From=from;
        internal readonly byte[] Bytes=bytes;
        internal int Got;
        internal Task Work=Task.CompletedTask;
    }
    string address="";
    long received,busyUntil;
    int allowed;
    SemaphoreSlim lines=new(0);

    // False when the server cannot send parts of the file. Nothing was written then.
    internal async Task<bool> Run(string part,long offset,Action<long,bool> report,CancellationToken ct){
        address=url;allowed=Connections;lines=new(allowed);
        received=offset;
        long next=offset,written=offset,started=Environment.TickCount64;
        int size=PieceBytes;
        var ahead=new Queue<Piece>();var spare=new Stack<byte[]>();
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(ct);
        FileStream? target=null;
        try{
            // The first piece shows whether the server sends parts, before anything else starts.
            void Add(){
                int length=(int)Math.Min(size,total-next);
                var piece=new Piece(next,spare.TryPop(out var used) && used.Length==length?used:new byte[length]);
                next+=piece.Bytes.Length;ahead.Enqueue(piece);
                piece.Work=Fetch(piece,stop.Token);
            }
            Add();
            long moved=received,since=Environment.TickCount64;
            while(true){
                // Pieces that arrive early wait in memory for the one before them.
                while(target!=null && next<total && ahead.Count<Connections*3 && next-written<Memory)Add();
                if(!ahead.TryPeek(out var head))break;
                while(!head.Work.IsCompleted){
                    if(target==null && Volatile.Read(ref head.Got)>0)break;
                    await Task.WhenAny(head.Work,Task.Delay(150,ct)).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    long now=Interlocked.Read(ref received);
                    if(now!=moved){moved=now;since=Environment.TickCount64;}
                    report(now,Environment.TickCount64-since>5000);
                }
                if(target==null){
                    if(head.Work.IsFaulted)await head.Work.ConfigureAwait(false);
                    target=new FileStream(part,offset>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,1,FileOptions.Asynchronous|FileOptions.SequentialScan);
                    if(target.Length!=offset)throw new IOException("The partial model changed before the download resumed.");
                    if(!head.Work.IsCompleted)continue;
                }
                await head.Work.ConfigureAwait(false);
                await target.WriteAsync(head.Bytes,ct).ConfigureAwait(false);
                written+=head.Bytes.Length;
                spare.Push(ahead.Dequeue().Bytes);
                // Fast connections take larger pieces, so fewer requests are needed. A slow
                // one keeps small pieces, so little is lost when it is stopped.
                if(size<LargestPiece && Interlocked.Read(ref received)-offset>(Environment.TickCount64-started)*(size/250L))size=Math.Min(size*2,LargestPiece);
                report(Interlocked.Read(ref received),false);
            }
            await target!.FlushAsync(ct).ConfigureAwait(false);
            return written==total;
        }
        catch(NoRanges){return false;}
        finally{
            stop.Cancel();
            foreach(var piece in ahead)try{await piece.Work.ConfigureAwait(false);}catch(Exception){}
            // Keep what follows on without a gap.
            if(target!=null)try{
                foreach(var piece in ahead){
                    if(target.Length!=piece.From)break;
                    await target.WriteAsync(piece.Bytes.AsMemory(0,piece.Got),CancellationToken.None).ConfigureAwait(false);
                    if(piece.Got<piece.Bytes.Length)break;
                }
            }catch(IOException){}
            finally{await target.DisposeAsync().ConfigureAwait(false);}
            lines.Dispose();
        }
    }

    async Task Fetch(Piece piece,CancellationToken ct){
        await lines.WaitAsync(ct).ConfigureAwait(false);
        bool counted=true;
        try{
            int failed=0,refused=0;bool renew=false;
            while(piece.Got<piece.Bytes.Length){
                long before=Interlocked.Read(ref received);
                try{
                    long wait=Interlocked.Read(ref busyUntil)-Environment.TickCount64;
                    if(wait>0)await Task.Delay((int)Math.Min(wait,60_000),ct).ConfigureAwait(false);
                    await Read(piece,renew,ct).ConfigureAwait(false);
                    failed=0;renew=false;
                }
                catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
                catch(Exception e) when(e is HttpRequestException or IOException or OperationCanceledException){
                    renew=true; // The signed address behind the redirect can expire.
                    var code=(e as HttpRequestException)?.StatusCode;
                    // Asking again cannot change these, once the address was renewed.
                    if(code is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Gone && ++refused>2)throw;
                    if(Interlocked.Read(ref received)!=before)failed=0;
                    if(++failed>=Tries)throw e is OperationCanceledException?
                        new TimeoutException("Download stalled for "+name+". Check the connection and retry to resume.",e):e;
                    // A server that asks for less gets fewer connections.
                    if(code is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable && counted && Lower())counted=false;
                    await Task.Delay(TimeSpan.FromSeconds(Math.Min(Math.Pow(2,failed-1),LongestPause.TotalSeconds)),ct).ConfigureAwait(false);
                }
            }
        }finally{if(counted)try{lines.Release();}catch(ObjectDisposedException){}}
    }
    bool Lower(){
        while(true){
            int now=Volatile.Read(ref allowed);
            if(now<=1)return false;
            if(Interlocked.CompareExchange(ref allowed,now-1,now)==now)return true;
        }
    }

    async Task Read(Piece piece,bool renew,CancellationToken ct){
        using var stall=CancellationTokenSource.CreateLinkedTokenSource(ct);
        stall.CancelAfter(Stall);
        long from=piece.From+piece.Got,to=piece.From+piece.Bytes.Length-1;
        // One request per connection. Under HTTP/2 they would all share one.
        using var request=new HttpRequestMessage(HttpMethod.Get,renew?url:Volatile.Read(ref address)){Version=HttpVersion.Version11,VersionPolicy=HttpVersionPolicy.RequestVersionExact};
        request.Headers.UserAgent.ParseAdd("Godview/1.0");
        request.Headers.Range=new RangeHeaderValue(from,to);
        using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,stall.Token).ConfigureAwait(false);
        if(response.RequestMessage?.RequestUri is not {} final || final.Scheme!=Uri.UriSchemeHttps)
            throw new InvalidDataException("Model download redirected away from HTTPS.");
        if(response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable &&
           response.Headers.RetryAfter?.Delta is {} pause)
            Interlocked.Exchange(ref busyUntil,Environment.TickCount64+(long)Math.Min(pause.TotalMilliseconds,60_000));
        if(response.StatusCode==HttpStatusCode.OK || response.StatusCode==HttpStatusCode.RequestedRangeNotSatisfiable)
            throw new NoRanges();
        response.EnsureSuccessStatusCode();
        var range=response.Content.Headers.ContentRange;
        if(response.StatusCode!=HttpStatusCode.PartialContent || range==null || range.Unit!="bytes" ||
           range.From!=from || range.To!=to || range.Length!=total)
            throw new InvalidDataException("Server returned an invalid download range for "+name+".");
        Interlocked.Exchange(ref address,final.AbsoluteUri); // Later pieces skip the redirect.
        using var source=await response.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false);
        while(piece.Got<piece.Bytes.Length){
            stall.CancelAfter(Stall);
            int n=await source.ReadAsync(piece.Bytes.AsMemory(piece.Got),stall.Token).ConfigureAwait(false);
            if(n==0)throw new IOException($"Incomplete {name} download. Retry to resume.");
            Volatile.Write(ref piece.Got,piece.Got+n);
            Interlocked.Add(ref received,n);
        }
    }
}
