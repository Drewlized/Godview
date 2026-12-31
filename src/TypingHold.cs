using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Holds a running task while the person types in GODVIEW's own box, and keeps
// that typing from counting as a takeover. While the box is open the mouse may be
// used on GODVIEW itself. Everything else still stops the task: a click elsewhere,
// another window, and keys that did not reach the box. Windows only reports when
// the last input happened, so each key in the box is matched by its time.
internal sealed class TypingHold{
    const int ToleranceMs=50,UnmatchedMs=120,StillPixels=3;
    readonly object gate=new();
    TaskCompletionSource? waiting;
    bool requested,open,chord,mapped,known,continued;
    string? failure;
    uint quietAt,baseAt,after,until;
    int x,y,baseX,baseY,endX,endY;
    long unmatchedSince=-1;
    internal nint Home{get;private set;}

    internal bool Requested{get{lock(gate)return requested;}}
    internal bool Open{get{lock(gate)return open;}}
    internal bool Holding{get{lock(gate)return requested || open || failure!=null;}}
    static bool Later(uint a,uint b)=>unchecked((int)(a-b))>0;

    // The last input before a shortcut or a first key. Held keys are skipped.
    internal void Quiet(uint at,bool held){lock(gate)if(!held && !requested && !open){quietAt=at;known=true;}}

    internal bool Request(nint home,uint at){
        lock(gate){
            if(requested || open || failure!=null || !known)return false;
            // Typing again soon after the last time continues from the same input.
            uint start=CoverLocked(quietAt);
            continued=mapped && start==baseAt;
            if(!continued){baseAt=start;after=quietAt;mapped=true;}
            until=at;
            requested=chord=true;Home=home;unmatchedSince=-1;
            waiting=new(TaskCreationOptions.RunContinuationsAsynchronously);
            return true;
        }
    }
    // The box has the keyboard now. The task must not send anything until Release.
    // at is the newest input now. Input after the shortcut was not hidden from the
    // task, so its own checks have seen it. They compare with that input from here on.
    internal bool Begin(int cursorX,int cursorY,uint at){
        lock(gate){
            if(!requested)return false;
            if(!chord && Later(at,until)){baseAt=after=until=at;continued=false;}
            if(!continued || !Near(cursorX,cursorY,endX,endY)){baseX=cursorX;baseY=cursorY;}
            requested=false;open=true;x=cursorX;y=cursorY;unmatchedSince=-1;
            return true;
        }
    }
    internal void Key(uint at){lock(gate)if((requested || open) && Later(at,until))until=at;}

    // Called often while holding. Returns why the task must stop, or null.
    // over: the pointer is on GODVIEW's own window.
    // unread: a key or click for GODVIEW's window waits there and was not read yet.
    internal string? Watch(uint at,int cursorX,int cursorY,bool mouse,bool over,bool modifiers,bool ours,bool acting,long now,bool unread=false){
        lock(gate){
            if(!requested && !open)return null;
            // Releasing the shortcut can reach the other app before the box opens.
            if(chord){if(Later(at,until))until=at;if(!modifiers)chord=false;}
            if(requested && acting)return null;
            if(mouse && !(open && over))return Fail("You used the mouse. I stopped.");
            if(open && !ours)return Fail("The active window changed. I stopped.");
            // On the way to the send button, or on it.
            if(open && (mouse || cursorX!=x || cursorY!=y)){x=cursorX;y=cursorY;if(Later(at,until))until=at;}
            if(!Later(at,unchecked(until+ToleranceMs)) || open && ours && unread){unmatchedSince=-1;return null;}
            if(unmatchedSince<0)unmatchedSince=now;
            return now-unmatchedSince>=UnmatchedMs?Fail("New input outside my text box stopped the task."):null;
        }
    }
    internal string Stop(string reason){lock(gate)return requested || open?Fail(reason):failure??reason;}
    string Fail(string reason){
        failure=reason;requested=open=chord=mapped=false;
        waiting?.TrySetResult();
        return reason;
    }
    // at is the newest input, read once every key is up and the task's window is back.
    internal bool Release(uint at,int cursorX,int cursorY){
        lock(gate){
            if(!requested && !open)return false;
            if(Later(at,unchecked(until+ToleranceMs))){Fail("New input outside my text box stopped the task.");return false;}
            if(Later(at,until))until=at;
            // A shortcut without the box: the pointer is where it is.
            if(requested && !(continued && Near(cursorX,cursorY,endX,endY))){baseX=cursorX;baseY=cursorY;}
            requested=open=chord=false;
            quietAt=at;endX=cursorX;endY=cursorY;
            waiting?.TrySetResult();waiting=null;
            return true;
        }
    }
    // The task ended. Nothing carries over to the next one.
    internal void Clear(){
        lock(gate){
            requested=open=chord=mapped=false;failure=null;
            waiting?.TrySetResult();waiting=null;
        }
    }
    static bool Near(int ax,int ay,int bx,int by)=>Math.Abs((long)ax-bx)<=StillPixels && Math.Abs((long)ay-by)<=StillPixels;
    // Input as the running task should see it. The pointer counts as unmoved only
    // where the person left it after using GODVIEW's own window.
    internal (uint At,int X,int Y) Cover(uint at,int cursorX,int cursorY){
        lock(gate){
            uint seen=CoverLocked(at);
            bool own=seen!=at && (open || !requested && Near(cursorX,cursorY,endX,endY));
            return own?(seen,baseX,baseY):(seen,cursorX,cursorY);
        }
    }
    uint CoverLocked(uint at)=>mapped && Later(at,after) && (open || requested && chord || !Later(at,until))?baseAt:at;

    internal void RequireReady(){
        lock(gate){
            if(failure!=null)throw new InputTakeoverException(failure);
            if(open)throw new InvalidOperationException("I stopped before sending input because you were typing to me.");
        }
    }
    internal async Task Wait(CancellationToken token){
        while(true){
            Task pending;
            lock(gate){
                if(failure!=null)throw new InputTakeoverException(failure);
                if(!requested && !open)return;
                pending=waiting!.Task;
            }
            await pending.WaitAsync(token);
        }
    }
}

// While the keys of a shortcut come up again, every input counts as part of it. This finds what isn't: another key, or
// a wheel or a very quick key that is gone before anyone looks. Such an input has a time of its own and changes no key.
internal sealed class ShortcutRelease(int own){
    int[]? keys;
    uint at;
    int x,y;
    bool unexplained;
    static bool Modifier(int key)=>key is >=0x10 and <=0x12 or >=0xA0 and <=0xA5;
    internal bool Foreign(int[] held,uint last,int cursorX,int cursorY){
        if(Array.Exists(held,k=>k!=own && !Modifier(k)))return true;
        // Held down, the letter repeats by itself.
        bool same=keys!=null && held.AsSpan().SequenceEqual(keys) && !Array.Exists(held,k=>k==own);
        bool foreign=same && unexplained;
        unexplained=same && last!=at && cursorX==x && cursorY==y;
        keys=held;at=last;x=cursorX;y=cursorY;
        return foreign;
    }
}
