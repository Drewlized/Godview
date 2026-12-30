using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Display guides only. Windows OCR may split a sign, separator or unit
// into a separate word. Keep the original word indices for physical bounds.
internal sealed class DisplayPhrase{
    static readonly Regex Tokens=new(@"[\p{L}\p{M}\p{N}]+|[\p{Sc}+#%‰@&/=:.,-]",RegexOptions.CultureInvariant);
    readonly string[] keys;
    internal DisplayPhrase(string[] words)=>keys=words.Select(Key).ToArray();

    internal static string Key(string text){
        text=text.ToLowerInvariant().Replace('−','-').Replace('％','%').Replace('＋','+');
        text=Regex.Replace(text,@"(?<=\p{L})[-.,:](?=\p{L}|$)"," ");
        return string.Join(" ",Tokens.Matches(text).Select(m=>m.Value));
    }

    internal static bool Searchable(string key)=>key.Length>=2 || (key.Length==1 && char.IsDigit(key[0]));

    // A dropped sign can turn a negative amount into a convincing exact hit.
    // Require corroboration for a number starting with a digit, including
    // decimal amounts and percentages. Keep the small-text fallback for names.
    internal static bool NeedsAgreement(string key)=>
        key.Length>0 && char.IsDigit(key[0]) && !key.Any(char.IsLetter);

    static bool Joins(string left,string right){
        if(left.Length==0 || right.Length==0)return false;
        char a=left[^1],b=right[0];
        // A complete signed value can follow another value in the same row.
        if(right.Length>2 && b is ('-' or '+' or '#') && char.IsDigit(right[2]))return false;
        return char.IsDigit(b) && ("-+#/:.,=".Contains(a) || char.GetUnicodeCategory(a)==System.Globalization.UnicodeCategory.CurrencySymbol)
            || char.IsDigit(a) && ("%‰/:.,-".Contains(b) || char.GetUnicodeCategory(b)==System.Globalization.UnicodeCategory.CurrencySymbol)
            || left.Length==1 && char.IsLetter(a) && b is ('+' or '#')
            || a=='+' && b=='+';
    }

    internal int MatchEnd(int start,string target){
        if(keys[start].Length==0 || start>0 && Joins(keys[start-1],keys[start]))return -1;
        var remaining=target.AsSpan();
        for(int i=start;i<keys.Length;i++){
            string part=keys[i];
            if(part.Length==0)continue;
            if(!remaining.StartsWith(part,StringComparison.Ordinal))return -1;
            remaining=remaining[part.Length..];
            if(remaining.IsEmpty)
                return i+1<keys.Length && Joins(part,keys[i+1])?-1:i;
            if(remaining[0]!=' ')return -1;
            remaining=remaining[1..];
        }
        return -1;
    }
}
