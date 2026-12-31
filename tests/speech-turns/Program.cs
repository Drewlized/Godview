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
// A whole request that harms nothing may end after a short rest. Everything that may go on, or can't be taken back, may not.
bool One(string app)=>app.ToLowerInvariant() is "spotify" or "youtube" or "chrome" or "paint.net";
foreach(string s in new[]{"Scroll down.","Okay, can you please scroll up a little bit?","Go back.","Mute the sound.","Turn the volume up.","Turn up the music a bit","Minimize this window.","Go to the next tab.","Open a new tab.","Pause the video.","What time is it?","What’s the time?","Open my downloads.","Open Spotify.","Please open up Chrome","Open paint.net"})Check(SoonDone.Is(s,One),$"\"{s}\" is whole");
foreach(string s in new[]{"","Open.","Open...","Open Spotify…","Open Spotify...","Open Google.","Open the file.","Open Spotify and","Open Chrome and go to Reddit.","Scroll down until","Scroll down to the","Turn the volume up to","Turn the volume","Set a timer.","Add this song.","Play the new song.","Play","Close this tab.","Close Spotify.","Delete it.","Send it.","Don't open Spotify.","Do not scroll down.","Open Spotify, no, YouTube.","Open Spotify tomorrow.","Scroll down. Go back.","Type hello.","Buy it now.","Stop.","I said scroll down.","Open Spotify. Don't."})Check(!SoonDone.Is(s,One),$"\"{s}\" ends as before");
Console.WriteLine(failed==0?"ALL PASSED":failed+" FAILED");
return failed;
