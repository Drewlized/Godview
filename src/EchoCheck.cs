using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DrewOrbit;

// Godview.exe --echo-check: tries on this PC, with the real microphone and loudspeakers, whether taking the PC's own sound
// out of the microphone helps, and how loud the person is against a video there. The person plays any video with talk, stays silent for 20 seconds, says "stop" four times and
// "open the calculator" twice and one longer request, and may put on headphones. About a minute and a half. Nothing runs from what is said.
// Sound and words stay in memory. Only counts and times go into echo-check.txt, next to the other checks.
internal static partial class EchoCheck
{
    internal static void Run(string folder)
    {
        var words=new TextBlock{FontSize=34,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White,TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new(30)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(words,System.Windows.Automation.AutomationLiveSetting.Assertive);
        var window=new Window{Title="GODVIEW sound check",Width=760,Height=430,Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Brushes.Black,Content=words};
        using var closed=new CancellationTokenSource();bool space=false,enter=false;
        window.KeyDown+=(_,e)=>{if(e.Key==Key.Space)space=true;if(e.Key==Key.Enter)enter=true;if(e.Key==Key.Escape)window.Close();};
        window.Closed+=(_,_)=>closed.Cancel();
        window.Loaded+=async (_,_)=>{
            Task Once()=>Try(folder,text=>words.Text=text,()=>{bool was=space;space=false;return was;},()=>{bool was=enter;enter=false;return was;},closed.Token);
            try{
                // The first load on a PC can take so long that Windows' microphone gives up. The second one is quick.
                try{await Once();}catch(TimeoutException) when(words.Text.StartsWith("Loading",StringComparison.Ordinal) || words.Text.StartsWith("Play any",StringComparison.Ordinal)){await Once();}
            }
            catch(OperationCanceledException){}
            catch(TimeoutException){words.FontSize=20;words.Text="The check could not finish, because the PC was too busy. Please start it again.";}
            catch(Exception e){words.FontSize=20;words.Text="The check could not finish.\n"+e.Message;}
        };
        new Application().Run(window);
    }
    static async Task Try(string folder,Action<string> show,Func<bool> space,Func<bool> enter,CancellationToken token)
    {
        show("Loading…");
        await Task.Run(Voice.LoadReader,token); // Not in the middle of the last part.
        using var voice=new Voice();AudioSetup.Restore(voice);voice.RemovePcSound=false;
        using var engine=await Task.Run(()=>new Streaming(),token);
        using var reader=await Task.Run(()=>new Streaming(),token); // The comparison has its own reader, on its own thread.
        using var run=CancellationTokenSource.CreateLinkedTokenSource(token);
        var room=new RoomSound();using var speakers=new Loudspeakers(room);
        var work=new System.Collections.Concurrent.BlockingCollection<(float[] Sound,EchoGuard.Stamp At,double Time,int Round)>();
        long begun=0;int round=0;Exception? broken=null;
        engine.Observe=block=>{
            // Between the parts and after the last one nothing is kept. An error here would close the microphone, and the report
            // would be lost.
            long start=Volatile.Read(ref begun);int now=Volatile.Read(ref round);if(start==0 || now==0)return;
            try{work.Add(((float[])block.Clone(),new(0,RoomSound.Moment),Stopwatch.GetElapsedTime(start).TotalSeconds,now));}
            catch(InvalidOperationException){} // The last packet of the last part.
        };
        using var first=new Compare(reader.decoder,new(voice.OutputReference,room,()=>speakers.Working,()=>speakers.Turns),sound=>Voice.FinalSpeech(sound,run.Token));
        using var second=new Compare(reader.decoder,new(voice.OutputReference,room,()=>speakers.Working,()=>speakers.Turns));
        var reading=Task.Run(()=>{
            try{foreach(var p in work.GetConsumingEnumerable(run.Token))if(p.Round==1)first.Push(p.Sound,p.At,p.Time);else if(p.Round==2)second.Push(p.Sound,p.At,p.Time+1000);}
            catch(OperationCanceledException){}catch(Exception e){broken=e;}
        },CancellationToken.None);
        var listening=engine.Listen(voice,(_,_,_)=>{},_=>{},run.Token);
        void Look(){token.ThrowIfCancellationRequested();if(broken!=null)throw broken;if(listening.IsFaulted)throw listening.Exception!.GetBaseException();}
        bool Plays()=>room.Heard(RoomSound.Moment,1500);
        try{
            show("Play any video with talk at your usual loudness, on your loudspeakers.\n\nThen come back to this window.");
            for(int calm=0;calm<30;){Look();calm=Plays()?calm+1:0;await Task.Delay(100,token);}
            Volatile.Write(ref begun,Stopwatch.GetTimestamp());Volatile.Write(ref round,1);
            for(double at=0;at<Length;at=Stopwatch.GetElapsedTime(begun).TotalSeconds){
                Look();if(!Plays() && at<Length-3)throw new IOException("The video stopped. Please start the check again.");
                int now=Array.FindIndex(Parts,p=>at>=p.From && at<p.To);
                show(now<0?"…":Parts[now].Show+$"\n\n{Math.Ceiling(Parts[now].To-at):0}");await Task.Delay(100,token);
            }
            Volatile.Write(ref round,0);
            bool? phones=null;
            show("Have headphones? Put them on, let the video play there, and press Enter.\n\nNo headphones: press Space.");
            space();enter();bool with=false;
            while(true){Look();if(space())break;if(enter()){with=true;break;}await Task.Delay(50,token);}
            if(with){
                Volatile.Write(ref begun,Stopwatch.GetTimestamp());Volatile.Write(ref round,2);
                for(int left=15;left>0;left--){Look();show($"Please stay silent.\n\n{left}");await Task.Delay(1000,token);}
                Volatile.Write(ref round,0);
            }
            work.CompleteAdding();await reading.WaitAsync(TimeSpan.FromSeconds(20),token);Look();first.End();
            if(with)phones=double.IsNaN(second.Proof);
            string report=first.Report(phones);Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"echo-check.txt"),report);
            show(report.Split('\n')[^1]+"\n\n"+string.Join("\n",report.Split('\n')[..4]));
        }finally{
            run.Cancel();try{await listening.WaitAsync(TimeSpan.FromSeconds(4));}catch(Exception e) when(e is OperationCanceledException or IOException or TimeoutException){}
            try{await reading.WaitAsync(TimeSpan.FromSeconds(4));}catch(TimeoutException){}
        }
    }
}
