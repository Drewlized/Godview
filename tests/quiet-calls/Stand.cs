// Stand-ins for the parts of the app around CallTurn.cs. They only write down what happens.
using System.Threading.Channels;
namespace System.Media{public class SystemSound{internal int Played;public void Play()=>Played++;}}
namespace System.Windows{public delegate void RoutedEventHandler(object s,EventArgs e);}
namespace System.Windows.Forms{public enum ToolTipIcon{Info}}
namespace DrewOrbit{
    static class OtherSound{
        internal static Func<int,string[]> Read=_=>[];
        internal static int Reads;
        internal static IReadOnlyCollection<string> Programs(int flow){Interlocked.Increment(ref Reads);return Read(flow);}
    }
    static class ListeningCue{internal static int Played;internal static Task Play(Voice v,CancellationToken t){Played++;return Task.CompletedTask;}}
    class SpokenReply{}
    class Voice{
        internal int Started,Finished;internal bool Broken;
        internal async Task SpeakAsync(string text,Action<float> level,CancellationToken token,ChannelReader<string>? more,SpokenReply? told=null){Started++;if(Broken)throw new IOException("no sound");await Task.Delay(4000,token);Finished++;}
    }
    class Switch{public bool? IsChecked=true;public event Action<object,EventArgs>? Click;}
    class Tray{internal int Shown;internal void ShowBalloonTip(int ms,string title,string text,System.Windows.Forms.ToolTipIcon icon)=>Shown++;}
    class Loop{internal bool HasShutdownStarted;internal Task BeginInvoke(Action act)=>Task.Run(act);}
    public partial class Popup{
        internal static bool check,fieldMode;
        internal bool standby,mini=true,cardNote,IsVisible=true;
        internal volatile int mode;
        internal CancellationTokenSource? live;
        internal Action? cardAction;
        internal string heard="";internal List<int> pendingTurns=[];
        internal readonly Voice voice=new();
        internal readonly Switch QuietCalls=new(),Speak=new();
        internal readonly Tray tray=new();readonly Loop Dispatcher=new();
        internal readonly PartHealth voicePart=new(TimeProvider.System,3,1,60);
        internal int Restarts;
        void VoiceFailed(){if(voicePart.Failed())Restarts++;}
        internal event Action<object?,EventArgs>? Closed;
        internal void Close()=>Closed?.Invoke(null,EventArgs.Empty);
        internal readonly List<string> Screen=[];
        internal static long Skip;
        static long Now=>Environment.TickCount64+Skip;
        internal void Thread(string q,string a){CardFor(q,a);lock(Screen)Screen.Add(a);}
        void CardFor(string q,string a){shown=(q,a,Speak.IsChecked==true && !Quiet);}
        void FillCard(string title,string text,int ms){lock(Screen)Screen.Add("card: "+text);}
        void SyncCard(){}
        internal void State(int next,string label)=>mode=next;
        void MarkPreferenceRecoveryAuthorized(){}
        bool Save()=>true;
        // The end of Run, and the streaming part of SpeechTurn.
        internal void Begin(string q){mode=2;BeginCallTurn(q);}
        internal async Task<bool> End(string q,string answer,CancellationToken token){
            Thread(q,ForCall(answer,true));
            if(!await MaySpeak(token))return false;
            mode=3;return await SayAloud(answer,_=>{},token);
        }
        internal Task Stream(string part)=>SayAloud(part,_=>{},default,null,true);
        internal void Watch()=>WatchCalls();
        internal Task Cue()=>PlayCue(default);
        internal void Ring(System.Media.SystemSound sound)=>Chime(sound);
        internal void Tell(string text,bool onScreen)=>Announce(text,onScreen);
        internal string? Ask(string q)=>CallTurn(q);
    }
}
