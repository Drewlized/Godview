using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Sums, percentages and units, worked out on this PC. The whole question must be understood, or the answer is null.
/// Every answer repeats the numbers it used, so a misheard number shows.
/// </summary>
internal static class QuickNumbers
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    static readonly CultureInfo Us=CultureInfo.InvariantCulture;

    // ---- Numbers in words --------------------------------------------------------------------
    static readonly string[] Small="zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');
    static readonly string[] Tens="twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');
    static readonly Dictionary<string,decimal> Scales=new(){["hundred"]=100m,["thousand"]=1000m,["grand"]=1000m,["k"]=1000m,["million"]=1000000m,["billion"]=1000000000m,["trillion"]=1000000000000m};
    static readonly Dictionary<string,decimal> Parts=new(){["half"]=2m,["halves"]=2m,["third"]=3m,["thirds"]=3m,["quarter"]=4m,["quarters"]=4m,["fourth"]=4m,["fourths"]=4m,["fifth"]=5m,["fifths"]=5m,
        ["sixth"]=6m,["sixths"]=6m,["eighth"]=8m,["eighths"]=8m,["tenth"]=10m,["tenths"]=10m};

    static decimal? Digits(string w)=>Regex.IsMatch(w,@"^(?:\d{1,3}(?:,\d{3})+|\d+)(?:\.\d+)?$|^\.\d+$",Opt) && decimal.TryParse(w.Replace(",",""),NumberStyles.AllowDecimalPoint,Us,out var d)?d:null;
    static int Unit(string w)=>Array.IndexOf(Small,w);
    static int Ten(string w)=>Array.IndexOf(Tens,w) is >=0 and var i?(i+2)*10:-1;

    /// <summary>Reads one number at i and moves i past it. "A hundred and five", "2.5 million", "two and a half", "three quarters".</summary>
    internal static decimal? Number(IReadOnlyList<string> w,ref int i)
    {
        int start=i;
        string At(int k)=>k<w.Count?w[k]:"";
        // "A half", "a quarter", "three quarters", "two thirds".
        if(At(i)=="half"){i++;return .5m;}
        if(At(i) is "a" or "an" or "one" && Parts.TryGetValue(At(i+1),out var single)){i+=2;return 1m/single;}
        if(Unit(At(i)) is >0 and var top && At(i+1).EndsWith('s') && Parts.TryGetValue(At(i+1),out var part)){i+=2;return top/part;}
        decimal total=0,group=0;bool any=false,round=false;
        if(At(i) is "a" or "an" && Scales.ContainsKey(At(i+1))){group=1;any=true;i++;}
        for(;i<w.Count;){
            string now=At(i);
            if(now=="and"){
                // "A hundred and five", but not "5 and 3".
                if(!round || !(Unit(At(i+1))>0 || Ten(At(i+1))>0 || Digits(At(i+1)) is <100))break;
                i++;continue;
            }
            if(Scales.TryGetValue(now,out var scale)){
                if(!any)break;
                if(scale==100m)group*=100;else{total+=group*scale;group=0;}
                round=true;i++;continue;
            }
            if(Digits(now) is {} digits){if(any && !round)break;group+=digits;any=true;round=false;i++;if(!Scales.ContainsKey(At(i)))break;continue;}
            if(Ten(now) is >0 and var ten){if(any && !round)break;group+=ten;any=true;i++;if(Unit(At(i)) is >0 and <10 and var one){group+=one;i++;}round=false;continue;}
            if(Unit(now) is >=0 and var unit){if(any && !round)break;group+=unit;any=true;round=false;i++;continue;}
            break;
        }
        if(!any){i=start;return null;}
        decimal value=total+group;
        if(At(i)=="point" && (Unit(At(i+1)) is >=0 and <10 || Digits(At(i+1))!=null)){
            string tail="";
            for(i++;i<w.Count;i++){if(Unit(At(i)) is >=0 and <10 and var d)tail+=d;else if(Regex.IsMatch(At(i),@"^\d+$"))tail+=At(i);else break;}
            if(!decimal.TryParse("0."+tail,NumberStyles.AllowDecimalPoint,Us,out var fraction)){i=start;return null;}
            value+=fraction;
            if(Scales.TryGetValue(At(i),out var after)){value*=after;i++;}
        }
        if(At(i)=="and" && At(i+1) is "a" or "one" && Parts.TryGetValue(At(i+2),out var bit) && bit<=4m){value+=1m/bit;i+=3;}
        else if(At(i)=="and" && At(i+1)=="three" && At(i+2)=="quarters"){value+=.75m;i+=3;}
        return value;
    }

    /// <summary>12,345.68, rounded for a person. Exact is false when digits were dropped.</summary>
    internal static (string Text,bool Exact) Show(decimal v,bool money=false)
    {
        decimal size=Math.Abs(v);
        int keep=money?2:size>=1?(Math.Round(v,4)==v?4:2):size==0?0:Math.Min(10,3-(int)Math.Floor(Math.Log10((double)size))-1);
        decimal r=Math.Round(v,keep,MidpointRounding.AwayFromZero);
        string text=r.ToString(money && r!=Math.Truncate(r)?"#,##0.00":"#,##0.##########",Us);
        return (text.Replace("-","−"),Math.Abs(r-v)<=1e-18m*Math.Max(1,size));
    }
    static string Big(double v)
    {
        string[] names=["quadrillion","quintillion","sextillion","septillion","octillion","nonillion","decillion"];
        double size=Math.Abs(v);int n=(int)Math.Floor(Math.Log10(size)/3)-5;
        if(n>=names.Length)return "more than "+(v<0?"minus ":"")+"a thousand decillion";
        return "about "+(v/Math.Pow(1000,n+5)).ToString("0.##",Us).Replace("-","−")+" "+names[n];
    }

    // ---- Sums --------------------------------------------------------------------------------
    static readonly Regex Lead=new(@"^(?:(?:so|and|okay|ok|hey|now|then),? )*(?:(?:can|could|would) you )?(?:please )?(?:(?:quickly )?(?:tell me|give me|do you know|(?:solve|answer) (?:this |the )?(?:equation|problem|sum)|calculate|compute|work out|figure out|solve|find|do|add up|(?:what's |what is )?the (?:solution|answer) (?:to|for)(?: this problem| the problem)?|(?:solution|answer) (?:to|for)|what's the (?:answer|result)(?: to| of| for)?|what is the (?:answer|result)(?: to| of| for)?|the (?:answer|result)(?: to| of| for)?)(?: what| how much)? ?)?(?:what(?:'s| is| are| does| would| will)?|how much(?:'s| is| are| would)?|how many is)?(?: be)? ?",Opt);
    static readonly HashSet<string> NotSums=new(){"9/11","24/7","50/50","7/11","20/20","4/20","80/20","5/7"};

    sealed class Sum
    {
        internal List<string> W=[];internal int I;internal bool Worked,Failed,Zero;internal string Coin="";internal List<string> Said=[];
        string At(int k=0)=>I+k<W.Count?W[I+k]:"";
        bool Take(params string[] words){for(int k=0;k<words.Length;k++)if(At(k)!=words[k])return false;I+=words.Length;return true;}
        internal readonly record struct Value(decimal N,bool Percent=false);
        internal Value All()
        {
            var a=Term();
            while(!Failed){
                int sign;
                if(Take("plus") || Take("+") || Take("add")){sign=1;Said.Add("plus");}
                else if(Take("minus") || Take("-") || Take("less") || Take("take","away") || Take("subtract")){sign=-1;Said.Add("minus");}
                else break;
                var b=Term();Worked=true;
                // "80 plus 15%" means 15% of the 80, as on every calculator.
                a=Safe(()=>new(b.Percent && !a.Percent?a.N*(1+sign*b.N/100):a.N+sign*b.N,a.Percent && b.Percent));
            }
            return a;
        }
        Value Term()
        {
            var a=Power();
            while(!Failed){
                bool times;
                if(Take("times") || Take("multiplied","by") || Take("x") || Take("×") || Take("*")){times=true;Said.Add("times");}
                else if(Take("divided","by") || Take("over") || Take("÷") || Take("/")){times=false;Said.Add("divided by");}
                else break;
                var b=Power();Worked=true;
                decimal n=b.Percent?b.N/100:b.N;
                if(!times && n==0 && !Failed){Zero=Failed=true;break;}
                a=Safe(()=>new(times?a.N*n:a.N/n,a.Percent && !b.Percent));
            }
            return a;
        }
        Value Power()
        {
            if(Take("the","square","root","of") || Take("square","root","of") || Take("the","root","of") || Take("root","of") || Take("root") || Take("√")){
                Said.Add("the square root of");Worked=true;var of=Power();
                if(of.N<0){Failed=true;return of;}
                return Safe(()=>{decimal r=(decimal)Math.Sqrt((double)of.N),whole=Math.Round(r);return new(whole*whole==of.N?whole:r);});
            }
            bool negative=Take("minus") || Take("negative") || Take("-");
            if(negative)Said.Add("minus");
            var a=Atom();
            for(;!Failed;){
                decimal? to=null;
                if(Take("squared")){to=2;Said.Add("squared");}
                else if(Take("cubed")){to=3;Said.Add("cubed");}
                else if(Take("to","the","power","of") || Take("^") || Take("to","the")){
                    Said.Add("to the power of");var p=Atom();to=p.N;
                    Take("power");
                }
                if(to is not {} power)break;
                Worked=true;
                double result=Math.Pow((double)a.N,(double)power);
                if(double.IsNaN(result) || double.IsInfinity(result)){Failed=true;break;}
                if(Math.Abs(result)>=1e15){Huge=result;return a;}
                a=Safe(()=>{
                    decimal exact=1;
                    if(power==Math.Truncate(power) && power is >=0 and <=60)for(int k=0;k<power;k++)exact*=a.N;else exact=(decimal)result;
                    return new(exact);});
            }
            return negative?a with{N=-a.N}:a;
        }
        internal double? Huge;
        Value Atom()
        {
            if(Take("(")){
                Said.Add("(");var inside=All();if(!Take(")")){Failed=true;return default;}
                Said.Add(")");return inside;
            }
            Take("the");
            if(At() is "a" or "an" && !Scales.ContainsKey(At(1)) && !Parts.ContainsKey(At(1)))I++;
            string coin=Coins(At());if(coin!=""){I++;Money(coin);}
            int at=I;
            if(Number(W,ref I) is not {} n){Failed=true;return default;}
            // "Half of 80", "a third of 90".
            bool part=n is >0 and <1 && at<W.Count && Digits(W[at])==null && Unit(W[at])!=0;
            string said=part?string.Join(" ",W.Skip(at).Take(I-at)):Show(n).Text;
            if(Coins(At()) is {Length:>0} after){
                I++;
                if(after=="c"){n/=100;Money("$");said=Show(n,true).Text;}
                else{
                    Money(after);
                    // "Five dollars and twenty cents", "five dollars twenty".
                    int back=I;Take("and");
                    if(Number(W,ref I) is {} cents && cents is >0 and <100 && Coins(At())=="c"){I++;n+=cents/100;said=Show(n,true).Text;}
                    else I=back;
                }
            }
            if(Take("%") || Take("percent") || Take("per","cent")){
                said+="%";
                if(Take("of")){Said.Add(said+" of");Worked=true;var of=Power();return Safe(()=>new(of.N*n/100,of.Percent));}
                if(Take("off") || Take("off","of")){Take("of");Said.Add(said+" off");Worked=true;var of=Power();return Safe(()=>new(of.N*(1-n/100)));}
                if(Take("tip","on") || Take("tip","for") || Take("tax","on")){string what=W[I-2];Said.Add("a "+said+" "+what+" on");Worked=true;var of=Power();return Safe(()=>new(of.N*n/100));}
                Said.Add(said);return new(n,true);
            }
            if(part && Take("of")){Said.Add(said+" of");Worked=true;var of=Power();return Safe(()=>new(of.N*n));}
            Said.Add(coin!="" || said.StartsWith(Coin,StringComparison.Ordinal) && Coin!="" ?said:said);
            Priced.Add((Said.Count-1,n,coin!="" || Coins(I>0?W[I-1]:"")!=""));
            return new(n);
        }
        internal List<(int At,decimal N,bool Money)> Priced=[];
        void Money(string coin){if(Coin!="" && Coin!=coin)Failed=true;Coin=coin;}
        Value Safe(Func<Value> f){try{return Failed?default:f();}catch(OverflowException){Failed=true;return default;}}
    }
    static string Coins(string w)=>w switch{"$" or "dollar" or "dollars" or "buck" or "bucks"=>"$","€" or "euro" or "euros"=>"€","£" or "quid"=>"£","¢" or "cent" or "cents"=>"c",_=>""};

    static List<string> Split(string s)
    {
        s=Regex.Replace(s,@"(?<=\d)\s*[x×*]\s*(?=\d)"," times ",Opt);
        s=Regex.Replace(s,@"(?<=\d)(?:st|nd|rd|th)\b","",Opt);
        s=Regex.Replace(s,@"(?<=[a-z])-(?=[a-z])"," ",Opt);
        s=Regex.Replace(s,@"(?<=\d)k\b"," k",Opt);
        return Regex.Matches(s,@"\d[\d,]*\d(?:\.\d+)?|\d(?:\.\d+)?|\.\d+|[a-z']+|[^\s\w]",Opt).Select(m=>m.Value).Where(x=>x!=",").ToList();
    }

    /// <summary>What a number or a sum comes to. Said is the sum in words, empty for a plain number.</summary>
    internal static (decimal N,string Coin,string Said)? Value(string text)
    {
        if(Plain(text) is {} plain)return (plain.N,plain.Coin,"");
        string body=Lead.Replace(text.Trim(),"",1);
        if(NotSums.Contains(body.Replace(" ","")))return null;
        var sum=new Sum{W=Split(body)};
        if(sum.W.Count is 0 or >40)return null;
        var v=sum.All();
        return sum.Failed || sum.Zero || !sum.Worked || sum.Huge!=null || v.Percent || sum.I!=sum.W.Count?null:(v.N,sum.Coin,Said(sum));
    }
    internal static bool IsUnit(string word)=>Units.ContainsKey(word);
    internal static string? Calculate(string cmd)
    {
        string s=cmd.Trim().ToLowerInvariant().Replace('’','\'').Replace('−','-').Replace('–','-');
        s=Regex.Replace(s,@"[?!.=\s]+$","",Opt);
        if(s.Length is 0 or >140 || !Regex.IsMatch(s,@"\d|\b(?:"+string.Join("|",Small.Concat(Tens))+@"|hundred|half|third|quarter)\b",Opt))return null;
        string body=Lead.Replace(s,"",1);
        bool asked=body!=s;
        body=Regex.Replace(body,@"\s+(?:equals?(?: to)?|is|come to|make|worth|altogether|in total)$","",Opt);
        if(body.Length==0 || NotSums.Contains(body.Replace(" ","")))return null;
        // "5-3" or "3/4" alone can be a score, a date or an answer to a question.
        if(!asked && Regex.IsMatch(body,@"^[\d\s.,/-]+$",Opt) && !Regex.IsMatch(body,@"\d\s+[/-]\s+\d",Opt))return null;
        Match m;
        if((m=Regex.Match(body,@"^(?:the )?(?:percent|percentage|%) of (?<b>.+?) (?:is|are) (?<a>.+)$",Opt)).Success ||
           (m=Regex.Match(body,@"^(?:the )?(?:percent|percentage|%) (?:is )?(?<a>.+?) (?:is )?of (?<b>.+)$",Opt)).Success ||
           (m=Regex.Match(body,@"^(?<a>.+?) (?:is|are) what (?:percent|percentage|%) of (?<b>.+)$",Opt)).Success ||
           (m=Regex.Match(body,@"^(?<a>.+?) as a (?:percent|percentage|%) of (?<b>.+)$",Opt)).Success){
            if(Plain(m.Groups["a"].Value) is not {} a || Plain(m.Groups["b"].Value) is not {} b)return null;
            if(b.N==0)return "You can’t divide by zero.";
            var share=Show(a.N/b.N*100);
            return $"{Priced(a)} is {(share.Exact?"":"about ")}{share.Text}% of {Priced(b)}.";
        }
        if((m=Regex.Match(body,@"^add (?<a>.+?) (?:to|and|with) (?<b>.+)$",Opt)).Success)
            body=m.Groups["b"].Value+" plus "+m.Groups["a"].Value;
        else if((m=Regex.Match(body,@"^(?:subtract|take|take away|deduct) (?<a>.+?) (?:away )?from (?<b>.+)$",Opt)).Success)
            body=m.Groups["b"].Value+" minus "+m.Groups["a"].Value;
        else if((m=Regex.Match(body,@"^multiply (?<a>.+?) (?:by|and|with|times) (?<b>.+)$",Opt)).Success)
            body=m.Groups["a"].Value+" times "+m.Groups["b"].Value;
        else if((m=Regex.Match(body,@"^(?:divide|split) (?<a>.+?) (?:by|between|among|amongst|into|in|with)? ?(?<b>\S+(?: \S+)??)(?<c> people| ways| persons| friends| of us)?$",Opt)).Success && (m.Groups["c"].Success || body.StartsWith("divide",StringComparison.Ordinal)))
            body=m.Groups["a"].Value+" divided by "+m.Groups["b"].Value;
        else if((m=Regex.Match(body,@"^(?<a>.+?) (?:divided|split) (?:by|between|among|amongst|into)? ?(?<b>\S+(?: \S+)?) (?:people|ways|persons|friends)$",Opt)).Success)
            body=m.Groups["a"].Value+" divided by "+m.Groups["b"].Value;
        else if((m=Regex.Match(body,@"^(?:the )?product of (?<a>.+?) and (?<b>.+)$",Opt)).Success)
            body=m.Groups["a"].Value+" times "+m.Groups["b"].Value;
        else if((m=Regex.Match(body,@"^(?:the )?difference between (?<a>.+?) and (?<b>.+)$",Opt)).Success)
            body=m.Groups["a"].Value+" minus "+m.Groups["b"].Value;
        else if((m=Regex.Match(body,@"^(?:the )?(?<how>sum|total|average|mean) of (?:the )?(?:(?:two|three|four) )?(?:numbers )?(?<l>.+)$",Opt)).Success)return Several(m.Groups["how"].Value,m.Groups["l"].Value);
        var sum=new Sum{W=Split(body)};
        if(sum.W.Count>40)return null;
        var v=sum.All();
        if(sum.Zero)return "You can’t divide by zero.";
        if(sum.Failed || !sum.Worked || sum.I!=sum.W.Count)return null;
        string left=Said(sum);
        if(sum.Huge is {} huge)return left+" is "+Big(huge)+".";
        if(v.Percent)return $"{left} is {Show(v.N).Text}%.";
        var shown=Show(v.N,sum.Coin!="");
        return $"{left} is {(shown.Exact?"":"about ")}{Price(shown.Text,sum.Coin)}.";
    }
    static string Price(string text,string coin)=>coin==""?text:text.StartsWith('−')?"−"+coin+text[1..]:coin+text;
    static string Said(Sum sum)
    {
        var parts=sum.Said.ToArray();
        foreach(var (at,n,money) in sum.Priced)if(money && sum.Coin!="" && at<parts.Length)parts[at]=Price(Show(n,true).Text,sum.Coin);
        string text=string.Join(" ",parts).Replace("( ","(").Replace(" )",")").Replace("minus minus","minus −");
        return char.ToUpperInvariant(text[0])+text[1..];
    }
    static (decimal N,string Coin)? Plain(string s)
    {
        var w=Split(Regex.Replace(s.Trim(),@"^the ","",Opt));int i=0;string coin="";
        if(w.Count>0 && Coins(w[0]) is {Length:>0} before && before!="c"){coin=before;i++;}
        if(Number(w,ref i) is not {} n)return null;
        if(i<w.Count && Coins(w[i]) is {Length:>0} after && after!="c"){coin=after;i++;}
        return i==w.Count?(n,coin):null;
    }
    static string Priced((decimal N,string Coin) v)=>Price(Show(v.N,v.Coin!="").Text,v.Coin);
    static string? Several(string how,string list)
    {
        var values=new List<(decimal N,string Coin)>();
        foreach(string part in Regex.Split(list,@"\s*,\s*(?:and )?|\s+and\s+",Opt)){if(Plain(part) is not {} v)return null;values.Add(v);}
        if(values.Count<2 || values.Select(v=>v.Coin).Where(c=>c!="").Distinct().Count()>1)return null;
        string coin=values.Select(v=>v.Coin).FirstOrDefault(c=>c!="")??"";
        decimal total;try{total=values.Sum(v=>v.N);}catch(OverflowException){return null;}
        bool mean=how is "average" or "mean";
        var shown=Show(mean?total/values.Count:total,coin!="");
        string names=string.Join(", ",values.SkipLast(1).Select(Priced))+" and "+Priced(values[^1]);
        return $"The {(mean?"average":"total")} of {names} is {(shown.Exact?"":"about ")}{Price(shown.Text,coin)}.";
    }

    // ---- Units -------------------------------------------------------------------------------
    sealed record Measure(string Kind,decimal Size,string One,string Many);
    static readonly Dictionary<string,Measure> Units=Build();
    static Dictionary<string,Measure> Build()
    {
        var d=new Dictionary<string,Measure>();
        void Add(string kind,decimal size,string one,string many,string names){var m=new Measure(kind,size,one,many);foreach(string n in names.Split(','))d.Add(n,m);}
        Add("length",.001m,"millimeter","millimeters","mm,millimeter,millimeters,millimetre,millimetres");
        Add("length",.01m,"centimeter","centimeters","cm,centimeter,centimeters,centimetre,centimetres");
        Add("length",1m,"meter","meters","m,meter,meters,metre,metres");
        Add("length",1000m,"kilometer","kilometers","km,kms,kilometer,kilometers,kilometre,kilometres,k,ks");
        Add("length",.0254m,"inch","inches","inch,inches");
        Add("length",.3048m,"foot","feet","foot,feet,ft");
        Add("length",.9144m,"yard","yards","yard,yards,yd,yds");
        Add("length",1609.344m,"mile","miles","mile,miles,mi");
        Add("length",1852m,"nautical mile","nautical miles","nautical mile,nautical miles");
        Add("weight",.001m,"milligram","milligrams","mg,milligram,milligrams");
        Add("weight",1m,"gram","grams","g,gram,grams,gramme,grammes");
        Add("weight",1000m,"kilogram","kilograms","kg,kgs,kilo,kilos,kilogram,kilograms");
        Add("weight",28.349523125m,"ounce","ounces","oz,ounce,ounces");
        Add("weight",453.59237m,"pound","pounds","lb,lbs,pound,pounds");
        Add("weight",6350.29318m,"stone","stone","stone,stones");
        Add("weight",907184.74m,"US ton","US tons","ton,tons");
        Add("weight",1000000m,"metric ton","metric tons","tonne,tonnes,metric ton,metric tons");
        Add("volume",.001m,"milliliter","milliliters","ml,milliliter,milliliters,millilitre,millilitres");
        Add("volume",.01m,"centiliter","centiliters","cl,centiliter,centiliters,centilitre,centilitres");
        Add("volume",.1m,"deciliter","deciliters","dl,deciliter,deciliters,decilitre,decilitres");
        Add("volume",1m,"liter","liters","l,liter,liters,litre,litres");
        Add("volume",.00492892159375m,"teaspoon","teaspoons","tsp,teaspoon,teaspoons");
        Add("volume",.01478676478125m,"tablespoon","tablespoons","tbsp,tablespoon,tablespoons");
        Add("volume",.0295735295625m,"fluid ounce","fluid ounces","fluid ounce,fluid ounces,fl oz");
        Add("volume",.2365882365m,"US cup","US cups","cup,cups");
        Add("volume",.473176473m,"US pint","US pints","pint,pints");
        Add("volume",.946352946m,"US quart","US quarts","quart,quarts");
        Add("volume",3.785411784m,"US gallon","US gallons","gallon,gallons,gal");
        Add("time",.001m,"millisecond","milliseconds","ms,millisecond,milliseconds");
        Add("time",1m,"second","seconds","second,seconds,sec,secs");
        Add("time",60m,"minute","minutes","minute,minutes,min,mins");
        Add("time",3600m,"hour","hours","hour,hours,hr,hrs");
        Add("time",86400m,"day","days","day,days");
        Add("time",604800m,"week","weeks","week,weeks");
        Add("time",31536000m,"year","years","year,years");
        Add("time",315360000m,"decade","decades","decade,decades");
        Add("speed",1.609344m,"mile an hour","miles an hour","mph,mile per hour,miles per hour,miles an hour");
        Add("speed",1m,"kilometer an hour","kilometers an hour","kmh,km/h,kph,kilometers per hour,kilometres per hour,kilometers an hour,kilometres an hour");
        Add("speed",3.6m,"meter a second","meters a second","m/s,meters per second,metres per second,meters a second,metres a second");
        Add("speed",1.852m,"knot","knots","knot,knots");
        Add("area",.09290304m,"square foot","square feet","square foot,square feet,sq ft");
        Add("area",1m,"square meter","square meters","square meter,square meters,square metre,square metres,sqm");
        Add("area",.83612736m,"square yard","square yards","square yard,square yards");
        Add("area",4046.8564224m,"acre","acres","acre,acres");
        Add("area",10000m,"hectare","hectares","hectare,hectares");
        Add("area",1000000m,"square kilometer","square kilometers","square kilometer,square kilometers,square kilometre,square kilometres");
        Add("area",2589988.110336m,"square mile","square miles","square mile,square miles");
        Add("data",1m,"byte","bytes","byte,bytes");
        Add("data",1024m,"KB","KB","kb,kilobyte,kilobytes");
        Add("data",1048576m,"MB","MB","mb,megabyte,megabytes,meg,megs");
        Add("data",1073741824m,"GB","GB","gb,gigabyte,gigabytes,gig,gigs");
        Add("data",1099511627776m,"TB","TB","tb,terabyte,terabytes");
        Add("heat",1m,"°C","°C","c,celsius,centigrade,degrees celsius,degree celsius,degrees centigrade,degrees c,°c");
        Add("heat",2m,"°F","°F","f,fahrenheit,degrees fahrenheit,degree fahrenheit,degrees f,°f");
        Add("heat",3m,"K","K","kelvin,degrees kelvin");
        return d;
    }
    static Measure? Find(IReadOnlyList<string> w,ref int i)
    {
        for(int n=Math.Min(3,w.Count-i);n>0;n--)if(Units.TryGetValue(string.Join(" ",w.Skip(i).Take(n)),out var m)){i+=n;return m;}
        return null;
    }
    static Measure? Find(string s){var w=Words(s);int i=0;var m=Find(w,ref i);return i==w.Count?m:null;}
    static List<string> Words(string s)
    {
        s=Regex.Replace(s.Replace("″","\"").Replace("′","'"),@"(\d)\s*'\s*(\d{1,2})\s*""?",@"$1 feet $2 inches",Opt);
        s=Regex.Replace(s,@"(?<=\d)\s*""",@" inches",Opt);
        s=Regex.Replace(s,@"(?<=\d)(?=[a-z°])"," ",Opt);
        s=Regex.Replace(s,@"(?<=[a-z])-(?=[a-z])|(?<=\d)-(?=[a-z])"," ",Opt);
        return s.Split(' ',StringSplitOptions.RemoveEmptyEntries).ToList();
    }
    // "5 foot 10", "6 pounds 3 ounces", "an hour and a half", "a mile".
    static (decimal Size,Measure First,string Said)? Quantity(string s)
    {
        var w=Words(Regex.Replace(s.Trim(),@"^(?:there )?(?:in |is |are )?","",Opt));
        int i=0;decimal size=0;Measure? first=null,last=null;var said=new List<string>();
        while(i<w.Count){
            if(first!=null && w[i]=="and")i++;
            bool below=i<w.Count && w[i] is "minus" or "negative" && first==null;if(below)i++;
            decimal n;int at=i;
            if(i<w.Count && w[i].StartsWith('-') && Digits(w[i][1..]) is {} neg && first==null){n=-neg;i++;}
            else if(Number(w,ref i) is {} read)n=below?-read:read;
            else if(i<w.Count && w[i] is "a" or "an" or "one"){n=1;i++;}
            else return null;
            if(first!=null && last!.Kind=="time" && n==.5m && i==w.Count){size+=n*last.Size;said[^1]=Show(size/last.Size).Text+" "+last.Many;return (size,first,string.Join(" ",said));}
            // "Half a cup", "a quarter of a mile".
            if(n is >0 and <1 && Digits(w[at])==null){if(i<w.Count && w[i]=="of")i++;if(i<w.Count && w[i] is "a" or "an")i++;}
            if(i<w.Count && w[i]=="of")return null;
            Measure? unit;
            if(i==w.Count && last?.One=="foot" && n is >=0 and <12)unit=Units["inch"];
            else if(i<w.Count && w[i] is "degrees" or "degree" && i+1==w.Count){unit=null;i++;first=new("degrees",1m,"°","°");return at==0||below?(n,first,Show(n).Text+"°"):null;}
            else unit=Find(w,ref i);
            if(unit==null || n<0 && unit.Kind!="heat" || first!=null && (unit.Kind!=first.Kind || unit.Kind=="heat" || unit.Size>=last!.Size))return null;
            first??=unit;last=unit;
            try{size+=n*(unit.Kind=="heat"?1:unit.Size);}catch(OverflowException){return null;}
            said.Add(Show(n).Text+(unit.Kind=="heat"?" ":" ")+(n==1?unit.One:unit.Many));
        }
        return first==null?null:(size,first,string.Join(" ",said).Replace(" °","°"));
    }
    internal static string? Convert(string cmd)
    {
        string s=Regex.Replace(cmd.Trim().ToLowerInvariant().Replace('’','\'').Replace('−','-'),@"[?!.\s]+$","",Opt);
        if(s.Length>110)return null;
        Match m;
        foreach(string form in Forms)
            if((m=Regex.Match(s,form,Opt)).Success && Convert(m.Groups["from"].Value,m.Groups["to"].Value) is string answer)return answer;
        return null;
    }
    static readonly string[] Forms=[
        @"^(?:(?:can|could) you )?(?:tell me |do you know )?how (?:many|much) (?<to>.+?) (?:(?:(?:are|is) (?:there )?|do i need )?(?:in|for|to make|make)|is|are|makes?|equals?) (?<from>.+?)(?: equal)?$",
        @"^(?:(?:can|could) you )?(?:convert|change|turn|translate) (?<from>.+?) (?:in ?to|to|in) (?<to>.+)$",
        @"^(?:(?:can|could) you )?(?:tell me )?(?:what(?:'s| is| are)|how (?:much|far|long|tall|heavy|fast|hot|cold|big)(?: is| are|'s)) (?<from>.+?) (?:in ?to|in|to) (?<to>.+)$",
        @"^(?<from>[^a-z]*\d.*?|(?:"+string.Join("|",Small.Concat(Tens))+@"|a|an|half|minus|negative)\b.+?) (?:in|to|into|as) (?<to>.+)$"];
    static string? Convert(string from,string to)
    {
        to=Regex.Replace(to,@"^(?:the )|(?: instead| units)$","",Opt);
        if(Find(to) is not {} goal || Quantity(from) is not {} q)return null;
        var source=q.First;decimal size=q.Size;string said=q.Said;
        // "70 degrees in Celsius" can only start from the other scale.
        if(source.Kind=="degrees"){if(goal.Kind!="heat" || goal.One=="K")return null;source=Units[goal.One=="°C"?"fahrenheit":"celsius"];said=said.TrimEnd('°')+source.One;}
        // An ounce of a liquid.
        if(source.One=="ounce" && goal.Kind=="volume" && !said.Contains("pound")){decimal n=size/source.Size;source=Units["fluid ounce"];size=n*source.Size;said=said.Replace("ounce","fluid ounce");}
        if(goal.One=="ounce" && source.Kind=="volume")goal=Units["fluid ounce"];
        if(source.Kind!=goal.Kind || source==goal)return null;
        decimal result;
        if(source.Kind=="heat"){
            decimal c=source.One switch{"°C"=>size,"°F"=>(size-32)/1.8m,_=>size-273.15m};
            if(c<-273.15m)return "Nothing can be that cold.";
            result=Math.Round(goal.One switch{"°C"=>c,"°F"=>c*1.8m+32,_=>c+273.15m},1);
            return $"{said} is {Show(result).Text}{(goal.One=="K"?" K":goal.One)}.";
        }
        result=size/goal.Size;
        // A height is said in feet and inches.
        if(goal.One=="foot" && source.One is "centimeter" or "meter" or "inch" && result is >=3 and <9 && result!=Math.Truncate(result)){
            decimal inches=Math.Round(size/.0254m,0);
            return $"{said} is about {Math.Floor(inches/12)} feet {inches%12} {(inches%12==1?"inch":"inches")}.".Replace(" feet 0 inches"," feet");
        }
        var shown=Show(result);
        return $"{said} is {(shown.Exact?"":"about ")}{shown.Text} {(result==1?goal.One:goal.Many)}{(source.Kind=="data"?", the way Windows counts":"")}.";
    }
    /// <summary>"100 dollars in euros" needs today's rate.</summary>
    internal static string? MoneyExchange(string cmd)
    {
        const string coin=@"(?:(?:us |american |united states |canadian |australian |british |swiss |mexican |japanese |chinese |indian |brazilian |new zealand |hong kong |singapore |south korean |swedish |norwegian |danish |turkish )?(?:dollars?|bucks?|euros?|pounds?(?: sterling)?|yen|yuan|pesos?|francs?|rupees?|real|reais|won|kron(?:a|er|or)|zloty|lira|shekels?|bitcoins?)|usd|eur|gbp|jpy|cad|aud|chf|mxn|inr|nzd|cny|czk|pln|sek|nok|dkk|brl|krw|sgd|hkd|try|zar)";
        string s=Regex.Replace(cmd.Trim().ToLowerInvariant().Replace('’','\''),@"[?!.\s]+$","",Opt);
        s=Regex.Replace(s,@"\$\s*([\d.,]+)","$1 dollars",Opt);s=Regex.Replace(s,@"€\s*([\d.,]+)","$1 euros",Opt);s=Regex.Replace(s,@"£\s*([\d.,]+)","$1 pounds",Opt);
        var m=Regex.Match(s,@"^(?:convert |what(?:'s| is) |how much (?:is|are) |how much )?(?:the )?(?<n>.+? )?(?<a>"+coin+@")(?: is)? (?:in|to|into|worth in|is in) (?:the )?(?<b>"+coin+@")(?: today| exchange rate| rate| worth)?$",Opt);
        if(!m.Success)m=Regex.Match(s,@"^how many (?<b>"+coin+@") (?:is|are|in|are in|is in|for|to|do i get for|can i get for|can i get with|are there in) (?:the )?(?<n>.+? )?(?<a>"+coin+@")$",Opt);
        if(!m.Success)m=Regex.Match(s,@"^(?:what(?:'s| is) )?(?:the )?(?:current |latest )?(?:currency )?(?:exchange|conversion)(?: rate)?s? (?:of|for|from|between) (?:the )?(?<n>.+? )?(?<a>"+coin+@") (?:and|to|in|into|versus|vs|against|or) (?:the )?(?<b>"+coin+@")(?: today| right now| now| currently)?$",Opt);
        if(!m.Success || m.Groups["a"].Value.TrimEnd('s')==m.Groups["b"].Value.TrimEnd('s'))return null;
        decimal n=1;
        if(m.Groups["n"].Success && m.Groups["n"].Value.Trim() is not ("a" or "an" or "one" or "")){
            var w=Split(m.Groups["n"].Value.Trim());int i=0;
            if(Number(w,ref i) is not {} read || i!=w.Count)return null;
            n=read;
        }
        return n.ToString("0.##",Us)+" "+m.Groups["a"].Value+" in "+m.Groups["b"].Value;
    }
}
