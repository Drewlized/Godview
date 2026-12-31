namespace DrewOrbit;

/// <summary>A remark, not a request. The one shared check decides, see Asked.cs.</summary>
internal static class Told
{
    /// <summary>True for a remark. Nothing may be started, changed or opened for it by the quick rules.</summary>
    internal static bool Only(string said)=>DrewOrbit.Asked.Of(said)==DrewOrbit.Asked.Kind.Told;
}
