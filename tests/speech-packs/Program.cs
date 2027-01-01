namespace DrewOrbit;

static class AppPaths { internal static string Models {get;set;}=""; }
static class ModelInstaller { internal static bool ManagedRuntimePresent()=>false; }

static class Program {
    static int passed;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("FAIL "+name);
        Console.WriteLine("PASS "+name);passed++;
    }
    static void Put(string folder,string file,bool empty=false){
        string path=Path.Combine(folder,file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path,empty?"":"fixture");
    }
    static void Pack(string name,string missing,params string[] rest){
        string managed=Path.Combine(ModelStore.ManagedVoiceRoot,name);
        string legacy=Path.Combine(ModelStore.LegacyVoiceRoot,name);
        foreach(string file in rest)Put(managed,file);
        Put(legacy,missing);
        var split=ModelStore.Pack(name);
        Check(split.Directory==null && split.Missing==name+"/"+missing,name+" rejects split pack and identifies the nearest missing asset");
        string? fileName=null;
        try{split.Require();}catch(FileNotFoundException ex){fileName=ex.FileName;}
        Check(fileName==name+"/"+missing,name+" reports only the relative filename");
        Put(managed,missing,empty:true);
        Check(ModelStore.Pack(name).Directory==null,name+" rejects an empty file");
        foreach(string file in rest)Put(legacy,file);
        Check(ModelStore.Pack(name).Require()==legacy,name+" uses the complete legacy pack");
        if(name=="piper")Check(ModelStore.PiperRuntime()==legacy,"Piper runtime uses one complete directory");
        if(name=="stream")Check(ModelStore.StreamFolder()==legacy,"recognizer receives the legacy stream directory");
        Put(managed,missing);
        Check(ModelStore.Pack(name).Require()==managed,name+" prefers the complete managed pack");
        if(name=="piper")Check(ModelStore.PiperRuntime()==managed,"Piper runtime switches to complete managed files");
    }
    static void Main(){
        var root=Directory.CreateTempSubdirectory("speech-packs-");
        const string key="APP_CONTEXT_BASE_DIRECTORY";
        object? original=AppContext.GetData(key);
        try{
            string install=Path.Combine(root.FullName,"app");
            AppContext.SetData(key,install+Path.DirectorySeparatorChar);
            AppPaths.Models=Path.Combine(root.FullName,"managed");
            Check(ModelStore.LegacyVoiceRoot==Path.Combine(install,"voice") &&
                ModelStore.ManagedVoiceRoot==Path.Combine(AppPaths.Models,"voice"),"both roots are isolated");
            Pack("stream","decoder.int8.onnx","encoder.int8.onnx","tokens.txt","joiner.onnx");
            Pack("parakeet","encoder.int8.weights","encoder.int8.onnx","decoder.int8.onnx","tokens.txt","joiner.int8.onnx");
            string[] common=["espeak-ng-data/en_dict","espeak-ng-data/phonindex","espeak-ng-data/phontab","espeak-ng-data/lang/gmw/en"];
            Pack("kokoro-multi-lang-v1_0","espeak-ng-data/phondata",["model.onnx","voices.bin","tokens.txt",..common]);
            Pack("piper","piper_phonemize.dll",["piper.exe","espeak-ng.dll","onnxruntime.dll","onnxruntime_providers_shared.dll","espeak-ng-data/phondata",..common]);
            var stream=ModelStore.StreamFolder();
            Put(stream,"joiner.onnx",empty:true);
            Check(ModelStore.FindPack("stream",ModelStore.ManagedVoiceRoot).Missing=="stream/joiner.onnx or joiner.int8.onnx","missing stream joiner identifies both variants");
            Put(stream,"joiner.int8.onnx");
            Check(ModelStore.StreamFolder()==stream && ModelStore.StreamJoiner(stream)=="joiner.int8.onnx","int8 joiner accepted in same pack");
            Put(stream,"joiner.onnx");
            Check(ModelStore.StreamJoiner(stream)=="joiner.onnx","standard joiner preferred when both exist");
            const string voice="voices/demo.onnx";
            Put(ModelStore.ManagedVoiceRoot,voice);
            Put(ModelStore.LegacyVoiceRoot,voice+".json");
            Check(ModelStore.PiperModel(voice)==null,"Piper cannot mix model and config from different roots");
            Put(ModelStore.ManagedVoiceRoot,voice+".json",empty:true);
            Put(ModelStore.LegacyVoiceRoot,voice);
            Check(ModelStore.PiperModel(voice)==Path.Combine(ModelStore.LegacyVoiceRoot,voice),"Piper falls back to the intact legacy pair");
            Put(ModelStore.ManagedVoiceRoot,voice+".json");
            Check(ModelStore.PiperModel(voice)==Path.Combine(ModelStore.ManagedVoiceRoot,voice),"Piper prefers the intact managed pair");
            Console.WriteLine($"{passed} checks passed.");
        }finally{
            AppContext.SetData(key,original);
            root.Delete(true);
        }
    }
}
