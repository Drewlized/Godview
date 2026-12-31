using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

namespace DrewOrbit;

// The hands and eyes for GoogleSheet.cs: the page's own name box, copy, paste and undo, with the same care for the person's
// keyboard and mouse as for text. Every method must run on an STA thread.
public static partial class Desktop
{
    /// <summary>The key of the Google sheet that this browser window shows, or "". The title is asked first, because it costs nothing.</summary>
    internal static string SheetKey(IntPtr h){
        if(!Browser(h) || !Name(h).Contains(" - Google ",StringComparison.Ordinal))return "";
        // A browser only starts to describe its page when somebody asks for the first time, and then it needs a moment.
        for(int i=0;;i++){
            try{return GoogleSheet.KeyOf(Val(WebPage(h)));}
            catch(Exception e)when(TextGone(e)){if(i>=8)return "";}
            Thread.Sleep(150);
        }
    }
    /// <summary>The sheet with this key in any browser window, or for null the one in this window.</summary>
    internal static ISheetPage? SheetPage(IntPtr front,string? key){
        if(SheetKey(front) is {Length:>0} here && (key==null || key==here))return new SheetWindow(front,here);
        if(key==null)return null;
        foreach(var h in new[]{"chrome","msedge","brave","opera","vivaldi","firefox"}.SelectMany(WindowsOf))if(h!=front && SheetKey(h)==key)return new SheetWindow(h,key);
        return null;
    }
    sealed class SheetWindow:ISheetPage
    {
        readonly IntPtr h;readonly AutomationElement box;readonly Hands hands;readonly AutomationElement page;readonly string title;readonly CancellationToken stop;bool changed;long pasted;
        public nint Window=>h;public string Key{get;}
        public string Book=>Name(h) is var t && t.IndexOf(" - Google ",StringComparison.Ordinal) is >0 and var at?t[..at]:t;
        internal SheetWindow(IntPtr window,string key){
            h=window;Key=key;Focus(h);page=WebPage(h);title=Name(h);
            box=Part("t-name-box")??throw new InvalidOperationException("the sheet isn’t ready yet. Try again in a moment");
            stop=DirectTurns.Stopped;hands=new(stop);
            if(Part("waffle-rich-text-editor") is {} open && Val(open).Trim()!="")throw new InvalidOperationException("you are still typing in a cell. Press Enter there first, then ask again");
        }
        AutomationElement? Part(string id){
            AutomationElement? found=null;
            Wait(()=>(found=page.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,id)))!=null,1500);
            return found;
        }
        // Right before every key: the same window, the same sheet, and no hand of the person's in between.
        void Keys(params Input[] keys){
            // Once something was changed, the check and the record of it still have to come. Between two changes the job itself looks for "stop".
            if(!changed)stop.ThrowIfCancellationRequested();
            try{RequireFocus(h);hands.Check();}catch(InputTakeoverException e){throw new InvalidOperationException(e.Message);}
            Send(keys);hands.Sent();
        }
        static Input[] Chord(int key,bool ctrl=false,int extended=0)=>ctrl?[Key(17),Key(key,extended),Key(key,extended|2),Key(17,2)]:[Key(key,extended),Key(key,extended|2)];
        static bool InGrid()=>AutomationElement.FocusedElement?.Current.AutomationId=="waffle-rich-text-editor";
        // The same tab as before, without looking through the whole window again.
        bool Still(){try{return Name(h)==title && !page.Current.IsOffscreen && GoogleSheet.KeyOf(Val(page))==Key;}catch(Exception e)when(TextGone(e)){return false;}}
        public string At=>Val(box);
        public bool Go(string cells){
            if(!Still() && SheetKey(h)!=Key)throw new InvalidOperationException("another sheet came to the front, so I stopped");
            string want=cells.ToUpperInvariant();
            box.SetFocus();
            if(!Wait(()=>box.Current.HasKeyboardFocus,800))throw new InvalidOperationException("the sheet didn’t let me choose cells");
            Keys(Chord(65,true));
            Keys(want.SelectMany(c=>new[]{Key(0,4,c),Key(0,6,c)}).ToArray());
            Keys(Chord(13));
            bool there=Wait(()=>InGrid() && At.ToUpperInvariant()==want,1500);
            if(!InGrid()){Keys(Chord(27));Wait(InGrid,500);}
            return there;
        }
        void Ready(){if(!Wait(InGrid,500))throw new InvalidOperationException("the cursor isn’t in the sheet any more, so I stopped");}
        public string Copy(){
            uint before=GetClipboardSequenceNumber();bool came=false;
            // Another program may hold the clipboard for a moment, and then the browser's copy is lost without a word. Asking again changes nothing.
            for(int i=0;i<3 && !came;i++){Ready();Keys(Chord(67,true));came=Wait(()=>GetClipboardSequenceNumber()!=before,i==2?4000:1500);}
            if(!came)throw new InvalidOperationException("the sheet didn’t copy the cells");
            for(int i=0;;i++){
                try{
                    if(Clipboard.GetDataObject() is {} data && data.GetData(DataFormats.Html,false) is string html){ours=GetClipboardSequenceNumber();pasted=0;return html;}
                }catch(ExternalException)when(i<20){}
                if(i>=20)throw new InvalidOperationException("the clipboard is busy");
                Thread.Sleep(50);
            }
        }
        public void Paste(string text){
            var data=new DataObject();data.SetText(text);data.SetData(CopyText.Excluded,new System.IO.MemoryStream(new byte[4]));
            Try(()=>Clipboard.SetDataObject(data,true));ours=GetClipboardSequenceNumber();
            Ready();if(!changed)stop.ThrowIfCancellationRequested();changed=true;pasted=Environment.TickCount64;Keys(Chord(86,true));
            // The page takes it when it comes to it. The next copy waits behind it in the same line.
            Thread.Sleep(150);
        }
        public void Press(DrewOrbit.SheetKey key){
            Ready();
            if(key!=DrewOrbit.SheetKey.Last){if(!changed)stop.ThrowIfCancellationRequested();changed=true;}
            switch(key){
                case DrewOrbit.SheetKey.Last:{string was=At;Keys(Chord(35,true,1));Wait(()=>At!=was,400);break;}
                case DrewOrbit.SheetKey.Delete:Keys(Chord(46,false,1));Thread.Sleep(100);break;
                case DrewOrbit.SheetKey.Undo:Keys(Chord(90,true));Thread.Sleep(250);break;
                case DrewOrbit.SheetKey.Redo:Keys(Chord(89,true));Thread.Sleep(250);break;
                case DrewOrbit.SheetKey.Fill:Keys(Chord(68,true));Thread.Sleep(150);break;
            }
        }
        AutomationElement? bar;
        public string Bar(){
            // The line above the sheet has no name of its own. It is the other box for a cell's content, beside the one in the grid.
            bar??=page.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)).Cast<AutomationElement>()
                .FirstOrDefault(x=>x.Current.ClassName.Contains("cell-input",StringComparison.Ordinal) && x.Current.AutomationId!="waffle-rich-text-editor");
            if(bar==null)return "";
            Thread.Sleep(60);
            return Val(bar).Trim('\r','\n','\u200b');
        }

        // ---- The person's clipboard
        uint ours;
        static void Try(Action act){for(int i=0;;i++)try{act();return;}catch(ExternalException)when(i<20){Thread.Sleep(50);}catch(ExternalException){throw new InvalidOperationException("the clipboard is busy");}}
        sealed class Kept(Action end):IDisposable{public void Dispose()=>end();}
        public IDisposable Hold(){
            var kept=new DataObject();bool any=false;
            Try(()=>{
                kept=new();any=false;
                if(Clipboard.GetDataObject() is not {} now)return;
                foreach(string format in now.GetFormats(false))
                    // Something that only its own program can give, or that is gone, can't be kept.
                    try{if(now.GetData(format,false) is {} one){kept.SetData(format,one,false);any=true;}}catch(Exception e)when(e is ExternalException or OutOfMemoryException or System.IO.IOException or NotSupportedException or InvalidOperationException or System.Runtime.Serialization.SerializationException){}
            });
            ours=0;
            return new Kept(()=>{
                // Without a copy that came after it, the page may not have taken the paste yet, and must not find the person's own things there.
                if(pasted!=0 && pasted+2000-Environment.TickCount64 is >0 and var wait)Thread.Sleep((int)Math.Min(wait,2000));
                pasted=0;
                // What the person copied in the meantime stays.
                if(ours==0 || GetClipboardSequenceNumber()!=ours)return;
                try{Try(()=>{if(any)Clipboard.SetDataObject(kept,true);else Clipboard.Clear();});}catch(InvalidOperationException){}
            });
        }
    }
}
