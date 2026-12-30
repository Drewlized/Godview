namespace DrewOrbit;

public partial class Popup{
    // Null: not about GODVIEW's own look.
    string? LookTurn(string q){
        if(LookRequest.Read(q,theme) is not {} look)return null;
        // The orbs from 12 on bring their own colors.
        if(design>11)return "This orb has its own colors. With one of my other orbs I can change them.";
        bool same=look==theme && !serious;
        // The serious look hides the palette, so asking for one ends it.
        theme=look;if(serious)SetMood(false);else SetLook();
        return same?$"My colors are already {LookRequest.Names[look]}.":$"My colors are now {LookRequest.Names[look]}."+(Save()?"":" I couldn’t save it, so it lasts until Godview closes.");
    }
}
