using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

internal enum JobPlace{Open,Private,Protected}
// What Windows says about the control under one press. Page: inside a web page, not the
// browser's own buttons. Site: the address of the page before the press took effect. Box: as in ShownStep.
// Opens: the press opens (true) or closes (false) a menu or a part of the window.
internal sealed record SeenPress(string App,string AppName,string Role,string Name,string Id="",string Near="",
    bool? On=null,bool Browser=false,bool Page=false,string Site="",bool Secret=false,string Box="",bool? Opens=null);
// The field that has the keyboard. Text is null when it must not be read or can't be.
internal sealed record SeenField(string Key,string App,string AppName,string Role,string Name,string Id,string Near,
    string? Text,bool Secret=false,bool Browser=false,bool Page=false,string Site="",string Box="");
internal enum PressKind{Left,Double,Right,Drag}

// Turns what was seen into steps. It knows nothing about positions, and keeps the words
// that were typed only in memory, apart from the steps, until the person says what to do with them.
internal sealed class JobRecorder{
    internal const long CausedMs=8000;
    readonly List<ShownStep> steps=new();
    readonly Dictionary<int,string> words=new();
    SeenField? field;
    string before="",last="";
    int fieldStep=-1,left,dragged;
    bool cleared,addressTyped,away,pasting,mixed;
    long changed=long.MinValue; // When the last change of the text was seen.
    JobPlace place;
    string site="",siteApp="",mark="";
    long pressed=long.MinValue/2;
    string front="",frontName="";

    internal int Count=>steps.Count;
    // Presses on things without a name. They are not in the job, and the person is told so.
    internal int LeftOut=>left;
    internal bool Full=>steps.Count>=JobRules.MaxSteps;
    internal bool Watching=>!away && place==JobPlace.Open;
    internal string State=>away?"Not looking":place switch{JobPlace.Private=>"Private, not learning this",JobPlace.Protected=>"I don’t learn this app",_=>"Watching"};

    void Add(ShownStep step){
        if(Full)return;
        if(step.Name.Length>300 || step.Id.Length>300)step=new(JobDo.Yours,step.App,step.AppName,Name:"press the one you need");
        // One private part is one step, however much happens in it.
        if(step.Do==JobDo.Yours && steps.LastOrDefault() is {Do:JobDo.Yours} same && same.Name==step.Name)return;
        steps.Add(step);
    }
    void Yours(string what="",string app="",string name="")=>Add(new(JobDo.Yours,app,name,Name:what));

    // Something the person has to do, such as opening a file from the desktop.
    internal void Ask(string what){if(Watching)Yours(what);}
    // Something happened to a file that the person had selected. How they did it, by dragging, a menu or keys,
    // is not worth keeping, so the presses in File Explorer that led to it go.
    // Its time tells which keys came before it was noticed.
    long filed=long.MinValue;
    internal void File(FileStep did,long noticed=long.MinValue){
        if(!Watching)return;
        filed=noticed;
        dragged=0;
        if(field?.App=="explorer")EndField();
        int end=steps.Count;
        while(end>0 && steps[end-1].App!="explorer")end--;
        // What came after belongs to another app, and stays after it.
        if(end==0 || steps.FindLastIndex(s=>s.Do==JobDo.File)>=end)end=steps.Count;
        int from=end;
        while(from>0 && steps[from-1] is {App:"explorer",Do:not JobDo.File})from--;
        int moved=1-(end-from);
        if(steps.Count+moved>JobRules.MaxSteps)return;
        var kept=words.ToArray();words.Clear();
        foreach(var (at,text) in kept)if(at<from)words[at]=text;else if(at>=end)words[at+moved]=text;
        steps.RemoveRange(from,end-from);
        if(fieldStep>=end)fieldStep+=moved;
        steps.Insert(from,new(JobDo.File,"explorer","File Explorer",File:did));
    }
    internal void Away(bool on){
        if(away==on)return;
        // Words that are half typed here and half while looking away are not kept.
        words.Remove(fieldStep);
        EndField();
        away=on;
        if(on)Yours();
    }
    // Which window is in front. A private one leaves one step that says only that there was one.
    internal void Front(string app,string name,JobPlace now){
        if(now!=JobPlace.Open){
            DropField();
            if(place==JobPlace.Open && !away)Yours();
            place=now;
            // Nothing about a private window is kept, also not which app it was.
            front=frontName="";
            return;
        }
        place=now;front=app;frontName=name;
    }
    // Called whenever the address of the page in front was read.
    // The page itself is told apart by a mark, because the part after "?" is not kept.
    internal void Page(string app,string address,long at,string marked=""){
        if(!Watching || address.Length==0)return;
        mark=marked;
        if(address==site && app==siteApp)return;
        bool caused=siteApp==app && site.Length>0 && at-pressed<CausedMs && !addressTyped;
        bool first=siteApp!=app || site.Length==0;
        site=address;siteApp=app;
        // A press led here, so the press is the step.
        if(caused){pending=null;return;}
        if(first || !addressTyped){if(first || pending!=null)pending=(app,address);addressTyped=false;return;}
        addressTyped=false;pending=null;
        Went(app,address);
    }
    // The page the person started on is a step only once something is done there.
    (string App,string Address)? pending;
    void Went(string app,string address){
        string name=front==app?frontName:app;
        if(JobRules.WebSearch(address))Yours("search the web for what you need",app,name);
        else Add(new(JobDo.Go,app,name,Site:address));
    }
    void Arrived(string app){
        if(pending is not {} p || p.App!=app)return;
        pending=null;Went(p.App,p.Address);
    }

    internal void Press(SeenPress? c,PressKind kind,long at){
        if(!Watching || Full)return;
        bool same=c!=null && field!=null && c.Role is "Edit" or "Document";
        if(!same)EndField();
        if(c==null){left++;return;}
        if(c.Role is "Edit" or "Document" or "TitleBar" or "ScrollBar" or "Thumb")return; // Placing the cursor, scrolling and moving a window.
        if(c.Browser && !c.Page){
            // Another tab. What matters is the page it shows, not its changing title.
            // A suggestion under the address bar says what was searched for.
            if(c.Role is "TabItem" or "ListItem"){addressTyped=true;return;}
        }else if(c.Browser)Arrived(c.App);
        if(c.Secret || JobRules.PrivateName(c.Name) || JobRules.PrivateName(c.Near)){Yours("",c.App,c.AppName);return;}
        if(kind==PressKind.Right){Yours("right-click "+(JobRules.Content(c.Role,c.Name,c.App,SiteOf(c.App,c.Page))?"the one you need":Short(c.Name)),c.App,c.AppName);return;}
        // Dragging a file is known by where the file went. If nothing is seen to have moved, it counts as left out.
        if(kind==PressKind.Drag){if(c.App=="explorer")dragged++;else left++;return;}
        if(JobRules.Content(c.Role,c.Name,c.App,SiteOf(c.App,c.Page))){pressed=at;Yours(c.Role is "ListItem" or "DataItem" or "TreeItem"?"choose the one you need in the list":c.Role=="Hyperlink"?"press the link you need":"press the one you need",c.App,c.AppName);return;}
        if(c.Name.Trim().Length==0){Yours("press the button without a name",c.App,c.AppName);return;}
        if(c.Role is "Slider" or "Spinner"){Yours("set "+Short(c.Name),c.App,c.AppName);return;}
        if(JobRules.Pays(c.Name)){Yours("press "+Short(c.Name)+", because I never pay",c.App,c.AppName);return;}
        pressed=at;
        var step=new ShownStep(c.On!=null?JobDo.Set:JobDo.Press,c.App,c.AppName,c.Role,c.Name,c.Id,JobRules.Near(c.Near,c.App,SiteOf(c.App,c.Page)),On:c.On??c.Opens,Site:On(c.App,c.Browser && c.Page),Mark:MarkOf(c.App,c.Browser && c.Page),Box:c.Box);
        // The first press of a double click was already noted.
        if(kind==PressKind.Double){
            if(steps.LastOrDefault() is {} prior && prior with{Do=JobDo.Open,On=null}==step with{Do=JobDo.Open,On=null}){
                if(c.Role is "ListItem" or "DataItem" or "TreeItem")steps[^1]=prior with{Do=JobDo.Open};
                else if(step.Do==JobDo.Set)steps[^1]=step;
                else Add(step);
                return;
            }
            if(c.Role is "ListItem" or "DataItem" or "TreeItem")step=step with{Do=JobDo.Open};
        }
        // The same box twice is one wish: how it was left.
        if(step.Do==JobDo.Set && steps.LastOrDefault() is {Do:JobDo.Set} set && set with{On=step.On}==step){steps[^1]=step;return;}
        // Choosing the same row or option again changes nothing.
        if(step.Do==JobDo.Press && c.Role is "ListItem" or "DataItem" or "TreeItem" or "RadioButton" or "TabItem" && steps.LastOrDefault()==step)return;
        Add(step);
    }
    string SiteOf(string app,bool page)=>page && app==siteApp?site:"";
    // Which page, or for the field for messages which chat.
    string MarkOf(string app,bool page,string field="")=>page && app==siteApp?mark:JobRules.Partner(field)!=field.Trim()?JobRules.Hash(JobRules.Uncounted(field)):"";
    string On(string app,bool page)=>page && app==siteApp?JobRules.Origin(site):"";
    static bool Hidden(string label)=>JobRules.Private(label) || JobRules.PrivateName(label);
    static string Short(string name)=>name.Trim().Length==0?"it":"“"+(name.Length>60?name[..59]+"…":name.Trim())+"”";

    // Called a few times a second with the field that has the keyboard, or null.
    internal void Field(SeenField? f,long at=long.MinValue){
        if(!Watching){DropField();return;}
        if(f==null || field==null || f.Key!=field.Key)EndField();
        if(f==null)return;
        if(f.Browser && !f.Page){
            // The address bar. Only that it was used matters: the page that follows is the step.
            if(field==null){field=f;before=last=f.Text??"";}
            else if((f.Text??"")!=before)addressTyped=true;
            return;
        }
        if(f.Secret || Hidden(f.Name) || Hidden(f.Id) || Hidden(f.Near)){
            if(field?.Key==f.Key)return;
            field=f with{Text=null,Secret=true};before=last="";
            Yours("",f.App,f.AppName);
            return;
        }
        if(field==null){field=f;before=last=f.Text??"";cleared=pasting=false;fieldStep=-1;
            // Text that was there already was not typed here, or it was typed while I looked away.
            mixed=before.Length>0;return;}
        string text=f.Text??"";
        if(text==last)return;
        // What a paste or cut did is that step's work. Words that hold pasted text are not the person's own.
        if(pasting){pasting=false;mixed=true;before=last=text;fieldStep=-1;return;}
        if(text.Length==0 && last.Length>0){cleared=true;mixed=false;last="";words.Remove(fieldStep);return;} // Sent, or emptied. The last letters may have been missed.
        cleared=false;last=text;changed=at;
        NoteField();
    }
    // The step is made while typing, so a key such as Enter comes after it.
    int typed0; // Changes of the text before the last one, in this step.
    void NoteField(){
        typed0=fieldStep<0?0:typed0+1;
        if(field is not {} f)return;
        if(f.Role=="Document"){if(fieldStep<0){if(f.Browser)Arrived(f.App);Yours("write in the document",f.App,f.AppName);fieldStep=0;}return;}
        if(fieldStep<0){
            if(f.Browser)Arrived(f.App);
            // Typing on in the same field after choosing a suggestion is still one step.
            if(Full)return;
            Add(new(JobDo.Fill,f.App,f.AppName,f.Role,JobRules.Partner(f.Name),f.Id,JobRules.Near(f.Near,f.App,SiteOf(f.App,f.Page)),Site:On(f.App,f.Browser && f.Page),Mark:MarkOf(f.App,f.Browser && f.Page,f.Name),Box:f.Box));fieldStep=steps.Count-1;
        }
        // Checked at every reading, because the window can become private at any moment.
        if(mixed || !JobRules.Typeable(last) || JobRules.PrivateText(last) || f.Name.Trim().Length==0 && JobRules.LikePassword(last))words.Remove(fieldStep);else words[fieldStep]=last;
    }
    void EndField(){
        if(field is {Secret:false,Role:not "Document"} f && fieldStep>=0 && fieldStep<steps.Count && steps[fieldStep].Do==JobDo.Fill){
            // Unchanged in the end, and nothing was sent from it: not a step.
            if(!cleared && last==before && fieldStep==steps.Count-1){steps.RemoveAt(fieldStep);words.Remove(fieldStep);}
        }
        DropField();
    }
    void DropField(){field=null;before=last="";fieldStep=-1;cleared=pasting=mixed=false;}

    internal void Key(string key,SeenPress? where,long at){
        if(!Watching || Full || where==null)return;
        if(field is {Secret:true} || where.Secret || where.Role is "Edit" or "ComboBox" && Hidden(where.Name))return;
        if(where.Browser && !where.Page && where.Role=="Edit"){if(key=="Enter")addressTyped=true;return;}
        // The Enter that ended a new name, read only after the new name was seen.
        if(where.App=="explorer" && at<=filed && key is "Enter" or "Ctrl+X" or "Ctrl+V")return;
        // In a document, Enter is part of the writing.
        if(where.Role=="Document" && key=="Enter")return;
        if(where.Browser && where.Page)Arrived(where.App);
        pressed=at;
        if(key is "Ctrl+V" or "Ctrl+X"){
            // What it did can be seen before the key itself is told. Then that change was no typing.
            if(field!=null && changed>=at){
                if(fieldStep>=0 && fieldStep==steps.Count-1 && steps[fieldStep].Do==JobDo.Fill){words.Remove(fieldStep);if(typed0==0)steps.RemoveAt(fieldStep);}
                mixed=true;before=last;fieldStep=-1;changed=long.MinValue;
            }else pasting=true;
        }
        // Place is the field the key went to, so repeating it can go there first.
        bool typed=where.Role is "Edit" or "ComboBox";
        Add(new(JobDo.Key,where.App,where.AppName,typed?where.Role:"",key,typed?where.Id:"",typed?JobRules.Partner(where.Name):"",Site:On(where.App,where.Browser && where.Page),Mark:MarkOf(where.App,where.Browser && where.Page,typed?where.Name:""),Box:where.Box));
    }

    internal sealed record Draft(List<ShownStep> Steps,Dictionary<int,string> Words,int LeftOut);
    internal Draft Finish(){
        EndField();
        // Ending in another app, such as a player that was only opened, is a step too.
        if(Watching && front.Length>0 && steps.Count>0 && steps[^1].App!=front && !Full)
            steps.Add(new(JobDo.Show,front,frontName));
        else if(steps.Count==0 && Watching && pending is {} p)Went(p.App,p.Address);
        // A private part at the very end asks for nothing any more, but it says what is missing.
        var draft=new Draft(JobSlots.Link(steps,words),words.Where(w=>w.Key<steps.Count && steps[w.Key].Do==JobDo.Fill).ToDictionary(w=>w.Key,w=>w.Value),left+dragged);
        words.Clear();
        return draft;
    }
}
