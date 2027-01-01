using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// A password that is showing is ordinary text to Windows. It is known by what stands beside it, or by how it looks.
// When in doubt it stays out: the answer then says that something was left out on purpose. Pure, so it can be tested.
internal static class ScreenSecrets{
    const RegexOptions I=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Words=@"(?:pass ?(?:word|code|phrase)|pin(?: code)?|cvv|cvc|otp|one[ -]?time (?:code|password|pin)|(?:security|verification|authentication|confirmation|recovery|login|sign[ -]?in|access|backup|auth|2fa|mfa|two[ -]factor) code|api[ _-]?key|secret[ _-]?key|(?:access|refresh|auth) token|contraseña|passwort|kennwort|mot de passe|senha)";
    internal static readonly Regex Name=new(@"\b"+Words+@"\b",I);
    // A name for the box beside or below it, such as "Wi-Fi password:", and not a sentence about passwords.
    static readonly Regex Label=new(@"^(?:[\p{L}\p{N}’'-]+ ){0,3}"+Words+@"(?: \([^)]*\))?\s*[:=*]?$",I);
    static readonly Regex Inline=new(@"\b"+Words+@"\s*(?:[:=]| is:?(?= \S*[\d\p{P}]\S)|(?= \d{3,12}\b))\s*(?<it>\S+)",I);
    static readonly Regex Ordinary=new(@"^(?:https?://|www\.|[\w.+-]+@[\w-]+\.|[A-Za-z]:[\\/]|[\\/~])|\.\p{L}{2,4}$|^[\d\s.,:/$€£%+-]+$",I);

    // A short number beside "PIN" or "Security code".
    static readonly Regex Digits=new(@"^\d{3,12}$",I);

    // One word of letters with a digit or a sign in it. Addresses, file names, prices and dates are not.
    internal static bool LooksMade(string text){
        text=text.Trim();
        if(text.Length is <6 or >64 || text.Any(char.IsWhiteSpace) || Ordinary.IsMatch(text) || !text.Any(char.IsLetter))return false;
        int kinds=(text.Any(char.IsLower)?1:0)+(text.Any(char.IsUpper)?1:0)+(text.Any(c=>!char.IsLetterOrDigit(c))?1:0);
        return text.Any(char.IsDigit) || kinds==3;
    }
    // A standalone year or a four-digit order number needs a nearby label.
    static bool Credential(string text)=>!(text.Length<=4 && text.All(char.IsDigit)) && CredentialText.Contains(text) && !Regex.IsMatch(text,@"^pin \d{1,2} (?:notes?|items?|tabs?)$",I);
    static readonly Regex CodeEnd=new(@"^codes?[:=]?$",I);
    static readonly Regex CodeStart=new(@"^(?:security|verification|authentication|confirmation|recovery|login|sign-in|access|backup|auth|2fa|mfa|two-factor|one-time|time)$",I);
    // The controls without what must stay out, and the places to leave out of the words and to paint over in a picture.
    internal static (ScreenNotes.Control[] Controls,Rectangle[] Places) Hide(IReadOnlyList<ScreenNotes.Control> controls,IReadOnlyList<ScreenNotes.Word> words){
        var places=new List<Rectangle>();
        var labels=controls.Where(c=>c.Kind=="Text" && Label.IsMatch(c.Name.Trim())).Select(c=>c.Box).ToArray();
        var kept=controls.Select(c=>{
            string name=c.Name.Trim(),value=c.Value.Trim();
            if(c.Secret || Credential(name) || Credential(value) || Credential(c.Help.Trim()) ||
               c.Kind is "Edit" or "ComboBox" && (Name.IsMatch(c.Name) || Name.IsMatch(c.Help) ||
               value.Length>0 && (name.Length==0 && LooksMade(value) || labels.Any(l=>Beside(l,c.Box)))))
                c=c with{Value="",Name="",Help="",Secret=true};
            else if(c.Kind=="Edit" && !c.Secret && value.Length==0 && LooksMade(name))c=c with{Name="",Secret=true}; // Some programs give the text as the name.
            else if(!c.Secret && Inline.Match(c.Name) is {Success:true} m){
                places.Add(c.Box);
                return c with{Name=c.Name[..m.Groups["it"].Index]+"(hidden)"+c.Name[(m.Groups["it"].Index+m.Groups["it"].Length)..],Value=""};
            }
            else if(c.Kind=="Text" && (LooksMade(name) || Digits.IsMatch(name)) && labels.Any(l=>Beside(l,c.Box))){places.Add(c.Box);return c with{Name="(hidden)"};}
            if(c.Secret)places.Add(c.Box);
            return c;
        }).ToArray();
        // Drawn programs have no controls. There only the words in the picture tell.
        foreach(var w in words){
            if(Credential(w.Text.Trim()))places.Add(w.Box);
            bool code=CodeEnd.IsMatch(w.Text) && words.Any(o=>CodeStart.IsMatch(o.Text) && Beside(o.Box,w.Box));
            if(!code && !Name.IsMatch(w.Text))continue;
            bool named=code || w.Text.Equals("OTP",StringComparison.OrdinalIgnoreCase) || w.Text[^1] is ':' or '=';
            var next=words.Where(o=>o!=w && o.Box.Left>=w.Box.Right-2 && Math.Abs(Middle(o.Box)-Middle(w.Box))<w.Box.Height*.6 && o.Box.Left-w.Box.Right<w.Box.Height*12).OrderBy(o=>o.Box.Left).ToList();
            if(next.Count>0 && next[0].Text is ":" or "=" or "is" or "is:"){named|=next[0].Text!="is";next.RemoveAt(0);}
            if(next.Count>0 && (named || LooksMade(next[0].Text) || Digits.IsMatch(next[0].Text))){
                places.Add(next[0].Box);
                foreach(var part in next.Skip(1).TakeWhile(o=>o.Text.All(char.IsDigit)))places.Add(part.Box);
            }
            else if(words.Where(o=>o.Box.Top>=w.Box.Bottom-2 && o.Box.Top-w.Box.Bottom<w.Box.Height*2.5 && o.Box.Left<w.Box.Right+w.Box.Height && o.Box.Right>w.Box.Left-w.Box.Height*4).OrderBy(o=>o.Box.Top).FirstOrDefault(o=>LooksMade(o.Text) || Digits.IsMatch(o.Text)) is {} below)places.Add(below.Box);
        }
        // OCR may identify a code that accessibility exposes as several unlabeled controls.
        for(int i=0;i<kept.Length;i++){
            var c=kept[i];
            if(!c.Secret && c.Kind!="Window" && places.Any(r=>r.IntersectsWith(c.Box) && r.Contains(c.Box.Left+c.Box.Width/2,c.Box.Top+c.Box.Height/2)))
                kept[i]=c with{Name="",Help="",Value="",Secret=true};
        }
        return (kept,places.Distinct().ToArray());
    }
    static double Middle(Rectangle r)=>r.Top+r.Height/2d;
    // To the right on the same line, or right below.
    static bool Beside(Rectangle label,Rectangle box)=>
        box.Left>=label.Right-4 && box.Left-label.Right<320 && Middle(label)>box.Top-4 && Middle(label)<box.Bottom+4 ||
        box.Top>=label.Bottom-4 && box.Top-label.Bottom<label.Height*1.6+8 && box.Left<label.Right && box.Right>label.Left;
}
