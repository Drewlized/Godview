using System.Text;
using System.Text.RegularExpressions;
using DrewOrbit;
// Puts made-up secrets into everything GODVIEW keeps on the disk and then looks for them in the files. All of them are invented.
int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("WRONG "+what);}}
string folder=Directory.CreateTempSubdirectory("privacy-look-").FullName;
// No encryption here, so the test can read what a file really holds.
static byte[] Same(byte[] b)=>b;
string Read(string file)=>File.Exists(file)?Regex.Unescape(Encoding.UTF8.GetString(File.ReadAllBytes(file))):"";

string[] secrets=[
    "my wifi password is bluehorse","the netflix password is Hunter2","my pin is 4482","pin 4482","my pin four four eight two","the code for the parcel box is 4482",
    "the gate code is 1903","my visa 4111 1111 1111 1111","card 5500 0000 0000 0004 for the hotel","my amex number is 3782 822463 10005","the combination is 12 24 36",
    "my social security number is 078-05-1120","mein Passwort ist Sommerwiese","das Bankpasswort lautet Regenbogen","mi contraseña es girasol","mon mot de passe est tournesol",
    "a senha do banco é girassol","moje hasło to słonecznik","мой пароль подсолнух","パスワードはひまわり","密码是向日葵","my passkey is on the blue stick",
    "sk-ABCDEFGHIJKLMNOP1234","use ghp_a1b2c3d4e5f6g7h8i9j0","my recovery phrase starts with apple river","call the bank, account number 12345678","the verification code was nine one four two",
    "hunter22 opens my laptop","the wifi thing is bluehorse7","IBAN DE89 3704 0044 0532 0130 00","the locker is 4482 at the gym","bitlocker key 123456-654321","my cvv is 123","code: 884213","the safe combination is 10 20 30",
    "my wifi pass is tulip","netflix pw tulip7","type 9921 into the gate","my visa ends with 4412","unlock 6610","laptop unlock is 6610","my pin number is 4482","change my password to bluehorse","reset the pin to 4482"];
string[] ordinary=[
    "call mom at the hospital","take the bins out","buy milk and eggs","water the plants","meeting with Sam in room 204","leave for flight BA 2490","pay the rent","call 555 123 4567",
    "check error code 404 on the site","the area code is 212 for New York","review the code tomorrow","push the code before lunch","pick up the kids from school","the match starts at 19 30",
    "stretch for 10 minutes","order 200 envelopes","read chapter 12","finish the slides for Monday","watch episode 3 of the show","drink 2 glasses of water","pin the photo to the board",
    "the zip code is 90210","renew the car insurance","pick up order 4471 at the store","the new code is 300 lines long","bring 3 combination wrenches","my dentist is on Main Street 12",
    "look at the pull request","use promo code SAVE for the pizza","my visa runs out in 2027","pin 250 photos","unlock 1500 points in the game","open 1Password","meet Sam at 1900 at the gate","my bus pass is in the car","feed the cat"];
string[] chores=["change my bank password","renew the credit card","to reset my wifi password","find my gift card","cancel my old credit card","set up a new pin"];
foreach(string s in secrets){Check(SecretRule.Found(s),"not seen as a secret: "+s);Check(!SecretRule.MayKeep(s),"would be kept: "+s);}
foreach(string s in ordinary)Check(!SecretRule.Found(s),"taken for a secret: "+s);
foreach(string s in chores)Check(SecretRule.MayKeep(s),"a chore that would be lost: "+s);

// "How to answer" with only the word in it is an ordinary wish. Preferences.Save asks both.
foreach(string s in new[]{"never read passwords aloud","don't show my pin"})Check(!(SecretRule.Found(s) && SecretRule.Valued(s)),"an answer style that would be lost: "+s);
Check(SecretRule.Found("my password is bluehorse") && SecretRule.Valued("my password is bluehorse"),"an answer style with a password");

// Reminders
string file=Path.Combine(folder,"waiting.bin");
var now=new DateTimeOffset(2030,1,1,10,0,0,TimeSpan.Zero);
WaitingItem Item(string text)=>new(Guid.NewGuid(),DelayKind.Reminder,text,now,now.AddHours(1));
var store=new WaitingStore(file,Same,Same);
store.TurnOn(secrets.Concat(ordinary).Concat(chores).Select(Item));
string saved=Read(file);
foreach(string s in secrets)Check(!saved.Contains(s),"a reminder on the disk: "+s);
Check(store.Load().Length==ordinary.Length+chores.Length,"the ordinary reminders come back");
// A file of an earlier version
File.WriteAllText(file,"{\"Version\":1,\"Items\":"+System.Text.Json.JsonSerializer.Serialize(new[]{Item("my pin is 4482"),Item("feed the cat")})+"}");
Check(store.Load() is [{Text:"feed the cat"}],"an old file loses its secret");

// Task history
string past=Path.Combine(folder,"history.bin");
var history=new TaskHistory(past,Same,Same,()=>now);history.TurnOn();
foreach(string s in secrets)Check(history.Begin("open notes, "+s)==null,"in the history: "+s);
foreach(string s in new[]{"open an incognito window and go to example.com","open example.com in private mode","open a new private tab"})Check(history.Begin(s)==null,"private in the history: "+s);
Check(history.Begin("open the calculator")!=null && history.List().Count==1,"an ordinary request is kept");
history.Begin("open the clock","my pin is 4482, open the clock");
saved=Read(past);
foreach(string s in secrets)Check(!saved.Contains(s),"in the history file: "+s);

// Taught words. Encryption is Windows' own, so only the refusal can be seen here.
var lessons=new Lessons(Path.Combine(folder,"words.bin"));
foreach(string s in new[]{"when i say home net i mean bluehorse7 wifi","when i say my card i mean 4111 1111 1111 1111","when i say the door i mean the gate code is 1903","when i say box i mean mein kennwort sommer"})
    Check(lessons.Teach(s)?.StartsWith("Use a short")==true,"taught: "+s);

// Look-ups leave the PC
foreach(string s in new[]{"look up my visa 4111 1111 1111 1111","look up ghp_a1b2c3d4e5f6g7h8i9j0","look up the gate code 1903 online","research passwort is sommer"})Check(PublicLibrary.Parse(s)==null,"looked up: "+s);
foreach(string s in new[]{"look up volcanoes","what is photosynthesis","look up the year 1903 online"})Check(PublicLibrary.Parse(s)!=null,"not looked up: "+s);

// Work files of a run that ended in the middle
string temp=Directory.CreateDirectory(Path.Combine(folder,"temp")).FullName,id=Guid.NewGuid().ToString("N");
string[] ours=["godview-"+id+".png","godview-"+id+".pdf"],oursFolders=["Godview-art-x1","godview-video-x2","slides-"+id],others=["godview-notes.pdf","photo.png","godview-"+id+".docx","godview-graphics.lock"];
foreach(string n in ours.Concat(others))File.WriteAllText(Path.Combine(temp,n),"x");
foreach(string n in oursFolders.Append("slides-old"))File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(temp,n)).FullName,"description.txt"),"x");
Check(NoTrace.Sweep(temp,DateTime.UtcNow)==0,"today's work files stay");
Check(NoTrace.Sweep(temp,DateTime.UtcNow.AddDays(2))==5 && ours.Concat(oursFolders).All(n=>!Path.Exists(Path.Combine(temp,n))),"old work files go");
Check(others.Append("slides-old").All(n=>Path.Exists(Path.Combine(temp,n))),"everything else stays");
Directory.Delete(folder,true);
Console.WriteLine($"{(failed==0?"PASS":"FAILED")} {passed} passed, {failed} failed");return failed==0?0:1;

namespace System.Security.Cryptography{
    enum DataProtectionScope{CurrentUser}
    static class ProtectedData{public static byte[] Protect(byte[] b,byte[]? e,DataProtectionScope s)=>b;public static byte[] Unprotect(byte[] b,byte[]? e,DataProtectionScope s)=>b;}
}
namespace DrewOrbit{static class AppPaths{internal static string Data(string name)=>System.IO.Path.Combine(System.IO.Path.GetTempPath(),"privacy-look-unused",name);}}
