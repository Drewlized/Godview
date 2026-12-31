using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace DrewOrbit;

/// <summary>The box where the dictation began is no longer the one in use. The message says why.</summary>
internal sealed class DictationLeft(string why):Exception(why);

// The one text box that a dictation types into. It checks before every write that the same window is in front
// and the same box has the cursor. It never presses Enter alone in an app that could send with it.
public static partial class Desktop
{
    internal sealed class DictationField:IDictationBox,IDisposable
    {
        const string Moved="You left the box, so I stopped writing.";
        static readonly Regex editors=new(@"^(?:notepad|winword|wordpad|soffice(?:\.bin)?)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        readonly IntPtr window;readonly string process;AutomationElement box;TextPattern? texts;
        readonly bool lines,plainEnter;readonly nint native;readonly bool rich;uint input;
        internal bool TakesLines=>lines;
        /// <summary>A document, where a message to somebody has no place.</summary>
        internal bool Document=>plainEnter || Draws;
        /// <summary>Google Docs draws its text itself. The box that takes the keys stays empty.</summary>
        public bool Draws{get;}
        // LibreOffice Writer takes the keys in its window. First only the window has the focus, later the paragraph with
        // the cursor, and each paragraph is another element. Its tool bars, lists and buttons are not the page.
        readonly bool writer;
        static bool Page(IntPtr h,string process,AutomationElement a){
            if(!process.StartsWith("soffice",StringComparison.OrdinalIgnoreCase) || !Name(h).EndsWith(" Writer",StringComparison.Ordinal))return false;
            var up=TreeWalker.ControlViewWalker;
            for(int i=0;a!=null && i<20;i++,a=up.GetParent(a)){
                var c=a.Current;
                if(c.IsPassword || !c.IsEnabled)return false;
                if(c.ClassName=="SALFRAME")return c.NativeWindowHandle==h.ToInt32();
                var t=c.ControlType;
                if(t!=ControlType.Document && t!=ControlType.Edit && t!=ControlType.Text && t!=ControlType.Pane && t!=ControlType.Custom && t!=ControlType.Group && t!=ControlType.Table && t!=ControlType.DataItem)return false;
            }
            return false;
        }
        DictationField(IntPtr window,string process,AutomationElement box){
            this.window=window;this.process=process;this.box=box;Texts();
            var c=box.Current;bool native=(c.ClassName??"").Contains("edit",StringComparison.OrdinalIgnoreCase) && c.NativeWindowHandle!=0;
            bool editor=editors.IsMatch(process);
            // Only a box that says it holds several lines gets one. In a single line, Enter would send the form.
            lines=editor || native && (Style(c.NativeWindowHandle,-16)&4)==4 || WebLines();
            plainEnter=editor;
            writer=Page(window,process,box);
            // The address, the title and the Share box of that page tell their text. They hold one line.
            Draws=writer || !editor && (c.Name=="Document content" || Name(window).Contains(" - Google Docs",StringComparison.Ordinal) && lines && Before(1) is null or "");
            // Only boxes that are known to take text this way. Word and others have their own.
            if(c.NativeWindowHandle!=0 && Regex.IsMatch(c.ClassName??"",@"^(?:RichEditD2DPT|RICHEDIT\d+W|RichEdit20\w*|Edit|WindowsForms\d+\.(?:EDIT|RichEdit\w*)\..*|T(?:Edit|Memo|RichEdit))$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)){
                this.native=c.NativeWindowHandle;rich=c.ClassName!.Contains("rich",StringComparison.OrdinalIgnoreCase);
            }
        }
        // A browser begins to tell other programs about its boxes only when it is asked for the first time.
        static readonly Regex web=new("^(?:Chrome_WidgetWin_|MozillaWindowClass)",RegexOptions.CultureInvariant);
        /// <summary>Asks a browser again for a moment when it doesn't name a box at once.</summary>
        internal static DictationField? FindSoon(out string? refuse,CancellationToken token){
            var first=GetForegroundWindow();
            for(int i=0;;i++){
                var field=Find(out refuse);
                if(field!=null || refuse!=null || i>=8 || first==0 || GetForegroundWindow()!=first)return field;
                var kind=new System.Text.StringBuilder(80);GetClassName(first,kind,80);if(!web.IsMatch(kind.ToString()))return null;
                if(token.WaitHandle.WaitOne(100))return null;
            }
        }
        /// <summary>Null when no text box has the cursor. Refuse says why this one is left alone.</summary>
        internal static DictationField? Find(out string? refuse){
            refuse=null;
            var h=GetForegroundWindow();if(h==0)return null;
            GetWindowThreadProcessId(h,out uint pid);if(pid==Environment.ProcessId)return null;
            try{pid=Check(h);}catch(Exception e){refuse=e.Message;return null;}
            string process=ProcessName(pid);
            try{
                var a=AutomationElement.FocusedElement;
                if(a==null || !InWindow(h,a))return null;
                var c=a.Current;
                if(Page(h,process,a))return new(h,process,a);
                if(c.ControlType!=ControlType.Edit && c.ControlType!=ControlType.Document || !c.IsEnabled)return null;
                if(c.IsPassword){refuse="That’s a password box. I leave those to you.";return null;}
                // LibreOffice has one program for all. Only its Writer holds text.
                if(Hosts.IsMatch(process) || process is "excel" or "et" or "scalc" || process.StartsWith("soffice") && !Name(h).Contains("Writer",StringComparison.OrdinalIgnoreCase)){refuse="I can’t dictate into this app.";return null;}
                if(a.TryGetCurrentPattern(ValuePattern.Pattern,out var value)){if(((ValuePattern)value).Current.IsReadOnly)return null;}
                else if(c.ControlType!=ControlType.Edit && !editors.IsMatch(process) && !(c.ClassName??"").Contains("rich",StringComparison.OrdinalIgnoreCase))return null;
                // The title of a document can hold any word. The name of a box says what it is for.
                if(c.ControlType==ControlType.Edit && !editors.IsMatch(process) && Private(c)){refuse="That box can hold something private, so I leave it alone.";return null;}
                return new(h,process,a);
            }catch(Exception e)when(Gone(e)){return null;}
        }
        static bool Private(AutomationElement.AutomationElementInformation c)=>
            Protected.IsMatch(Regex.Replace(Regex.Replace(c.Name+" "+c.HelpText+" "+c.AutomationId,@"(?<=\p{Ll})(?=\p{Lu})"," "),@"[_\-]+"," "));
        static bool Gone(Exception e)=>e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException;
        bool hadTexts;
        void Texts(){try{texts=box.TryGetCurrentPattern(TextPattern.Pattern,out var t)?(TextPattern)t:null;hadTexts|=texts!=null;}catch(Exception e)when(Gone(e)){texts=null;}}

        public string? Before(int most){
            if(Draws)return null;
            // A busy browser refuses now and then. That says nothing about the next time.
            if(texts==null && hadTexts)Texts();
            if(texts==null)return null;
            for(int i=0;i<2;i++)
                try{
                    var chosen=texts.GetSelection();if(chosen.Length==0)return null;
                    var r=chosen[0].Clone();r.MoveEndpointByRange(TextPatternRangeEndpoint.Start,r,TextPatternRangeEndpoint.End);
                    if(r.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,-most-4)==0)return "";
                    string there=Own(Lines(r.GetText(most*2+16)));
                    return there.Length>most?there[^most..]:there;
                }catch(Exception e)when(Gone(e)){Texts();if(texts==null)return null;}
            return null;
        }
        // Editors such as Discord's keep signs in an empty box that nobody sees. They are not text.
        static string Lines(string s)=>Regex.Replace(s.Replace("\r\n","\n").Replace('\r','\n'),"[\u200b\u2060\ufeff]","").Replace('\u00a0',' ');
        // In Firefox the text in front of the cursor goes on into the page before the box. Only what is in the box counts.
        bool? spills;
        string Own(string there){
            if(spills==false || there=="")return there;
            string? all=null;
            try{if(box.TryGetCurrentPattern(ValuePattern.Pattern,out var v))all=Lines(((ValuePattern)v).Current.Value??"");}catch(Exception e)when(Gone(e)){}
            if(all==null || all.Contains(there,StringComparison.Ordinal)){spills??=process is "firefox"?null:false;return there;}
            if(all.Trim()=="" && there.Trim()!=""){spills=true;return "";}
            // Other browsers stay in the box. A box that is still drawing can tell its two texts differently for a moment.
            if(process!="firefox")return there;
            for(int i=1;i<there.Length;i++)if(all.StartsWith(there[i..],StringComparison.Ordinal)){spills=true;return there[i..];}
            return there;
        }
        // What the person did since the last look. Without the counter only the time of the last input is known, and that
        // doesn't tell whose it was: then it counts as the person's.
        DictationKeys? keys;bool asked,deaf;int looked;
        DictationKeys? Keys(){
            if(!asked){asked=true;keys=DictationKeys.Start();if(keys!=null){deaf=!keys.Hears;looked=keys.Count;}}
            return keys;
        }
        public bool Touched(){
            if(Keys() is {} k){int n=k.Count;bool did=n!=looked || deaf || !k.Hears;deaf=!k.Hears;looked=n;return did;}
            uint now=Measure().At;bool other=now!=input || Draws;input=now;return other;
        }
        /// <summary>From here on what the person does is counted.</summary>
        internal void Listen()=>Keys();
        public void Dispose()=>keys?.Dispose();
        public bool? Selected{get{
            if(native!=0){var (from,to)=Chosen();return from!=to;}
            if(Draws)return false; // Only the person's keys and clicks select something there, and those are counted.
            try{return texts==null?null:texts.GetSelection() is {Length:>0} all?all.Any(r=>r.CompareEndpoints(TextPatternRangeEndpoint.Start,r,TextPatternRangeEndpoint.End)!=0):null;}
            catch(Exception e)when(Gone(e)){Texts();return null;}
        }}

        /// <summary>Throws when the person went somewhere else. Looking at the window alone is much faster.</summary>
        internal void Require(bool all=true){
            for(int i=0;;i++){
                var front=GetForegroundWindow();
                if(front==window){
                    if(!all)return;
                    try{
                        var now=AutomationElement.FocusedElement;
                        if(now!=null){
                            if(now.Current.IsPassword)throw new DictationLeft("That’s a password box, so I stopped writing.");
                            if(Automation.Compare(now,box) || writer && Page(window,process,now) || Adopt(now))return;
                        }
                    }catch(Exception e)when(Gone(e)){}
                }
                // Focus is nowhere for a moment while a menu or a word list opens.
                if(i>=(front==window || front==0?12:3))throw new DictationLeft(front==window?Moved:"You went to another window, so I stopped writing.");
                Thread.Sleep(25);
            }
        }
        // Some pages build their box again while text goes in. It is the same one when it stands in the same place.
        bool Adopt(AutomationElement now){
            try{
                var c=now.Current;
                try{_=box.Current.ProcessId;return false;}catch(ElementNotAvailableException){}
                if(c.ControlType!=ControlType.Edit && c.ControlType!=ControlType.Document || !c.IsEnabled || !InWindow(window,now) || Private(c))return false;
                if(Math.Abs(c.BoundingRectangle.X-place.X)>8 || Math.Abs(c.BoundingRectangle.Width-place.Width)>8 || c.Name!=name)return false;
                box=now;Texts();return true;
            }catch(Exception e)when(Gone(e)){return false;}
        }
        System.Windows.Rect place;string name="";
        internal static Action? Typing{get;set;} // Only a test listens.

        // A key that is held down would turn letters into shortcuts.
        static bool Held()=>new[]{16,17,18,91,92}.Any(k=>GetAsyncKeyState(k)<0);
        static void Released(){for(int i=0;i<80 && Held();i++)Thread.Sleep(25);}
        // The person did something since the last look, or nobody can tell.
        bool Busy()=>Keys() is {} person && (person.Count!=looked || !person.Hears);
        public bool Write(string gone,string words){
            Keys();Released();
            Require();RequireFocus(window);
            try{place=box.Current.BoundingRectangle;name=box.Current.Name??"";}catch(Exception e)when(Gone(e)){}
            if(native!=0)return WriteText(gone,words);
            int back=gone.Length;
            var typed=new List<Input>();
            // Typing over selected text would delete it.
            if(back==0 && Selected==true){typed.Add(Key(39,1));typed.Add(Key(39,3));}
            if(back>0 && Selected!=false)return false;
            for(int i=0;i<back;i++){typed.Add(Key(8));typed.Add(Key(8,2));}
            foreach(char ch in words){
                if(ch!='\n'){typed.Add(Key(0,4,ch));typed.Add(Key(0,6,ch));continue;}
                if(!lines){typed.Add(Key(0,4,' '));typed.Add(Key(0,6,' '));continue;}
                if(!plainEnter)typed.Add(Key(16));
                typed.Add(Key(13));typed.Add(Key(13,2));
                if(!plainEnter)typed.Add(Key(16,2));
            }
            if(typed.Count==0)return true;
            Typing?.Invoke();
            if(GetForegroundWindow()!=window)throw new DictationLeft("You went to another window, so I stopped writing.");
            if(back>0 && Busy())return false;
            var all=typed.ToArray();for(int i=0;i<all.Length;i++)all[i].Extra=(nint)DictationKeys.Mark;
            Send(all); // One call, so nothing of the person's can land in between.
            input=Measure().At;return true;
        }
        // Windows' own boxes take text as one message, without keys. Windows 11's Notepad can lose letters when many keys
        // come at once, and in other apps Enter or Shift+Enter can press the Send button of the form.
        bool WriteText(string gone,string words){
            string End(string t)=>!lines || rich?t.Replace('\n',' '):t.Replace("\n","\r\n");
            if(!lines)words=words.Replace('\n',' ');
            var (from,to)=Chosen();
            // Text that the person selected stays. New words go behind it.
            if(gone!="" && (from!=to || Busy()))return false;
            int start=from==to?Math.Max(0,to-End(gone).Length):to;
            Typing?.Invoke();
            if(GetForegroundWindow()!=window)throw new DictationLeft("You went to another window, so I stopped writing.");
            if(start!=to || from!=to)Ask(0xB1,start,to);
            if(SendMessageTimeout(native,0xC2,1,lines?words.Replace("\n","\r\n"):words,2,1500,out _)==0)throw new DictationLeft("I couldn’t go on writing there.");
            input=Measure().At;return true;
        }
        // The letters right in front of this place, but only when they are exactly these. Apps count line ends in their own way.
        TextPatternRange? Grab(TextPatternRange end,string text){
            var r=end.Clone();r.MoveEndpointByRange(TextPatternRangeEndpoint.End,r,TextPatternRangeEndpoint.Start);
            int step=-text.Length;
            for(int i=0;i<6;i++){
                if(step!=0)r.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,step);
                string there=Lines(r.GetText(-1));
                if(there==text)return r;
                step=there.Length-text.Length;if(step==0)return null;
            }
            return null;
        }
        /// <summary>Changes something further in front, by selecting it first. The cursor comes back behind the text.</summary>
        public bool Change(string behind,string gone,string words){
            Keys();Released();
            if(Held() || Draws || Selected!=false || !lines && words.Contains('\n'))return false;
            Require();RequireFocus(window);
            if(native!=0){
                string Raw(string t)=>!lines || rich?t.Replace('\n',' '):t.Replace("\n","\r\n");
                int to=Chosen().To,end=to-Raw(behind).Length,start=end-Raw(gone).Length;if(start<0)return false;
                // Read without selecting: a key that comes in then would replace all that is selected.
                string all=Whole();
                if(all.Length<to || Lines(all[end..to])!=behind || Lines(all[start..end])!=gone || Busy())return false;
                Ask(0xB1,start,end);
                Typing?.Invoke();
                if(GetForegroundWindow()!=window)throw new DictationLeft("You went to another window, so I stopped writing.");
                if(Busy() || Held() || Chosen()!=(start,end)){if(Chosen()==(start,end))Ask(0xB1,to,to);return false;}
                if(SendMessageTimeout(native,0xC2,1,lines?words.Replace("\n","\r\n"):words,2,1500,out _)==0)throw new DictationLeft("I couldn’t go on writing there.");
                int back=to-Raw(gone).Length+Raw(words).Length;Ask(0xB1,back,back);input=Measure().At;return true;
            }
            try{
                if(texts?.GetSelection() is not {Length:1} at)return false;
                if(Grab(at[0],behind) is not {} rest || Grab(rest,gone) is not {} old)return false;
                if(Busy())return false;
                bool Chose(int most=25){for(int i=0;i<most;i++){if(texts.GetSelection() is {Length:1} s && Lines(s[0].GetText(-1))==gone && (gone!="" || s[0].CompareEndpoints(TextPatternRangeEndpoint.Start,old,TextPatternRangeEndpoint.Start)==0))return true;Thread.Sleep(20);}return false;}
                old.Select();
                if(!Chose())return Return(behind)?false:throw new DictationLeft("I lost the place in the text, so I stopped writing.");
                var keys=new List<Input>();
                foreach(char ch in words){
                    if(ch!='\n'){keys.Add(Key(0,4,ch));keys.Add(Key(0,6,ch));continue;}
                    if(!plainEnter)keys.Add(Key(16));keys.Add(Key(13));keys.Add(Key(13,2));if(!plainEnter)keys.Add(Key(16,2));
                }
                if(words=="" && gone!=""){keys.Add(Key(8));keys.Add(Key(8,2));}
                Typing?.Invoke();
                if(GetForegroundWindow()!=window)throw new DictationLeft("You went to another window, so I stopped writing.");
                // The person did something while the sentence was being selected. It stays, and the cursor goes back.
                if(Busy() || Held()){if(Chose(1))Return(behind);return false;}
                var all=keys.ToArray();for(int i=0;i<all.Length;i++)all[i].Extra=(nint)DictationKeys.Mark;
                Send(all);input=Measure().At;
                // When the words are there, back to the end.
                for(int i=0;i<250;i++){
                    Thread.Sleep(20);
                    if(Selected==false && After(behind) && (words=="" || Before(words.Length)==words))break;
                }
                if(!Return(behind))throw new DictationLeft("I changed it but lost the place in the text, so I stopped writing.");
                return true;
            }catch(Exception e)when(Gone(e)){
                Texts();return Return(behind)?false:throw new DictationLeft("I lost the place in the text, so I stopped writing.");
            }
        }
        // The text from the cursor on, as far as this goes.
        TextPatternRange? Ahead(string text){
            if(texts?.GetSelection() is not {Length:1} at)return null;
            var r=at[0].Clone();r.MoveEndpointByRange(TextPatternRangeEndpoint.Start,r,TextPatternRangeEndpoint.End);
            int step=text.Length;
            for(int i=0;i<6;i++){
                if(step!=0)r.MoveEndpointByUnit(TextPatternRangeEndpoint.End,TextUnit.Character,step);
                string there=Lines(r.GetText(-1));if(there==text)return r;
                step=text.Length-there.Length;if(step==0)return null;
            }
            return null;
        }
        bool After(string behind){try{return Ahead(behind)!=null;}catch(Exception e)when(Gone(e)){return false;}}
        // Puts the cursor behind this text again. True also when it is there already.
        bool Return(string behind){
            for(int n=0;n<4;n++){
                try{
                    if(Ahead(behind) is {} r){r.MoveEndpointByRange(TextPatternRangeEndpoint.Start,r,TextPatternRangeEndpoint.End);r.Select();}
                    for(int i=0;i<25;i++){if(Selected==false && Before(behind.Length)==behind)return true;Thread.Sleep(20);}
                }catch(Exception e)when(Gone(e)){Texts();}
            }
            return false;
        }
        // All of the text, counted as the box counts its places.
        string Whole(){
            if(SendMessageTimeout(native,0xE,0,0,2,1500,out nint size)==0 || size is <=0 or >2_000_000)return "";
            var text=new System.Text.StringBuilder((int)size+1);
            if(SendMessageTimeout(native,0xD,size+1,text,2,1500,out _)==0)return "";
            return rich?text.ToString().Replace("\r\n","\n"):text.ToString();
        }
        (int From,int To) Chosen(){
            int from=0,to=0;
            return SendMessageTimeout(native,0xB0,ref from,ref to,2,1500,out _)==0?throw new DictationLeft("I couldn’t go on writing there."):(from,to);
        }
        void Ask(uint message,nint a,nint b){if(SendMessageTimeout(native,message,a,b,2,1500,out _)==0)throw new DictationLeft("I couldn’t go on writing there.");}
        [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern nint SendMessageTimeout(nint h,uint message,nint undo,string text,uint how,uint wait,out nint result);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern nint SendMessageTimeout(nint h,uint message,nint size,System.Text.StringBuilder text,uint how,uint wait,out nint result);
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")] static extern nint SendMessageTimeout(nint h,uint message,ref int from,ref int to,uint how,uint wait,out nint result);
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")] static extern nint SendMessageTimeout(nint h,uint message,nint a,nint b,uint how,uint wait,out nint result);

        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int which);
        // Browsers say whether a box holds several lines only in this property, which the .NET library leaves out.
        [ComImport,Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAutomation{void A();void B();void C();void D();void E();[PreserveSig]int GetFocusedElement(out IElement? element);}
        [ComImport,Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IElement{void A();void B();void C();void D();void E();void F();void G();[PreserveSig]int GetCurrentPropertyValue(int property,[MarshalAs(UnmanagedType.Struct)]out object? value);}
        internal static string AriaOfFocus(){
            object? made=null;IElement? e=null;
            try{
                made=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e"))!);
                if(((IAutomation)made!).GetFocusedElement(out e)!=0 || e==null)return "";
                return e.GetCurrentPropertyValue(30102,out var value)==0?value as string??"":"";
            }catch(Exception x)when(x is COMException or InvalidCastException or MissingMethodException or TypeLoadException){return "";}
            finally{if(e!=null)Marshal.ReleaseComObject(e);if(made!=null)Marshal.ReleaseComObject(made);}
        }
        static bool WebLines()=>Regex.IsMatch(AriaOfFocus(),@"\bmultiline\s*=\s*true\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
}
