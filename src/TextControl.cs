using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace DrewOrbit;

// Changes one part of the text where the cursor is. Windows says what the text is and what is selected. GODVIEW selects exactly
// the wanted part, types over it like a person, so that the app's own Ctrl+Z keeps working, and then reads all of the text again.
public static partial class Desktop
{
    const int LongestText=100000;
    /// <summary>The text box with the cursor. Refuse says why it is left alone.</summary>
    internal sealed record TextSpot(IntPtr Window,uint Pid,string Process,AutomationElement Field,string Text,int Start,int Length,string? Refuse=null);

    static readonly Regex Editors=new(@"^(?:notepad|winword|wordpad|soffice(?:\.bin)?)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex WebPages=new(@"^(?:chrome|msedge|brave|opera|vivaldi|firefox)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex Styled=new(@"^(?:winword|wordpad|soffice(?:\.bin)?|chrome|msedge|brave|opera|vivaldi|outlook|olk|onenote)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool TextGone(Exception e)=>e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException;

    /// <summary>Null when the cursor is not in text that can be changed.</summary>
    internal static TextSpot? ReadTextSpot(IntPtr h){
        uint pid=Check(h);string process=ProcessName(pid);
        if(process is "excel" || Hosts.IsMatch(process))return null;
        Focus(h);
        var a=AutomationElement.FocusedElement;
        if(a==null || !InWindow(h,a))return null;
        var c=a.Current;
        if(c.ControlType!=ControlType.Edit && c.ControlType!=ControlType.Document || !c.IsEnabled)return null;
        TextSpot No(string why)=>new(h,pid,process,a,"",0,0,why);
        if(c.IsPassword)return No("That’s a password box. I leave those to you.");
        bool rich=IsRich(c.ClassName);
        if(a.TryGetCurrentPattern(ValuePattern.Pattern,out var value)){if(((ValuePattern)value).Current.IsReadOnly)return null;}
        else if(c.ControlType!=ControlType.Edit && !rich && !Editors.IsMatch(process))return null;
        // The name of a document can hold any word. The name of a box says what it is for.
        if(c.ControlType==ControlType.Edit && !Editors.IsMatch(process)){
            string named=Regex.Replace(Regex.Replace(c.Name+" "+c.HelpText+" "+c.AutomationId,@"(?<=\p{Ll})(?=\p{Lu})"," "),@"[_\-]+"," ");
            if(Protected.IsMatch(named))return No("That box can hold something private, so I leave it alone.");
        }
        if(!a.TryGetCurrentPattern(TextPattern.Pattern,out var found))return No("This app doesn’t let me change only a part of that text.");
        var pattern=(TextPattern)found;
        string raw=pattern.DocumentRange.GetText(LongestText+1);
        if(raw.Length>LongestText)return No("That text is too long for me to change safely.");
        string text=TextEdit.Flat(raw);
        var chosen=pattern.GetSelection();
        if(chosen.Length==0)return new(h,pid,process,a,text,text.Length,0);
        int start=Math.Min(text.Length,Before(pattern,chosen[0]));
        return new(h,pid,process,a,text,start,Math.Min(text.Length-start,TextEdit.Flat(chosen[0].GetText(-1)).Length));
    }
    // An ordinary text box that says it has many lines and wants the Enter key for itself.
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int BoxStyle(IntPtr h,int which);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern IntPtr PutLines(IntPtr h,uint message,nuint undo,string words,uint how,uint wait,out nuint result);
    static bool TakesEnter(TextSpot spot)=>spot.Field.Current is {NativeWindowHandle:not 0} c && c.ClassName.Contains("edit",StringComparison.OrdinalIgnoreCase) && (BoxStyle(c.NativeWindowHandle,-16)&0x1004)==0x1004;
    static bool IsRich(string? name)=>name!=null && name.Contains("rich",StringComparison.OrdinalIgnoreCase) && name.Contains("edit",StringComparison.OrdinalIgnoreCase);
    static TextPattern Texts(TextSpot spot)=>(TextPattern)spot.Field.GetCurrentPattern(TextPattern.Pattern);
    // A box that is being typed in can get shorter between two questions. That is no reason to give up.
    static string AllText(TextSpot spot){
        for(int i=0;;i++)
            try{return TextEdit.Flat(Texts(spot).DocumentRange.GetText(LongestText*2));}
            catch(Exception e)when(TextGone(e) && i<8){Thread.Sleep(15);}
    }
    internal static Action<string>? EditTrace{get;set;} // Only a test listens.
    // Some apps add an empty line at the very end by themselves.
    static bool SameText(string a,string b)=>a==b || a.TrimEnd('\n')==b.TrimEnd('\n');
    static int Before(TextPattern pattern,TextPatternRange range){
        var lead=pattern.DocumentRange.Clone();
        lead.MoveEndpointByRange(TextPatternRangeEndpoint.End,range,TextPatternRangeEndpoint.Start);
        return TextEdit.Flat(lead.GetText(-1)).Length;
    }
    /// <summary>
    /// The part from one character to another. Apps count line ends differently, so each end is measured and corrected.
    /// Null when the part can't be found exactly.
    /// </summary>
    static TextPatternRange? RangeAt(TextPattern pattern,string text,int start,int length){
        TextPatternRange? Point(int at){
            var p=pattern.DocumentRange.Clone();
            p.MoveEndpointByRange(TextPatternRangeEndpoint.End,p,TextPatternRangeEndpoint.Start);
            int off=at;
            for(int i=0;i<12;i++){
                if(off!=0 && p.Move(TextUnit.Character,off)==0)return null;
                p.MoveEndpointByRange(TextPatternRangeEndpoint.End,p,TextPatternRangeEndpoint.Start);
                off=at-Before(pattern,p);
                if(off==0)return AfterLineEnd(p);
                if(i>1)EditTrace?.Invoke($"place {at}: step {i}, {off} left");
            }
            return null;
        }
        // Some boxes count a line end as two characters. Between those two is no place to type.
        TextPatternRange AfterLineEnd(TextPatternRange p){
            string Lead(TextPatternRange at){var lead=pattern.DocumentRange.Clone();lead.MoveEndpointByRange(TextPatternRangeEndpoint.End,at,TextPatternRangeEndpoint.Start);return lead.GetText(-1);}
            string before=Lead(p);if(!before.EndsWith('\r'))return p;
            var next=p.Clone();if(next.Move(TextUnit.Character,1)==0)return p;
            next.MoveEndpointByRange(TextPatternRangeEndpoint.End,next,TextPatternRangeEndpoint.Start);
            return Lead(next)==before+"\n"?next:p;
        }
        if(Point(start) is not {} range || Point(start+length) is not {} end)return null;
        range.MoveEndpointByRange(TextPatternRangeEndpoint.End,end,TextPatternRangeEndpoint.Start);
        string wanted=text.Substring(start,length),got=TextEdit.Flat(range.GetText(-1));
        if(got==wanted)return range;
        // Next to an empty line some pages measure one line end too few or too many. Then look for the words themselves:
        // the same words can be in the text more often, so count how many of them come before.
        TextPatternRange? Words(string words,int at){
            var rest=pattern.DocumentRange.Clone();
            for(int from=0;;){
                int next=text.IndexOf(words,from,StringComparison.Ordinal);
                if(next<0 || next>at || rest.FindText(words,false,false) is not {} hit)return null;
                if(next==at)return hit;
                from=next+words.Length;
                rest.MoveEndpointByRange(TextPatternRangeEndpoint.Start,hit,TextPatternRangeEndpoint.End);
            }
        }
        string first=wanted.Split('\n')[0],last=wanted.Split('\n')[^1];
        if(first!="" && Words(first,start) is {} head)range.MoveEndpointByRange(TextPatternRangeEndpoint.Start,head,TextPatternRangeEndpoint.Start);
        if(last!="" && Words(last,start+length-last.Length) is {} tail)range.MoveEndpointByRange(TextPatternRangeEndpoint.End,tail,TextPatternRangeEndpoint.End);
        got=TextEdit.Flat(range.GetText(-1));
        if(got==wanted)return range;
        EditTrace?.Invoke($"part {start}+{length}: got “{got}”");
        return null;
    }
    // One look for the whole part and nothing placed inside it. Null when it is mixed.
    static string? LookOf(TextPatternRange range){
        try{if(range.GetChildren().Length>0)return null;}catch(Exception e)when(TextGone(e)){}
        var style=new List<string>();
        foreach(var part in new[]{TextPattern.FontNameAttribute,TextPattern.FontSizeAttribute,TextPattern.FontWeightAttribute,TextPattern.IsItalicAttribute,TextPattern.UnderlineStyleAttribute,TextPattern.ForegroundColorAttribute}){
            var value=range.GetAttributeValue(part);
            if(value==TextPattern.MixedAttributeValue)return null;
            style.Add(value==AutomationElement.NotSupported?"":value?.ToString()??"");
        }
        return string.Join("|",style);
    }
    static void RequireSpot(TextSpot spot,Action ready,CancellationToken token){
        token.ThrowIfCancellationRequested();ready();RequireFocus(spot.Window);
        var now=AutomationElement.FocusedElement;
        if(now==null || !Automation.Compare(now,spot.Field) || spot.Field.Current.IsPassword)throw Error("The cursor moved to something else, so I stopped.");
    }
    /// <summary>
    /// Knows whether the person used the keyboard or the mouse since GODVIEW's own last keys. Asked right before every key,
    /// so that nothing lands where they just clicked, and nothing of theirs is taken for a mistake of the app.
    /// </summary>
    sealed class Hands
    {
        Activity last;bool typed;
        // The end of their own request, such as letting go of a key, is not an interruption.
        internal Hands(CancellationToken token){
            last=Measure();
            for(int i=0;i<12;i++){
                Thread.Sleep(60);token.ThrowIfCancellationRequested();
                var next=Measure();bool same=next.At==last.At && !InputHeld();last=next;
                if(same)return;
            }
        }
        internal bool Theirs=>Measure().At!=last.At;
        internal void Check(){last.RequireInput(Measure(),typed);}
        internal void Sent(){typed=true;Thread.Sleep(15);last=Measure();}
    }
    /// <summary>After a click on GODVIEW's own card, the text comes back to the front. Any other window there is the person's choice.</summary>
    static void Return(TextSpot spot){
        var front=GetForegroundWindow();
        if(front==spot.Window || front==0)return;
        GetWindowThreadProcessId(front,out uint pid);
        if(pid!=Environment.ProcessId)return;
        Focus(spot.Window);Refocus(spot);
    }
    static bool Refocus(TextSpot spot){
        bool There()=>AutomationElement.FocusedElement is {} f && Automation.Compare(f,spot.Field);
        if(Wait(There,250))return true;
        spot.Field.SetFocus();return Wait(There,600);
    }
    static bool Wait(Func<bool> done,int ms){
        for(long end=Environment.TickCount64+ms;;Thread.Sleep(15)){
            try{if(done())return true;}catch(Exception e)when(TextGone(e)){}
            if(Environment.TickCount64>=end)return false;
        }
    }
    /// <summary>Waits for a click of the person. Typing and the arrow keys are not one.</summary>
    internal static async Task<bool> Clicked(long end,CancellationToken token){
        static bool Down()=>Pressed(1)<0 || Pressed(2)<0;
        while(Down() && Environment.TickCount64<end)await Task.Delay(20,token);
        for(bool down=false;Environment.TickCount64<end;await Task.Delay(20,token)){
            if(Down())down=true;else if(down)return true;
        }
        return false;
    }
    [DllImport("user32.dll",EntryPoint="GetAsyncKeyState")] static extern short Pressed(int key);
    static TextPatternRange Choose(TextSpot spot,string text,int start,int length,Action ready,CancellationToken token){
        var pattern=Texts(spot);
        var range=RangeAt(pattern,text,start,length)??throw Error("I couldn’t find the exact place in this app, so I changed nothing.");
        RequireSpot(spot,ready,token);
        range.Select();
        // Typing goes to whatever is selected, so exactly this must be.
        if(!Wait(()=>pattern.GetSelection() is [var now] && (Before(pattern,now)==start || now.CompareEndpoints(TextPatternRangeEndpoint.Start,range,TextPatternRangeEndpoint.Start)==0) && TextEdit.Flat(now.GetText(-1))==text.Substring(start,length),600))
            throw Error("This app didn’t select the right part, so I changed nothing.");
        try{range.ScrollIntoView(true);}catch(Exception e)when(TextGone(e)){}
        return range;
    }
    // The last look before the keys: the same box, exactly this part selected, and no hand of the person's in between.
    static void Last(TextSpot spot,string text,int start,int length,Hands hands,Action ready,CancellationToken token){
        RequireSpot(spot,ready,token);
        var pattern=Texts(spot);
        if(pattern.GetSelection() is not [var now] || TextEdit.Flat(now.GetText(-1))!=text.Substring(start,length) || length==0 && Before(pattern,now)!=start)throw Error("The selection changed, so I stopped.");
        hands.Check();
    }
    static void Press(int key,bool ctrl=false,bool shift=false){
        int extended=key==46?1:0;var keys=new List<Input>();
        if(ctrl)keys.Add(Key(17));if(shift)keys.Add(Key(16));
        keys.Add(Key(key,extended));keys.Add(Key(key,extended|2));
        if(shift)keys.Add(Key(16,2));if(ctrl)keys.Add(Key(17,2));
        Send(keys.ToArray());
    }
    static void TypeOver(TextSpot spot,string words){
        if(words==""){Press(46);return;}
        // Windows' own rich text boxes make another kind of line with Shift+Enter, and Enter alone can send. They take whole lines as one change.
        if(words.Contains('\n') && !Editors.IsMatch(spot.Process) && spot.Field.Current is {NativeWindowHandle:not 0} box && IsRich(box.ClassName)){
            PutLines(box.NativeWindowHandle,0xC2,1,words.Replace("\n","\r\n"),2,1500,out _);return;
        }
        // On a page or in a chat, Enter alone can send a message.
        bool web=!Editors.IsMatch(spot.Process) && !TakesEnter(spot);var keys=new List<Input>();
        foreach(char ch in words){
            if(ch!='\n'){keys.Add(Key(0,4,ch));keys.Add(Key(0,6,ch));continue;}
            if(web)keys.Add(Key(16));
            keys.Add(Key(13));keys.Add(Key(13,2));
            if(web)keys.Add(Key(16,2));
        }
        Send(keys.ToArray()); // One call, so nothing of the person's can land in between.
    }

    internal const string TextMoved="The text changed, so I left it alone.";
    static bool TakesLines(TextSpot spot)=>Editors.IsMatch(spot.Process) || WebPages.IsMatch(spot.Process) || IsRich(spot.Field.Current.ClassName) || TakesEnter(spot);
    /// <summary>One change that was made. Look is how the old words looked, when they all looked the same.</summary>
    sealed record TextStep(int Start,string Old,string New,string? Look);

    /// <summary>
    /// Makes the planned changes and reads all of the text after each one. A part that moves is added first and taken away after that,
    /// so nothing is ever only half there and gone. Whatever the person types meanwhile stays.
    /// </summary>
    internal static string EditText(TextSpot spot,EditPlan plan,CancellationToken token,Action ready){
        Return(spot);
        var hands=new Hands(token);
        RequireSpot(spot,ready,token);
        if(AllText(spot)!=plan.Before)return TextMoved;
        if(plan.Changes.Length==0){Choose(spot,plan.Before,plan.Start,plan.Length,ready,token);return plan.Done;}
        var put=plan.Changes.FirstOrDefault(c=>c.Length==0);
        var order=put==null?plan.Changes.OrderByDescending(c=>c.Start).ToArray():
            [put,..plan.Changes.Where(c=>c!=put).Select(c=>c.Start>=put.Start?c with{Start=c.Start+put.New.Length}:c)];
        if(order.Any(c=>c.New.Contains('\n')) && !(plan.Before.Contains('\n') && TakesLines(spot)))
            return "I can’t add a line in this app safely, so I changed nothing.";
        // New words take the look of what they replace, or of the part that moves. That only works when it has one look.
        var pattern=Texts(spot);
        string? look="";
        foreach(var c in put!=null?[new(plan.Start,plan.Length,"")]:order.Where(c=>c.New!="" && c.Length>0)){
            var part=RangeAt(pattern,plan.Before,c.Start,c.Length);
            if(part==null)return "I couldn’t find the exact place in this app, so I changed nothing.";
            look=LookOf(part);
            if(look==null)return "That part has mixed formatting that I could lose, so I left it alone.";
        }
        string text=plan.Before,ours=text;var did=new List<TextStep>();bool plain=true,typed=false;
        try{
            foreach(var c in order){
                string old=text.Substring(c.Start,c.Length),want=text[..c.Start]+c.New+text[(c.Start+c.Length)..];
                var chosen=Choose(spot,text,c.Start,c.Length,ready,token);
                string? was=c.Length==0?"":c.New==""?LookOf(chosen):look;
                Last(spot,text,c.Start,c.Length,hands,ready,token);
                typed=true;TypeOver(spot,c.New);hands.Sent();
                string seen=text;
                if(!Wait(()=>SameText(seen=AllText(spot),want),1500+c.New.Length*4)){
                    if(seen==text)return did.Count==0?"This app didn’t take the change. The text is as it was.":Partly(spot,plan,ours,did,plain);
                    did.Add(new(c.Start,old,c.New,was));ours=want;
                    // The change is there exactly, and something else is new: that is the person's own.
                    if(hands.Theirs || TextEdit.PutBack(text,want,seen)!=null){
                        Remember(spot,plan.Before,ours,did,plain);
                        return "You were typing there too, so I stopped. “Undo that” takes back only my part.";
                    }
                    // Otherwise the app changed something by itself, such as a word that it corrected.
                    string? left=PressBack(spot,plan.Before,seen,hands,ready,token);
                    return left==null?"This app changed more than I wanted, so I put it back.":"This app changed more than I wanted, and I couldn’t put all of it back. Press Ctrl+Z in it.";
                }
                text=seen;ours=seen;did.Add(new(c.Start,old,c.New,was));
                if(c==put){
                    string bare=c.New.Trim('\n',' ');
                    var now=RangeAt(pattern,text,c.Start+c.New.IndexOf(bare,StringComparison.Ordinal),bare.Length);
                    if(now==null || LookOf(now)!=look)
                        return PressBack(spot,plan.Before,text,hands,ready,token)==null?"It would have lost its formatting there, so I left it where it was.":"I couldn’t move it without changing its formatting. Press Ctrl+Z to undo it.";
                }
                // Typing the old words back is only the same when the place gives them the same look.
                else if(c.New=="" && plain){
                    int beside=c.Start>0 && text[c.Start-1]!='\n'?c.Start-1:c.Start<text.Length && text[c.Start]!='\n'?c.Start:-1;
                    plain=was!=null && beside>=0 && RangeAt(pattern,text,beside,1) is {} next && LookOf(next)==was && (!old.Contains('\n') || TakesLines(spot));
                }
            }
        }
        catch(Exception e)when(typed){
            // Whatever went wrong, "undo that" must still know what was typed.
            if(did.Count>0)Remember(spot,plan.Before,ours,did,plain);
            // Also after "stop": a part that is there twice must not be a surprise.
            if(put!=null && did.Count==1)return "I stopped halfway, so that part is there twice now. Say “undo that” to take it back.";
            if(!TextGone(e) || e is OperationCanceledException or InputTakeoverException || did.Count==0)throw;
            return $"I made {did.Count} of {plan.Changes.Length} changes and then had to stop. Say “undo that” to put them back.";
        }
        Remember(spot,plan.Before,text,did,plain);
        return plan.Done;
    }
    static string Partly(TextSpot spot,EditPlan plan,string text,List<TextStep> did,bool plain){
        Remember(spot,plan.Before,text,did,plain);
        return $"I made {did.Count} of {plan.Changes.Length} changes. Then this app stopped taking them. Say “undo that” to put them back.";
    }
    // Unsaved marks and counts of new messages come and go.
    internal static string TitleOf(IntPtr h)=>Regex.Replace(Name(h),@"^(?:[*●•]\s*|\(\d+\+?\)\s*)+","").Trim();
    static void Remember(TextSpot spot,string before,string after,List<TextStep> did,bool plain){
        string title=TitleOf(spot.Window);
        UndoLog.Add(new("text","the change to your text",Before:before,After:after){Back=ct=>Task.Run(()=>{
            try{
                Check(spot.Window);Focus(spot.Window);
                if(!Refocus(spot))return "I couldn’t get back to that text";
                var hands=new Hands(ct);
                string now=AllText(spot);
                if(SameText(now,before))return null;
                // The same box can show another document or another chat by now.
                if(TitleOf(spot.Window)!=title && !(now==after && after.Length>=40))return "another text is open there now";
                if(TextEdit.Shift(before,after,now) is not {} shift)return "the text changed since";
                if(!plain && now==after && PressBack(spot,before,now,hands,()=>{},ct) is var pressed){
                    if(pressed==null)return null;
                    now=AllText(spot);if(now!=after)return pressed;
                }
                if(did.Any(d=>d.Old.Contains('\n')) && !TakesLines(spot))return "the app didn’t take the old text";
                // Each change is taken back on its own, so everything between them keeps its look, and later words stay.
                int todo=did.Count;string kept=after; // How it was right after each step, without anything of theirs.
                foreach(var step in Enumerable.Reverse(did)){
                    todo--;string was=now;
                    int at=step.Start+shift;
                    // They changed the new words themselves. Then taking them back would leave a mixture.
                    bool Letter(string t,int i)=>i>=0 && i<t.Length && char.IsLetterOrDigit(t[i]);
                    if(at<0 || at+step.New.Length>now.Length || now.Substring(at,step.New.Length)!=step.New || step.New!="" && now!=kept &&
                        (Letter(step.New,step.New.Length-1) && Letter(now,at+step.New.Length) && !Letter(kept,step.Start+step.New.Length) || Letter(step.New,0) && Letter(now,at-1) && !Letter(kept,step.Start-1)))
                        return todo+1<did.Count?"you changed those words since, so only a part is back":"you changed those words since";
                    kept=kept[..step.Start]+step.Old+kept[(step.Start+step.New.Length)..];
                    string want=now[..at]+step.Old+now[(at+step.New.Length)..];
                    Choose(spot,now,at,step.New.Length,()=>{},ct);Last(spot,now,at,step.New.Length,hands,()=>{},ct);
                    TypeOver(spot,step.Old);hands.Sent();
                    if(!Wait(()=>SameText(now=AllText(spot),want),1500+step.Old.Length*4)){
                        // It is back, and they typed somewhere else meanwhile.
                        if(TextEdit.PutBack(was,want,now)==null)return "the app didn’t take the old text";
                        if(todo>0)return "you were typing there too, so only a part is back";
                    }
                }
                return null;
            }catch(InputTakeoverException){return "you were using the PC";}
            catch(Exception e)when(TextGone(e)){return "that text is no longer open";}
        },ct)});
    }
    // One undo can reach the text in two parts. Only a text that stays the same is the whole answer.
    static string Calm(TextSpot spot,string now){
        for(int i=0;i<20;i++){
            Thread.Sleep(30);string next=AllText(spot);
            if(next==now)return now;
            now=next;
        }
        return now;
    }
    /// <summary>
    /// The app's own undo, because it also brings back bold words and pictures. Null when the old text is back. It never goes
    /// further than GODVIEW's own change, and an undo that took back something else is redone.
    /// </summary>
    static string? PressBack(TextSpot spot,string before,string now,Hands hands,Action ready,CancellationToken token){
        if(SameText(now,before))return null;
        var change=TextEdit.Difference(before,now);
        string head=before[..change.Start],tail=before[(change.Start+change.Length)..];
        void Key(char key){RequireSpot(spot,ready,token);hands.Check();Press(key,true);hands.Sent();}
        var seen=new HashSet<string>{now};
        for(int i=0;i<40 && !SameText(now,before);i++){
            string was=now;Key('Z');
            if(!Wait(()=>(now=AllText(spot))!=was,400)){
                // It took back something that isn't text, such as a word that the person made bold.
                Key('Y');now=Calm(spot,AllText(spot));
                if(now!=was){Key('Z');now=Calm(spot,AllText(spot));}
                break;
            }
            now=Calm(spot,now);
            if(SameText(now,before))return null;
            // An app with only one step of undo brings the change back with the next one.
            if(!seen.Add(now))break;
            if(now.Length<head.Length+tail.Length || !now.StartsWith(head,StringComparison.Ordinal) || !now.TrimEnd('\n').EndsWith(tail.TrimEnd('\n'),StringComparison.Ordinal)){
                Key('Y');now=Calm(spot,AllText(spot));break;
            }
        }
        if(SameText(now,before))return null;
        var left=TextEdit.Difference(now,before);
        if(left.New.Contains('\n') && !TakesLines(spot))return "the app didn’t take the old text";
        EditTrace?.Invoke($"back by typing: {left.Start}+{left.Length} becomes “{left.New}”");
        var part=Choose(spot,now,left.Start,left.Length,ready,token);
        if(left.Length>0 && LookOf(part)==null)return "it has mixed formatting that I could lose";
        Last(spot,now,left.Start,left.Length,hands,ready,token);TypeOver(spot,left.New);hands.Sent();
        return Wait(()=>SameText(AllText(spot),before),1500+left.New.Length*4)?null:"the app didn’t take the old text";
    }

    // True or false when all of it is that way, otherwise null.
    static bool? HasStyle(TextPatternRange range,string style){
        var value=range.GetAttributeValue(style=="bold"?TextPattern.FontWeightAttribute:style=="italic"?TextPattern.IsItalicAttribute:TextPattern.UnderlineStyleAttribute);
        return value switch{int n=>style=="bold"?n>=600:n!=0,bool b=>b,TextDecorationLineStyle line=>line!=TextDecorationLineStyle.None,_=>null};
    }
    /// <summary>Bold, italic or underline with the app's own shortcut. The letters and the text around them must stay as they were.</summary>
    internal static string StyleText(TextSpot spot,EditPlan plan,EditRequest ask,CancellationToken token,Action ready){
        string word=ask.Style=="underline"?"underlined":ask.Style;
        if(!Styled.IsMatch(spot.Process) && !IsRich(spot.Field.Current.ClassName))return $"This app has no {word} text.";
        Return(spot);
        var hands=new Hands(token);
        RequireSpot(spot,ready,token);
        if(AllText(spot)!=plan.Before)return TextMoved;
        var pattern=Texts(spot);
        var range=Choose(spot,plan.Before,plan.Start,plan.Length,ready,token);
        var unknown=range.GetAttributeValue(ask.Style=="bold"?TextPattern.FontWeightAttribute:ask.Style=="italic"?TextPattern.IsItalicAttribute:TextPattern.UnderlineStyleAttribute);
        if(unknown==AutomationElement.NotSupported)return $"This app doesn’t tell me what is {word}, so I changed nothing.";
        bool? was=HasStyle(range,ask.Style);bool want=!ask.Off;
        if(was==want)return want?$"It’s already {word}.":$"It isn’t {word}.";
        bool?[] Around()=>[plan.Start>0 && RangeAt(pattern,plan.Before,plan.Start-1,1) is {} l?HasStyle(l,ask.Style):null,
            plan.Start+plan.Length<plan.Before.Length && RangeAt(pattern,plan.Before,plan.Start+plan.Length,1) is {} r?HasStyle(r,ask.Style):null];
        var around=Around();
        int key=ask.Style=="bold"?'B':ask.Style=="italic"?'I':'U';
        bool? Now()=>RangeAt(pattern,plan.Before,plan.Start,plan.Length) is {} part?HasStyle(part,ask.Style):null;
        bool good=false;int pressed=0;
        // With mixed text the first press can turn it off everywhere, so there may be a second one.
        for(;pressed<2 && !good;){
            Last(spot,plan.Before,plan.Start,plan.Length,hands,ready,token);Press(key,true);hands.Sent();pressed++;
            good=Wait(()=>Now()==want,700);
            if(!good && was!=null && Now()==was)break;
        }
        // Moving the mouse meanwhile changes nothing here. Only a text that is no longer the same does.
        if(hands.Theirs && (!good || AllText(spot)!=plan.Before))return "You were typing there too, so I stopped. Please check the text.";
        if(AllText(spot)!=plan.Before || good && !Around().SequenceEqual(around)){
            for(int i=0;i<pressed;i++){RequireSpot(spot,ready,token);hands.Check();Press('Z',true);hands.Sent();Thread.Sleep(120);}
            return "This app changed more than I wanted, so I pressed undo in it. Please check the text.";
        }
        if(!good)return $"This app didn’t make it {(want?"":"not ")}{word}. The text is as it was.";
        UndoLog.Add(new("text",$"the {word} text"){Back=ct=>Task.Run(()=>{
            try{
                Check(spot.Window);Focus(spot.Window);
                if(!Refocus(spot))return "I couldn’t get back to that text";
                var mine=new Hands(ct);
                if(AllText(spot)!=plan.Before)return "the text changed since";
                if(Now()==was)return null;
                void Key(int k){RequireSpot(spot,()=>{},ct);mine.Check();Press(k,true);mine.Sent();}
                if(was!=null){
                    // The same shortcut on the same part, so later formatting somewhere else stays.
                    Choose(spot,plan.Before,plan.Start,plan.Length,()=>{},ct);Last(spot,plan.Before,plan.Start,plan.Length,mine,()=>{},ct);
                    Press(key,true);mine.Sent();
                    return Wait(()=>Now()==was,700)?null:"the app didn’t bring the old look back";
                }
                // It was partly so before. Only the app's own undo knows where.
                int back=0;
                while(back<pressed && Now()!=was){Key('Z');back++;Wait(()=>Now()==was,500);}
                if(Now()==was)return null;
                for(;back>0;back--)Key('Y');
                return "the app didn’t bring the old look back";
            }catch(InputTakeoverException){return "you were using the PC";}
            catch(Exception e)when(TextGone(e)){return "that text is no longer open";}
        },ct)});
        return plan.Done;
    }
}
