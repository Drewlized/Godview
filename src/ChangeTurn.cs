using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DrewOrbit;

/// <summary>What going back did, in words. Done is false when nothing went back, or when it still needs a click.</summary>
internal readonly record struct Told(string Say,bool Done=true);

/// <summary>Changes Godview itself from a request in words. Null means "not mine, carry on".</summary>
public partial class Popup
{
    // The newest change made in words. Back gives the reply. It asks for a click where the change itself would.
    (UndoJob Job,Func<Told> Back)? lastChange;

    async Task<string?> ChangeTurn(string q,bool byVoice)
    {
        // "Don't ..." with a pause before "turn off your memory". The usual guard answers it.
        if(byVoice && Now<negativeUntil && ReferenceEquals(live,negativeSession))return null;
        var undo=UndoRequest.Read(Actions.CommandText(q));
        var ask=ChangeByVoice.Read(q)??(GlowRequest(q) is bool glow?new SettingChange(Part.Glow,glow):null);
        if(undo is UndoAsk.That or UndoAsk.Job || ask?.Part==Part.Back){
            // Only while nothing else was changed since. Any other job has its own undo.
            if(lastChange is not {} last || !ReferenceEquals(UndoLog.LastChange(),last.Job) || UndoLog.Clock()-last.Job.At>TimeSpan.FromMinutes(30))return null;
            // "Undo that" or "change it back" about a page or an app in front, when something else was asked in between.
            if((undo==UndoAsk.That || ask?.Part==Part.Back && !q.Contains("setting",StringComparison.OrdinalIgnoreCase)) && UndoLog.Newest() is not (_,true) && last.Job.Steps.Any(s=>s.CanGoBack) && UndoLog.Clock()-last.Job.At>TimeSpan.FromMinutes(2))return null;
            saveFailed=false;
            var told=last.Back();
            string undone=Saved(told.Say);
            ShowOnBar(undone,told.Done?BarKind.Done:BarKind.Problem);
            return undone;
        }
        var pace=chosenPace;
        // "Move the mouse slower" is often heard as "mouth".
        if(PaceTurn(System.Text.RegularExpressions.Regex.Replace(q,@"(?i)\bmouth\b","mouse")) is string moved){
            if(chosenPace!=pace)Changed("how fast my pointer moves",pace,()=>chosenPace,v=>{chosenPace=v;ApplyPace();Keep();},"My pointer moves the way it did before.");
            panel?.Refresh();
            if(chosenPace!=pace)ShowOnBar(moved);
            return moved;
        }
        if(ask==null)return null;
        var before=lastChange;
        saveFailed=false;
        string? reply=await Change(ask);
        if(reply!=null){reply=Saved(reply);SettingsTouched();}
        if(reply!=null && lastChange!=before && ask.Part is not (Part.Model or Part.LargeModel))ShowOnBar(reply); // A new AI says so itself, once it has changed.
        return reply;
    }
    string Saved(string reply)=>saveFailed?reply+" I couldn’t save it, so it only lasts until I close.":reply;
    // The bar says it too, because the reply can be next to the pointer or only spoken.
    void ShowOnBar(string reply,BarKind kind=BarKind.Done){
        int end=reply.IndexOf(". ",StringComparison.Ordinal);
        string first=(end<0?reply:reply[..end]).TrimEnd('.');
        if(first.Length>48)first=kind==BarKind.Done?"Changed. “Put it back” undoes it":"I left it as it is";
        AfterThis(()=>{story.Say(kind,first,Now,5000);RefreshPill();});
    }
    void SettingsTouched()=>panel?.Refresh();

    // Remembers how to put a change back, together with the undo of every other job.
    // Somebody may have set it by hand since. That choice is newer, so it stays.
    void Changed<T>(string what,T was,Func<T> read,Action<T> set,string done){
        T mine=read();
        Restorable(what,()=>{
            if(!Equals(read(),mine))return new("That was changed again since, so I left it alone.",false);
            panelTrouble="";set(was);
            return panelTrouble!=""?new(panelTrouble,false):Equals(read(),was)?new(done):new("I couldn’t put that back.",false);
        });
    }
    // The click is for a change that itself needs one from a voice that isn't known.
    void Restorable(string what,Func<Told> back,(string Title,string Text)? click=null){
        UndoStep step=null!;
        Told Back(){
            if(click is {} c && strangerAsked)return new(Guarded(false,"",c.Title,c.Text,"Put it back",()=>GoBack().Say),false);
            return GoBack();
        }
        Told GoBack(){
            var told=back();SettingsTouched();
            // Refused by Windows, for example. Then it can be asked again.
            if(told.Done){UndoLog.LastChange()?.Remove(step);lastChange=null;}
            return told;
        }
        // Undoing a whole job reports what this says. Null means it went back.
        step=new UndoStep("own setting",what){Back=_=>Task.FromResult(Dispatcher.Invoke(Back) is {Done:false} no?Reason(no.Say):null)};
        Remember(step,Back);
    }
    // Going back would take a guard away, so only a click does it.
    void ChangedOneWay(string what,Func<string> ask)=>Remember(new UndoStep("none",what,Why:"that needs a click"),()=>new(ask(),false));
    // It stands between brackets in a longer sentence.
    static string Reason(string say)=>say.TrimEnd('.').Replace(". ","; ");
    void Remember(UndoStep step,Func<Told> back){
        UndoLog.Begin(step.Say);UndoLog.Add(step);
        if(UndoLog.LastChange() is {} job)lastChange=(job,back);
    }
    // The request that asked for it ends first. Some changes stop everything that runs.
    async void AfterThis(Action run){
        try{for(int i=0;i<100 && session!=null;i++)await Task.Delay(50);}
        catch(Exception){return;}
        if(!Dispatcher.HasShutdownStarted)run();
    }
    // A new AI stops everything that runs, so it waits until nothing runs, waits or asks.
    string? nextAi; // Chosen, and waiting for a quiet moment.
    void SwitchAi(string profile,string size){
        AiChosen();nextAi=profile;
        int mine=aiChoice;
        WhenFree(()=>{
            nextAi=null;
            if(brain.Profile==profile && brain.Model==size)return; // Put back before it even changed.
            MarkPreferenceRecoveryAuthorized();
            bool listening=Live;
            StopSession();brain.Release();ApplyProfile(profile,size);Save();ModelInfo();SettingsTouched();
            story.Say(BarKind.Done,profile switch{"Gaming"=>"I use the small AI now","Balanced"=>"I use the everyday AI now",_=>"I use the AI from before"},Now,5000);RefreshPill();
            if(listening)BeginLive();else _=Prepare();
            CheckStart(true);
        },overNote:true,still:()=>mine==aiChoice,quiet:true);
    }
    // Looks at names and sizes only, so it takes no time.
    static long ModelBytesMissing(string profile,string size)=>ModelSafety.Required(ModelSafety.Suffix(profile switch{"Gaming"=>"2B","Balanced"=>"4B","Maximum"=>"27B",_=>size})).Where(f=>!ModelSafety.Present(f)).Sum(ModelSafety.PinnedBytes);
    // The AI in use keeps answering until the other one is here. Null means that it is here.
    string? AiNotHere(string profile,string name){
        string size=profile=="Gaming"?"2B":"4B";
        long bytes=ModelBytesMissing(profile,size);
        if(bytes==0)return null;
        string text=$"The {name} AI isn’t on this PC yet. It’s a download of {bytes/1e9:F1} GB. Until it’s here, I keep the AI I have.";
        Offer("",text,"Get it",()=>FetchAi(profile,size));
        return text;
    }
    static bool Big(string model)=>model is "27B" or ModelSafety.Qwen4 or ModelSafety.Qwen4Cpu;
    // Going back to a very large one costs memory, so only a click does it.
    void ChangedAi(string profile,string size,string next){
        if(Big(size))ChangedOneWay("using a smaller AI",()=>{lastChange=null;return Guarded(false,"","Use the large AI again?","It needs a lot of memory and answers slower.","Use it",()=>{if(ModelBytesMissing(profile,size)>0)return "The large AI isn’t on this PC anymore, so I kept this one.";SwitchAi(profile,size);return "I’m going back to the large AI.";});});
        else Restorable("which AI I use",()=>{
            if(brain.Online!=null || brain.Profile!=next && brain.Profile!=profile)return new("The AI was changed again since, so I left it alone.",false);
            if(ModelBytesMissing(profile,size)>0)return new("The AI from before isn’t on this PC anymore, so I kept this one.",false);
            SwitchAi(profile,size);return new("I’m going back to the AI from before.");
        });
    }

    async Task<string?> Change(SettingChange c){
        switch(c.Part){
            case Part.List:return ChangeByVoice.What;
            case Part.Aloud:return Flip("whether I read replies aloud",()=>Speak.IsChecked==true,c.On,v=>{if(v!=(Speak.IsChecked==true))Audio(this,new());},
                "I read my replies aloud now.","I won’t read my replies aloud. You’ll see them here.");
            case Part.Loudness:{
                int now=voice.Loudness,next=ChangeByVoice.Loudness(now,c);
                if(next==now)return next==100?"My voice is already at its loudest. Say “turn the volume up” for the whole PC.":next==ChangeByVoice.Quietest?"My voice is already at its quietest. Say “stop reading things out loud” for silence.":$"My voice is already at {now}%.";
                Speaks(next);
                Changed("how loud my voice is",now,()=>voice.Loudness,Speaks,$"My voice is back at {now}%.");
                return (next<now?"My voice is quieter now":"My voice is louder now")+$": {next}%."+Silent();
            }
            case Part.Pace:{
                double now=voice.Speed,next=ChangeByVoice.Pace(now,c);
                if(next==now)return c.Level!=null?"I already talk at normal speed.":c.Step<0?"I can’t talk any slower than this.":"I can’t talk any faster than this.";
                void Set(double v){Speed.Value=v;Keep();}
                Set(next);
                Changed("how fast I talk",now,()=>voice.Speed,Set,"I talk at the speed from before.");
                return (c.Level!=null?"I talk at normal speed now.":next<now?"I talk slower now.":"I talk faster now.")+Silent();
            }
            case Part.Voice:{
                var all=Voice.Voices.Where(Voice.IsVoiceAvailable).Select(v=>new ListItem(v,v)).ToArray();
                string now=voice.Selected;
                if(ChangeByVoice.Pick(all,now,c.Name) is not {} pick)
                    return all.Length<2?"This is the only voice I have. More voices are in my settings, under Voice, Speech models.":"I don’t have a voice like that. Say “use another voice” to hear about the next one.";
                if(pick.Id==now)return "I already use "+pick.Name+".";
                ChooseVoice(pick.Id);
                Changed("which voice I use",now,()=>voice.Selected,ChooseVoice,"I use "+now+" again.");
                return "I use "+pick.Name+" now."+Silent();
            }
            case Part.Microphone:return await OtherMicrophone(c.Name);
            case Part.MicrophoneLevel:return await Task.FromResult(MicrophoneLevel(c));
            case Part.Cue:return Flip("the sound when I listen",()=>ListeningCue.Enabled,c.On,v=>panelTrouble=AudioSetup.ChooseCue(voice,v)?"":AudioTrouble,"I make a small sound when I start listening.","No more sound when I start listening.");
            case Part.KeepListening:{
                void Set(bool v){Follow.IsChecked=v;Keep();RefreshSpeechStatus();}
                if(c.On)return Guarded(Follow.IsChecked==true,"I already keep listening.","Keep listening?","The microphone stays on until you stop it.","Keep listening",()=>{
                    Set(true);Changed("whether I keep listening",false,()=>Follow.IsChecked==true,Set,"I listen only when you press the microphone.");return "I keep listening now, until you stop me.";});
                if(Follow.IsChecked!=true)return "I already listen only when you press the microphone.";
                Set(false);
                // The microphone that is open now closes too, after this answer. A job goes on.
                AfterThis(()=>{
                    if(!Live || Follow.IsChecked==true)return;
                    if(session!=null || pendingTurns.Count>0)TurnMicOff("");
                    else{StopSession();Home();Caption("Mic off · press it to talk");}
                });
                ChangedOneWay("listening only when you ask",()=>Again(Part.KeepListening));
                return "From now on I listen only when you press the microphone.";
            }
            case Part.Glow:return Flip("the glow",()=>ListenEdges.IsChecked==true,c.On,v=>{ListenEdges.IsChecked=v;Look();},"The glow is on.","The glow is off.");
            case Part.GlowMoves:return Flip("the moving glow",()=>AnimateEdges.IsChecked==true,c.On,v=>{AnimateEdges.IsChecked=v;Look();},"The glow moves now.","The glow stands still now.");
            case Part.LessMotion:return Flip("how much things move",()=>Motion.IsChecked==true,c.On,v=>{Motion.IsChecked=v;Look();},"Things move less now.","Things move normally now.");
            case Part.WindowsMotion:return Flip("following the Windows animation setting",()=>FollowWindowsMotion.IsChecked==true,c.On,v=>FollowWindowsMotion.IsChecked=v,"I follow the Windows animation setting now.","I don’t follow the Windows animation setting now.");
            case Part.Orb:return Flip("the orb",()=>!BarLook.Plain,c.On,v=>ChooseBar(!v,BarLook.Light),"The orb is back.","The orb is gone. This is the plain bar.");
            case Part.Light:{
                string only=BarLook.Plain?"":" The bar follows when you hide the orb.";
                return Flip("the colors",()=>BarLook.Light,c.On,v=>ChooseBar(BarLook.Plain,v),"My colors are light now."+only,"My colors are dark now."+only);
            }
            case Part.OnTop:return Flip("the bar on top",()=>Pin.IsChecked==true,c.On,v=>{Pin.IsChecked=Topmost=v;Keep();},"The bar stays on top.","Other windows can cover the bar now.");
            case Part.KeepTimers:return ComingSettings.KeepTimers is {} timers?Flip("keeping timers after a restart",timers.Get,c.On,timers.Set,"I keep your timers after a restart.","I won’t keep timers after a restart."):null;
            case Part.Answers:{
                string now=ReplyStyle.Text,next=c.Name switch{"short"=>"Keep answers short.","long"=>"Answer in more detail.",_=>""};
                if(now.Trim()==next)return "My answers are already set that way.";
                void Set(string v){ReplyStyle.Text=v;Keep();}
                Set(next);
                Changed("how I answer",now,()=>ReplyStyle.Text,Set,"I answer the way I did before.");
                return (c.Name switch{"short"=>"I’ll keep my answers short.","long"=>"I’ll answer in more detail.",_=>"I’ll answer the normal way."})+(now.Trim()!=""?" This replaces what you wrote under Replies.":"");
            }
            case Part.AskFirst:{
                void Set(bool act){Navigate.IsChecked=act;Keep();}
                if(!c.On)return Guarded(Navigate.IsChecked==true,"I already act without asking each time. Risky steps still ask.","Act without asking each time?","I’ll click, type and open things right away when you ask. Risky steps still ask.","Allow",()=>{
                    Set(true);Changed("acting without asking",false,()=>Navigate.IsChecked==true,Set,"I ask you first again.");return "I act right away now. Risky steps still ask.";});
                if(Navigate.IsChecked!=true)return "I already ask you first.";
                Set(false);
                ChangedOneWay("asking before I act",()=>Again(Part.AskFirst));
                return "I’ll ask you before each action.";
            }
            case Part.Memory:{
                void Set(bool on){memoryOff=!on;Keep();}
                if(c.On)return Guarded(!memoryOff,"My memory is already on.","Turn memory on?","I’ll use what you asked me to remember. I still save something only when you ask.","Turn on",()=>{
                    Set(true);Changed("my memory",false,()=>!memoryOff,Set,"My memory is off again.");return "My memory is on.";});
                if(memoryOff)return "My memory is already off.";
                Set(false);
                ChangedOneWay("turning memory off",()=>Again(Part.Memory));
                return "My memory is off. What you saved is kept, and I don’t use it.";
            }
            case Part.Model:{
                if(brain.Online!=null)return ByClick("AI model","You use an online AI now. Going back to one on this PC needs a click.","Open AI models",()=>FullMenu(3));
                string now=brain.Profile,model=brain.Model;
                if(nextAi is {} next && next!=c.Name && now==c.Name){
                    AiChosen();lastChange=null; // Taken back before it happened.
                    return c.Name=="Gaming"?"I’ll stay with the small AI.":"I’ll stay with the everyday AI.";
                }
                if(now==c.Name || nextAi==c.Name)return c.Name=="Gaming"?"I already use the small AI.":"I already use the everyday AI.";
                if(AiNotHere(c.Name,c.Name=="Gaming"?"small":"everyday") is string wait)return wait;
                SwitchAi(c.Name,model);ChangedAi(now,model,c.Name);
                return c.Name=="Gaming"?"I’m switching to the small AI. It leaves the graphics card to your games.":"I’m switching to the everyday AI.";
            }
            case Part.LargeModel:{
                void Set(bool on){AllowLarge(on);ModelInfo();}
                if(!c.On){
                    // Chosen as the only AI, it would go on answering.
                    if(brain is {Online:null,Profile:not "Balanced",Model:"27B"}){
                        if(AiNotHere("Balanced","everyday") is string wait)return wait;
                        string was=brain.Profile;
                        Set(false);SwitchAi("Balanced","4B");ChangedAi(was,"27B","Balanced");
                        return "I’m switching to the everyday AI. I won’t use the very large one.";
                    }
                    if(!brain.LargeAllowed)return "I already don’t use the very large AI.";
                    Set(false);ChangedOneWay("not using the very large AI",()=>Again(Part.LargeModel));
                    return "I won’t use the very large AI.";
                }
                return Guarded(brain.LargeAllowed,"I already use the very large AI for hard questions.","Use the very large AI?","It needs about 14 GB of disk and a lot of memory. I’ll use it only for hard questions, and only if it’s on this PC.","Use it",()=>{
                    Set(true);Changed("using the very large AI",false,()=>brain.LargeAllowed,Set,"I won’t use the very large AI.");
                    return LargeHere()?"I’ll use the very large AI for hard questions.":"It isn’t on this PC yet. Choose 27B under AI model to download it.";});
            }
            case Part.Open:return c.Name switch{
                "online"=>ByClick("Online AI","An online AI sends your words to another company, so you choose it with a click.","Open AI models",()=>FullMenu(3)),
                "key"=>ByClick("API key","Keys are never set by voice. Type it yourself.","Open the key page",()=>FullMenu(4)),
                "hands"=>ByClick("Hand tracking","This turns the camera on, so it needs a click.","Open hand tracking",()=>Camera(this,new())),
                "training"=>ByClick("Your voice","Learning your voice makes a recording on this PC, so it needs a click.","Open voice training",()=>ShowAudio(false)),
                _=>ByClick("Shortcut","Press the new keys there.","Open the shortcut",()=>ShowPanel("More"))};
        }
        return null;
    }
    const string AudioTrouble="The audio settings could not be changed. Open Speakers and calibration to see why.";
    static bool LargeHere()=>ModelSafety.Required(ModelSafety.Suffix("27B")).All(ModelSafety.Present);
    string Silent()=>Speak.IsChecked==true?"":" I don’t read aloud right now. Say “read your replies out loud” to hear it.";
    void Speaks(int percent){voice.Loudness=percent;Keep();}

    string Flip(string what,Func<bool> read,bool want,Action<bool> set,string on,string off){
        bool now=read();
        if(now==want)return "It’s already that way.";
        panelTrouble="";
        set(want);
        // The audio file may be locked. Then nothing changed.
        if(panelTrouble!="")return panelTrouble;
        Changed(what,now,read,set,now?on:off);
        return want?on:off;
    }
    // The question is a WindowsOpen like every other one, and only its button can answer it.
    string Guarded(bool already,string same,string title,string text,string button,Func<string> run){
        if(already)return same;
        AskMemory(title,text,button,()=>{saveFailed=false;string reply=Saved(run());SettingsTouched();return reply;});
        return "That needs a click. Press “"+button+"” on the card.";
    }
    string Again(Part part){lastChange=null;return Change(new(part,part!=Part.AskFirst)).Result??"";}
    string ByClick(string title,string text,string button,Action open){
        Offer(title,text,button,open);
        return text;
    }
    // The button is on the small bar. Behind the open menu nobody would find it.
    void Offer(string title,string text,string button,Action action)=>WhenFree(()=>{SetMini(true);Notice(title,text,button,action);},overNote:true);

    async Task<string> OtherMicrophone(string name){
        ListItem[] all=await AudioSetup.Microphones();
        string now=AudioSetup.SavedMicrophone;
        var real=all.Where(m=>m.Id!="" && !m.Name.EndsWith("(unplugged)",StringComparison.Ordinal)).ToArray();
        bool standard=name is "windows" or "default" or "windows default" or "normal" or "standard" or "usual";
        // The default is one of the real ones. "The other one" must not be the same microphone under its own name.
        string actual=now!=""?now:await Task.Run(WindowsMicrophone.DefaultId)??"";
        var pick=standard?all.FirstOrDefault(m=>m.Id==""):ChangeByVoice.Pick(real,actual,name);
        if(real.Length==0)return "I can’t find a microphone. Plug one in first.";
        if(pick==null)return name==""?"I see only one microphone: "+real[0].Name+".":"I don’t see a microphone like that. I see "+string.Join(", ",real.Take(4).Select(m=>m.Name))+".";
        if(pick.Id==now)return "I already use "+(pick.Id==""?"the Windows default microphone.":pick.Name+".");
        string before=all.FirstOrDefault(m=>m.Id==now)?.Name??"the one from before";
        if(!Listens(pick.Id))return AudioTrouble;
        Changed("which microphone I use",now,()=>AudioSetup.SavedMicrophone,id=>{if(!Listens(id))panelTrouble=AudioTrouble;},"I listen with the microphone from before.");
        // The new one may hear nothing, so going back also has a button.
        var mine=lastChange;
        WhenFree(()=>{SetMini(true);Notice("Microphone","I listen with "+pick.Name+" now. It was "+before+".","Put it back",()=>{if(lastChange==mine)Caption(mine!.Value.Back().Say);});},overNote:true,still:()=>mine!=null && lastChange==mine);
        return "I listen with "+pick.Name+" now.";
    }
    // Listening goes on with the new microphone. It never stops without a word.
    bool Listens(string id){
        if(!AudioSetup.ChooseMicrophone(voice,id))return false;
        MicLevel.Mine.Reset();
        if(Live)AfterThis(ListenAgain);
        return true;
    }

    string MicrophoneLevel(SettingChange c,bool clicked=false,bool inWindows=false){
        string id=AudioSetup.SavedMicrophone;
        float gain=voice.Gain;
        // Godview's own gain comes on top of the level in Windows. Take that away first, unless the sound was already broken before it.
        if(c.Step<0 && gain>1 && !inWindows){
            float less=Math.Max(1,MicLevel.LessGain(gain));
            if(!AudioSetup.ChooseGain(voice,less))return AudioTrouble;
            MicLevel.Mine.Reset();
            Changed("how loud I hear you",gain,()=>voice.Gain,v=>{if(!AudioSetup.ChooseGain(voice,v))panelTrouble=AudioTrouble;},"I hear you as loud as before.");
            return "I turned your microphone down for me. Other apps hear no change.";
        }
        // The real device, so that going back never touches another one that became the default.
        if(id=="")id=WindowsMicrophone.DefaultId()??"";
        if(id=="" || WindowsMicrophone.Exact(id) is not float exact)return "Windows doesn’t let me change the level of this microphone.";
        int now=WindowsMicrophone.Percent(exact);
        int next=c.Level??(c.Step<0?Math.Min(now,MicLevel.Down(now)):MicLevel.Up(now));
        if(next==now)return c.Step<0?"Your microphone is already very low. If it’s still too loud, turn off its boost in the Windows sound settings.":$"Your microphone is already at {now}%.";
        string Do(){
            // A half-done change goes back at once.
            if(!WindowsMicrophone.Write(id,next/100f)){WindowsMicrophone.Write(id,exact);return "Windows didn’t let me change the level of this microphone.";}
            float set=WindowsMicrophone.Exact(id)??next/100f;
            MicLevel.Mine.Reset();
            Restorable("the microphone level in Windows",()=>{
                if(WindowsMicrophone.Exact(id) is not float level)return new("I can’t reach that microphone now, so I couldn’t put its level back.",false);
                // Somebody moved it since. That choice is newer.
                if(!WindowsMicrophone.Near(level,set))return new($"The level was changed since, to {WindowsMicrophone.Percent(level)}%. I left it alone.",false);
                return WindowsMicrophone.Write(id,exact)?new($"Your microphone is back at {now}%."):new("Windows didn’t let me put the level back.",false);
            },next<now?($"Set your microphone back to {now}%?","Other apps hear the change too."):null);
            return $"I changed your microphone from {now}% to {next}% in Windows. Other apps hear the change too.";
        }
        // Other apps use this level too, so a voice that isn't known needs the click to make it louder. Quieter is harmless.
        return !clicked && strangerAsked && next>now?Guarded(false,"",$"Set your microphone to {next}%?",$"It is at {now}% in Windows. Other apps hear the change too.","Set it",Do):Do();
    }
}
