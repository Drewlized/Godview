using System;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

internal sealed record GestureDisplay(string Device,Rectangle Bounds,bool Primary);
internal sealed record GesturePreferences(bool FlipX,bool FlipY,string? Display);

internal static class GestureDisplayLayout
{
    internal static GestureDisplay[] Order(GestureDisplay[] displays)=>displays
        .OrderBy(d=>d.Bounds.Left).ThenBy(d=>d.Bounds.Top)
        .ThenBy(d=>d.Device,StringComparer.OrdinalIgnoreCase).ToArray();
    internal static int Find(GestureDisplay[] displays,string? device)=>
        Array.FindIndex(displays,d=>string.Equals(d.Device,device,StringComparison.OrdinalIgnoreCase));
    internal static bool Same(GestureDisplay[] before,GestureDisplay[] after)=>
        before.Length>0 && before.SequenceEqual(after);
}
