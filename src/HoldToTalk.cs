namespace DrewOrbit;

internal enum HoldAction{None,Send,Discard}

// The microphone is open only between Press and the action Poll returns.
internal sealed class HoldToTalk{
    // A shorter press is a slip, not speech.
    internal const int ShortestMs=250;
    long pressed;
    internal bool Active{get;private set;}
    internal bool Press(long now){
        if(Active)return false;
        Active=true;pressed=now;
        return true;
    }
    // listening=false means capture ended by itself, for example at the length limit.
    internal HoldAction Poll(long now,bool keysDown,bool listening){
        if(!Active)return HoldAction.None;
        if(!listening){Active=false;return HoldAction.None;}
        if(keysDown)return HoldAction.None;
        Active=false;
        return now-pressed<ShortestMs?HoldAction.Discard:HoldAction.Send;
    }
}
