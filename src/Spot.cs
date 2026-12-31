using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;
// Asks the local model one thing only: where in this picture is what the person named?
// It runs when neither the window's controls nor its readable words have that name, as with an icon that has none.
// The planner answers this badly. It repeats a number from the list of controls instead of a spot.
internal static partial class SmallIcon{
    internal const string Grammar="root ::= \"{\\\"point_2d\\\": [\" n \", \" n \"]}\" | \"none\"\nn ::= [0-9] [0-9]? [0-9]? [0-9]?";
    internal static string Ask(string what)=>$"Point to the {what}. Answer {{\"point_2d\": [x, y]}} with numbers from 0 to 1000, or none if it is not in the picture.";
    // Asked first, without a picture: does one of the named controls mean this? "Try again" can be the button Retry.
    internal const string PickRules="A person asks for one control in a window. You get the names of its controls. Answer with the number of the control that does what the person means, also when they use other words or describe its usual picture. Answer none if no name in the list fits. Never guess.";
    internal const string PickGrammar="root ::= \"none\" | [1-9] [0-9]? [0-9]?";
    internal static string Pick(string list,string what)=>$"Controls:\n{list}\nThe person means: {what}";
    // The check. The model says what the enlarged spot shows without hearing what was asked for. If it hears that first, it
    // agrees with nearly anything. Then a question without a picture compares the two names.
    internal const string Shows="This is one small icon from a program. What does it show? Answer with its name in one to four words.";
    internal const string YesNo="root ::= \"yes\" | \"no\"";
    internal static string Same(string shows,string what)=>$"An icon looks like: {shows}. Could someone call it the {what}? Answer yes or no.";
    // These are also names of pictures, and nothing they do is lost for good. So an icon that is asked for by one of them is looked for
    // and shown, but never pressed without a question. The whole name has to be that: "start payment" and "camera access" are not.
    internal static bool ByLook(string named)=>Regex.IsMatch(named.Trim(),@"(?i)^(?:(?:the|an?) )?(?:camera|microphone|undo|cut|mute|unmute|stop|start)(?: (?:icon|symbol|button|sign|arrow|tool|picture))*$");
    // The second check of a spot whose drawing got another name. Asked with the icon alone in the picture: is it this, and does this
    // name fit better than the one the model gave it, once in each order because it likes the first.
    internal const string FirstOrSecond="root ::= \"1\" | \"2\"";
    internal static string IsIt(string what)=>$"This is one small icon from a program. Is it the {what}? Answer yes or no.";
    internal static string Better(string one,string two)=>$"This is one small icon from a program. Which name fits it better? 1: {Bare(one)}. 2: {Bare(two)}. Answer 1 or 2.";
    // A wrong or early click on one of these costs more than a question.
    internal static bool Costly(string text)=>Regex.IsMatch(text,@"(?i)\b(?:trash|bin|delet\w*|remov\w*|eras(?!er\b)\w*|clear|send|sent|paper ?(?:air)?plane|envelope|cart|basket|buy|pay\w*|card|power|shut\w*|record\w*|call|phone|close|cross|x|exit|log ?out|sign ?out|reset|publish|post|share|submit|save|floppy|check(?: ?mark)?|tick)\b");
    // "Arrow" fits a left arrow and a right one. What was asked for in one word like these must be seen in the same word.
    static readonly Regex Exact=new(@"(?i)\b(?:\d+|left|right|up|down|upwards?|downwards?|back|backwards?|forwards?|next|previous|prev|undo|redo|in|out|on|off|top|bottom|upper|lower|middle|corner|beside|above|below|under|open|closed|full|empty|half|big|bigger|small|smaller|large|other|first|second|third|fourth|fifth|last|one|two|three|four|five|double|"+
        "red|green|blue|yellow|orange|purple|violet|pink|brown|black|white|gr[ae]y|gold|silver|dark|light)\\b");
    internal static string NoDetail(string name)=>Exact.Replace(name,"");
    internal static bool SameDetail(string named,string shows)=>
        Exact.Matches(named).All(m=>Regex.IsMatch(shows,@"(?i)\b"+Regex.Escape(m.Value)+@"\b"));
    // "Accept icon" is the word accept.
    internal static string Bare(string shows)=>Regex.Replace(shows.Trim(),@"(?i)^(?:an?|the) |(?: (?:icon|symbol|button|sign|logo))+[.]?$","").Trim();
    internal static string Unsure(string named,string shows){
        shows=Regex.Replace(shows.Trim().TrimEnd('.'),@"(?i)^(?:an?|the) ","").Trim();
        return $"I can’t find the {named} for sure, so I didn’t click."+(shows.Length is >0 and <=40?$" The nearest one looks like “{shows}”.":"");
    }
    // Windows reads round icons standing in a row as "ooo". That is no name for the spot.
    internal static bool Rings(string label)=>Regex.IsMatch(label,@"^[oO0°•\s]{2,}$");
    internal static string Question(string what,bool named,bool several=false,string calls="")=>calls!=""?$"The program calls this “{calls}”. Is that the {what} you mean?":several?$"There is more than one {what} here. Do you mean the one with the ring?":named?$"Do you mean “{what}”?":$"I think this is the {what}, but the app doesn’t name it. Should I click where the ring is?";
    internal static (int X,int Y)? Read(string reply){
        var m=Regex.Match(reply.Trim(),@"^\{""point_2d"": \[(\d{1,4}), (\d{1,4})\]\}$");
        if(!m.Success)return null;
        int x=int.Parse(m.Groups[1].Value),y=int.Parse(m.Groups[2].Value);
        return x<=1000 && y<=1000?(x,y):null;
    }
    // The part to look at again: this many points of the window around the first answer, moved to stay inside it.
    internal static Rectangle Around(Size window,(int X,int Y) at,Size part){
        int w=Math.Min(part.Width,window.Width),h=Math.Min(part.Height,window.Height);
        int x=(int)((window.Width-1)*at.X/1000d),y=(int)((window.Height-1)*at.Y/1000d);
        return new(Math.Clamp(x-w/2,0,window.Width-w),Math.Clamp(y-h/2,0,window.Height-h),w,h);
    }
    // A spot in that part, as a spot in the whole window.
    internal static (int X,int Y) Whole(Size window,Rectangle part,(int X,int Y) at)=>
        ((int)Math.Round((part.X+part.Width*at.X/1000d)*1000/Math.Max(1,window.Width-1)),(int)Math.Round((part.Y+part.Height*at.Y/1000d)*1000/Math.Max(1,window.Height-1)));
}
