using System;
using System.IO;
using System.Linq;

namespace DrewOrbit;

internal static class ModelStore
{
    internal static string Root=>AppPaths.Models;
    internal static string ManagedVoiceRoot=>Path.Combine(Root,"voice");
    internal static string ManagedEngineRoot=>Path.Combine(Root,"engine");
    internal static string ManagedRuntimeRoot=>Path.Combine(ManagedEngineRoot,"runtime-b13805");
    internal static string LegacyVoiceRoot=>Path.Combine(AppContext.BaseDirectory,"voice");
    internal static string LegacyEngineRoot=>Path.Combine(AppContext.BaseDirectory,"engine");

    internal sealed record VoicePack(string? Directory,string? Missing){
        internal string Require()=>Directory??throw new FileNotFoundException("Incomplete speech model.",Missing);
    }
    internal static bool HasData(string path){
        try{return new FileInfo(path) is {Exists:true,Length:>0};}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static string StreamJoiner(string folder)=>
        HasData(Path.Combine(folder,"joiner.onnx"))?"joiner.onnx":"joiner.int8.onnx";
    internal static string[] PackFiles(string name,string folder)=>name switch{
        "stream"=>["encoder.int8.onnx","decoder.int8.onnx",StreamJoiner(folder),"tokens.txt"],
        "parakeet"=>["encoder.int8.onnx","encoder.int8.weights","decoder.int8.onnx","joiner.int8.onnx","tokens.txt"],
        "kokoro-multi-lang-v1_0"=>["model.onnx","voices.bin","tokens.txt",..Phonemes],
        "piper"=>["piper.exe","piper_phonemize.dll","espeak-ng.dll","onnxruntime.dll","onnxruntime_providers_shared.dll",..Phonemes],
        _=>throw new ArgumentOutOfRangeException(nameof(name))
    };
    static readonly string[] Phonemes=["espeak-ng-data/en_dict","espeak-ng-data/phondata","espeak-ng-data/phonindex","espeak-ng-data/phontab","espeak-ng-data/lang/gmw/en"];
    // Decide once per native session. A file missing here cannot be filled
    // with a file from a different model generation in the other directory.
    internal static VoicePack Pack(string name)=>FindPack(name,ManagedVoiceRoot,LegacyVoiceRoot);
    internal static VoicePack FindPack(string name,params string[] roots){
        string? missing=null;
        int best=int.MaxValue;
        foreach(string root in roots){
            string folder=Path.Combine(root,name);
            var absent=PackFiles(name,folder).Where(file=>!HasData(Path.Combine(folder,file))).ToArray();
            if(absent.Length==0)return new(folder,null);
            if(absent.Length>=best)continue;
            best=absent.Length;
            string first=absent[0];
            if(name=="stream" && first.StartsWith("joiner.",StringComparison.Ordinal))first="joiner.onnx or joiner.int8.onnx";
            missing=name+"/"+first;
        }
        return new(null,missing);
    }
    internal static string StreamFolder()=>Pack("stream").Require();
    internal static string? PiperRuntime()=>Pack("piper").Directory;
    internal static string? PiperModel(string relative){
        foreach(string root in new[]{ManagedVoiceRoot,LegacyVoiceRoot}){
            string path=Path.Combine(root,relative);
            if(HasData(path) && HasData(path+".json"))return path;
        }
        return null;
    }

    // Only for standalone models such as Whisper and Silero.
    internal static string VoiceAsset(string relative)
    {
        string managed=Path.Combine(ManagedVoiceRoot,relative);
        return File.Exists(managed)||Directory.Exists(managed)?managed:Path.Combine(LegacyVoiceRoot,relative);
    }
    internal static bool VoiceExists(string relative)=>File.Exists(VoiceAsset(relative));
    internal static string EngineFile(string relative)
    {
        string managed=Path.Combine(ManagedEngineRoot,relative);
        return File.Exists(managed)?managed:Path.Combine(LegacyEngineRoot,relative);
    }
    internal static bool EngineExists(string relative)=>File.Exists(EngineFile(relative));
    internal static string EngineRuntimeDirectory=>
        ModelInstaller.ManagedRuntimePresent()?ManagedRuntimeRoot:
        File.Exists(Path.Combine(LegacyEngineRoot,"llama-server.exe"))?LegacyEngineRoot:ManagedEngineRoot;
    internal static bool LegacyRuntimePresent=>File.Exists(Path.Combine(LegacyEngineRoot,"llama-server.exe"));
}
