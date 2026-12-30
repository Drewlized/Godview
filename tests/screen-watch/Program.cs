using DrewOrbit;

int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    passed++;
}
foreach(var (text,label,gone,seconds) in new[]{
    ("Tell me when Download complete appears","Download complete",false,30),
    ("Could you let me know when the words “Build succeeded” show up on my screen?","Build succeeded",false,30),
    ("Notify me once the message Export finished pops up, check every 2 minutes","Export finished",false,120),
    ("Tell me when Installing disappears","Installing",true,30),
    ("tell me when Uploading is gone from the screen","Uploading",true,30),
    ("Every five minutes, check my screen for Your turn","Your turn",false,300),
    ("Check the screen for Render complete every other minute","Render complete",false,120),
    ("watch my screen for 100%","100%",false,30),
    ("check my screens for Ready every hour","Ready",false,3600)}){
    var (request,problem)=ScreenWatchRequest.Parse(text);
    Check(problem==null && request!=null && request.Label==label && request.Gone==gone && request.Every.TotalSeconds==seconds,"parse: "+text+" → "+request+problem);
}
foreach(string text in new[]{"Tell me when the store opens","Tell me when the meeting is","Don't tell me when Done appears","Check my email every five minutes",
    "When Done appears click OK","Find pluto on my screen","Watch the video","What appears on my screen?","Remind me every hour"})
    Check(ScreenWatchRequest.Parse(text)==(null,null),"not a watch: "+text);
foreach(string text in new[]{"Watch my screen for Done and then click OK","Tell me when it appears","Every 5 seconds check my screen for Done","Every 3 hours check my screen for Done"})
    Check(ScreenWatchRequest.Parse(text) is {Request:null,Problem:not null},"explained: "+text);
foreach(string text in new[]{"Stop watching","stop watching my screen.","Cancel the screen watch","stop the screen checks"})
    Check(ScreenWatchRequest.Command(text)=="stop","stop: "+text);
foreach(string text in new[]{"stop","stop watching YouTube","cancel","don't stop watching"})
    Check(ScreenWatchRequest.Command(text)==null,"not a stop: "+text);
Check(ScreenWatchRequest.Command("What are you watching for?")=="list","list");

var start=new DateTimeOffset(2026,12,30,12,0,0,TimeSpan.Zero);
ScreenWatch New(bool gone)=>new(new("Done",gone,TimeSpan.FromSeconds(30)),start);
var watch=New(false);
Check(watch.Observe(true,start)==WatchResult.Already,"words already present are reported at once");
watch=New(false);
Check(watch.Observe(null,start)==WatchResult.Waiting && watch.Observe(false,start)==WatchResult.Waiting && watch.Observe(true,start)==WatchResult.Appeared,"appearance after absence");
watch=New(false);
for(int i=1;i<=3;i++){watch.Observe(null,start);Check(watch.Unread==i,"failed readings are counted");}
watch.Observe(false,start);Check(watch.Unread==0,"a good reading clears failures");
watch=New(true);
Check(watch.Observe(true,start)==WatchResult.Waiting && watch.Observe(false,start)==WatchResult.Waiting && watch.Observe(true,start)==WatchResult.Waiting &&
    watch.Observe(false,start)==WatchResult.Waiting && watch.Observe(null,start)==WatchResult.Waiting && watch.Observe(false,start)==WatchResult.Disappeared,"one missed reading is not a disappearance");
watch=New(true);
Check(watch.Observe(false,start)==WatchResult.Waiting && watch.Observe(false,start)==WatchResult.NotThere,"never claims unseen words disappeared");
watch=New(false);
Check(watch.Observe(true,start+ScreenWatch.Lifetime)==WatchResult.Expired,"a watch ends after four hours");
Console.WriteLine($"PASS {passed} screen watch checks");
