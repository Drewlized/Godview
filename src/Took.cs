using System;

namespace DrewOrbit;
// Where the time of a request goes. Only fixed words about the step, never a name or a text from the screen.
// Nothing listens in the app itself; a test does.
internal static class Took{
    internal static Action<string>? Listener{get;set;}
    internal static void Note(string step)=>Listener?.Invoke(step);
}
