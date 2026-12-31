using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Writes a small workbook that Excel and LibreOffice open, without either of them. Words are written as words, so nothing from
/// a paper can become a formula. The only formulas are the sums under the table.
/// </summary>
internal static class InsideSheet
{
    internal sealed record Row(string Date,string From,decimal? Amount,string Currency,string File,string Note);
    static readonly string[] heads=["Date","From","Total","Currency","File","Note"];
    static readonly double[] wide=[12,32,13,10,34,30];
    // Characters that a workbook can't hold.
    static string X(string s)=>System.Security.SecurityElement.Escape(new string(s.Where(c=>c>=' ' && c is not ('\ufffe' or '\uffff')).ToArray()));
    static string Text(string at,string s,int style=0)=>s==""?"":$"<c r=\"{at}\" t=\"inlineStr\" s=\"{style}\"><is><t xml:space=\"preserve\">{X(s)}</t></is></c>";
    static string N(decimal v)=>v.ToString(CultureInfo.InvariantCulture);

    internal static (string Currency,decimal Sum)[] Sums(IEnumerable<Row> rows)=>rows.Where(r=>r.Amount!=null).GroupBy(r=>r.Currency).Select(g=>(g.Key,g.Sum(r=>r.Amount!.Value))).ToArray();

    /// <summary>Makes a new file. It throws when one is there already.</summary>
    internal static void Write(string path,IReadOnlyList<Row> rows)
    {
        var b=new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetPr><pageSetUpPr fitToPage=\"1\"/></sheetPr><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
        for(int i=0;i<wide.Length;i++)b.Append($"<col min=\"{i+1}\" max=\"{i+1}\" width=\"{wide[i].ToString(CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
        b.Append("</cols><sheetData><row r=\"1\">");
        for(int i=0;i<heads.Length;i++)b.Append(Text($"{(char)('A'+i)}1",heads[i],3));
        b.Append("</row>");
        int n=1;
        foreach(var r in rows){
            n++;b.Append($"<row r=\"{n}\">");
            // A day that is sure is a real date. One that could be read two ways stays as it was written.
            if(Regex.IsMatch(r.Date,@"^\d{4}-\d\d-\d\d$") && DateTime.TryParseExact(r.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day))b.Append($"<c r=\"A{n}\" s=\"1\"><v>{(day-new DateTime(1899,12,30)).Days}</v></c>");
            else b.Append(Text("A"+n,r.Date));
            b.Append(Text("B"+n,r.From));
            if(r.Amount is {} v)b.Append($"<c r=\"C{n}\" s=\"2\"><v>{N(v)}</v></c>");
            b.Append(Text("D"+n,r.Currency)).Append(Text("E"+n,r.File)).Append(Text("F"+n,r.Note)).Append("</row>");
        }
        int last=n;var sums=Sums(rows);
        foreach(var (currency,sum) in sums){
            n++;
            string only=sums.Length==1?$"SUM(C2:C{last})":currency==""?$"SUMIF(D2:D{last},\"=\",C2:C{last})":$"SUMIF(D2:D{last},\"{currency}\",C2:C{last})";
            b.Append($"<row r=\"{n}\">{Text("B"+n,sums.Length==1?"Together":currency==""?"Together without a currency":"Together in "+currency,3)}<c r=\"C{n}\" s=\"4\"><f>{X(only)}</f><v>{N(sum)}</v></c>{Text("D"+n,currency,3)}</row>");
        }
        b.Append("</sheetData><pageSetup orientation=\"landscape\" fitToHeight=\"0\"/></worksheet>");
        using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        using var zip=new ZipArchive(file,ZipArchiveMode.Create);
        void Part(string name,string text){using var w=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));w.Write(text);}
        const string head="<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>",rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships",main="http://schemas.openxmlformats.org/spreadsheetml/2006/main",kind="application/vnd.openxmlformats-officedocument.spreadsheetml.";
        Part("[Content_Types].xml",$"{head}<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"{kind}sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"{kind}worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"{kind}styles+xml\"/></Types>");
        Part("_rels/.rels",$"{head}<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
        Part("xl/workbook.xml",$"{head}<workbook xmlns=\"{main}\" xmlns:r=\"{rel}\"><sheets><sheet name=\"Papers\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
        Part("xl/_rels/workbook.xml.rels",$"{head}<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"{rel}/styles\" Target=\"styles.xml\"/></Relationships>");
        // 0 plain, 1 a day, 2 an amount, 3 bold, 4 a bold amount.
        Part("xl/styles.xml",$"{head}<styleSheet xmlns=\"{main}\"><numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"yyyy\\-mm\\-dd\"/></numFmts><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"5\"><xf xfId=\"0\"/><xf numFmtId=\"164\" applyNumberFormat=\"1\" xfId=\"0\"/><xf numFmtId=\"4\" applyNumberFormat=\"1\" xfId=\"0\"/><xf fontId=\"1\" applyFont=\"1\" xfId=\"0\"/><xf numFmtId=\"4\" fontId=\"1\" applyNumberFormat=\"1\" applyFont=\"1\" xfId=\"0\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
        Part("xl/worksheets/sheet1.xml",b.ToString());
    }
}
