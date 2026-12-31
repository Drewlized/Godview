namespace DrewOrbit;

// Cloud provider and saved preferences are not exercised here.
internal sealed class Remote
{
    internal string Model=>"";
    internal bool Vision=>false;
    internal bool AllowWindow=>false;
    internal bool Talks=>false;
    internal static string Failure(int status)=>$"HTTP {status}";
    internal Task<string> Send(List<object> messages,bool planner,Action<string>? stream,CancellationToken token)=>throw new NotSupportedException();
}
internal static class OnlineBudget{internal static bool Room(Remote r)=>true;internal static string Why=>"";}static class OnlineShare{internal const long AfterMs=0;internal static bool Secret(string text)=>false;}
internal sealed class ReplyMemory
{
    internal Task<string> Read(bool cloud,bool planning,bool visual,CancellationToken token)=>throw new NotSupportedException();
}
