using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DrewOrbit;

/// <summary>Looks at what the PC has when Godview starts, says the first missing thing in one line, and fixes it with one button.</summary>
public partial class Popup
{
    // What was already said since Godview started. Closing the line is an answer too.
    readonly HashSet<StartNeed> startSaid=[];
    // Closed with the X. That is a no for the next starts too, until the thing was fixed and is missing again.
    readonly HashSet<StartNeed> startNo=[];
    StartNeed? startCard;
    MicLevel.Cause loud; // What the open card about the microphone was about.
    bool startLooking,startAgain,startFilesOn,speechNext,lookedAgain;
    bool micNews; // The first time the microphone is on, the bar also says what to say.
    // What the pressed card named. Nothing else is downloaded.
    bool startAi,startSmallAi;
    (string,string) startNamed;
    // Whether the person ever chose an AI, and what they said about the very large one. Null: never asked.
    bool aiChosen;
    bool? largeAi;
    DispatcherTimer? filesTimer;
    string[] startFiles=[];

    bool firstEver; // Nothing was ever saved here. Then the first line also says who is speaking, once.
    void BeginFirstStart(){
        newHere=micNews=firstEver=!File.Exists(PrefFile);
        MicLevel.Mine.TooLoud+=MicrophoneTooLoud;
        Closed+=(_,_)=>{MicLevel.Mine.TooLoud-=MicrophoneTooLoud;filesTimer?.Stop();};
        // Started with Windows: wait until the person opens it.
        if(trayStartup){
            void First(object? s,System.Windows.DependencyPropertyChangedEventArgs e){if(IsVisible){IsVisibleChanged-=First;CheckStart(false);}}
            IsVisibleChanged+=First;
        }else CheckStart(false);
    }
    void RestoreStart(Pref p){
        largeAi=p.LargeAi;brain.LargeAllowed=largeAi==true;aiChosen=p.AiChosen;startNo.Clear();
        foreach(string name in (p.StartNo??"").Split(','))if(Enum.TryParse(name,out StartNeed need) && Enum.IsDefined(need))startNo.Add(need);
    }
    int aiChoice; // Counts the choices, so the newest one wins.
    void AiChosen(){aiChosen=true;startSmallAi=false;fetchAi=null;nextAi=null;aiChoice++;}
    // Downloaded while the AI in use keeps answering. It changes only when the new one is here.
    (string Profile,string Model)? fetchAi;
    void FetchAi(string profile,string model){
        if(aiModelInstall!=null || !SetUpLocal.IsEnabled){NoteCard("Another download is running. Ask me again when it’s done.");return;}
        fetchAi=(profile,model);SetUpAi();
    }
    void AllowLarge(bool on){largeAi=brain.LargeAllowed=on;Keep();}
    void StartDeclined(){
        if(startCard is not {} need)return;
        startCard=null;
        if(need==StartNeed.Large){AllowLarge(false);return;}
        if(need==StartNeed.TooLoud)return; // Said again when it is heard again.
        startNo.Add(need);Keep();
    }
    // No job, no waiting request and no question. A new card must never cover a question that a "yes" would still answer.
    bool NothingOpen=>!openingWaits && opening==null && session==null && !modal && mode!=4 && heardOpen==null && !QuestionOpen && pendingTurns.Count==0 && pausedTask==null && possibleStop==null;
    bool CardFree=>!(mini && (cardNote || cardReview || newsOpen));
    // Quiet: nobody is talking either, no sentence is being worked out, and Godview isn't asleep.
    async void WhenFree(Action run,bool overNote=false,Func<bool>? still=null,bool quiet=false){
        for(int calm=0;;){
            bool free=NothingOpen && (overNote || CardFree) && !(quiet && (standby || Unheard()));
            calm=free?calm+1:0;
            if(calm>=(quiet?6:1))break;
            if(Dispatcher.HasShutdownStarted)return;
            await Task.Delay(250);
        }
        if(!Dispatcher.HasShutdownStarted && still?.Invoke()!=false)run();
    }
    void StartNotice(StartNeed need,string text,string button,Action action){Notice("",text,button,action);if(cardNote)startCard=need;}
    // Reads files, the microphone list and two Windows settings. It never opens the microphone and never loads a model.
    async void CheckStart(bool done){
        if(check || fieldMode)return;
        if(startLooking){startAgain|=done;return;}
        startLooking=true;
        try{
            if(!done && shortcutNotice!=null)await Task.Delay(6000);
            // Looked at again after a wait, because the person may have changed something.
            PcHas has;(string,string) named;
            do{
                while(!NothingOpen || !CardFree){if(Dispatcher.HasShutdownStarted)return;await Task.Delay(500);}
                named=(brain.Profile,brain.Model);
                has=await LookAtPc();
            }while(!NothingOpen || !CardFree);
            if(Dispatcher.HasShutdownStarted || startFilesOn || aiModelInstall!=null)return;
            bool files=has.SpeechMissing+has.AiMissing>0;
            if(startNo.RemoveWhere(n=>n is StartNeed.Files or StartNeed.Space?!files:FirstStart.Next(has,x=>x!=n)==null)>0)Save();
            var line=FirstStart.Next(has with{Again=lookedAgain},n=>startSaid.Contains(n) || startNo.Contains(n));
            lookedAgain=false;
            if(line==null){if(done && FirstStart.Next(has,_=>false)==null){story.Say(BarKind.Done,"Everything is ready",Now,6000);if(!Live)Caption("Everything is ready. Press the microphone and say “what can you do?”");}RefreshPill();return;}
            startSaid.Add(line.Need);if(firstEver){firstEver=false;Save();}
            if(line.Need==StartNeed.Files && has.AiMissing>0)toldAboutAi=true;
            if(!mini && IsVisible){Caption(line.Line);return;}
            StartNotice(line.Need,line.Line,line.Button,()=>FixStart(line.Need,has,named));
            story.Say(BarKind.Problem,line.Bar,Now,45000);RefreshPill();
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or InvalidOperationException){Flow(0,"start check · "+ex.GetType().Name);}
        finally{startLooking=false;if(startAgain){startAgain=false;CheckStart(true);}}
    }
    async Task<PcHas> LookAtPc(){
        var speech=MissingSpeechFiles();
        string profile=brain.Profile,model=brain.Model;
        bool online=brain.Online!=null,chosen=aiChosen,unasked=largeAi==null;
        string saved=AudioSetup.SavedMicrophone;
        var microphones=await AudioSetup.Microphones();
        return await Task.Run(()=>{
            var plan=new LocalModelSetup(profile,model,LocalModelSetup.Scope.Profile);
            long ai=online?0:plan.MissingBytes();
            // Only before anything was chosen or downloaded. Later the choice belongs to the person.
            bool small=ai>0 && profile=="Balanced" && !chosen && LocalModelSetup.NoModelHere && FirstStart.Small(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
            if(small)ai=new LocalModelSetup("Gaming","2B",LocalModelSetup.Scope.Profile).MissingBytes();
            long? free=null;
            try{free=new DriveInfo(Path.GetPathRoot(ModelStore.Root)!).AvailableFreeSpace;}catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){}
            int real=microphones.Count(m=>m.Id!="" && !m.Name.EndsWith("(unplugged)",StringComparison.Ordinal));
            return new PcHas(speech.Sum(ModelInstaller.ComponentBytes),ai,small || profile=="Gaming",free,MicrophoneBlocked(),real,saved!="" && microphones.Any(m=>m.Id==saved && m.Name.EndsWith("(unplugged)",StringComparison.Ordinal)),
                MicLevel.Mine.Now!=MicLevel.Cause.None,EngineRest.FreeMemoryMiB(),!online && ai==0,
                unasked && !online && profile=="Balanced" && LargeHere(),firstEver);
        });
    }
    // The same rules as MissingSpeech, but it names the files. Small ones first.
    string[] MissingSpeechFiles(){
        string chosen=voice.WhisperModel;
        List<string> need=["vad"];
        if(Follow.IsChecked==true)need.Add("zipformer-en");
        if(chosen!="default")need.Add(chosen);
        else if(voice.Language=="en")need.AddRange(["tiny.en","parakeet"]);
        else need.Add("large-v3-turbo");
        return need.Where(id=>!ModelInstaller.ComponentPresent(id)).ToArray();
    }
    // Windows' own words here are "UnspecifiedError calling waveInOpen".
    static string MicrophoneWords(Exception ex)=>ex is not NAudio.MmException?ex.Message:MicrophoneBlocked()?"Windows is blocking the microphone. You can allow it in Windows, under Privacy.":"Windows didn’t give me the microphone. Another app may be using it, or it was unplugged.";
    // Settings, Privacy, Microphone: for everything, and for apps like this one.
    static bool MicrophoneBlocked(){
        const string at=@"\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
        return new[]{@"HKEY_LOCAL_MACHINE"+at,"HKEY_CURRENT_USER"+at,"HKEY_CURRENT_USER"+at+@"\NonPackaged"}.Any(key=>string.Equals(Registry.GetValue(key,"Value",null) as string,"Deny",StringComparison.OrdinalIgnoreCase));
    }
    void FixStart(StartNeed need,PcHas? has=null,(string,string) named=default){
        switch(need){
            case StartNeed.Files:GetFiles(has is {AiMissing:>0},has is {AiMissing:>0,SmallAi:true},named);return;
            case StartNeed.Space:OpenStartPage("ms-settings:storagesense",need);return;
            case StartNeed.Blocked:OpenStartPage("ms-settings:privacy-microphone",need);return;
            case StartNeed.NoMicrophone:lookedAgain=true;startSaid.Remove(need);CheckStart(true);return;
            case StartNeed.Unplugged:UseDefaultMicrophone();return;
            case StartNeed.Large:AllowLarge(false);ShowPanel("More");return; // Told once. Nobody is talked into it: it fills most of a 16 GB graphics card.
            case StartNeed.TooLoud:{
                var before=lastSetting?.Back;
                string reply=MicrophoneLevel(new(Part.MicrophoneLevel,Step:-1),clicked:true,inWindows:(loud!=MicLevel.Cause.None?loud:MicLevel.Mine.Now)==MicLevel.Cause.Microphone);
                loud=MicLevel.Cause.None;
                story.Clear();
                if(lastSetting?.Back!=before){NoteCard(reply+" Say “put it back” if that’s wrong.");story.Say(BarKind.Done,"Your microphone is turned down",Now,5000);RefreshPill();}
                else Notice("",reply,"Open the setting",()=>OpenStartPage("ms-settings:sound-defaultinputproperties",need));
                return;
            }
            case StartNeed.Memory:
                try{using(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskmgr.exe")){UseShellExecute=true})){}}
                catch(Exception e) when(e is System.ComponentModel.Win32Exception or IOException){Caption("Task Manager didn’t open.");}
                return;
        }
    }
    // A headset can connect late. Then the choice of the person stays.
    async void UseDefaultMicrophone(){
        string saved=AudioSetup.SavedMicrophone;
        bool back=(await AudioSetup.Microphones()).Any(m=>m.Id==saved && saved!="" && !m.Name.EndsWith("(unplugged)",StringComparison.Ordinal));
        Caption(back?"Your microphone is back, so I use that one.":Listens("")?"I listen with the Windows default microphone now.":AudioTrouble);
        CheckStart(true);
    }
    void OpenStartPage(string uri,StartNeed need){
        try{windows.OpenPage(uri);}
        catch(Exception e) when(e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException){Caption("Windows didn’t open that page.");}
        // Coming back to the bar looks again.
        startSaid.Remove(need);
        void Back(object? s,EventArgs e){
            Activated-=Back;
            // The level may be different now. Only new sound can say that it is still too loud.
            if(need==StartNeed.TooLoud)MicLevel.Mine.Reset();
            CheckStart(true);
        }
        Activated+=Back;
    }
    void MicrophoneTooLoud(MicLevel.Cause cause)=>Dispatcher.BeginInvoke(async()=>{
        if(check || fieldMode)return;
        if(!Live){MicLevel.Mine.Reset();return;}
        if(!startSaid.Add(StartNeed.TooLoud))return;
        // The person is talking right now, and their request would close the line again. Wait for a quiet moment.
        // An answer can stay open for long, and a new card must not cover it. Then the bar alone says it, once.
        for(int quiet=0,covered=0;quiet<6;){
            await Task.Delay(250);
            if(Dispatcher.HasShutdownStarted)return;
            if(!Live){startSaid.Remove(StartNeed.TooLoud);MicLevel.Mine.Reset();return;}
            covered=covered<0?-1:NothingOpen && !CardFree && heard=="" && mode is 0 or 1?covered+1:0;
            if(covered==12 && MicLevel.Mine.Now!=MicLevel.Cause.None){covered=-1;story.Say(BarKind.Problem,"Your microphone is too loud",Now,45000);RefreshPill();}
            quiet=NothingOpen && CardFree && heard=="" && mode is 0 or 1?quiet+1:0;
        }
        // Turned down in the meantime.
        if(MicLevel.Mine.Now==MicLevel.Cause.None){startSaid.Remove(StartNeed.TooLoud);return;}
        if(FirstStart.Next(new(0,0,false,null,false,1,false,true,null,false),_=>false) is not {} line)return;
        loud=cause;
        StartNotice(line.Need,line.Line,line.Button,()=>{startSaid.Remove(StartNeed.TooLoud);FixStart(line.Need);});
        story.Say(BarKind.Problem,line.Bar,Now,45000);RefreshPill();
    });

    // Speech first, because it is small and voice then works while the AI is still coming.
    // The AI comes only when the pressed card named it. The very large one is never part of this.
    // Named: the AI that the card was about. Another one that was chosen since gets its own card, with its own size.
    void GetFiles(bool ai,bool small,(string,string) named=default){
        if(startFilesOn){setupHidden=false;RefreshPill();NoteCard("My speech files are already on their way. You can type to me now.");return;}
        startFiles=MissingSpeechFiles();
        if(aiModelInstall!=null){
            if(startFiles.Length==0)return;
            NoteCard("My AI is still downloading. My speech files come right after it.");
            if(!speechNext){speechNext=true;AfterAi();}
            return;
        }
        startAi=ai;startSmallAi=small && !aiChosen;startNamed=named;
        if(startFiles.Length==0){if(ai)GetAi();else CheckStart(true);return;}
        startFilesOn=true;setupHidden=false;story.Clear();
        foreach(string id in startFiles)ModelDownloads.Queue(id);
        if(filesTimer==null){filesTimer=new(){Interval=TimeSpan.FromMilliseconds(500)};filesTimer.Tick+=(_,_)=>WatchFiles();}
        filesTimer.Start();WatchFiles();
    }
    async void AfterAi(){
        while(aiModelInstall!=null && !Dispatcher.HasShutdownStarted)await Task.Delay(500);
        speechNext=false;
        if(!Dispatcher.HasShutdownStarted)GetFiles(false,false);
    }
    void WatchFiles(){
        var states=startFiles.Select(id=>(Id:id,State:ModelDownloads.Read(id))).ToArray();
        long total=states.Sum(s=>ModelInstaller.ComponentBytes(s.Id)),done=states.Sum(s=>s.State.Stage=="Installed"?ModelInstaller.ComponentBytes(s.Id):s.State.Bytes);
        // Without internet every file would wait its own five minutes. The first one that fails ends it.
        if(states.Any(s=>s.State.Stage=="Failed"))foreach(var s in states)if(s.State.Active)ModelDownloads.Cancel(s.Id);
        if(states.Any(s=>s.State.Active)){
            var now=states.FirstOrDefault(s=>s.State.Active && s.State.Stage!="Queued").State;
            string title="Setting up my voice: "+SetupTally.Percent(done,total)+"%";
            // Unpacking has no speed and can take half a minute.
            string line=now?.Stage=="Extracting"?$"{done/1e9:F1} of {total/1e9:F1} GB, unpacking. This takes a moment":now?.Stage is "Verifying" or "Installing" or "Finishing"?SetupTally.Describe(done,total,0,true):SetupTally.Describe(done,total,now?.Speed??0,false);
            if(title!=setupTitle || line!=setupLine){setupTitle=title;setupLine=line;RefreshPill();}
            return;
        }
        filesTimer!.Stop();startFilesOn=false;setupTitle=setupLine=null;
        RefreshSpeechStatus();
        var failed=states.OrderBy(s=>s.State.Stage!="Failed").FirstOrDefault(s=>s.State.Stage!="Installed");
        if(failed.Id!=null){
            // Stopped by the person in the audio window: no question about it.
            if(failed.State.Stage!="Cancelled"){
                bool ai=startAi,small=startSmallAi;var named=startNamed;
                WhenFree(()=>{
                    Notice("","The download of my speech files stopped. "+(failed.State.Error??"")+" What is already here is kept.","Continue",()=>GetFiles(ai,small,named));
                    story.Say(BarKind.Problem,"The voice setup stopped",Now,45000);RefreshPill();
                },still:()=>!startFilesOn);
            }
            RefreshPill();return;
        }
        VoiceReady();
    }
    async void VoiceReady(){
        // Files alone don't hear anything. Without a microphone the next line says so.
        bool hears=!MicrophoneBlocked() && (await AudioSetup.Microphones()).Any(m=>m.Id!="" && !m.Name.EndsWith("(unplugged)",StringComparison.Ordinal));
        if(Dispatcher.HasShutdownStarted)return;
        if(hears){story.Say(BarKind.Done,"I can hear you now",Now,6000);Caption("Press the microphone and say “what can you do?”");}
        startSaid.Remove(StartNeed.Files);
        if(startAi)GetAi();else CheckStart(true);
    }
    async void GetAi(){
        if(brain.Online!=null || aiModelInstall!=null)return;
        if((brain.Profile,brain.Model)!=startNamed){startSaid.Remove(StartNeed.Files);CheckStart(true);return;}
        if(startSmallAi && !aiChosen && brain.Profile=="Balanced"){
            startSmallAi=false;
            brain.Release();ApplyProfile("Gaming",brain.Model);Keep();ModelInfo();
        }
        string profile=brain.Profile,model=brain.Model;
        if(await Task.Run(()=>new LocalModelSetup(profile,model,LocalModelSetup.Scope.Profile).MissingBytes())==0){CheckStart(true);return;}
        if(!SetUpLocal.IsEnabled)return;
        SetUpAi();
    }
}
