using System;

namespace DrewOrbit;

/// <summary>
/// While live voice or a task runs, Esc belongs to GODVIEW as its stop key, so Windows would hand it the Esc meant for
/// the app in front too. This lends that key out for one press and always takes it back. The person's own Esc still
/// stops GODVIEW, also when it comes while the key is lent out.
/// </summary>
internal static class OwnEscape
{
    const int Look=5,Arrive=50,Settle=30;
    /// <param name="state">Windows' key state for Esc: below zero while it is down, 1 when it was pressed since the last look.</param>
    /// <param name="restore">Takes the key back, and says whether that worked.</param>
    /// <returns>False when the person pressed Esc, so everything has to stop.</returns>
    internal static bool Press(Action release,Action send,Func<bool> restore,Func<short> state,Action<int> wait)
    {
        if(state()<0)return false;
        release();
        try{
            if(state()!=0)return false;
            send();
            // The first press seen is the one just sent. Any later one, or a key that stays down, is the person's.
            for(int waited=0;;waited+=Look){
                short seen=state();
                if(seen<0)return false;
                if(seen!=0 || waited>=Arrive)break;
                wait(Look);
            }
            for(int waited=0;waited<Settle;waited+=Look){
                wait(Look);
                if(state()!=0)return false;
            }
            return true;
        }finally{
            for(int tries=0;!restore() && tries<4;tries++)wait(Look);
        }
    }
}
