namespace OrbLoad;

// What is known about the PC at one moment. Null: Windows or the driver doesn't say.
internal readonly record struct Reading(int? Heat,double? OthersOnCard,double? RoomGb,bool FullScreen,bool OnBattery,bool OrbLost,string? Game=null);

// When the test may begin and when it ends early. Only numbers, so it can be checked on any system.
internal static class Rules{
    internal const int StartHeat=65,StopHeat=75,Rise=12;
    // Another program that draws this much is probably a game or a film editor.
    internal const double Busy=.30,LeastRoom=2;
    internal const double Longest=170;
    internal const string OtherProgram="another program started using the graphics card";
    internal static string? MayBegin(Reading r,bool noCard)=>
        r.OnBattery?"the PC runs on battery":
        r.FullScreen?"a game or a full-screen program is open":
        r.Game!=null?$"a game is open ({r.Game})":
        !noCard && r.Heat==null?"the heat of the graphics card can't be read, so the test couldn't stop by itself":
        r.Heat>StartHeat?$"the graphics card is already at {r.Heat} °C":
        r.OthersOnCard>=Busy?"another program is using the graphics card":
        r.RoomGb<LeastRoom?"the graphics memory is nearly full":null;
}
// Looks a few times a second. Heat and games end the test. A single high value of another program doesn't.
internal sealed class Watch(int? startHeat,bool noCard){
    int busy,unread;
    internal string? Stop(Reading r,double seconds){
        busy=r.OthersOnCard>=Rules.Busy?busy+1:0;
        unread=r.Heat==null && !noCard?unread+1:0;
        return r.FullScreen?"a game or a full-screen program opened":
            r.Game!=null?$"a game opened ({r.Game})":
            r.Heat>=Rules.StopHeat?$"the graphics card reached {r.Heat} °C":
            r.Heat-startHeat>=Rules.Rise?$"the graphics card got {r.Heat-startHeat} °C warmer":
            unread>=3?"the heat of the graphics card can't be read any more":
            busy>=4?Rules.OtherProgram:
            r.RoomGb<Rules.LeastRoom?"the graphics memory got nearly full":
            r.OnBattery?"the PC went on battery":
            r.OrbLost?"the graphics driver reported a problem":
            seconds>Rules.Longest?"it took too long":null;
    }
}
