namespace DrewOrbit;
// Read before WithNote clears lastEnding.
public partial class Popup{
    partial void BarProof(ref bool seen)=>seen=lastEnding?.Proof==Proof.Seen;
}
