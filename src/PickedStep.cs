using System;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;
// The model picked a control, and the person did not say its whole name: "open lesson three" for "3. Drawing hands",
// "change it to six servings" for "More servings". The older rules knew only names on a list, so right picks were refused.
// Three questions decide, and none of them knows a sentence or an app:
//   - does the pick fit the request: a telling word or a number in both, and no other control fits better,
//   - is the name free of harm wherever it stands,
//   - and if it sounds like an act, is the window free of money, an account and other people.
// The last two are WindowRisk.Asks, the rule for "click this" as well, so there is only one.
public static partial class Desktop {
    static readonly string[] PickNumbers=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve"];
    static readonly string[] PickPlaces=["","first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth","eleventh","twelfth"];
    static string Digits(string word)=>Array.IndexOf(PickNumbers,word) is >0 and var n?n.ToString():Array.IndexOf(PickPlaces,word) is >0 and var p?p.ToString():
        Regex.Match(word,@"^(\d{1,3})(?:st|nd|rd|th)?$") is {Success:true} m?m.Groups[1].Value.TrimStart('0'):"";
    // Words that say how to press, or where, and nothing about which control.
    static readonly string[] HowWords=["show","view","open","page","more","your","this","that","from","with","what","here","list","item","items","find","search","click","tab","take","turn","make","change","switch","choose","select","please","back","into","them","those","these","want","only","just","there","have","like","some","where","when","will","would","could","over","hide","going","bring","give"];
    // Ways to say that something should be seen. "Watch trailer" is what "can I see the trailer" asks for.
    static readonly string[] Looks=["see","show","view","watch","play"];
    static readonly Regex WindowFrame=new(@"^(?:back|forward|reload|refresh|home|new tab|close|minimi[sz]e|maximi[sz]e|restore)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // Short words that carry nothing. Any other short word, such as "A5" or "red", is something that was asked for.
    static readonly string[] SmallWords=["the","to","a","an","my","me","our","us","it","its","in","on","of","is","so","up","off","out","for","at","by","and","or","i","you","we","he","can","let","get","go","put","see","now","all","one","ok","hey","has","do","be","s","d","ll","are","am","was","any","but","if","as","how","who","why","no","not","yes","too","oh","his","her","him","she","did","had","may","own","via","per","yet","please","around"];
    // "Open the newest one" says which place in a list, and nothing about a name. "Newest arrivals" is not it.
    internal static string WithoutPlace(string text)=>Regex.Replace(text,@"\b(?:newest|latest|oldest|most recent|first|last|top|unread) (?=(?:one|ones|e-?mail|mail|message|post|chat|entry|file|folder|item|result|video|song|track|picture|photo)\b)","",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>"Called Beach trip" was said, and this name only shares a word with it: "Beach 2023".</summary>
    internal static bool CalledOther(string goal,string label)=>Regex.Match(goal,@"\b(?:called|named|titled) [""“]?(?<n>[^,;""”]{2,60}?)[""”]?(?: (?:and|then|in|on|from|to)\b|[,;]|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) is {Success:true} m &&
        Words(m.Groups["n"].Value) is {Length:>0} named && !(" "+Words(label)+" ").Contains(" "+named+" ") && named.Split(' ').Any(w=>w.Length>2 && (" "+Words(label)+" ").Contains(" "+w+" "));
    static string[] PickWords(string text)=>Words(WithoutPlace(text)).Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>w.Length>=4 && !HowWords.Contains(w) && Digits(w)=="" ).Distinct().ToArray();
    /// <summary>How many telling words the request and the name share. A number counts when a place in a list is asked for.</summary>
    internal static int PickShares(string goal,string label){
        string[] asked=PickWords(goal),name=PickWords(label);
        int words=name.Count(n=>asked.Any(a=>SameWord(a,n)));
        // "Lesson three", "the first quiz": the number has to stand first or last in the name, where lists are counted.
        var numbers=Words(goal).Split(' ').Select(Digits).Where(d=>d!="").ToArray();
        string[] parts=Words(label).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        bool counted=parts.Length>0 && numbers.Length==1 && (Digits(parts[0])==numbers[0] || Digits(parts[^1])==numbers[0]);
        return words+(counted?1:0);
    }
    internal static bool SharesWord(string goal,string label)=>PickShares(goal,label)>0 || Mentions(goal,label);
    /// <summary>Every telling word of the name is in the request.</summary>
    internal static bool AllSaid(string goal,string label)=>PickWords(label) is {Length:>0} name && PickWords(goal) is var asked && name.All(n=>asked.Any(a=>SameWord(a,n)));
    /// <summary>The name and the request say the same, so one press is the whole job: "take me back to my location", "My location".
    /// "Six servings" is more than "More servings", and "set the quality to draft" is more than "Quality".</summary>
    internal static bool WholePick(string goal,string label)=>AllSaid(goal,label) && Times(goal)==0 && !Opposite(goal,label) &&
        PickWords(goal).Where(a=>a!="around").All(a=>PickWords(label).Any(n=>SameWord(a,n))) &&
        Words(goal).Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>w.Length<4 && Digits(w)=="" && !SmallWords.Contains(w)).All(w=>Words(label).Split(' ').Contains(w)) && Words(goal).Split(' ').Select(Digits).Where(d=>d!="").All(d=>Words(label).Split(' ').Select(Digits).Contains(d));
    /// <summary>"Show me the vegetarian recipes" went by the link "Vegetarian", and the page in front speaks of recipes. What the
    /// link did not say is there to read, so nothing is left to do. A word that is on another control is the next step instead.</summary>
    internal static bool RestIsHere(string goal,string label,(string Kind,string Name)[] controls,string[] texts){
        if(!SharesWord(goal,label) || Times(goal)>0 || Opposite(goal,label) || Words(goal).Split(' ').Any(w=>Digits(w)!="" && !Words(label).Split(' ').Select(Digits).Contains(Digits(w))))return false;
        string[] named=Words(label).Split(' ');
        var rest=Words(goal).Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>!SmallWords.Contains(w) && !HowWords.Contains(w) && !named.Any(n=>SameWord(w,n))).ToArray();
        bool In(string word,string text)=>Words(text).Split(' ').Any(t=>SameWord(word,t));
        return rest.All(w=>(texts.Any(t=>In(w,t)) || controls.Any(c=>c.Kind is "Edit" or "Document" && In(w,c.Name))) && !controls.Any(c=>c.Kind is not ("Edit" or "Document") && In(w,c.Name)));
    }
    /// <summary>"Zoom in two times", "twice". 0 when no number of times was said.</summary>
    internal static int Times(string goal)=>Regex.Match(Words(goal),@"\b(?:(?<n>\w+) (?:more )?times|(?<two>twice))\b") is {Success:true} m?
        m.Groups["two"].Success?2:int.TryParse(Digits(m.Groups["n"].Value),out int n) && n<=10?n:0:0;
    static readonly (string A,string B)[] Ways=[("in","out"),("left","right"),("up","down"),("next","previous"),("earlier","later"),("more","fewer"),("more","less"),("larger","smaller"),("bigger","smaller"),("first","last"),("start","stop"),("show","hide"),("expand","collapse"),("lock","unlock"),("newest","oldest"),("newer","older"),("increase","decrease"),("raise","lower"),("faster","slower"),("before","after"),("higher","lower"),("forward","back")];
    /// <summary>The other way round: "Zoom out" for "zoom in two times", "Later trains" for "earlier trains".</summary>
    internal static bool Opposite(string goal,string label){
        string[] q=Words(goal).Split(' '),n=Words(label).Split(' ');
        bool Against(string a,string b)=>q.Contains(a) && !q.Contains(b) && n.Contains(b) && !n.Contains(a);
        return Ways.Any(w=>Against(w.A,w.B) || Against(w.B,w.A));
    }
    /// <summary>-1 off, 1 on, 0 not said. "Hide the grid", "turn the preview off".</summary>
    internal static int Direction(string goal){
        string q=Words(goal);
        bool off=Regex.IsMatch(q,@"\b(?:hide|disable|uncheck|untick|remove|(?:turn|switch) (?:\w+ ){0,5}off|get rid of|close|stop showing)\b"),on=Regex.IsMatch(q,@"\b(?:show|enable|check|tick|display|(?:turn|switch|put) (?:\w+ ){0,5}on|bring up|open)\b");
        return off==on?(Regex.IsMatch(q,@"\b(?:only|just) (?:\w+ ){0,3}(?:see|show|list|want|the|those|with)\b") && !off?1:0):off?-1:1;
    }
    /// <summary>The model's pick fits what was asked for, better than anything else in the window. Says nothing about harm.</summary>
    internal static bool PickFits(string kind,string label,string goal,bool toggle,bool? on,string[] others){
        if(kind is not ("Button" or "MenuItem" or "TabItem" or "Hyperlink" or "ListItem" or "TreeItem" or "ComboBox" or "RadioButton" or "CheckBox") || label.Length is <2 or >120)return false;
        // "Click Schedule" names the control itself. That has its own, stricter rule (PlainNames.cs).
        if(DirectLabel(goal).Length>0)return false;
        // "The archive is a mess" may be planned, but it presses nothing.
        if(!Intent.Requests(goal) && !Intent.AsksPage(goal))return false;
        if(Intent.IsDiscussion(goal) || Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t|cancel|instead)\b"))return false;
        // A window's own frame: "go forward two months" is not the browser's Forward.
        if(WindowFrame.IsMatch(label) || CalledOther(goal,label))return false;
        int shares=PickShares(goal,label);
        if(shares==0 || Opposite(goal,label) || others.Any(o=>ControlName(o)!=ControlName(label) && PickShares(goal,o)>shares))return false;
        // Two that fit equally well are told apart by the model, but only where the names differ in more than their way:
        // "More" and "Fewer servings" both fit, and both can be put back.
        string first=Words(label).Split(' ')[0];
        // A name that begins with an action needs that action in the request: "Edit lesson" is not "open the lesson".
        if((ActingLink.IsMatch(first) || ActingStart.IsMatch(Words(label))) && !Words(goal).Split(' ').Any(w=>SameWord(w,first)) && !(Looks.Contains(first) && Words(goal).Split(' ').Any(Looks.Contains)))return false;
        if(kind=="CheckBox" || toggle){
            int way=Direction(goal);
            // Without a word for on or off there is nothing to go by. The way it already is needs no press.
            if(kind=="CheckBox" && way==0 || way!=0 && on!=null && on==(way>0))return false;
            if(!PlainTick(label,goal))return false;
            // "Hide place names" is on when they are hidden.
            if(way!=0 && Regex.IsMatch(first,@"^(?:hide|disable|show|enable)$") && kind=="CheckBox")return false;
        }
        return true;
    }
    /// <summary>"Hide the ruler" where nothing in sight is called ruler: the model opens "View" to look for it. A tab of a program
    /// only shows other controls, so it may be opened for a request. Never a tab of a browser, that is another page.</summary>
    internal static bool LooksUnder(string kind,string label,string goal,(string Kind,string Name)[] controls)=>
        kind=="TabItem" && label.Length is >=2 and <=40 && DirectLabel(goal).Length==0 && !Operator.Sequence(goal) && Intent.Requests(goal) && !Intent.IsDiscussion(goal) && !Opposite(goal,label) &&
        PickWords(goal).Length>0 && !WindowRisk.Harmful(kind,label) && !WindowRisk.Acts(label) && !controls.Any(c=>c.Kind is not ("Edit" or "Document" or "Text") && SharesWord(goal,c.Name));
    /// <summary>The pick fits, and it may not be pressed at once: one short question about exactly this control, instead of a refusal.</summary>
    internal static bool PickedAsks(string kind,string label,string goal,bool toggle,bool? on,string[] others)=>
        label.Length<=70 && !KeepsRefusal(label) && PickFits(kind,label,goal,toggle,on,others);
    /// <summary>A pick that fits, and nothing about its name or its window needs a question.</summary>
    internal static bool PickedPress(string kind,string label,string goal,bool toggle,bool? on,(string Kind,string Name)[] controls,string title,string program,string address)=>
        (PickFits(kind,label,goal,toggle,on,controls.Where(c=>c.Name!=label && c.Kind is not ("Edit" or "Document" or "Text")).Select(c=>c.Name).ToArray()) ||
         address=="" && LooksUnder(kind,label,goal,controls)) &&
        !FormatsDisk(kind,label) && PickControl.SaysChange(goal,label) && !OnlyNamesIt(kind,label,goal) && !WindowRisk.Unsaid(label,goal) && !WindowRisk.Asks(kind,label,controls,title,program,address);
    /// <summary>"Show my deposit" wants to see it. A button that only says "Deposit" makes one.</summary>
    internal static bool OnlyNamesIt(string kind,string label,string goal)
    {
        if(kind is not ("Button" or "SplitButton" or "MenuItem") || !Regex.IsMatch(label.Trim(),@"^\p{L}+$") || PickControl.SaysChange("",label))return false;
        return !Regex.IsMatch(goal,@"\b(?:click|press|tap|hit|push|select|choose)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) &&
            Regex.IsMatch(goal,@"\b(?:the|my|a|an|our|your|this|that)\s+(?:\p{L}+\s+)?"+Regex.Escape(label.Trim())+@"\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
}
