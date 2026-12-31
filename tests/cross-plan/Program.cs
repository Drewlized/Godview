using System.Reflection;
using DrewOrbit;

int passed=0;
void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);passed++;}
static string Show(string request){
    var kind=CrossPlan.Read(request,out var p);
    if(kind!=CrossPlan.Kind.Plan)return kind.ToString();
    string blanks=string.Join(",",p!.Blanks.Select(b=>b.Kind+(b.Label==""?"":":"+b.Label)+(b.Optional?"?":"")));
    return blanks+" @ "+p.Source+(p.SourceDisplay==""?"":" ["+p.SourceDisplay+"]")+(p.ReadsOnly?"":" > "+p.Destination+(p.DestinationDisplay==""?"":" ["+p.DestinationDisplay+"]"))+(p.Title==""?"":" = "+p.Title);
}
void Same(string request,string expected){string got=Show(request);Check(got==expected,$"“{request}”: {got}, expected {expected}");}

// Questions about one named window.
Same("What date is in the Outlook email?","Date @ the Outlook email");
Same("what's the date in the Outlook email","Date @ the Outlook email");
Same("What’s the total on the invoice PDF?","Amount:total @ the invoice PDF");
Same("please tell me the date and time in my email","Date,Time @ my email");
Same("can you find the invoice number in the Acrobat window please","Number:invoice @ the Acrobat window");
Same("what is the phone number in the Word document on the left screen","Phone @ the Word document [on the left screen]");
Same("get the email address from the Gmail page on display 2","Email @ the Gmail page [on display 2]");
Same("what is the postal code in the Excel sheet","Number:postal @ the Excel sheet");
Same("what is the tracking code in my email","Number:tracking @ my email");
Same("when is the passport appointment in my email","Date:passport appointment,Time:passport appointment? @ my email");
Same("what are the start date and end date in the Word document","Date:start,Date:end @ the Word document");
Same("When is the dentist appointment in my email?","Date:dentist appointment,Time:dentist appointment? @ my email");
Same("when does the meeting start in the Outlook email","Date:meeting,Time:meeting? @ the Outlook email");
Same("what time is the flight in the Outlook email","Time:flight @ the Outlook email");
Same("what day is the exam in the Word document","Date:exam @ the Word document");
Same("how much is the rent in the Outlook email","Amount:rent @ the Outlook email");
Same("when is the meeting in Paris in the Outlook email","Date:meeting in Paris,Time:meeting in Paris? @ the Outlook email");
Same("what is the link in this email","Link @ this email");
Same("what's the name in the Notepad window","Text:name @ the Notepad window");

// Carrying a value to a second window. Only read by the later drafting patch.
Same("Add the dentist appointment from this email to my calendar","Date:dentist appointment,Time:dentist appointment? @ this email > calendar = Dentist appointment");
Same("copy the total from the invoice PDF into the Excel sheet","Amount:total @ the invoice PDF > Excel sheet");
Same("put the date from the Outlook email on the left screen into my calendar on the right screen","Date @ the Outlook email [on the left screen] > calendar [on the right screen]");
Same("paste the phone number into the Notepad window from the Outlook email","Phone @ the Outlook email > Notepad window");
Same("copy the date and the amount from the Word document to the spreadsheet","Date,Amount @ the Word document > spreadsheet");

// L6: told not to, or asked about it. And anything not fully understood.
foreach(string none in new[]{"Don’t add it to my calendar","don't add the date from this email to my calendar","how do I add the date from an email to my calendar","how can I copy the total from Excel","when is the meeting I don't need in the Outlook email","never read the date in the Outlook email",
    "should I add the date from this email to my calendar","what would happen if I copy the date from Outlook","what if the date in the Outlook email is wrong","why is the date in the Outlook email red",
    "what is the date","what date is it","what time is it in Spain","what is the population number in Spain","when is Easter in Spain","when is the match on Sunday","how much is a coffee in Paris","what time is it in Chrome",
    "what is the date in the Outlook email and send it to Anna","find the date in the Outlook email and add it to my calendar","find the date in the Outlook email, then delete it","send the date from this email to my calendar",
    "forward the Outlook email","delete the date in the Word document","buy the ticket from this email","what does the Outlook email say","read the Outlook email","open the link in the Outlook email","copy it to the calendar",
    "add milk to my shopping list","put the window on the left screen","add the dentist appointment to my calendar","copy the picture from Chrome to the Word document","move the Chrome window to the left screen","switch to Outlook","","what is the date in "+new string('x',400)+" email",
    "what is the date in any window","copy everything from Word to Excel","type hello into the Notepad window","write a letter from the Word document to my email"})
    Same(none,"None");

// L10: secrets are recognised, so that no other route has to guess.
foreach(string secret in new[]{"what is the password in the Notepad window","what's the code in the Outlook email","copy the verification code from the Outlook email to the Chrome window","get my PIN from the Word document",
    "what is the card number in the Notepad window","what is the one-time code in my email","copy the date and the password from the Notepad window to the Word document",
    "what is the account number in the Outlook email","what is the routing number in my email","what is the passport number in the Word document"})Same(secret,"Secret");

foreach(string plain in new[]{"what is the flight confirmation code in the Outlook email","what is the booking confirmation code in my email"})Check(Show(plain).StartsWith("Number"),"a booking is no secret: "+Show(plain));
Check(Show("how much is the pin badge on the eBay page").StartsWith("Amount") && Show("what is the pin in the Word document")=="Secret" && Show("what is the confirmation code in the Outlook email")=="Secret","badges and PINs");
CrossPlan.Read("what's the code in the Chrome window",out var kept);
Check(kept is {Source:"the Chrome window",Blanks.Length:0},"a refused question still knows its window");
Same("what's the due date in the invoice","Date:due @ the invoice");
Same("what is the total on my electricity bill","Amount:total @ my electricity bill");
foreach(string other in new[]{"who sent the Outlook email","what's my next meeting in my calendar","what does it say in the Word document","who is in the Teams message","how many people are in the Excel sheet"})Same(other,"Other");
foreach(string none in new[]{"what's new in Chrome","what font should I use in my document","what is the capital in the story","summarize the Outlook email","where is the nearest bank in the city"})Same(none,"None");

// L4 and L5: ten source texts, ten identical plans. The plan has no way in for them.
var read=typeof(CrossPlan).GetMethod(nameof(CrossPlan.Read),BindingFlags.Static|BindingFlags.NonPublic)!;
Check(read.GetParameters().Count(p=>!p.IsOut)==1 && read.GetParameters()[0].ParameterType==typeof(string),"the request is the only input");
foreach(var property in typeof(CrossPlan).GetProperties(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Where(p=>p.CanWrite && p.Name!="EqualityContract"))
    Check(property.SetMethod!.IsPrivate && property.SetMethod.ReturnParameter.GetRequiredCustomModifiers().Length==1,"read-only after it is made: "+property.Name);
Check(typeof(CrossPlan).GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).All(c=>!c.IsPublic && !c.IsAssembly),"nothing else can make one");
var seen=Enumerable.Range(0,10).Select(_=>Show("Add the dentist appointment from this email to my calendar")).Distinct().Count();
Check(seen==1,"the same request always gives the same plan");
CrossPlan.Read("what date is in the Outlook email",out var plan);
Check(plan!.ToString()=="plan with 1 blanks","a log shows no names");
Console.WriteLine($"PASS {passed} plan checks");
