using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
namespace DrewOrbit;

// What GODVIEW did with each thing it heard, kept on this PC so a bad session can be
// explained afterwards. Times, states and reasons only: never sound, words or titles.
internal sealed class StepLog
{
    internal const int Limit=400_000;
    readonly string file;
    readonly Channel<string> lines=Channel.CreateBounded<string>(new BoundedChannelOptions(2000){SingleReader=true,FullMode=BoundedChannelFullMode.DropWrite});
    readonly Task writer;
    internal StepLog(string file){this.file=file;writer=Task.Run(Write);}
    internal void Add(int turn,string stage){
        if(stage.StartsWith("window sample",StringComparison.Ordinal))return; // Every five seconds, about pictures.
        if(stage.Length>120)stage=stage[..120];
        lines.Writer.TryWrite($"{DateTime.Now:MM-dd HH:mm:ss.fff} {turn} {stage.Replace('\r',' ').Replace('\n',' ')}{Environment.NewLine}");
    }
    async Task Write(){
        var text=new StringBuilder();
        while(await lines.Reader.WaitToReadAsync().ConfigureAwait(false)){
            text.Clear();
            while(text.Length<32000 && lines.Reader.TryRead(out var line))text.Append(line);
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                if(new FileInfo(file) is {Exists:true,Length:>Limit})File.Move(file,file+".old",true);
                await File.AppendAllTextAsync(file,text.ToString()).ConfigureAwait(false);
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){} // A log never stops the assistant.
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
