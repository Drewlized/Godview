using System.Drawing;
using System.Text.Json;
using System.Text.Json.Nodes;
using DrewOrbit;

// "--serve" lets ask.cjs put the made-up screens through Godview's own code: one JSON line in, one out.
if(args.Contains("--serve")){
    ScreenNotes? notes=null;Rectangle asked=default;JsonNode c=null!;string q="";
    while(Console.ReadLine() is string line){
        var input=JsonNode.Parse(line)!;
        ScreenQuestion.Step? step;
        if(input["case"] is {} fresh){
            c=fresh;q=(string)c["ask"]!;
            notes=Load(c);
            var sort=ScreenQuestion.About(q);
            if(sort==ScreenQuestion.Sort.No){Out(new JsonObject{["do"]="other",["why"]="not about the screen"});continue;}
            step=ScreenQuestion.First(notes,q,new Point((int)c["mouse"]![0]!,(int)c["mouse"]![1]!),null,new DateTime(2026,12,30));
        }else{
            bool picture=(bool)input["picture"]!;
            var reply=ScreenQuestion.Read((string)input["text"]!,picture);
            if(reply==null){Out(new JsonObject{["do"]="broken"});continue;}
            step=picture?null:ScreenQuestion.Second(notes!,q,reply);
            if(step==null){
                if(ScreenQuestion.Leaves(q,reply,false)){Out(new JsonObject{["do"]="other"});continue;}
                var place=reply.Unseen?null:!asked.IsEmpty?(Box:asked,Label:"",Sure:true):picture?null:notes!.Place(reply.Text);
                Out(new JsonObject{["do"]=reply.End==ScreenQuestion.End.Other?"other":"done",["text"]=reply.Text,["unseen"]=reply.Unseen,["about"]=place is {} p?Box(p.Box):null});
                continue;
            }
        }
        asked=step is ScreenQuestion.Ask now?now.About:default;
        Out(step switch{
            ScreenQuestion.Say s=>new JsonObject{["do"]="done",["text"]=s.Text,["about"]=Box(s.About),["model"]=false},
            ScreenQuestion.Ask a=>new JsonObject{["do"]="ask",["system"]=a.System,["prompt"]=a.Prompt,["grammar"]=a.Grammar,["crop"]=a.Crop is {} r?Box(r):null},
            _=>throw new InvalidOperationException()});
    }
    return 0;
}
static JsonArray Box(Rectangle r)=>new(r.Left,r.Top,r.Right,r.Bottom);
static void Out(JsonObject o){Console.WriteLine(o.ToJsonString());Console.Out.Flush();}
static Rectangle R(JsonNode b)=>Rectangle.FromLTRB((int)b[0]!,(int)b[1]!,(int)b[2]!,(int)b[3]!);
static ScreenNotes Load(JsonNode c){
    var words=c["words"]!.AsArray().Select(x=>new ScreenNotes.Word((string)x!["text"]!,R(x["box"]!))).ToArray();
    var (controls,places)=ScreenSecrets.Hide(c["controls"]!.AsArray().Select(x=>new ScreenNotes.Control((string)x!["role"]!,(string)x["name"]!,(string)x["value"]!,(string)x["help"]!,(bool)x["secret"]!,(bool?)x["toggle"],(bool)x["selected"]!,R(x["box"]!),(bool?)x["dialog"]??(string)x["role"]! =="Window")).ToArray(),words);
    return ScreenNotes.Build((string)c["title"]!,new Rectangle(0,0,(int)c["width"]!,(int)c["height"]!),controls,words.Where(w=>!places.Any(p=>p.IntersectsWith(w.Box))));
}

if(args.Length==2 && args[0]=="--show"){
    foreach(var line in File.ReadLines(args[1])){var c=JsonNode.Parse(line)!;Console.WriteLine($"== {c["id"]} {ScreenQuestion.About((string)c["ask"]!)} {c["ask"]}\n{Load(c).Text((string)c["ask"]!)}{ScreenFacts.For(Load(c),(string)c["ask"]!)}");}
    return 0;
}

// Without arguments: the rules themselves, without a model.
int passed=0,failed=0;
void Is(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAILED "+what);}}
ScreenNotes.Control C(string kind,string name,int x,int y,int w=120,int h=24,string value="",bool secret=false,bool? on=null,bool selected=false,bool dialog=false,string help="")=>new(kind,name,value,help,secret,on,selected,new(x,y,w,h),dialog);
ScreenNotes Notes(params ScreenNotes.Control[] c)=>ScreenNotes.Build("Test",new(0,0,1000,800),c,[]);

foreach(var q in new[]{"what does this error mean?","which of these is cheaper?","what's this button?","read me that","can you read this to me","explain this error","where do I click to change my password?"})
    Is(ScreenQuestion.About(q)!=ScreenQuestion.Sort.No,"a screen question: "+q);
foreach(var q in new[]{"open chrome","can you close this","click this","what time is it","how much battery do I have","could you delete that file","what did you just do","turn it off","play this","move this to the left","send it","search for red shoes","who are you","tell me a joke"})
    Is(ScreenQuestion.About(q)==ScreenQuestion.Sort.No,"left to the rest: "+q);
foreach(var q in new[]{"do that again","do this for all of them","when you're done, close this tab","have this window closed","what does this say, then close it","read this and close it","when this is finished, tell me","do the same here","what is 15 times 12","have that email deleted","explain this and send it to Ana","have the tabs on this page closed","does this page have a next button? click it","what is this. close it","is this open? if not open it","how do I save this? do it"})
    Is(ScreenQuestion.About(q)==ScreenQuestion.Sort.No,"a request, not a question: "+q);
foreach(var q in new[]{"do these come in black?","have they answered this message?","when is this due?","when does this offer end?","how do I select this and copy it?","what happens if I press this and close it?","where do I click to open this and save it?","do these shoes fit wide feet, and what do they cost?","has this been paid?","what does this button do?","do I have to sign this?","have these prices changed?","have you seen this error?","which is bigger, 5 x 7 or 8 x 10 on this page?","is this open? and until when?"})
    Is(ScreenQuestion.About(q)==ScreenQuestion.Sort.Yes,"still a question: "+q);
foreach(var (q,raw,leaves) in new[]{("what does this mean?","other|",true),("what's the weather tomorrow?","none|I can’t see the weather",true),("how do I bake bread?","none|I can’t see that",true),("who sent this email?","none|I can’t see who",false),("when is dinner?","answer|At seven.",false)})
    Is(ScreenQuestion.Leaves(q,ScreenQuestion.Read(raw)!,false)==leaves,"goes the ordinary way: "+leaves+" "+q);
foreach(var q in new[]{"and the other one?","what about the blue one?","why?","and in euros?","are you sure?"})Is(ScreenQuestion.FollowUp(q),"follow-up: "+q);
foreach(var q in new[]{"close the other one","click it","do the same with Word","and Spotify","what about Word?","where is it?","what did you just do?","which screen is it on?","open the second one"})Is(!ScreenQuestion.FollowUp(q),"no follow-up: "+q);

Is(ScreenQuestion.First(Notes(C("Text","Some words here",50,200)),"who wrote Hamlet?",null) is ScreenQuestion.Ask{Grammar:var plain} && plain.Contains("\"none|\"") && !plain.Contains("look|") && !plain.Contains("can’t see"),"a general question stops at the first word");
Is(ScreenQuestion.First(Notes(C("Text","Some words here",50,200)),"who wrote this?",null) is ScreenQuestion.Ask{Grammar:var here} && here.Contains("can’t see"),"a question about the window says what is missing");
var secret=ScreenNotes.Build("Test",new(0,0,1000,800),[C("Edit","Password",50,100,300,30,value:"tulip",secret:true)],[new("tulip",new(60,105,60,18)),new("Welcome",new(50,200,90,20))]);
Is(!secret.Text().Contains("tulip"),"a password is never in the text");Is(secret.Text().Contains("hidden")&&secret.Text().Contains("Welcome"),"but the rest is, and it says that something was left out");
var black=ScreenNotes.Build("Test",new(0,0,1000,800),[C("Text","Bank balance",500,300)],[new("4,211.90",new(510,340,80,20))],[new(480,280,400,300)]);
Is(!black.Text().Contains("Bank")&&!black.Text().Contains("4,211"),"nothing from a protected area");
Is(Notes(C("Button","Close",950,2,44,30),C("Text","Hello there",50,100)).Pieces.Count()==1,"frame buttons are left out");
Is(Notes(C("Button","Wi-Fi",400,100,40,20,on:false),C("Text","Wi-Fi",50,100,40,20)).Text().Contains("Wi-Fi: off"),"a switch says how it is set");

var box=Notes(C("Window","Oops",300,200,400,200,dialog:true),C("Text","The disk is full.",320,240,200,24),C("Button","OK",320,340,80,30),C("Text","Behind words are here",50,60,200,24));
Is(box.Text().IndexOf("The disk")<box.Text().IndexOf("Behind words"),"a message box comes first");
Is(ScreenQuestion.First(box,"read me this error",null) is ScreenQuestion.Say{Text:"The disk is full."},"a message is read without a model");
Is(ScreenQuestion.First(box,"what does this error mean?",null) is ScreenQuestion.Ask{Crop:null},"an error is answered from text");
var bare=Notes(C("Button","",100,100,40,40),C("Text","Some words here",50,200),C("Button","Save",200,100,60,40));
Is(ScreenQuestion.First(bare,"what's this button?",new(120,120)) is ScreenQuestion.Ask{Crop:{Width:<300,Height:<300}},"a button without a name gets a small picture");
Is(ScreenQuestion.First(bare,"what's this button?",new(230,120)) is ScreenQuestion.Ask{Crop:null,Label:"Save"} named && !named.Grammar.Contains("look"),"a button with a name does not");
Is(ScreenQuestion.First(Notes(),"what's here?",null) is ScreenQuestion.Ask{Crop:not null},"a window without text gets a picture");

foreach(var (a,b) in new[]{("$9.50","$10.00"),("920 KB","1.4 GB"),("3 h 55 min","4 h"),("9 hours","17 hours"),("2 November 2026","19 December 2026"),("08:45","09:20"),("1.38 kg","1.62 kg"),("800 g","1.2 kg"),("4.2 stars","4.7 stars"),("1,204","1,951"),("9:30 am","1:15 pm"),("6 January","11 January")})
    Is(ScreenFacts.Read(a) is {} x && ScreenFacts.Read(b) is {} y && x.Kind==y.Kind && x.Amount<y.Amount,$"{a} is less than {b}");
Is(ScreenFacts.Read("$10 per month")!.Value.Kind!=ScreenFacts.Read("$96 per year")!.Value.Kind,"a month is not compared with a year");
Is(ScreenFacts.Read("$5 to $9")==null && ScreenFacts.Read("Room 12 is free")==null && ScreenFacts.Read("")==null,"unclear amounts are not compared");
var shop=Notes(C("Text","Brook",50,100),C("Text","Fern",300,100),C("Text","$34.90",50,150),C("Text","$29.50",300,150));
Is(ScreenFacts.For(shop,"which is cheaper?").Contains("lowest is Fern"),"the cheaper one is worked out");Is(ScreenFacts.For(shop,"what is this?")=="","only when comparing");
Is(ScreenFacts.For(Notes(C("Text","Brook",50,100),C("Text","Fern",300,100)),"which is cheaper?").Contains("no prices"),"says when there are no prices");
Is(shop.Place("The Fern is cheaper at $29.50.") is {Label:"Fern"},"points at the name that was said");Is(shop.Place("Nothing of the kind")==null,"points at nothing otherwise");

Is(ScreenQuestion.Read("ans")==null,"nothing is shown before the first word is complete");
Is(ScreenQuestion.Read("answer|It is full") is {End:ScreenQuestion.End.Answer,Text:"It is full",Unseen:false},"an answer");
Is(ScreenQuestion.Read("none|I can’t see a price") is {Unseen:true},"can't be seen");Is(ScreenQuestion.Read("look|") is {End:ScreenQuestion.End.Look},"needs a picture");
var many=Notes(Enumerable.Range(0,400).Select(i=>C("Text",$"Line {i} with a few plain words in it",50,10+i,300,1)).Append(C("Text","The refund takes five days",50,700,300,1)).ToArray());
Is(many.Text("how long is a refund?").Length<ScreenNotes.MostLetters+400 && many.Text("how long is a refund?").Contains("five days"),"a long window keeps the lines that matter");
foreach(var q in new[]{"what is this, close it","what's this? can you close it","is this a virus? get rid of it","what's this? select it"})Is(ScreenQuestion.About(q)==ScreenQuestion.Sort.No,"has a step in it: "+q);
foreach(var q in new[]{"is this safe? do I need it?","what does this say, and who sent it?"})Is(ScreenQuestion.About(q)!=ScreenQuestion.Sort.No,"only asks: "+q);

// A password that is showing.
const string made="Kestrel-4711-Pebble";
string Seen(ScreenNotes.Control[] c,params ScreenNotes.Word[] w){
    var (kept,places)=ScreenSecrets.Hide(c,w);
    return ScreenNotes.Build("Test",new(0,0,1000,800),kept,w.Where(x=>!places.Any(p=>p.IntersectsWith(x.Box)))).Text();
}
ScreenNotes.Word W(string t,int x,int y,int w=80)=>new(t,new(x,y,w,20));
foreach(var (what,c,w) in new (string,ScreenNotes.Control[],ScreenNotes.Word[])[]{
    ("a box without a name",[C("Edit","",50,130,300,30,value:made)],[W(made,60,135,180)]),
    ("a box without a name under its label",[C("Text","Password",50,100),C("Edit","",50,130,300,30,value:"tulip ladder")],[W("tulip",60,135)]),
    ("a box without a name beside its label",[C("Text","Wi-Fi password:",50,100),C("Edit","",200,96,300,30,value:"tulip")],[W("tulip",210,102)]),
    ("a box with the word in its hint",[C("Edit","Secret",50,130,300,30,value:made,help:"Your new password")],[]),
    ("a box that gives its text as its name",[C("Edit",made,50,130,300,30)],[]),
    ("a line with the word and the password",[C("Text","Password: "+made,50,100,300)],[W("Password:",50,100),W(made,140,100,180)]),
    ("a sentence with it",[C("Text","The Wi-Fi password is "+made+".",50,100,400)],[]),
    ("a table with it",[C("Text","Password",50,100),C("Text",made,250,100,200)],[]),
    ("a drawn program, beside",[],[W("Password:",50,100),W("tulip",140,100)]),
    ("a drawn program, below",[],[W("Password",50,100),W(made,50,130,180)]),
    ("a PIN in a table",[C("Text","PIN",50,100),C("Text","4711",250,100,200)],[]),
    ("a line with a PIN",[C("Text","Your PIN 4711",50,100,200)],[]),
    ("a PIN in a drawn program",[],[W("PIN",50,100),W("4711",140,100)]),
    ("a PIN below its word",[],[W("PIN",50,100),W("4711",50,130)])}){
    string t=Seen(c,w);Is(!t.Contains("Kestrel") && !t.Contains("tulip") && !t.Contains("Pebble") && !t.Contains("4711"),"stays out: "+what+"\n"+t);
}
foreach(var (what,c,w,text) in new (string,ScreenNotes.Control[],ScreenNotes.Word[],string)[]{
    ("a city",[C("Text","City",50,100),C("Edit","",50,130,300,30,value:"Lisbon")],[],"Lisbon"),
    ("a file name",[C("Edit","",50,130,300,30,value:"report-2026.docx")],[],"report-2026.docx"),
    ("a web address",[C("Edit","",50,130,300,30,value:"https://example.com/a1")],[],"example.com"),
    ("a named box",[C("Edit","Order number",50,130,300,30,value:"KX-20418")],[],"KX-20418"),
    ("an error about passwords",[C("Text","The password is wrong. Try again in 5 minutes.",50,100,500)],[W("password",80,100),W("is",165,100,20),W("wrong.",190,100)],"wrong"),
    ("a setting below another",[C("Text","Password and sign-in",50,100,200),C("Text","Use Windows-11 sign-in",50,130,200)],[],"Windows-11"),
    ("a number beside another word",[C("Text","Order",50,100),C("Text","4711",250,100,200)],[],"4711"),
    ("a small number after the word",[C("Text","Pin 3 notes",50,100,200)],[],"Pin 3 notes")})
    {string t=Seen(c,w);Is(t.Contains(text),"can be read: "+what+"\n"+t);}
var (clean,masks)=ScreenSecrets.Hide([
    C("Edit","pebble",50,50,value:"pebble",secret:true,help:"pebble"),
    C("ComboBox","Verification code",50,150,value:"3298"),
    C("Text","Your security code is 882211",50,200),
    C("Edit","Account",50,250,value:"OTP: 812354")],[]);
Is(clean.All(c=>c.Secret && c.Name=="" && c.Value=="" && c.Help==""),"Secret fields leave no name, value or help text");
Is(clean.All(c=>masks.Contains(c.Box)),"Every secret field masks its image and OCR area");
var (_,drawn)=ScreenSecrets.Hide([], [W("Security",10,10),W("code",100,10),W("128",190,10),W("912",280,10),W("OTP:123456",10,90)]);
Is(drawn.Any(r=>r.Left==190) && drawn.Any(r=>r.Left==280) && drawn.Any(r=>r.Top==90),"Split and inline OCR codes are masked");
var (split,parts)=ScreenSecrets.Hide([C("Edit","",100,10,30,20,value:"7"),C("Edit","",135,10,30,20,value:"9")],
    [W("OTP",10,10),W("7",100,10,30),W("9",135,10,30)]);
Is(parts.Length==2 && split.All(c=>c.Secret && c.Value==""),"An OCR label protects split digits in otherwise unnamed controls");
Is(Seen([C("Text","Inbox",40,40),C("Text","Photos",40,90)]).Contains("Photos"),"Personal app labels remain readable");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
