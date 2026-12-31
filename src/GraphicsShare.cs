using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// The AI engine works on the graphics card in long pieces. Below normal, Windows lets a game, a video and the desktop go
// first when both want the card. On a card with nothing else to do the engine is as fast as before.
internal static class GraphicsShare{
    [DllImport("gdi32.dll")] static extern int D3DKMTSetProcessSchedulingPriorityClass(nint process,int priority);
    const int BelowNormal=1; // Idle 0, below normal 1, normal 2.
    /// <summary>After the engine has opened the card. False leaves everything as it was.</summary>
    internal static bool Yield(Process engine){
        try{return D3DKMTSetProcessSchedulingPriorityClass(engine.Handle,BelowNormal)==0;}
        catch(Exception e)when(e is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException or System.ComponentModel.Win32Exception){return false;}
    }
}
