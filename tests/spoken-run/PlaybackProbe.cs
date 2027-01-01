using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace DrewOrbit;

public partial class Popup
{
    // Fixture-only constructor. No XAML, Loaded handler, tray or listening session.
    readonly struct ReplayOnly { }
    Popup(ReplayOnly _) { }

    internal static bool PlaybackProbe(StreamWriter log)
    {
        // No screen capture. Check that the compact model frame preserves
        // both sides of the image and leaves the original available to verify.
        using(var bitmap=new System.Drawing.Bitmap(1920,1080))
        using(var encoded=new MemoryStream()){
            using(var graphics=System.Drawing.Graphics.FromImage(bitmap)){
                graphics.Clear(System.Drawing.Color.White);
                graphics.FillRectangle(System.Drawing.Brushes.Red,0,0,96,96);
                graphics.FillRectangle(System.Drawing.Brushes.Blue,1824,984,96,96);
            }
            bitmap.Save(encoded,System.Drawing.Imaging.ImageFormat.Jpeg);
            string original=Convert.ToBase64String(encoded.ToArray());
            var view=new Desktop.Snapshot(0,0,"",new(0,0,1920,1080),0,original);
            using var preview=new MemoryStream(Convert.FromBase64String(CardPreview(view,CancellationToken.None)));
            using var image=new System.Drawing.Bitmap(preview);
            if(image.Width!=1280 || image.Height!=720 || image.GetPixel(20,20).R<225 || image.GetPixel(20,20).B>40 ||
               image.GetPixel(1260,700).B<225 || image.GetPixel(1260,700).R>40 || view.Image!=original ||
               image.RawFormat.Guid!=System.Drawing.Imaging.ImageFormat.Jpeg.Guid)
                throw new InvalidDataException("Video preview changed its field of view or format.");
            log.WriteLine("PREVIEW PASS 1920x1080 to 1280x720, both corners retained, full source unchanged");
        }
        bool prior=fieldMode;
        fieldMode=true;
        try{
            var probe=new Popup(new ReplayOnly());
            try{return probe.CheckReplay(log);}
            finally{probe.voice.Dispose();probe.brain.Dispose();}
        }finally{fieldMode=prior;}
    }

    bool CheckReplay(StreamWriter log)
    {
        const string reply="Here are the results for tomorrow morning.";
        const string misheard="open YouTube";
        echo=reply;
        var reference=voice.OutputReference;
        var writer=new PlaybackReference.Writer(reference,24000);
        // The production writer converts Kokoro PCM16 to the 16 kHz reference.
        voice.GenerateKokoro(reply,0,1,(bytes,bytesUsed)=>{
            writer.Add(MemoryMarshal.Cast<byte,short>(bytes.AsSpan(0,bytesUsed)));
            ObservePlayback();
        },CancellationToken.None);
        long count=reference.Position,played=reference.LastSound;
        if(count<4800 || count>16000*20)throw new InvalidDataException("Unexpected Kokoro reference duration.");
        float[] source=new float[(int)count];
        if(!reference.Copy(count,source))throw new InvalidDataException("Playback reference was not available.");
        static double Rms(float[] samples)=>Math.Sqrt(samples.Average(v=>(double)v*v));
        double rms=Rms(source);
        if(!(rms>0))throw new InvalidDataException("Kokoro generated no sound.");
        float[] AtLevel(int db){
            double gain=Math.Pow(10,db/20d)/rms;
            return source.Select(s=>(float)Math.Clamp(s*gain,-1,1)).ToArray();
        }
        bool ok=true;
        void Check(bool result,string name){
            ok&=result;
            log.WriteLine($"REPLAY {(result?"PASS":"FAIL")} {name}");
        }
        echoEnd=Now+1200;
        Check(!IsEcho(misheard),"unrelated transcript cannot match text alone");
        long duration=(count+15)/16;
        foreach(int db in new[]{-51,-53,-55,-37,-30,-22}){
            bool soft=db<=-51;
            var samples=AtLevel(db);
            double measured=20*Math.Log10(Rms(samples));
            double peak=20*Math.Log10(samples.Max(s=>Math.Abs(s)));
            NotePlayback(samples,played);
            bool during=LowPlaybackEcho(misheard,samples);
            // Simulate capture starting 1.5 seconds after the last audible
            // output. Include the entire clip duration in the endpoint time.
            var delayed=(float[])samples.Clone();
            NotePlayback(delayed,played+1500+duration);
            bool after=LowPlaybackEcho(misheard,delayed);
            Check(Math.Abs(measured-db)<.5 && during==soft && after==soft &&
                IsMine(misheard,delayed)==soft,
                FormattableString.Invariant($"Kokoro rms={measured:F1}dB peak={peak:F1}dB during={during} delayed={after}"));
        }
        // Recreate the measured level and peak, without using a recording.
        // Six high samples on either side of a packet boundary used to turn
        // a single brief transient into two apparent nearby-voice packets.
        var spiked=new float[Math.Max(16000,source.Length)];
        source.CopyTo(spiked,0);
        int boundary=spiked.Length/1024*512;
        Array.Clear(spiked,boundary-6,12);
        double spike=Math.Pow(10,-18/20d);
        double remaining=Math.Pow(10,-46/10d)*spiked.Length-12*spike*spike;
        double scale=Math.Sqrt(remaining/spiked.Sum(s=>(double)s*s));
        for(int i=0;i<spiked.Length;i++)spiked[i]=(float)(spiked[i]*scale);
        for(int i=boundary-6;i<boundary+6;i++)spiked[i]=(float)(i%2==0?spike:-spike);
        NotePlayback(spiked,played);
        double spikedDb=20*Math.Log10(Rms(spiked));
        double peakDb=20*Math.Log10(spiked.Max(s=>Math.Abs(s)));
        Check(Math.Abs(spikedDb+46)<.1 && Math.Abs(peakDb+18)<.1 &&
            IsMine(misheard,spiked) && !IsMine("stop",spiked) && !IsMine("don't click",spiked),
            FormattableString.Invariant($"transient across packets rms={spikedDb:F1}dB peak={peakDb:F1}dB"));
        // A short voiced interruption still passes despite low whole-clip RMS.
        var shortWord=new float[32000];
        for(int i=0;i<2048;i++)shortWord[i]=(float)(.024*Math.Sin(Math.Tau*170*i/16000));
        NotePlayback(shortWord,played);
        Check(!LowPlaybackEcho("scroll down",shortWord),"short nearby command with long silence passes");
        var quiet=AtLevel(-53);
        NotePlayback(quiet,played+duration+500);
        reference.Clear();
        Check(LowPlaybackEcho(misheard,quiet),"queued endpoint retains playback after reference clear");
        Check(!IsMine("stop",quiet) && !IsMine("no",quiet) && !IsMine("don't delete it",quiet),
            "stop and refusal pass during the echo tail");
        var later=AtLevel(-53);
        NotePlayback(later,played+duration+PlaybackTailMs+500);
        Check(!LowPlaybackEcho(misheard,later),"same quiet command after playback tail passes");
        return ok;
    }
}
