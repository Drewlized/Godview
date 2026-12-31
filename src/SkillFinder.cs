using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum SkillMode{
    /// <summary>The whole request is one of the ways to ask.</summary>
    Do,
    /// <summary>The words fit, but not their order. Only a question may follow.</summary>
    Maybe,
    /// <summary>"How do I ...": explain it and do nothing.</summary>
    Explain}
/// <param name="App">The app it is for: the one that was named, or the one in front.</param>
internal sealed record SkillFound(Skill Skill,SkillMode Mode,string App,IReadOnlyDictionary<string,string> Values);

/// <summary>Finds the skill for a request. It only reads words: no model, no screen and no network.</summary>
internal static class SkillFinder
{
    const RegexOptions Plain=RegexOptions.CultureInvariant;
    static readonly Regex Ask=new(@"^ *(?:(?:tell|show|teach|explain to) me |explain |do you know |i don't know |what is |what's |whats )?(?:how (?:(?:do|can|would|could|should|did) (?:i|you|we|one|someone)|to|does one|i can)|(?:the |a )?(?:keyboard )?(?:shortcut|hotkey|short cut|key|keys|keyboard command) (?:for|to)|(?:the |a )?(?:best |easiest |fastest |quickest )?way to|where (?:do|can) i|is there (?:a|any) way to|(?:is it possible|am i able) to|can i) +(?=[^ ])",Plain);
    static readonly Regex No=new(@"(?:^| )(?:don't|dont|do not|never|without|instead|unless|not|didn't|isn't|won't|shouldn't|stop asking|cancel|if|when|why|because|after|before|until|tomorrow|later|tonight|in (?:a|an|\d+) (?:minutes?|hours?)) ",Plain);
    static readonly Regex Here=new(@" +(?:in|on|from|for|of) (?:this|the current|the) (?:app|program|page|window|document|doc|sheet|spreadsheet|workbook|file|presentation|deck|video|meeting|call|website|site) *$",Plain);
    // Why somebody wants it changes nothing about what to do.
    static readonly Regex Reason=new(@" +(?:so(?: that)? (?:i|it|they|we|that|nobody|everyone|people)(?:'s| |'m)|because |since (?:i|it) |by accident|by mistake|accidentally|as (?:it|this) is).*$",Plain);
    // "This page I'm looking at" is this page.
    static readonly Regex InFront=new(@"(?<= (?:this|the|that|current) [a-z ]{2,24}?) (?:(?:that|which) )?(?:i'm|i am|we're|we are) (?:(?:currently|right now|just) )?(?:looking at|on|viewing|reading|watching|listening to|working on|playing)(?= |$)",Plain);
    // "My eyes are bad. Could you make it bigger?" asks for the last part. Not when the first part takes something back.
    static readonly Regex Story=new(@"^(?<first>[^.!?]{3,200}[.!]) +(?<ask>(?:please|(?:can|could|would|will) you) [^.!?]+[.!?]?)$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    static readonly Regex TakesBack=new(@"(?i)\b(?:no|not|don'?t|never|wait|stop|cancel|forget|said|says|wrote|asked|told|after|when|if|before|until|tomorrow|later)\b|n['’]t\b");
    // Words that turn a request around. When only one side has them, it is another request.
    static readonly Regex Turns=new(@"^(?:on|off|up|down|in|out|show|hide|unhide|start|stop|begin|end|next|previous|last|first|top|bottom|left|right|open|close|add|remove|delete|clear|undo|redo|mute|unmute|pin|unpin|lock|unlock|freeze|unfreeze|accept|decline|reject|raise|lower|increase|decrease|bigger|smaller|all|new|old|everyone|everybody|read|unread|forward|back|enable|disable|leave|join|send|archive|second|third|fourth|fifth|sixth|seventh|eighth|other|another|every|\d+)$",Plain);

    // Words that change nothing about a request.
    static readonly HashSet<string> Soft=[.."really very little bit whole entire current just maybe quick quickly properly nicely always want need like thing stuff kindly instead actually simply whole full normal okay sure somehow".Split(' ')];
    // A question about the state of things, or words to write down, is not a request to do them.
    static readonly Regex Other=new(@"^ *(?:is|are|was|were|did|does|do|has|have|had|should|who|what|which|why|when|type|write|dictate|say|spell|enter|tell|text|message|email|send|ask|remind|call|paste|reply|note|summarize|summarise|explain|translate|describe|read|calculate|play) ",Plain);
    // "Google for red shoes" is a search somewhere else, and "cats, no, dogs" was not said to the end.
    static readonly Regex Elsewhere=new(@"^(?:(?:the )?(?:web|internet|google|bing|amazon|wikipedia|reddit|ebay|duckduckgo|maps|google maps|netflix|github|"+string.Join('|',SkillApps.All.Select(a=>a.Said))+@")(?: for| about)? |.* (?:on|in|at|from|using|with) (?:the )?(?:web|internet|google|bing|amazon|wikipedia|reddit|ebay|google maps|netflix|github|my (?:pc|computer|documents|downloads|desktop)|"+string.Join('|',SkillApps.All.Select(a=>a.Said))+@")$)|,? (?:no|no wait|wait|actually|i mean|sorry|scratch that|or rather),? ",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    internal static bool Turned(string word)=>Turns.IsMatch(word);

    sealed record Entry(Skill Skill,SkillPhrase[] Ways);
    static readonly Dictionary<Skill[],Dictionary<string,Entry[]>> books=new();
    static Dictionary<string,Entry[]> Book(Skill[] skills)
    {
        lock(books){
            if(books.TryGetValue(skills,out var ready))return ready;
            var entries=skills.Select(s=>new Entry(s,s.Say.Select(SkillPhrase.Read).ToArray())).ToArray();
            return books[skills]=SkillApps.All.ToDictionary(a=>a.Id,a=>entries.Where(e=>e.Skill.Apps.Contains(a.Id)).ToArray());
        }
    }
    static readonly (string App,Regex Before,Regex After)[] names=SkillApps.All.Select(a=>(a.Id,
        new Regex(@"^ *(?:(?:in|on|inside|using|with|from) )?(?:my |the )?(?:"+a.Said+@")(?: app| window| tab)? +(?=[^ ])",Plain),
        new Regex(@" +(?:in|on|inside|using|with|from|for|of|through|via) (?:my |the )?(?:"+a.Said+@")(?: app| window| tab| website)? *$",Plain))).ToArray();

    /// <param name="front">What is in front, closest first, from SkillApps.InFront.</param>
    internal static SkillFound? Find(string text,string[] front,Skill[]? skills=null)
    {
        if(text.Length is <3 or >300 || text.Any(char.IsControl))return null;
        if(Story.Match(text.Trim()) is {Success:true} story && !TakesBack.IsMatch(story.Groups["first"].Value) && !SeveralSteps(story.Groups["ask"].Value))text=story.Groups["ask"].Value;
        // "I want to know what is downloading" asks to see it.
        text=Regex.Replace(text,@"^\s*(?:i (?:want|need|would like|'d like) to |i'd like to )?(?:know|find out|check) (?=(?:what|which|who|how (?:far|long|big|large|much|many))\b)","see ",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        var book=Book(skills??SkillBook.All);
        var said=SkillWords.Read(text);
        bool asks=false;
        if(Ask.Match(said.Plain) is {Success:true} ask){asks=true;said=said.Without(ask);}
        if(said.Empty)return null;
        // A named app comes first. "In Excel, freeze the top row" is about Excel, whatever is in front.
        var tries=new List<(string App,SkillWords Said)>();
        // "In VLC so that it fills the screen": the reason stands behind the name.
        foreach(var words in Reason.Match(said.Plain) is {Success:true,Index:>0} why?new[]{said,said.Without(why)}:[said])
        foreach(var (app,before,after) in names){
            if(after.Match(words.Plain) is {Success:true} a)tries.Add((app,words.Without(a)));
            // "Word count" begins with a name and is not about it, so the preposition decides unless nothing else fits.
            if(before.Match(words.Plain) is {Success:true} b)tries.Add((app,words.Without(b)));
        }
        foreach(var (app,rest) in tries)if(Exact(book[app],app,rest,asks) is {} named)return named;
        foreach(string app in front)if(book.TryGetValue(app,out var here) && Exact(here,app,said,asks) is {} found)return found;
        if(Exact(book["settings"].Where(e=>e.Skill.Anywhere).ToArray(),"settings",said,asks) is {} page)return page;
        if(No.IsMatch(" "+said.Plain+" ") || !asks && Other.IsMatch(said.Plain) || text.IndexOfAny(['"','“','”'])>=0)return null;
        foreach(var (app,rest) in tries)if(Near(book[app],app,rest,asks) is {} named)return named;
        foreach(string app in front)if(book.TryGetValue(app,out var here) && Near(here,app,said,asks) is {} found)return found;
        return null;
    }

    // Words to write down or a question about content. "Text is too small", "what was I watching"
    // and "let me say something" can still mean a task.
    static readonly Regex Content=new(@"^ *(?:(?:please|can you|could you) )?(?:is|are|was|were|did|does|has|have|had|should|who|type|write|dictate|say|spell|enter|tell|send|ask|remind|paste|reply|summarize|summarise|explain|translate|describe|calculate|play) ",Plain);
    /// <summary>"How do I ...", a question about content, words to write, or several jobs in one. No single skill is meant.</summary>
    internal static bool NotOneTask(string text)
    {
        var said=SkillWords.Read(text);
        return said.Empty || Ask.IsMatch(said.Plain) || Content.IsMatch(text.ToLowerInvariant()) || SeveralSteps(text) || text.IndexOfAny(['"','“','”'])>=0;
    }

    static readonly string[] everywhere=SkillApps.All.Select(a=>a.Id).ToArray();
    /// <summary>False when no app has a skill for these words, whatever is in front.</summary>
    /// <summary>"How do I ..." about a task that a skill knows.</summary>
    internal static bool Asking(string text)=>text.Length is >=3 and <=300 && !text.Any(char.IsControl) && Ask.IsMatch(SkillWords.Read(text).Plain) && Possible(text);
    internal static bool Possible(string text,Skill[]? skills=null)=>Find(text,everywhere,skills)!=null;

    static SkillFound? Exact(Entry[] entries,string app,SkillWords said,bool asks)
    {
        var forms=new List<SkillWords>{said};
        if(Here.Match(said.Plain) is {Success:true} here && here.Index>0)forms.Add(said.Without(here));
        if(Reason.Match(said.Plain) is {Success:true,Index:>0} reason)forms.Add(said.Without(reason));
        forms.AddRange(forms.ToArray().Where(f=>InFront.IsMatch(f.Plain)).Select(f=>f.Leave(InFront.Match(f.Plain))));
        // "Would you mind freezing" and "the shortcut for freezing".
        forms.AddRange(forms.ToArray().SelectMany(f=>f.Bare()));
        foreach(var form in forms){
            var places=new SkillPhrase.Places(form);
            var hits=new List<(Skill Skill,Dictionary<string,string> Values,int Loose)>();
            foreach(var e in entries)foreach(var way in e.Ways)
                if(way.Match(form,places) is {} values && !values.Values.Any(v=>SeveralSteps(v) || Elsewhere.IsMatch(v+""))){hits.Add((e.Skill,values,values.Values.Sum(v=>v.Length)));break;}
            if(hits.Count==0)continue;
            // The fewest words left to a slot explains the request best. A tie is not a choice to make alone.
            int least=hits.Min(h=>h.Loose);
            var best=hits.Where(h=>h.Loose==least).ToArray();
            return best.Length==1?new(best[0].Skill,asks?SkillMode.Explain:SkillMode.Do,app,best[0].Values):null;
        }
        return null;
    }
    // "Search for cats and then open the first one" is a job with more steps.
    static bool SeveralSteps(string value)=>Regex.IsMatch(value,@"(?i)\b(?:and then|then|and (?:click|open|press|send|delete|type|play|close|save|turn|go to|reply|select|choose))\b");

    static SkillFound? Near(Entry[] entries,string app,SkillWords said,bool asks)
    {
        var list=said.List();
        if(list.Length is <2 or >14)return null;
        var words=list.Select(SkillWords.Stem).ToHashSet();
        var hits=new List<(Skill Skill,int Score)>();
        foreach(var e in entries){
            int score=0;
            foreach(var way in e.Ways){
                int covered=way.Covers(words);
                if(covered==0)continue;
                var extra=words.Where(w=>!way.Vocabulary.Contains(w)).ToArray();
                // A word that no phrase knows can change everything: "move up a tab" is not "move up a folder".
                if(extra.Any(w=>Turned(w) || !SkillWords.Small(w) && !Soft.Contains(w)))continue;
                score=Math.Max(score,covered*4-extra.Count(w=>!SkillWords.Small(w)));
            }
            if(score>0)hits.Add((e.Skill,score));
        }
        if(hits.Count==0)return null;
        int most=hits.Max(h=>h.Score);
        var best=hits.Where(h=>h.Score==most).ToArray();
        return best.Length==1?new(best[0].Skill,asks?SkillMode.Explain:SkillMode.Maybe,app,new Dictionary<string,string>()):null;
    }

    // Words that people use for the same thing. Only for hints, which decide nothing.
    static readonly Dictionary<string,string> same=string.Join(' ',["chart=graph,plot,diagram","duplicate=repeat,repeated,twice,double,dupe","header=title,titles,heading","subtitle=caption,cc","quit=exit,leave,end,stop","big=bigger,large,larger,biggest,largest,huge,highest","small=smaller,tiny,little,lowest","delete=remove,rid,erase,clear,wipe,away","picture=photo,image,wallpaper","computer=pc,laptop,machine","mic=microphone","camera=video,webcam","email=mail,message,mails","change=edit,changing,modify,set,adjust","sleep=asleep,sleeping","show=see,display,reveal,unhide,look","hide=conceal","person=people,someone,everyone","song=track,music","site=website,page,sites","sound=audio,volume,noise","slow=slower,slowly","fast=faster,quick,speed","preview=previews","format=formatting,styling,style","write=type,compose","online=available","sort=order,arrange,rank","annoying=popup"])
        .Split(' ').Select(x=>x.Split('=')).SelectMany(x=>x[1].Split(',').Select(w=>(Word:SkillWords.Stem(w),To:x[0]))).DistinctBy(x=>x.Word).ToDictionary(x=>x.Word,x=>x.To);
    static string Plainest(string word){word=SkillWords.Stem(word);return same.GetValueOrDefault(word,word);}
    static IEnumerable<string> Meaningful(string text)=>SkillWords.Read(text).List().Where(w=>!SkillWords.Small(w) && w.Length>1 && !Soft.Contains(w)).Select(Plainest).Distinct();
    static readonly Dictionary<Skill[],(Skill Skill,HashSet<string> Title,HashSet<string> Words)[]> meanings=new();

    /// <summary>
    /// Skills that may be about the same thing as a request that fits none of them. The planner gets them as a hint
    /// beside what it sees. Nothing is done because of this list alone.
    /// </summary>
    internal static Skill[] Likely(string text,string[] front,Skill[]? skills=null)
    {
        if(text.Length is <3 or >300)return [];
        skills??=SkillBook.All;
        (Skill Skill,HashSet<string> Title,HashSet<string> Words)[] all;
        lock(meanings)if(!meanings.TryGetValue(skills,out all!))
            meanings[skills]=all=skills.Select(s=>(s,Meaningful(s.Do).ToHashSet(),s.Say.SelectMany(w=>SkillPhrase.Read(w).Vocabulary).Select(Plainest).Concat(Meaningful(s.Do+" "+s.How)).ToHashSet())).ToArray();
        var here=all.Where(x=>x.Skill.Apps.Any(front.Contains)).ToArray();
        var asked=Meaningful(text).ToArray();
        if(here.Length==0 || asked.Length==0)return [];
        // A word that only a few skills of this app know says the most.
        double Weight(string w){int n=here.Count(x=>x.Words.Contains(w));return n==0?1:Math.Log((here.Length+1.0)/n);}
        var weights=asked.ToDictionary(w=>w,Weight);
        double whole=weights.Values.Sum();
        return here.Select(x=>(x.Skill,Score:asked.Where(x.Words.Contains).Sum(w=>weights[w]*(x.Title.Contains(w)?1.3:1))/whole))
            .Where(x=>x.Score>=.55).OrderByDescending(x=>x.Score).ThenBy(x=>x.Skill.Id,StringComparer.Ordinal).Take(2).Select(x=>x.Skill).ToArray();
    }

    // Words that belong in a password box or on a card never become part of a web address.
    internal static bool Private(string value)=>Regex.IsMatch(value,@"(?i)\b(?:password|passcode|pass code|pin code|cvv|cvc|social security|credit card|card number|verification code|secret|token)\b|\d(?:[ -]?\d){8,}");
}
