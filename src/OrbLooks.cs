using System;
using System.Linq;
using System.Windows.Media;

namespace DrewOrbit;

// Every orb there is, in the order in which people choose. Design is what preferences.json
// saves. From 12 on they come from Orbs.hlsl and bring their own colors.
internal sealed record OrbLook(int Design,string Name,string Sentence,string Words="",string Accent=OrbLooks.Cyan,string Accent2=OrbLooks.Violet){
    internal string Id=>Design.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
internal static class OrbLooks{
    internal const string Cyan="#7FF3FF",Violet="#B39BFF";
    internal const int FirstOwn=12,Eye=12,Jellyfish=13,StarCloud=14,Swarm=15,Storm=16,Last=16;
    internal static readonly OrbLook[] All=[
        new(Eye,"The eye","Follows your mouse and blinks","eye|iris","#5FE0EE","#F0B04A"),
        new(Jellyfish,"Jellyfish","Swims in the dark","jelly","#FF86DC","#7D8CFF"),
        new(StarCloud,"Star cloud","A galaxy in a glass ball","stars|galaxy|nebula orb","#FF8FB4","#5FA8FF"),
        new(Swarm,"Swarm","Flies in a new shape for everything it does","the swarm","#FFA07A","#FF6FAE"),
        new(Storm,"Storm","Lightning that follows your voice","lightning|the storm","#9AA8FF","#FF7AE0"),
        new(0,"Original","A glowing sphere with a small moon","orbit"),new(1,"Vortex","A braided ring of light"),new(2,"Knot","One thread tied into a knot"),
        new(3,"Gyro","Bands that turn around a core"),new(4,"Lotus","Petals that open and close"),new(5,"Möbius","A band with only one side","mobius"),
        new(6,"Helix","Threads wound around each other"),new(7,"Nova","A star with bright spikes"),new(8,"Veil","A cloth of light"),
        new(9,"Facet","A cut stone"),new(10,"Infinity","A loop without an end"),new(11,"Lens","A flat, tilted disk"),
    ];
    internal static OrbLook Of(int design)=>All.FirstOrDefault(o=>o.Design==design)??All.First(o=>o.Design==0);
    internal static bool Own(int design)=>design is >=FirstOwn and <=Last;
    // A small picture for a list of orbs. It stands still, and gives its graphics memory back, until it is told to move.
    internal static object Picture(int design)=>new OrbitField{Design=design,Width=132,Height=74,Floating=true,Halo=false,Still=true,Tile=true};
    internal static void Move(object picture,bool on){
        if(picture is OrbitField orb){orb.Showcase=on;orb.Still=!on;}
    }
}
