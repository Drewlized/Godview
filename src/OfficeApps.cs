namespace DrewOrbit;

internal static partial class Office
{
    /// <summary>
    /// The planner for one program, with the real program behind it. Tests replace this file.
    /// LibreOffice does it when it is in front, or when Microsoft's program isn't there or isn't open.
    /// </summary>
    internal static IOfficeJobs Jobs(FrontApp app,nint front)
    {
        if(app==FrontApp.Word){IWord word=new WordApp();return new WordJobs(Free(front,LibreOffice.Writer,word.Missing()!=null,OfficeCom.Installed("Word.Application"))?new WriterApp():word,front);}
        ISlide slides=new SlideApp();return new SlideJobs(Free(front,LibreOffice.Impress,slides.Missing()!=null,slides.Installed)?new ImpressApp():slides,front);
    }
    static bool Free(nint front,System.Func<string,bool> kind,bool missing,bool installed)
    {
        if(!LibreOffice.Installed)return false;
        var open=LibreOffice.WindowsOf(kind);
        return System.Array.IndexOf(open,front)>=0 || missing && (open.Length>0 || !installed);
    }
}
