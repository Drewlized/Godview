using System;

namespace DrewOrbit;

/// <summary>A question about one of Godview's own settings. Only: it needs the click, a spoken "yes" isn't enough.</summary>
internal sealed record OwnQuestion(string Text,string Button,bool Only,Func<string> Run)
{
    internal enum Reply{Yes,No,Click,Again,Other}
    /// <summary>What an answer means. Click: this voice may not say "yes" here, because it isn't sure that it is the person.</summary>
    internal Reply Read(string cmd,string about,bool click){
        if(WindowsControl.Unclear(cmd))return Reply.Again;
        bool? yes=StopRequest.Is(cmd) || StopRequest.Enough(cmd)?false:HeardRequest.Agrees(cmd,about)?true:WindowsControl.YesNo(cmd);
        return yes==false?Reply.No:yes==null?Reply.Other:Only || click?Reply.Click:Reply.Yes;
    }
}
