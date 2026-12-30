using System;
namespace DrewOrbit;
public static partial class Desktop{
    internal static bool LaunchHost(string expected,string observed){
        if(!Uri.TryCreate(expected,UriKind.Absolute,out var a)||!Uri.TryCreate(observed,UriKind.Absolute,out var b)
            || b.Scheme!="https" || !b.IsDefaultPort || b.UserInfo.Length!=0)return false;
        string host=a.Host.StartsWith("www.")?a.Host.Substring(4):a.Host;
        return (b.Host==host || b.Host=="www."+host) &&
            (a.AbsolutePath=="/" || b.AbsolutePath==a.AbsolutePath || b.AbsolutePath.StartsWith(a.AbsolutePath.TrimEnd('/')+"/",StringComparison.Ordinal));
    }
}

internal sealed class SiteLaunch(Action<string>? trace){
    enum Stage { Waiting, Browser, Address, Destination, FocusLost }
    Stage stage;
    void Advance(Stage next){
        if(next<=stage)return;
        stage=next;
        trace?.Invoke("site observed "+next);
    }
    internal void BrowserSeen()=>Advance(Stage.Browser);
    internal bool Matches(string expected,string observed){
        BrowserSeen();
        if(!Uri.TryCreate(observed,UriKind.Absolute,out _))return false;
        Advance(Stage.Address);
        if(!Desktop.LaunchHost(expected,observed))return false;
        Advance(Stage.Destination);
        return true;
    }
    internal void LostFocus()=>Advance(Stage.FocusLost);
    internal string Timeout(){
        trace?.Invoke("site timeout "+stage);
        return stage switch{
            Stage.Waiting=>" I couldn’t find a visible browser window.",
            Stage.Browser=>" I found a browser but couldn’t read a page address.",
            Stage.Address=>" I couldn’t confirm the requested site in the browser.",
            Stage.FocusLost=>" The browser lost focus before I could confirm placement.",
            _=>" I saw the requested site but couldn’t confirm it stayed on the expected display."
        };
    }
}
