namespace DrewOrbit;

partial class Popup
{
    static void EchoPlaybackTests(){
        RelayTests();
        StepEvidenceTests();
        var prior=Heard.Level;
        Heard.Level=null;
        try{
            foreach(var room in new[]{Room.Quiet,Room.Playing}){
                Hear(room);
                var p=Open();
                p.voice.OutputReference.LastSound=Now-1500;
                p.mode=3;
                var speaking=p.session=new();
                float[] Sound(int db)=>Enumerable.Repeat(MathF.Pow(10,db/20f),16000).ToArray();
                foreach(var db in new[]{-51,-52,-53,-54,-55}){
                    var samples=Sound(db);
                    p.NotePlayback(samples,Now);
                    const string mismatch="open the video in a new window";
                    p.OnWords(mismatch,false,[],p.live!.Token);
                    p.OnWords(mismatch,false,samples,p.live.Token);
                    p.OnWords(mismatch,true,samples,p.live.Token);
                    Is(!speaking.IsCancellationRequested && p.ran.Count==0 && p.heard=="","no feedback turn or interruption at "+db+" dB "+room);
                }
                foreach(int db in new[]{-37,-22})
                    Is(!p.IsMine("open YouTube",Sound(db)),"ordinary speech survives "+db+" dB "+room);
                var quiet=Sound(-53);
                p.NotePlayback(quiet,Now);
                Is(!p.IsMine("stop",quiet) && !p.WaitForEchoAudio("stop",[]),"stop exempt during playback "+room);
                p.OnWords("stop",true,quiet,p.live!.Token);
                Is(speaking.IsCancellationRequested,"stop interrupts output "+room);
                Clock.Skip(8000);
                Is(p.LowPlaybackEcho("some different words",quiet),"delayed recognition keeps playback time");
                Is(!p.LowPlaybackEcho("open YouTube",Sound(-53)),"quiet speech outside playback is not echo");
            }
            foreach(string name in new[]{"site dispatch","installed dispatch","chat reported command","chat read-only","route other sound","echo quiet playback"})
                Is(StepLog.Kept(name)==name,"fixed log label "+name);
            foreach(string prefix in new[]{"chat","route","site","installed"})
                Is(StepLog.Kept(prefix+" private words")?.Contains("private words")!=true,"log contains no transcript "+prefix);
            foreach(string words in new[]{"close this window","quit Word","click Discard","close my private window","press alt f4"})
                Is(PlaybackRisk.Closes(words),"closing work requires click "+words);
            foreach(string words in new[]{"open YouTube","scroll down","switch to Discord","click the first video","pause","go back","play","volume down"})
                Is(PlainAction(words) && !PlaybackRisk.Closes(words),"normal action bypasses chat "+words);
        }finally{Heard.Level=prior;Hear(Room.Quiet);}
    }
}
