using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Stands in for every Windows call that changes a radio, a screen, a player, the sound or Settings.
// It records what was asked and answers from a small imitation PC.
internal sealed class SpokenWindows:IWindowsHardware
{
    internal readonly Dictionary<bool,RadioPower[]> Power=new(){[true]=[RadioPower.On],[false]=[RadioPower.On]};
    internal Func<bool,bool,bool> OnSet;        // wifi, on: true when the imitation radio follows the request
    internal TaskCompletionSource? OffGate;     // Holds a restart just after its "off"
    internal readonly List<Screen> Displays=[new(60)];
    internal readonly List<Player> Media=[];
    internal bool Muted,Allowed=true;
    internal SpokenWindows()=>OnSet=(wifi,on)=>{Power[wifi]=[on?RadioPower.On:RadioPower.Off];return true;};
    public Task<bool> AllowRadios(CancellationToken token)=>Task.FromResult(Allowed);
    public Task<RadioPower[]> Radios(bool wifi,CancellationToken token)=>Task.FromResult(Power[wifi]);
    public async Task<bool> SetRadio(bool wifi,bool on){
        SpokenProbe.Act("radio:"+(wifi?"wifi":"bluetooth")+":"+(on?"on":"off"));
        bool ok=OnSet(wifi,on);
        if(!on && OffGate is {} gate)await gate.Task;
        return ok;
    }
    internal sealed class Screen(int level):IWindowsScreen{
        internal int? Level=level;internal Func<int,int?>? Follow;internal bool Accept=true;
        public int? Read()=>Level;
        public bool Write(int percent){SpokenProbe.Act("brightness:"+percent);Level=Follow!=null?Follow(percent):percent;return Accept;}
        public void Dispose(){}
    }
    public IReadOnlyList<IWindowsScreen> Screens(string scope,IntPtr window,CancellationToken token){SeenWindow=window;return Displays;}
    internal IntPtr SeenWindow;
    internal sealed class Player(string app,PlayerState state,params string[] titles):IWindowsPlayer{
        internal PlayerState Now=state;internal int Track;internal bool Follows=true,Throws;
        public string App=>app;
        public PlayerState State=>Now;
        public bool Can(string action)=>true;
        public Task<string> Title(CancellationToken token)=>Task.FromResult(titles.Length==0?"":titles[Track%titles.Length]);
        public Task<bool> Send(string action){
            SpokenProbe.Act("media:"+action+":"+app);
            if(Follows){if(action=="play")Now=PlayerState.Playing;else if(action=="pause")Now=PlayerState.Paused;else Track++;}
            return Throws?throw new InvalidOperationException("The player closed."):Task.FromResult(true);
        }
    }
    public Task<IReadOnlyList<IWindowsPlayer>> Players(CancellationToken token)=>Task.FromResult<IReadOnlyList<IWindowsPlayer>>(Media.ToArray());
    public void OpenPage(string uri)=>SpokenProbe.Act("path:"+uri);
    public string Sound()=>Muted?"Volume is 40%, muted.":"Volume is 40%.";
    public Task<string> ShowDesktop(bool show,CancellationToken token){SpokenProbe.Act(show?"desktop:show":"desktop:back");return Task.FromResult(show?"Here’s the desktop.":"I brought the windows back.");}
    public void Unmute(){Muted=false;SpokenProbe.Act("unmute");}
}

public partial class Popup
{
    // Each phrase starts with the same imitation PC and no open question.
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void FreshWindows()=>SpokenProbe.Fresh=p=>{p.windows=new SpokenWindows();p.windowsDevices=new(p.windows){Tick=1};p.ForgetWindowsTurn();};
}
