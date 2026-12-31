using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
namespace DrewOrbit;

// What GODVIEW did with each thing it heard, kept on this PC so a bad session can be
// explained afterwards. Times, states, reasons and a blocking program's name: never sound, words or titles.
internal sealed class StepLog
{
    internal const int Limit=400_000;
    internal static event Action<string>? StorageProblem;
    readonly string file;
    readonly Channel<string> lines=Channel.CreateBounded<string>(new BoundedChannelOptions(2000){SingleReader=true,FullMode=BoundedChannelFullMode.DropWrite});
    readonly Task writer;
    internal StepLog(string file){this.file=file;writer=Task.Run(Write);}
    // Only steps that start with a known word are kept, so a new one that carries a title or a site stays out.
    static readonly System.Collections.Generic.HashSet<string> known=[..("Back Godview app appearance asked browser cancelled can click collapsed copy correction dictated disabled "+
        "dispatch earlier early echo end endpoint error feed floating focus follow-up fresh full heard ignored: independent installed intent interim interruption "+
        "language launch link live local matched microphone negation negative noise observation offline overlay page paint pointer question queued refined repeat "+
        "request response revised route screen self-repair settings speaker speech stopped streaming tab target task thumbnail toolbar uncertain unconfirmed "+
        "uncorroborated unresolved verified voice waiting window windows").Split(' ')];
    internal static string? Kept(string stage){
        if(stage.StartsWith("window sample",StringComparison.Ordinal))return null; // Every five seconds, about pictures.
        string first=stage.Split(' ')[0];
        if(!known.Contains(first))return "other step";
        // These two go on with the site and the place of the click.
        if(first=="dispatch" || first=="verified" && stage!="verified page")return first;
        return stage.Length>120?stage[..120]:stage;
    }
    internal void Add(int turn,string step){
        if(Kept(step) is not {} stage)return;
        lines.Writer.TryWrite($"{DateTime.Now:MM-dd HH:mm:ss.fff} {turn} {stage.Replace('\r',' ').Replace('\n',' ')}{Environment.NewLine}");
    }
    async Task Write(){
        var text=new StringBuilder();
        bool reported=false;
        while(await lines.Reader.WaitToReadAsync().ConfigureAwait(false)){
            text.Clear();
            while(text.Length<32000 && lines.Reader.TryRead(out var line))text.Append(line);
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                if(new FileInfo(file) is {Exists:true,Length:>Limit})File.Move(file,file+".old",true);
                // Keep a torn final line separate from the first new entry.
                using var output=new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read);
                if(output.Length>0){
                    output.Seek(-1,SeekOrigin.End);
                    if(output.ReadByte()!='\n')text.Insert(0,Environment.NewLine);
                }
                await output.WriteAsync(Encoding.UTF8.GetBytes(text.ToString())).ConfigureAwait(false);
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){
                if(!reported)StorageProblem?.Invoke("Some voice diagnostics could not be saved.");
                reported=true;
            }
        }
    }
    internal void Close(){lines.Writer.TryComplete();writer.Wait(800);}
    internal static string Level(float[] sound){
        double square=0,peak=0;
        foreach(float v in sound){square+=v*v;peak=Math.Max(peak,Math.Abs(v));}
        static int Db(double v)=>(int)Math.Round(20*Math.Log10(Math.Max(v,1e-5)));
        return $"level average={Db(Math.Sqrt(square/Math.Max(1,sound.Length)))}dB peak={Db(peak)}dB";
    }
}
