using System;
using DrewOrbit;

// Checks what GODVIEW says aloud and how it tells its own voice from the user's.
int failed=0;
void Check(bool ok,string what){Console.WriteLine((ok?"PASS ":"FAIL ")+what);if(!ok)failed++;}
bool Echo(string spoken,string heard)=>new Echoes{echo=spoken,mode=3}.IsEcho(heard);

// Its own sentences, as the recognizers write them. The live one has no punctuation.
Check(Echo("The window is ready for you.","the window is ready"),"Plain reply is recognized as its own voice");
Check(Echo("I can open Notepad, or switch tabs for you.","i can open notepad or switch tabs for you"),"Reply with an action word and a comma is its own voice");
Check(Echo("Say \"open Paint\" and I'll start it.","say open paint and i'll start it"),"Reply with a quoted command is its own voice");
Check(Echo("Click Save. Then type the name.","click save then type the name"),"Two short sentences are its own voice");
Check(Echo("你好，我可以帮你查看天气。今天是晴天。","我可以帮你查看天气今天是晴天"),"Chinese reply is its own voice");
Check(Echo("こんにちは。今日はいい天気ですね。","今日はいい天気ですね今日は"),"Japanese reply is its own voice");

// The user talking over it.
Check(!Echo("I can open Notepad, or switch tabs for you.","open paint"),"Another command over the reply is the user");
Check(!Echo("The window is ready for you.","what is the weather in paris"),"A question over the reply is the user");
Check(!Echo("Choose a number from one to nine.","5"),"A single digit answer is the user");
Check(!Echo("你好，今天是晴天。","打开记事本"),"Another Chinese request is the user");

void Says(string text,string wanted){var got=SpokenText.PrepareSpeech(text);Check(got==wanted,$"\"{text}\" is read as \"{got}\"");}
Says("C# is a language.","C# is a language.");
Says("Press F# on the piano.","Press F# on the piano.");
Says("5*3 is 15.","5*3 is 15.");
Says("# Title","Title");
Says("**Done.** It works.","Done. It works.");
Says("Use 40% volume.","Use 40 percent volume.");
// A sentence that names the music is a request. Everything else that starts with stop ends the task.
foreach(string s in new[]{"stop the music","cancel my alarm","stop the timer please","stop this song"})Check(Echoes.StopsSound(s),$"\"{s}\" is about sound or time, not the task");
foreach(string s in new[]{"stop","cancel","stop it","stop that","stop now","stop the task","stop the music task","stop the music and stop","stop the video","stop typing","cancel everything","stop the download"})Check(!Echoes.StopsSound(s),$"\"{s}\" still ends the task");
// The beginning of a request waits a little longer for its end. A whole one doesn't.
foreach(string s in new[]{"Set a timer.","REMIND ME","Add milk and eggs","Send the photo.","Take me","Search YouTube.","Turn the music.","You add a reminder.","Could you forward the letter?","What is the weather?","Okay, search Google.","So drag the window.","Open the","Search for um"})Check(StillOpen.Wait(s)>=12000,$"\"{s}\" may go on");
foreach(string s in new[]{"Set a timer for ten minutes.","Remind me to call mom","Send it.","Copy that.","Turn it off.","Turn the volume up","Set the volume to fifty","Change it.","Open YouTube","Search YouTube for cats","Stop.","Save the file.","Close the window","Switch windows","Mute","Turn on Bluetooth","What is this for?","Set it to 40","Switch them around","Open the calculator","Go back"})Check(StillOpen.Wait(s)==0,$"\"{s}\" is whole");
foreach(string s in new[]{"Send the photo stop","Send the photo. Stop.","Send the photo, no stop.","Set a timer. Stop.","Move the file stop it","Add this song cancel that","Turn the music stop","Open the. Stop."})Check(StillOpen.Stopped(s),"a stop after a beginning: "+s);
foreach(string s in new[]{"Add another stop","Add a stop","Change the bus stop","Rename the bus stop","Send the bus stop","Copy the full stop","Search for the bus stop","Remind me to stop","Take me to the next stop","Send the photo","Open the stop","Tell mom to stop"})Check(!StillOpen.Stopped(s),"a request, not a stop: "+s);
Check(StillOpen.Wait("Open, um")==40000 && StillOpen.Wait("SEARCH FOR UH")==40000 && StillOpen.Wait("Open the album.")==0 && StillOpen.Wait("Um")==0,"an um at the end waits longest");
foreach(string s in new[]{"Stop, um","STOP UH","Stop it, uh.","No, stop, um","Cancel that, um","Never mind, uh"})Check(StillOpen.Wait(s)==0,"a stop never waits for more: "+s);
foreach(string s in new[]{"Yes, um","No, uh","Okay, um","Wait, um","Go ahead, uh"})Check(StillOpen.Wait(s)==24000,"an answer waits no longer than before: "+s);
foreach(string s in new[]{"Stop the, um","Cancel my, uh","No, open, um"})Check(StillOpen.Wait(s)==40000,"the beginning of a request: "+s);
foreach(string s in new[]{"Copy everything","Copy the text","Switch tabs","Share my screen","Switch camera","Add bookmark"})Check(StillOpen.Wait(s)==0,"whole, so it does not wait: "+s);
// A whole request that harms nothing may end after a short rest. Everything that may go on, or can't be taken back, may not.
bool One(string app)=>app.ToLowerInvariant() is "spotify" or "youtube" or "chrome" or "paint.net";
foreach(string s in new[]{"Scroll down.","Okay, can you please scroll up a little bit?","Go back.","Mute the sound.","Turn the volume up.","Turn up the music a bit","Minimize this window.","Go to the next tab.","Open a new tab.","Pause the video.","What time is it?","What’s the time?","Open my downloads.","Open Spotify.","Please open up Chrome","Open paint.net"})Check(SoonDone.Is(s,One),$"\"{s}\" is whole");
foreach(string s in new[]{"","Open.","Open...","Open Spotify…","Open Spotify...","Open Google.","Open the file.","Open Spotify and","Open Chrome and go to Reddit.","Scroll down until","Scroll down to the","Turn the volume up to","Turn the volume","Set a timer.","Add this song.","Play the new song.","Play","Close this tab.","Close Spotify.","Delete it.","Send it.","Don't open Spotify.","Do not scroll down.","Open Spotify, no, YouTube.","Open Spotify tomorrow.","Scroll down. Go back.","Type hello.","Buy it now.","Stop.","I said scroll down.","Open Spotify. Don't."})Check(!SoonDone.Is(s,One),$"\"{s}\" ends as before");
foreach(string s in new[]{"Play some music on YouTube.","Search Google for the weather in Miami.","What's the weather in New York?","Look up the best pizza near me.","Can you play some jazz on Spotify, please?","Play some rock and roll on YouTube.","The weather in Miami"})Check(SoonDone.After(s,_=>false)==SoonDone.Surer,"ends soon: "+s);
foreach(string s in new[]{"Play some music.","Play some music on","Search Google.","Search Google for the weather","Search for flights.","Search for flights to Lisbon.","Look up the best pizza.","What is the weather in","What is the weather in New","What is the weather tomorrow?","What's the weather today?","Show me the weather today.","What is the weather in San","What is the weather in Rio","What is the weather in my","Find my history and wipe it on Google.","Search for the file and share it on the web.","Play the new album.","Go to Amazon.","Who won the game?","Post this on Reddit.","Buy it on Amazon.","Don't play some music on YouTube.","Play some music on YouTube when","Play some music on YouTube...","Delete the video on YouTube."})Check(SoonDone.After(s,_=>false)>1,"waits as before: "+s);
Console.WriteLine(failed==0?"ALL PASSED":failed+" FAILED");
return failed;
