using DrewOrbit;

int count=0;
void Check(bool ok){
    if(!ok)throw new Exception($"Credential check {count+1} failed");
    count++;
}
foreach(var text in new[]{"password is meadow","my passphrase: amber flower","passcode 123","OTP: 123 456",
    "one-time code is 5241","Security code eleven twenty","the PIN is 4930","type three two five four",
    "insert daisy into my password field","four seven zero two","1710","832 475","API key: fixture",
    "sk-test_abcdefghij","ghp_abcdefghijklmnop","Bearer testValueOnly","verification code 831-747",
    "Use the code 3321","your code is A3FK","Here it is: 234567.","Result:\n3849","your PIN is forty three twenty","my token is here: hf_abcdefghijk",string.Concat("my pass","word is ","sunflower")}){
    Check(CredentialText.Contains(text));
    Check(CredentialText.Redact(text)=="[private]");
    Check(TaskHistoryRules.Keep(text)==("",false));
}
foreach(var text in new[]{"click the password box","press Sign in","click the verification code field",
    "the password is wrong","pin this to the taskbar","open Password Manager","2025 revenue",
    "turn volume to 20","one time I saw a bird","use the settings button","zoom to 125 percent"}){
    Check(!CredentialText.Contains(text) && CredentialText.Redact(text)==text);
}
Check(CredentialText.Preview("Open Settings. Next choose Display.")=="Open Settings.");
foreach(var answer in new[]{"Password: meadow. Then continue.","My PIN is 1734. Next.","The verification code is 123 456. Wait.","Your API key is sk-test_abcdefghij. Done."}){
    string partial="Safe sentence. ";
    foreach(char letter in answer){
        partial+=letter;
        string preview=CredentialText.Preview(partial);
        if(preview!="" && preview!="Safe sentence.")throw new Exception("Unsafe preview");
    }
    Check(CredentialText.Contains(partial));
}
var root=Directory.CreateTempSubdirectory("credential-test-");
try{
    var path=Path.Combine(root.FullName,"history");
    var history=new TaskHistory(path,b=>b,b=>b);
    history.TurnOn();
    Check(history.Begin("password: meadow")==null);
    Check(history.Begin("open Word","my OTP is 9432")!=null);
    Check(history.List().Count==1 && !File.ReadAllText(path).Contains("9432"));
    Check(history.Begin("open Word")!=null);
    Check(!File.ReadAllText(path).Contains("meadow"));
    var logfile=Path.Combine(root.FullName,"events");
    var log=new StepLog(logfile);
    log.Add(1,"response password: meadow");
    log.Add(2,"response");
    log.Close();
    var saved=File.ReadAllText(logfile);
    Check(saved.Contains("response") && !saved.Contains("meadow"));
}finally{root.Delete(true);}
Console.WriteLine($"{count} checks passed.");
