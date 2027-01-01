using System;
using System.IO;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    void OfferMissingSpeech(){
        if(Follow.IsChecked==true && ModelStore.Pack("stream").Missing is {} streamFile){
            OfferSpeechRepair(streamFile);return;
        }
        if(voice.Language=="en" && voice.WhisperModel=="default" && ModelStore.Pack("parakeet").Missing is {} readerFile){
            OfferSpeechRepair(readerFile);return;
        }
        AskForVoiceSetup();
    }

    async Task<bool> RepairSpeechFiles(string? missing)
    {
        bool reader=missing?.StartsWith("parakeet/",StringComparison.Ordinal)==true;
        string name=reader?"parakeet":"stream";
        await streamLock.WaitAsync();
        try{
            if(Live)return false;
            if(!reader){
                var old=recognizer;
                recognizer=null;
                if(old!=null){
                    try{(await old).Dispose();}catch(Exception)when(old.IsFaulted || old.IsCanceled){}
                }
            }
            bool restored=await Task.Run(()=>ModelInstaller.RestoreLocalSpeech(name,folder=>{
                if(reader)return true;
                try{
                    using var probe=new Streaming(folder);
                    return true;
                }catch(Exception ex)when(ex is SpeechModelException or IOException or InvalidDataException or System.Runtime.InteropServices.SEHException){
                    return false;
                }
            }));
            // Only an explicit Repair action with no working local replacement
            // can reach the normal pinned installer. Never download on startup.
            if(!restored)await ModelInstaller.InstallComponentAsync(reader?"parakeet":"zipformer-en",null,default);
            if(reader){
                await Task.Run(()=>Voice.FinalSpeech(new float[16000],default));
            }else{
                await StartRecognizer();
            }
            return true;
        }finally{streamLock.Release();}
    }
}
