namespace DrewOrbit;
public static partial class Desktop
{
    internal sealed record WindowFact(nint Handle,uint Process,string Class,string Program,string App,bool Browser,bool Min,bool Max,int Screen,int Screens,System.Drawing.Rectangle Area=default);
    internal sealed record NamedWindow(string Kind,string App,string? Display=null,nint Window=0,bool Sure=false,System.Drawing.Point? At=null,string? Ask=null);
}
static class CloseRequest{internal static bool Safe(string process)=>true;}
static class Actions{internal static int? SpokenNumber(string s)=>int.TryParse(s,out int n)?n:null;}
internal sealed record PointedFile(string Path,string Folder,bool Copy,bool Ask);
