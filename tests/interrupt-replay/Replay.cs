using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace DrewOrbit;

// Test-only partial class. Never starts capture or dispatches a desktop command.
public partial class Popup
{
    async Task ReplayBlankEndpoints(){
        void Log(string line)=>File.AppendAllText("verification.txt",line+Environment.NewLine);
        try{
            if(!new[]{1,2,3,4,5,8,32}.Select(Voice.FinalDecoderThreads).SequenceEqual(new[]{1,2,2,2,5,5,5}))
                throw new Exception("Unexpected endpoint CPU policy");
            Log($"PRODUCTION_POLICY logical={Environment.ProcessorCount} threads={Voice.FinalDecoderThreads(Environment.ProcessorCount)}");
            var files=Directory.GetFiles(Path.Combine(AppContext.BaseDirectory,"clips"),"*.wav").Order().ToArray();
            if(files.Length!=36)throw new InvalidDataException("Missing replay clips");
            var elapsed=new List<double>();
            int falseStops=0,missed=0,requested=0;
            // Warm the same recognizer as Voice.Decode, outside the decision interval.
            await Task.Run(()=>Voice.FinalSpeech(new float[16000],CancellationToken.None));
            using var process=Process.GetCurrentProcess();
            var cpuStart=process.TotalProcessorTime;
            var wall=Stopwatch.StartNew();
            foreach(var file in files){
                string id=Path.GetFileNameWithoutExtension(file);
                bool shouldStop=id.StartsWith("halt-");
                if(shouldStop)requested++;
                using var wav=new WaveFileReader(file);
                if(wav.WaveFormat.SampleRate!=16000 || wav.WaveFormat.Channels!=1 ||
                   wav.WaveFormat.BitsPerSample!=16 || wav.Length is <2 or >120000)
                    throw new InvalidDataException("Unexpected PCM "+id);
                var bytes=new byte[(int)wav.Length];
                wav.ReadExactly(bytes);
                var samples=new float[bytes.Length/2+4000];
                for(int i=0;i<bytes.Length/2;i++)samples[i]=BitConverter.ToInt16(bytes,2*i)/32768f;
                using var owner=new CancellationTokenSource();
                session=owner;State(2,"Acting");
                pendingTurns.Enqueue(("fixture only",null,Now,phrase));
                decodeFailed=false;
                var clock=Stopwatch.StartNew();
                QueueSpeakerFinal("",samples,default,false,false);
                await speakerTail.WaitAsync(TimeSpan.FromSeconds(4));
                clock.Stop();
                bool canceled=owner.IsCancellationRequested;
                if(decodeFailed || speakerPending!=0 || (canceled?(session!=null || pendingTurns.Count!=0):
                   (session!=owner || pendingTurns.Count!=1)))throw new Exception("Unexpected pipeline state "+id);
                if(canceled && shouldStop)elapsed.Add(clock.Elapsed.TotalMilliseconds);
                if(!canceled && shouldStop)missed++;
                if(canceled && !shouldStop)falseStops++;
                Log($"REPLAY {id} canceled={canceled} endpoint_to_return_ms={clock.Elapsed.TotalMilliseconds:F1}");
                if(!canceled){ResetTurns();EndTurn();}
            }
            wall.Stop();
            process.Refresh();
            var cpu=process.TotalProcessorTime-cpuStart;
            Log($"RESOURCES logical={Environment.ProcessorCount} wall_ms={wall.Elapsed.TotalMilliseconds:F0} process_cpu_ms={cpu.TotalMilliseconds:F0} peak_working_set_mib={process.PeakWorkingSet64/1048576.0:F1}");
            elapsed.Sort();
            double p95=elapsed.Count==0?-1:elapsed[(int)Math.Ceiling(elapsed.Count*.95)-1];
            Log($"INTERRUPT requested={requested} canceled={elapsed.Count} missed={missed} controls={files.Length-requested} false_stops={falseStops} warm_success_p95_ms={p95:F1}");
            if(requested!=12 || falseStops!=0 || missed!=0)throw new Exception("Invalid fixture or unsafe cancellation result");
            Log("END REPLAY");
        }catch(Exception ex){Log("FAIL "+ex);}
    }
}
