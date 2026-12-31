namespace DrewOrbit;

internal static partial class Office
{
    /// <summary>
    /// The planner for one program, with the real program behind it. Tests replace this file.
    /// LibreOffice does it when it is in front, or when Microsoft's program isn't there or isn't open.
    /// </summary>
    internal static IOfficeJobs Jobs(FrontApp app,nint front)
    {
        if(app==FrontApp.Word){IWord word=new WordApp();return new WordJobs(Free(front,LibreOffice.Writer,()=>word.Missing()!=null,OfficeCom.Installed("Word.Application"))?new WriterApp():word,front);}
        ISlide slides=new SlideApp();return new SlideJobs(Free(front,LibreOffice.Impress,()=>slides.Missing()!=null,slides.Installed)?new ImpressApp():slides,front);
    }
    /// <summary>Excel, or LibreOffice Calc when that is in front, or when Excel isn't there or isn't open.</summary>
    internal static ISheets Sheets(nint front)
    {
        if(Google && Desktop.SheetKey(front)!="")return new GoogleSheet(key=>Desktop.SheetPage(front,key));
        var excel=new ExcelApp();
        if(!Libre || !LibreOffice.Installed)return excel;
        var open=LibreOffice.WindowsOf(LibreOffice.Calc);
        return System.Array.IndexOf(open,front)>=0 || excel.Missing()!=null && (open.Length>0 || !OfficeCom.Installed("Excel.Application"))?new CalcApp():excel;
    }
    /// <summary>The program that has this workbook open. An undo comes back to the one that was changed.</summary>
    internal static ISheets SheetsWith(string book,string sheet)
    {
        if(GoogleSheet.Mine(book))return new GoogleSheet(key=>Desktop.SheetPage(0,key??book));
        ISheets excel=new ExcelApp(),calc=new CalcApp();
        return Libre && calc.Missing()==null && !(excel.Missing()==null && excel.Find(book,sheet)!=null) && calc.Find(book,sheet)!=null?calc:excel;
    }
    static bool Free(nint front,System.Func<string,bool> kind,System.Func<bool> missing,bool installed)
    {
        // With one of the two switched off, only the other one is ever touched.
        if(!Libre || !Microsoft)return Libre;
        if(!LibreOffice.Installed)return false;
        var open=LibreOffice.WindowsOf(kind);
        return System.Array.IndexOf(open,front)>=0 || missing() && (open.Length>0 || !installed);
    }
}
