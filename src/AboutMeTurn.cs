using System;

namespace DrewOrbit;

public partial class Popup
{
    bool newHere; // Nothing was ever saved here, and nothing but questions about Godview was asked since. Then "is this free?" is about Godview.
    static readonly bool AboutMeOn=Environment.GetEnvironmentVariable("ORBIT_ABOUT_ME")!="0";

    /// <summary>Answers a question about Godview itself. It starts nothing, so it needs no yes and no AI model.</summary>
    string? AboutTurn(string q)
    {
        if(!AboutMeOn)return null;
        var about=AboutMe.Read(q,newHere);
        if(about==AboutMe.Topic.None){if(!Intent.MicCheck(q) && AbilityQuestion.Read(q,false)==null)newHere=false;return null;}
        // Later a hello is small talk again, and the AI model is better at that.
        if(about==AboutMe.Topic.Hello && !newHere && !AiMissing)return null;
        return AboutMe.Answer(about,new(Live,standby,Follow.IsChecked==true,brain.Online!=null,AiMissing,pastTasks.Enabled,brain.OnlineVision));
    }
}
