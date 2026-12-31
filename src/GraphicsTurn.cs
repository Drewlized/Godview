using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// One model load, or one image, at a time on this PC. The lock is an open file, so
// a second copy of Godview waits too, and Windows frees it if the holder crashes.
internal sealed class GraphicsTurn:IDisposable{
    static readonly SemaphoreSlim here=new(1,1);
    internal static readonly string Shared=Path.Combine(Path.GetTempPath(),"godview-graphics.lock");
    FileStream? file;
    int done;
    GraphicsTurn(FileStream? file)=>this.file=file;
    internal static async Task<GraphicsTurn> Take(CancellationToken token,TimeSpan? patience=null,string? path=null){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(patience??TimeSpan.FromMinutes(4));
        bool entered=false;
        try{
            await here.WaitAsync(limit.Token).ConfigureAwait(false);entered=true;
            while(true){
                try{return new(new FileStream(path??Shared,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None));}
                catch(DirectoryNotFoundException){return new(null);}
                catch(UnauthorizedAccessException){return new(null);}
                catch(IOException){await Task.Delay(100,limit.Token).ConfigureAwait(false);}
            }
        }catch(OperationCanceledException){
            if(entered)here.Release();
            token.ThrowIfCancellationRequested();
            throw new IOException("Another AI model is still loading. Please try again in a minute.");
        }
    }
    public void Dispose(){
        if(Interlocked.Exchange(ref done,1)!=0)return;
        file?.Dispose();file=null;here.Release();
    }
}
