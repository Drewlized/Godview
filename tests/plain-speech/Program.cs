// Runs on any system: dotnet run --project tests/plain-speech
using DrewOrbit;
string[] names=["Google Chrome","Microsoft Edge","Notepad","Calculator","Paint","File Explorer","Spotify","Discord","Downloads","Documents","Settings","Word","YouTube","Wikipedia","Google","Gmail","Reddit"];
string? Name(string s)=>s.ToLowerInvariant() switch{"chrome"=>"Google Chrome","edge"=>"Microsoft Edge",var k=>names.FirstOrDefault(n=>n.Replace(" ","").Equals(k.Replace(" ",""),StringComparison.OrdinalIgnoreCase))};
if(args is ["--show",var file]){
    foreach(var l in File.ReadLines(file).Where(l=>l.Length>0 && l[0]!='#')){
        var c=l.Split('\t');if(args.Length>0 && int.Parse(c[0])%3==0)continue;
        Console.WriteLine($"{c[0]} {c[1]} | {c[2]} | want {c[3]} | {(PlainSpeech.Restart(c[2],Name) is var t && PlainSpeech.Read(t,Name) is {} r?string.Join(" + ",r):PlainSpeech.Remark(t)?"(remark)":t==c[2]?"-":"~ "+t)}");
    }
    return 0;
}

int failed=0,count=0;
void Check(bool ok,string what){count++;if(!ok){failed++;Console.WriteLine("FAIL "+what);}}
string Said(string s){var t=PlainSpeech.Restart(s,Name);return PlainSpeech.Read(t,Name) is {} r?string.Join(" + ",r):t==s?"":t;}
void Finds(string s,string want)=>Check(Said(s).TrimEnd('.','!','?').Equals(want,StringComparison.OrdinalIgnoreCase),$"“{s}”: wanted “{want}”, got “{Said(s)}”");
// Stays as it was said, so the rules and the model see every word.
void Leaves(string s)=>Check(Said(s)=="",$"“{s}” was changed to “{Said(s)}”");

Finds("um, can you, like, open Chrome real quick, bro?","open Google Chrome");
Finds("go to, go to the third tab","go to the third tab");
Finds("set the volume to, to twenty five","set the volume to twenty five");
Finds("open the, uh, open Paint","open Paint");
Finds("I'm bored, so open YouTube","open YouTube");
Finds("I need to write something down so open Notepad","open Notepad");
Finds("I gotta do some math real quick so open the calculator","open Calculator");
Finds("scroll down because I want to read the rest of it","scroll down");
Finds("turn the volume down and then open Spotify","turn the volume down + open Spotify");
Finds("open Notepad. What did you say, babe?","open Notepad");
Finds("turn it down. Sorry, I was talking to my computer.","turn the volume down");
Finds("okay, pause the music, please","pause the music");
foreach(var (q,want) in new[]{("I want to resume where I last left off in my audio book","resume the music"),("resume the last played audiobook","resume the music"),("Start audiobook again.","resume the music"),("may i suggest we go to the next song","next song"),("Repeat previous song.","previous song")})Finds(q,want);
foreach(var q in new[]{"I want to resume where I left off in my essay","may I suggest a song","start the audiobook app","I suggest we go"})Leaves(q);
Finds("close this tap","close this tab");
Finds("open crome","open Google Chrome");
Finds("search on YouTube for how to play chess","search YouTube for how to play chess");
Finds("look up cat videos on YouTube","search YouTube for cat videos");
foreach(var (q,want) in new[]{("Open YouTube and search for drum lessons","search YouTube for drum lessons"),("open up Google and look up flights to Rome","search Google for flights to Rome"),("launch Wikipedia and find Ada Lovelace","search Wikipedia for Ada Lovelace")})Finds(q,want);
foreach(var q in new[]{"open YouTube and search","open YouTube and find my history","open Google Chrome and search for shoes","open YouTube and play it","open YouTube and play some lofi beats"})Check(!Said(q).StartsWith("search",StringComparison.OrdinalIgnoreCase),$"“{q}” became “{Said(q)}”");
Finds("search for how to use Google on YouTube","search YouTube for how to use Google");
Finds("open Word, no, I'm sorry, Notepad","open Word, no, Notepad");
Finds("search Google for hotels in Rome, no, on YouTube","search YouTube for hotels in Rome");

foreach(var s in new[]{
    // Someone else's words, another time, a condition, a question, a refusal.
    "he said, open Chrome","my mom said turn it down","Simon says, scroll down","the sign says close this tab","when I'm done, close this tab","if it crashes, open Notepad",
    "tomorrow, open Chrome","open Chrome tomorrow","remind me to open Chrome","don't open Chrome","please don't close this tab","I don't want you to open Chrome","never mute it","should I open Edge?",
    "why did you open Chrome?","do you know how to open Paint?","open Chrome?","maybe I should open YouTube","before you open Chrome, wait",
    // The rest matters: another request, or a request taken back.
    "open Notepad. Type buy milk.","open Notepad and type buy milk","open Chrome. Close Spotify.","close this tab, not that one","open Chrome, but not yet","open Paint, my bad, Calculator","turn it up. No, stop.",
    "open Chrome. Wait.","open Chrome. Actually, never mind.","open Edge and close this tab","open the door","open pandora's box","close the window","delete this file so I can start again","mute that","mute the video",
    // Text to write or to look up is never edited.
    "type um, open Chrome","type hello, hello there","write so, I was thinking, open the door","say go to, go to the third tab","search YouTube for open Chrome",
    "google Chrome themes","google maps","search \"on YouTube for cats\"","send I'm bored, so open YouTube","google why is the sky blue",
    "search for please please me","turn off the Wi-Fi","delete it","shut down the computer"})Leaves(s);

foreach(var s in new[]{"hey Sam, come look at this","turn off the oven, please","can you open the door for me, honey?","pass me the remote, bro","close your eyes, it's a surprise","tell him to scroll down on his phone",
    "I love how fast Chrome opens","you already opened Notepad","not now, I'm thinking","in the video they say go to the second tab","Chrome is so slow today","uh huh, yeah, okay"})Check(PlainSpeech.Remark(s),"a remark: "+s);
foreach(var s in new[]{"open Chrome","close the window","turn off the light","it's too loud","I can't hear anything","the mouse is so slow","the text is so small","yes","okay","go back","go to the last page","search for door handles","I need somewhere to jot this down",
    "open the door game","I want to watch something","hey Godview, open Chrome","can you hear me","look at this","give me the weather"})Check(!PlainSpeech.Remark(s),"not a remark: "+s);

// Found in review: words that take the request back, someone else's words, and titles.
foreach(var s in new[]{"close this tab, I guess not","close this tab, I don't think so","close this tab, I'm joking","close this tab, I still need it","close this tab, I'm not done with it","close this tab, I take that back","Close this tab. Not.",
    "press enter, I'm not sure","select all, I'm not sure","press enter, it's too early","close this tab because that would be stupid","Close this tab. That's what she wants.","Close this tab. Ha, got you.",
    "she's like, close this tab","the guy on TV goes, open Chrome","my mom always yells, turn it down","He shouted. Close this tab.","The guy goes. Mute it.","the next step is, press enter","I can't, close this tab","I refuse to, close this tab","The instructions are simple. Press enter.",
    "google how to say please","search YouTube for some nights","search Google for thank you","search Google for like a virgin"})Leaves(s);
Finds("search YouTube for some lofi beats","search YouTube for lofi beats");
Finds("close this tab, I'm done with it","close this tab");
Finds("search Google for pasta please","search Google for pasta");
// Recognizers drop the comma of "No, Edge". Without it the words still correct what was just asked.
string Next(string said,string prior){var t=SpokenRepair.Resolve(PlainSpeech.Restart(said,Name),prior,false,false);return t.Kind==SpokenRepair.Kind.Replace?t.Text.ToLowerInvariant():"";}
foreach(var (s,want) in new[]{("No edge.","open edge"),("no notepad please","open notepad"),("nope calculator","open calculator"),("no I meant edge","open edge"),("no open edge","open edge"),("no turn it down","turn it down"),("no way",""),("no music",""),("no problem",""),("no idea",""),("no close this tab","")})Check(Next(s,"open Chrome")==want,$"after “open Chrome”, “{s}”: wanted “{want}”, got “{Next(s,"open Chrome")}”");
foreach(var s in new[]{"not now, quit","not now, close it","this was a nice, no, forget about it","that was funny, no, not that one","not now, open Chrome"})Check(!PlainSpeech.Remark(s),"the end is more than a remark: "+s);
// A reason, a thought or somebody's words around a request that can lose work.
foreach(var s in new[]{"press enter because the page says so","close this tab because he said so","select all because the instructions say so","close this tab since I'm finished but keep it open","press enter because I said so","close this tab because it's boring","close this tab since you keep asking","the page is long so close this tab","we should close this tab","maybe we should close this tab","you could press enter","I have to press enter","I need to close this tab","time to close this tab","they go, open YouTube","she's screaming, turn it down","close that tab","mute it, he sang","open Chrome, my ass","open Chrome, that'd be the day","open YouTube because he told me","I'm done, don't, press enter","I'm finished, don't. Close this tab.","I'm done, please don't, undo that","I'm done but wait, close this tab","I've read that you can, press enter","now you can press enter","then you can press enter","you can just press enter"})Leaves(s);
foreach(var (s,want) in new[]{("could you press enter","press enter"),("I want you to close this tab","close this tab"),("close this tab because I'm done","close this tab"),("You can close this tab, I already read it","close this tab"),("I'm done, close this tab","close this tab"),("I'm done so close this tab","close this tab"),("scroll down because I want to read the rest","scroll down"),("we should open YouTube","open YouTube"),("my eyes hurt so turn the brightness to twenty","set the brightness to twenty")})Finds(s,want);
foreach(var s in new[]{"I might, no, stop","not now, stop","I hate that, no, stop","this was so weird, never mind","you already opened it, no, cancel","open the door, no wait, stop","Chrome is so slow, forget it","not now, no, stop it"})Check(!PlainSpeech.Remark(s),"a stop inside a remark: "+s);

// Our own sentences. Questions, stories, words about the talk itself and lamps: answered, never done.
foreach(var s in new[]{"how tall is the tallest tree on earth","what would the time be in Tokyo","why do cats purr","is there life on Mars","does honey ever go bad","I want to know who won the race","my morning was a mess","I had a long day","yes, that's wonderful","your kind help is appreciated","I appreciate your time","please fix the last command","can you start over","I'd like to hear the last one again","turn all lamps in the hall to red","lights a little warmer please","colour of the lamp to green","the robot cleaner should start at nine","oh you did it wrong","what makes the sky blue"})Check(PlainSpeech.Talk(s),"only talk: "+s);
foreach(var s in new[]{"where are my downloads","is my microphone on","what is on this page","do that for all of them","do the same with the second file","have a look at this window","how about opening Paint","why don't you close this window","what about the next tab","I need the calculator","I want to see my photos","it's too dark","my screen is too bright","copy the last answer","send the answer to Anna","click the wrong answer","turn on night light","make the text blue","start over the video","will you open Word","which tab is playing","reply to the question"})Check(!PlainSpeech.Talk(s),"may be a request: "+s);
foreach(var (s,want) in new[]{("speak a little softer","turn the volume down"),("talk louder please","turn the volume up"),("turn off the speakers","mute the computer"),("off the speakers please","mute the computer"),("play all songs by Nina Simone","play all songs by Nina Simone on YouTube"),("put on a playlist of old jazz music","play a playlist of old jazz music on YouTube"),("I want to hear the best rock songs of the 80s","play the best rock songs of the 80s on YouTube")})Finds(s,want);
foreach(var s in new[]{"play the best","play a playlist","play all songs","play all","speak to Anna","play my running playlist"})Leaves(s);
// Requests that also hold a word of small talk stay requests.
foreach(var s in new[]{"click on the recipe","delete the recipe","copy the exchange rate","sort by temperature","do it again","thanks, now click Save","that's fine delete it","it's perfect save it","change the light theme","thank you, next page","that's good, click next","that's wrong, undo it","that's wrong go back","you're right go ahead","it's fine do it","you did it wrong try again","I finished the form, click submit","raise the fan speed in G-Helper","start Fan Control","write a joke in the chat","do you think you can move the picture left","replace the lamp with a tree"})Check(!PlainSpeech.Talk(s),"a request after all: "+s);
foreach(var s in new[]{"put on headphones","put on captions","put on airplane mode","listen to me","hear me out","listen carefully","play voice message","play recording","play slides","play here","play faster","play new message","listen to what I say","listen to your mother","put on dinner","play golf with dad","listen to voicemail","play John's message","play outside"})Leaves(s);
foreach(var h in new[]{"thanks, ","thank you, now ","that's great, ","that was good, ","you're right, ","good morning, "})foreach(var q in new[]{"read this page","take a screenshot","check my email","reply to Anna","can you click Save","lock the computer","keep going"})Check(!PlainSpeech.Talk(h+q) && !PlainSpeech.Remark(h+q),"a request after a thanks: "+h+q);
foreach(var s in new[]{"thanks, that was helpful","thank you for your help","thanks a lot, you're the best","that's great, I love it","you're right, my mistake"})Check(PlainSpeech.Talk(s),"a thanks and nothing else: "+s);
foreach(var s in new[]{"play pretend","play dirty","play dress up","play part two","play Anna's video","play demo"})Leaves(s);
Finds("listen to some jazz","play some jazz on YouTube");Finds("close this tab because I'm done","close this tab");Finds("go to the third tab because that's where my notes are","go to the third tab");Check(PlainSpeech.Remark("that was a great scroll down tip"),"praise for a tip");Finds("play Message in a Bottle","play Message in a Bottle on YouTube");
foreach(var s in new[]{"not now, quit","not now, pause","not now, open Chrome","not now, close it","that was funny, no, not that one","this was a nice, no, forget about it"})Check(!PlainSpeech.Remark(s),"more than a remark: "+s);
foreach(var s in new[]{"not now, leave it","in the video, he goes, open Chrome","the word is, close","tell him, open the window","I might, close this tab"})Check(PlainSpeech.Remark(s),"still a remark: "+s);

// Other people's wording, found with public lists of requests. These sentences are our own.
foreach(var (s,want) in new[]{("raise the speaker volume","turn the volume up"),("please reduce the music volume","turn the volume down"),("Godview, boost the volume on my laptop","turn the volume up"),("I'd like to mute the audio","mute the computer"),("set the speakers to mute","mute the computer"),
    ("skip to the next podcast","next song"),("let's move on to the next track","next song"),("go back one song","previous song"),("resume my audiobook","resume the music"),("play some smooth jazz music","play smooth jazz music on YouTube"),("sound off","mute the computer"),("audio up","turn the volume up"),("mute the sound immediately","mute the computer"),("move forward one song","next song"),("turn the speakers down to 5 percent","set the volume to 5"),("get louder","turn the volume up"),("skip this episode","next song"),("listen to some calm piano","play calm piano on YouTube"),("search and play workout music","play workout music on YouTube"),("play songs by a local band","play songs by a local band on YouTube")})Finds(s,want);
foreach(var s in new[]{"play my playlist","play the next one","play it again","play the second video","play chess with me","play that song","play rain sounds after this song","bring it back","bring it up again","look it up on Google","play solitaire","play the game","play it in slow motion","increase the text size","turn up","mute that","next page","play some music on Spotify"})Leaves(s);
foreach(var s in new[]{"how old is the moon","do I need an umbrella today","your answer was wrong","thanks, that was helpful","turn on the lights in the hall","brew me some coffee","say that again","that's a great answer","lights off","thank you so much","will I need a coat","change the light color to green","weather tomorrow in Rome","tell me a joke","say it once more","you got that right","boil the kettle","wrong answer"})Check(PlainSpeech.Talk(s),"only talk: "+s);
foreach(var s in new[]{"what is in my downloads folder","is my wifi on","turn on night light","turn off the screen","how do I open Paint","set the volume to ten","what song is this","make the screen brighter","do you know where my files are","turn on dark mode","it is too loud","open the light theme settings","you can close the tab","tell me what is on my screen","explain this page","put it on the second monitor","change the color of this text","replace the word cat with dog"})Check(!PlainSpeech.Talk(s),"not only talk: "+s);

// Real requests that only sound like talk about the answer, a lamp or the person.
foreach(var s in new[]{"undo my last command","run the last command","delete the last response","minimize the answer","show me the last answer","highlight the answer","translate the answer","submit my answer","find the question about taxes","color the lamp red","set the lamp layer to blue","paint the house light blue","show me blue lamps on amazon","buy the green lamp","my cursor is gone","I lost my cursor","my text is too small","my game has frozen","my browser is stuck","my tab is gone","my video is frozen","select the red lights","move the kitchen lamp to the left","send my last answer again","save the response","I lost my text","what is the last command in this file"})Check(!PlainSpeech.Talk(s),"may be a request: "+s);
foreach(var s in new[]{"please correct the command","try the last one you said again","repeat what you said","turn the kitchen lamp green","dim the lights in the hall","color change of lights","can you rephrase further","I'm not clear about your answer","not the right response","that is cool, thanks","either is fine with me","I'm exhausted from work","what is she doing these days","turn on the geyser","vacuum the floor","I would like to hear that again","that was the wrong answer","I lost my keys"})Check(PlainSpeech.Talk(s),"only talk: "+s);
// What a search is about decides where it goes: the web, the page in front, or neither.
foreach(var (s,want) in new[]{("find a recipe for chicken soup","search Google for recipe for chicken soup"),("look up news articles about Rome","search Google for news articles about Rome"),("find me the nearest pharmacy","search Google for nearest pharmacy"),("show me the seven day forecast","search Google for seven day forecast"),("find train tickets to Leeds tomorrow","search Google for train tickets to Leeds tomorrow"),("look up the definition of entropy","search Google for definition of entropy"),
    ("OK Google, raise your volume","turn the volume up"),("hey Google open settings","open settings"),("Google search, booking a train","google booking a train")})Finds(s,want);
foreach(var s in new[]{"find red shoes","find my lost phone","find songs from my running playlist","look for recipes","find the recipe file","find the news tab","Google my name","Google, is my appointment on Thursday","find a recipe on this page","find the next song on this playlist"})Leaves(s);
foreach(var s in new[]{"my lost phone","emails from Anna","events for tomorrow","me","the next song on this playlist","some jazz and play it","a country music station"})Check(PlainSpeech.Own(s) && !PlainSpeech.ForTheWeb(s),"not a page and not the web: "+s);
foreach(var s in new[]{"red shoes","recipes","rainy days","notes","emails","wide boots"})Check(!PlainSpeech.Own(s) && !PlainSpeech.ForTheWeb(s),"the page in front: "+s);
// Sound, alarms and music in other people's words.
foreach(var (s,want) in new[]{("the sound is too low","turn the volume up"),("the music is too loud","turn the volume down"),("slow down my speakers","turn the volume down"),("I want the volume at 40","set the volume to 40"),("turn the volume up to the maximum","set the volume to 100"),("turn the sound back on","unmute"),("be quiet for two hours","mute for two hours"),("silent mode on until five pm","mute until five pm"),("activate silent mode","mute the computer"),("volume settings","open sound settings"),
    ("show me the list of my alarms","show my alarms"),("tell me what is on my reminder list","show my reminders"),("I want an alarm set up","set an alarm"),("I need to be reminded to water the plants","remind me to water the plants"),
    ("activate music","resume the music"),("continue with my audiobook","resume the music"),("play a Coldplay album","play Coldplay album on YouTube"),("play that song called Yellow","play Yellow on YouTube"),("play only sad songs in the music player","play sad songs on YouTube"),("begin playing jazz music","play jazz music on YouTube")})Finds(s,want);
foreach(var s in new[]{"play Yellow by Coldplay next","play a song","play my workout playlist","the movie is too loud","turn on the radio","I want the window at 40","be quiet","play the song from the video","play a podcast"})Leaves(s);
Check(PlainSpeech.Read("create alarms for 8 pm and 9 pm",Name) is ["set an alarm for 8 pm","set an alarm for 9 pm"],"two alarms");
Check(PlainSpeech.Read("set alarms for 6 and 7 am",Name) is ["set an alarm for 6 am","set an alarm for 7 am"],"two alarms in the same half of the day");
Check(PlainSpeech.Read("set one alarm for 2:15 pm and another for 7 pm",Name) is ["set an alarm for 2:15 pm","set an alarm for 7 pm"],"one and another");
Check(PlainSpeech.Read("set an alarm for work and lunch",Name)==null,"not two times");
foreach(var (s,want) in new[]{("mute until I say so","mute the computer"),("quiet mode for four hours","mute for four hours"),("I want the volume decreased","turn the volume down"),("up the volume, the sound is too low","turn the volume up"),("turn the volume down 20 percent","turn the volume down by 20"),("stop the audio","pause the music"),("get me some music","resume the music"),("play music from where I left off","resume the music"),("stream Yellow by Coldplay","play Yellow by Coldplay on YouTube"),("find the song Yellow and play it","play Yellow on YouTube"),("hello Google, play Yellow","play Yellow on YouTube"),("confirm my alarm settings","show my alarms")})Finds(s,want);
foreach(var s in new[]{"google I wanted to hear my running playlist","google can you start the radio","play angry birds","stream my playlist","get me the last song","stop playing with the settings","turn down the offer","open the alarm app"})Leaves(s);
foreach(var s in new[]{"it was a tough day today","I really would not mind","turn on the smart plug","get me a coffee","you are so helpful"})Check(PlainSpeech.Talk(s),"only talk: "+s);
foreach(var s in new[]{"post a status about the nice weather","transfer sixty dollars to Dad","tell Anna the weather is nice","send the recipe to my sister","add the exchange rate to the sheet","confirm the order","reply to the question","choose the right answer","check the answer to question two","turn off the light theme","write down the exchange rate","order coffee on Amazon","open the coffee shop page","show me the vacuum page"})Check(!PlainSpeech.Talk(s),"may be a request: "+s);
foreach(var s in new[]{"I don't think you got that right","could you please confirm the details","that is not what I asked for","I couldn't quite catch what you said","it doesn't really matter to me","you misunderstood my instructions","convert five dollars to yen","what's the time difference between Rome and Tokyo","I want some coffee now","the lights are too bright","start vacuuming","today was a very long day"})Check(PlainSpeech.Talk(s),"only talk: "+s);
foreach(var (s,want) in new[]{("is there an alarm at four","show my alarms"),("tell me everything on my reminder list","show my reminders"),("I want the next song played","next song"),("skip this and go to the next song","next song"),("can my volume be increased","turn the volume up"),("make the volume lower","turn the volume down"),("a volume of 40 is ideal","set the volume to 40"),("shuffle music","resume the music"),("lower the volume 10 percent","turn the volume down by 10"),("turn on some songs by Coldplay","play songs by Coldplay on YouTube")})Finds(s,want);
foreach(var s in new[]{"open the book","play the next episode of Friends","how do I set an alarm sound","open the alarm app","what is the next song","go to the next one","make it lower","move the volume slider","hi Google, this song is too noisy","find the interest rate for my account","turn the music page","increase the size of the speaker icon"})Leaves(s);
foreach(var s in new[]{"click the socket","it was not clear, read it again","get me a screenshot","disable the plugin"})Check(!PlainSpeech.Talk(s),"may be a request: "+s);

Console.WriteLine($"{count-failed} of {count} passed");
return failed==0?0:1;
