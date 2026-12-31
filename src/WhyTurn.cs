namespace DrewOrbit;

// "Why was that so slow?" and one line after a real wait.
public partial class Popup
{
    readonly WhySlow why=new();
    readonly ProcessorUse processor=new();
    PcState PcNow=>new(GraphicsGuard.Paused,CardWatch.Aside,OnBattery,brain.Health.Resting,processor.SinceBegin(),processor.OwnSinceBegin());
    void WatchDelays()=>brain.Stepped=why.Model;
    string? WhyTurn(string q)=>WhySlow.Asks(q)?why.Explain(WhySlow.AsksFailure(q)):null;
    void BeginWhy(){processor.Begin();why.Begin(Now);}
    void EndWhy(bool failed)=>why.End(Now,failed,PcNow);
    // Shown with the answer, never spoken.
    string WithDelay(string shown)=>!check && !fieldMode && why.Remark(Now,PcNow) is {} line?shown.TrimEnd()+"\n"+line:shown;
}
