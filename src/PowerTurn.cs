using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DrewOrbit;

// On battery the orb draws less often, the edge lights stand still and silence needs fewer
// pictures. When the charge is low, nothing is planned that may be thrown away.
// Windows says when something changes. Battery saver is only announced to windows that ask for
// it, and SystemEvents.PowerModeChanged doesn't cover it, so the main window listens itself.
public partial class Popup
{
    [StructLayout(LayoutKind.Sequential)] struct PowerNow{public byte Line,Flags,Percent,Saver;public int Life,FullLife;}
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerNow status);
    [DllImport("user32.dll")] static extern nint RegisterPowerSettingNotification(nint window,in Guid setting,uint flags);
    [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(nint registration);
    static readonly Guid[] powerNews=[
        new("E00958C0-C213-4ACE-AC77-FECCED2EEEA5"),  // Battery saver.
        new("5D3E9A59-E9D5-4B00-A6BD-FF34FF516548"),  // Mains or battery.
        new("A7AD8041-B45A-4CAE-87A3-EECBB468A9E1")]; // The charge.
    readonly PowerSense power=new();
    readonly DispatcherTimer powerWait=new();
    bool saveBattery=true;
    nint frontSeen;long frontAt;

    PowerLevel Power=>saveBattery?power.Level:PowerLevel.Normal;
    bool OnBattery=>Power!=PowerLevel.Normal;
    bool SkipForecast=>Power==PowerLevel.Low;

    void WatchPower(){
        var asked=new List<nint>();
        foreach(var setting in powerNews)
            if(RegisterPowerSettingNotification(handle,setting,0) is var registration && registration!=0)asked.Add(registration);
        var source=HwndSource.FromHwnd(handle);
        source?.AddHook(PowerMessage);
        powerWait.Tick+=(_,_)=>ReadPower();
        SaveBattery.Click+=(_,_)=>{saveBattery=SaveBattery.IsChecked==true;ShowPower();};
        Closed+=(_,_)=>{
            powerWait.Stop();source?.RemoveHook(PowerMessage);
            foreach(nint registration in asked)UnregisterPowerSettingNotification(registration);
        };
        ReadPower();
    }
    void RestorePower(Pref p){SaveBattery.IsChecked=saveBattery=p.SaveBattery;ShowPower();}
    nint PowerMessage(nint window,int message,nint w,nint l,ref bool handled){
        // WM_POWERBROADCAST, for a status change, one of the settings above, or waking up.
        if(message==0x218)ReadPower();
        if(message==0x218 && w is 7 or 0x12)AfterSleep();
        return 0;
    }
    // Windows says it twice when a person woke the PC, and once when it woke by itself.
    long wokeAt=-60_000;
    void AfterSleep(){
        micAgain?.TrySetResult();
        if(Now-wokeAt<5000)return;
        wokeAt=Now;expectedAt=-60_000;Flow(phrase,"the PC woke up");
        _=brain.Woke();
    }
    readonly RequestMoment moment=new(()=>EngineRest.AsleepMs());
    internal static string LateQuestion(string why,string said)=>$"{why}. You said “{(said.Length>80?said[..79].TrimEnd()+"…":said)}”. Should I still do it?";
    void AskLate(string question,string said)=>
        Ask(new(null,0,null,false,Each:new(question,token=>{_=RunAfterThisTurn(said);return Task.FromResult("Okay.");})),180);
    void ReadPower(){
        powerWait.Stop();
        // Without an answer everything stays normal.
        var now=GetSystemPowerStatus(out var s)?PowerSense.Read(s.Line,s.Flags,s.Percent,s.Saver):PowerLevel.Normal;
        long wait=power.Add(now,Now);
        if(wait>0){powerWait.Interval=TimeSpan.FromMilliseconds(wait);powerWait.Start();}
        ShowPower();
    }
    void ShowPower(){
        if(Orb.Saving==OnBattery)return;
        Orb.Saving=SmallOrb.Saving=OnBattery;SyncEdges();
    }
    bool NeedsFirstPicture(nint window){
        if(window!=frontSeen){frontSeen=window;frontAt=Now;}
        return LivePictures.FirstDue(frameTarget!=window,Now-frontAt,OnBattery);
    }
    int PictureRate=>OnBattery?LivePictures.SavingRate:Desktop.FrameRate;
}
