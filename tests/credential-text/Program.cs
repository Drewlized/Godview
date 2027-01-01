using DrewOrbit;

int count=0;
void Check(bool ok){
    if(!ok)throw new Exception($"Credential check {count+1} failed");
    count++;
}
foreach(var text in new[]{"password is meadow","my passphrase: amber flower","passcode 123","OTP: 123 456",
    "one-time code is 5241","Security code eleven twenty","the PIN is 4930",
    "insert daisy into my password field","API key: fixture",
    "sk-test_abcdefghij","ghp_abcdefghijklmnop","Bearer testValueOnly","verification code 831-747",
    "Use the code 3321","your code is A3FK","your PIN is forty three twenty","my token is here: hf_abcdefghijk",string.Concat("my pass","word is ","sunflower")}){
    Check(CredentialText.Contains(text));
    Check(CredentialText.Redact(text).Contains("[private]"));
    Check(TaskHistoryRules.Keep(text)==("",false));
}
foreach(var text in new[]{"click the password box","press Sign in","click the verification code field",
    "the password is wrong","pin this to the taskbar","open Password Manager","2025 revenue",
    "turn volume to 20","one time I saw a bird","use the settings button","zoom to 125 percent"}){
    Check(!CredentialText.Contains(text) && CredentialText.Redact(text)==text);
}
Check(CredentialText.Preview("Open Settings. Next choose Display.")=="Open Settings. Next choose");
foreach(var answer in new[]{"Password: meadow. Then continue.","My PIN is 1734. Next.","The verification code is 123 456. Wait.","Your API key is sk-test_abcdefghij. Done."}){
    string partial="Safe sentence. ";
    foreach(char letter in answer){
        partial+=letter;
        string preview=CredentialText.Preview(partial);
        if(!"Safe sentence. The verification".StartsWith(preview) && !"Safe sentence. My".StartsWith(preview) && !"Safe sentence. Your".StartsWith(preview))throw new Exception("Unsafe preview");
    }
    Check(CredentialText.Contains(partial));
}
foreach(string value in new[]{"four seven zero two","1710","832 475","type three two five four","type 2027","413295"}){
    Check(!CredentialText.Contains(value));
    Check(CredentialText.Contains(value,true));
    Check(CredentialText.Redact(value,true).EndsWith("[private]"));
}
foreach(string value in new[]{"the code is broken","pin 2 tabs","10,000","2027-01-01","open the file 20261231","Here it is: 234567.","Result:\n3849"}){
    Check(!CredentialText.Contains(value) && CredentialText.Redact(value)==value);
}
Check(CredentialText.Redact("My password is meadow and my PIN is 4930.")=="My password is [private] and my PIN is [private].");
Check(CredentialText.Redact("Your OTP is 123 456. Keep it safe.")=="Your OTP is [private]. Keep it safe.");
Check(CredentialText.Redact("Please insert daisy into my password field.")=="Please insert [private] into my password field.");
Check(CredentialText.Redact("Before sk-test_abcdefghij after")=="Before [private] after");
Check(CredentialText.Preview("Here is my pass")=="Here is my");
Check(CredentialText.Preview("Here is my password: sun")=="Here is my");
Check(CredentialText.Preview("Here is my password: sunflower and more")=="Here is my");
Check(CredentialText.Preview("Here is sk-test_abcdefghij and more")=="Here is");
Check(!CredentialText.Contains(CredentialText.Redact("my password is meadow and the PIN is 1327.")));
Check(CredentialText.Redact("The verification code is 139-DEF.")=="The verification code is [private].");
Check(CredentialText.Redact("My passphrase is amber flower.")=="My passphrase is [private].");
Check(CredentialText.Redact("Use OTP 123-456 for login")=="Use OTP [private] for login");
Check(CredentialText.Redact("The PIN is 3214 and the password is meadow.")=="The PIN is [private] and the password is [private].");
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
