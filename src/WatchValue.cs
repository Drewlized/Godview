using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Tell me when the price changes", "when it drops below 50 dollars", "when the score changes".
// Pure code: which number is meant, how it is found again, and when it has changed. It only ever tells.
internal enum ValueRule{Changes,Down,Up,Below,Above,Reaches}
/// <summary>What is one plain word such as price. Subject is what it belongs to ("" when nothing was named). Pointed: "this", "that", "it".</summary>
internal sealed record ValueAsk(string What,ValueRule Rule,decimal Limit=0,string LimitSaid="",string Subject="",bool Pointed=false,bool LimitOr=false){
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal const string Many="A page changes in small ways all the time. Tell me which number or price to watch, or put the mouse on it.";
    const string Money="price|cost|fare|total|subtotal|bid|offer";
    const string Noun="(?:"+Money+"|score|number|value|rate|count|counter|percentage|temperature|status|position|viewers?|views|followers?|subscribers?|likes|votes|players)";
    // "The price", "this price", "the bitcoin price", "the price of the blue jacket", "it".
    const string Named=@"(?:(?<this>it|this|that)|(?:(?<this>this|that)|the|its|my)? ?(?:(?<before>(?!(?:the|this|that|its|my|a|an)\b)[\p{L}\p{N}][\p{L}\p{N}'-]*(?: [\p{L}\p{N}'-]+){0,2}) )??(?<what>"+Noun+@")(?: (?:number|count))?(?: (?:of|for|on|in) (?:(?:the|this|that|my) )?(?<after>[\p{L}\p{N}][\p{L}\p{N}' -]{0,40}?))?)";
    const string Have="(?:(?:ever|finally|just|actually) )?(?:(?:is|are|'s|has|have|gets?|goes|go)(?: (?:been|now|finally|just|gone|ever))* )?";
    const string AnyWay="(?:changes?|changed|updates?|updated|moves?|moved|different)";
    const string Falls="(?:drops?|dropped|falls?|fallen|decreases?|decreased|sinks?|down|lower|cheaper|smaller|less|reduced|comes? down|came down)";
    const string Rises="(?:rises?|risen|increases?|increased|climbs?|climbed|up|higher|bigger|more expensive|more)";
    const string Digits=@"(?:[$€£¥₹] ?)?\d[\d,. ]*(?:k|m)?(?: ?(?:[$€£%]|hundred|thousand|million|dollars?|bucks|euros?|pounds?|percent|points?|degrees|cents))*";
    const string Spelled="(?:(?:a|and|zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred|thousand|million|dollars?|bucks|euros?|pounds?|percent|points?|degrees|cents)[ -]?)+";
    static readonly Regex
        limit=new("^"+Named+" ?"+Have+"(?:"+Falls+"|"+Rises+")? ?(?:(?<way>below|under(?:neath)?|less than|lower than|cheaper than|down to|above|over|more than|higher than|past|up to|reaches|reached|hits?|to) )?(?<n>"+Digits+"|"+Spelled+")(?: or (?<or>less|lower|below|under|more|higher|above))?$",Options),
        change=new("^"+Named+" ?"+Have+"(?:any |even )?(?:(?<any>"+AnyWay+")|(?<down>"+Falls+")|(?<up>"+Rises+"))(?: (?:again|at all|there|a bit|a little|a lot|in price|than (?:now|before|today|it is(?: now)?|that|this)))?$",Options),
        costs=new("^(?:(?<this>it|this|that)|(?:the|my) (?<after>[\\p{L}\\p{N}][\\p{L}\\p{N}' -]{0,40}?)) (?:costs?|is (?:selling|going) for|sells? for) (?<way>less|more|under|over|below|above)(?: than)? (?<n>"+Digits+"|"+Spelled+")$",Options),
        fresh=new("^(?:there(?:'s| is)|(?:i|you) (?:see|get)) (?:a|an|another) (?:new |different |(?<down>lower |better )|(?<up>higher ))?(?<what>"+Noun+")$|^they (?:(?<any>change|update)|(?<down>lower|drop|cut|reduce)|(?<up>raise|increase)) (?:the|its|this|that) (?<what>"+Noun+")$",Options),
        page=new(@"^(?:the|this|that|my) (?:whole )?(?:page|site|website|web ?page|window|screen) "+Have+AnyWay+"$",Options),
        // Never watched, whatever the window is.
        secret=new(@"\b(?:pass ?(?:word|code|phrase)|pin|cvv|cvc|security|verification|code|balance|account|bank)\b",Options),
        // Numbers that belong to a person or a card. "The price of the graphics card" is none of them.
        owned=new(@"\b(?:cards?|credit|debit|ssn|social|routing|iban|sort|passport|licen[sc]e|keys?|serial|tax|member(?:ship)?|policy|insurance|phone|mobile|id|identity|driver'?s?|customer|reference|tracking)\b",Options),
        // "When the price dropped" asks about earlier. "When it has dropped" waits.
        earlier=new(@"^(?!.*\b(?:is|are|has|have|gets?|been|goes|go)\b).*\b(?:changed|updated|moved|dropped|decreased|reduced|increased|climbed|reached|came down)\b",Options),
        noSubject=new("^(?:it|this|that|here|there|(?:the |this |that )?(?:page|site|website|window|screen|item|product|thing|one|listing|article))$",Options);

    /// <summary>Null when the words name no price or number. A problem only for what can't be watched.</summary>
    internal static (ValueAsk? Ask,string? Problem) Read(string happens){
        string s=Regex.Replace(happens.Trim().Replace('’','\''),@"(?<=[\p{L}\d])'s (?=[\p{L}])",m=>Regex.IsMatch(happens[..m.Index],@"^(?:it|this|that|the \w+)$",Options)?" is ":m.Value,Options);
        if(s.Length>140 || Regex.IsMatch(s,@"\b(?:was|were|did|had|used to)\b",Options) || earlier.IsMatch(s))return default; // About earlier.
        if(page.IsMatch(s))return (null,Many);
        var m=limit.Match(s);
        if(m.Success && (m.Groups["way"].Success || m.Groups["or"].Success) && NumberOf(m.Groups["n"].Value) is {} n){
            string way=m.Groups["way"].Value.ToLowerInvariant(),or=m.Groups["or"].Value.ToLowerInvariant();
            var rule=Regex.IsMatch(or,"^(?:less|lower|below|under)$") || way is "below" or "under" or "underneath" or "less than" or "lower than" or "cheaper than"?ValueRule.Below:
                or!="" || way is "above" or "over" or "more than" or "higher than" or "past"?ValueRule.Above:ValueRule.Reaches;
            var (made,why)=Make(m,rule,n,m.Groups["n"].Value.Trim());
            return (made==null?null:made with{LimitOr=or!=""},why);
        }
        m=costs.Match(s);
        if(m.Success && NumberOf(m.Groups["n"].Value) is {} cost){
            var (made,why)=Make(m,m.Groups["way"].Value.ToLowerInvariant() is "less" or "under" or "below"?ValueRule.Below:ValueRule.Above,cost,m.Groups["n"].Value.Trim());
            return (made==null?null:made with{What="price"},why);
        }
        m=change.Match(s);
        if(!m.Success)m=fresh.Match(s);
        if(!m.Success)return default;
        return Make(m,m.Groups["down"].Success?ValueRule.Down:m.Groups["up"].Success?ValueRule.Up:ValueRule.Changes,0,"");
    }
    static (ValueAsk?,string?) Make(Match m,ValueRule rule,decimal n,string said){
        string what=m.Groups["what"].Value.ToLowerInvariant(),subject=m.Groups["after"].Value;
        // "Tell me when it is up", "when that is down", "when this moves": a server, a friend, anything. No number is meant.
        if(what=="" && (rule is ValueRule.Down or ValueRule.Up) && Regex.IsMatch(m.Value,@"\b(?:is|are|'s|has been|gets) (?:now |finally )?(?:up|down|less|more|bigger|smaller)$",Options))return default;
        if(subject=="")subject=m.Groups["before"].Value;
        if(secret.IsMatch(m.Value) || what is "number" or "value" or "count" or "" && owned.IsMatch(m.Value))return default;
        if(noSubject.IsMatch(subject))subject="";
        return (new(what,rule,n,said,subject,m.Groups["this"].Success || what=="" ),null);
    }
    internal bool MoneyOnly=>Regex.IsMatch(What,"^(?:"+Money+")$") || Regex.IsMatch(LimitSaid,@"[$€£¥₹]|\b(?:dollars?|bucks|euros?|pounds)\b",Options);
    internal bool Words=>What=="status";
    internal string Name=>What==""?"that number":"the "+What;
    internal string Thing=>Name+" to "+Rule switch{ValueRule.Down=>"go down",ValueRule.Up=>"go up",_ when LimitOr=>"be "+LimitSaid+(Rule==ValueRule.Below?" or less":" or more"),ValueRule.Below=>"go below "+LimitSaid,ValueRule.Above=>"go above "+LimitSaid,ValueRule.Reaches=>"reach "+LimitSaid,_=>"change"};

    static readonly string[] small="zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');
    static readonly string[] tens="- - twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');
    /// <summary>"$1,299.50", "50 dollars", "a hundred and twenty bucks", "50k".</summary>
    internal static decimal? NumberOf(string said){
        string s=Regex.Replace(said.ToLowerInvariant(),@"[$€£¥₹%]|\b(?:dollars?|bucks|euros?|pounds?|percent|points?|degrees|and)\b"," ").Trim();
        decimal times=1;
        if(Regex.Match(said.Trim(),@"^(?<n>.+?) ?cents$",Options) is {Success:true} c)return NumberOf(c.Groups["n"].Value) is {} few?few/100:null;
        if(Regex.Match(s,@"^(?<d>\d[\d,. ]*?) ?(?<k>k|m|hundred|thousand|million)?$") is {Success:true} d){
            times=d.Groups["k"].Value switch{"hundred"=>100,"k" or "thousand"=>1000,"m" or "million"=>1000000,_=>1};
            return ValueText.Number(d.Groups["d"].Value.Trim().TrimEnd('.',','),false)*times;
        }
        decimal all=0,part=0;bool any=false;
        foreach(string w in s.Split([' ','-'],StringSplitOptions.RemoveEmptyEntries)){
            int a=Array.IndexOf(small,w),b=Array.IndexOf(tens,w);
            if(a>=0)part+=a;else if(b>1)part+=b*10;else if(w=="a")part+=1;
            else if(w=="hundred")part=(part==0?1:part)*100;
            else if(w is "thousand" or "million"){all+=(part==0?1:part)*(w=="million"?1000000:1000);part=0;}
            else return null;
            any=true;
        }
        return any && s!="a"?all+part:null;
    }
}

/// <summary>One piece of text in the watched window. It is looked at and forgotten. Id is Windows' own number of the piece.</summary>
internal sealed record SeenText(string Text,double X,double Y,double W,double H,string Id="");
/// <summary>A number as it stands there. Around is the text with its numbers taken out, as a number of its own.</summary>
/// By says which words stand beside it: they tell this lamp from the next one. They stay in memory only while it is watched.
internal sealed record SeenNumber(string Shown,decimal? Value,string Unit,string Id,int At,double X,double Y,double W,double H,string Around){
    internal (char Side,string Words)[] By{get;init;}=[];
}

internal static class ValueText{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Num=@"\d{1,3}(?:[,.'\u00A0\u202F ]\d{3})+(?:[.,]\d{1,2})?(?!\d)|\d+(?:[.,]\d+)?";
    static readonly Regex
        money=new(@"(?<![\p{L}\d.,])(?<u>(?:US|CA|AU|C|A)?\$|[€£¥₹]|USD|EUR|GBP|CHF) ?(?<n>"+Num+@")(?<k>[KMB]\b)?|(?<![\p{L}\d.,/:-])(?<n>"+Num+@")(?<k>[KMB])? ?(?<u>[€£¥₹$]|USD\b|EUR\b|GBP\b|CHF\b|kr\b|zł)",RegexOptions.CultureInvariant),
        pair=new(@"(?<![\d:/.–-])(?<n>\d{1,3} ?[-–:] ?\d{1,3})(?![\d:/.–-]|\s?[ap]\.?m)",Options),
        plain=new(@"(?<![\p{L}\d.,/:#–]|\d[-–])[-+−]?(?<n>"+Num+@")(?<k>[KMB]\b)? ?(?<u>%|°[CF]?)?(?![\d/:]|[-–]\d|\p{L})",Options),
        // The old price beside the new one, the postage, the monthly part and what is saved.
        other=new(@"\b(?:was|were|before|list(?: price)?|rrp|msrp|uvp|originally?|regular(?:ly)?|you save|save|saving|off|shipping|delivery|postage|per (?:month|week|day|unit|item)|/ ?(?:mo|month|week|ea|kg|lb|oz)|a month|monthly|coupon|deposit|instal?lments?|tax(?:es)?|fees?)\b|/ ?(?:mo|kg|lb|oz)\b",Options);
    /// <summary>"1,299.00", "1.299,00", "1 299", "49,99". A single dot before three digits is a thousand only in the European way.</summary>
    internal static decimal? Number(string s,bool european){
        s=Regex.Replace(s,@"['\u00A0\u202F ]","");
        int dot=s.LastIndexOf('.'),comma=s.LastIndexOf(',');
        char? point=dot>=0 && comma>=0?dot>comma?'.':',':dot>=0?s.Count(c=>c=='.')>1 || european && s.Length-dot==4?null:'.':comma>=0?s.Count(c=>c==',')>1 || s.Length-comma==4?null:',':null;
        string clean=string.Concat(s.Where(c=>char.IsDigit(c) || c==point)).Replace(',','.');
        return decimal.TryParse(clean,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)?n:null;
    }
    static string Unit(string u)=>u.ToUpperInvariant() switch{"US$" or "USD"=>"$","EUR"=>"€","GBP"=>"£",var x=>x};
    // Pages cut a price into pieces: "$", "49", "99". Pieces that touch on one line are one number.
    internal static List<SeenText> Joined(IEnumerable<SeenText> all){
        var done=new List<SeenText>();
        foreach(var t in all.Where(t=>t.Text.Trim().Length>0 && t.W>0 && t.H>0).OrderBy(t=>t.X)){
            string text=t.Text.Trim();
            int left=done.FindLastIndex(l=>Math.Min(l.Y+l.H,t.Y+t.H)-Math.Max(l.Y,t.Y)>=Math.Min(l.H,t.H)*0.5 && t.X-(l.X+l.W)<=Math.Max(l.H,t.H)*0.3 && t.X-(l.X+l.W)>=-3 && t.X>l.X);
            if(left>=0 && done[left] is var before && before.Text.Length<=16 && text.Length<=12 && Regex.IsMatch(before.Text,@"(?:[$€£¥₹]|\d|\d[.,])$") && Regex.IsMatch(text,@"^(?:\d|[.,]\d|[.,]$|[$€£¥₹%])")){
                bool cents=Regex.IsMatch(before.Text,@"[$€£]? ?\d[\d,]*$") && Regex.IsMatch(text,@"^\d\d$") && t.H<before.H*0.85;
                done[left]=before with{Text=before.Text+(cents?".":"")+text,Y=Math.Min(before.Y,t.Y),H=Math.Max(before.H,t.H),W=t.X+t.W-before.X};
                continue;
            }
            done.Add(t with{Text=text});
        }
        return done;
    }
    internal static string Around(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant(),@"\d[\d,.'\u00A0 ]*","#"),@"\s+"," ").Trim();
    internal static IEnumerable<SeenNumber> Numbers(SeenText t,bool moneyOnly,bool pairs){
        if(t.Text.Length>200)yield break;
        int at=0;string around=Around(t.Text);
        bool cash=money.IsMatch(t.Text);
        if(pairs && !cash)foreach(Match m in pair.Matches(t.Text))yield return new(Regex.Replace(m.Groups["n"].Value," ",""),null,"",t.Id,at++,t.X,t.Y,t.W,t.H,around);
        if(at>0)yield break;
        foreach(Match m in cash?money.Matches(t.Text):moneyOnly?Enumerable.Empty<Match>():plain.Matches(t.Text)){
            string unit=Unit(m.Groups["u"].Value);
            decimal? v=Number(m.Groups["n"].Value,unit is "€" or "kr" or "zł");
            if(v!=null)v*=m.Groups["k"].Value.ToUpperInvariant() switch{"K"=>1000,"M"=>1000000,"B"=>1000000000,_=>1};
            if(v!=null && Regex.IsMatch(m.Value,"^[-−]"))v=-v;
            yield return new(m.Value.Trim(),v,unit,t.Id,at++,t.X,t.Y,t.W,t.H,around);
        }
    }
    internal static bool Other(string text)=>other.IsMatch(text);
}

/// <summary>Finds the number that is meant, and finds the same one again at the next look.</summary>
internal static class ValuePick{
    static bool Has(string text,string word)=>word.Length>0 && Regex.IsMatch(text,@"(?<![\p{L}\p{N}])"+Regex.Escape(word.TrimEnd('s'))+@"(?:e?s)?(?![\p{L}\p{N}])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool SameLine(SeenText a,double y,double h)=>Math.Min(a.Y+a.H,y+h)-Math.Max(a.Y,y)>=Math.Min(a.H,h)*0.4;
    // A label counts for the number to its right, or for the one right below or above it.
    static bool Labels(SeenText label,SeenNumber n)=>
        SameLine(label,n.Y,n.H) && n.X>=label.X+label.W-4 && n.X-(label.X+label.W)<=260 ||
        Math.Min(label.X+label.W,n.X+n.W)-Math.Max(label.X,n.X)>0 && (n.Y>=label.Y+label.H-4 && n.Y-(label.Y+label.H)<=Math.Max(label.H,n.H)*1.6 || label.Y>=n.Y+n.H-4 && label.Y-(n.Y+n.H)<=Math.Max(label.H,n.H)*0.8);
    static SeenNumber Word(SeenText t,string label)=>new(t.Text,null,"word",t.Id,0,t.X,t.Y,t.W,t.H,label);

    // Words that stand beside every price say nothing about which one it is.
    static readonly Regex general=new(@"\b(?:price|cost|total|subtotal|value|number|score|status|now|only|from|for|each|sale|usd|eur|gbp|chf|the|is|current|today|new|our|your)\b|[^\p{L}]+",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool Says(string words)=>general.Replace(words,"").Length>=3;
    static (char Side,double Gap)? Beside(SeenText t,SeenNumber n){
        if(SameLine(t,n.Y,n.H))return t.X+t.W<=n.X+4?('l',Math.Max(0,n.X-t.X-t.W)):t.X>=n.X+n.W-4?('r',t.X-n.X-n.W):null;
        bool under=Math.Min(t.X+t.W,n.X+n.W)-Math.Max(t.X,n.X)>0 || Math.Abs(t.X-n.X)<=40;
        return !under?null:t.Y+t.H<=n.Y+4?('a',Math.Max(0,n.Y-t.Y-t.H)):t.Y>=n.Y+n.H-4?('b',Math.Max(0,t.Y-n.Y-n.H)):null;
    }
    static bool Own(SeenText t,SeenNumber n)=>t.X==n.X && t.Y==n.Y;
    // The name of a thing is what stands nearest to its price, and only once in the window.
    static SeenNumber With(List<SeenText> all,SeenNumber n){
        if(Says(n.Around) && all.Count(t=>ValueText.Around(t.Text)==n.Around)==1)return n;
        var words=all.Where(t=>!Own(t,n) && t.Text.Length<=200).Select(t=>(T:t,W:ValueText.Around(t.Text))).Where(p=>Says(p.W)).ToArray();
        var by=words.Where(p=>words.Count(o=>o.W==p.W)==1).Select(p=>(p.W,B:Beside(p.T,n))).Where(p=>p.B is {Gap:<=400} b && (b.Side is 'l' or 'r' || b.Gap<=160)).OrderBy(p=>p.B!.Value.Gap).ToArray();
        return n with{By=by.Where(p=>p.B!.Value.Gap<=by[0].B!.Value.Gap*1.5+8).Select(p=>(p.B!.Value.Side,p.W)).ToArray()};
    }
    // The same words on the same side, and no other price in between.
    static bool Fits(List<SeenText> all,SeenNumber n,SeenNumber was)=>was.By.All(by=>all.Any(t=>!Own(t,n) && ValueText.Around(t.Text)==by.Words && Beside(t,n) is {} at && at.Side==by.Side &&
        !all.Any(o=>!Own(o,n) && !ReferenceEquals(o,t) && !ValueText.Other(o.Text) && Beside(o,n) is {} there && there.Side==at.Side && there.Gap<at.Gap && ValueText.Numbers(o,was.Unit is not ("" or "%"),was.Value==null).Any(x=>x.Unit==was.Unit))));

    internal static (SeenNumber? Number,string Problem) Find(IReadOnlyList<SeenText> seen,string title,ValueAsk ask,(double X,double Y)? mouse){
        var all=ValueText.Joined(seen);
        var (number,problem)=Meant(all,title,ask,mouse);
        return (number==null || ask.Words?number:With(all,number),problem);
    }
    static (SeenNumber? Number,string Problem) Meant(List<SeenText> all,string title,ValueAsk ask,(double X,double Y)? mouse){
        if(ask.Words)return Status(all,ask,mouse);
        bool cash=ask.MoneyOnly;
        var numbers=all.SelectMany(t=>ValueText.Numbers(t,cash,ask.What=="score").Select(n=>(Text:t,N:n))).ToList();
        // What the mouse is on is meant, whatever else is there. The smallest piece, not the box around it.
        if(mouse is var (x,y)){
            var under=numbers.Where(p=>x>=p.N.X-6 && x<=p.N.X+p.N.W+6 && y>=p.N.Y-6 && y<=p.N.Y+p.N.H+6).OrderBy(p=>p.N.W*p.N.H).ToArray();
            if(under.Length>0 && under.Count(p=>ReferenceEquals(p.Text,under[0].Text))==1)return (under[0].N,"");
        }
        // "2-1" is a score before a clock or a shirt number is one.
        if(ask.What=="score" && numbers.Any(p=>Dashed(p.N)))numbers=numbers.Where(p=>Dashed(p.N)).ToList();
        static bool Dashed(SeenNumber n)=>n.Value==null && !n.Shown.Contains(':');
        // In the same text, then on the same line, then above or below it.
        List<(SeenText Text,SeenNumber N)> Beside(string word,int longest){
            var own=numbers.Where(p=>Has(p.Text.Text,word)).ToList();
            var labels=all.Where(t=>t.Text.Length<=longest && Has(t.Text,word)).ToArray();
            if(own.Count==0)own=numbers.Where(p=>labels.Any(t=>SameLine(t,p.N.Y,p.N.H) && Labels(t,p.N))).ToList();
            return own.Count>0?own:numbers.Where(p=>labels.Any(t=>Labels(t,p.N))).ToList();
        }
        const string point=" Put the mouse on it and ask again.";
        if(ask.What=="" && !cash){numbers=numbers.Where(p=>p.N.Unit is not ("" or "%")).ToList();cash=true;} // "It" is a price before it is a year or a page number.
        if(ask.Subject!=""){
            var rows=Beside(ask.Subject,200);
            if(rows.Count>0)numbers=rows;
            else if(!Has(title,ask.Subject) && !all.Any(t=>Has(t.Text,ask.Subject)))return (null,$"I can’t see “{ask.Subject}” in the window in front.");
        }
        if(cash){
            var now=numbers.Where(p=>!ValueText.Other(p.Text.Text) && !all.Any(t=>!ReferenceEquals(t,p.Text) && t.Text.Length<=24 && ValueText.Other(t.Text) && SameLine(t,p.N.Y,p.N.H) && p.N.X>=t.X+t.W-4 && p.N.X-(t.X+t.W)<=40)).ToList();
            if(now.Count>0)numbers=now;
        }
        if(numbers.Count==0)return (null,$"I can’t read {(cash?"a price":"that number")} in the window in front."+point);
        // Its own word beside it settles it: "Total", "Price", "1,204 viewers".
        if(ask.What!=""){
            var named=Beside(ask.What,40);
            if(named.Count>0)numbers=named;
            else if(!cash && ask.What is not ("score" or "number" or "value"))return (null,$"I can’t see {ask.Name} in the window in front."+point);
        }
        // The same number twice is one number.
        var by=numbers.GroupBy(p=>(p.N.Value,p.N.Value==null?p.N.Shown:"")).Select(g=>g.OrderByDescending(p=>p.N.H).First().N).OrderByDescending(n=>n.H).ToArray();
        if(by.Length==1 || cash && by[0].H>=by[1].H*1.25)return (by[0],"");
        return (null,$"I see {by.Length} {(cash?"prices":"numbers")} there, so I can’t tell which one you mean."+point);
    }
    static (SeenNumber?,string) Status(List<SeenText> all,ValueAsk ask,(double X,double Y)? mouse){
        var found=new List<SeenNumber>();
        foreach(var t in all.Where(t=>t.Text.Length<=80 && Has(t.Text,ask.What))){
            if(Regex.Match(t.Text,@"^[^:]{0,30}\bstatus ?[:–-] ?\S",RegexOptions.IgnoreCase).Success){found.Add(Word(t,"status:"));continue;}
            if(t.Text.Length>30)continue;
            var next=all.Where(o=>!ReferenceEquals(o,t) && o.Text.Length<=60 && Labels(t,Word(o,"")) && o.Y>=t.Y-t.H).OrderBy(o=>SameLine(o,t.Y,t.H)?0:1).ThenBy(o=>Math.Abs(o.X-t.X)+Math.Abs(o.Y-t.Y)).FirstOrDefault();
            if(next!=null)found.Add(Word(next,"status"));
        }
        if(mouse is var (x,y) && found.FirstOrDefault(n=>x>=n.X-6 && x<=n.X+n.W+6 && y>=n.Y-6 && y<=n.Y+n.H+6) is {} at)return (at,"");
        return found.Count==1?(found[0],""):(null,found.Count==0?"I can’t see a status in the window in front.":$"I see {found.Count} there, so I can’t tell which status you mean. Put the mouse on it and ask again.");
    }
    /// <summary>Null when it can't be seen for sure. Another number is never taken for it.</summary>
    internal static SeenNumber? Again(IReadOnlyList<SeenText> seen,SeenNumber was,ValueAsk ask){
        var all=ValueText.Joined(seen);
        SeenNumber[] numbers;
        if(ask.Words){
            // Its place is what stays, or the piece itself.
            if(Status(all,ask,null).Item1 is {} one)return one;
            numbers=all.Where(t=>t.Text.Length<=80).Select(t=>Word(t,was.Around)).ToArray();
        }else numbers=all.SelectMany(t=>ValueText.Numbers(t,was.Unit is not ("" or "%"),was.Value==null)).Where(n=>n.Unit==was.Unit && (n.Value==null)==(was.Value==null)).ToArray();
        // A list can use the same row for something else, so the words around it have to be the same too.
        // A page or a list can also put another thing into the same place and keep the Id, so its name has to stand beside it as before.
        var same=numbers.Where(n=>n.Around==was.Around && n.At==was.At && (ask.Words || Fits(all,n,was))).Select(n=>n with{By=was.By}).ToArray();
        bool Size(SeenNumber n)=>n.H>=was.H*0.75 && n.H<=was.H*1.34;
        bool Near(SeenNumber n)=>Math.Abs(n.X-was.X)<=40 && Math.Abs(n.Y-was.Y)<=30 && Size(n);
        // With no name anywhere, only the same piece in the same place counts.
        bool named=ask.Words || was.By.Length>0 || Says(was.Around);
        if(was.Id!="" && same.FirstOrDefault(n=>n.Id==was.Id && (named || Near(n))) is {} own)return own;
        if(!named)return null;
        if(!ask.Words && same.Length==1 && (Says(was.Around) || Size(same[0])))return same[0];
        var near=same.Where(Near).ToArray();
        return near.Length==1?near[0]:null;
    }
}

internal sealed class ValueWatch{
    readonly ValueAsk ask;SeenNumber last;readonly bool down;
    SeenNumber? maybe;int closed;
    internal ValueWatch(ValueAsk ask,SeenNumber first){this.ask=ask;last=first;down=first.Value>ask.Limit;}
    static bool Same(SeenNumber a,SeenNumber b)=>a.Value!=null && b.Value!=null?a.Value==b.Value:a.Shown.Equals(b.Shown,StringComparison.OrdinalIgnoreCase);
    // What was asked for holds already, or a sort of number that has no size.
    internal string? Not=>ask.Rule==ValueRule.Changes?null:
        last.Value is not {} v?"I can only tell you when that changes, not when it goes up or down.":
        ask.Rule is not (ValueRule.Down or ValueRule.Up) && Holds(v)?$"{Name} is already {last.Shown}.":null;
    bool Holds(decimal v)=>ask.Rule switch{ValueRule.Below=>v<ask.Limit || ask.LimitOr && v==ask.Limit,ValueRule.Above=>v>ask.Limit || ask.LimitOr && v==ask.Limit,ValueRule.Reaches=>down?v<=ask.Limit:v>=ask.Limit,ValueRule.Down=>v<last.Value,ValueRule.Up=>v>last.Value,_=>true};
    string Name=>char.ToUpperInvariant(ask.Name[0])+ask.Name[1..];
    internal WatchNews? Look(WindowSight now){
        if(!now.Open)return ++closed<2?null:new(WatchEnd.Closed,"That window was closed, so I stopped watching.");
        closed=0;
        if(!now.Readable || now.Number is not {} n){maybe=null;return null;}
        if(Same(n,last)){last=n;maybe=null;return null;}
        // Twice, because a page can show half a number while it draws. A price that never stands still counts as well.
        if(maybe==null){maybe=n;return null;}
        if(ask.Rule!=ValueRule.Changes && !(n.Value is {} v && Holds(v) && maybe.Value is {} m && Holds(m))){
            // It went the other way. From there it can still go down or up.
            if(Same(n,maybe)){last=n;maybe=null;}else maybe=n;
            return null;
        }
        if(ask.Words)return new(WatchEnd.New,Name+" changed. Have a look.");
        string how=n.Value!=null && last.Value!=null?n.Value<last.Value?"went down":"went up":"changed";
        return new(WatchEnd.New,$"{Name} {how} from {last.Shown} to {n.Shown}.");
    }
}
