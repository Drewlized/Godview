using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The last look at an answer before the person sees or hears it. The parts of the app say exactly what they did or
/// could not check. This puts it in short everyday words, and never makes an answer surer than it was.
/// What the app itself decides from an answer always uses the exact words, so nothing here changes what is done.
/// Quoted names, titles and text stay as they are.
/// </summary>
internal static class PlainAnswer
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    sealed record Rule(Regex Form,string Say);
    static Rule R(string form,string say)=>new(new("^(?:"+form+")$",Options|RegexOptions.Compiled),say);
    // One whole sentence each. "’" in a pattern also stands for "'".
    static readonly Rule[] Rules=new[]{
        // Windows
        ("Maximized (?!the window)(.+)\\.","$1 fills the screen."),("Maximized the window\\.","It fills the screen."),
        ("Restored (?!the window)(.+)\\.","$1 is back."),("Restored the window\\.","It’s back."),("Minimized the window\\.","It’s out of the way."),
        ("Brought (.+) to the front\\.","Here’s $1."),
        ("Already maximized\\.","It’s already as big as it gets."),("Already minimized\\.","It’s already out of the way."),("The window is already at its normal size\\.","It’s already its normal size."),
        ("Already on display \\d+\\.","It’s already there."),("Moved to display \\d+\\.","Moved it over."),
        ("Verified on (?:display .+|its display)\\.",""),
        ("(.+) fills display \\d+\\.","$1 fills that screen."),("Say “make it smaller” first, then I can move it there\\.","Make it smaller first."),
        ("(.+) is open on display \\d+\\.","$1 is open."),
        ("Move (.+) to display (\\d+)\\?","Move $1 to screen $2?"),
        ("Requested tab close\\.","Closing the tab."),("I requested a normal close\\.","I asked it to close."),("The app may be waiting for you\\.","It may be asking you something."),
        ("I couldn’t identify a target window\\.","I can’t tell which window you mean."),("Window not available\\.","I can’t see that window right now."),
        ("Focus the app you want to share and reopen Godview\\.","I can’t see an app in front. Click the one you mean."),
        ("Focus the window you want to change, then bring Godview back with the shortcut\\.","Click the window you mean first."),
        ("(?:The|A) display layout changed\\.|Display layout changed\\.|Displays changed\\.","Your screens changed just now."),
        ("The browser reopened a tab\\.","The tab is back."),
        ("I asked the browser to reopen the last closed tab once\\.","I asked the browser to bring the tab back."),
        ("Close (.+) window\\? (\\d+) are open\\.","Close $1 window?"),
        // Sound, light and connections
        ("Volume up\\.","Louder."),("Volume down\\.","Quieter."),("Audio muted\\.","Sound off."),("Audio unmuted\\.","Sound on."),
        ("Set(ting)? system volume to (\\d+%)(\\.|\\?)","Set$1 the volume to $2$3"),
        ("Turning Wi-Fi off can disconnect this PC from the internet, and online AI stops until it is back\\. Do you want that\\?","Turn Wi-Fi off? That can take this PC off the internet."),
        ("Turning Bluetooth off disconnects Bluetooth headphones, microphones, mice and keyboards\\. Do you want that\\?","Turn Bluetooth off? Wireless headphones, mice and keyboards stop working."),
        ("Restarting Wi-Fi drops the connection for a few seconds\\. Do you want that\\?","Restart Wi-Fi? You’re offline for a few seconds."),
        ("Restarting Bluetooth disconnects Bluetooth headphones, microphones, mice and keyboards for a moment\\. Do you want that\\?","Restart Bluetooth? Wireless headphones, mice and keyboards stop for a moment."),
        ("The volume is \\d+%\\. Set it to (\\d+%)\\? That can be loud\\.","$1 can be loud. Set it anyway?"),
        // The browser
        ("Sent the browser zoom (in|out) shortcut\\.","Zooming $1."),("Sent the browser (?:zoom )?reset(?: zoom)? shortcut\\.","Back to normal size."),
        ("Typed and verified the search text\\.","Typed it."),("Requested the control action\\.","I pressed it, but I can’t see yet if it worked."),
        ("Which visible (.+)\\?","Which $1?"),
        // Questions
        ("Press Enter( in .+)?\\? It can send a message or submit a form\\.","Press Enter$1? That can send something."),
        // Moving files
        ("It is already in that folder\\.","It’s already in there."),
        ("Nothing was moved\\. Skipped (“[^”]*”): that name is already there\\. Should I keep both, with a number added to the new one\\?","There’s already a $1 there. Keep both?"),
        ("Rest the mouse on it while you say “this”, and on the new place while you say “there”\\.","Point at it on “this” and at the new place on “there”."),
        ("I missed the view at your pointer\\.","I didn’t catch what you pointed at."),("Please point again and ask\\.","Point at it once more."),
        ("Another download is running\\. Ask me again when it’s done\\.","Something else is still downloading. This one has to wait for it."),
        ("More than one matching control is near that text\\. Point at the one you want and say “click this”\\.","There are a few of those near that text. Point at the one you want and say “click this”."),
        ("New input stopped the task before activation\\.","You were typing or clicking, so I stopped."),
        ("Use the very large AI for hard questions\\? It needs about (\\d+ GB) of disk and most of a (\\d+ GB) graphics card, and only answers if it’s on this PC\\.","Use the very large AI for hard questions? It needs $1 of disk and most of a $2 graphics card."),
        ("(“[^”]*”) stopped early and I didn’t record its steps\\. Check the result, then ask again if you still want it\\.","$1 stopped early, and I can’t tell how far it got."),
        ("(“[^”]*”) stopped early\\. I don’t save the words you search for or ask me to write, so please ask for it again\\.","$1 stopped early. I don’t keep what you search for or have me write, so I can’t go on with it."),
        ("I typed it, but I can’t see it in the box\\. Look before you say it again\\.","I typed it, but I can’t see it in the box. Take a look first."),
        ("The screen went back already\\. Ask again to try once more\\.","The screen went back already, so nothing changed."),
        ("PowerPoint isn’t installed on this PC, so I can’t do that directly\\. I can only work this way with the PowerPoint desktop app or LibreOffice Impress\\.","That needs PowerPoint or LibreOffice Impress on this PC."),
        ("I can’t connect or disconnect a Bluetooth device by myself yet, so I opened the list\\. The button is next to its name, and Add device is for a new one\\.","I can’t do that by myself yet, so I opened the list. The button is next to its name."),
        ("The (.+) speech model failed SHA-256 verification\\. Verify it in Audio settings\\.","The $1 speech model is damaged. Check it in Audio settings."),
        ("I see more than one place for a file: (.+)\\. Click the right one, then ask me again while its window is open\\. Nothing was attached\\.","There’s more than one place for a file: $1. Click the right one first. Nothing was attached."),
        ("Some entries had changed, so I left them\\. Ask again to see them\\.","Some entries had changed, so I left them."),
        ("That window is closed\\. Ask again with another one\\.","That window is closed now."),
        ("That task stopped more than five minutes ago\\. Please ask for it again\\.","That task stopped a while ago, so I can’t go on with it."),
        ("The window for that task is gone\\. Please ask for it again\\.","The window for that task is gone, so I can’t go on with it."),
        ("I couldn’t read what I should do every time\\. Please tell me again\\.","I didn’t get what I should do every time, so I set nothing up."),
        ("I can’t keep a rule like that\\. Approvals, stop, sending, buying, deleting, installing and passwords always keep their own checks\\. Nothing was saved\\.","I can’t keep a rule like that. Sending, buying, deleting and passwords always need you. Nothing was saved."),
        ("I can’t (“[^”]*”) by myself every time, so I set nothing up\\. I can change the sound, .+ always needs you\\.","I can’t $1 by myself every time, so I set nothing up. Sound, brightness, music and opening things work."),
        // No longer true a moment later
        ("(?:The|That) (?:view or provider|provider) changed\\.|Provider changed\\.","The screen changed just now."),
        ("(?:The )?(?:search )?focus changed(?: before (typing|searching))?\\.","Another window came forward, so I stopped."),
        ("(?:The )?(?:page|link|browser|editor|search text or focus) (?:lost focus|didn’t receive focus|changed)\\. (?:Nothing was inserted|I didn’t submit)\\.","Another window came forward, so I stopped."),
        // A person is never asked to say it again. What to do first is enough.
        ("(?:Please )?(?:ask|try|say it|inspect)(?: me)? again(?: later| in a (?:moment|minute))?\\.|(?:Please )?inspect the window again\\.",""),("Ask(?: me)? again when (you’re ready|it is still|it’s in the right place)\\.","Tell me when $1."),
        ("(.+?)(?: first)?,? (?:then|and) (?:please )?(?:ask|try|point)(?: me)? again\\.","$1 first."),("Check (?:it|the control) before (?:you ask again|retrying)\\.","Have a look at it first."),
        ("I (?:didn’t|did not) (?:retry|repeat it)\\.",""),("(.+) without retrying\\.","$1."),("Review expired\\.","That question is too old now."),
        ("I couldn’t identify (.+)\\.","I couldn’t find $1."),("I couldn’t list the controls in time\\.","I couldn’t read the buttons in time."),("Which of the matching controls do you mean\\?","Which one do you mean?"),
        ("(?:Invalid|Unexpected|Unsupported|Unknown) [\\w ]{3,40}\\.","Something went wrong there, so I stopped."),("That control is out of view\\.","That button is out of view."),("The control is outside this window\\.","That button isn’t in this window."),("Scroll target changed\\.","The page changed just now."),
        ("That control is turned off right now\\.","That button is turned off right now."),("(.+) is offering controls right now\\.","$1 is open right now."),("The (.+) didn’t acknowledge scrolling\\.","The $1 didn’t scroll."),
        ("(?:Window|Screen) sharing is off for this provider\\.","I’m not allowed to look at the screen for this."),("I submitted once but could not verify the results\\.","I searched once, but I can’t see the results."),
        ("I activated the link but couldn’t verify that page in this tab\\.","I pressed the link, but I can’t see that page yet."),("I clicked once but couldn’t verify the destination\\.","I clicked it, but I can’t see that page yet."),
        // That it may have been sent has to stay, or somebody sends it twice.
        ("I sent ((?:the|your|that|this|an?) (?:\\w+ )?(?:message|e-?mail|mail|reply|answer|note|text|file|files|picture|photo|form|order|invitation|comment|post)s?(?: to .+?)?) once,? but (?:couldn’t|could not) (?:verify|confirm) .+\\.","I sent $1, but I can’t see if it arrived."),
        ("I sent (.+) once,? but (?:couldn’t|could not) verify .+\\.","I tried it once, but I can’t see if it worked."),
        ("The (.+) lost focus(?: after .+)?\\.","Another window came forward, so I stopped."),("Windows did not acknowledge the button\\. It may have activated\\.","I pressed the button, but I can’t see if it worked."),
        ("There is more than one control with that name now, so I pressed nothing\\.","There’s more than one with that name, so I pressed nothing."),("A dialog is open and the requested control is blocked\\.","A small window is in the way."),
        ("That (?:control or its nearby label|control) changed(?: .+)?\\.|A matching control (?:changed|moved)(?: .+)?\\.","The button changed just now."),("(?:Try naming|Try describing) (?:the control|what you see)\\.","Say what’s on the button."),("No visible controls to number\\.","I see no buttons here."),
        ("That spot is a separate control\\.","That’s something else there."),("The display search timed out\\.|(.+) timed out\\.","That took too long."),
        ("Do you want the current tab reloaded or a control inside the page\\?","Do you mean the whole page, or a button on it?"),("That control could change data or permissions\\.","That button could change something important."),
        ("I haven’t verified any field changes\\. Which field should I fill\\?","Which box should I fill in?"),("I stopped before an unverified draft action\\.","I wasn’t sure about the next step, so I stopped."),
        ("Which tab do you mean\\? (?:¿.+\\?|That number has an invalid ending\\.)","Which tab do you mean?"),("Couldn’t verify Paint in front\\.","Paint isn’t in front."),("Screenshot verification failed\\.","The screenshot didn’t work."),
        ("The requested location is outside the visible displays\\.","That spot isn’t on your screens."),("The controls could not be read\\.","I couldn’t read the buttons there."),("Some controls unavailable\\. Use the image\\.","I can’t read every button there."),
        ("Godview cannot control terminals, system prompts or protected apps\\.","I don’t work in that kind of window."),("Back verified by .+\\. Image unavailable\\.","Went back."),
        ("No action taken\\.","Okay, I did nothing."),
        ("I couldn’t verify this action for automatic execution\\.","I wasn’t sure that was safe, so I didn’t do it."),
        ("Unsupported control request\\.|Unknown window request\\.|That is not a launchable target\\.|No valid next step\\.","I can’t do that here."),
        ("Try naming the (?:exact )?control\\.","Say the name of the button."),
    }.Select(x=>R(x.Item1.Replace("’","['’]"),x.Item2)).ToArray();

    // Only in sentences that are surely the app's own report about something that did not work.
    static readonly Regex Own=new(@"^(?:I (?:couldn['’]t|could not|can['’]t|cannot|didn['’]t|did not|need|found|left|stopped|sent|activated|clicked|pressed|requested|lost|wasn['’]t|haven['’]t)\b|(?:That|The|This) (?:[\w'’]+ ){1,4}?(?:changed|moved|is covered|lost|didn['’]t|did not|hasn['’]t|is no longer|isn['’]t|is unavailable|is no longer available|can['’]t|has no)\b)",Options);
    // A word in the name of a file stays, also where the name stands without quotes.
    const string NoFile=@"(?![^“”!?\n]*?\.(?:docx?|pdf|xlsx?|pptx?|txt|png|jpe?g|gif|mp[34]|csv|zip|exe|md|html?|wav|mov|lnk)\b)";
    static readonly (Regex Form,string Say)[] Words=new[]{
        (@"\bI (?:couldn['’]t|could not|can['’]t|cannot) (?:verify|confirm) ","I wasn’t sure about "),(@"\bI wasn’t sure about (that (?!\w+[.,]|\w+ \w+[.,])|if |whether )","I wasn’t sure $1"),
        (@"\b(?:but )(?:couldn['’]t|could not) (?:verify|confirm) (?:it|the result|a change|the results)\b","but I can’t see if it worked"),
        (@"\b(?:but )(?:couldn['’]t|could not) (?:verify|confirm) ","but I wasn’t sure about "),
        (@"\ba unique ","the right "),(@"\bthe requested ","that "),(@"\brequested ",""),(@"\b(?:accessible|independent|ordinary|unambiguous),? ",""),
        (@"\bcontrols\b"+NoFile,"buttons"),(@"\bcontrol\b(?! (?:it|that|this))"+NoFile,"button"),(@"\bdisplays\b"+NoFile,"screens"),(@"\bdisplay\b"+NoFile,"screen"),
        (@"\bactivated\b"+NoFile,"pressed"),(@"\bactivate\b"+NoFile,"press"),(@"\bactivation\b"+NoFile,"that"),(@"\bdestination\b"+NoFile,"page"),(@"\bscroll (?:target|context|range|position)\b","page"),(@"\bscroll page\b","page"),
        (@"\bI (?:didn['’]t|did not) retry\b","I didn’t try again"),(@"\bbefore retrying\b","first"),(@"\bsince inspection\b","just now"),(@"\backnowledge scrolling\b","scroll"),
        (@"\bis (?:unavailable|no longer available)\b","isn’t there anymore"),(@"\bsubmitted\b"+NoFile,"sent"),
    }.Select(x=>(new Regex(x.Item1,Options|RegexOptions.Compiled),x.Item2)).ToArray();

    // Full stops inside quotes, numbers and names such as "Example.com" don't end a sentence.
    static readonly Regex Sentence=new(@"(?:“[^”]*”|[^“.?!\n]|[.?!](?=[^\s”]))+[.?!]*[ \n]*|[^\n]*\n+|.+",RegexOptions.CultureInvariant|RegexOptions.Compiled);
    // A question and the reason for it are one thing.
    static readonly Regex[] Pairs=Rules.Where(r=>Regex.IsMatch(r.Form.ToString(),@"\\[.?] ")).Select(r=>r.Form).ToArray();

    /// <summary>What to show and say for an answer. The request helps where the answer alone says too little.</summary>
    internal static string Of(string answer,string request="",DateTime? today=null)
    {
        if(answer.Length is 0 or >1500 || answer[0] is '{' or '[')return answer;
        const string stopped="Stopped · ";
        if(answer.StartsWith(stopped,StringComparison.Ordinal))return Of(answer[stopped.Length..],request,today) is {Length:>0} rest?stopped+rest:answer;
        var parts=Sentence.Matches(answer).Select(m=>m.Value).ToList();
        var said=new List<string>();
        for(int i=0;i<parts.Count;i++){
            string? done=null;
            // Three sentences, then two, then one.
            for(int n=Math.Min(3,parts.Count-i);n>0 && done==null;n--){
                string text=string.Concat(parts.Skip(i).Take(n)),core=text.TrimEnd();
                if(n>1 && !Pairs.Any(p=>p.IsMatch(core)))continue;
                foreach(var r in Rules)if(r.Form.Match(core) is {Success:true} m){done=m.Result(r.Say)+(m.Result(r.Say)==""?"":text[core.Length..]);i+=n-1;break;}
            }
            said.Add(done??Reword(parts[i],request,today??DateTime.Now));
        }
        string all=Together(string.Concat(said)).Trim();
        return all==""?answer.Contains("again",StringComparison.OrdinalIgnoreCase)?"That didn’t work.":answer:all;
    }
    static string Reword(string text,string request,DateTime today)
    {
        string core=text.TrimEnd(),end=text[core.Length..];
        // "A little darker" is answered with that. A number only comes back when the person said one or asked for it.
        if(Regex.Match(core,@"^(?:Brightness (?:on \d+ screens )?now reads|(?<v>System volume is)) (?<n>\d+) ?%(?<m> and muted)?\.$",Options) is {Success:true} level)
            return Level(level.Groups["v"].Success,int.Parse(level.Groups["n"].Value,CultureInfo.InvariantCulture),level.Groups["m"].Success,request)+end;
        if(Regex.Match(core,@"^(?<who>.+?) (?<is>is|was|will be) (?<day>Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday), (?<date>[A-Z][a-z]+ \d{1,2}), (?<year>\d{4})\.$") is {Success:true} day &&
            DateTime.TryParseExact(day.Groups["date"].Value+", "+day.Groups["year"].Value,"MMMM d, yyyy",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)){
            string who=day.Groups["who"].Value,named=day.Groups["day"].Value;
            bool near=Math.Abs((date-today).TotalDays)<200;
            return (who=="Today"?"It’s":who+" "+day.Groups["is"].Value)+" "+(who.EndsWith(named,StringComparison.OrdinalIgnoreCase)?"":named+", ")+day.Groups["date"].Value+(near?"":", "+day.Groups["year"].Value)+"."+end;
        }
        if(!Own.IsMatch(core))return text;
        // Names in quotes stay as they are.
        var pieces=Regex.Split(core,"(“[^”]*”)");
        for(int i=0;i<pieces.Length;i+=2)foreach(var (form,say) in Words)pieces[i]=form.Replace(pieces[i],say);
        return string.Concat(pieces)+end;
    }
    static string Level(bool sound,int now,bool muted,string request)
    {
        const string numbers=@"\d|\b(?:percent|half|full|maximum|minimum|max|what|how|check|ten|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred)\b";
        bool Has(string words)=>Regex.IsMatch(request,words,Options);
        string plain=(sound?"The volume is ":"Brightness is at ")+now+"%"+(muted?", but the sound is off.":".");
        if(muted)return Has(@"\b(?:mute|silence|silent|shush|sound off)\b") && !Has("unmute")?"Sound off.":plain;
        if(sound && Has(@"\b(?:unmute|sound (?:back )?on)\b"))return "Sound on.";
        if(Has(numbers))return plain;
        bool down=Has(@"\b(?:darker|quieter|softer|down|dim(?:mer)?|lower|less|decrease|reduce|too (?:bright|loud))\b"),up=Has(@"\b(?:brighter|louder|up|raise|higher|more|increase|too (?:dark|quiet))\b");
        if(up==down)return plain;
        return up?now>=100?sound?"That’s as loud as it goes.":"That’s as bright as it goes.":sound?"Louder.":"Brighter.":now<=0?sound?"The sound is all the way down.":"That’s as dark as it goes.":sound?"Quieter.":"Darker.";
    }
    // "Opening Word. Opening Excel. Opening Notepad." is "Opening Word, Excel and Notepad."
    static readonly Regex Row=new(@"(?<![^\s])(?<do>Opening|Closed|Minimized) (?<x>[^.“”?!]{1,40})\.(?: \k<do> (?<x>[^.“”?!]{1,40})\.)+",RegexOptions.CultureInvariant|RegexOptions.Compiled);
    static readonly Regex Twice=new(@"(?<![^\s])(?<s>[^.?!“”]{3,90}[.?!])(?: \k<s>)+(?!\S)",RegexOptions.CultureInvariant|RegexOptions.Compiled);
    static string Together(string text)
    {
        text=Row.Replace(text,m=>{var x=m.Groups["x"].Captures.Select(c=>c.Value).ToArray();return m.Groups["do"].Value+" "+string.Join(", ",x[..^1])+" and "+x[^1]+".";});
        return Twice.Replace(text,"${s}");
    }

    /// <summary>What to say about a fault. The app's own reasons are kept. The words of .NET and Windows are for the log.</summary>
    internal static string Fault(Exception ex)
    {
        if(ex is AggregateException {InnerException:{} inner})ex=inner;
        // An error type of .NET itself. InvalidOperationException and plain ArgumentException carry the app's own words.
        if(ex is NotImplementedException or NullReferenceException or IndexOutOfRangeException or KeyNotFoundException or InvalidCastException or ArgumentNullException or ArgumentOutOfRangeException or FormatException or ArithmeticException or
            ObjectDisposedException or NotSupportedException or System.Runtime.InteropServices.ExternalException or TypeInitializationException or MissingMemberException)return Odd;
        return Machine.IsMatch(ex.Message)?Odd:Of(ex.Message);
    }
    internal const string Odd="Something went wrong there, so I stopped.";
    static readonly Regex Machine=new(@"\b(?:0x[0-9a-f]{4,}|HRESULT|Parameter '|System\.|Sequence contains|Collection was modified|Object reference|Nullable object|calling thread|cross-thread|Element not (?:found|enabled)|RPC server)\b|Exception\b",Options|RegexOptions.Compiled);
}
