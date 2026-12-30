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
    bool startLooking,startAgain,startFilesOn,startSmallAi;
    DispatcherTimer? filesTimer;
    string[] startFiles=[];

    void BeginFirstStart(){
        MicLevel.Mine.TooLoud+=MicrophoneTooLoud;
        Closed+=(_,_)=>{MicLevel.Mine.TooLoud-=MicrophoneTooLoud;filesTimer?.Stop();};
        // Started with Windows: wait until the person opens it.
        if(trayStartup){
            void First(object? s,System.Windows.DependencyPropertyChangedEventArgs e){if(IsVisible){IsVisibleChanged-=First;CheckStart(false);}}
            IsVisibleChanged+=First;
        }else CheckStart(false);
    }
    // Reads files, the microphone list and two Windows settings. It never opens the microphone and never loads a model.
    async void CheckStart(bool done){
        if(check || fieldMode)return;
        if(startLooking){startAgain|=done;return;}
        startLooking=true;
        try{
            if(!done && shortcutNotice!=null)await Task.Delay(6000);
            var has=await LookAtPc();
            for(int i=0;i<240 && (session!=null || modal || mode==4);i++)await Task.Delay(500);
            if(Dispatcher.HasShutdownStarted || startFilesOn || aiModelInstall!=null)return;
            var line=FirstStart.Next(has,startSaid.Contains);
            if(line==null){if(done && FirstStart.Next(has,_=>false)==null)story.Say(BarKind.Done,"Everything is ready",Now,4000);RefreshPill();return;}
            startSaid.Add(line.Need);
            if(line.Need==StartNeed.Files)toldAboutAi=true;
            startSmallAi=has.SmallAi;
            if(!mini && IsVisible){Caption(line.Line);return;}
            Notice("",line.Line,line.Button,()=>FixStart(line.Need));
            story.Say(BarKind.Problem,line.Bar,Now,45000);RefreshPill();
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or InvalidOperationException){Flow(0,"start check · "+ex.GetType().Name);}
        finally{startLooking=false;if(startAgain){startAgain=false;CheckStart(true);}}
    }
    async Task<PcHas> LookAtPc(){
        var speech=MissingSpeechFiles();
        string profile=brain.Profile,model=brain.Model;
        bool online=brain.Online!=null;
        string saved=AudioSetup.SavedMicrophone;
        var microphones=await AudioSetup.Microphones();
        return await Task.Run(()=>{
            var plan=new LocalModelSetup(profile,model,LocalModelSetup.Scope.Profile);
            long ai=online?0:plan.MissingBytes();
            // Only before anything was chosen or downloaded. Later the choice belongs to the person.
            bool small=ai>0 && profile=="Balanced" && plan.NothingHere && FirstStart.Small(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
            if(small)ai=new LocalModelSetup("Gaming","2B",LocalModelSetup.Scope.Profile).MissingBytes();
            long? free=null;
            try{free=new DriveInfo(Path.GetPathRoot(ModelStore.Root)!).AvailableFreeSpace;}catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){}
            int real=microphones.Count(m=>m.Id!="" && !m.Name.EndsWith("(unplugged)",StringComparison.Ordinal));
            return new PcHas(speech.Sum(ModelInstaller.ComponentBytes),ai,small || profile=="Gaming",free,MicrophoneBlocked(),real,saved!="" && microphones.Any(m=>m.Id==saved && m.Name.EndsWith("(unplugged)",StringComparison.Ordinal)),
                MicLevel.Mine.Now!=MicLevel.Cause.None,EngineRest.FreeMemoryMiB(),!online && ai==0);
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
    // Settings, Privacy, Microphone: for everything, and for apps like this one.
    static bool MicrophoneBlocked(){
        const string at=@"\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
        return new[]{@"HKEY_LOCAL_MACHINE"+at,"HKEY_CURRENT_USER"+at,"HKEY_CURRENT_USER"+at+@"\NonPackaged"}.Any(key=>string.Equals(Registry.GetValue(key,"Value",null) as string,"Deny",StringComparison.OrdinalIgnoreCase));
    }
    void FixStart(StartNeed need){
        switch(need){
            case StartNeed.Files:GetFiles();return;
            case StartNeed.Space:OpenStartPage("ms-settings:storagesense",need);return;
            case StartNeed.Blocked:OpenStartPage("ms-settings:privacy-microphone",need);return;
            case StartNeed.NoMicrophone:startSaid.Remove(need);CheckStart(true);return;
            case StartNeed.Unplugged:Caption(Listens("")?"I listen with the Windows default microphone now.":AudioTrouble);CheckStart(true);return;
            case StartNeed.TooLoud:{
                var before=lastChange;
                string reply=MicrophoneLevel(new(Part.MicrophoneLevel,Step:-1),clicked:true);
                story.Clear();
                if(lastChange!=before){NoteCard(reply+" Say “put it back” if that’s wrong.");ShowOnBar(reply);}
                else Notice("",reply,"Open the setting",()=>OpenStartPage("ms-settings:sound-defaultinputproperties",need));
                return;
            }
            case StartNeed.Memory:
                try{using(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskmgr.exe")){UseShellExecute=true})){}}
                catch(Exception e) when(e is System.ComponentModel.Win32Exception or IOException){Caption("Task Manager didn’t open.");}
                return;
        }
    }
    void OpenStartPage(string uri,StartNeed need){
        try{windows.OpenPage(uri);}
        catch(Exception e) when(e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException){Caption("Windows didn’t open that page.");}
        // Coming back to the bar looks again.
        startSaid.Remove(need);
        void Back(object? s,EventArgs e){Activated-=Back;CheckStart(true);}
        Activated+=Back;
    }
    void MicrophoneTooLoud(MicLevel.Cause cause)=>Dispatcher.BeginInvoke(async()=>{
        if(!Live || check || fieldMode || !startSaid.Add(StartNeed.TooLoud))return;
        // The person is talking right now, and their request would close the line again. Wait for a quiet moment.
        try{for(int i=0,quiet=0;i<160 && quiet<6;i++){quiet=session==null && heard=="" && mode is 0 or 1?quiet+1:0;await Task.Delay(250);}}
        catch(Exception){return;}
        if(Dispatcher.HasShutdownStarted)return;
        if(!Live || mode==4){startSaid.Remove(StartNeed.TooLoud);MicLevel.Mine.Reset();return;}
        if(FirstStart.Next(new(0,0,false,null,false,1,false,true,null,false),_=>false) is not {} line)return;
        Notice("",line.Line,line.Button,()=>{startSaid.Remove(StartNeed.TooLoud);FixStart(line.Need);});
        story.Say(BarKind.Problem,line.Bar,Now,45000);RefreshPill();
    });

    // Speech first, because it is small and voice then works while the AI is still coming.
    // The AI is the everyday model. The very large one is never part of this.
    void GetFiles(){
        if(startFilesOn || aiModelInstall!=null)return;
        startFiles=MissingSpeechFiles();
        if(startFiles.Length==0){GetAi();return;}
        startFilesOn=true;setupHidden=false;story.Clear();
        foreach(string id in startFiles)ModelDownloads.Queue(id);
        if(filesTimer==null){filesTimer=new(){Interval=TimeSpan.FromMilliseconds(500)};filesTimer.Tick+=(_,_)=>WatchFiles();}
        filesTimer.Start();WatchFiles();
    }
    void WatchFiles(){
        var states=startFiles.Select(id=>(Id:id,State:ModelDownloads.Read(id))).ToArray();
        long total=states.Sum(s=>ModelInstaller.ComponentBytes(s.Id)),done=states.Sum(s=>s.State.Stage=="Installed"?ModelInstaller.ComponentBytes(s.Id):s.State.Bytes);
        // Without internet every file would wait its own five minutes. The first one that fails ends it.
        if(states.Any(s=>s.State.Stage=="Failed"))foreach(var s in states)if(s.State.Active)ModelDownloads.Cancel(s.Id);
        if(states.Any(s=>s.State.Active)){
            var now=states.FirstOrDefault(s=>s.State.Active && s.State.Stage!="Queued").State;
            string title="Setting up my voice: "+SetupTally.Percent(done,total)+"%";
            // Unpacking has no speed and can take a minute.
            string line=now?.Stage=="Extracting"?$"{done/1e9:F1} of {total/1e9:F1} GB, unpacking. This takes a minute":now?.Stage is "Verifying" or "Installing" or "Finishing"?SetupTally.Describe(done,total,0,true):SetupTally.Describe(done,total,now?.Speed??0,false);
            if(title!=setupTitle || line!=setupLine){setupTitle=title;setupLine=line;RefreshPill();}
            return;
        }
        filesTimer!.Stop();startFilesOn=false;setupTitle=setupLine=null;
        RefreshSpeechStatus();
        var failed=states.OrderBy(s=>s.State.Stage!="Failed").FirstOrDefault(s=>s.State.Stage!="Installed");
        if(failed.Id!=null){
            // Stopped by the person in the audio window: no question about it.
            if(failed.State.Stage!="Cancelled"){
                Notice("","The download of my speech files stopped. "+(failed.State.Error??"")+" What is already here is kept.","Continue",GetFiles);
                story.Say(BarKind.Problem,"The voice setup stopped",Now,45000);
            }
            RefreshPill();return;
        }
        story.Say(BarKind.Done,"I can hear you now",Now,6000);
        Caption("Press the microphone and talk to me.");
        GetAi();
    }
    async void GetAi(){
        if(brain.Online!=null || aiModelInstall!=null)return;
        if(startSmallAi && brain.Profile=="Balanced"){
            startSmallAi=false;
            brain.Release();ApplyProfile("Gaming",brain.Model);Keep();ModelInfo();
        }
        string profile=brain.Profile,model=brain.Model;
        if(await Task.Run(()=>new LocalModelSetup(profile,model,LocalModelSetup.Scope.Profile).MissingBytes())==0){CheckStart(true);return;}
        if(!SetUpLocal.IsEnabled)return;
        SetUpAi();
    }
}
