using DrewOrbit;

static void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    Console.WriteLine("PASS "+name);
}
var root=Directory.CreateTempSubdirectory("godview-storage-");
try{
    string file=Path.Combine(root.FullName,"settings.json");
    Check(!LocalFiles.Readable(file),"missing model");
    File.WriteAllText(file,"");
    Check(!LocalFiles.Readable(file),"empty model");
    File.WriteAllText(file,"abc");
    Check(!LocalFiles.Readable(file,4) && LocalFiles.Readable(file,3),"short and complete models");
    using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        Check(!LocalFiles.Readable(file,3),"locked model");
    Check(LocalFiles.Appearance<Display>([])==new Display(),"empty settings");
    Check(LocalFiles.Appearance<Display>("""{"Colors":3,"Web":true,"Skin":"""u8)==new Display(3),"torn settings, no permission recovery");
    Check(LocalFiles.Appearance<Display>("""{"Colors":2,"Old":true}"""u8)==new Display(2),"legacy settings");
    Check(LocalFiles.Appearance<Display>([123,34,255,34,58,49,125])==new Display(),"invalid UTF-8 property");
    using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
        try{
            LocalFiles.Write(file,s=>s.WriteByte(1));
            throw new Exception("locked settings overwritten");
        }catch(IOException){}
    }
    Check(File.ReadAllText(file)=="abc","locked settings preserved");
    try{
        LocalFiles.Write(file,s=>{s.WriteByte(1);throw new IOException("disk full",unchecked((int)0x80070070));});
        throw new Exception("disk full ignored");
    }catch(IOException e)when(e.HResult==unchecked((int)0x80070070)){}
    Check(File.ReadAllText(file)=="abc" && !root.GetFiles("*.tmp").Any(),"simulated disk full leaves original intact");
    LocalFiles.Write(file,s=>s.Write("123"u8));
    LocalFiles.Write(file,s=>s.Write("456"u8));
    Check(File.ReadAllText(file)=="456" && File.ReadAllText(file+".previous")=="123","rolling backup");
    string path=Path.Combine(root.FullName,"history");
    var history=new TaskHistory(path,b=>b,b=>b);
    int notices=0;
    void Prune(){
        try{history.Prune();}
        catch(Exception e)when(e is IOException or InvalidDataException or System.Text.Json.JsonException){notices++;}
    }
    history.Prune();
    Check(!history.Enabled && notices==0,"missing history stays disabled");
    foreach(string bad in new[]{"","{","{\"Version\":0,\"Items\":[]}"}){
        File.WriteAllText(path,bad);
        int prior=notices;
        Prune();
        Check(notices==prior+1 && File.ReadAllText(path)==bad,"unreadable history preserved");
    }
    using(File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))Prune();
    Check(notices==4,"locked history");
    File.WriteAllText(path,"""{"Version":1,"Items":[{"Id":"c9d8dcf0-017d-4d71-b422-c4ce7bedf1e5","Request":"Open notes","Steps":[null]}]}""");
    Prune();
    Check(notices==5 && File.ReadAllText(path).Contains("[null]"),"invalid step cannot reach resume");
    history.Clear();
    history.Begin("Open notes");
    Check(history.List().Count==1,"history usable after explicit clear");
    history.TurnOff();
    Check(!root.GetFiles("history*").Any(),"history erasure includes rollback copies");
    string log=Path.Combine(root.FullName,"steps");
    foreach(bool empty in new[]{false,true}){
        if(empty)File.WriteAllText(log,"");
        var fresh=new StepLog(log);
        fresh.Add(1,"request");
        fresh.Close();
        Check(File.ReadAllLines(log).Length==1,empty?"empty log":"missing log");
    }
    File.WriteAllText(log,"partial");
    var steps=new StepLog(log);
    steps.Add(1,"request");
    steps.Close();
    Check(File.ReadAllLines(log) is ["partial",var line] && line.EndsWith("1 request"),"torn log preserved separately");
    StepLog.StorageProblem+=_=>notices++;
    using(File.Open(log,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
        steps=new StepLog(log);
        steps.Add(2,"request");
        steps.Close();
    }
    Check(notices==6,"locked log");
}finally{root.Delete(true);}
record Display(int Colors=0,bool Web=false);
