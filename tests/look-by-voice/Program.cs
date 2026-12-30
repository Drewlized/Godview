using DrewOrbit;
int failed=0,passed=0;
void Says(int? want,params string[] lines){foreach(string q in lines){var got=LookRequest.Read(q,4);bool ok=got==want;if(ok)passed++;else{failed++;Console.WriteLine($"FAIL “{q}” gives {got?.ToString()??"nothing"}, wanted {want?.ToString()??"nothing"}");}}}
for(int i=0;i<LookRequest.Names.Length;i++)Says(i,$"Use your {LookRequest.Names[i]} palette.",$"change your colors to {LookRequest.Names[i]}",$"Godview, switch to your {LookRequest.Names[i]} colors please");
Says(14,"Make your orb blue.","turn yourself blue","can you change your color to blue","change your look to blue","make the orb blue");
Says(11,"make your ring red","change your colors to red");Says(12,"Could you make yourself green?");Says(7,"make your circle purple");Says(1,"make your orb light blue");
Says(0,"change your colors back to normal","change your look to the original");
Says(5,"Change your colors.","change your look","use another palette for yourself","give yourself a new look","switch your theme");
// About the person's things, the answer's text, the serious look, or only talk.
Says(null,"use another palette","pick a different palette","change to a new palette","use the rose palette","Godview, use the ember palette","switch to sunset colors","change the theme to dark","change the color to blue","make it blue","make your text red","change your style to ink","make the circle red","change my wallpaper to blue","set the theme to blue","use blue","use the rose","open Ember","search for ember colors","switch to Polar",
    "make your ring red and black","change your look to serious","turn on serious mode","don't make your orb blue","why is your orb blue","what color is your orb","is your orb blue","how do I change your colors","change the colors","change my colors to blue","type make your orb blue","make the sunset blue",
    "make your orb blue and open Chrome","go to Sunset Boulevard","show the normal look","use the default theme for Windows","draw a circle","make your ring louder");
Console.WriteLine($"{(failed==0?"PASS":"FAILED")} {passed} look phrases, {failed} failed");return failed==0?0:1;
