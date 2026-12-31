using System;
using System.Collections.Generic;
namespace DrewOrbit;

// A quiet microphone is lifted by AutoLevel. This is for one that is set so low that nothing is left to lift.
public partial class Popup
{
    const int ClearLevel=80; // Percent in Windows. Loud enough for any desk, and most microphones don't clip there.
    const int LowLevel=50; // From here on up, Windows takes away less than AutoLevel would ever add.
    readonly HashSet<string> softTold=new();
    // Once for each microphone until GODVIEW starts again. Windows' level changes only when the person presses the button.
    void MicrophoneTooSoft(string device){
        if(standby || mode is not (0 or 1) || heard!="" || session!=null || CardOpen || AnswerExpected || softTold.Contains(device))return;
        // In a very quiet room, soft sounds from next door look the same. A level that is high already is not "set too low".
        if(MicrophoneNow() is {Level:>=ClearLevel})return;
        softTold.Add(device);
        Flow(phrase,"microphone too soft");
        Notice("Microphone","Your microphone is set too low, so I can’t make out your words.","Turn it up",TurnUp);
    }
    static (string Id,int? Level) MicrophoneNow(){
        string id=AudioSetup.SavedMicrophone;
        if(id=="")id=WindowsMicrophone.DefaultId()??"";
        return (id,id!="" && WindowsMicrophone.Exact(id) is float now?WindowsMicrophone.Percent(now):null);
    }
    void TurnUp(){
        if(MicrophoneNow().Level<ClearLevel){
            var before=lastSetting?.Back;
            string reply=MicrophoneLevel(new(Part.MicrophoneLevel,Level:ClearLevel),clicked:true);
            NoteCard(lastSetting?.Back!=before?reply+" Say “put it back” if that’s wrong.":reply);return;
        }
        // The level isn't what is wrong, or Windows doesn't let it be changed. Its own page shows more.
        try{windows.OpenPage("ms-settings:sound");Caption("The level looks fine. Check on this page that it’s the right microphone.");}
        catch(Exception){Caption("Couldn’t open Windows’ sound settings.");}
    }
}
