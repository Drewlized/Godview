using System;
using System.Linq;
using System.Text;
namespace DrewOrbit;

internal interface IDictationBox
{
    /// <summary>Up to this many characters in front of the cursor, with \n for line ends. Null when the app doesn't say.</summary>
    string? Before(int most);
    /// <summary>Whether the person used the keyboard or mouse since the last call.</summary>
    bool Touched();
    /// <summary>Takes back these last characters and types the words. Throws when the box is no longer the one in use.</summary>
    void Write(string gone,string words);
    /// <summary>The app draws its text itself and never tells it, but it surely takes every key, as Google Docs does.</summary>
    bool Draws=>false;
}

// Makes the box match the dictated text with as few keys as possible. It only takes back characters that it
// typed itself and that still stand right in front of the cursor. When the person or the app changed them,
// what stands there stays, and the rest goes on from the cursor.
internal sealed class DictationTypist(IDictationBox box)
{
    const int MostBack=900;
    string shown="",locked="",last="";bool doubt;
    internal int Typed{get;private set;}
    internal int Locks{get;private set;}
    void Blinded(){Locking?.Invoke("the box tells nothing"+(told?" any more":""));blind=true;Locks++;if(last!="")locked=last;shown="";doubt=false;}
    // What such an app turns into fewer letters by itself. Taking that back would reach the person's own text.
    static readonly System.Text.RegularExpressions.Regex shorter=new(@"\.\.|--|[-=<]>|<-|\((?:c|r|tm)\)|\d/\d",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    string? seen;int mute;
    bool blind;char end=' ';
    /// <summary>The box doesn't tell what is in it. Then nobody knows what stands in front of the cursor.</summary>
    internal bool Blind(){
        if(box.Draws)return blind;
        if(blind){
            // It told its text before and does so again.
            if(told && box.Before(1)!=null){blind=false;shown="";doubt=false;}
            return blind;
        }
        // A busy browser may not answer for a moment.
        for(int i=0;box.Before(1)==null;i++){
            if(i>=(told?150:10)){Blinded();break;}
            System.Threading.Thread.Sleep(20);
        }
        return blind;
    }
    internal void Update(string wanted){
        if(Blind()){
            string more=Rest(wanted);last=locked=wanted;
            if(more.Trim()=="")return;
            if(Typed>0 && !char.IsWhiteSpace(end) && !char.IsWhiteSpace(more[0]) && !char.IsPunctuation(more[0]))more=" "+more;
            box.Write("",more);Typed+=more.Length;end=more[^1];
            return;
        }
        string now=Rest(wanted);
        if(now==shown)return;
        // The app would not say what is there right after a change. Ask again now.
        if(doubt)doubt=!Settled();
        if(shown.Length>0 && !doubt && !Mine() || doubt)Lock(ref now,wanted);
        int same=0;while(same<now.Length && same<shown.Length && now[same]==shown[same])same++;
        if(same>0 && same<now.Length && char.IsLowSurrogate(now[same]))same--;
        if(shown.Length-same>MostBack || box.Draws && shown.Length>same && shorter.IsMatch(shown[Math.Max(0,same-3)..])){Lock(ref now,wanted);same=0;}
        string add=now[same..];
        if(shown.Length==0 && locked.Length>0 && add.Length>0)add=Fit(add);
        int back=shown.Length-same;
        if(back==0 && add.Length==0){last=wanted;return;}
        if(locked.Length>0 && shown.Length==0)now=add;
        ahead=Math.Max(60,Math.Max(shown.Length,now.Length)-same+40);
        seen=box.Draws?null:box.Before(ahead);
        box.Write(shown[same..],add);hands=false;Typed+=add.Length;if(add.Length>0)end=add[^1];
        shown=now;last=wanted;fresh=Math.Max(40,now.Length-same+12);
        doubt=!Settled();if(blind)doubt=false;
    }
    // The part behind what is locked. A later reading may have changed the locked part, so look for the same place.
    string Rest(string wanted){
        if(locked=="")return wanted;
        string rest;
        if(wanted.StartsWith(locked,StringComparison.Ordinal))rest=wanted[locked.Length..];
        else rest=wanted[Behind(locked,wanted)..];
        // The first space was already fitted to the text in the box.
        if(shown.Length==0 || rest.Length==0)return rest;
        return shown[0]!=' '?rest.TrimStart(' '):rest[0]==' '?rest:" "+rest;
    }
    // Where the new text goes on behind the old one, although some words in it were read differently since: the place
    // up to where both are the most alike.
    internal static int Behind(string old,string now){
        var a=Words(old);var b=Words(now);
        string Word(string s,(int From,int To) w)=>s[w.From..w.To].Trim(DictationText.Marks).ToLowerInvariant();
        string[] x=a.Select(w=>Word(old,w)).ToArray(),y=b.Select(w=>Word(now,w)).ToArray();
        var row=Enumerable.Range(0,y.Length+1).ToArray();
        for(int i=1;i<=x.Length;i++){
            int corner=row[0];row[0]=i;
            for(int j=1;j<=y.Length;j++){int up=row[j];row[j]=Math.Min(Math.Min(up,row[j-1])+1,corner+(x[i-1]==y[j-1]?0:1));corner=up;}
        }
        // Of equal ones, the one with as many words as the old text.
        int best=Enumerable.Range(0,row.Length).OrderBy(j=>row[j]).ThenBy(j=>Math.Abs(j-x.Length)).First();
        return best==0?0:b[best-1].To;
    }
    static System.Collections.Generic.List<(int From,int To)> Words(string s){
        var all=new System.Collections.Generic.List<(int,int)>();
        for(int i=0;i<s.Length;){while(i<s.Length && char.IsWhiteSpace(s[i]))i++;int from=i;while(i<s.Length && !char.IsWhiteSpace(s[i]))i++;if(i>from)all.Add((from,i));}
        return all;
    }
    internal static Action<string>? Locking{get;set;} // Only a test listens.
    void Lock(ref string now,string wanted){
        Locking?.Invoke($"doubt {doubt}, shown “{(shown.Length>60?shown[^60..]:shown)}”, there “{box.Before(60)}”, wanted {wanted.Length} letters");
        Locks++;locked=last;shown="";doubt=false;now=Rest(wanted);
    }
    string Fit(string add){
        string? there=box.Before(1);
        // Something stands in front of the cursor, because it was typed there. A web page may say so a moment later.
        if(there==""){System.Threading.Thread.Sleep(60);there=box.Before(1);}
        if(there is null && Typed>0)there=end.ToString();
        if(there is null or "")return add;
        if(char.IsWhiteSpace(there[^1]))return add.TrimStart(' ');
        return char.IsWhiteSpace(add[0]) || char.IsPunctuation(add[0])?add:" "+add;
    }
    // Whether the end of what was typed still stands right in front of the cursor.
    bool Mine(){
        bool touched=box.Touched() || hands;if(box.Draws)return !touched;
        // A busy browser can say for a moment that the box is empty. When nobody touched anything, that is not true.
        // As long as the text still changes, letters are on their way.
        string? was=null;int still=0;
        for(int i=0;;i++){
            string? there=box.Before(60);
            if(there==null)return !touched;
            if(Same(there,shown))return true;
            touched|=i>0 && box.Touched();
            if(there==was)still++;else{still=0;was=there;}
            if(i>=250 || still>=(there=="" && !touched?250:15))return false;
            System.Threading.Thread.Sleep(20);
        }
    }
    // An app that never shows the text as it was typed is not worth waiting for each time.
    int patience=75,fresh=40,ahead=60;bool told,hands;
    bool Settled(){
        // On a busy PC Windows counts GODVIEW's own keys a moment later. Those are not the person's.
        if(box.Draws){for(int i=0,quiet=0;i<20 && quiet<3;i++){quiet=box.Touched()?0:quiet+1;System.Threading.Thread.Sleep(15);}return true;}
        // A busy app shows the letters late. As long as the text still changes, they are on their way.
        string? was=null;int still=0,reach=ahead;
        // A box that showed the words before will show these too, as long as nothing at all has come yet.
        for(int i=0;i<250 && (still<patience || told && !hands && (was==seen || was==""));i++){
            if(i%5==4)hands|=box.Touched();
            string? there=box.Before(reach);
            // The end can look right before anything was typed, when only words further in front change. So look at all of it.
            if(there==null || Same(there,shown,fresh)){if(there!=null){told|=shown.Length>2;if(i>0)patience=75;}box.Touched();return true;}
            if(there==was)still++;else{still=0;was=there;}
            System.Threading.Thread.Sleep(20);
        }
        patience=15;
        // The app changed something in it by its own rules, but the end is there.
        if(was!=null && was!=seen && Same(was,shown)){box.Touched();mute=0;return true;}
        // It never shows what was typed. After the second time it counts as a box that tells nothing.
        if(!told && was==seen && shown.Length>2 && ++mute>=2)Blinded();else if(was!=seen)mute=0;
        return false;
    }
    internal static bool Same(string there,string typed,int most=40){
        string a=Even(there),b=Even(typed);int n=Math.Min(most,Math.Min(a.Length,b.Length));
        return b.Length==0 || n>0 && a.Length>=Math.Min(b.Length,most<=40?20:most*7/10) && a[^n..]==b[^n..];
    }
    // Apps swap straight and curly marks, and show line ends and spaces in their own way.
    static string Even(string s){
        var o=new StringBuilder();
        foreach(char c in s){
            char n=c switch{'’' or '‘'=>'\'','“' or '”'=>'"','\u00a0'=>' ',_=>c};
            if(n is '\r' or '\n' or '\u200b' or '\ufeff' or '\ufffc' or ' ')continue;
            o.Append(n);
        }
        return o.ToString();
    }
}
