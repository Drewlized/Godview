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
        try{return Browser(h) && Name(h).Contains(" - Google ",StringComparison.Ordinal)?GoogleSheet.KeyOf(Val(WebPage(h))):"";}
        catch(Exception e)when(TextGone(e)){return "";}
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
        readonly IntPtr h;readonly AutomationElement box;readonly Hands hands;
        public nint Window=>h;public string Key{get;}
        public string Book=>Name(h) is var t && t.IndexOf(" - Google ",StringComparison.Ordinal) is >0 and var at?t[..at]:t;
        internal SheetWindow(IntPtr window,string key){
            h=window;Key=key;Focus(h);
            box=Part("t-name-box")??throw new InvalidOperationException("the sheet isn’t ready yet. Try again in a moment");
            hands=new(default);
            if(Part("waffle-rich-text-editor") is {} open && Val(open).Trim()!="")throw new InvalidOperationException("you are still typing in a cell. Press Enter there first, then ask again");
        }
        AutomationElement? Part(string id){
            AutomationElement? found=null;
            Wait(()=>(found=WebPage(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,id)))!=null,1500);
            return found;
        }
        // Right before every key: the same window, the same sheet, and no hand of the person's in between.
        void Keys(params Input[] keys){
            try{RequireFocus(h);hands.Check();}catch(InputTakeoverException e){throw new InvalidOperationException(e.Message);}
            Send(keys);hands.Sent();
        }
        static Input[] Chord(int key,bool ctrl=false,int extended=0)=>ctrl?[Key(17),Key(key,extended),Key(key,extended|2),Key(17,2)]:[Key(key,extended),Key(key,extended|2)];
        static bool InGrid()=>AutomationElement.FocusedElement?.Current.AutomationId=="waffle-rich-text-editor";
        public string At=>Val(box);
        public bool Go(string cells){
            if(SheetKey(h)!=Key)throw new InvalidOperationException("another sheet came to the front, so I stopped");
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
            Ready();uint before=GetClipboardSequenceNumber();
            Keys(Chord(67,true));
            if(!Wait(()=>GetClipboardSequenceNumber()!=before,4000))throw new InvalidOperationException("the sheet didn’t copy the cells");
            for(int i=0;;i++){
                try{
                    if(Clipboard.GetDataObject() is {} data && data.GetData(DataFormats.Html,false) is string html){ours=GetClipboardSequenceNumber();return html;}
                }catch(ExternalException)when(i<20){}
                if(i>=20)throw new InvalidOperationException("the clipboard is busy");
                Thread.Sleep(50);
            }
        }
        public void Paste(string text){
            var data=new DataObject();data.SetText(text);data.SetData(CopyText.Excluded,new System.IO.MemoryStream(new byte[4]));
            Try(()=>Clipboard.SetDataObject(data,true));ours=GetClipboardSequenceNumber();
            Ready();Keys(Chord(86,true));
            // The page takes it when it comes to it. The next copy waits behind it in the same line.
            Thread.Sleep(150);
        }
        public void Press(DrewOrbit.SheetKey key){
            Ready();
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
            bar??=Part("t-formula-bar-input");
            if(bar==null)return "";
            // The line itself is a frame, and the text is the box in it.
            var line=bar.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))??bar;
            Thread.Sleep(60);
            return Val(line).Trim('\r','\n','\u200b');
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
                // What the person copied in the meantime stays.
                if(ours==0 || GetClipboardSequenceNumber()!=ours)return;
                try{Try(()=>{if(any)Clipboard.SetDataObject(kept,true);else Clipboard.Clear();});}catch(InvalidOperationException){}
            });
        }
    }
}
