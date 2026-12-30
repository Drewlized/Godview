using System.Diagnostics;
using DrewOrbit;

int passed=0;
int failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
void Same(string got,string want,string name)=>Check(got==want,$"{name}: got “{got}”, want “{want}”");

// One task: each step has the reading before it, and the last reading comes at the end.
Sight See(string title,string[]? texts=null,string[]? buttons=null,nint window=1)=>new(window,title,texts??[],buttons??[]);
Ending Finish(string goal,string claim,Sight? end,params (string Act,string Value,string Label,Sight? Before,Proof Typed)[] steps){
    var f=new HonestFinish(goal);
    foreach(var s in steps){
        f.Look(s.Before);
        f.Did(s.Act,s.Value,s.Act=="click"?$"Click Button “{s.Label}” in App":s.Act is "drag" or "double" or "right"?s.Label:s.Act,s.Typed);
    }
    f.Look(end);
    return f.Say(claim);
}
(string,string,string,Sight?,Proof) Click(string label,Sight? before)=>("click","3",label,before,Proof.Unknown);
(string,string,string,Sight?,Proof) Type(string text,Sight? before,Proof typed)=>("type",text,"",before,typed);
(string,string,string,Sight?,Proof) Enter(Sight? before)=>("key","Enter","",before,Proof.Unknown);

var form=See("Profile",["Name","Email"],["Save"]);
void Says(string name,Ending got,string want,Proof proof){Same(got.Shown,want,name);Check(got.Note=="" || !got.Line.Contains("can’t confirm"),name+": spoken");Check(got.Proof==proof,name+": "+got.Proof);}

Says("a new message proves the save",Finish("fill the name and save it","Saved.",See("Profile",["Name","Email","Your changes have been saved."],["Save"]),Click("Save",form)),"I clicked Save, and it was saved.",Proof.Seen);
Says("no message is not proof",Finish("fill the name and save it","The form was saved successfully.",See("Profile",["Name","Email"],["Save"]),Click("Save",form)),"I clicked Save. I can’t confirm it was saved.",Proof.Unknown);
Says("the page moved on without a message",Finish("save it","Saved.",See("Home",["Welcome"],["Edit"]),Click("Save",form)),"I clicked Save. I can’t confirm it was saved.",Proof.Unknown);
Says("a missing field",Finish("save it","Saved.",See("Profile",["Name","Email","Email is required"],["Save"]),Click("Save",form)),"I clicked Save, but the app shows a problem. Please check it.",Proof.Missing);
Says("a problem wins over a message",Finish("save it","Saved.",See("Profile",["Name","Email","Draft saved","Something went wrong"],["Save"]),Click("Save",form)),"I clicked Save, but the app shows a problem. Please check it.",Proof.Missing);
Says("a question is open",Finish("save it","Saved.",See("Profile",["Name","Email","Replace the file?"],["Save","Cancel"]),Click("Save",form)),"I clicked Save, but the app is asking you something first.",Proof.Missing);
Says("the save was never clicked",Finish("open the profile page and save it","Saved.",form,Click("Profile",See("Home",["Welcome"]))),"I clicked Profile. I can’t confirm it was saved.",Proof.Unknown);
Says("the title mark went away",Finish("save this","Saved",See("notes.txt - Notepad"),Click("Save",See("*notes.txt - Notepad"))),"I clicked Save, and it was saved.",Proof.Seen);
Says("the title mark stayed",Finish("save this","Saved",See("*notes.txt - Notepad"),Click("Save",See("*notes.txt - Notepad"))),"I clicked Save, but it isn’t saved yet.",Proof.Missing);
Says("another document is not proof",Finish("save this","Saved",See("other.txt - Notepad"),Click("Save",See("*notes.txt - Notepad"))),"I clicked Save. I can’t confirm it was saved.",Proof.Unknown);
Says("old messages are not proof",Finish("save it","Saved",See("Profile",["Changes saved"],["Save"]),Click("Save",See("Profile",["Changes saved"],["Save"]))),"I clicked Save. I can’t confirm it was saved.",Proof.Unknown);
foreach(string text in new[]{"Last saved Tuesday","Nothing was saved","Your changes will be saved","Are you sure this is saved?","Saved items","Recently saved","Learn how your data is saved in the cloud and shared with others"})
    Says("not a result: "+text,Finish("save it","Saved",See("Profile",["Name","Email",text],["Save"]),Click("Save",form)),"I clicked Save. I can’t confirm it was saved.",Proof.Unknown);
var mail=See("Mail",["To","Subject"],["Send"]);
Says("a sent message",Finish("write to Sam and send it","Sent.",See("Mail",["Message sent"],["New"]),Type("hi",mail,Proof.Seen),Click("Send",mail)),"I typed the text and clicked Send, and it was sent.",Proof.Seen);
Says("Enter can send",Finish("type hi and send it","Sent",See("Mail",["To","Message sent."],["Send"]),Type("hi",mail,Proof.Seen),Enter(mail)),"I typed the text and pressed Enter, and it was sent.",Proof.Seen);
Says("words to type are not a request",Finish("type please save me a seat","Typed.",mail,Type("please save me a seat",mail,Proof.Seen)),"I typed the text.",Proof.Seen);
Says("a refused step is not a request",Finish("fill the form but don't send it","Done",mail,Type("hi",mail,Proof.Seen)),"I typed the text.",Proof.Seen);
Says("text that isn't there",Finish("type hi","Typed.",mail,Type("hi",mail,Proof.Missing)),"I typed the text, but I can’t see all of it in the field.",Proof.Missing);
Says("text that can't be read",Finish("type hi","Typed.",mail,Type("hi",mail,Proof.Unknown)),"I typed the text.",Proof.Unknown);

// The first message counts even when it fades, and a later save needs its own.
var saved=See("Profile",["Name","Email","Saved"],["Save"]);
Says("a message that fades",Finish("save it and go home","ok",See("Home",["Welcome"]),Click("Save",form),Click("Home",saved)),"I clicked Save and clicked Home, and it was saved.",Proof.Seen);
Says("the second save",Finish("save both","ok",form,Click("Save",form),Click("Save",saved)),"I clicked Save and clicked Save. I can’t confirm it was saved.",Proof.Unknown);
Says("another window is not compared",Finish("save it","ok",See("Shop",["Saved"],[],2),Click("Save",form)),"I clicked Save. I can’t confirm it was saved.",Proof.Unknown);

// The real mouse.
(string,string,string,Sight?,Proof) Mouse(string act,string line,Sight? before)=>(act,"3",line,before,Proof.Unknown);
var folder=See("Trip",["a.txt","b.txt","Archive"]);var without=See("Trip",["b.txt","Archive"]);
Says("a drop that left the list",Finish("drag a.txt to Archive","ok",without,Mouse("drag","Drag ListItem “a.txt” onto ListItem “Archive” in Trip",folder)),"I dragged a.txt to Archive, and it was moved.",Proof.Seen);
Says("a drop that did nothing",Finish("drag a.txt to Archive","ok",folder,Mouse("drag","Drag ListItem “a.txt” onto ListItem “Archive” in Trip",folder)),"I dragged a.txt to Archive. I can’t confirm it was moved.",Proof.Unknown);
Says("one of two drops wasn't seen",Finish("drag both to Archive","ok",See("Trip",["a.txt","Archive"]),Mouse("drag","Drag ListItem “a.txt” onto ListItem “Archive” in Trip",folder),Mouse("drag","Drag ListItem “b.txt” onto ListItem “Archive” in Trip",folder)),"I dragged a.txt to Archive and dragged b.txt to Archive. I can’t confirm it was moved.",Proof.Unknown);
Says("a double-click that opened something",Finish("double-click Trip","ok",See("Inside",["c.txt"]),Mouse("double","Double-click ListItem “Trip” in Files",See("Files",["Trip"]))),"I double-clicked Trip.",Proof.Seen);
Says("a double-click without effect",Finish("double-click Trip","ok",See("Files",["Trip"]),Mouse("double","Double-click ListItem “Trip” in Files",See("Files",["Trip"]))),"I double-clicked Trip.",Proof.Unknown);

// Silent proof.
var dialog=See("Notes",["Shopping","Replace the file?"],["Save","Cancel"]);
Says("the dialog closed",Finish("save it","ok",See("Notes",["Shopping"],["Share"]),Click("Save",dialog)),"I clicked Save, and the app accepted it.",Proof.Seen);
Says("the dialog led to another page",Finish("save it","ok",See("Welcome",["Shopping"],["Share"]),Click("Save",dialog)),"I clicked Save. I can’t confirm it was saved.",Proof.Unknown);
Says("the dialog led to a sign-in",Finish("save it","ok",See("Notes",["Shopping"],["Sign in"]),Click("Save",dialog)),"I clicked Save. I can’t confirm it was saved.",Proof.Unknown);
Says("a closed payment dialog is not enough",Finish("pay the bill","ok",See("Shop",["Basket"],["Home"]),Click("Pay now",See("Shop",["Basket"],["Pay now","Cancel"]))),"I clicked Pay now. I can’t confirm it was paid.",Proof.Unknown);
Says("a payment",Finish("pay the bill","ok",See("Shop",["Payment successful"],["Home"]),Click("Pay now",See("Shop",["Basket"],["Pay now"]))),"I clicked Pay now, and it was paid.",Proof.Seen);
Says("a declined card",Finish("pay the bill","ok",See("Shop",["Your card was declined"],["Pay now"]),Click("Pay now",See("Shop",["Basket"],["Pay now"]))),"I clicked Pay now, but the app shows a problem. Please check it.",Proof.Missing);
Says("the message is in the chat",Finish("type see you at five and send it","ok",See("Chat",["Hi","See you at five 17:02"]),Type("see you at five",See("Chat",["Hi"]),Proof.Seen),Click("Send",See("Chat",["Hi"]))),"I typed the text and clicked Send, and it was sent.",Proof.Seen);
Says("the message failed",Finish("type see you at five and send it","ok",See("Chat",["Hi","See you at five","Not delivered"]),Type("see you at five",See("Chat",["Hi"]),Proof.Seen),Click("Send",See("Chat",["Hi"]))),"I typed the text and clicked Send, but the app shows a problem. Please check it.",Proof.Missing);
Says("the item is gone",Finish("delete old budget","ok",See("Files",["Taxes","Photos"]),Click("Delete",See("Files",["Taxes","Old budget","Photos"]))),"I clicked Delete, and it was deleted.",Proof.Seen);
Says("the item is still there",Finish("delete old budget","ok",See("Files",["Taxes","Old budget","Photos"]),Click("Delete",See("Files",["Taxes","Old budget","Photos"]))),"I clicked Delete. I can’t confirm it was deleted.",Proof.Unknown);
Says("the whole list is gone",Finish("delete old budget","ok",See("Files",["Loading"]),Click("Delete",See("Files",["Taxes","Old budget","Photos"]))),"I clicked Delete. I can’t confirm it was deleted.",Proof.Unknown);
Says("the title says saved",Finish("save it","ok",See("Report - Saved to this PC - Word"),Click("Save",See("Report - Word"))),"I clicked Save, and it was saved.",Proof.Seen);

// Other languages.
foreach(var (goal,label,before,after,seen) in new[]{
    ("guarda los cambios","Guardar","Nombre","Los cambios se han guardado",true),("guárdalo","Guardar","Nombre","Cambios guardados correctamente",true),
    ("guárdalo","Guardar","Nombre","Elementos guardados",false),
    ("escribe a Sam y envíalo","Enviar","Para","Mensaje enviado",true),("envíalo","Enviar","Para","Mensajes enviados",false),
    ("salve","Salvar","Nome","Alterações salvas",true),("enregistre","Enregistrer","Nom","Modifications enregistrées",true),
    ("enregistre","Enregistrer","Nom","Pas enregistré",false),("speichern","Speichern","Name","Änderungen wurden gespeichert",true),
    ("speichern","Speichern","Name","Nicht gespeichert",false),("salva","Salva","Nome","Modifiche salvate",true)}){
    var end=Finish(goal,"ok",See("App",[before,after]),Click(label,See("App",[before])));
    Check(end.Proof==(seen?Proof.Seen:Proof.Unknown),$"{label}: {after} → {end.Shown}");
}
foreach(var (label,text) in new[]{("Save","Not saved"),("Guardar","No guardado"),("Guardar","No se pudo guardar"),("Guardar","El nombre es obligatorio"),("Enregistrer","Impossible d’enregistrer"),("Speichern","Name ist erforderlich"),("Salvar","Não foi possível salvar"),("Salva","Si è verificato un errore")})
    Check(Finish(label,"ok",See("App",["A",text]),Click(label,See("App",["A"]))).Proof==Proof.Missing,"problem: "+text);
Check(HonestFinish.Requested("abre el correo pero no envía nada",[])==null,"a Spanish refusal");
foreach(string goal in new[]{"scroll and move down","go to the list and move on","open the shop"})Check(HonestFinish.Requested(goal,[])==null,"not an outcome: "+goal);

// Files.
string root=Path.Combine(Path.GetTempPath(),"honest-finish-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try{
    var since=DateTime.UtcNow.AddMinutes(-5);
    Proof Disk(string outcome,string file)=>DiskProof.Look(new(outcome,file,since),[root,Path.Combine(root,"none")],root);
    string note=Path.Combine(root,"notes.txt");File.WriteAllText(note,"x");
    Check(Disk("save","notes.txt")==Proof.Seen && Disk("save","notes")==Proof.Seen,"a file saved just now");
    Check(Disk("save","note")==Proof.Unknown && Disk("save","../notes.txt")==Proof.Unknown && Disk("save","*")==Proof.Unknown,"only that name");
    File.SetLastWriteTimeUtc(note,since.AddMinutes(-1));
    Check(Disk("save","notes.txt")==Proof.Unknown,"an old save");
    Check(DiskProof.Look(new("download","",DateTime.UtcNow.AddSeconds(5)),[],root)==Proof.Unknown,"no new download");
    File.WriteAllText(Path.Combine(root,"new.zip"),"x");
    Check(Disk("download","")==Proof.Seen,"a download");
    File.WriteAllText(Path.Combine(root,"big.zip.crdownload"),"x");
    Check(Disk("download","")==Proof.Missing,"still downloading");
    Check(DiskProof.Look(new("download","",since),[],Path.Combine(root,"none"))==Proof.Unknown,"no folder");

    var f=new HonestFinish("save this");f.Look(See("notes.txt - Notepad",["Text"]));f.Did("click","1","Click Button “Save” in Notepad");f.Look(See("notes.txt - Notepad",["Text"]));
    var ask=f.Disk();Check(ask is {Outcome:"save",File:"notes.txt"},"asks for the file in the title");
    f.OnDisk(ask!,Proof.Seen);Same(f.Say("").Shown,"I clicked Save, and it was saved.","the file proves it");
    f=new HonestFinish("download it");f.Look(form);f.Did("click","1","Click Button “Download” in App");f.Look(form);
    f.OnDisk(f.Disk()!,Proof.Missing);Same(f.Say("").Shown,"I clicked Download, and it’s still downloading.","a download that is not ready");
    f=new HonestFinish("click next");f.Look(form);f.Did("click","1","Click Button “Next” in App");Check(f.Disk()==null,"ordinary steps never touch the disk");
}finally{Directory.Delete(root,true);}

// Ordinary tasks and answers.
var about=See("About",["Version 24.2","No updates available"],["Back"]);
Says("two steps",Finish("open settings and click about","The About page is open.",about,Click("Settings",form),Click("About",See("Settings",["System"]))),"I clicked Settings and clicked About.",Proof.Seen);
Says("nothing changed",Finish("click next then next","ok",form,Click("Next",form)),"I clicked Next.",Proof.Unknown);
Says("no reading",Finish("click next then next","ok",null,Click("Next",null)),"I clicked Next.",Proof.Unknown);
Says("many steps",Finish("find my version","The version is 24.2",about,Click("A",form),Click("B",form),Click("C",form)),"I did 3 steps. The version is 24.2.",Proof.Seen);
Says("a wrong answer",Finish("what version do I have","The version is 25.1",about,Click("About",form)),"I clicked About. I think: The version is 25.1.",Proof.Seen);
Says("the opposite answer",Finish("check for updates","Updates available",about,Click("About",form)),"I clicked About. I think: Updates available.",Proof.Seen);
Says("the right answer",Finish("check for updates","No updates available.",about,Click("About",form)),"I clicked About. No updates available.",Proof.Seen);
Says("an unsupported boast is dropped",Finish("open about","Everything is finished successfully",about,Click("About",form)),"I clicked About.",Proof.Seen);
Says("nothing was done",Finish("turn on dark mode","Dark mode was enabled.",about),"I didn’t change anything.",Proof.Unknown);

foreach(var (goal,want) in new (string,string?)[]{("save it","save"),("open mail and send it","send"),("can you please delete this","delete"),("don't save it",null),("open it without saving",null),
    ("open the saved page",null),("click the save button",null),("save as pdf",null),("how to send mail",null),("open it, then save, but don't send it","save"),("write “please send help” in notepad",null),("go to downloads",null)})
    Check(HonestFinish.Requested(goal,[])==want,"requested: "+goal+" → "+HonestFinish.Requested(goal,[]));
foreach(var (label,want) in new (string,string?)[]{("Save","save"),("Save changes","save"),("Save as",null),("Saved items",null),("Send","send"),("Sender",null),("Post","post"),("Postpone",null),("Move to trash","move")})
    Check(HonestFinish.Outcome(label)==want,"label: "+label);

foreach(var (value,before,after,caret,want) in new (string,string?,string?,string?,Proof)[]{
    ("hello","","hello",null,Proof.Seen),("hello","hello","hello",null,Proof.Missing),("hello","hello","hello hello",null,Proof.Seen),
    ("hello","","hell",null,Proof.Missing),("hello",null,null,null,Proof.Unknown),("hello",null,null,"say hello",Proof.Seen),
    ("hello",null,null,"say help",Proof.Missing),("two words","","two\u00a0words\r",null,Proof.Seen),("hello","x","xhello","other",Proof.Seen)})
    Check(HonestFinish.Typing(value,before,after,caret)==want,$"typing {before}→{after} / {caret}");

Same(HonestFinish.TypedLine(Proof.Seen),"Typed.","typed");
Same(HonestFinish.Local("Minimize","Minimize Notes?",true),"Minimized the window.","minimized");
Same(HonestFinish.Local("Maximize","Maximize Notes?",false),"I asked Windows to maximize the window.","not maximized");
Same(HonestFinish.Local("Restore","Restore Notes?",null),"I asked Windows to restore the window.","window gone");
Same(HonestFinish.Local("Restore","Restore Notes?",true),"Restored the window.","restored");
Same(HonestFinish.Local("Open","Open Notepad?",null),"Opening Notepad.","opening");
Same(HonestFinish.Local("Open site","Open https://github.com/ in your browser?",null),"Opening https://github.com/ in your browser.","site");
Same(HonestFinish.Local("Anything","Do it?",null),"I sent the request.","unknown button");
Same(HonestFinish.Sent("zoom in"),"Sent the zoom in shortcut.","zoom");Same(HonestFinish.Sent("page down"),"Sent Page Down.","page");
Same(HonestFinish.Moved("back"),"Went back.","back");

// A busy page: 400 lines before and after, and the text that is hardest to rule out.
string[] many=Enumerable.Range(0,400).Select(i=>$"Row {i} of the quarterly report with some more words in it").ToArray();
var was=See("Big",many,["Save"]);var now=See("Big",[..many.Select(t=>t+" again")],["Save"]);
Finish("save it","ok",now,Click("Save",was));
var times=Enumerable.Range(0,200).Select(_=>{var c=Stopwatch.StartNew();Finish("save it","ok",now,Click("Save",was));return c.Elapsed.TotalMilliseconds;}).Order().ToArray();
Console.WriteLine($"{passed} checks passed. Final line on a page of 400 texts: median {times[100]:F2} ms, slowest {times[^1]:F2} ms.");
return failed==0?0:1;
