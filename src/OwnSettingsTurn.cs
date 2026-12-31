using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace DrewOrbit;

/// <summary>Changes the settings from words, through the same rows as the settings panel. Null means "not mine, carry on".</summary>
public partial class Popup
{
    const string AudioTrouble="The audio settings could not be changed. Open Speakers and calibration to see why.";
    const string WhatICanChange="Everything on my settings, in your own words. For example:\n“Talk quieter” or “use another voice”\n“Make the answers bigger”\n“Show me the next orb”\n“Turn on editing text”\n“Use the jellyfish” or “make the bar smaller”\n“Undo that” takes the last change back. “Open your settings” shows them all.";
    // The newest change, and the request it was made in.
    (int Turn,long At,Func<Task<string>> Back)? lastSetting;
    int ownTurns;

    /// <summary>The orbs come from their own table.</summary>
    void SetupLooks()=>LookChoices.Orb??=new("Orb","orbs?(?: design| style)?",
        ()=>OrbLooks.All.Select(o=>new LookPick(o.Id,o.Name,o.Sentence,()=>OrbLooks.Picture(o.Design),o.Words,o.Accent,o.Accent2)).ToArray(),
        ()=>design.ToString(),v=>{design=int.Parse(v);SetLook();Keep();}){Move=OrbLooks.Move};

    // "Put it back" is about the settings only right after a change there, or when it names them.
    // It comes before the floating answer, which moves itself back with the same words.
    async Task<string?> SettingBack(string q){
        bool plain=SettingWays.PlainUndo(q);
        if(!plain && ChangeByVoice.Read(q)?.Part!=Part.Back){SeeSettings();return null;}
        // Some settings are changed by older words or by a click, and those keep nothing for going back. The difference shows them.
        if(ChangedSettings() is {Length:>0} changed)Remember(()=>PutBack(changed));
        // "Undo that" is about a setting only when the last request, or a click since then, changed one.
        if(lastSetting is not {} last || Now-last.At>30*60000 || ownTurns-last.Turn>1 && (plain || !q.Contains("setting",StringComparison.OrdinalIgnoreCase))){SeeSettings();return null;}
        lastSetting=null;
        string said=await last.Back();
        SeeSettings();
        return said;
    }
    async Task<string?> OwnTurn(string q,WindowsOpen asked){
        string cmd=Actions.CommandText(q);
        if(asked.Own is {} own){
            var reply=own.Read(cmd,askedAbout,asked.Click);
            if(reply==OwnQuestion.Reply.Again){AskOwn(own);return own.Text;}
            if(reply==OwnQuestion.Reply.Click){AskOwn(own);return "That needs a click. Press “"+own.Button+"” on the card.";}
            ClearCard();
            if(reply!=OwnQuestion.Reply.Other)return reply==OwnQuestion.Reply.Yes?own.Run():"Okay. Nothing was changed.";
        }
        var said=ChangeByVoice.Read(q);
        var rows=OwnRows();
        // "Don't beep" is a request, although "don't" often begins talk about one.
        if(Intent.IsDiscussion(q) && !SettingWays.Ban(q))return null;
        if(said?.Part==Part.List)return WhatICanChange;
        if(said!=null)return await Said(said,rows);
        return OwnWords.Read(q,rows) is {} ask?await Apply(ask):null;
    }

    // The natural ways to say it. Parts that this version doesn't have stay unanswered here.
    async Task<string?> Said(SettingChange c,SettingRow[] rows){
        Task<string?> Switch(string row,bool on)=>rows.OfType<SwitchRow>().FirstOrDefault(r=>r.Name==row) is {} found?Apply(new(found,on)):Task.FromResult<string?>(null);
        SliderRow Slider(string row)=>rows.OfType<SliderRow>().First(r=>r.Name==row);
        ListRow List(string row)=>rows.OfType<ListRow>().First(r=>r.Name==row);
        switch(c.Part){
            case Part.Aloud:return await Switch("Read replies aloud",c.On);
            case Part.Loudness:return await Apply(new(Slider("Talking volume"),Number:ChangeByVoice.Loudness(voice.Loudness,c)));
            case Part.Pace:return await Apply(new(Slider("Talking speed"),Number:ChangeByVoice.Pace(voice.Speed,c)));
            case Part.Voice:return await Choose(List("Voice"),c.Name);
            case Part.Microphone:return await Choose(List("Microphone"),c.Name);
            case Part.Cue:return await Switch("Sound when it listens",c.On);
            case Part.KeepListening:return await Switch("Keep listening",c.On);
            case Part.Glow:return await Switch("Glow while listening",c.On);
            case Part.GlowMoves:return await Switch("Moving glow",c.On);
            case Part.LessMotion:return await Switch("Less motion",c.On);
            case Part.WindowsMotion:return await Switch("Follow the Windows animation setting",c.On);
            case Part.OnTop:return await Switch("Keep the bar on top",c.On);
            case Part.KeepTimers:return await Switch("Keep timers after a restart",c.On);
            case Part.Memory:return await Switch("Remember what I ask you to",c.On);
            case Part.AskFirst:return await Switch("Act without asking each time",!c.On);
            case Part.Answers:{
                string was=ReplyStyle.Text,next=c.Name switch{"short"=>"Keep answers short.","long"=>"Answer in more detail.",_=>""};
                if(was.Trim()==next)return "My answers are already set that way.";
                void Set(string v){ReplyStyle.Text=v;Keep();panel?.Refresh();}
                Set(next);Remember(()=>ReplyStyle.Text==next,()=>Set(was));
                return (c.Name switch{"short"=>"I’ll keep my answers short.","long"=>"I’ll answer in more detail.",_=>"I’ll answer the normal way."})+(was.Trim()!=""?" This replaces what you wrote under Answers.":"");
            }
            case Part.MicrophoneLevel:return MicrophoneLevel(c);
            case Part.Model:return ChooseAi(c.Name);
            case Part.LargeModel:return c.On?await Switch("Very large AI for hard questions",true):NoLargeAi()??await Switch("Very large AI for hard questions",false);
            case Part.Open:return c.Name switch{
                "online"=>Page("An online AI sends your words to another company, so you choose it there with a click.",()=>FullMenu(3)),
                "key"=>Page("Keys are never set by voice. Type it there yourself.",()=>FullMenu(4)),
                "hands"=>Page("",()=>Camera(this,new())),
                "training"=>Page("Learning your voice makes a recording on this PC, so you start it there with a click.",()=>ShowAudio(false)),
                _=>Page("Click “Shortcut to talk” and press the new keys.",()=>ShowPanel("More"))};
        }
        return null;
    }
    string Page(string text,Action open){Later(()=>{panel?.Leave(true);open();});return text==""?"Here it is.":text;}
    // A window that opens now would stand in front of the answer. The request ends first.
    async void Later(Action run){
        try{for(int i=0;i<100 && session!=null;i++)await Task.Delay(50);}catch(Exception){return;}
        if(!Dispatcher.HasShutdownStarted)run();
    }
    // A second reading of the same sentence can come after the question. It ends what a spoken "yes" may answer, but the
    // card and its button belong together: while the card is there, a click works, and when the question is over, both go.
    OwnQuestion? ownCard;
    bool ownShown;
    partial void DropOwn(bool card){ownCard=null;if(card && ownShown)ClearCard();}
    void AskOwn(OwnQuestion own){
        Ask(new(null,0,null,false,Own:own),45);ownCard=own;
        Later(()=>{
            if(ownCard!=own)return;
            panel?.Leave(true); // It would stand over the card.
            SetMini(true); // The button is on the small bar. Behind the open menu nobody would find it.
            Notice("",own.Text,own.Button,()=>{DropWindowsQuestion();Caption(own.Run());});
            ownShown=mode!=4;
        });
    }
    void Remember(Func<bool> untouched,Action back)=>Remember(()=>{
        if(!untouched())return Task.FromResult("That was changed again since, so I left it alone.");
        panelTrouble="";back();panel?.Refresh();
        return Task.FromResult(panelTrouble!=""?panelTrouble:"It’s back the way it was.");
    });
    void Remember(Func<Task<string>> back){lastSetting=(ownTurns,Now,back);SeeSettings();} // A click after this one is newer.
    // The panel shows a problem in one line. In words it is the answer.
    string Done(string text)=>panelTrouble!=""?panelTrouble:text;

    async Task<string?> Apply(OwnAsk ask){
        panelTrouble="";
        switch(ask.Row){
            case SwitchRow s:{
                bool want=ask.On==true;
                if(s.Get()==want)return $"“{s.Name}” is already {(want?"on":"off")}.";
                string Set(){
                    s.Set(want);panel?.Refresh();
                    if(panelTrouble!="")return panelTrouble;
                    // Going back to "on" asks again where turning it on asks.
                    Remember(async()=>s.Get()!=want?"That was changed again since, so I left it alone.":await Apply(new(s,!want))??"");
                    return $"“{s.Name}” is {(want?"on":"off")} now.";
                }
                if(want && s.AskOn is {} first){
                    AskOwn(new(first.Question,first.Button,first.Only,Set));
                    return first.Question;
                }
                return Set();
            }
            case ChoiceRow c:{
                string was=c.Get(),next=ask.Next?c.Options[(Array.IndexOf(c.Options,was)+1)%c.Options.Length]:ask.Value!;
                if(was==next)return $"{c.Name} is already {next.ToLowerInvariant()}.";
                c.Set(next);panel?.Refresh();
                Remember(()=>c.Get()==next,()=>c.Set(was));
                return Done($"{c.Name} is {next.ToLowerInvariant()} now.");
            }
            case SliderRow s:{
                double was=s.Get(),next=OwnWords.To(ask,s,was);
                if(Math.Abs(next-was)<1e-6)return $"{s.Name} is already {(ask.Step>0?"at its highest":ask.Step<0?"at its lowest":"at")} {s.Say(was)}.".Replace("highest ","highest, ").Replace("lowest ","lowest, ");
                void Set(double v){s.Set(v);s.Done?.Invoke();panel?.Refresh();}
                Set(next);double set=s.Get();
                Remember(()=>Math.Abs(s.Get()-set)<1e-6,()=>Set(was));
                return Done($"{s.Name}: {s.Say(next)}.");
            }
            case PicksRow {Picks:var picks}:{
                var all=picks.All();
                string was=picks.Get();
                if(ask.Play && ask.Value==null){picks.Play!(was);return "";}
                var pick=ask.Next?all[(Array.FindIndex(all,o=>o.Id==was)+1)%all.Length]:all.First(o=>o.Id==ask.Value);
                if(ask.Play){picks.Play!(pick.Id);return pick.Id==was?"":$"That’s {pick.Name}. Say “use {pick.Name} as the {picks.Name.ToLowerInvariant()}” to keep it.";}
                if(pick.Id==was)return $"{picks.Name}: {pick.Name} is already chosen.";
                picks.Set(pick.Id);panel?.Refresh();
                Remember(()=>picks.Get()==pick.Id,()=>picks.Set(was));
                return Done($"{picks.Name}: {pick.Name}.");
            }
            case ListRow l:return await Choose(l,ask.Value??"");
            case WordsRow w:{
                string was=w.Get(),next=ask.Value??"";
                if(was.Trim()==next.Trim())return next==""?$"“{w.Name}” is already empty.":$"“{w.Name}” already says that.";
                void Set(string v){w.Set(v);w.Done();panel?.Refresh();}
                Set(next);Remember(()=>w.Get()==next,()=>Set(was));
                return Done(next==""?$"“{w.Name}” is empty now.":$"I’ll answer like this now: {next}");
            }
            case ButtonRow b:Later(()=>{if(b.Leaves)panel?.Leave(true);b.Run();panel?.Refresh();});return "";
        }
        return null;
    }
    async Task<string?> Choose(ListRow row,string name){
        ListItem[] all=await row.Items();
        string was=row.Get(),kind=row.Name.ToLowerInvariant();
        if(all.Length==0)return $"I can’t find a {kind}.";
        if(ChangeByVoice.Pick(all,was,name) is not {} pick)
            return name==""?$"I see only one {kind}: {all[0].Name}.":$"I don’t see a {kind} like that. I see "+string.Join(", ",all.Take(4).Select(i=>i.Name))+(all.Length>4?" and more.":".");
        if(pick.Id==was)return "I already use "+pick.Name+".";
        panelTrouble="";row.Set(pick.Id);panel?.Refresh();
        Remember(()=>row.Get()==pick.Id,()=>row.Set(was));
        return Done("I use "+pick.Name+" now.");
    }
}
