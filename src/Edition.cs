using System.Threading;

namespace DrewOrbit;

// A build with GodviewLocal=true is a separate test copy. It keeps everything in its own
// folder, has its own name and shortcuts, and leaves the microphone to an open installed copy.
internal static class Edition
{
#if GODVIEW_LOCAL
    internal static bool Test=>true;
    internal const string Name="Godview Test",Pictures="Drew Orbit Test";
    // Function keys, so the installed copy always keeps Ctrl+Alt+O, J, H, Y and K.
    internal static readonly (uint Code,string Label)[] OpenKeys=[(0x75,"Ctrl + Alt + F6"),(0x78,"Ctrl + Alt + F9")];
    internal static readonly (int Code,string Label)[] HoldKeys=[(0x76,"F7"),(0x79,"F10")];
    internal const uint CameraKey=0x77;
    internal const string CameraLabel="Ctrl + Alt + F8";
#else
    internal static bool Test=>false;
    internal const string Name="Godview",Pictures="Drew Orbit";
    internal static readonly (uint Code,string Label)[] OpenKeys=[(0x4F,"Ctrl + Alt + O"),(0x4A,"Ctrl + Alt + J")];
    internal static readonly (int Code,string Label)[] HoldKeys=[(0x48,"H"),(0x59,"Y")];
    internal const uint CameraKey=0x4B;
    internal const string CameraLabel="Ctrl + Alt + K";
#endif
    internal const string Installed=@"Local\DrewOrbit.Main.2026";
    // Two assistants must never answer the same sentence.
    internal static bool MicrophoneTaken
    {
        get
        {
            if(!Test || !Mutex.TryOpenExisting(Installed,out var other))return false;
            other.Dispose();return true;
        }
    }
    internal const string MicrophoneHelp="Your installed Godview is open, so this test copy leaves the microphone alone. Quit the installed one from its icon near the clock, then try again. Typing works here.";
}
