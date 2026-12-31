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
    /// <summary>Excel, or LibreOffice Calc when that is in front, or when Excel isn't there or isn't open.</summary>
    internal static ISheets Sheets(nint front)
    {
        var excel=new ExcelApp();
        return On && Free(front,LibreOffice.Calc,excel.Missing()!=null,OfficeCom.Installed("Excel.Application"))?new CalcApp():excel;
    }
    /// <summary>The program that has this workbook open. An undo comes back to the one that was changed.</summary>
    internal static ISheets SheetsWith(string book,string sheet)
    {
        ISheets excel=new ExcelApp(),calc=new CalcApp();
        return On && calc.Missing()==null && !(excel.Missing()==null && excel.Find(book,sheet)!=null) && calc.Find(book,sheet)!=null?calc:excel;
    }
    static bool Free(nint front,System.Func<string,bool> kind,bool missing,bool installed)
    {
        if(!LibreOffice.Installed)return false;
        var open=LibreOffice.WindowsOf(kind);
        return System.Array.IndexOf(open,front)>=0 || missing && (open.Length>0 || !installed);
    }
}
