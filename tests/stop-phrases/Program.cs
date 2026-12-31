using DrewOrbit;

// The real stop rules. Words only, no task and no microphone.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}

foreach(string q in new[]{"stop Godview","Stop Godview.","stop god view","please stop Godview now","stop it Godview","stop orbit","cancel that, Godview","can you stop Godview?","stop","stop right there","stop the task","o k stop","okay stop"})
    Check(StopRequest.Is(q),$"“{q}” stops everything");
foreach(string q in new[]{"kill it","kill the task","kill this task","call it off","call off the task","no, call it off","please kill it now","end it","end the task","scrap that","drop it","that's enough"}){
    Check(SpokenRepair.Resolve(q,"open Notepad",active:true) is {Kind:SpokenRepair.Kind.Withdrawn},$"“{q}” ends the running task");
    Check(!StopRequest.Is(q),$"“{q}” does not close live voice when nothing runs");
    Check(SpokenRepair.Interrupts(q),$"“{q}” holds the task while it is checked");
}
foreach(string q in new[]{"stop Godview from opening at startup","how do I stop Godview?","is Godview stopped?","stop the music","kill the lights","kill Chrome","kill the Chrome task","end the call","drop it in the folder","call it off-white","call the office","end this meeting","what does kill it mean?","scratch that itch","stop watching"}){
    Check(!StopRequest.Is(q) && !StopRequest.Enough(q),$"“{q}” keeps its own meaning");
}
// They can only mean what is running. With nothing running they are remarks that get an answer.
foreach(string q in new[]{"nah forget it","no, forget it","not yet","oh god no","don't you dare","that's not what I wanted","That's not what I asked for.","no, that's not what I meant","I didn't mean that","no, I didn't want that"}){
    Check(SpokenRepair.Resolve(q,"delete the old folder",active:true) is {Kind:SpokenRepair.Kind.Withdrawn},$"“{q}” ends the running task");
    Check(SpokenRepair.Interrupts(q),$"“{q}” holds the task while it is checked");
}
foreach(string q in new[]{"that's what I wanted","this is what I meant","is that not what I wanted?","not yet finished with this","I didn't mean the first one","god no country for old men","that's not what I wanted, open Spotify"})
    Check(!StopRequest.Unwanted(q),$"“{q}” keeps its own meaning");
foreach(string q in new[]{"not yet","that's not what I wanted","I didn't mean that"})
    Check(SpokenRepair.Resolve(q,"open Notepad") is not {Kind:SpokenRepair.Kind.Withdrawn},$"“{q}” gets an answer when nothing runs");
Console.WriteLine($"Stop phrase checks: {passed} passed, {failed} failed.");
return failed==0?0:1;
