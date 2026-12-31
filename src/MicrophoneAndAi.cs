using System;
using System.Linq;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>The microphone level in Windows and the AI in use, changed from words or from a card. "Put it back" works for both.</summary>
public partial class Popup
{
    static bool LargeHere()=>ModelSafety.Required(ModelSafety.Suffix("27B")).All(ModelSafety.Present);
    // Listening goes on with the new microphone. It never stops without a word.
    bool Listens(string id){
        if(!AudioSetup.ChooseMicrophone(voice,id))return false;
        MicLevel.Mine.Reset();
        Later(ListenAgain);
        return true;
    }

    string MicrophoneLevel(SettingChange c,bool clicked=false,bool inWindows=false){
        string id=AudioSetup.SavedMicrophone;
        float gain=voice.Gain;
        // Godview's own gain comes on top of the level in Windows. Take that away first, unless the sound was already broken before it.
        if(c.Step<0 && gain>1 && !inWindows){
            float less=Math.Max(1,MicLevel.LessGain(gain));
            bool Hear(float v){if(!AudioSetup.ChooseGain(voice,v))return false;MicLevel.Mine.Reset();return true;}
            if(!Hear(less))return AudioTrouble;
            float mine=voice.Gain;
            Remember(()=>Task.FromResult(voice.Gain!=mine?"That was changed again since, so I left it alone.":Hear(gain)?"I hear you as loud as before.":AudioTrouble));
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
            string Back(){
                if(WindowsMicrophone.Exact(id) is not float level)return "I can’t reach that microphone now, so I couldn’t put its level back.";
                // Somebody moved it since. That choice is newer.
                if(!WindowsMicrophone.Near(level,set))return $"The level was changed since, to {WindowsMicrophone.Percent(level)}%. I left it alone.";
                MicLevel.Mine.Reset();
                if(WindowsMicrophone.Write(id,exact))return $"Your microphone is back at {now}%.";
                Remember(()=>Task.FromResult(Back())); // Then it can be asked again.
                return "Windows didn’t let me put the level back.";
            }
            Remember(()=>Task.FromResult(Back()));
            return $"I changed your microphone from {now}% to {next}% in Windows. Other apps hear the change too.";
        }
        if(clicked || next<now && next>=Math.Min(now,MicLevel.Lowest))return Do();
        // Other apps use this level too, and anybody in the room could ask. Louder needs the click, quieter is harmless
        // until Godview can’t hear “put it back” anymore.
        string ask=$"Set your microphone to {next}%? It is at {now}% in Windows, and other apps hear the change too."+(next<now?" I may not hear you then.":"");
        AskOwn(new(ask,"Set it",true,Do));
        return ask;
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
            StopSession();brain.Release();ApplyProfile(profile,size);Save();ModelInfo();panel?.Refresh();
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
        // The button is on the small bar. Behind the open menu nobody would find it.
        WhenFree(()=>{panel?.Leave(true);SetMini(true);Notice("",text,"Get it",()=>FetchAi(profile,size));},overNote:true);
        return text;
    }
    void ChangedAi(string profile,string size,string next)=>Remember(()=>{
        if(brain.Online!=null || brain.Profile!=next && brain.Profile!=profile)return Task.FromResult("The AI was changed again since, so I left it alone.");
        if(ModelBytesMissing(profile,size)>0)return Task.FromResult("The AI from before isn’t on this PC anymore, so I kept this one.");
        void Go()=>SwitchAi(profile,size);
        // Going back to a very large one costs memory, so only a click does it.
        if(size is "27B" or ModelSafety.Qwen4 or ModelSafety.Qwen4Cpu && profile is not ("Gaming" or "Balanced")){
            const string ask="Use the large AI again? It needs a lot of memory and answers slower.";
            AskOwn(new(ask,"Use it",true,()=>{Go();return "I’m going back to the AI from before.";}));
            return Task.FromResult(ask);
        }
        Go();return Task.FromResult("I’m going back to the AI from before.");
    });
    string ChooseAi(string name){
        if(brain.Online!=null)return Page("You use an online AI now. You go back to one on this PC there, with a click.",()=>FullMenu(3));
        string now=brain.Profile,model=brain.Model;
        if(nextAi is {} next && next!=name && now==name){
            AiChosen();lastSetting=null; // Taken back before it happened.
            return name=="Gaming"?"I’ll stay with the small AI.":"I’ll stay with the everyday AI.";
        }
        if(now==name || nextAi==name)return name=="Gaming"?"I already use the small AI.":"I already use the everyday AI.";
        if(AiNotHere(name,name=="Gaming"?"small":"everyday") is string wait)return wait;
        SwitchAi(name,model);ChangedAi(now,model,name);
        return name=="Gaming"?"I’m switching to the small AI. It leaves the graphics card to your games.":"I’m switching to the everyday AI.";
    }
    // Chosen as the only AI, the very large one would go on answering. Null means that the switch in the settings is enough.
    string? NoLargeAi(){
        if(brain is not {Online:null,Profile:not "Balanced",Model:"27B"} || brain.Profile=="Gaming")return null;
        if(AiNotHere("Balanced","everyday") is string wait)return wait;
        string was=brain.Profile;
        AllowLarge(false);SwitchAi("Balanced","4B");ChangedAi(was,"27B","Balanced");
        return "I’m switching to the everyday AI. I won’t use the very large one.";
    }
}
