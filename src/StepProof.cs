using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace DrewOrbit;

// Reads for HonestFinish. Nothing here sends input, moves focus or changes a value.
public static partial class Desktop{
    // Uses the inspection the task has just made, so it costs no new reading of the app.
    internal static Sight? LastSight(IntPtr h){
        lock(viewLock){
            if(current is not {} view || view.Window!=h || view.Items.Count+view.Captions.Count==0)return null;
            return new(h,view.Title,view.Captions.Concat(view.Items.Where(i=>i.Kind is "ListItem" or "DataItem" or "TreeItem")).Select(c=>c.Label).Distinct().ToArray(),
                view.Items.Where(i=>i.Kind=="Button").Select(i=>i.Label).Distinct().ToArray());
        }
    }

    internal sealed class FieldProof{
        const int Longest=20000;
        AutomationElement? field;
        string? before;
        internal static FieldProof Start(){
            var proof=new FieldProof();
            try{
                var a=AutomationElement.FocusedElement;
                if(a==null || a.Current.IsPassword)return proof;
                proof.field=a;proof.before=Value(a);
            }catch(Exception e) when(Unreadable(e)){}
            return proof;
        }
        static bool Unreadable(Exception e)=>e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException or TimeoutException;
        static string? Value(AutomationElement a)=>
            a.TryGetCurrentPattern(ValuePattern.Pattern,out var p) && ((ValuePattern)p).Current.Value is {Length:<=Longest} text?text:null;
        // The text just before the cursor. Works in long documents without reading all of them.
        static string? Caret(AutomationElement a,int length){
            if(!a.TryGetCurrentPattern(TextPattern.Pattern,out var p))return null;
            var selection=((TextPattern)p).GetSelection();
            if(selection.Length!=1)return null;
            var range=selection[0].Clone();
            range.MoveEndpointByRange(TextPatternRangeEndpoint.Start,range,TextPatternRangeEndpoint.End);
            range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,-(length+2));
            return range.GetText(length+8);
        }
        internal Proof Read(string value){
            try{
                if(field==null || field.Current.IsPassword)return Proof.Unknown;
                // A field that never exposed its value can still show the text at the cursor.
                return HonestFinish.Typing(value,before,before==null?null:Value(field),Caret(field,value.Length));
            }catch(Exception e) when(Unreadable(e)){return Proof.Unknown;}
        }
        // An app that stops answering must not hold back the reply.
        internal async Task<Proof> Settle(string value,int limitMs,CancellationToken token){
            using var over=new CancellationTokenSource();
            var reading=Task.Run(()=>{
                var seen=Read(value);
                while(seen!=Proof.Seen && field!=null && !token.IsCancellationRequested && !over.Token.WaitHandle.WaitOne(15))seen=Read(value);
                return seen;
            });
            over.CancelAfter(limitMs);
            try{return await reading.WaitAsync(TimeSpan.FromMilliseconds(limitMs+150),token);}
            catch(TimeoutException){return Proof.Unknown;}
        }
    }

    // Types once, then reads the field for at most a quarter of a second. Null means
    // that nothing was typed, so another route can look for the field.
    internal static Task<string?> InsertChecked(IntPtr h,string text,CancellationToken token)=>Task.Run(async()=>{
        var proof=FieldProof.Start();
        if(!InsertFocused(h,text,token))return null;
        return (string?)HonestFinish.TypedLine(await proof.Settle(text,250,token));
    },token);

    // Scrolling already checks itself. Changing tabs or pages shows in the window title.
    internal static string NavigateChecked(IntPtr h,string value,CancellationToken token){
        if(value is "scroll up" or "scroll down")return NavigateScroll(h,value,token);
        string before=Name(h);
        Navigate(h,value,token);
        if(value is not ("next tab" or "previous tab" or "new tab" or "back" or "forward"))return HonestFinish.Sent(value);
        for(int i=0;i<20;i++){
            if(GetForegroundWindow()==h && Name(h)!=before)return HonestFinish.Moved(value);
            if(token.WaitHandle.WaitOne(15))token.ThrowIfCancellationRequested();
        }
        return HonestFinish.Sent(value);
    }
    internal static bool? InState(IntPtr h,string button)=>!IsWindow(h)?null:button switch{
        "Minimize"=>IsIconic(h),
        "Maximize"=>!IsIconic(h) && IsZoomed(h),
        "Restore"=>!IsIconic(h) && !IsZoomed(h),
        _=>null
    };
}
