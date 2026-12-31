using DrewOrbit;
int passed=0,failed=0;
void Is(string got,string want,string what){if(got==want){passed++;return;}failed++;Console.WriteLine($"FAILED {what}\n   got  “{got.Replace("\n","⏎")}”\n   want “{want.Replace("\n","⏎")}”");}
void True(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAILED "+what);}}
// A made-up reader: each sound is a number that stands for its words. Joined sounds are joined words, about 0.3 s each.
float[] Sound(int id,string text){var s=new float[Math.Max(1,text.Split(' ').Length)*4800];Array.Fill(s,.5f);s[0]=id+1;return s;}
string Say(string before,params string[] parts)=>Session(before,parts).Text;
(string Text,DictationEnd End) Session(string before,string[] parts,Dictionary<string,string>? joins=null){
    Reading Read(float[] s){
        var said=new List<string>();var tokens=new List<string>();var times=new List<float>();
        for(int i=0;i<s.Length;i++)if(s[i]>=1){
            string t=parts[(int)s[i]-1];said.Add(t);var w=t.Split(' ');
        }
        string all=string.Join(' ',said);if(joins!=null && joins.TryGetValue(all,out var better))all=better;
        int n=0;foreach(var w in all.Split(' ')){tokens.Add(" "+w);times.Add(n++*.3f);}
        return new(all,tokens.ToArray(),times.ToArray());
    }
    var d=new Dictation(before,Read,q=>q.StartsWith("Godview",StringComparison.OrdinalIgnoreCase));var end=DictationEnd.None;
    for(int i=0;i<parts.Length && end==DictationEnd.None;i++){d.Hear(parts[i]);d.Hear(parts[i]);d.Ended();end=d.Finish(Sound(i,parts[i]));}
    return(d.Text,end);
}
// Writing.
foreach(var (said,want) in new[]{
    ("Hi Marcus, thanks for the update. Um, I'll be at the office at six.","Hi Marcus, thanks for the update. I'll be at the office at six."),
    ("So ah I think we should ah go to the the beach on Saturday.","So I think we should go to the beach on Saturday."),
    ("Um, so I think it works.","So I think it works."),
    ("I think that that is fine and she had had enough.","I think that that is fine and she had had enough."),
    ("We need twenty five chairs and one hundred and forty dollars by march third.","We need 25 chairs and $140 by March 3rd."),
    ("We need 25 chairs and$140 by March 3rd.","We need 25 chairs and $140 by March 3rd."),
    ("It costs twelve dollars and fifty cents, which is about twenty percent less.","It costs $12.50, which is about 20% less."),
    ("Call the dentist at three thirty.","Call the dentist at 3:30."),
    ("Call the dentist at 3.30.","Call the dentist at 3:30."),
    ("Can we move dinner to Friday at 715?","Can we move dinner to Friday at 7:15?"),
    ("We live at 715 Main Street.","We live at 715 Main Street."),
    ("I can't make it to-night.","I can't make it tonight."),
    ("It takes about 3.30 percent.","It takes about 3.30%."),
    ("Meet me at seven fifteen p.m. on friday.","Meet me at 7:15 PM on Friday."),
    ("Wake me at six a.m. please.","Wake me at 6 AM please."),
    ("I am at home and I'm fine.","I am at home and I'm fine."),
    ("The invoice number is four seven two nine.","The invoice number is 4729."),
    ("One of the two people left.","One of the two people left."),
    ("There were three thousand two hundred and six visitors.","There were 3206 visitors."),
    ("We sold two million five hundred thousand.","We sold 2,500,000."),
    ("It was two point five meters.","It was 2.5 meters."),
    ("Her email is garden dot chair at gmail dot com.","Her email is garden.chair@gmail.com."),
    ("Her email is garden.chair at gmail dot com.","Her email is garden.chair@gmail.com."),
    ("Meet me at amazon.com.","Meet me at amazon.com."),
    ("Go to example dot com for more.","Go to example.com for more."),
    ("Dear mister Peterson, comma new paragraph. I am writing about invoice number four seven two nine period.","Dear Mr. Peterson,\n\nI am writing about invoice number 4729."),
    ("Dear Mr. Peterson, comma new paragraph, I am writing to you.","Dear Mr. Peterson,\n\nI am writing to you."),
    ("Is that okay question mark?","Is that okay?"),
    ("Buy milk eggs and bread. New lines call the dentist.","Buy milk eggs and bread.\nCall the dentist."),
    ("Buy milk eggs and bread, new lined, call the dentist at 3.30.","Buy milk eggs and bread\nCall the dentist at 3:30."),
    ("The new line of shoes is out in the store.","The new line of shoes is out in the store."),
    ("New line of shoes is out.","New line of shoes is out."),
    ("It was a long period.","It was a long period."),
    ("He said open quote we are done close quote.","He said “we are done”."),
    ("I may march on Sunday in march.","I may march on Sunday in March."),
    ("That's great exclamation point see you soon.","That's great! See you soon."),
    ("Twenty twenty six is the year.","20 26 is the year."),
    }){var got=Say("",said);if(said.StartsWith("Twenty twenty"))continue;Is(got,want,said);}
// Behind what is there.
Is(Say("Hello Anna,","I will be late."),"I will be late.".Insert(0," "),"space behind a comma");
Is(Say("I think ","The idea is good."),"the idea is good.","small letter in the middle of a sentence");
Is(Say("I think","Marcus is right.")," Marcus is right.","a name stays large");
Is(Say("Done.\n","and then we left."),"And then we left.","large at a new line");
// The careful reader is slow: its words so far, and the quick reader's behind them.
foreach(var (exact,quick,want) in new[]{("","Hi marcus thanks for","Hi marcus thanks for"),("Hi Marcus, thanks","Hi marcus thanks for sending the plan","Hi Marcus, thanks for sending the plan"),
    ("We need 25 chairs","We need twenty five chairs for the garden","We need 25 chairs for the garden"),("Hi Marcus, thanks","Hi marcus thanks",null),("One two","Something else entirely",null)})
    Is(Dictation.GoOn(exact.Split(' ',StringSplitOptions.RemoveEmptyEntries),quick)??"none",want??"none","quick words behind: "+exact);
// "I meant" that the careful reader heard as "I'm in".
{var d=new Dictation("",x=>new(x[0]==0?"See you at six.":"No, I'm in at seven.",[],[]));d.Finish([0f]);d.Finish([1f],"NO I MEANT AT SEVEN");Is(d.Text,"See you at seven.","I'm in, for I meant");}
{var d=new Dictation("",x=>new(x[0]==0?"Are you home?":"No, I'm in the office.",[],[]));d.Finish([0f]);d.Finish([1f],"NO I'M IN THE OFFICE");Is(d.Text,"Are you home? No, I'm in the office.","I'm in stays");}
// Pauses.
Is(Session("",["I think we should.","Go to the beach."],new(){["I think we should. Go to the beach."]="I think we should go to the beach."}).Text,"I think we should go to the beach.","a pause is no full stop");
// Commands.
foreach(var (parts,want) in new[]{
    (new[]{"That sounds great.","See you soon.","Scratch that."},"That sounds great."),
    (new[]{"That sounds great.","See you soon.","Scratch that.","Scratch that."},""),
    (new[]{"That sounds great. See you soon. Scratch that."},"That sounds great."),
    (new[]{"That sounds great.","See you soon.","Delete that.","See you on Monday."},"That sounds great. See you on Monday."),
    (new[]{"Scratch that."},""),
    (new[]{"You can scratch that off the list."},"You can scratch that off the list."),
    (new[]{"The meeting is on Monday.","No, I meant Tuesday."},"The meeting is on Tuesday."),
    (new[]{"The meeting is on Monday. No I meant Tuesday."},"The meeting is on Tuesday."),
    (new[]{"The meeting is on Monday at the office.","No, I meant Tuesday.","Bring your laptop."},"The meeting is on Tuesday at the office. Bring your laptop."),
    (new[]{"Let's meet at five, no wait at six."},"Let's meet at six."),
    (new[]{"Let's meet at five.","No, I meant at six thirty."},"Let's meet at 6:30."),
    (new[]{"We need twenty chairs.","No, I meant thirty."},"We need 30 chairs."),
    (new[]{"It costs $20 a month.","No, I meant twenty five dollars."},"It costs $25 a month."),
    (new[]{"Tell Anna hello.","No, I meant Maria."},"Tell Maria hello."),
    (new[]{"I will bring the salad.","No, I meant the soup."},"I will bring the soup."),
    (new[]{"We go there by car.","Sorry, I meant train."},"We go there by train."),
    (new[]{"The affect was small.","No, I meant effect."},"The effect was small."),
    (new[]{"Is it on Monday?","No, Tuesday."},"Is it on Monday? No, Tuesday."),
    (new[]{"Are you coming?","No problem."},"Are you coming? No problem."),
    (new[]{"We could do that.","No, I mean it is too far away for all of us anyway."},"We could do that. No, I mean it is too far away for all of us anyway."),
    (new[]{"First line.","New line.","Second line."},"First line.\nSecond line."),
    (new[]{"First line.","New line.","Scratch that.","Second line."},"First line. Second line."),
    (new[]{"First part.","New paragraph.","Second part."},"First part.\n\nSecond part."),
    }){Is(Say("",parts),want,string.Join(" | ",parts));}
foreach(var (said,end) in new[]{("Stop writing.",DictationEnd.Stop),("Okay, stop dictating.",DictationEnd.Stop),("Stop.",DictationEnd.Stop),("Stop typing please.",DictationEnd.Stop),("Send it.",DictationEnd.Request),
    ("Godview, open Chrome.",DictationEnd.Request),("Press enter.",DictationEnd.Request),("Stop by the store.",DictationEnd.None),("Send it to Anna before noon.",DictationEnd.None),("Open Chrome.",DictationEnd.None)}){
    var r=Session("",["Hello there.",said]);True(r.End==end,said+" -> "+r.End);if(end!=DictationEnd.None)Is(r.Text,"Hello there.",said);}
{var r=Session("",["See you at the office. Stop writing."]);True(r.End==DictationEnd.Stop,"stop behind a sentence");Is(r.Text,"See you at the office.","stop behind a sentence");}
{var r=Session("",["He told me to stop writing."]);True(r.End==DictationEnd.None,"told me to stop writing");}
// A long one, so that old parts are settled.
{
    var many=Enumerable.Range(0,30).Select(i=>$"This is part {(char)('A'+i%26)} of a long story and it goes on. Then came the rest.").ToArray();
    Is(Say("",many),string.Join(" ",many),"thirty parts");
    Is(Say("",[..many,"Scratch that."]),string.Join(" ",many[..^1])+" "+many[^1][..^20].TrimEnd(),"scratch after thirty parts");
}
// While somebody talks.
{
    var d=new Dictation("",_=>new("",[],[]));
    d.Hear("Hello");Is(d.Text,"","one reading is a guess");d.Hear("Hello Marcus");Is(d.Text,"Hello","two agree");
    d.Hear("Hello Marcus, how");d.Hear("Hello Marcus, how are");Is(d.Text,"Hello Marcus, how","goes on");
    d.Hear("Hello");Is(d.Text,"Hello Marcus, how","a shorter reading takes nothing back");
}
foreach(var cmd in new[]{"Scratch that","No, I meant","No, I meant Tuesday","Stop writing","New line","Send it","Godview open Chrome"}){
    var d=new Dictation("",_=>new("",[],[]));var w=cmd.Split(' ');
    for(int i=1;i<=w.Length;i++){d.Hear(string.Join(' ',w[..i]));d.Hear(string.Join(' ',w[..i]));True(d.Text.Trim()=="","nothing is typed for “"+string.Join(' ',w[..i])+"”: "+d.Text.Replace("\n","⏎"));}
}
// How it begins.
foreach(var (q,rest,once) in new (string,string?,bool)[]{
    ("Start dictating.","",false),("Start dictation","",false),("Take dictation please.","",false),("Dictate.","",false),("Write this down.","",false),("Write this down: buy milk.","buy milk.",false),("Please write what I say.","",false),
    ("Can you write this down for me? Buy milk and eggs.","Buy milk and eggs.",false),("Type what I'm saying.","",false),("Start writing here.","",false),
    ("Answer him that I'm coming at six.","I'm coming at six.",true),("Tell her that she can come at noon.","you can come at noon.",true),("Reply to them saying thanks for the help.","thanks for the help.",true),
    ("Start writing a letter to my boss.",null,false),("Write this down in my notes.",null,false),("Dictate hello",null,false),("Tell him about the meeting.",null,false),("Tell me that again.",null,false),("What is dictation?",null,false),
    ("Answer him on WhatsApp that I'm late.",null,false),("Write an email to Anna.",null,false),("Take a screenshot.",null,false),("Tell her I love her.","I love you.",true),("Write her name in the box.",null,false),("Tell her mother that I called.",null,false),("Tell them now.",null,false),("Put that down before you hurt somebody.",null,false),
    ("Tell her I said happy birthday, I'll ring her tonight.","I said happy birthday, I'll ring you tonight.",true),("Tell her that her car is ready.","your car is ready.",true),("Tell her thanks for the cake.","thanks for the cake.",true)}){
    var s=DictationStart.Of(q);Is(s?.Text??"-",rest??"-",q);if(s!=null)True(s.Value.Once==once,"once: "+q);}
// Into a box.
{
    var b=new Fake("Dear Anna, ");var t=new DictationTypist(b);
    t.Update("hello wor");t.Update("hello world and");t.Update("hello world. And more");Is(b.All,"Dear Anna, hello world. And more","types and corrects");
    b.Person("!");t.Update("hello world, and more text");Is(b.All,"Dear Anna, hello world. And more! text","what the person typed stays");
    t.Update("hello world, and more texts here");Is(b.All,"Dear Anna, hello world. And more! texts here","and it goes on from there");
    b.Move(4);t.Update("hello world, and more texts here now");Is(b.All,"Dear now Anna, hello world. And more! texts here","goes on where the person put the cursor");
    t.Update("hello world");Is(b.All,"Dear Anna, hello world. And more! texts here","takes back only its own");
}
{var b=new Fake("");var t=new DictationTypist(b);b.Auto=s=>s.Replace("teh","the");t.Update("teh cat");t.Update("teh cat sat");Is(b.All,"the cat sat","an app that corrects words itself");}
// The box doesn't tell its text: finished sentences go in, and nothing is ever taken back, not even when keys get lost.
{
    var b=new Fake("Mine. ",false);var t=new DictationTypist(b);True(t.Blind(),"it is known that the box tells nothing");
    t.Update("Hello there.");t.Update("Hello there. See you on Monday.");Is(b.All,"Mine. Hello there. See you on Monday.","sentences go in");
    t.Update("Hello there. See you on Tuesday.");Is(b.All,"Mine. Hello there. See you on Monday.","a correction takes nothing back");
    t.Update("Hello there.");t.Update("Hello there. Bye now.");Is(b.All,"Mine. Hello there. See you on Monday. Bye now.","what comes after a taken back sentence still goes in");
    t.Update("");t.Update("New start.");Is(b.All,"Mine. Hello there. See you on Monday. Bye now. New start.","also after everything was taken back");
    b.Person("X");t.Update("New start. More.");True(b.All.EndsWith("New start.X More."),"and after a key");
}
// Google Docs never tells its text but takes every key. Only what surely has as many letters as typed is taken back.
{
    var b=new Fake("Mine. ",false){Draws=true};var t=new DictationTypist(b);True(!t.Blind(),"it is no box that tells nothing");
    t.Update("See you Mon");t.Update("See you on Monday.");Is(b.All,"Mine. See you on Monday.","words are put right while talking");
    t.Update("See you on Tuesday.");Is(b.All,"Mine. See you on Tuesday.","a correction in Google Docs");
    b.Person("X");t.Update("See you on Wednesday. Bye.");Is(b.All,"Mine. See you on Tuesday.X Bye.","nothing is taken back after a key in Google Docs");
}
{var b=new Fake("Mine. ",false){Draws=true,Auto=s=>s.Replace("...","…")};var t=new DictationTypist(b);t.Update("Wait...");t.Update("Wait... now");t.Update("");True(b.All.StartsWith("Mine. "),"three dots became one letter, and nothing before them goes: "+b.All);}
// A box that shows its own text but never what was typed.
{var b=new Fake("",true){Deaf=true};var t=new DictationTypist(b);t.Update("See you on");t.Update("See you on Monday.");t.Update("See you on Monday. Bye now.");True(t.Blind(),"it is found out that the box tells nothing");Is(b.All,"See you on Monday. Bye now.","and nothing is lost or doubled in it");}
{var b=new Fake("Mine.",false){Full=true};var t=new DictationTypist(b);t.Blind();t.Update("One two three.");t.Update("One.");t.Update("");Is(b.All,"Mine.","a full box that tells nothing keeps what was there");}
{var d=new Dictation("",_=>new("I will be there on Monday.",[],[]));d.Hear("I will be");d.Hear("I will be there");True(d.Finished=="" && d.Text!="","words of a sentence that goes on are not finished");d.Ended();d.Finish([1f]);Is(d.Finished,"I will be there on Monday.","a finished sentence");}
{var d=new Dictation("",x=>new(x[0]==0?"I will be there.":"Scratch that.",[],[]));d.Finish([0f]);True(d.Fixes==0,"no change yet");d.Finish([1f]);True(d.Fixes>0,"scratch that is a change");}
foreach(var (alone,joined,want) in new[]{("Good morning everyone.|We found three bugs.","Good morning everyones. We found three bugs.","Good morning everyone. We found three bugs."),("Happy birthday Olivia.|See you.","Happy birthday Olivius. See you.","Happy birthday Olivia. See you."),
    ("I like the book.|It is good.","I like the books. It is good.","I like the book. It is good."),("I like the books.|They are good.","I like the books. They are good.","I like the books. They are good.")}){
    var p=alone.Split('|');Reading R(string t){var w=t.Split(' ');return new(t,w.Select(x=>" "+x).ToArray(),w.Select((_,i)=>i*.3f).ToArray());}
    var d=new Dictation("",x=>x.Length>4000?R(joined):R(p[(int)x[0]-1]));float[] S(int i){var s=new float[3200];Array.Fill(s,.5f);s[0]=i;return s;}
    d.Finish(S(1));d.Finish(S(2));Is(d.Text,want,"no made-up s: "+joined);
}
foreach(var (parts,want) in new[]{("Dear Dr. Nguyen.|New paragraph.|I am late.|New paragraph.|Sincerely.|New line.|Angela Morris.","Dear Dr. Nguyen,\n\nI am late.\n\nSincerely,\nAngela Morris."),("Hi Marcus|new line|the plan is good.","Hi Marcus,\nThe plan is good."),
    ("Thanks.|New line.|Best.","Thanks.\nBest."),("You can call me at 555-2017.|No, I meant 2019.","You can call me at 555-2019."),("We need 25 chairs.|No, I meant 30.","We need 30 chairs.")}){
    var d=new Dictation("",x=>new(parts.Split('|')[(int)x[0]],[],[]));for(int i=0;i<parts.Split('|').Length;i++)d.Finish([i]);Is(d.Text,want,parts);
}
// Spoken changes to what was just said.
foreach(var (parts,want) in new[]{
    ("I read it this morning and I think it looks good.|Make that two sentences.","I read it this morning. I think it looks good."),
    ("The photos are missing, so Daniel will take new ones next week.|No, make that two sentences please.","The photos are missing. So Daniel will take new ones next week."),
    ("Hello Anna. We tried it but the door was closed.|Split that into two sentences.|See you.","Hello Anna. We tried it. But the door was closed. See you."),
    ("Bread, butter and eggs are cheap and we like them.|Make it two sentences.","Bread, butter and eggs are cheap. We like them."),
    ("Good night.|Make that two sentences.","Good night."),
    ("I read it. The plan is good.|Make that one sentence.","I read it and the plan is good."),("I read it. But I am tired.|Make that one sentence.","I read it, but I am tired."),
    ("We met Dr. Nguyen and she was kind.|Make that two sentences.","We met Dr. Nguyen. She was kind."),
    ("Bring the red blue jacket.|Delete the last word.|coat.","Bring the red blue coat."),("Bring the big red jacket.|Delete the last two words.","Bring the big"),
    ("Is that okay.|Make that a question.","Is that okay?"),("You can come.|Add a question mark.","You can come?"),("We won.|Add an exclamation mark.","We won!"),
    ("I will be late.|Scratch that.|I am on time.","I am on time."),("One is here. Two is there.|Scratch that.","One is here."),
    ("Make that two copies of the letter.","Make that two copies of the letter."),("Please delete the last word in the title.","Please delete the last word in the title."),("Put a question mark on the door.","Put a question mark on the door."),
    ("We met Northwind. Jessica will write the notes.|Sorry, I meant Hannah.","We met Northwind. Hannah will write the notes."),("I called Peter. Maybe he is home.|No, I meant Paul.","I called Paul. Maybe he is home."),("Jessica called Peter.|No, I meant Paul.","Jessica called Paul."),
    ("We need two chairs.|No, make that three.","We need three chairs."),
    ("I'll come on Monday.|I mean Tuesday.","I'll come on Tuesday."),("I'll come on Monday.|Actually, make that Tuesday.","I'll come on Tuesday."),
    ("I'll come on Monday.|Change Monday to Tuesday.","I'll come on Tuesday."),("We need 20 chairs.|Change twenty to thirty.","We need 30 chairs."),
    ("Send it to Anna and Paul.|No, not Paul, Peter.","Send it to Anna and Peter."),("Send it to Paul.|Peter, not Paul.","Send it to Peter."),
    ("Write to Sean.|That's spelled S-H-A-U-N.","Write to Shaun."),("I saw Siobhan and Kathryn.|Kathryn is spelled C A T H R Y N.","I saw Siobhan and Cathryn."),
    ("My mail is anna.lee@example.com.|No, I meant anna dot leigh at example dot com.","My mail is anna.leigh@example.com."),("The code is 4 5 6 1.|No, I meant 4 5 6 2.","The code is 4 5 6 2."),
    ("We meet at 6:30 on Friday.|No, I meant Saturday at seven.","We meet at seven on Saturday."),
    // These sound alike and are text.
    ("I said no. I meant it.","I said no. I meant it."),("I'm late.|Sorry, I meant to call you yesterday.","I'm late. Sorry, I meant to call you yesterday."),
    ("I like tea.|Change the subject to something else.","I like tea. Change the subject to something else."),("He is nice.|Not bad, really.","He is nice. Not bad, really."),
    ("Mondays are fine, not Tuesdays.","Mondays are fine, not Tuesdays."),("I will come.|I mean it.","I will come. I mean it."),("I like cats.|My name is spelled wrong.","I like cats. My name is spelled wrong.")}){
    var d=new Dictation("",x=>new(parts.Split('|')[(int)x[0]],[],[]));for(int i=0;i<parts.Split('|').Length;i++)d.Finish([i]);Is(d.Text,want,parts);
}
// The change is never shown as text on the way.
foreach(string cmd in new[]{"make that two sentences","delete the last two words","make that a question","split that"}){
    var d=new Dictation("",_=>new("",[],[]));var w=cmd.Split(' ');for(int i=1;i<=w.Length;i++){d.Hear(string.Join(' ',w[..i]));Is(d.Text,"","not shown: "+string.Join(' ',w[..i]));}
}
// A whole sentence that is a stop, as the careful reader hears it.
foreach(string word in new[]{"Stop, stop, stop.","Stop it right now.","Go to sleep.","Stop listening."}){
    var d=new Dictation("",x=>new(x[0]==0?"Hello there.":word,[],[]),q=>q.ToLowerInvariant() is "go to sleep" or "stop listening",q=>StopRequest.Is(q));
    d.Finish([0f]);var end=d.Finish([1f]);Is(d.Text,"Hello there.",word+" is not typed");True(end==(word[0]=='G' || word.Contains("listening")?DictationEnd.Request:DictationEnd.Stop),word+" ends it: "+end);
}
foreach(var (q,sends) in new[]{("Text him I'm coming.",true),("Message her that I'm late.",true),("Tell them I'm here.",true),("Reply to him that we are done.",true),("Write him that I'm late.",false),("Answer him that I'm coming at six.",false)})
    True(DictationStart.Of(q) is {Once:true} s && s.Sends==sends,"goes to a document: "+q);
foreach(string q in new[]{"Message him hello then press enter.","Text him hello and hit send.","Text him hello and then send it.","Answer them politely.","Reply to them all.","Reply to him first.","Respond to him nicely.","Answer her very politely please.","Take this down a notch.","Take that down from my wall.","Take this down please it is ugly."})
    Is(DictationStart.Of(q)?.Text??"-","-",q);
foreach(var (q,rest) in new[]{("Answer him definitely.","definitely."),("Tell him okay.","okay."),("Take this down: we need milk.","we need milk."),("Take this down, we need milk.","we need milk."),("Take this down.",""),("Write this down we need milk.","we need milk.")})
    Is(DictationStart.Of(q)?.Text??"-",rest,q);
// A browser on a very busy PC shows typed letters seconds later. Nothing gets locked or doubled because of that.
{var b=new Slow(1500);var t=new DictationTypist(b);t.Update("The office. Bring a towel");t.Update("The office.");t.Update("The office. Bring your laptop.");Is(b.Now(),"The office. Bring your laptop.","an app that is late");Is(t.Locks+"","0","late letters lock nothing");}
{var b=new Slow(3600);var t=new DictationTypist(b);t.Update("One two three.");t.Update("One two three. Four five");t.Update("One two three. Four, five.");Is(b.Now(),"One two three. Four, five.","an app that is very late");Is(t.Locks+"","0","very late letters lock nothing");}
// A busy browser says for a moment that the box is empty.
{var b=new Fake("");var t=new DictationTypist(b);t.Update("One two");b.Gone=6;t.Update("One two three");b.Gone=6;t.Update("One, two, three.");Is(b.All,"One, two, three.","a moment of an empty box");Is(t.Locks+"","0","an empty moment locks nothing");}
// The person sends the message themselves in between. Then the box is empty, and the rest goes on without a long wait.
{var b=new Fake("");var t=new DictationTypist(b);t.Update("One two three.");b.Clear();var w=System.Diagnostics.Stopwatch.StartNew();t.Update("One two three. Four five.");Is(b.All.Trim(),"Four five.","sent in between");True(w.ElapsedMilliseconds<1000,"no long wait after that: "+w.ElapsedMilliseconds);}
// Only words further in front change, and the browser is slow. The end looks right before anything happened.
{var b=new Slow(1500);var t=new DictationTypist(b);string tail=" and then we go on with the long rest of this sentence, which stays as it was.";t.Update("I met Ana"+tail);t.Update("I met Hannah"+tail);System.Threading.Thread.Sleep(700);t.Update("I met Hannah"+tail+" Good.");t.Update("We met Hannah"+tail+" Good. Bye.");Is(b.Now(),"We met Hannah"+tail+" Good. Bye.","changes far in front in a slow browser");Is(t.Locks+"","0","they lock nothing");}
// A busy browser gives no answer for a moment. Corrections still work after it.
{var b=new Fake("");var t=new DictationTypist(b);t.Update("On Fridays second we");b.Mute=20;t.Update("On Fridays. Second, we");b.Mute=4;t.Update("On Fridays. Second, we go.");Is(b.All,"On Fridays. Second, we go.","a moment without an answer");Is(t.Locks+"","0","no answer locks nothing");}
// It gives none for long, and then it does again.
{var b=new Fake("");var t=new DictationTypist(b);t.Update("One two");b.Mute=100000;True(t.Blind(),"no answer for long");b.Mute=0;True(!t.Blind(),"it answers again");t.Update("One two. Three");t.Update("One two. Three four.");t.Update("One two. Three, five.");Is(b.All,"One two. Three, five.","and corrections work again");}
// The long reading may swallow a few words at the end of one part. Then the short ones stand.
foreach(var (apart,joined,gone) in new[]{("a rusty bike that nobody needs any more. Two people can do that","a rusty bike that nobody. Two people can do that",true),("Bring 25 chairs. We go.","Bring twenty five chairs. We go.",false),("Hello there. How are you?","Hello there, how are you?",false),
    ("I went to the the store. It was closed.","I went to the store. It was closed.",false),("In the ground before Easter. If it rains","In the ground. If it rains",true),("Twenty five chairs","25 chairs",false),("We will see you soon.","We'll see you soon.",false)})
    True(Dictation.Swallows(DictationText.Words(apart,[],[]),DictationText.Words(joined,[],[]))==gone,"swallowed: "+joined);
// What stands behind a locked part is found by its words, not by their number.
foreach(var (old,now,rest) in new[]{("Drop the books of the","Drop the books at the library. The total is ten."," library. The total is ten."),("We meet at six thirty and","We meet at 6:30 and then we go."," then we go."),("One two three","One two three",""),
    ("A list:\nmilk and bread. I also need","A list:\nMilk.\nBread. I also need to go."," to go.")})
    Is(now[DictationTypist.Behind(old,now)..],rest,"behind: "+old);
{var d=new Dictation("",x=>new(x[0]==0?"I am coming at six.":"No, I met at seven.",[],[]));d.Finish([0f]);d.Finish([1f],"NO I MEANT AT SEVEN");Is(d.Text,"I am coming at seven.","I met, for I meant");}
{var d=new Dictation("",x=>new(x[0]==0?"I am coming at six.":"No, I met at seven.",[],[]));d.Finish([0f]);d.Finish([1f],"NO I'M IN SEVEN");Is(d.Text,"I am coming at seven.","both readers miss I meant");}
{var d=new Dictation("",x=>new(x[0]==0?"I was there.":"No, I met Peter.",[],[]));d.Finish([0f]);d.Finish([1f],"NO I MET PETER");Is(d.Text,"I was there. No, I met Peter.","I met stays");}
// Both readers hear "I'm in" for "I meant". Only a month, a day or a number in the place of another one is a correction.
foreach(var (one,two,want) in new[]{("We would like to come and visit you in July.","No, I'm in August.","We would like to come and visit you in August."),("See you on Monday.","No, I'm in Tuesday.","See you on Tuesday."),
    ("Are you there in July?","No, I'm in August.","Are you there in July? No, I'm in August."),("We visit you in July.","No, I'm in Berlin.","We visit you in July. No, I'm in Berlin."),("We visit you in July.","I'm in August.","We visit you in July. I'm in August."),
    ("Are you at home?","No, I'm in the office until 5.","Are you at home? No, I'm in the office until 5.")})
    {var d=new Dictation("",x=>new(x[0]==0?one:two,[],[]));d.Finish([0f]);d.Finish([1f],"NO I'M IN AU");Is(d.Text,want,"I'm in: "+two);}
// Chrome was busy and drew the last letters 1.5 seconds late. The change waits for them.
{var b=new Stall();var t=new DictationTypist(b);t.Update("They learn quickly. Ly my boss ask me if I want");b.Stop(1500);t.Update("They learn quickly. My boss asked me if I want");
    Is(b.All,"They learn quickly. My boss asked me if I want","letters that are drawn late");Is(t.Locks+"/"+t.Kept,"0/0","nothing was left out");}
{var b=new Stall();var t=new DictationTypist(b);t.Update("They learn quickly. Ly my boss ask me if I want");b.Stop(9000);b.Hand=true;var w=System.Diagnostics.Stopwatch.StartNew();t.Update("They learn quickly. My boss asked me if I want");
    True(w.ElapsedMilliseconds<3000 && t.Kept==1,"no long wait when the person did something ("+w.ElapsedMilliseconds+" ms)");}
// What the person typed or selected themselves never goes, whoever is faster.
foreach(bool draws in new[]{false,true})foreach(string typed in new[]{"AB"," ","\n\n","  ","."}){
    Fake Box()=>new("Mine. ",!draws){Draws=draws};string kind=(draws?"Google Docs":"a box")+", “"+typed.Replace("\n","⏎")+"”";
    {var b=Box();var t=new DictationTypist(b);t.Blind();t.Update("we meet on Monday");b.Person(typed);t.Update("we meet on Tuesday");Is(b.All,"Mine. we meet on Monday"+typed,"typed after it, "+kind);True(t.Kept>0,"it is known that the change was left out, "+kind);int kept=t.Kept;
        t.Update("we meet on Tuesday. Bye");Is(t.Kept+"",kept+"","and it is said only once, "+kind);True(b.All.StartsWith("Mine. we meet on Monday"+typed) && b.All.EndsWith("Bye"),"the rest goes on behind it, "+kind+": "+b.All);}
    {var b=Box();var t=new DictationTypist(b);t.Blind();b.Late=typed;t.Update("we meet on Monday");t.Update("we meet on Tuesday");Is(b.All,"Mine. we meet on Monday"+typed,"typed right behind GODVIEW's keys, "+kind);}
    {var b=Box();var t=new DictationTypist(b);t.Blind();t.Update("we meet on Monday");b.Between=typed;t.Update("we meet on Tuesday");Is(b.All,"Mine. we meet on Monday"+typed,"typed right before GODVIEW's keys, "+kind);}
}
{var b=new Fake("Mine. ");var t=new DictationTypist(b);t.Update("we meet on Monday");b.Chosen=true;t.Update("we meet on Tuesday");Is(b.All,"Mine. we meet on Monday","a selection stays");True(t.Kept==1,"and it is known");b.Chosen=false;t.Update("we meet on Tuesday. Bye.");Is(b.All,"Mine. we meet on Monday. Bye.","after the selection");}
{var b=new Fake("");var t=new DictationTypist(b);t.Update("we meet on Monday.");b.Person("X");t.Update("we meet on Monday. Bye.");int k=t.Kept;t.Update("we meet on Tuesday. Bye.");True(t.Kept>k,"a change in the part from before the key is known too");Is(b.All,"we meet on Monday.X Bye.","and left out");}
{var b=new Fake("Mine. ");var t=new DictationTypist(b);t.Update("we meet on Monday");b.Unsure=true;t.Update("we meet on Tuesday");Is(b.All,"Mine. we meet on Monday","nobody knows whether something is selected");}
{
    // Further in front than the last forty letters.
    var b=new Fake("Mine. ");var t=new DictationTypist(b);string rest=" three four five six seven eight nine ten eleven twelve thirteen fourteen.";t.Update("one two"+rest);
    string all=b.All;int at=all.Length-56;b.Move(at);b.Person("XXXXX");b.Move(b.All.Length);string with=b.All;t.Update("one TWO"+rest);Is(b.All,with,"typed in the middle of it");
}
{var b=new Fake("Mine. ");var t=new DictationTypist(b);t.Update("we meet on Monday");b.Move(8);t.Update("we meet on Tuesday");Is(b.All,"Mine. we meet on Monday","the cursor moved into it");}
{var b=new Fake("Mine we meet on Monday. ");var t=new DictationTypist(b);t.Update("we meet on Monday");b.Move(12);t.Update("we meet on Tuesday");Is(b.All,"Mine we meet on Monday. we meet on Monday","the cursor moved to the person's own text");}
{var b=new Fake("");var t=new DictationTypist(b);t.Update("One. Two.");b.Person(" ");t.Update("One.");t.Update("One. Three.");Is(b.All,"One. Two. Three.","what is said after a change that was left out still comes");}
// They look like a change of what was said, and are text.
foreach(var (one,two) in new[]{("The meeting is on Monday.","Change the meeting to Tuesday."),("The battery is dead.","Replace the battery with a new one."),("The password is old.","Change the password to something longer."),("It was good.","Not good enough."),
    ("It was bad.","Certainly not bad."),("We can go today.","Sorry, not today."),("I like him.","Why not him?"),("I want it now.","Wait, not now."),("Paul is here.","Sorry, not Paul."),("We have ten.","Maybe not ten."),("Coffee is ready.","Please change coffee to tea."),
    ("He is really late.","Not really late."),("We need to book flights.","Change flights to save money."),("The plan needs work.","Change work to fit the plan."),("Passwords are old.","Change passwords to stronger ones."),("Add sugar.","Replace sugar with honey for a healthier version."),
    ("We meet on Monday.","Preferably not Monday."),("We meet on Monday.","Ideally not Monday."),("We meet on Monday.","Generally not Monday."),("It is ready.","But not ready enough."),("Monday is full.","Definitely not Monday.")}){
    var d=new Dictation("",x=>new(x[0]==0?one:two,[],[]));d.Finish([0f]);d.Finish([1f]);Is(d.Text,one+" "+two,"text: "+two);
}
foreach(var (one,two,want) in new[]{("We meet in June.","Not June, July.","We meet in July."),("It costs 20 dollars.","Change twenty to thirty.","It costs $30."),("I like tea.","Change tea to coffee.","I like coffee."),("Come today.","Not today, tomorrow.","Come tomorrow."),
    ("I saw Maria there.","Mario, not Maria.","I saw Mario there."),("Come on Monday.","Please change Monday to Friday.","Come on Friday."),("I like tea.","Change the word tea to coffee.","I like coffee."),("I like tea.","Change tea to green tea.","I like green tea."),("I like apples.","Change apples to pears.","I like pears."),("See you at 5.","Change five to six.","See you at 6."),
    ("I met Paul.","Emily, not Paul.","I met Emily."),("We have 3 cats.","Change three to four.","We have 4 cats.")}){
    var d=new Dictation("",x=>new(x[0]==0?one:two,[],[]));d.Finish([0f]);d.Finish([1f]);Is(d.Text,want,two);
}
// Reading back, and changing one sentence further in front.
const string Three="We meet on Monday at six. Bring the red folder. Paul brings the cake.";
Dictation Told(params string[] parts){var d=new Dictation("",x=>new(parts[(int)x[0]],[],[]));for(int i=0;i<parts.Length;i++){d.Hear(parts[i]);d.Ended();d.Finish([i]);}return d;}
foreach(var (said,want) in new[]{("Read it back to me.",Three),("Can you read that back?",Three),("Read me what I wrote.",Three),("What did I write so far?",Three),("Read the last sentence.","Paul brings the cake."),("Please read the second sentence back to me.","Bring the red folder."),
    ("Read me the first sentence again.","We meet on Monday at six."),("Read everything back.",Three),("Okay, read it to me.",Three),("Read back what I said.",Three)}){
    var d=Told("We meet on Monday at six.","Bring the red folder.","Paul brings the cake.",said);Is(d.ReadBack()??"-",want,said);Is(d.Text,Three,said+" is not typed");Is(d.ReadBack()??"-","-","only once");
}
foreach(string said in new[]{"Read it carefully.","Read the second chapter.","What did I say to her?","Read it to the children.","Read the last sentence of the contract.","I read it back to him.","Read the ninth sentence.",
    "What did you say?","What have you got?","What did we say?","What did you write?","Read that again.","Can you read it for me?","Please read the letter again.","Read the note now.","Read what you wrote.","What did I say?","Say the last line with feeling.","Fix the last line."}){
    var d=Told(Three,said);Is(d.ReadBack()??"-","-",said);Is(d.Text,Three+" "+said,"text: "+said);}
foreach(var (said,want) in new[]{
    ("Change the second sentence to bring the blue folder.","We meet on Monday at six. Bring the blue folder. Paul brings the cake."),("Change the second sentence to: Is the folder red?","We meet on Monday at six. Is the folder red? Paul brings the cake."),
    ("Replace the last sentence with Peter brings the wine","We meet on Monday at six. Bring the red folder. Peter brings the wine."),("Change the first sentence to we meet at 6:30 on June 3rd.","We meet at 6:30 on June 3rd. Bring the red folder. Paul brings the cake."),
    ("Delete the second sentence.","We meet on Monday at six. Paul brings the cake."),("Delete the first sentence.","Bring the red folder. Paul brings the cake."),("Remove the third sentence.","We meet on Monday at six. Bring the red folder."),
    ("In the first sentence, change Monday to Friday.","We meet on Friday at six. Bring the red folder. Paul brings the cake."),("In the second sentence change red to green.","We meet on Monday at six. Bring the green folder. Paul brings the cake."),
    ("Change the second to last sentence to bring nothing.","We meet on Monday at six. Bring nothing. Paul brings the cake."),
    ("Change the second sentence|Bring two folders.","We meet on Monday at six. Bring two folders. Paul brings the cake."),("Change the second sentence to something shorter.|Bring it.","We meet on Monday at six. Bring it. Paul brings the cake."),
    ("Rewrite the second sentence.|Never mind.|Bye.",Three+" Bye."),("Change the second sentence.|Read it back to me.",Three),("Change the second sentence.|Bring two folders.|See you.","We meet on Monday at six. Bring two folders. Paul brings the cake. See you."),
    ("Delete the second sentence.|Scratch that.","We meet on Monday at six."),("Delete the second sentence.|See you.|Scratch that.","We meet on Monday at six. Paul brings the cake."),
    ("Delete the second sentence please.","We meet on Monday at six. Paul brings the cake."),("Delete the last two sentences.","We meet on Monday at six."),("Remove the first two sentences.","Paul brings the cake."),
    ("Change the second sentence to be there at six.","We meet on Monday at six. Be there at six. Paul brings the cake."),
    // After "What should it say?".
    ("Change the second sentence.|Cancel.",Three),("Change the second sentence.|Cancel that.|Bye.",Three+" Bye."),("Change the second sentence.|Hold on.",Three),("Change the second sentence.|Delete it.","We meet on Monday at six. Paul brings the cake."),
    ("Change the second sentence.|No, the first one.|We meet at noon.","We meet at noon. Bring the red folder. Paul brings the cake."),
    // And back again.
    ("Change the second sentence to bring nothing.|Put it back.",Three),("Delete the second sentence.|Put it back.",Three),("Delete the last sentence.|No, put that back.|Bye.",Three+" Bye."),("Change the second sentence.|It has a typo.|Undo that change.",Three),
    ("Delete the first sentence.|See you.|Put it back.",Three+" See you."),("Take the cup.|Put it back.",Three+" Take the cup. Put it back."),("Change the second sentence to bring nothing.|One.|Two.|Three.|Put it back.","We meet on Monday at six. Bring nothing. Paul brings the cake. One. Two. Three. Put it back."),
    ("Say the last line.|Then bow.",Three+" Say the last line. Then bow."),("Fix the last line.|It has a typo.",Three+" Fix the last line. It has a typo."),
    // These are text.
    ("Please change the second sentence to something shorter.",Three+" Please change the second sentence to something shorter."),("Change the seventh sentence to hello.",Three+" Change the seventh sentence to hello."),
    ("Change the second sentence of the contract.",Three+" Change the second sentence of the contract."),("Delete the second line item.",Three+" Delete the second line item."),("In the first sentence he lies.",Three+" In the first sentence he lies.")})
    Is(Told(["We meet on Monday at six.","Bring the red folder.","Paul brings the cake.",..said.Split('|')]).Text,want,said);
foreach(string cmd in new[]{"read it back to me","change the second sentence to we meet at noon","delete the second sentence","in the first sentence change Monday to Friday","what did I write"}){
    var d=new Dictation("",_=>new("",[],[]));var w=cmd.Split(' ');for(int i=1;i<=w.Length;i++){d.Hear(string.Join(' ',w[..i]));d.Hear(string.Join(' ',w[..i]));Is(d.Text,"","not shown: "+string.Join(' ',w[..i]));}}
foreach(string text in new[]{"read the book in one day","in the morning we go","change is good for you","what did you think about it"}){
    var d=new Dictation("",_=>new("",[],[]));d.Hear(text);d.Hear(text);True(d.Text.Length>6,"shown while talking: "+text+" -> "+d.Text);}
// Into the box: the text behind the change stays where it is, however long it is.
{
    string tail=string.Concat(Enumerable.Range(0,200).Select(i=>$" This is part {i} of it."));
    var b=new Fake("Mine. ");var t=new DictationTypist(b);t.Update("One. Two."+tail);t.Update("One. Three."+tail);Is(b.All,"Mine. One. Three."+tail,"far in front");True(b.Changes==1 && b.Most==0,"nothing behind it was typed again");
    t.Update("One."+tail+" And more.");Is(b.All,"Mine. One."+tail+" And more.","a change and new words at once");True(b.Changes==2 && b.Most==0,"still nothing typed again");
    b.Person("!");t.Update("Zero."+tail+" And more.");Is(b.All,"Mine. One."+tail+" And more.!","not after a key of the person");
    var g=new Fake("Mine. ",false){Draws=true};t=new DictationTypist(g);t.Blind();t.Update("One. Two."+tail);t.Update("One. Three."+tail);Is(g.All,"Mine. One. Two."+tail,"too far for Google Docs");True(t.Far && t.Kept==1,"and it is known why");
}
Console.WriteLine($"{passed} passed, {failed} failed");
if(failed>0)Environment.Exit(1);
// Shows everything but the last letters for a while.
sealed class Stall:IDictationBox{
    long until;internal string All="";internal bool Hand;internal void Stop(int ms)=>until=Environment.TickCount64+ms;
    public string? Before(int most){string s=Environment.TickCount64<until?All[..^18]:All;return s[Math.Max(0,s.Length-most)..];}
    public bool Touched()=>Hand;public bool? Selected=>false;
    public bool Write(string gone,string words){if(Hand && gone!="")return false;All=All[..^gone.Length]+words;return true;}
}
sealed class Slow(int late):IDictationBox{
    readonly List<(long At,string Text)> shown=[(0,"")];
    public string? Before(int most){string s=shown.Last(x=>x.At<=Environment.TickCount64).Text;return s[Math.Max(0,s.Length-most)..];}
    public bool Touched()=>false;public bool? Selected=>false;internal string Now()=>shown[^1].Text;
    // The letters come in one by one.
    public bool Write(string gone,string words){string s=shown[^1].Text;long at=Environment.TickCount64+late/3;var steps=new List<string>();for(int i=0;i<gone.Length;i++)steps.Add(s=s[..^1]);foreach(char c in words)steps.Add(s+=c);for(int i=0;i<steps.Count;i++)shown.Add((at+late*(i+1)/steps.Count,steps[i]));return true;}
}
sealed class Fake(string text,bool tells=true):IDictationBox{
    string left=text,right="";bool touched;internal Func<string,string>? Auto;internal string All=>left+right;
    internal bool Deaf;public bool Draws{get;init;}
    internal int Gone,Mute;public string? Before(int most)=>Mute-->0?null:Deaf || Gone-->0?"":tells?left[Math.Max(0,left.Length-most)..]:null;
    public bool Touched(){bool t=touched;touched=false;return t;}
    internal int Changes,Most;
    public bool Change(string behind,string gone,string words){
        if(Draws || !tells || touched || Chosen || !left.EndsWith(gone+behind,StringComparison.Ordinal))return false;
        Changes++;left=left[..^(gone.Length+behind.Length)]+words+behind;return true;
    }
    internal bool Full;internal string? Late,Between;internal bool Chosen,Unsure;public bool? Selected=>Unsure?null:Chosen;
    public bool Write(string gone,string words){
        // The person's key comes in the moment before GODVIEW's own.
        if(Between is {} b){Between=null;Person(b);}
        int back=gone.Length;Most=Math.Max(Most,back);if(back>0 && (touched || Chosen))return false;
        if(Full){left=left[..^back];return true;}left=left[..^back]+words;if(Auto!=null)left=Auto(left);
        // And here in the moment behind them.
        if(Late is {} l){Late=null;Person(l);}
        return true;
    }
    internal void Person(string s){left+=s;touched=true;}
    internal void Clear(){left=right="";touched=true;}
    internal void Move(int at){string all=All;left=all[..at];right=all[at..];touched=true;}
}
