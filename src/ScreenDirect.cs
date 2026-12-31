using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Questions whose answer can be read off the window exactly. No model, so nothing can be made up:
// a certain paragraph, whether a call hears or sees you, and what is different since the last look.
internal static class ScreenDirect
{
    const RegexOptions I=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Lead=@"^(?:(?:hey|ok|okay|so|and|um|uh|please|orbit|godview|now|well|wait|hang on|just)[, ]+)*";
    static readonly string[] Order=["first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth"];
    static readonly string[] Count=["no","one","two","three","four","five","six","seven","eight","nine","ten"];
    static string Many(int n)=>n<Count.Length?Count[n]:n.ToString();

    static readonly Regex Nth=new(Lead+@"(?:(?:can|could|would|will) you )?(?:please )?(?:read|tell)(?: me| us)?(?: out)?(?: aloud)? (?:the |just the )?(?:(?<nth>first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|final|second to last|next to last)(?: (?<n>two|three|four|2|3|4))?|(?<n>\d) (?<nth>first|last)) (?:paragraphs?|sections? of text)(?: (?:out loud|out|aloud|please|to me|for me|here|on (?:the|this) (?:page|screen)|of (?:this|the|that) (?:page|article|text|letter|email|mail)))*[?.!]*$",I);
    static readonly Regex Bit=new(Lead+@"(?:(?:can|could|would|will) you )?(?:please )?read(?: me| us)?(?: out)? (?:the |that )?(?:bit|part|paragraph|section|passage) (?:about|on|with|where it talks about) (?:the |my |our |that )?(?<what>[\p{L}\p{N} ’'-]{3,40}?)(?: (?:would you|will you|for me|to me|please|out loud|aloud|out|again))*[?.!]*$",I);
    // Whole questions only. "Turn my camera off" and "start the meeting with my camera off" want something done, and somebody who
    // is told how it is instead believes that it was done.
    const string If=Lead+@"(?:(?:(?:can|could|would) you )?(?:please )?(?:tell me|check|see) (?:if|whether) |(?:do you know|can you see|can you tell) (?:if|whether) )";
    const string Yet=@"(?:still |currently |actually |really |already |all |now )*";
    const string End=@"(?: (?:right now|now|currently|still|yet|at the moment|here|there|okay|ok|please|too|properly|at all|(?:in|on|during) (?:this|the|my) (?:call|meeting)|or (?:not|am i muted|unmuted|muted|off|on)))*[?.!, ]*$";
    const string Mic=@"(?:my|the) (?:mic|microphone|audio|sound)",Cam=@"(?:my|the) (?:camera|cam|webcam|video)";
    static readonly Regex Hears=new(Lead+@"(?:can|could|do|does) (?!you\b)(?:\w+ ){1,2}"+Yet+"hear me"+End+"|"+If+@"(?!you\b)(?:\w+ ){1,2}(?:can |could )?"+Yet+"hears? me"+End,I);
    static readonly Regex Sees=new(Lead+@"(?:can|could|do|does) (?!you\b)(?:\w+ ){1,2}"+Yet+"see me"+End+"|"+If+@"(?!you\b)(?:\w+ ){1,2}(?:can |could )?"+Yet+"sees? me"+End,I);
    const string Silent=@"(?:(?:un)?muted?|on mute)",MicSet=@"(?:muted?|unmuted|on mute|on|off|live|open|working)";
    static readonly Regex Muted=new(Lead+"(?:am i|are we) "+Yet+Silent+End+"|"+Lead+"is "+Mic+" "+Yet+MicSet+End+"|"+Lead+"did i (?:un)?mute(?: myself| "+Mic+")?"+End+"|"+Lead+"did i (?:turn|switch) (?:"+Mic+" (?:on|off)|(?:on|off) "+Mic+")"+End+
        "|"+If+"(?:(?:i am|i[’']?m|we are|we[’']?re) "+Yet+Silent+"|"+Mic+" is "+Yet+MicSet+")"+End,I);
    static readonly Regex Camera=new(Lead+"is "+Cam+" "+Yet+"(?:on|off|running|working)"+End+"|"+Lead+"am i "+Yet+"on camera"+End+"|"+Lead+"did i (?:turn|switch) (?:"+Cam+" (?:on|off)|(?:on|off) "+Cam+")"+End+
        "|"+If+"(?:"+Cam+" is "+Yet+"(?:on|off|running|working)|(?:i am|i[’']?m) "+Yet+"on camera)"+End,I);
    static readonly Regex Set=new(Lead+@"is (?:the |my |that |this )?(?<what>[\p{L}\p{N} -]{2,40}?)(?: thing| setting| option| switch| mode)? (?:still |currently |actually |already )?(?:turned |switched )?(?<way>on|off|enabled|disabled)(?: (?:now|right now|here|at the moment))?[?.!]*$",I);
    // A switch in the window says exactly how it is set. Without one of that name the question goes on.
    static ScreenQuestion.Say? Switch(ScreenNotes notes,Match m){
        static string Bare(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N} ]","");
        var words=Bare(m.Groups["what"].Value).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var fit=notes.Pieces.Where(p=>p.State is "on" or "off" && p.Text.Length>0 && Bare(p.Text).Split(' ') is var name && words.All(name.Contains)).ToArray();
        if(words.Length==0 || fit.Length==0 || fit.Select(p=>p.Text).Distinct().Count()>1)return null;
        bool on=fit[0].State=="on",asked=m.Groups["way"].Value.ToLowerInvariant() is "on" or "enabled";
        return new($"{(on==asked?"Yes":"No")}, “{fit[0].Text}” is {fit[0].State}.",fit[0].Box,fit[0].Text);
    }
    static readonly Regex Changed=new(Lead+@"(?:(?:can|could) you tell me )?(?:what(?:[’']?s| has| have| is| did| was)? (?:just )?(?:changed?|different|new)\b|(?:did|has|have) (?:anything|something|this|it|that|the (?:page|window|screen|list)) (?:here |just )?changed?\b|(?:is|was) (?:anything|something) (?:different|new)\b)",I);
    internal static bool Asks(string q)=>Nth.IsMatch(q) || Bit.IsMatch(q) || Hears.IsMatch(q) || Sees.IsMatch(q) || Muted.IsMatch(q) || Camera.IsMatch(q) || Changes(q);
    // "What's new in version 9" asks about words on the page. "What changed" and "what's new here" ask about time.
    static bool Changes(string q)=>Changed.Match(q) is {Success:true} m && (!Regex.IsMatch(m.Value,@"\bnew$",I) || Regex.IsMatch(q[m.Length..],@"^(?:\s+(?:here|now|on (?:my|the|this) (?:screen|page)|in (?:this|the) (?:window|list)|since .*))?\W*$",I)) &&
        !Regex.IsMatch(q[m.Length..],@"\b(?:in|with|between|by|about|for) (?!(?:the|this|my) (?:window|screen|page|list|last|past)\b)\w",I);

    internal sealed record Seen(ScreenNotes Notes,TimeSpan Ago);
    // "Since five minutes ago" means the look nearest to that. Otherwise it is the last one.
    internal static Seen? Before(IEnumerable<Seen> looks,string q){
        var all=looks.ToArray();
        if(all.Length==0)return null;
        var said=Regex.Match(q,@"\b(?<n>\d{1,2}|a|one|two|three|four|five|six|seven|eight|nine|ten) minutes? ago\b|\blast (?<n>\d{1,2}|minute|two|three|four|five|ten)\b",I);
        if(!said.Success)return all.MinBy(l=>l.Ago);
        string n=said.Groups["n"].Value.ToLowerInvariant();
        double minutes=double.TryParse(n,out double d)?d:n is "a" or "minute"?1:Array.IndexOf(Count,n);
        return all.MinBy(l=>Math.Abs(l.Ago.TotalMinutes-minutes));
    }
    internal static ScreenQuestion.Say? Answer(ScreenNotes notes,string q,Seen? before){
        q=q.Trim();
        if(Nth.Match(q) is {Success:true} nth)return Paragraph(notes,nth);
        if(Bit.Match(q) is {Success:true} bit)return About(notes,bit.Groups["what"].Value);
        if(Hears.IsMatch(q) || Muted.IsMatch(q))return Call(notes,q,false);
        if(Sees.IsMatch(q) || Camera.IsMatch(q))return Call(notes,q,true);
        if(Set.Match(q) is {Success:true} set && Switch(notes,set) is {} way)return way;
        return Changes(q)?Difference(notes,q,before):null;
    }

    // Lines of one text right below each other are one paragraph. A web page gives each paragraph whole, a text reader gives lines.
    internal static List<(string Text,Rectangle Box)> Paragraphs(ScreenNotes notes,bool behind=false){
        var found=new List<(string Text,Rectangle Box,int Tall,int Pane,bool Read)>();
        bool front=notes.Dialog!=null && !behind;
        foreach(var row in notes.Rows.Where(r=>front?r[0].Front:!r[0].Side && !(behind && r[0].Front))){
            // A link in the middle of a sentence is a part of it.
            var parts=new List<(string Text,Rectangle Box)>();
            foreach(var p in row.Where(p=>p.Kind is "Text" or "Hyperlink" or "ListItem" or "Document" && p.Text.Length>0)){
                if(parts.Count>0 && p.Box.Left-parts[^1].Box.Right is >-4 and <14)parts[^1]=(parts[^1].Text+(Regex.IsMatch(p.Text,@"^[.,;:!?)]")?"":" ")+p.Text,Rectangle.Union(parts[^1].Box,p.Box));
                else parts.Add((p.Text,p.Box));
            }
            if(parts.Count!=1)continue;
            var (text,box)=parts[0];bool read=row.Any(p=>p.Read);
            // Only the text reader takes a paragraph apart into its lines.
            if(read && found.Count>0 && found[^1] is var last && last.Read && last.Pane==row[0].Pane && Math.Abs(last.Box.Left-box.Left)<=6 && box.Height<48 && Math.Abs(last.Tall-box.Height)<=Math.Max(4,box.Height*.3) && box.Top-last.Box.Bottom<box.Height*.75)
                found[^1]=(last.Text+" "+text,Rectangle.Union(last.Box,box),box.Height,last.Pane,true);
            else found.Add((text,box,box.Height,row[0].Pane,read));
        }
        return found.Where(p=>p.Text.Split(' ').Length>=5 && (Regex.IsMatch(p.Text,@"[.!?:…”""’')\]]$") || p.Text.Split(' ').Length>=12) && !p.Text.Contains('©')).Select(p=>(p.Text,p.Box)).ToList();
    }
    // The one paragraph about it, word for word. With a heading of that name, or with two of them, it takes more than looking.
    static ScreenQuestion.Say? About(ScreenNotes notes,string what){
        var words=Regex.Matches(what,@"[\p{L}\p{N}]{3,}").Select(m=>m.Value).ToArray();
        int Hits(string text)=>words.Count(w=>Regex.IsMatch(text,@"\b"+Regex.Escape(w.Length>4?w.TrimEnd('s'):w),I));
        var all=Paragraphs(notes);
        if(words.Length==0 || notes.Pieces.Any(p=>p.Kind=="Text" && p.Text.Split(' ').Length<6 && p.Text!=notes.Title && Hits(p.Text)==words.Length))return null;
        var fit=all.Where(p=>Hits(p.Text)==words.Length).ToArray();
        // The text behind a message box is still there to read.
        if(fit.Length==0 && notes.Dialog!=null)fit=Paragraphs(notes,true).Where(p=>Hits(p.Text)==words.Length).ToArray();
        return fit.Length==1?new(fit[0].Text,fit[0].Box,""):null;
    }
    static ScreenQuestion.Say Paragraph(ScreenNotes notes,Match m){
        var all=Paragraphs(notes);string which=m.Groups["nth"].Value.ToLowerInvariant();
        if(all.Count==0)return new("I can’t find any paragraphs in this window.",default,"",true);
        int many=m.Groups["n"].Success?int.TryParse(m.Groups["n"].Value,out int d)?d:Array.IndexOf(Count,m.Groups["n"].Value.ToLowerInvariant()):1;
        int at=which switch{"last" or "final"=>all.Count-many,"second to last" or "next to last"=>all.Count-2,_=>Array.IndexOf(Order,which)};
        if(at<0 || at+many>all.Count)return new($"I can only see {Many(all.Count)} paragraph{(all.Count==1?"":"s")} here, so there is no {which} one to read.",default,"",true);
        var picked=all.Skip(at).Take(many).ToArray();
        return new(string.Join(" ",picked.Select(p=>p.Text)),picked.Select(p=>p.Box).Aggregate(Rectangle.Union),"");
    }

    const string Voice=@"(?:my |your |the )?(?:mic(?:rophone)?|audio)";
    const string Video=@"(?:my |your |the )?(?:camera|cam|webcam|video)";
    // What a button would do says how things are now: “Turn on microphone” means that it is off.
    static bool? On(ScreenNotes.Piece p,bool camera,bool call){
        string name=p.Text.Trim(),thing=camera?Video:Voice;
        if(name.Length is 0 or >60)return null;
        bool Is(string pattern)=>Regex.IsMatch(name,"^(?:"+pattern+@")(?=$|[\s,(+.:])",I);
        if(Is($"turn on {thing}|turn {thing} on|start {thing}|enable {thing}|unmute {thing}"))return false;
        if(Is($"turn off {thing}|turn {thing} off|stop {thing}|disable {thing}|mute {thing}"))return true;
        // “Mute” alone is also the button of a film. It counts only where one can hang up, too.
        if(!camera && call){
            bool pressed=p.State.StartsWith("on",StringComparison.Ordinal);
            if(Regex.IsMatch(name,@"^unmute\b(?! (?:all|everyone|others|tab|site|video|chat|notifications?|conversation|sound|speakers?))",I))return false;
            if(Regex.IsMatch(name,@"^mute\b(?! (?:all|everyone|others|tab|site|video|chat|notifications?|conversation|sound|speakers?|participants?))",I))return !pressed;
        }
        if(Is(thing) && p.State.Length>0)return p.State.StartsWith("on",StringComparison.Ordinal);
        return Regex.Match(name,"^"+thing+@"(?: is)? (?:(?<on>on|unmuted)|off|muted)\b",I) is {Success:true} m?m.Groups["on"].Success:null;
    }
    static ScreenQuestion.Say Call(ScreenNotes notes,string q,bool camera){
        var controls=notes.Pieces.Where(p=>p.Kind is "Button" or "SplitButton" or "CheckBox" or "MenuItem" or "TabItem").ToArray();
        bool call=controls.Any(p=>Regex.IsMatch(p.Text,@"^(?:leave|hang up|end (?:call|meeting)|disconnect|share (?:screen|content|now)|present now|raise (?:your )?hand|participants|people\b)",I));
        var said=controls.Select(p=>(p,on:On(p,camera,call))).Where(x=>x.on!=null).ToArray();
        string thing=camera?"camera":"microphone";
        if(said.Length==0)return new($"I can’t see a {thing} button in this window, so I can’t tell.",default,"",true);
        if(said.Select(x=>x.on).Distinct().Count()>1)return new($"The buttons here don’t agree about your {thing}, so I can’t tell for sure.",default,"",true);
        var (button,state)=(said[0].p,said[0].on==true);
        string why=button.State.Length>0?"":$" The button here says “{button.Text}”.";
        bool others=camera?Sees.IsMatch(q):Hears.IsMatch(q),negative=Regex.IsMatch(q,@"\b(?<!un)(?:muted?|off)\b",I);
        string answer=camera?
            others?state?"Yes, your camera is on.":"No, your camera is off.":$"{(state!=negative?"Yes":"No")}, your camera is {(state?"on":"off")}.":
            others?state?"Yes, your microphone is on.":"No, you’re muted.":$"{(state!=negative?"Yes":"No")}, {(state?"you’re not muted":"you’re muted")}.";
        return new(answer+why,button.Box,button.Text);
    }

    static string Row(ScreenNotes.Piece[] r)=>string.Join(", ",r.Where(p=>p.Kind!="Image" || p.Named).Select(p=>p.Kind is "Button"?p.Text:p.Line()));
    static ScreenQuestion.Say Difference(ScreenNotes notes,string q,Seen? before){
        if(before==null)return new("I haven’t looked at this window before, so I can’t tell what changed. I’ll keep in mind how it looks now. Ask me again in a while.",default,"",true);
        string ago=before.Ago.TotalSeconds<50?"a moment ago":before.Ago.TotalSeconds<100?"about a minute ago":$"about {Math.Round(before.Ago.TotalMinutes)} minutes ago";
        if(before.Notes.Title!=notes.Title && before.Notes.Rows.Select(Row).Intersect(notes.Rows.Select(Row)).Count()<Math.Min(before.Notes.Rows.Length,notes.Rows.Length)*.5)
            return new($"This is a different page now. When I last looked, {ago}, it was “{before.Notes.Title}”.",default,"");
        var gone=before.Notes.Rows.Where(r=>Row(r).Length>0).GroupBy(Row).ToDictionary(g=>g.Key,g=>new Queue<ScreenNotes.Piece[]>(g));
        var fresh=new List<ScreenNotes.Piece[]>();
        foreach(var r in notes.Rows.Where(r=>Row(r).Length>0)){
            if(gone.TryGetValue(Row(r),out var same) && same.Count>0)same.Dequeue();else fresh.Add(r);
        }
        var left=gone.Values.SelectMany(g=>g).ToList();
        var said=new List<string>();var where=default(Rectangle);
        foreach(var r in fresh){
            // The same row with one part different.
            var texts=r.Select(p=>p.Line()).ToArray();
            var old=left.Where(o=>o.Length==r.Length).Select(o=>(o,same:o.Select(p=>p.Line()).Zip(texts,(a,b)=>a==b).Count(x=>x))).Where(x=>x.same>0 && x.same*2>=r.Length).OrderByDescending(x=>x.same).Select(x=>x.o).FirstOrDefault();
            if(old!=null){
                left.Remove(old);
                int name=Enumerable.Range(0,r.Length).First(i=>old[i].Line()==texts[i]);
                string called=string.Join(", ",Enumerable.Range(0,r.Length).Where(i=>old[i].Line()==texts[i]).Take(2).Select(i=>r[i].Text.Length>0?r[i].Text:texts[i]));
                said.Add(called+": "+string.Join(", ",Enumerable.Range(0,r.Length).Where(i=>old[i].Line()!=texts[i]).Select(i=>$"“{old[i].Line()}” is now “{texts[i]}”")));
            }else said.Add("New: "+Row(r));
            if(where.IsEmpty)where=r.Select(p=>p.Box).Aggregate(Rectangle.Union);
        }
        said.AddRange(left.Select(r=>"Gone: "+Row(r)));
        if(said.Count==0)return new($"Nothing. It looks the same as when I last looked, {ago}.",default,"");
        if(fresh.Count>Math.Max(6,notes.Rows.Length*.7))return new($"Most of this window is different from when I last looked, {ago}.",default,"");
        return new($"Since I last looked, {ago}: "+string.Join(". ",said.Take(4).Select(s=>s.TrimEnd('.')))+(said.Count>4?$". And {said.Count-4} more changes.":"."),where,"");
    }
}
