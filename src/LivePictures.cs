namespace DrewOrbit;

// Decides when live voice needs a new picture of the front window. A request can
// point at "this", so pictures are taken while there is sound at the microphone,
// from the first word to the pause after the last one. Silence needs none.
// The loop in Live.cs sets how often, at the capture rate chosen in Settings.
internal static class LivePictures{
    // About -56 dB, the lowest level that the recogniser counts as a voice.
    internal const float Audible=.05f;
    // Covers the pause that ends a sentence, and the reading of its last words.
    internal const long AfterSound=2500;
    internal static bool Due(bool newWindow,bool words,long now,long soundAt)=>
        newWindow || words || soundAt!=0 && now-soundAt<AfterSound;
    // On battery a new window in silence gets its picture once it has stayed in front, so going
    // through windows takes one instead of many. Sound takes one at once, as always.
    internal const long Stayed=800;
    // The lowest rate in Settings. It still keeps a picture within 350 ms of any moment with sound.
    internal const int SavingRate=5;
    internal static bool FirstDue(bool newWindow,long inFront,bool saving)=>newWindow && (!saving || inFront>=Stayed);
}
