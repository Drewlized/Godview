namespace DrewOrbit;

// The parts of Godview that the opening and its looks ask, without the rest of the program.
static class GraphicsGuard{
    internal static bool Paused=>false;
    internal static bool Lost(Exception e)=>false;
    internal static IDisposable WhenPaused(Action stop)=>new System.IO.MemoryStream();
}
sealed class PlaybackReference{
    internal sealed class Writer(PlaybackReference sink,int rate){internal void Add(ReadOnlySpan<short> pcm){_=sink;_=rate;}}
}
record SettingRow(string Name);
static class OrbLooks{internal const string Cyan="#7FF3FF",Violet="#B39BFF";}
