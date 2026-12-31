using DrewOrbit;

// "Done" has to be carried by the steps that were really taken.
int passed=0,failed=0;
string B(string name,string kind="Button")=>$"Click {kind} “{name}” in Example";
void Case(string goal,string[] steps,string claim,string want,bool done,bool model=true){
    var v=DoneClaim.Check(steps,claim,DoneClaim.Wants(goal),model,goal);
    bool ok=v.Text==want && v.Done==done && v.Acted==(want!=DoneClaim.Nothing);
    if(ok)passed++;else{failed++;Console.WriteLine($"FAIL {goal} | {claim}\n  got  {v.Text} ({v.Done})\n  want {want} ({done})");}
}
string no=DoneClaim.Nothing;

// Nothing was done, so nothing is finished, whatever the model says.
foreach(var (goal,claim) in new[]{("New tab.","Finished"),("New tab.","Done."),("open a new tab","A new tab is open."),("open a new tab","Opened a new tab."),("open a new tab",""),("mute this video","The task is complete."),("mute this video","The video is now muted."),
    ("click the blue button","I clicked the blue button."),("send this to Anna","The message was sent."),("save the document","The document has been saved."),("close this window","Completed successfully."),("turn on dark mode","Dark mode is on."),
    ("turn on dark mode","I've turned on dark mode"),("delete this photo","All done!"),("scroll to the comments","I have scrolled to the comments."),("open settings","OK, everything is done."),("what time is it there","Done."),("go back","Successfully went back."),
    ("rename the file to trip","It’s done."),("play the next episode","The next episode is playing."),("next page","The next page is open."),("can you save it?","It was saved.")})Case(goal,[],claim,no,false);
// An answer needs no step, and what is there already needed none. That is no finished job.
Case("what is the total",[],"The total is $45.","The total is $45.",true);
Case("tell me when the store closes",[],"It closes at 9 PM.","It closes at 9 PM.",true);
Case("is the wifi on",[],"Yes, Wi-Fi is on.","Yes, Wi-Fi is on.",true);
Case("how many files were deleted",[],"3 files were deleted yesterday.","3 files were deleted yesterday.",true);
Case("open the settings page",[],"The settings page is already open.","The settings page is already open.",false);
Case("turn on captions",[],"There is no captions button here.","There is no captions button here.",false);
Case("turn on captions",[],"The captions are not on this page.","The captions are not on this page.",false);
// The app's own sentences are checked where they are made.
Case("turn on captions",[],"Captions are on already.","Captions are on already.",true,model:false);

Case("new tab",[],"Finished",no,false,model:false);

// An end without a result becomes the steps themselves.
Case("open the photos",[B("Photos","TabItem")],"Done.","I clicked “Photos”.",true);
Case("open the photos",[B("Library"),B("Photos")],"","I clicked “Library” and “Photos”.",true);
Case("open the photos",[B("Library"),B("Albums"),B("Photos")],"Task completed.","I clicked “Library”, “Albums” and “Photos”.",true);
Case("open the photos",[B("A1"),B("A2"),B("A3"),B("Photos")],"The request is complete.","I did 4 steps. The last one: I clicked “Photos”.",true);
Case("look for lamps",[B("Search","Edit"),"Type “lamps” in Shop - Chrome","Press Enter in Shop - Chrome"],"Finished","I clicked “Search”, typed “lamps” and pressed Enter.",true);
Case("drag it",["Drag ListItem “a.png” onto TreeItem “Trip” in Files"],"done","I dragged “a.png” onto “Trip”.",true);
Case("scroll down",["Scroll down in Example"],"Done","I scrolled down.",true);
Case("open the odd icon",["Click 40.1%, 22.0% in Example"],"Done","I clicked one spot.",true);
Case("open notepad",["Open Notepad"],"Done","I opened Notepad.",true);

// A claim that the steps carry stays as it is.
foreach(var (goal,steps,claim) in new (string,string[],string)[]{
    ("open the photos",[B("Photos","TabItem")],"Opened the Photos tab."),("open the photo settings",[B("Settings")],"The settings page is open."),("save this",[B("Save")],"The file was saved."),
    ("send it",[B("Send")],"Your message was sent."),("send it",["Type “hi” in Chat","Press Enter in Chat"],"The message was sent."),("find lamps",[B("Search","Edit"),"Type “lamps” in Shop","Press Enter in Shop"],"The results for lamps are shown."),
    ("delete it",[B("Move to trash")],"The photo was deleted."),("what does it cost",[B("Pricing","Hyperlink")],"The Pro plan costs $20 a month."),("open downloads",[B("Downloads","ListItem")],"I opened the Downloads folder."),
    ("type hello",["Type “hello world” in Notes"],"Typed “hello world” in the note."),("turn on dark mode",[B("Dark mode","CheckBox")],"Turned on dark mode."),("buy it",[B("Place order")],"The order has been placed.")})Case(goal,steps,claim,claim,true);

// More than was done: only the steps are said. A result that matters and has no step is named as not seen.
Case("open settings and turn on dark mode",[B("Settings")],"Opened settings and turned on dark mode.","I clicked “Settings”.",true);
Case("write to Anna and send it",[B("New message"),"Type “hi Anna” in Mail"],"I wrote the message and sent it.","I clicked “New message” and typed “hi Anna”, but I can’t see that it was sent.",false);
Case("write to Anna and send it",[B("New message"),"Type “hi Anna” in Mail"],"The message was sent to Anna.","I clicked “New message” and typed “hi Anna”, but I can’t see that it was sent.",false);
Case("export and save",[B("Export")],"The picture has been saved.","I clicked “Export”, but I can’t see that it was saved.",false);
Case("delete the old one",[B("Old trip","ListItem")],"Deleted the old trip.","I clicked “Old trip”, but I can’t see that it was deleted.",false);
Case("buy the ticket",[B("Seats")],"The ticket was purchased.","I clicked “Seats”, but I can’t see that it was purchased.",false);
Case("delete the old one",[B("Old trip","ListItem")],"It has not been deleted yet.","It has not been deleted yet.",true);
// What was asked and what was typed never counts as a step of its own.
Case("send it",["Type “please send me the file” in Mail"],"The message was sent.","I typed “please send me the file”, but I can’t see that it was sent.",false);

// A request that also asks something gets its answer. What was asked to be done stays doubtful, and so does "I sent it".
foreach(var (goal,step,claim) in new[]{
    ("Open the invoice email and tell me when it was sent","Invoice","The email was sent on Monday."),("open the invoice and see if it was paid","Invoice","Your order was paid on March 3."),
    ("open my orders and check whether the lamp was ordered","Orders","The lamp was ordered on May 2."),("go to the album and find out who posted it","Album","It was posted by the band."),
    ("open the report and let me know if the old rows were removed","Report","The old rows were removed in June."),("click history and tell me what was deleted","History","Two notes were deleted yesterday.")})
    Case(goal,[B(step,"Hyperlink")],claim,claim,true);
Case("Open the invoice email and tell me when it was sent",[],"The email was sent on Monday.","The email was sent on Monday.",false);
Case("Open the invoice email and tell me when it was sent",[B("Invoice","Hyperlink")],"I sent it.","I clicked “Invoice”, but I can’t see that it was sent.",false);
Case("send it and tell me if it was sent",[B("New message")],"The message was sent.","I clicked “New message”, but I can’t see that it was sent.",false);
Case("send the invoice when it was paid",[B("Invoice")],"The invoice was sent.","I clicked “Invoice”, but I can’t see that it was sent.",false);
Case("delete the note and tell me what is left",[B("Note")],"The note was deleted.","I clicked “Note”, but I can’t see that it was deleted.",false);
Case("tell me if it was paid and then send it",[B("Invoice")],"The invoice was sent.","I clicked “Invoice”, but I can’t see that it was sent.",false);

Console.WriteLine($"Done claim checks: {passed} passed, {failed} failed.");return failed==0?0:1;
