using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>An editing key the person named: "paste", "undo", "press escape". Nothing else in the app adds a key to a request.</summary>
internal sealed record KeyRequest(string Name,int Key,bool Ctrl=false,bool Shift=false,int Times=1)
{
    internal const string Unsupported="I can’t press that key combination by voice yet.";
    internal bool Edits=>Ctrl && Key is 'V' or 'X' or 'Z' or 'Y' || Name is "Backspace" or "Delete";
    internal string Said=>Name+(Times>1?$" {Times} times":"");

    /// <summary>Null means the words are not about a key. A null Key with a reply means it is one the app does not press.</summary>
    internal static (KeyRequest? Key,string? Reply)? Read(string text)
    {
        if(text.Length>90 || text.IndexOfAny(['"','“','”'])>=0 || WindowsControl.OnlyAsks(text))return null;
        string q=WindowsSettings.RequestWords(text);
        q=Regex.Replace(q,"^(?:(?:can|could|would|will) you|go ahead and|ok|okay|now|orbit|godview) (?:please |just )?","");
        int times=1;
        var count=Regex.Match(q," (?:(?<n>twice|once|three|four|five|six|seven|eight|nine|ten|two|\\d{1,2}) times?|twice|once)$");
        if(count.Success){
            string n=count.Groups["n"].Success?count.Groups["n"].Value:count.Value.Trim();
            times=n switch{"once"=>1,"twice"=>2,_=>int.TryParse(n,out int d)?d:Array.IndexOf(["zero","one","two","three","four","five","six","seven","eight","nine","ten"],n)};
            if(times is <1 or >20)return null;
            q=q[..count.Index];
        }
        KeyRequest? edit=q switch{
            _ when Regex.IsMatch(q,"^paste(?: (?:it|that|this|the text|the link|my clipboard|the clipboard|what i copied|from (?:the|my) clipboard))?(?: (?:here|in here|in there|there|in))?$")=>new("Ctrl+V",'V',true),
            _ when Regex.IsMatch(q,"^undo(?: (?:it|that|this|my typing|the typing|the last (?:change|edit|action|thing)|my last (?:change|edit)|the paste|that paste))?$")=>new("Ctrl+Z",'Z',true),
            _ when Regex.IsMatch(q,"^redo(?: (?:it|that|this|the last (?:change|edit)))?$")=>new("Ctrl+Y",'Y',true),
            _ when Regex.IsMatch(q,"^cut (?:it|that|this|the selection|(?:the|this|that) (?:selected )?text)$")=>new("Ctrl+X",'X',true),
            _ when Regex.IsMatch(q,"^(?:select|highlight) (?:all(?: of (?:it|this|that|the text))?|everything|all the text|the whole (?:thing|page|document))$")=>new("Ctrl+A",'A',true),
            _ when Regex.IsMatch(q,"^save(?: (?:it|this|my work|my changes|the changes|(?:this|the|my) (?:file|document|doc|spreadsheet|presentation)))?$")=>new("Ctrl+S",'S',true),
            _ when Regex.Match(q,"^(?:scroll|go) (?:all the way )?(?:back )?(?:up |down )?to the (?:very )?(?<end>top|bottom|end)(?: of (?:the|this) (?:page|document|site|website))?$|^scroll all the way (?<end>up|down)$|^scroll (?<end>up|down) all the way$") is {Success:true} far=>
                far.Groups["end"].Value is "top" or "up"?new("Ctrl+Home",36,true):new("Ctrl+End",35,true),
            _=>null};
        if(edit!=null)return times>5?null:(edit with{Times=times},null);
        if(Regex.IsMatch(q,"^dismiss(?: (?:it|this|that|(?:the|this|that) (?:pop ?up|dialog|dialogue|menu|box|message)))?$"))return (new("Escape",27),null);

        var press=Regex.Match(q,"^(?:(?:press|hit|push|tap) (?:the )?)?(?<key>.+?)(?<word> (?:key|button|bar))?$");
        bool verb=Regex.IsMatch(q,"^(?:press|hit|push|tap) "),said=press.Groups["word"].Value is " key" or " bar";
        string key=press.Groups["key"].Value;
        if(press.Groups["word"].Value==" button")return null;
        var chord=Regex.Match(key,"^(?:ctrl|control|command) (?:plus |and )?(?<letter>[a-z])$");
        if(chord.Success && (verb || said || chord.Value.StartsWith("ctrl") || chord.Value.StartsWith("control"))){
            char c=char.ToUpperInvariant(chord.Groups["letter"].Value[0]);
            return "ACVXZYSFBIU".Contains(c)?(new("Ctrl+"+c,c,true,Times:times),null):(null,Unsupported);
        }
        if(verb && Regex.IsMatch(key,"^(?:(?:ctrl|control|alt|shift|windows|win|command) (?:plus |and )?)+(?:[a-z]|f ?\\d+|enter|return|delete|backspace|tab|escape|space|home|end|up|down|left|right)$"))return (null,Unsupported);
        KeyRequest? named=key switch{
            "escape" or "esc"=>new("Escape",27),
            "space" or "spacebar" or "space bar"=>new("Space",32),
            "backspace" or "back space"=>new("Backspace",8),
            "enter" or "return"=>new("Enter",13),
            "delete"=>new("Delete",46),
            "tab"=>new("Tab",9),"shift tab"=>new("Shift+Tab",9,Shift:true),
            "up arrow" or "arrow up"=>new("Up",38),"down arrow" or "arrow down"=>new("Down",40),"left arrow" or "arrow left"=>new("Left",37),"right arrow" or "arrow right"=>new("Right",39),
            "home" when said=>new("Home",36),"end" when said=>new("End",35),"page up" when said=>new("Page Up",33),"page down" when said=>new("Page Down",34),
            _ when Regex.Match(key,"^f ?(1[0-2]|[1-9])$") is {Success:true} f && (verb || said)=>new("F"+f.Groups[1].Value,111+int.Parse(f.Groups[1].Value)),
            _=>null};
        // Bare words such as "delete", "home" and "return" mean too many other things.
        if(named==null || !verb && !said && key is not ("escape" or "backspace" or "back space"))return null;
        // One Enter for one request, always.
        return named.Name=="Enter" && times>1?null:(named with{Times=times},null);
    }

    /// <summary>What to ask before pressing, or null. Anything that can send, delete or press a button is a question.</summary>
    internal string? Question(string app,bool field,bool selection,bool explorer,string button)
    {
        string where=app.Length>0?" in "+app:"";
        if(Name=="Enter")return $"Press Enter{where}? It can send a message or submit a form.";
        if(Name=="Space" && button.Length>0)return $"Press Space on “{button}”{where}? It can press that button.";
        if(explorer && Edits)return $"Press {Said} in File Explorer? It can move, bring back or delete files.";
        if(Name is "Backspace" or "Delete" && (!field || selection || Times>5))
            return $"Press {Said}{where}? It can delete what is selected.";
        return null;
    }
}

public static partial class Desktop
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int CountClipboardFormats();
    /// <summary>Whether the keyboard is in a password field, in any app. Slow apps can hold this up, so never on the interface thread.</summary>
    internal static bool KeyboardInSecret(){
        try{return AutomationElement.FocusedElement is {} a && a.Current.IsPassword;}
        catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return true;} // Not known, so the words stay hidden.
    }
    internal sealed record KeyTarget(nint Handle,uint Process,string App,string Element,bool Field,bool Secret,bool Selection,bool Explorer,string Button);
    internal static KeyTarget ReadKeyTarget(nint h)
    {
        uint pid=Check(h);
        // A typed request leaves this app in front. Only the target's own cursor counts.
        Focus(h);
        string process=ProcessName(pid),id="",button="";
        bool field=false,secret=false,selection=true;
        var a=AutomationElement.FocusedElement;
        if(a!=null && InWindow(h,a)){
            id=string.Join('.',a.GetRuntimeId());
            var type=a.Current.ControlType;
            secret=a.Current.IsPassword;
            field=(type==ControlType.Edit || type==ControlType.Document) && a.Current.IsEnabled &&
                (a.TryGetCurrentPattern(ValuePattern.Pattern,out var value)?!((ValuePattern)value).Current.IsReadOnly:type==ControlType.Edit || process is "notepad" or "winword" or "wordpad");
            // An unreadable selection counts as one, so the key asks.
            if(field)selection=HasSelection(a)??true;
            if(type==ControlType.Button || type==ControlType.SplitButton || type==ControlType.CheckBox || type==ControlType.RadioButton || type==ControlType.Hyperlink || type==ControlType.MenuItem || type==ControlType.ListItem)
                button=Clean(a.Current.Name??"",60) is {Length:>0} label?label:"this control";
            // Pages and drawn programs make buttons out of anything. Only a name that sends, deletes or ends something asks there.
            else if((type==ControlType.Custom || type==ControlType.Group || type==ControlType.Image || type==ControlType.Text) && Clean(a.Current.Name??"",60) is var drawn && SpaceActs(drawn))button=drawn;
        }
        return new(h,pid,process=="explorer"?"File Explorer":AppLabel(process,Name(h),pid),id,field,secret,selection,process=="explorer",button);
    }
    internal static bool SpaceActs(string name)=>name.Length is >0 and <=40 && (LastingEffect(name) || UnclearCommand("Button",name));
    // "Letter - Word" is Word. The page or document name itself stays out of the question.
    internal static string AppLabel(string process,string title,uint pid=0)=>
        process switch{"chrome"=>"Chrome","msedge"=>"Edge","firefox"=>"Firefox","brave"=>"Brave","winword"=>"Word","excel"=>"Excel","powerpnt"=>"PowerPoint","notepad"=>"Notepad","mspaint"=>"Paint","calculatorapp" or "calculator" or "win32calc"=>"Calculator",
            "wordpad"=>"WordPad","olk"=>"Outlook","microsoft.photos"=>"Photos","acrord32" or "acrobat"=>"Acrobat",
            // Store apps share one host program. Their own name ends the title.
            "applicationframehost"=>Regex.Split(title,@"\s[-–—]\s")[^1] is {Length:>0} name?Clean(name,40):"this app",
            _=>Apps.CanonicalName(process) ?? ProgramLabel(pid) ?? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(process.Replace('-',' ').Replace('_',' '))};
    /// <summary>Presses exactly the named key. The window, and after a question the focused control, must still be the same.</summary>
    internal static string PressKey(KeyRequest key,KeyTarget seen,bool asked,CancellationToken ct,Action guard,Action<Action>? escape=null)
    {
        if(key.Key=='V' && key.Ctrl && CountClipboardFormats()==0)return "The clipboard is empty.";
        Focus(seen.Handle);RequireFocus(seen.Handle);
        var now=ReadKeyTarget(seen.Handle);
        if(now.Process!=seen.Process || asked && now.Element!=seen.Element)return "The cursor moved to something else, so I pressed nothing. Ask me again when it’s in the right place.";
        if(now.Secret)return "That’s a password box. I leave those to you.";
        // What needed no question a moment ago may need one now.
        if(!asked && key.Question(now.App,now.Field,now.Selection,now.Explorer,now.Button)!=null)return "The cursor moved, so I pressed nothing. Ask me again.";
        ct.ThrowIfCancellationRequested();guard();
        for(int i=0;i<key.Times;i++){
            ct.ThrowIfCancellationRequested();RequireFocus(seen.Handle);
            // Arrows, Home, End, Page keys and Delete are extended keys.
            int extended=key.Key is >=33 and <=40 or 46?1:0;
            var down=new System.Collections.Generic.List<Input>();
            if(key.Ctrl)down.Add(Key(17));
            if(key.Shift)down.Add(Key(16));
            down.Add(Key(key.Key,extended));down.Add(Key(key.Key,extended|2));
            if(key.Shift)down.Add(Key(16,2));
            if(key.Ctrl)down.Add(Key(17,2));
            // GODVIEW's own stop key has to step aside, or the app never gets this one.
            if(key.Key==27 && escape!=null)escape(()=>Send(down.ToArray()));
            else Send(down.ToArray());
            if(key.Times>1)ct.WaitHandle.WaitOne(40);
        }
        return "Pressed "+key.Said+" in "+now.App+".";
    }
}
