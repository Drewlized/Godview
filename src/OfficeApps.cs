namespace DrewOrbit;

internal static partial class Office
{
    /// <summary>The planner for one program, with the real program behind it. Tests replace this file.</summary>
    internal static IOfficeJobs Jobs(FrontApp app,nint front)=>app switch{
        FrontApp.Word=>new WordJobs(new WordApp(),front),FrontApp.PowerPoint=>new SlideJobs(new SlideApp(),front),_=>new MailJobs(new MailApp(),front)};
}
