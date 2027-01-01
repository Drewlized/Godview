using DrewOrbit;

// Only synthetic requests and labels. No controls, accounts or messages are opened.
int passed=0,failed=0;
void Check(bool ok,string name){
    if(ok){passed++;return;}
    failed++;
    Console.WriteLine("FAIL "+name);
}

foreach(var (words,kind,ask,label,other) in new[]{
    ("open my newest mail","mail",false,"Latest email","Delete latest email"),
    ("click a private chat","click",false,"Private chat","Delete private chat"),
    ("open my account page","click",false,"Account","Delete account"),
    ("click the password box","password",false,"",""),
    ("press Sign in","click",false,"Sign in","Sign out"),
    ("close a private window","close",false,"",""),
    ("send it","click",true,"Send","Send later"),
    ("delete it","click",true,"Delete","Delete all"),
    ("delete it for good","click",true,"Permanently delete","Delete"),
    ("post it","click",true,"Post","Delete post"),
    ("pay now","click",true,"Pay now","Payment settings"),
    ("change my password","click",true,"Change password","Show password"),
    ("change my account","click",true,"Change account","Delete account"),
    ("type hello","type",false,"",""),
    ("type send it","type",false,"",""),
    ("type \"pay now\"","type",false,"",""),
    ("could you please press Sign in","click",false,"Log in","Sign up"),
    ("open my private chat with Anna","click",false,"Anna","Anna Smith"),
    ("scroll down","scroll",false,"",""),
    ("scroll up","scroll",false,"","")
}){
    var intent=PersonalIntent.Parse(words);
    Check(intent?.Kind==kind,$"{words} expected {kind}, got {intent?.Kind??"no intent"}");
    if(intent==null)continue;
    Check(ask ? intent.Question is {Length:>1} q && q.EndsWith('?') && q.Count(c=>c=='?')==1 && !q.Contains('\n')
              : intent.Question==null,$"{words} question was {intent.Question??"absent"}");
    if(label.Length==0)continue;
    Check(intent.Matches(label),$"{words} should match {label}");
    Check(!intent.Matches(other),$"{words} should reject {other}");
    Check(!intent.Matches("") && !intent.Matches("Help"),$"{words} should reject unrelated controls");
}

// Password focus uses the field-specific path. It cannot click a similarly named button.
var password=PersonalIntent.Parse("click the password box");
foreach(string label in new[]{"Change password","Show password","Reset password"})
    Check(password?.Matches(label)==false,"password focus should reject "+label);

foreach(string words in new[]{
    "\"send it\"","“delete it”","'pay now'","she said press Sign in","he told me to post it",
    "the email says send it","the mail says click the password box","the video says pay now",
    "the website says change my account","the site says open my account page",
    "the page says \"change my password\"","the message reads: click a private chat",
    "why did you open my newest mail?","how do I close a private window?",
    "I was talking about whether to delete it","by the way the weather is nice",
    "don't send it","never post it","if I say pay now, what happens?","scroll down and pay now"
}){
    Check(PersonalIntent.Parse(words)==null,"unexpected instruction from "+words);
}

// A matching word inside another control or a line of content is not a target.
foreach(var (words,labels) in new[]{
    ("send it",new[]{"Resend","Do not send","The email says Send","Send and delete"}),
    ("delete it",new[]{"Permanently delete","Delete forever","Delete account"}),
    ("press Sign in",new[]{"Sign in instructions","Sign in and pay","The video says Sign in"}),
    ("pay now",new[]{"Do not pay now","This site says Pay now","Pay now and subscribe"})
}){
    var intent=PersonalIntent.Parse(words);
    foreach(var label in labels)Check(intent?.Matches(label)==false,$"{words} should reject {label}");
}

Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
