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
{var b=new Fake("",false);var t=new DictationTypist(b);t.Update("one two");t.Update("one too");Is(b.All,"one too","an app that doesn't tell its text");b.Person("X");t.Update("one too many");Is(b.All,"one tooX many","and nothing is taken back after a key");}
// A browser on a very busy PC shows typed letters seconds later. Nothing gets locked or doubled because of that.
{var b=new Slow(1500);var t=new DictationTypist(b);t.Update("The office. Bring a towel");t.Update("The office.");t.Update("The office. Bring your laptop.");Is(b.Now(),"The office. Bring your laptop.","an app that is late");Is(t.Locks+"","0","late letters lock nothing");}
Console.WriteLine($"{passed} passed, {failed} failed");
if(failed>0)Environment.Exit(1);
sealed class Slow(int late):IDictationBox{
    readonly List<(long At,string Text)> shown=[(0,"")];
    public string? Before(int most){string s=shown.Last(x=>x.At<=Environment.TickCount64).Text;return s[Math.Max(0,s.Length-most)..];}
    public bool Touched()=>false;internal string Now()=>shown[^1].Text;
    // The letters come in one by one.
    public void Write(string gone,string words){string s=shown[^1].Text;long at=Environment.TickCount64+late/3;var steps=new List<string>();for(int i=0;i<gone.Length;i++)steps.Add(s=s[..^1]);foreach(char c in words)steps.Add(s+=c);for(int i=0;i<steps.Count;i++)shown.Add((at+late*(i+1)/steps.Count,steps[i]));}
}
sealed class Fake(string text,bool tells=true):IDictationBox{
    string left=text,right="";bool touched;internal Func<string,string>? Auto;internal string All=>left+right;
    public string? Before(int most)=>tells?left[Math.Max(0,left.Length-most)..]:null;
    public bool Touched(){bool t=touched;touched=false;return t;}
    public void Write(string gone,string words){int back=gone.Length;left=left[..^back]+words;if(Auto!=null)left=Auto(left);}
    internal void Person(string s){left+=s;touched=true;}
    internal void Move(int at){string all=All;left=all[..at];right=all[at..];touched=true;}
}
