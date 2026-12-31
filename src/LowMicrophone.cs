using System;
using System.Collections.Generic;
namespace DrewOrbit;

// A quiet microphone is lifted by AutoLevel. This is for one that is set so low that nothing is left to lift.
public partial class Popup
{
    const int ClearLevel=80; // Percent in Windows. Loud enough for any desk, and most microphones don't clip there.
    readonly HashSet<string> softTold=new();
    // Once for each microphone until GODVIEW starts again. Windows' level changes only when the person presses the button.
    void MicrophoneTooSoft(string device){
        if(standby || mode is not (0 or 1) || heard!="" || session!=null || CardOpen || AnswerExpected || !softTold.Add(device))return;
        Flow(phrase,"microphone too soft");
        Notice("Microphone","Your microphone is set too low, so I can’t make out your words.","Turn it up",TurnUp);
    }
    void TurnUp(){
        string id=AudioSetup.SavedMicrophone;
        if(id=="")id=WindowsMicrophone.DefaultId()??"";
        if(id!="" && WindowsMicrophone.Exact(id) is float now && WindowsMicrophone.Percent(now)<ClearLevel){
            var before=lastSetting?.Back;
            string reply=MicrophoneLevel(new(Part.MicrophoneLevel,Level:ClearLevel),clicked:true);
            NoteCard(lastSetting?.Back!=before?reply+" Say “put it back” if that’s wrong.":reply);return;
        }
        // The level isn't what is wrong, or Windows doesn't let it be changed. Its own page shows more.
        try{windows.OpenPage("ms-settings:sound");Caption("The level looks fine. Check on this page that it’s the right microphone.");}
        catch(Exception){Caption("Couldn’t open Windows’ sound settings.");}
    }
}
