using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace DrewOrbit;

/// <summary>Spelling mistakes from the dictionaries that are part of Windows. Nothing leaves this PC, and nothing is remembered.</summary>
internal static class Spelling
{
    /// <summary>Null when Windows has no dictionary that fits this text.</summary>
    internal static IReadOnlyList<Misspelling>? Check(string text){
        int words=TextEdit.Words(text,new(0,text.Length)).Count;
        if(words==0)return [];
        object? made=null;
        try{
            made=Activator.CreateInstance(Type.GetTypeFromCLSID(new("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"),true)!);
            var factory=(ISpellCheckerFactory)made!;
            List<(int Start,int Length,int Kind,string New)>? best=null;ISpellChecker? checker=null;
            // The right language is the one that knows the most words of this text.
            foreach(string language in Languages()){
                if(!factory.IsSupported(language))continue;
                var each=factory.CreateSpellChecker(language);
                var wrong=Errors(each,text);
                if(best==null || wrong.Count<best.Count){best=wrong;checker=each;}
                if(best.Count==0)break;
            }
            if(best==null || checker==null || best.Count>Math.Max(3,words*3/5))return null;
            var found=new List<Misspelling>();
            foreach(var (start,length,kind,replacement) in best){
                if(kind is not (1 or 2) || start<0 || length<1 || start+length>text.Length)continue;
                string word=text.Substring(start,length);
                char before=start>0?text[start-1]:' ',after=start+length<text.Length?text[start+length]:' ';
                // Parts of an address or a file name are not words.
                if("@/\\_#.".Contains(before) || "@/\\_".Contains(after) || after=='.' && start+length+1<text.Length && char.IsLetterOrDigit(text[start+length+1]))continue;
                string lead=text[..start].TrimEnd();
                bool begins=lead=="" || ".!?…\"“(".Contains(lead[^1]) || text[..start].TrimEnd(' ','\t').EndsWith('\n');
                found.Add(new(start,length,TextEdit.Better(word,kind==2 && replacement!=""?[replacement]:Strings(checker.Suggest(begins?char.ToLower(word[0])+word[1..]:word)),begins)));
            }
            return found;
        }
        catch(Exception e)when(e is COMException or InvalidCastException or ArgumentException or TypeLoadException or UnauthorizedAccessException){return null;}
        finally{if(made!=null && Marshal.IsComObject(made))Marshal.ReleaseComObject(made);}
    }
    static IEnumerable<string> Languages(){
        var names=new List<string>{CultureInfo.CurrentUICulture.Name,CultureInfo.CurrentCulture.Name,CultureInfo.InstalledUICulture.Name};
        try{foreach(System.Windows.Forms.InputLanguage input in System.Windows.Forms.InputLanguage.InstalledInputLanguages)names.Add(input.Culture.Name);}
        catch(Exception e)when(e is ArgumentException or CultureNotFoundException){}
        names.Add("en-US");
        return names.Where(n=>n!="").Distinct(StringComparer.OrdinalIgnoreCase).Take(6);
    }
    static List<(int,int,int,string)> Errors(ISpellChecker checker,string text){
        var found=new List<(int,int,int,string)>();
        var all=checker.Check(text);
        while(found.Count<2000 && all.Next(out var error)==0 && error!=null)
            found.Add(((int)error.StartIndex(),(int)error.Length(),error.CorrectiveAction(),error.Replacement()??""));
        return found;
    }
    static List<string> Strings(IEnumString all){
        var found=new List<string>();var one=new string[1];
        while(found.Count<5 && all.Next(1,one,IntPtr.Zero)==0)found.Add(one[0]);
        return found;
    }

    [ComImport,Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpellCheckerFactory
    {
        IEnumString SupportedLanguages();
        [return:MarshalAs(UnmanagedType.Bool)] bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string language);
        ISpellChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string language);
    }
    [ComImport,Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpellChecker
    {
        [return:MarshalAs(UnmanagedType.LPWStr)] string LanguageTag();
        IEnumSpellingError Check([MarshalAs(UnmanagedType.LPWStr)] string text);
        IEnumString Suggest([MarshalAs(UnmanagedType.LPWStr)] string word);
    }
    [ComImport,Guid("803E3BD4-2828-4410-8290-418D1D73C762"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumSpellingError{[PreserveSig] int Next(out ISpellingError? error);}
    [ComImport,Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpellingError
    {
        uint StartIndex();
        uint Length();
        int CorrectiveAction();
        [return:MarshalAs(UnmanagedType.LPWStr)] string? Replacement();
    }
}
