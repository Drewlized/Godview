using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What the online AI has cost this month, and the most it may cost. Reckoned here from the listed prices, so the bill can differ.</summary>
internal static class OnlineBudget
{
    internal sealed record Book([property:JsonRequired]string Month,[property:JsonRequired]double Spent,[property:JsonRequired]double Limit);
    internal const double Usual=5;
    static readonly object gate=new();
    static Book? book;
    internal static Func<DateTime> Today=()=>DateTime.Now;
    static string PathName=>AppPaths.Data("online-spending.json");
    // Dollars for a million tokens, in and out, looked up on 2026-12-31 (Terra on its own page, Luna on another site). A model that isn't here counts as an expensive one.
    static (double In,double Out) Price(Remote r)=>!r.Premium?(0,0):r.Model switch{"gpt-6.1-terra"=>(1,5),"gpt-6-luna"=>(.1,.5),_=>(8,40)};
    /// <summary>The file is there but can't be read.</summary>
    internal static bool Lost{get;private set;}
    internal static string Why{get{lock(gate){Now();return Lost?"set your monthly limit again":"monthly limit reached";}}}
    static Book Now(){
        string month=Today().ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture);
        if(book==null){
            try{book=JsonSerializer.Deserialize<Book>(File.ReadAllText(PathName));}
            catch(Exception e)when(e is FileNotFoundException or DirectoryNotFoundException){book=new(month,0,Usual);}
            catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException or NotSupportedException){}
            // What was spent, and the person's own limit, are lost. Nothing costs money until they set a limit again.
            if(book is not {Limit:>=0 and <=10000,Spent:>=0} || !Regex.IsMatch(book.Month,@"^\d{4}-\d{2}$")){book=null;Lost=true;return new(month,0,0);}
            Lost=false;
        }
        return book.Month==month?book:book=book with{Month=month,Spent=0};
    }
    static void Keep(Book next){
        book=next;Lost=false;
        try{Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);File.WriteAllText(PathName+".tmp",JsonSerializer.Serialize(next));File.Move(PathName+".tmp",PathName,true);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){} // It still counts until GODVIEW closes.
    }
    internal static Book Read(){lock(gate)return Now();}
    internal static void SetLimit(double dollars){lock(gate)Keep(Now() with{Limit=Math.Clamp(dollars,0,10000)});}
    internal static bool Room(Remote r){lock(gate)return !r.Premium || Now() is var b && b.Spent<b.Limit;}
    /// <param name="read">Tokens sent and tokens written. Null when the service didn't say: then a full picture and a long answer are counted.</param>
    internal static void Add(Remote r,(long In,long Out)? read){
        var price=Price(r);if(price==(0,0))return;
        var (sent,written)=read??(12000,1500);
        lock(gate){var b=Now();if(!Lost)Keep(b with{Spent=b.Spent+(sent*price.In+written*price.Out)/1e6});}
    }
    internal static string Said(){var b=Read();return FormattableString.Invariant($"About ${b.Spent:0.00} of ${b.Limit:0.##} used this month.");}
}
