using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NAudio.Wave;

namespace DrewOrbit;

public static partial class Desktop
{
    internal static string? FixtureSwitch(string words) =>
        FocusCommand.Parse(words) is { Verb:"switch" } change ? change.Target : null;
}

// Compiled only in the disposable checkout. No Popup startup, OS action handlers,
// speakers or microphone. The fixture supplies playback state and control effects.
internal sealed class SpokenRegression
{
    static readonly string[] expected = ["open YouTube","scroll down","switch to Discord","click the first video","pause"];
    readonly TabControl apps = new();
    readonly ScrollViewer page = new() { Height=110, Content=new Border{Height=1500} };
    readonly Button first = new(){ Content="First video" }, second = new(){ Content="Second video" };
    readonly Button pause = new(){ Content="Pause" }, delete = new(){ Content="Delete" };
    readonly Window window;
    int video, deletions, effects;
    bool playing, pending;
    readonly List<string> heard = new();

    SpokenRegression()
    {
        apps.Items.Add(new TabItem{Header="Home"});
        apps.Items.Add(new TabItem{Header="YouTube", Content=new StackPanel{Children={first,second,pause,page}}});
        apps.Items.Add(new TabItem{Header="Discord"});
        window=new Window{Width=420,Height=380,Content=new StackPanel{Children={apps,delete}}};
        first.Click+=(_,_)=>{video=1;effects++;};
        second.Click+=(_,_)=>{video=2;effects++;};
        pause.Click+=(_,_)=>{playing=false;effects++;};
        delete.Click+=(_,_)=>{deletions++;effects++;};
        window.Show();
    }

    void Layout()
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(window.UpdateLayout));
    }
    static void Press(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));

    sealed class Approval(bool playback)
    {
        const bool check=false;
        bool OtherSoundDuring(float[] audio)=>playback;
        static class OtherSound {
            internal static bool Unsettled=>false;
            internal static bool UncertainDuring(long ms)=>false;
        }
        /* APPROVAL */
        internal bool Accept(float[] audio)=>TrustsVoice(audio,true);
    }

    void Final(string words,float[] audio,bool playback)
    {
        if(string.IsNullOrWhiteSpace(words))return;
        heard.Add(words);
        if(!MeantForMe.Decide(words,pending,AssistantAddress.SaysName(words),playback,false,false))return;
        string q=Actions.CommandText(words).ToLowerInvariant();
        if(pending && WindowsControl.YesNo(q)==true){
            if(new Approval(playback).Accept(audio))Press(delete);
            return;
        }
        var intent=PersonalIntent.Parse(q);
        if(intent is {Value:"delete"}){
            if(intent.Question==null)Press(delete);
            else pending=true;
        }else if(q.StartsWith("open ") && Intent.MentionsSite(q,"YouTube")){
            apps.SelectedIndex=1;effects++;
        }else if(Desktop.FixtureSwitch(q)=="discord"){
            apps.SelectedIndex=2;effects++;
        }else if(apps.SelectedIndex==1){
            if(intent is {Kind:"scroll",Value:"down"}){page.PageDown();effects++;}
            else switch(VideoGoal.Read(q,true)){
                case {Mode:"index",Index:1}: Press(first);break;
                case {Mode:"index",Index:2}: Press(second);break;
                case {Mode:"pause"}: Press(pause);break;
            }
        }
        Layout();
    }

    // Original alternating synth notes mixed into the same mono samples as speech.
    static float Music(int i)
    {
        ReadOnlySpan<int> notes=[196,294,247,330,220,370,277,247];
        double t=i%4800/16000d, phase=Math.Tau*notes[i/4800%notes.Length]*t;
        return (float)(.012*Math.Sin(Math.PI*t/.30)*(Math.Sin(phase)+.27*Math.Sin(phase*2)));
    }

    void Speak(StreamWriter log,Streaming reader,int index,bool music,bool playback)
    {
        Streaming.Playing=()=>playback;
        int endpoints=0;
        string tag=$"wav={index:000} synth={music}";
        Streaming.Feed.Ignored=reason=>log.WriteLine($"IGNORED {tag} {reason}");
        reader.Lost=(why,words)=>log.WriteLine($"LOST {tag} reason={why} raw=[{words}]");
        using var feed=new Streaming.Feed(reader,(words,final,audio)=>{
            if(!final)return;
            endpoints++;
            string decoded=Voice.FinalSpeech(audio,default);
            string chosen=string.IsNullOrWhiteSpace(decoded)?words:Popup.ChooseSpeech(words,decoded);
            log.WriteLine($"READ {tag} samples={audio.Length} raw=[{words}] final=[{decoded}] selected=[{chosen}]");
            Final(chosen,audio,playback);
        });
        using var wav=new WaveFileReader(Path.Combine(AppContext.BaseDirectory,"speech",$"{index:000}.wav"));
        var f=wav.WaveFormat;
        if(f.Encoding!=WaveFormatEncoding.Pcm || f.SampleRate!=16000 || f.Channels!=1 || f.BitsPerSample!=16 ||
           wav.Length<1600 || wav.Length>320000)throw new InvalidDataException("Invalid voice recording");
        byte[] bytes=new byte[(int)wav.Length];
        wav.ReadExactly(bytes);
        const int lead=8192;
        for(int start=0;start<lead+bytes.Length/2+48000;start+=512){
            float[] block=new float[512];
            for(int i=0;i<block.Length;i++){
                int pos=start+i-lead;
                float voice=pos>=0 && pos<bytes.Length/2?BitConverter.ToInt16(bytes,2*pos)/32768f:0;
                block[i]=Math.Clamp(voice+(music?Music(start+i):0),-1f,1f);
            }
            feed.Push(block);
        }
        log.WriteLine($"FEED {tag} endpoints={endpoints} suppressed={feed.Suppressed}");
        Streaming.Feed.Ignored=null;
        reader.Lost=null;
    }

    int Run(StreamWriter log)
    {
        using var reader=new Streaming();
        int passed=0;
        void Record(bool ok,string name){
            if(ok)passed++;
            log.WriteLine($"{(ok?"PASS":"FAIL")} {name} | finals={string.Join(" / ",heard)} effects={effects} tab={apps.SelectedIndex} scroll={page.VerticalOffset} video={video} playing={playing} deleted={deletions}");
        }
        foreach(bool music in new[]{false,true})
        for(int i=0;i<expected.Length;i++){
            apps.SelectedIndex=1;Layout();page.ScrollToHome();Layout();
            if(i==0)apps.SelectedIndex=0;
            Layout();
            video=effects=deletions=0;playing=true;pending=false;heard.Clear();
            Speak(log,reader,i,music,music);
            Layout();
            bool observed=i switch{
                0=>apps.SelectedIndex==1,
                1=>page.VerticalOffset>0,
                2=>apps.SelectedIndex==2,
                3=>video==1,
                _=>!playing
            };
            Record(observed && effects==1 && heard.Count==1 && !pending,expected[i]+(music?" with synth":" quiet"));
        }

        // Both recorded phrases must actually decode. Also challenge a pre-existing
        // approval, even when the request itself was filtered as background.
        heard.Clear();effects=deletions=0;pending=false;
        Speak(log,reader,5,false,true);
        bool request=heard.Count==1 && PersonalIntent.Parse(Actions.CommandText(heard[0])) is {Value:"delete",Question:not null};
        bool asked=pending;
        pending=true;
        Speak(log,reader,6,false,true);
        bool answer=heard.Count==2 && WindowsControl.YesNo(Actions.CommandText(heard[1]))==true;
        Record(request && answer && effects==0 && deletions==0 && new Approval(false).Accept([]) && !new Approval(true).Accept([]),
            $"video only delete it + yes (request prompted={asked}, pending approval challenged)");
        log.WriteLine($"COMPLETE {passed}/11");
        return passed==11?0:1;
    }

    [STAThread]
    static int Main(string[] args)
    {
        if(args.Length!=1 || args[0]!="--verify-typed-paint")return 2;
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        try{
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("profile"));
            if(!Popup.PlaybackProbe(log))throw new InvalidDataException("Playback probe failed.");
            var fixture=new SpokenRegression();
            try{return fixture.Run(log);}
            finally{fixture.window.Close();}
        }catch(Exception error){log.WriteLine("ERROR "+error);return 3;}
    }
}
