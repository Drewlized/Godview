using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace DrewOrbit;

/// <summary>
/// Reads the beginning of a document as text, without the program that made it. It only reads, it follows no link in the
/// file, and it stops after a fixed amount, whatever the file says about its own size.
/// </summary>
internal static class InsideDocument
{
    internal const int MostText=6000,MostWhole=40000;
    static readonly TimeSpan Most=TimeSpan.FromSeconds(1);
    const int MostPart=4<<20;
    static readonly string[] pictures=[".png",".jpg",".jpeg",".bmp",".gif",".webp",".tif",".tiff",".heic",".heif",".jfif"];
    static readonly string[] plain=[".txt",".md",".csv",".tsv",".log",".ini",".json",".xml",".yml",".yaml",".srt",".py",".js",".ts",".cs",".cpp",".c",".h",".java",".css",".sql",".ps1",".bat",".sh"];
    static readonly string[] packed=[".docx",".docm",".dotx",".xlsx",".xlsm",".pptx",".pptm",".ppsx",".odt",".ods",".odp"];
    internal static bool Picture(string path)=>Has(pictures,path);
    internal static bool Pdf(string path)=>Has([".pdf"],path);
    internal static bool Readable(string path)=>Picture(path) || Pdf(path) || Has(plain,path) || Has(packed,path) || Has([".htm",".html",".rtf",".eml"],path);
    static bool Has(string[] endings,string path)=>endings.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);

    /// <summary>For everything but pictures and PDFs.</summary>
    internal static InsideText Read(string path,bool whole=false)
    {
        try{
            using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(file.Length==0)return new("",Why:"it is empty");
            string text=Has(packed,path)?Packed(file,Path.GetExtension(path).ToLowerInvariant(),whole?MostWhole:MostText):Text(file);
            text=Path.GetExtension(path).ToLowerInvariant() switch{".htm" or ".html"=>Html(text),".rtf"=>Rtf(text),".eml"=>Mail(text),_=>text};
            int most=whole?MostWhole:MostText;return new(text.Length>most?text[..most]:text);
        }
        catch(InvalidDataException){return new("",Why:"it is damaged or has a password");}
        // Also a page that would take too long to take apart, or a number in it that can't be one.
        catch(Exception e) when(e is XmlException or RegexMatchTimeoutException or OverflowException or FormatException){return new("",Why:"it is damaged");}
        catch(IOException e) when((e.HResult&0xffff) is 32 or 33){return new("",Why:"another app has it open");}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or NotSupportedException){return new("",Why:"Windows didn’t let me read it");}
    }
    static string Text(Stream file)
    {
        byte[] b=new byte[64<<10];int n=file.ReadAtLeast(b,b.Length,false);
        var start=b.AsSpan(0,n);
        if(start.StartsWith((byte[])[0xff,0xfe]))return Encoding.Unicode.GetString(start[2..]);
        if(start.StartsWith((byte[])[0xfe,0xff]))return Encoding.BigEndianUnicode.GetString(start[2..]);
        // A program or a picture with the wrong ending is no text.
        if(start.Contains((byte)0))return "";
        string text=Encoding.UTF8.GetString(start).TrimStart('\ufeff');
        // Older files have one byte for each letter. A cut letter at the very end doesn't make it one of them.
        return text.IndexOf('\ufffd') is >=0 and var bad && bad<text.Length-2?Encoding.Latin1.GetString(start):text;
    }
    static string Html(string text)
    {
        text=Regex.Replace(text,@"<(script|style|head|svg|noscript)\b.*?</\1\s*>|<!--.*?-->",m=>m.Value.StartsWith("<head",StringComparison.OrdinalIgnoreCase) && Regex.Match(m.Value,@"<title[^>]*>(.*?)</title",RegexOptions.IgnoreCase|RegexOptions.Singleline,Most) is {Success:true} title?title.Groups[1].Value+"\n":" ",RegexOptions.IgnoreCase|RegexOptions.Singleline,Most);
        text=Regex.Replace(text,@"<t[dh]\b[^>]*>(?<in>.*?)(?=</?t[dhr]\b|</table)",m=>" "+Regex.Replace(m.Groups["in"].Value,@"</?(?:p|div|br)\b[^>]*>|\s+"," ",RegexOptions.IgnoreCase,Most)+" ",RegexOptions.IgnoreCase|RegexOptions.Singleline,Most);
        text=Regex.Replace(text,@"<(?:br|/p|/div|/h\d|/li|/tr|/title)[^>]*>","\n",RegexOptions.IgnoreCase,Most);
        return System.Net.WebUtility.HtmlDecode(Regex.Replace(text,"<[^>]*>"," ",RegexOptions.None,Most));
    }
    static string Rtf(string text)
    {
        // The tables of fonts, colors and styles come first and hold no words of the person.
        text=Regex.Replace(text,@"\{\\(?:\*|fonttbl|colortbl|stylesheet|info|pict|generator)(?>[^{}]+|\{(?<open>)|\}(?<-open>))*(?(open)(?!))\}","",RegexOptions.None,Most);
        text=Regex.Replace(text,@"\\(?:par|line|tab|cell|row)\b ?","\n");
        text=Regex.Replace(text,@"\\'([0-9a-fA-F]{2})",m=>((char)Convert.ToByte(m.Groups[1].Value,16)).ToString());
        text=Regex.Replace(text,@"\\u(-?\d+)\??",m=>((char)(ushort)int.Parse(m.Groups[1].Value)).ToString());
        return Regex.Replace(text,@"\\[a-z]+-?\d* ?|[{}]|\\[^a-z]","",RegexOptions.IgnoreCase);
    }
    static string Mail(string text)
    {
        string head=Regex.Match(text,@"^.*?(?=\r?\n\r?\n)",RegexOptions.Singleline).Value;
        string Of(string field)=>Regex.Match(head,$@"^{field}: *(.+(?:\r?\n[ \t].+)*)",RegexOptions.IgnoreCase|RegexOptions.Multiline).Groups[1].Value;
        string from=Regex.Replace(Of("from"),"<[^>]*>|\"","").Trim(),subject=Regex.Replace(Of("subject"),@"\s+"," ").Trim();
        // Encoded words would have to be guessed. What stands there plainly is enough for most.
        return subject=="" || subject.Contains("=?") || from.Contains("=?")?"":$"Email from {from}\n{subject}\n{Of("date")}";
    }

    static string Packed(Stream file,string ending,int most)
    {
        using var zip=new ZipArchive(file,ZipArchiveMode.Read);
        var text=new StringBuilder();
        IEnumerable<string> parts=ending[1] switch{
            'd'=>["word/document.xml"],
            'o'=>["content.xml"],
            // Slides are numbered. The first ones say what it is about.
            'p'=>Enumerable.Range(1,3).Select(i=>$"ppt/slides/slide{i}.xml"),
            _=>["xl/workbook.xml","xl/sharedStrings.xml"]};
        foreach(string name in parts)if(zip.GetEntry(name) is {} part)Words(part,text,most);
        return text.ToString();
    }
    static void Words(ZipArchiveEntry part,StringBuilder text,int most)
    {
        using var from=part.Open();using var end=new Limited(from,MostPart);
        using var xml=XmlReader.Create(end,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,IgnoreComments=true,IgnoreProcessingInstructions=true});
        int cell=0;
        try{
            while(text.Length<most && xml.Read()){
                // The cells of one row belong on one line, or "Total" loses its number.
                if(xml.LocalName is "tc" or "table-cell" && !xml.IsEmptyElement)cell+=xml.NodeType==XmlNodeType.Element?1:xml.NodeType==XmlNodeType.EndElement?-1:0;
                if(cell>0 && xml.NodeType==XmlNodeType.EndElement && xml.LocalName is ("p" or "br" or "tab")){text.Append(' ');continue;}
                if(xml.NodeType==XmlNodeType.Text)text.Append(xml.Value);
                // The names of the sheets stand in an attribute.
                else if(xml.NodeType==XmlNodeType.Element && xml.LocalName=="sheet" && xml.GetAttribute("name") is {} sheet)text.Append(sheet).Append('\n');
                else if(xml.NodeType==XmlNodeType.EndElement && xml.LocalName is "p" or "h" or "si" or "tr" or "table-row" or "br" or "tab")text.Append('\n');
            }
        }catch(XmlException) when(text.Length>200){} // Cut at the limit. What was read until then is enough.
    }
    /// <summary>Ends after a number of bytes. A small packed file can unfold into an endless one.</summary>
    sealed class Limited(Stream from,int left):Stream
    {
        public override int Read(byte[] b,int at,int n){int got=from.Read(b,at,Math.Min(n,left));left-=got;return got;}
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;public override long Length=>throw new NotSupportedException();
        public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush(){}public override long Seek(long o,SeekOrigin w)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
}
