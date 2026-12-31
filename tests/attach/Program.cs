using DrewOrbit;

// What counts as a request to attach a file, which button of a window is the one for files, and how a file's name is
// recognized afterwards. Made-up words and names only.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else failed++;if(!ok)Console.WriteLine("FAIL "+name);}
var now=new DateTime(2026,12,30,16,0,0);
string Show(AttachRequest? r)=>r==null?"none":(r.File is {} f?$"{f.Kind} [{string.Join(" ",f.Terms)}]{(f.Act!=""?" "+f.Act:"")}{(f.Newest?" newest":"")}":"it")+(r.Field!=""?" field="+r.Field:"")+(r.Send?" send":"");

foreach(var (q,want) in new[]{
    ("Attach the PDF I downloaded yesterday to this email","PDF [] downloaded"),
    ("Attach the insurance PDF I downloaded yesterday to this email.","PDF [insurance] downloaded"),
    ("Can you please attach my resume here?","file [resume]"),
    ("attach my resume","file [resume]"),
    ("Upload my newest photo here","picture [] newest"),
    ("upload the latest screenshot","picture [screenshot] newest"),
    ("Add the budget spreadsheet to this email","spreadsheet [budget]"),
    ("put the lease contract in this message please","file [lease contract]"),
    ("Upload my resume to the resume field","file [resume] field=resume"),
    ("upload the cover letter in the cover letter box","file [cover letter] field=cover letter"),
    ("Attach the invoice from last week and send it","file [invoice] send"),
    ("attach the presentation I made on Monday to the email and then send it","presentation [] made send"),
    ("attach the budget spreadsheet to this email but don't send it","spreadsheet [budget]"),("Attach the invoice from last week, don't send it yet.","file [invoice]"),("don't send it","none"),("don't attach the invoice but send it","none"),("attach it","it"),("Attach that one to this email","it"),("upload it here please","it"),
    ("Hey Godview, attach the spreadsheet I was working on this morning to my reply","spreadsheet [] edited"),
    // Not enough to go by, or another job. These stay with today's ways.
    ("attach a file","none"),("attach a photo","none"),("upload a video","none"),("attach files","none"),
    ("add the photo to my album","none"),("add the budget spreadsheet to the folder","none"),("put the PDF in the taxes folder","none"),
    ("upload the video to YouTube","none"),("upload my resume to Google Drive","none"),
    ("attach the two newest photos","none"),("attach both invoices","none"),("attach every PDF","none"),("attach the invoice and the contract","none"),
    ("don't attach the insurance PDF","none"),("never attach my resume","none"),("I attached the insurance PDF yesterday","none"),
    ("add a link to this email","none"),("insert the link here","none"),("attach the folder with my invoices","none"),
    ("How do I attach a PDF to an email?","none"),("choose the insurance PDF","none"),("send my resume to Anna","none"),
    ("include Anna in this email","none"),("add Anna to this chat","none"),("put it here","none it?"),
})if(want!="none it?")Check(Show(AttachRequest.Read(q,now))==want,$"“{q}” is {Show(AttachRequest.Read(q,now))}, not {want}");
Check(Show(AttachRequest.Read("choose the insurance PDF",now,true))=="PDF [insurance]","with the file window open, choosing one is meant for it");
Check(Show(AttachRequest.Read("use my newest screenshot",now,true))=="picture [screenshot] newest","use, with the file window open");
Check(AttachRequest.Read("choose the second one",now,true)==null,"the second one is no file");
foreach(string yes in new[]{"attach it","Yes, attach it.","upload it","yes attach that one","Okay, add it"})Check(AttachRequest.Yes(yes),yes+" is a yes");
foreach(string yes in new[]{"yes and send it","Yes, attach it and send it.","yes, send it","okay, attach it and then send the email","sure and send it please","attach it and send","go ahead and send it"})Check(AttachRequest.SendsToo(yes)==false,yes+" attaches it");
foreach(string only in new[]{"send it","Send it now.","please send the email","send that","just send it"})Check(AttachRequest.SendsToo(only)==true,only+" sends it without the file");
foreach(string other in new[]{"yes","attach it","don't send it","yes but don't send it","yes, attach it but don't send it","no, send it to Anna","send it to Anna","yes, send it to Anna","open it and send it","wait and send it later","no and send it","did you send it","she said yes and send it"})Check(AttachRequest.SendsToo(other)==null,other+" is something else");
foreach(string no in new[]{"don't attach it","attach the other one","attach it to the other email","open it","no"})Check(!AttachRequest.Yes(no),no+" is no yes");

(int,string) Pick(string kind,string field,string[] terms,bool menu,params string[] names){
    var all=names.Select(n=>new AttachButton.Seen(n.Contains(':') && n.IndexOf(':')<9 && char.IsUpper(n[0]) && n[..n.IndexOf(':')] is "Button" or "MenuItem" or "ListItem" or "Edit"?n[..n.IndexOf(':')]:"Button",n is ['B','u','t','t','o','n',':',..] or ['M','e','n','u',..] or ['L','i','s','t',..] or ['E','d','i','t',':',..]?n[(n.IndexOf(':')+1)..]:n)).ToArray();
    var (at,same)=AttachButton.Choose(all,menu,kind,field,terms);return (same.Length,at<0?"-":all[at].Label);
}
void Is(string want,(int Same,string Label) got,string what)=>Check(got.Label==want,$"{what}: {got.Label} ({got.Same} alike), not {want}");
Is("Attach files",Pick("PDF","",[],false,"Send","Formatting options","Attach files","Insert link","Insert emoji","Insert files using Drive","Insert photo","Toggle confidential mode"),"Gmail, a PDF");
Is("Attach files",Pick("picture","",[],false,"Send","Attach files","Insert link","Insert files using Drive"),"Gmail, a photo");
Is("Attach",Pick("PDF","",[],false,"New","Reply","Attach","Type a message"),"a chat");
Is("Upload a file or send invites",Pick("file","",[],false,"Upload a file or send invites","Open GIF picker","Send a gift"),"Discord");
Is("Upload a File",Pick("file","",[],true,"MenuItem:Upload a File","MenuItem:Create Thread","MenuItem:Create Poll"),"Discord's menu");
Is("Document",Pick("PDF","",[],true,"MenuItem:Document","MenuItem:Photos & videos","MenuItem:Camera","MenuItem:Contact"),"WhatsApp's menu, a PDF");
Is("Photos & videos",Pick("picture","",[],true,"MenuItem:Document","MenuItem:Photos & videos","MenuItem:Camera","MenuItem:Contact"),"WhatsApp's menu, a photo");
Is("Browse this computer",Pick("PDF","",[],true,"MenuItem:Browse this computer","MenuItem:Browse cloud locations","MenuItem:OneDrive"),"Outlook's menu");
Is("Resume: No file chosen",Pick("file","",["resume"],false,"Resume: No file chosen","Cover letter: No file chosen","Submit application"),"two fields, my resume");
Is("Cover letter: No file chosen",Pick("file","cover letter",["resume"],false,"Resume: No file chosen","Cover letter: No file chosen"),"the person names the field");
Is("-",Pick("PDF","",["insurance"],false,"Resume: No file chosen","Cover letter: No file chosen"),"two fields that fit alike are a question");
Check(Pick("PDF","",["insurance"],false,"Resume: No file chosen","Cover letter: No file chosen").Item1==2,"and both are named");
Is("Choose File",Pick("file","",[],false,"Search","Choose File","Upload"),"choose before upload") ;
foreach(string bad in new[]{"Remove attachment","Submit","Send","Save","Cancel upload","Download attachments","Delete file","Take photo with camera","Insert files using Drive","How to attach files","Publish","File","Edit","Photos","Documents","Upload failed, retry","Open file location"})
    Is("-",Pick("file","",[],false,bad),"never "+bad);
foreach(string plain in new[]{"Upload","Add","Insert","Plus","ADD","upload…"}){
    Check(AttachButton.NeedsAsking(plain,false),plain+" alone is asked about before the press");
    Check(!AttachButton.NeedsAsking(plain,true),plain+" that opens a menu is pressed");
}
foreach(string clear in new[]{"Attach","Attach files","Choose File","Upload file","Add attachment","Resume: No file chosen","Upload from this device"})Check(!AttachButton.NeedsAsking(clear,false),clear+" says what it does");
Is("-",Pick("file","",[],false,"Edit:Attach files"),"a text box is no button");
Is("-",Pick("PDF","photo",[],false,"Attach files"),"a named field that isn't there");

foreach(var (text,file,want) in new[]{("insurance.pdf","insurance.pdf",true),("insurance.pdf (32 KB)","insurance.pdf",true),("Resume: insurance.pdf","insurance.pdf",true),("insurance","insurance.pdf",true),("my insura….pdf","my insurance 2026.pdf",true),("My insurance is here","insurance.pdf",false),("other….pdf","insurance.pdf",false),("a","a.pdf",false),("","x.pdf",false)})
    Check(AttachWords.Shows(text,file)==want,$"“{text}” {(want?"shows":"does not show")} {file}");
foreach(var (title,want) in new[]{("New message - Google Chrome","New message"),("Job form and 3 more pages - Personal - Microsoft\u200b Edge","Job form"),("Untitled - Message (HTML)","Untitled - Message (HTML)"),("Say “yes” now","Say yes now")})Check(AttachWords.Place(title)==want,$"“{title}” is shown as “{AttachWords.Place(title)}”");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
