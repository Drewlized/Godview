using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// "What just happened?" and "what did that pop-up say?" The live view reads the window in front anyway. While this is on, the words
// of the last 30 seconds stay here, and nowhere else: no picture, no file, no log, and no AI model gets them. They are told, never followed.
// Off until the person turns it on. Pure, so it can be tested.
internal sealed class JustHappened{
    internal const int Lasts=30000;
    const int MostLooks=40,MostLines=250,LongLine=300,FewLines=5;
    internal enum Asked{No,Happened,PopUp,Message}
    /// <param name="Box">What a message box says. Null when none is there.</param>
    internal sealed record Look(long At,nint Window,nint Program,string App,string Title,string[] Lines,string[]? Box,bool Hidden){
        internal long Until{get;init;}            // 0 while it is what the window shows now.
        internal HashSet<string> Keys{get;init;}=[];
    }
    // Something that changed. Gone is when it went away again, 0 while it is still there.
    sealed record Change(string Kind,long At,Look In,string[] Words,long Gone=0);

    readonly object gate=new();
    readonly List<Look> looks=[]; // Oldest first.
    bool on;
    internal static readonly JustHappened Mine=new();
    internal bool On{get{lock(gate)return on;}set{lock(gate){on=value;if(!on)looks.Clear();}}}
    internal void Forget(){lock(gate)looks.Clear();}
    internal int Count{get{lock(gate)return looks.Count;}}

    // ---- What is kept -------------------------------------------------------------------------------------------

    static string Plain(string s)=>Regex.Replace(s,@"[\s\u200b\u00a0]+"," ").Trim();
    // Only letters. A clock, a counter or a progress bar is the same line all the time.
    static string Key(string s)=>new(s.ToLowerInvariant().Where(char.IsLetter).ToArray());
    static readonly Regex ErrorCode=new(@"\b0x[0-9a-f]{4,8}\b",RegexOptions.IgnoreCase),
        CodeWord=new(@"\b(?:codes?|c[oó]digo|otp|2fa|pin|passw\w*|passcode|passphrase|keys?|tokens?|verif\w+|one time|one-time|log ?in|sign ?in)\b",RegexOptions.IgnoreCase),
        HarmlessCode=new(@"\b(?:error|exit|status|stop|zip|postal|area|country|source)[ -]codes?\b",RegexOptions.IgnoreCase);
    // Codes, addresses and numbers of accounts are taken out of a line. When that is not enough, the whole line goes.
    static string Without(string s){
        if(s.Length==0 || PrivateText.IsKey(s))return "";
        string Mask(Func<string,bool> secret)=>string.Join(" ",s.Split(' ').Select(w=>!ErrorCode.IsMatch(w) && secret(w)?"(hidden)":w));
        if(PrivateText.Details(ErrorCode.Replace(s,"")))s=Mask(w=>w.Any(char.IsDigit) || w.Contains('@'));
        else if(CodeWord.IsMatch(HarmlessCode.Replace(s,"")))s=Mask(w=>w.Count(char.IsDigit)>=3 || ScreenSecrets.LooksMade(w));
        return PrivateText.Details(ErrorCode.Replace(s,""))?"":s;
    }

    // A password, a PIN or the words of a recovery phrase are ordinary words. Only what is said about them tells them apart.
    const string SecretName=@"(?:pass ?(?:words?|codes?|phrases?)|pins?(?: codes?)?|(?:recovery|seed|backup|secret|security|mnemonic|master) (?:phrases?|words?|codes?|keys?|answers?|pins?)|(?:contraseña|passwort|kennwort|mot de passe|senha))",
        ListName=@"(?:(?:these|the|those|following|this)(?: (?:following|\d+|twelve|twenty four))* (?:words?|phrase)(?: (?:down|in (?:this )?order|somewhere safe|below))*)",
        Number=@"(?:zero|oh|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|double|triple|\d)";
    static readonly Regex Names=new(@"\b"+SecretName+@"\b",RegexOptions.IgnoreCase),
        // The secret itself comes next: "Your new password is:", "Recovery phrase", "Write down these words".
        Announces=new(@"\b(?:"+SecretName+"|"+ListName+@")(?: (?:is|are|es|ist|est|for [\p{L}\p{N} .'-]{1,40}|below|here|follows?|as follows|now))*\s*[:=.…-]*$",RegexOptions.IgnoreCase),
        Lists=new(@"\b(?:(?:recovery|seed|backup|secret|mnemonic) (?:phrases?|words?|codes?)|"+ListName+@")\b",RegexOptions.IgnoreCase),
        // What can be said of a password without saying it.
        Told=new(@"\b(?:"+SecretName+"|"+ListName+@")(?: for [\p{L}\p{N} .'-]{1,40}?)?\s*(?>(?:[:=]|\b(?:is|are|was|es|ist|est)\b:?)\s*)(?<it>(?!(?:not|now|never|no|in|on|too|so|very|wrong|correct|incorrect|invalid|expired|expiring|weak|strong|short|long|required|missing|empty|needed|optional|changed|updated|reset|saved|set|safe|being|going|about|already|still|only|ready|hidden|protected|case|different|the same|used|stored|sent|important|private|secret|your|a|an|at|must|should|longer|older|blocked|locked|disabled|enabled|off)\b)[^\s:=].*)$",RegexOptions.IgnoreCase),
        Spelled=new(@"\b"+Number+@"(?:[ ,-]+"+Number+@"){2,}\b",RegexOptions.IgnoreCase);
    static string WithoutSaid(string s){
        if(Told.Match(s) is {Success:true} m)s=s[..m.Groups["it"].Index]+"(hidden)";
        return Names.IsMatch(s)?Spelled.Replace(s,"(hidden)"):s;
    }

    /// <param name="own">The window itself is a message box of another window.</param>
    /// <param name="left">Words were left out before, when the window was read.</param>
    internal static Look From(ScreenNotes notes,long at,nint window,nint program,string app,bool own,bool left=false){
        bool hidden=notes.Hidden || left;
        string Clean(string s){
            s=Plain(s);
            string left=WithoutSaid(Without(s));
            if(left!=s){hidden=true;s=left;}
            return s.Length>LongLine?s[..LongLine]+"…":s;
        }
        string title=Clean(notes.Title);
        string titleKey=Key(title);
        var said=new List<string>();var lines=new List<string>();
        int below=0; // How many of the next lines belong to a secret that was announced.
        foreach(var p in notes.Pieces){
            if(p.Text.Length==0 || lines.Count>=MostLines)continue;
            string text=Clean(p.Text);
            if(text.Length==0){below=0;continue;}
            // The line after "Your new password is", and all the short ones after "Write down these words".
            bool announces=Announces.IsMatch(text);
            if(below>0 && !announces){
                bool one=below==1 || text.Split(' ').Length>4;
                below=one?0:below-1;
                if(p.Kind is not ("Button" or "SplitButton" or "CheckBox" or "TabItem" or "MenuItem")){hidden=true;continue;}
            }
            if(announces)below=Lists.IsMatch(text)?30:1;
            lines.Add(text);
            // The text reader also reads the title bar.
            if((own || p.Front) && p.Kind is "Text" or "Document" && !(p.Read && own && Key(text) is var k && (k.Length==0 || titleKey.StartsWith(k))))said.Add(text);
        }
        bool box=own || notes.Dialog!=null;
        return new(at,window,program,app,ShortTitle(title,app),lines.ToArray(),box?said.ToArray():null,hidden);
    }
    // "Report - Notepad" is Report.
    static string ShortTitle(string title,string app)=>app.Length==0?title:Regex.Replace(title,@"\s+[-–—]\s+[^-–—]*"+Regex.Escape(app)+"$","",RegexOptions.IgnoreCase);

    internal void Add(Look look){
        lock(gate){
            if(!on)return;
            look=look with{Until=0,Keys=look.Lines.Select(Key).Where(k=>k.Length>1).ToHashSet()};
            if(looks.Count>0 && looks[^1] is var last && last.Until==0){
                // Blinking, a clock, or nothing at all. The first one stays, because that is when it came.
                if(last.Window==look.Window && last.Title==look.Title && (last.Box==null)==(look.Box==null) &&
                    last.Keys.SetEquals(look.Keys) && last.Hidden==look.Hidden){looks[^1]=look with{At=last.At};return;}
                looks[^1]=last with{Until=look.At};
            }
            looks.Add(look);
            Drop(look.At);
        }
    }
    /// <summary>Another window is in front, or none that may be read.</summary>
    internal void Left(long now){lock(gate)if(looks.Count>0 && looks[^1].Until==0)looks[^1]=looks[^1] with{Until=now};}
    /// <summary>What was gone 30 seconds ago is forgotten. Called all the time while GODVIEW looks.</summary>
    internal void Fade(long now){lock(gate)Drop(now);}
    void Drop(long now){
        looks.RemoveAll(l=>l.Until!=0 && now-l.Until is <0 or >=Lasts);
        while(looks.Count>MostLooks)looks.RemoveAt(0);
    }

    // ---- The questions ------------------------------------------------------------------------------------------

    const string PopWords=@"(?:pop ?up(?: (?:box|window|message))?|dialog(?:ue)?(?: box)?|message box|alert(?: box)?)",MessageWords=@"(?:(?:error|warning)(?: message)?|message|notification|box)";
    static readonly Regex Said=new(@"^(?:what (?:did|was) (?:that|the|this) (?:(?:last|little|small|quick) )?(?:(?<pop>"+PopWords+")|(?<msg>"+MessageWords+@"))(?: (?:say|said|saying|about|ask|asking|want|tell me))?|"+
        @"what (?:did|was) (?:it say )?(?:in|on) (?:that|the) (?:(?<pop>"+PopWords+")|(?<msg>"+MessageWords+@"))(?: say)?|"+
        @"(?:read|tell) (?:me )?(?:that|the) (?:last )?(?<pop>"+PopWords+@") again)"+
        @"(?: (?:just now|just|right now|now|there|a (?:second|moment|minute) ago|before it (?:closed|disappeared|went away|vanished)|(?:that|which) (?:just |was just )?(?:closed|disappeared|went away|vanished|came up|popped up|showed up|appeared|there)))?$");
    static readonly Regex What=new(@"^what (?:(?:just )?happened(?: (?:just now|there|here|now|on (?:my|the) screen|a (?:second|moment) ago))?|just popped up|just came up|just appeared|just showed up|just changed on (?:my|the) screen)$");
    internal static Asked Read(string q){
        if(q.Length>120)return Asked.No;
        q=Regex.Replace(q.ToLowerInvariant().Replace("’","").Replace("'",""),@"[^\p{L}\p{N}]+"," ").Trim();
        q=Regex.Replace(q,@"^(?:(?:hey |okay |ok )?god ?view |(?:okay|ok|so|and|hey|wait|now|well|um|uh|oh|whoa|please|sorry) |(?:can|could|would) you (?:please )?(?:tell me )?|tell me |do you know )+","");
        q=Regex.Replace(q,@" (?:please|again please|god ?view)$","");
        if(What.IsMatch(q))return Asked.Happened;
        var m=Said.Match(q);
        return !m.Success?Asked.No:m.Groups["pop"].Success?Asked.PopUp:Asked.Message;
    }

    // ---- The answers --------------------------------------------------------------------------------------------

    /// <summary>Null when the ordinary way has the better answer: this is off, the words ask for something else, or GODVIEW itself did it.</summary>
    /// <param name="did">When GODVIEW last did something, 0 for never.</param>
    internal string? Answer(string q,long now,long did=0){
        var asked=Read(q);
        if(asked==Asked.No)return null;
        lock(gate){
            if(!on)return null;
            Drop(now);
            var all=Changes().Where(c=>c.Gone==0 && c.Kind=="box" || now-(c.Gone==0?c.At:c.Gone)<Lasts).ToList();
            var box=all.LastOrDefault(c=>c.Kind=="box");
            if(asked!=Asked.Happened){
                if(box!=null)return Tell(box,now);
                // Many programs draw a message into their own window and tell Windows nothing about it.
                if(all.LastOrDefault(c=>c.Kind=="new") is {} fresh)return "I saw no separate pop-up. "+Tell(fresh,now);
                if(asked==Asked.Message)return null; // It can be a message that is there to be read.
                return looks.Count==0?"I wasn’t looking at a window in the last 30 seconds, so I can’t tell.":"I saw no pop-up in the front window in the last 30 seconds. One that closes very quickly can slip past me.";
            }
            // What GODVIEW did itself is told by the conversation. A pop-up that came after it is news.
            if(did!=0 && now-did is >=0 and <Lasts)return box!=null && box.At>did?Tell(box,now):null;
            all.RemoveAll(c=>now-Math.Max(c.At,c.Gone)>=Lasts);
            if(all.Count==0)return null;
            // The newest first, at most two, and a pop-up is never left out.
            var told=all.AsEnumerable().Reverse().Take(2).ToList();
            if(box!=null && all.Contains(box) && !told.Contains(box))told[^1]=box;
            return string.Join(" ",told.Select(c=>Tell(c,now)));
        }
    }
    static string Ago(long ms)=>(int)Math.Round(ms/1000d) switch{<=1=>"just now",var s=>s+" seconds ago"};
    static string Quote(IEnumerable<string> lines){
        string all=string.Join(" ",lines.Select(l=>".!?…:".Contains(l[^1])?l:l+"."));
        return "“"+(all.Length>400?all[..400].TrimEnd()+"…":all)+"”";
    }
    static string Tell(Change c,long now){
        string app=c.In.App.Length>0?c.In.App:"the window",ago=Ago(now-c.At),left=c.In.Hidden?" I left something out, because it looks private.":"";
        switch(c.Kind){
            case "box":
                string name=c.In.Title.Length>0 && c.In.Window!=c.In.Program && Key(c.In.Title)!=Key(app)?" called “"+c.In.Title+"”":"";
                return (c.Words.Length==0?$"A pop-up{name} came up in {app}, but I couldn’t read any words in it.":$"A pop-up{name} in {app} said: {Quote(c.Words)}")+
                    (c.Gone==0?" It is still there.":$" It closed {Ago(now-c.Gone)}.")+left;
            case "new":return $"This came up in {app} {ago}: {Quote(c.Words)}"+(c.Gone==0?"":" It is gone again.")+left;
            case "front":return $"{app} came to the front {ago}"+(c.In.Title.Length>0 && Key(c.In.Title)!=Key(app)?$", with “{c.In.Title}”.":".");
            case "page":return c.In.Title.Length>0?$"{app} went to “{c.In.Title}” {ago}.":$"{app} showed another page {ago}.";
            default:return $"Most of what {app} shows changed {ago}.";
        }
    }
    // From one look to the next.
    List<Change> Changes(){
        var list=new List<Change>();
        for(int i=0;i<looks.Count;i++){
            var now=looks[i];
            // The same window as it was before, also when a message box or another program came between.
            var was=looks.Take(i).LastOrDefault(l=>l.Window==now.Window);
            if(now.Box!=null && (was?.Box==null || !Alike(was.Box,now.Box) || was.Until!=now.At && now.Window!=now.Program)){
                int end=i;
                // What the box said last is what it said. A box of its own ends with its window.
                while(end+1<looks.Count && looks[end+1].Window==now.Window && looks[end+1].Box is {} next && Alike(next,now.Box))end++;
                list.Add(new("box",now.At,now,looks[end].Box!,looks[end].Until));
                continue;
            }
            if(now.Box!=null)continue;
            bool other=i>0 && looks[i-1].Program!=now.Program;
            if(other)list.Add(new("front",now.At,now,[]));
            if(was==null)continue;
            if(was.Title!=now.Title && Key(was.Title)!=Key(now.Title)){if(!other)list.Add(new("page",now.At,now,[]));continue;}
            var boxed=was.Box?.Select(Key).ToHashSet();
            var before=was.Box==null?was:looks.Take(i).LastOrDefault(l=>l.Window==now.Window && l.Box==null)??was;
            var fresh=now.Lines.Where(l=>Fresh(l,before.Keys) && boxed?.Contains(Key(l))!=true).DistinctBy(Key).ToArray();
            if(fresh.Length==0)continue;
            // Scrolled, or another part of the program.
            if(fresh.Length>FewLines){if(!other && fresh.Length*2>now.Lines.Length)list.Add(new("much",now.At,now,[]));continue;}
            // Is it gone in a later look at the same window?
            var after=looks.Skip(i+1).FirstOrDefault(l=>l.Window==now.Window && fresh.All(f=>Fresh(f,l.Keys)));
            list.Add(new("new",now.At,now,fresh,after?.At??0));
        }
        return list;
    }
    static bool Alike(string[] a,string[] b){
        var x=a.Select(Key).Where(k=>k.Length>1).ToHashSet();var y=b.Select(Key).Where(k=>k.Length>1).ToHashSet();
        return x.Count==0 || y.Count==0 || x.Any(k=>!Fresh(k,y));
    }
    // The text reader takes a letter for another one now and then. That is no new line.
    static bool Fresh(string line,HashSet<string> before){
        string key=Key(line);
        if(key.Length<3 || before.Contains(key))return false;
        return !before.Any(b=>Math.Abs(b.Length-key.Length)*5<=key.Length && Pairs(b,key)>=.75 || key.Length>=6 && b.Contains(key));
    }
    static double Pairs(string a,string b){
        if(a.Length<2 || b.Length<2)return a==b?1:0;
        var left=Enumerable.Range(0,a.Length-1).Select(i=>a.Substring(i,2)).GroupBy(p=>p).ToDictionary(g=>g.Key,g=>g.Count());
        int same=0;
        for(int i=0;i<b.Length-1;i++)if(left.TryGetValue(b.Substring(i,2),out int n) && n>0){same++;left[b.Substring(i,2)]=n-1;}
        return 2d*same/(a.Length+b.Length-2);
    }
}
