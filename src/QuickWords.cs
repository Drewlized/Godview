using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The same questions in freer words: "do you know if it will rain tomorrow", "am I busy on Friday". Every word of the
/// sentence must be one this code knows, or a day or a place. One other word, and the question keeps its usual route.
/// </summary>
internal static class QuickWords
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    const string Weekday="monday|tuesday|wednesday|thursday|friday|saturday|sunday";
    const string Common="what what's whats which how how's hows is are was the a an will be going to me i i'm my may can could would should might have has had having do does did you know tell about check on for please of this it it's that there any get give show see need want like if think let look looking find out up and now right currently current latest right us we today's todays read whether supposed gonna so at in with just here moment all";
    static bool Only(string s,string more)
    {
        var known=(Common+" "+more).Split(' ').ToHashSet();
        return s.Split([' ',','],StringSplitOptions.RemoveEmptyEntries).All(known.Contains);
    }
    static bool Has(string s,string words)=>Regex.IsMatch(s,@"\b(?:"+words+@")\b",Opt);
    // What it is about when "it" is no weather.
    static readonly Regex Asks=new(@"^(?:what|which|how|is|are|will|do|does|should|can|could|would|may|might|tell|check|show|see|give|get|need|let|find|look|read|any|if|whether|i (?:want|need)|the|today|tomorrow|this week|current|local|weather|forecast)\b",Opt);

    /// <summary>Takes the day out of the sentence. Null when it names a time that isn't understood.</summary>
    static (string Left,string When) Day(string s)
    {
        string when="";
        s=Regex.Replace(s,@"\b(today|tomorrow|this week)s\b","$1",Opt);
        s=Regex.Replace(s,@"\b(?:(?:for |on |over |during )?(?:the )?(?<w>rest of (?:the|this) (?:day|week)|next (?:few|two|three|five|seven|ten|5|7|10) days|(?:five|seven|ten|5|7|10)[- ]days?|coming days|weekend|week)|(?:for )?(?<w>today(?: in the)? (?:morning|afternoon|evening)|today|tonight|tomorrow(?:'s)?(?: in the)?(?: (?:morning|afternoon|evening|night))?|(?:this|next) (?:morning|afternoon|evening|week|weekend)(?:'s)?|(?:on |this |next )?(?:"+Weekday+@")(?:'s)?(?: (?:morning|afternoon|evening|night))?))\b",m=>{
            string w=Regex.Replace(m.Groups["w"].Value,"'s| in the","",Opt);
            w=Regex.Replace(w,"^(?:on|this|next) (?=(?:"+Weekday+")$)","",Opt);
            w=w switch{"week" or "rest of the week" or "rest of this week" or "coming days"=>"this week","weekend"=>"this weekend","rest of the day" or "rest of this day"=>"today",_=>w};
            if(Regex.IsMatch(w,"day",Opt) && Regex.IsMatch(w,"^(?:next|five|seven|ten|\\d)",Opt) && !Regex.IsMatch(w,Weekday,Opt))w="this week";
            if(w.StartsWith("today ",StringComparison.Ordinal))w="this "+w[6..];
            when=when=="" || when=="today"?w:when==w || w=="today"?when:"?";
            return " ";
        },Opt);
        return (Regex.Replace(s,@"\s+"," ").Trim(),when);
    }
    /// <param name="s">Already tidied.</param>
    internal static PageAnswer? Weather(string s)
    {
        if(!Has(s,"weather|forecast|temperature|outside|rain|raining|rainy|snow|snowing|umbrella|brolly|showers|coat|raincoat|jacket|sweater|boots|gloves|mittens|sunscreen|sunblock|sunglasses|shorts|sunny|degrees") || Regex.IsMatch(s,@"\b(?:don't|not|didn't|doesn't|yesterday|last|was|did|had)\b",Opt) || !Asks.IsMatch(s) || Regex.IsMatch(s,"\\b(?:weather|forecast|temperature|raining|snowing) (?:like )?there$",Opt))return null;
        var (rest,when)=Day(s);
        if(when=="?")return null;
        string place="";
        var p=Regex.Match(rest,@" (?:here )?(?:in|for|at|around|near|of) (?<p>[\p{L}][\p{L} .,'-]{1,40})$",Opt);
        if(p.Success && !Regex.IsMatch(p.Groups["p"].Value,@"^(?:my|the|this|our) (?:area|city|town|location|region|neighborhood|moment|place)$|^(?:me|here|us|now|outside)$",Opt)){
            place=Regex.Replace(p.Groups["p"].Value,@" (?:right now|now|at the moment|please|outside|like|be like|look like|be)$","",Opt).Trim(' ',',');
            // A place that isn't in the list of places counts when the question is surely about the weather.
            if(Regex.IsMatch(place,@"^(?:the|a|an|my|your|this|that|these|it|all|any|some)\b|\d|\b(?:and|or|if|is|will|with|when|who|what|to|like|on|wedding|party|game|trip|trail|marathon|run|hike|golf|picnic|video|movie|app|computer|pc|oven|cpu|gpu|room|house|ac|a c|heater|thermostat|fridge|freezer|furnace)\b",Opt) || PageAnswer.OnScreen(place) || !QuickPlaces.Known(place) && !Has(rest[..p.Index],"weather|forecast"))return null;
            rest=rest[..p.Index];
        }else if(p.Success)rest=rest[..p.Index];
        else{
            // "Weather Fulton Missouri", "Boston weather forecast".
            var w=Regex.Match(rest,@"^(?:(?:what|what's|how's|tell|show|give|me|the|is) )*weather (?<p>[\p{L} .']+)$|^(?:(?:what|what's|how's|tell|show|give|me|the|is) )*(?<p>[\p{L} .']+?) weather(?: forecast| report)?$",Opt);
            if(w.Success && QuickPlaces.Known(w.Groups["p"].Value)){place=w.Groups["p"].Value;rest="weather";}
        }
        const string weather="weather forecast forecasts temperature report update conditions outside local area hot cold warm cool chilly sunny windy cloudy nice degrees expected";
        bool rain=Has(rest,"rain|raining|rainy|snow|snowing|umbrella|brolly|showers|raincoat");
        if(rain){
            if(!Only(rest,"rain raining rainy snow snowing snowy umbrella brolly showers raincoat coat wear day possibility likely signs sign heavy light chance chances take bring carry later outside expected expect weather forecast expecting") || !Has(s,"is|will|any|chances?|do|should|if|whether|does|would|need|what|supposed|expected"))return null;
        }else if(Has(rest,"coat|jacket|sweater|boots|gloves|mittens|sunscreen|sunblock|sunglasses") || Has(rest,"shorts") && when!=""){
            if(!Only(rest,"coat jacket shorts sweater boots gloves mittens sunscreen sunblock sunglasses heavy light warm winter rain wear take bring use put outside") || !Has(s,"do i|will i|should i|would i|can i"))return null;
        }else{
            if(!Only(rest,weather))return null;
            if(!Has(rest,"weather|forecast") && !(Has(rest,"temperature") && Has(rest,"what|what's|outside")) && !(Has(rest,"outside") && Has(rest,"how|how's|what's|what") && Has(rest,"it|be|hot|cold|warm")) && !(Has(rest,"hot|cold|warm|cool|chilly|sunny|windy|cloudy|nice") && (Has(rest,"outside") || when!="" && Has(rest,"it|weather")) && Has(rest,"is|will")) && !(Has(rest,"degrees") && Has(rest,"how|what") && (Has(rest,"it") && Has(rest,"outside") || place!="")) && !Regex.IsMatch(s,"^is it (?:sunny|windy|cloudy)(?: (?:now|right now))?$",Opt))return null;
        }
        return new("weather","weather"+(place==""?"":" "+place)+(when is "" or "today"?"":" "+when),place,when,rain);
    }
    // The words below are counted, not read in order, so "what about the meeting tomorrow" and "could you do the meeting tomorrow"
    // hold only known ones too. Those are said to somebody else. A look at the own day asks what, when, how many or whether there is one,
    // names it, or says to show it.
    static readonly Regex Look=new(@"^(?:(?:and|so|well|ok|okay|also|then|now|hey)[, ]+)*(?:"+
        @"(?:what|how) about (?:my|what i)\b|(?:what|which|when|where)(?! about\b)(?:'s|s)?\b|how (?:many|much|busy|full|long|soon|early|late|packed)\b|how(?:'s|s| is| are| does| do| will) (?:my|the (?:calendar|schedule|agenda))\b|"+
        @"(?:is|are)(?: there| any| anything| something| my| the| today| tomorrow| i)\b|(?:am|have|did|had) i\b|(?:do (?:i|we|my)|(?:does|will|have|did) (?:i|we|my|the|any))(?! (?:really |even |still )?(?:need|want|like|do|make|take|move|skip|cancel|get)\b)\b|"+
        @"(?:(?:can|could|may|will|would|shall|should|let|lets|let's|i|we|you|me|want|need|like|please|just|to|i'd|help) )*(?:show|see|list|read|check|look|view|tell|give|hear|know|find|get me|remind|bring up|pull up|display|go over|go through)\b|"+
        @"(?:my|any|anything|today|tomorrow|today's|tomorrow's|the (?:calendar|schedule|agenda)|(?:on|in) (?:my|the)|(?:next |upcoming )?(?:meetings?|appointments?|events?|calendar|schedule|agenda|plans))\b)",Opt);
    /// <summary>False when a meeting or a day is only talked about.</summary>
    internal static bool LooksAtDay(string s)=>Look.IsMatch(s) && (!Regex.IsMatch(s,@"\b(?:was|were)\b",Opt) || Regex.IsMatch(s,@"\bmy (?:calendar|schedule|agenda)\b",Opt));
    /// <summary>"today", "tomorrow", "next" or a weekday, in the calendar that is open.</summary>
    internal static string? Calendar(string s)
    {
        const string thing="meetings?|events?|appointments?|agenda|schedule|scheduled|calendar|busy|plans?|planned|booked";
        if(!Has(s,thing) || !LooksAtDay(s) || !Asks.IsMatch(s) && !Regex.IsMatch(s,@"^(?:am|when|have|list|my|remind me)\b",Opt) || Regex.IsMatch(s,@"\b(?:don't|not|last|yesterday|free|add|make|new|create|put|open)\b",Opt) || Has(s,"schedule (?:a|an|me|the|my)"))return null;
        var (rest,when)=Day(s);
        if(!Regex.IsMatch(when,"^(?:|today|tomorrow|"+Weekday+")$",Opt))return null;
        bool next=Has(rest,"next");
        if(next && (when!="" || !Has(rest,"meeting|event|appointment") || !Has(s,"when|when's|what|what's|time")))return null;
        // Without a day it has to be about the person's own calendar.
        if(when=="" && !next && !Regex.IsMatch(rest,@"\b(?:on|in) my (?:calendar|schedule|agenda)$|\bmy (?:schedule|agenda)$",Opt))return null;
        if(!Only(rest,"meeting meetings event events appointment appointments agenda schedule scheduled calendar busy plans plan planned booked am when when's many list anything something things next time"))return null;
        if(Has(rest,"plan|plans|time") && !next && !Has(rest,"my|i|have"))return null;
        return next?"next":when==""?"today":when;
    }
    static readonly (string Words,string Name)[] Coins=[("british pounds?|english pounds?|pounds? sterling|pounds?|g ?b ?p","pounds"),("us dollars?|u s dollars?|american dollars?|united states dollars?|usd|u s d|us currency","us dollars"),("canadian dollars?|cad|canadian currency","canadian dollars"),("australian dollars?|aus dollars?|aud","australian dollars"),
        ("euros?|eur","euros"),("japanese yen|yen|jpy","yen"),("mexican pesos?|pesos?|mxn","mexican pesos"),("swiss francs?|francs?|chf","swiss francs"),("indian rupees?|rupees?|inr","indian rupees"),("chinese yuan|yuan|cny","yuan"),("dollars?|bucks?","dollars")];
    /// <summary>A search such as "1 euros in us dollars", from any order of two kinds of money and words about the rate.</summary>
    /// <param name="home">The money of this PC, for "how much is a pound worth".</param>
    internal static string? Rate(string s,string? home)
    {
        // "How many euros are in a dollar": the second money is the one that is counted.
        bool many=Regex.IsMatch(s,"^how many ",Opt);
        if(!many && !Has(s,"exchange|rates?|worth|currency|equals?|how much is|how much are|convert|conversion|compares?|versus") || Regex.IsMatch(s,@"\b(?:weigh\w*|kilos?|kilograms?|ounces?|grams?|stones?|don't|not|yesterday|last|interest)\b",Opt))return null;
        string rest=s;var found=new System.Collections.Generic.List<(int At,string Name)>();
        foreach(var (words,name) in Coins)rest=Regex.Replace(rest,@"(?<![\p{L}])(?:"+words+@")(?:'s)?(?![\p{L}])",m=>{found.Add((m.Index,name));return new string('#',m.Length);},Opt);
        found.Sort();
        var n=Regex.Match(rest,@"(?<![\d.,])(?<n>\d[\d,]*(?:\.\d+)?|one|two|five|ten|twenty|fifty|a hundred|one hundred|a thousand|one thousand) (?=#)",Opt);
        string left=(n.Success?rest.Remove(n.Index,n.Length-1):rest).Replace("#","");
        if(!Only(Regex.Replace(left,@"\s+"," ").Trim(),(many?"many each every per ":"")+"exchange rate rates worth currency compare compares much equal equals from between versus vs against into today convert conversion compared") || found.Count is 0 or >2 || many && found.Count!=2)return null;
        // One amount alone, such as "how much is 5 dollars", says nothing about a second money.
        // "Convert this to euros": the amount is on the screen.
        if(found.Count==1 && (home==null || Has(s,"this|that|these|those|it|convert") || !Has(s,"exchange|worth|rate") && !found[0].Name.Contains(' ') && found[0].Name is not ("euros" or "yen" or "yuan")))return null;
        string a=found[0].Name,b=found.Count==2?found[1].Name:home!;
        if(many)(a,b)=(b,a);
        // "The exchange to yen if I have 100 dollars": the amount belongs to the money right behind it.
        if(n.Success && found.Count==2 && found.FindIndex(f=>f.At==n.Index+n.Length) is >=0 and var own)(a,b)=(found[own].Name,found[1-own].Name);
        if(a==b || a.EndsWith(b,StringComparison.Ordinal) && b=="dollars" || b.EndsWith(a,StringComparison.Ordinal) && a=="dollars")return null;
        decimal count=n.Success?n.Groups["n"].Value switch{"one"=>1,"two"=>2,"five"=>5,"ten"=>10,"twenty"=>20,"fifty"=>50,"a hundred" or "one hundred"=>100,"a thousand" or "one thousand"=>1000,var d=>decimal.TryParse(d,NumberStyles.Number,CultureInfo.InvariantCulture,out var v)?v:0}:1;
        return count<=0?null:count.ToString("0.##",CultureInfo.InvariantCulture)+" "+a+" in "+b;
    }
    /// <summary>The money of a region, as in <see cref="Coins"/>, or null.</summary>
    internal static string? Home(string iso)=>iso switch{"USD"=>"us dollars","EUR"=>"euros","GBP"=>"pounds","CAD"=>"canadian dollars","AUD"=>"australian dollars","JPY"=>"yen","MXN"=>"mexican pesos","CHF"=>"swiss francs","INR"=>"indian rupees","CNY"=>"yuan",_=>null};

    const string Crypto="bitcoin|ethereum|ether|dogecoin|solana|litecoin|cardano|xrp";
    internal static PageAnswer? Stock(string s)
    {
        if(!Has(s,"stocks?|shares?|"+Crypto) || Regex.IsMatch(s,@"\b(?:don't|not|buy|sell|yesterday|last|week|month|year|ago|compare|should|news|in stock|out of stock|if|mean)\b",Opt))return null;
        s=Regex.Replace(s,"^how (?:expensive|much) (?:is|does|are|do) (.+ (?:stock|share)s?)(?: cost)?$","how is $1",Opt);
        s=Regex.Replace(s,"^((?:.* )?price) (?:of|for) (.+) (?:stock|share)s?$","$1 of stock of $2",Opt).Replace("price of stock of","stock price of");
        const string name=@"(?<n>(?!(?:the|a|an|my|your|this|that|these|those|its|his|her|their|our|all|any|some|high|low|current|today|market)\b)[\p{L}\d&][\p{L}\d .&'-]{0,30}?)",lead=@"(?:(?:what|how)(?:'s| is| are)? |the |a |current |latest |today's |now |google |check |on |going rate for |tell |me |about |is |much |list |find |show |see )*",end="(?: (?:right now|now|today|at the moment|currently|doing|doing today|trading at|worth|at|going for))*$";
        var m=Regex.Match(s,"^"+lead+"(?:(?:stock|share)s? (?:price|value|quote)s?|price of (?:a |one )?(?:stock|share)s?|stock) (?:of|for|on|in|from) "+name+"(?: (?:stock|shares?))?"+end,Opt);
        if(!m.Success)m=Regex.Match(s,"^"+lead+@"(?<n>(?!(?:the|a|an|my|your|this|that|current|today|high|low|opening|closing)\b)[\p{L}\d&][\p{L}\d .&'-]{0,30}?)(?:'s?)? (?:current |latest )?(?:stock|share)s? ?(?:price|value|quote|trading)s?"+end,Opt);
        if(!m.Success)m=Regex.Match(s,"^(?:what|how)(?:'s| is| much is| are) (?:the )?"+name+"(?:'s)? (?:stock|shares)(?: (?:at|doing|worth|trading at|trading for|going for))?"+end,Opt);
        if(!m.Success)m=Regex.Match(s,"^"+lead+"(?:(?:price|value|rate) (?:of|for) )?(?:one |a )?(?<n>"+Crypto+")(?:'s)?(?: (?:price|value|worth))?"+end,Opt);
        if(!m.Success || s==m.Groups["n"].Value)return null;
        string who=Regex.Replace(m.Groups["n"].Value.Trim(),"'s?$| (?:in|on) (?:the )?(?:nasdaq|nyse|stock market)$","",Opt);
        if(Regex.IsMatch(who,"^(?:"+Crypto+")$",Opt))return new("stock",who+" price",Place:who);
        // "The stock of the shop", "the stock photo price" are other things.
        if(Regex.IsMatch(who,@"\b(?:photos?|images?|footage|company|name|chicken|beef|vegetable|market|and|or|item|products?|google sheets?|what|how|price|file|more|less|details?|high)\b",Opt) || PageAnswer.OnScreen(who) || who.Length<2)return null;
        return new("stock",who+" stock price",Place:who);
    }
}
