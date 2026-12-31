using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Turn on night light and dark mode" says "turn on" only once. Here every switch gets its own words, so that each one
/// is a request that works alone. Pure code. When one name can't be placed, the sentence stays as it was said.
/// </summary>
internal static class SwitchList
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // "Do not disturb" is a name. The word "not" in it is no doubt about the request.
    static readonly Regex quiet=new(@"\bdo not disturb(?: mode)?\b",Loose),short_=new(@"\bdnd\b",Loose);
    static readonly Regex between=new(@"(\s*,\s*(?:and\s+)?(?:then\s+|also\s+)?|\s+(?:and then|and also|and|then|plus)\s+)",Loose);
    static readonly Regex verb=new(@"^(?<verb>(?:turn|switch|put) (?:back )?(?:on|off|up|down)|enable|disable|activate|show|hide|clear|raise|lower|increase|decrease|mute|unmute) (?<name>\S.*)$",Loose);
    static readonly Regex open=new(@"^(?<verb>turn|switch|put) (?:both )?(?<name>(?!(?:on|off|up|down|to)\b)\S.*)$",Loose),end=new(@"^(?<name>\S.*?) (?<way>(?:back )?(?:on|off))$",Loose);

    /// <summary>"Dark mode", without a word that says what to do with it.</summary>
    internal static bool OnlyName(string text)=>Regex.IsMatch(text,@"^(?:the |my )?(?:dark|light|night|do not disturb|dnd)(?: ?(?:mode|theme|light))?(?: settings?)?$",Loose);
    internal static string Named(string text)=>quiet.Replace(text,"dnd");
    internal static string Said(string text)=>short_.Replace(text,"do not disturb");

    /// <param name="know">Whether these words are a request that works by itself.</param>
    internal static string Expand(string text,Func<string,bool> know)
    {
        if(text.Length>200)return text;
        string[] cut=between.Split(text);
        // The words are at the even places, what joins them at the odd ones.
        int count=(cut.Length+1)/2;
        if(count is <2 or >5)return text;
        var words=Enumerable.Range(0,count).Select(i=>cut[2*i].Trim()).ToArray();
        string used="",way="";bool changed=false;
        for(int i=0;i<count;i++){
            string said=words[i];
            if(verb.Match(said) is {Success:true} own){
                used=own.Groups["verb"].Value;way="";
                string plain=Regex.Replace(said,@"\bboth (?=(?:the |my )?\w)","",Loose);
                if(plain!=said && know(plain)){words[i]=plain;changed=true;continue;}
            }
            // "Dark mode" alone turns it on. After "turn off night light and" it means off.
            string full=used+" "+Regex.Replace(said,"^(?:also|both) ","",Loose);
            bool borrows=used!="" && !verb.IsMatch(said) && SystemJob.Read(full) is {Reads:false} && know(full);
            if(!borrows && know(said))continue;
            // "Turn night light and dark mode on": the last words say which way.
            if(open.Match(said) is {Success:true} start && Array.FindIndex(words,i+1,w=>end.IsMatch(w)) is >0 and var last && words.Skip(i+1).Take(last-i-1).All(w=>!verb.IsMatch(w) && !open.IsMatch(w))){
                used=start.Groups["verb"].Value;way=end.Match(words[last]).Groups["way"].Value;
                for(int k=i;k<=last;k++){
                    string name=k==i?start.Groups["name"].Value:k==last?end.Match(words[k]).Groups["name"].Value:words[k];
                    words[k]=used+" "+way+" "+name;
                    if(!know(words[k]))return text;
                }
                changed=true;i=last;used+=" "+way;way="";
                continue;
            }
            if(used=="" || !know(full))return text;
            words[i]=full;changed=true;
        }
        // Without a switch of Windows among them, the older rules know these sentences better.
        if(!changed || !words.Any(w=>SystemJob.Read(w) is {Reads:false}))return text;
        return string.Concat(Enumerable.Range(0,count).Select(i=>(i==0?"":cut[2*i-1])+words[i]));
    }
}
