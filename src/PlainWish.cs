using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The wish inside a long, natural sentence: "Can you save this webpage I'm looking at to my bookmarks so I can come back to it later?"
/// is "save this webpage to my bookmarks". Only politeness and the reason are left out. What was asked for stays word for word,
/// and the ways that take the result still have to understand every word of it.
/// </summary>
internal static class PlainWish
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Ask=@"(?:(?:hey|hi|ok|okay|so|well|please|computer|now|also)[, ]+)*(?:(?:can|could|would|will) you|(?:could|can) i (?:ask|get) you to|i (?:want|need|would like|'d like) you to|i'd like you to|would you mind|please)\b";
    static readonly Regex
        // Words that make it another kind of sentence. Then nothing is left out.
        Never=new(@"\b(?:not|don't|dont|never|without|except|instead|unless|if|when|until|but|then|after|before|no|should|cancel)\b|[""“”/\\@:;]",Opt),
        Asking=new("^"+Ask,Opt),
        // A sentence beside the request that only tells how things are.
        Story=new(@"^(?:i|i'm|i've|my|it|it's|its|this|that|the|he|she|we|they|there)\b",Opt),
        // "I want to hear jazz" is a second wish, and so is anything with "you".
        Wish=new(@"\b(?:want|wanna|need|like to|would|could|can|please|you|let's|tell|show|should)\b",Opt),
        Lead=new(@"^(?:(?:(?:hey|hi|ok|okay|so|well|now|also|computer|please|just|kindly|maybe|actually)\b[, ]*)|(?:can|could|would|will) you\b[, ]*|i (?:want|need) you to |i'd like you to |i would like you to |would you mind |help me(?: to| out and)? |go ahead and |(?:make|get|have|tell) (?:my|the|this) (?:computer|pc|laptop) (?:to )?(?=(?:bring|open|show|close|turn|play|go|put|save|start|stop|mute)\b))+",Opt),
        Tail=new(@"(?:[, ]+(?:please|thanks|thank you|for (?:me|us|her|him|them)|right now|now|real quick|quickly|if you can|will you|would you|okay|ok))+$",Opt),
        Reason=new(@"[, ]+(?:so(?: that)? (?:i|we|he|she|they|it|my|the|that|people|everyone|nobody)\b.*|because\b.*|since (?:i|it|my|the)\b.*|in case\b.*|as i\b.*)$",Opt),
        Aside=new(@"(?<=\b(?:page|webpage|website|site|article|recipe|story|post|picture|photo|image|video|song|track|tab|file|document|thing|one)) (?:(?:that |which )?(?:i'm|i am|we're|we are) (?:currently |now )?(?:looking at|on|reading|watching|listening to|viewing|playing)(?: right now| now| at the moment)?)(?= (?:to|into|in|as|from|on|so|because)\b|,|$)|,? you know,?|,? like,",Opt),
        // Said beside the wish, this can be the part that tells which one or how much, or that it was no wish.
        Matters=new(@"\d|\b(?:left|right|top|bottom|upper|lower|first|second|third|last|next|previous|other|middle|front|behind|above|below|red|blue|green|yellow|black|white|gray|grey|orange|purple|old|older|oldest|new|newer|newest|big|bigger|small|smaller|the one|this one|that one|two|three|four|five|six|seven|eight|nine|ten|\w+teen|\w+ty percent|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred|percent|half|max|maximum|full|zero|joke|joking|kidding|wrong)\b",Opt);
    /// <summary>The wish alone, or null when there is nothing to leave out or it isn't one clear wish.</summary>
    internal static string? Of(string text)
    {
        if(text.Length is <8 or >300 || text.Any(char.IsControl))return null;
        string said=Regex.Replace(text.Replace('’','\'').Trim(),@"\s+"," ");
        var parts=Regex.Split(said,@"(?<=[.!?]) +").Select(p=>p.Trim(' ','.','!','?',',')).Where(p=>p!="").ToArray();
        if(parts.Length is 0 or >4)return null;
        string wish=parts[0];
        if(parts.Length>1){
            var asked=parts.Where(p=>Asking.IsMatch(p)).ToArray();
            if(asked.Length!=1 || parts.Any(p=>p!=asked[0] && (!Story.IsMatch(p) || Wish.IsMatch(p))))return null;
            if(parts.Any(p=>p!=asked[0] && (Matters.IsMatch(p) || Never.IsMatch(p))))return null;
            wish=asked[0];
        }
        wish=Aside.Replace(wish," ");
        for(int i=0;i<4;i++){
            string before=wish;
            // "So I can read, and then close it" has a second wish in it.
            if(Reason.Match(wish) is {Success:true} why && (Regex.IsMatch(why.Value,@"\b(?:and|then|also|but|not)\b",Opt) || Matters.IsMatch(why.Value)))return null;
            wish=Lead.Replace(Tail.Replace(Reason.Replace(wish,""),""),"").Trim(' ',',');
            if(wish==before)break;
        }
        wish=Regex.Replace(wish," +"," ");
        // "Saving this page" after "would you mind" stays as it is. The next reader knows that form.
        return wish.Length<3 || Never.IsMatch(wish) || wish.Equals(said.TrimEnd('.','!','?'),StringComparison.OrdinalIgnoreCase)?null:wish;
    }
}
