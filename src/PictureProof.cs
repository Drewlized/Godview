using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Did a click or typed text arrive? For apps that only show a picture, the picture is the one witness.
internal static class PictureProof
{
    internal const int Across=96,Down=60;
    internal enum Change{None,OnlyThere,Elsewhere,OtherWindow}

    internal static byte[] Grid(byte[] gray,int width,int height){
        var result=new byte[Across*Down];
        if(width<Across || height<Down || gray.Length!=width*height)return result;
        for(int row=0;row<Down;row++)for(int column=0;column<Across;column++){
            int left=column*width/Across,right=(column+1)*width/Across,top=row*height/Down,bottom=(row+1)*height/Down;
            long sum=0;
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++)sum+=gray[y*width+x];
            result[row*Across+column]=(byte)(sum/((right-left)*(bottom-top)));
        }
        return result;
    }
    /// <param name="first">A picture before the action.</param>
    /// <param name="second">Another one before the action. What differs between the two moves by itself.</param>
    /// <param name="x">The place of the click, 0 to 1000. A button often lights up under the mouse, which proves little.</param>
    internal static Change Compare(byte[] first,byte[] second,byte[] now,int x,int y){
        if(first.Length!=Across*Down || second.Length!=first.Length || now.Length!=first.Length)return Change.None;
        int column=Math.Min(Across-1,x*Across/1000),row=Math.Min(Down-1,y*Down/1000),there=0,elsewhere=0;
        bool Moves(int i)=>Math.Abs(first[i]-second[i])>1;
        for(int i=0;i<now.Length;i++){
            if(Math.Abs(second[i]-now[i])<=4)continue;
            int c=i%Across,r=i/Across;
            bool moving=false;
            for(int dr=-1;dr<=1 && !moving;dr++)for(int dc=-1;dc<=1 && !moving;dc++)
                if(c+dc is >=0 and <Across && r+dr is >=0 and <Down)moving=Moves((r+dr)*Across+c+dc);
            if(moving)continue;
            if(Math.Abs(c-column)<=3 && Math.Abs(r-row)<=2)there++;else elsewhere++;
        }
        // A blinking text cursor can touch two places.
        return elsewhere>=3?Change.Elsewhere:there>0?Change.OnlyThere:Change.None;
    }
    internal static string Clicked(string label,Change change){
        string what=label.Length>0?"“"+label+"”":"the marked spot";
        return change switch{
            Change.Elsewhere=>"I clicked "+what+", and the window changed.",
            Change.OtherWindow=>"I clicked "+what+" once, and another app is in front now. I can’t tell whether the click did that.",
            Change.OnlyThere=>"I clicked "+what+" once. Only that spot changed, so please check that it worked.",
            _=>"I clicked "+what+" once, but nothing changed on the screen. The app may have ignored it, or that spot isn’t a button. I didn’t click again."};
    }

    internal enum Typed{Seen,Unread,Nothing}
    static string[] Split(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]+").Select(m=>m.Value).ToArray();
    /// <summary>The typed words, among those that were not on the screen before. One misread letter is fine.</summary>
    internal static bool Shows(string text,string before,string after){
        var wanted=Split(text);
        if(wanted.Length==0)return false;
        var added=Split(after).ToList();
        foreach(string old in Split(before))added.Remove(old);
        int found=0;
        foreach(string word in wanted){
            int at=added.FindIndex(a=>a==word || word.Length>4 && !word.Any(char.IsDigit) && OneApart(word,a));
            if(at>=0){added.RemoveAt(at);found++;}
            // A different amount or time is a different sentence.
            else if(word.Any(char.IsDigit))return false;
        }
        return found*10>=wanted.Length*7;
    }
    static bool OneApart(string a,string b){
        if(Math.Abs(a.Length-b.Length)>1)return false;
        int i=0;while(i<a.Length && i<b.Length && a[i]==b[i])i++;
        return a.Length==b.Length?a[(i+1)..]==b[(i+1)..]:a.Length>b.Length?a[(i+1)..]==b[i..]:a[i..]==b[(i+1)..];
    }
    // The first word goes in alone. If nothing appears, the keys go somewhere else and the rest stays out.
    internal static (string First,string More) Start(string text){
        int end=text.IndexOf(' ');
        if(end<0)end=text.Length;
        end=Math.Min(end,12);
        if(end<text.Length && end>0 && char.IsHighSurrogate(text[end-1]))end--;
        return (text[..Math.Max(1,end)],text[Math.Max(1,end)..]);
    }
    internal static string Said(Typed result,string first)=>result switch{
        Typed.Seen=>"Typed.",
        Typed.Unread=>"I typed it and the window changed, but I can’t read the words there. Please check them.",
        _=>"I typed “"+first+"” and nothing appeared, so I kept the rest. Click into the text once, then ask me again."};

    /// <summary>
    /// A page that draws its own text, such as Google Docs, takes the keys in a box nobody can see.
    /// Only a real text box counts, never the window itself, where letters could be shortcuts.
    /// </summary>
    /// <summary>A window of its own that takes typed text, by its kind or because a text cursor blinks in it.</summary>
    internal static bool EditorWindow(string kind,string title,bool caret)=>
        kind.StartsWith("Scintilla",StringComparison.OrdinalIgnoreCase) ||
        kind=="SALFRAME" && title.EndsWith("LibreOffice Writer",StringComparison.Ordinal) ||
        caret && !kind.Contains("Console",StringComparison.OrdinalIgnoreCase) && !kind.Contains("Terminal",StringComparison.OrdinalIgnoreCase);
    internal static bool HiddenBox(string kind,bool offscreen,double width,double height,bool password,bool enabled,bool? readOnly)=>
        !password && enabled && (offscreen || width<=4 || height<=4) &&
        (kind=="Edit"?readOnly!=true:kind is "Document" or "Group" or "Custom" && readOnly==false);
}
