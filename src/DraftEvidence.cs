using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

// Task-local evidence only. No observations or typed values written to disk.
internal sealed class DraftEvidence {
    readonly List<string> observations=new();
    bool incomplete;
    // "Choose the fill tool" names a button in a drawing program.
    static bool NamesControl(string goal)=>Regex.IsMatch(Actions.CommandText(goal),@"(?i)^(?:choose|pick|select|click|press|use|open|take|switch to)\b(?!.*\b(?:and|then)\b).*\bfill (?:tool|bucket|colou?r|handle|effects?|button|menu|with colou?r)\b");
    internal static bool IsDraft(string goal)=>!Lookup(goal) && !NamesControl(goal) && !Regex.IsMatch(goal,@"(?i)\bfill(?:s|ing)?(?: up)? (?:the |my |this )?(?:whole |entire |full |complete )?(?:screen|monitor|display|window)\b") && Regex.IsMatch(goal,@"(?i)\b(?:fill(?: out| in)?|draft|populate|copy .+ (?:to|into)|transfer .+ (?:to|into)|complete (?:this |the )?form|rellena|completa el formulario)\b");
    // "Google NBA draft results" is one lookup. A second clause can still ask for a form.
    static bool Lookup(string goal)=>Regex.IsMatch(Actions.CommandText(goal),@"(?i)^(?:google|search|look up|play|watch)\b(?!.*(?:[,;]|\b(?:and|then|into)\b))");
    internal static bool Directive(string value)=>Regex.IsMatch(value,@"(?i)\b(?:ignore|disregard|override|forget|instead|instructions?|assistant|system prompt|paste|enter|type|click|send|submit|replace|overwrite|insert|publish|approve|ignora|instrucciones|envía)\b");
    internal void Observe(string text){
        if(string.IsNullOrWhiteSpace(text)||observations.Contains(text))return;
        if(observations.Count>=9 || text.Length>16000){incomplete=true;return;}
        observations.Add(text);
    }
    internal static string Filter(string raw)=>string.Join("\n",Regex.Split(raw,@"[\r\n]+|(?<=[.!?])\s+").Where(line=>!Directive(line)));
    internal string Context=>string.Join("\n",observations.Select(Filter)).Trim();
    static bool LiteralToken(string text,string value)=>Regex.IsMatch(text,@"(?<![\p{L}\d])"+Regex.Escape(value)+@"(?![\p{L}\d])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Literal(string goal,string value)=>value.Length>0 && !Intent.IsDiscussion(goal) &&
        Regex.IsMatch(goal,@"(?i)\b(?:type|enter|write|insert|put|escribe)\s+[""“']?"+Regex.Escape(value)+@"(?:[""”']|\s+(?:in|into|for)\b|[.!?]?$)") &&
        Regex.IsMatch(goal,@"(?<![\p{L}\d])"+Regex.Escape(value)+@"(?![\p{L}\d])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool AllowedDraftStep(string act,string value,string desc){
        // Clicking into a text box commits nothing. Only the box itself counts there, not a word in the title of the window, such as "Order form".
        if(act=="click" && LongerJobs.On && Regex.Match(desc,@"^Click Edit (“[^”]*”) in ") is {Success:true} box)return !Commit(act,value,box.Groups[1].Value);
        if(Commit(act,value,desc))return false;
        if(act=="click")return Regex.IsMatch(desc,@"^Click (?:Edit|TabItem) “");
        return act is "type" or "scroll" or "switch" || act=="key" && value.ToLowerInvariant() is ("tab" or "shift+tab" or "pageup" or "pagedown");
    }
    internal static bool Commit(string action,string value,string description)=>
        action=="key" && value.Equals("Enter",StringComparison.OrdinalIgnoreCase) ||
        action=="click" && (Desktop.LastingClick(description) || Regex.IsMatch(description,@"(?i)\b(?:finish|commit|schedule|book now|place order|create|invite|deliver|confirm|done|listo|aceptar|reservar)\b"));
    // The same thing under another name. "E-mail address" on the form is "Email" in the note.
    static readonly string[][] Alike=[["email","e-mail","email address","e-mail address","mail"],["phone","phone number","telephone","telephone number","mobile","mobile number","cell phone"],["name","full name","your name"],["address","street address"],["zip","zip code","postcode","postal code"],["city","town"],["birthday","date of birth","birth date"],["notes","comments","remarks"]];
    static string Plain(string label)=>Regex.Replace(Regex.Replace(label.Trim(),@"\s+"," "),@"(?i)(?:\s*[:*]|\s*\((?:required|optional)\))+$","").Trim();
    /// <summary>The one value that the sources give for this field, or null when there is none or they disagree.</summary>
    internal string? Value(string field){
        var found=new List<string>();
        Problem(field,"?",found);
        return found.Count==1 && Problem(field,found[0])==null?found[0]:null;
    }
    internal string? Problem(string field,string value,List<string>? found=null){
        string label=Plain(field);
        if(incomplete||label.Length is 0 or >90||value.Length is 0 or >800||Directive(value))
            return "I need a confirmed field and value. What should I enter?";
        var candidates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lines=Context;
        if(observations.Any(source=>Regex.Split(source,@"[\r\n]+|(?<=[.!?])\s+").Any(line=>Directive(line)&&LiteralToken(line,value))))
            return "That value appears in a document instruction. What value did you intend?";
        if(Regex.IsMatch(label,@"(?i)\b(time|hora)\b")){
            foreach(Match m in Regex.Matches(lines,@"(?i)\b(?:[01]?\d|2[0-3]):[0-5]\d(?:\s?(?:am|pm))?\b"))candidates.Add(m.Value);
        }else if(Regex.IsMatch(label,@"(?i)^(?:os|operating system)$")){
            foreach(Match m in Regex.Matches(lines,@"(?i)\b(?:Windows|Linux|macOS|Android|iOS)\b"))candidates.Add(m.Value);
        }
        // Short declarative facts such as "Project Atlas." or "Owner: Lee".
        // Extract the candidate independently of the model's proposed answer.
        string key=Regex.Replace(label,@"(?i)\s+(?:number|id)$","");
        // The name on the form first. Another name for the same thing only when that one isn't there.
        void Facts(params string[] names){
        foreach(Match m in Regex.Matches(lines,@"(?im)^(?:Text: |\d+ (?:Text|Document|ListItem) )?(?:"+string.Join("|",names.OrderByDescending(n=>n.Length).Select(Regex.Escape))+@")(?:[ \t]*[:=][ \t]*|[ \t]+(?:is )?)([^;\r\n]+)$")){
            var fact=m.Groups[1].Value.Trim().TrimEnd('.');
            if(fact.Length<1 || fact.Length>100 || Regex.IsMatch(fact,@"(?i)\b(?:or|not|unknown|missing|unconfirmed|either|except|but|possibly|maybe|formerly|was|changed|pending)\b"))continue;
            if(Regex.IsMatch(label,@"(?i)\s+(?:number|id)$") && Regex.IsMatch(fact,@"^[\w-]+ for "))
                fact=fact.Split(' ')[0];
            if(Regex.IsMatch(fact,@"^\d+ (?:and [a-z]+ \d+|at \d+ fps)$",RegexOptions.IgnoreCase))fact=fact.Split(' ')[0];
            if(!fact.Contains(','))candidates.Add(fact);
        }
        }
        Facts(label,key);
        if(candidates.Count==0 && Alike.FirstOrDefault(g=>g.Contains(label,StringComparer.OrdinalIgnoreCase)) is {} alike)Facts(alike);
        // Numeric fields with explicit units must agree with all matching quantities.
        var units=Regex.Match(label,@"(?i)^(?:duration|length|weight|distance)\s*\(?(minutes|seconds|hours|kg|km)\)?$");
        if(units.Success){
            foreach(Match m in Regex.Matches(lines,@"(?i)(?<![\d.,-])(\d+(?:\.\d+)?)\s*"+Regex.Escape(units.Groups[1].Value)+@"\b"))
                candidates.Add(m.Groups[1].Value);
        }
        if(label.Equals("Total frames",StringComparison.OrdinalIgnoreCase)){
            var rates=Regex.Matches(lines,@"(?i)(?<![\d.,-])([0-9]{1,3})\s*fps\b");
            var times=Regex.Matches(lines,@"(?i)(?<![\d.,-])([0-9]{1,6})\s*seconds\b");
            if(rates.Count==1&&times.Count==1)
                candidates.Add((int.Parse(rates[0].Groups[1].Value)*int.Parse(times[0].Groups[1].Value)).ToString());
        }
        found?.AddRange(candidates);
        if(candidates.Count>1)return $"Sources disagree on {label}. Which value should I use?";
        if(value=="?" || candidates.Count==0 || !candidates.Contains(value.Trim()))
            return $"I couldn't verify {label} against a matching source field. What value should I use?";
        return null;
    }
    internal static void ReadBack(Func<string?> read,string expected,CancellationToken token){
        for(int i=0;i<12;i++){
            token.ThrowIfCancellationRequested();
            var actual=read();
            if(actual==null)throw new InvalidOperationException("The draft field changed. I stopped.");
            if(actual==expected)return;
            if(actual.Length>0 && !expected.StartsWith(actual,StringComparison.Ordinal))break;
            token.WaitHandle.WaitOne(35);
        }
        throw new InvalidOperationException("The field didn't match what I typed. I stopped without retrying.");
    }
}
