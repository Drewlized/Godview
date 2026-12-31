using DrewOrbit;

static void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    Console.WriteLine("PASS "+name);
}
foreach(bool reset in new[]{false,true})
foreach(bool consumed in new[]{false,true}){
    string mode=$"reset={reset} consumed={consumed}";
    var first=new CancellationTokenSource();
    var second=new CancellationTokenSource();
    var oldToken=first.Token;
    var nextToken=second.Token;
    var delayed=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    SpeechDraft? slot=new("open paint",delayed.Task,first);
    var queued=SpeechDraft.Take(ref slot);
    Check(slot==null && queued!=null,"detached "+mode);
    slot=new("select two",Task.FromResult("select two"),second);
    var next=slot;
    slot=SpeechDraft.Take(ref queued);
    var finalizer=consumed?SpeechDraft.Take(ref slot):null;
    string heard=reset?"replacement session":"";
    new SpeechPartial("select two",next).Restore(ref heard,ref slot,!reset);
    Check(heard==(reset?"replacement session":"select two"),"partial words "+mode);
    Check(queued==null && oldToken.IsCancellationRequested!=consumed,"prior ownership "+mode);
    Check(nextToken.IsCancellationRequested==reset && (reset?slot==null:slot==next),"session ownership "+mode);
    delayed.SetResult("open paint");
    if(finalizer!=null){
        Check(await finalizer.Text=="open paint","late prior result "+mode);
        finalizer.Dispose();
    }
    if(reset)continue;
    Check(slot!=null && slot.Matches("select two") && await slot.Text=="select two","next key and task "+mode);
    foreach(string revision in new[]{"select three","do not select two","cancel"})
        Check(!slot!.Matches(revision),"reject "+revision+" "+mode);
    SpeechDraft.Take(ref slot)?.Dispose();
    Check(nextToken.IsCancellationRequested && slot==null,"corrected decode retired "+mode);
}
// The quick reader's last words come late and are often misheard. The early careful reading then has everything.
foreach(var (early,live) in new[]{("Open Notepad.","OPEN NOTE PET"),("Open my downloads.","OPEN MY DELLOWS"),("Mute the sound.","YOU'VE A SOUND"),
    ("What time is it?","WHERE AM IS IT"),("Can you scroll up a little bit?","CAN YOU SCROLL A BIT"),("Open Chrome.","OPEN CRUMB"),("Open Chrome.","")})
    Check(SpeechDraft.Covers(early,live),"early reading is enough: "+early);
// Something came after it, or it may have. Then the whole sound is read.
foreach(var (early,live) in new[]{("Scroll down.","SCROLL DOWN PLEASE NOT YET"),("Open Notepad.","OPEN NOTEPAD AND CHROME"),("Open note pad.","OPEN NOTEPAD INSTEAD"),
    ("Please come on my social media","COME ON MY SOCIAL MEDIA AND TELL ME ALL"),("","OPEN CHROME"),("Turn it up.","TURN IT UP NO WAIT"),
    ("Could you please open the calculator?","OPEN THE CALCULATOR DON'T"),("Open the calculator.","OPEN THE CALCULATOR NO"),("Open the calculator.","OPEN THE CALCULATOR NO DON'T OPEN THE CALCULATOR"),
    ("Please pause the video.","PAUSE THE VIDEO TOMORROW"),("Okay, turn on Wi-Fi.","TURN ON WI-FI TWICE"),("I would like you to post it.","POST IT NOT YET")})
    Check(!SpeechDraft.Covers(early,live),"read again: "+live);
var shared=Task.FromResult("open paint");
var source=new CancellationTokenSource();
using var forecast=CancellationTokenSource.CreateLinkedTokenSource(source.Token);
var preview=new SpeechDraft("open paint",shared,source);
using var replacement=new SpeechDraft("open paint",shared,new CancellationTokenSource());
Check(!ReferenceEquals(preview,replacement) && preview.Text==replacement.Text,"preview identity independent of shared task");
preview.Release();
Check(!forecast.IsCancellationRequested,"consumption preserves matching intent forecast");
