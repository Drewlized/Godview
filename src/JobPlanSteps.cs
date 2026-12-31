using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>What the front window and the ones behind it are, for a plan. Without the text of private windows.</summary>
    internal static (IntPtr Window,string Title,string Kind,string Text)[] PlanWindows(IntPtr front){
        var found=new List<(IntPtr,string,string,string)>();
        foreach(var h in (front==0?Windows():Windows().Prepend(front)).Distinct().Take(8)){
            try{
                string process=ProcessName(Check(h,true)),title=Name(h);
                if(Browser(h))found.Add((h,title,"web page",""));
                else if(PageWords(h) is {} text)found.Add((h,title,"text file",text));
                else found.Add((h,title,process=="mspaint" || process.Contains("photo",StringComparison.OrdinalIgnoreCase)?"picture":process=="explorer"?"folder":"program",""));
            }catch(Exception e)when(TextGone(e) || e is System.ComponentModel.Win32Exception){}
        }
        return [..found];
    }
    /// <summary>
    /// What may close when only some windows are needed. Everything with unsaved words stays, also a program this app doesn't know, and with writing every text stays.
    /// </summary>
    internal static (FoundWindow[] Go,string[] Stay) PlanClose(string[] keep,string goal){
        var go=new List<FoundWindow>();var stay=new List<string>();
        bool writing=Regex.IsMatch(goal,@"\b(?:writ\w+|essay|text|letter|notes?|document|homework)\b",RegexOptions.IgnoreCase);
        foreach(var h in Windows()){
            try{
                GetWindowThreadProcessId(h,out uint pid);string process=ProcessName(pid),name=Name(h);
                if(name=="" || pid==(uint)Environment.ProcessId)continue;
                bool browser=Browser(h),text=process is "notepad" or "winword" or "wordpad" or "notepad++" or "soffice.bin" or "onenote";
                if(keep.Contains(name) || name.StartsWith('*') || writing && text || !(CloseRequest.Known(process) || CloseRequest.Safe(process) || process=="win32calc")){stay.Add(name);continue;}
                go.Add(new(h,pid,AutomationClass(h),Clean(name,50),1,browser));
            }catch(Exception e)when(TextGone(e) || e is ArgumentException or System.ComponentModel.Win32Exception){}
        }
        return ([..go],[..stay]);
    }
    /// <summary>Whether a program, not a web page or a folder, shows this name at the start of its title. All windows, also the ones the plan never looked at.</summary>
    internal static bool ShownIn(string stem)=>Windows().Any(h=>{
        try{return Regex.IsMatch(Name(h),@"^\*?"+Regex.Escape(stem)+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase) && !Browser(h) && !ProcessNameOf(h).Equals("explorer",StringComparison.OrdinalIgnoreCase);}
        catch(Exception e)when(TextGone(e) || e is ArgumentException or System.ComponentModel.Win32Exception){return false;}
    });
    /// <summary>A text window that shows this file with words that are not saved. Notepad puts a star before the name.</summary>
    internal static bool Unsaved(string stem)=>Windows().Any(h=>{
        try{return Regex.IsMatch(Name(h),@"^\*"+Regex.Escape(stem)+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase);}
        catch(Exception e)when(TextGone(e) || e is ArgumentException or System.ComponentModel.Win32Exception){return false;}
    });
    static string ProcessNameOf(IntPtr h){GetWindowThreadProcessId(h,out uint pid);return ProcessName(pid);}
    internal static string[] EmptyBoxes(IntPtr h,string goal){
        try{InspectFor(h,goal,out _);return [..BlankFields(h).Select(b=>b.Label).Where(l=>l!="")];}catch(Exception e)when(TextGone(e)){return [];}
    }
    /// <summary>Writes into empty boxes by their names and looks whether it is there. Presses nothing. Null when all are filled.</summary>
    internal static string? FillBoxes(IntPtr h,(string Box,string Value)[] fields,Action ready,CancellationToken token,Action<string> did){
        foreach(var (box,value) in fields){
            string? why=null;
            // A page that answers to every letter builds itself anew, and then the box is another object. It is looked up again, and only an empty one is written in.
            for(int turn=0;turn<4;turn++){
                token.ThrowIfCancellationRequested();ready();Focus(h);RequireFocus(h);why=null;
                try{
                    InspectFor(h,box,out _);var view=RequireView(h);
                    var same=BlankFields(h).Where(b=>b.Label.Equals(box,StringComparison.OrdinalIgnoreCase)).ToArray();
                    if(same.Length!=1){
                        // Written just before the page changed.
                        if(turn>0 && view.Items.Any(i=>i.Kind=="Edit" && (i.Element.Current.Name??"").Equals(box,StringComparison.OrdinalIgnoreCase) && Val(i.Element).Trim()==value))break;
                        why=$"I couldn’t find one empty box called “{box}”.";
                    }
                    else{
                        var field=view.Items[int.Parse(same[0].Id)-1].Element;
                        ready();RequireFocus(h);field.SetFocus();
                        ((ValuePattern)field.GetCurrentPattern(ValuePattern.Pattern)).SetValue(value);
                        bool there=false;
                        for(int i=0;i<20 && !there;i++){there=Val(field).Trim()==value;if(!there && token.WaitHandle.WaitOne(60))token.ThrowIfCancellationRequested();}
                        if(there)break;
                        why=$"“{box}” didn’t take the words.";
                    }
                }catch(Exception e)when(TextGone(e) && e is not InputTakeoverException){why=$"“{box}” changed while I was filling it in.";}
                if(token.WaitHandle.WaitOne(250))token.ThrowIfCancellationRequested();
            }
            if(why!=null)return why;
            did(box);
        }
        return null;
    }
    /// <summary>The slider and the button on the Text size page of Settings. Gives the size before and after, or what went wrong.</summary>
    internal static (int Was,int Is,string? Why) TextScale(IntPtr h,Func<int,int> wanted,Action ready,CancellationToken token){
        AutomationElement? slider=null;
        for(int i=0;i<60 && slider==null;i++){
            try{slider=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Slider)).Cast<AutomationElement>()
                .FirstOrDefault(s=>s.Current.IsEnabled && s.TryGetCurrentPattern(RangeValuePattern.Pattern,out var r) && ((RangeValuePattern)r).Current is {Minimum:100,Maximum:>=200});}catch(Exception e)when(TextGone(e)){}
            if(slider==null && token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
        }
        if(slider==null)return (0,0,"I can’t find the text size on that page.");
        try{
            var range=(RangeValuePattern)slider.GetCurrentPattern(RangeValuePattern.Pattern);int was=(int)Math.Round(range.Current.Value),want=Math.Clamp(wanted(was),100,(int)range.Current.Maximum);
            if(want==was)return (was,was,null);
            ready();RequireFocus(h);range.SetValue(want);
            AutomationElement? apply=null;
            for(int i=0;i<20 && apply==null;i++){
                var buttons=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)).Cast<AutomationElement>().ToArray();
                // By its own number in Windows, or by its name in English.
                apply=buttons.FirstOrDefault(b=>b.Current.IsEnabled && (b.Current.Name=="Apply" || b.Current.AutomationId.Contains("TextSize",StringComparison.OrdinalIgnoreCase) && b.Current.AutomationId.Contains("Apply",StringComparison.OrdinalIgnoreCase)));
                if(apply==null && token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
            }
            if(apply==null){range.SetValue(was);return (was,was,"I can’t find the Apply button for the text size.");}
            ready();RequireFocus(h);((InvokePattern)apply.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            for(int i=0;i<80;i++){
                if(TextSizeNow()==want)return (was,want,null);
                if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
            }
            return (was,TextSizeNow(),"I pressed Apply, but the text size is still the same.");
        }catch(Exception e)when(TextGone(e) && e is not InputTakeoverException){return (0,0,"The settings page changed while I was using it.");}
    }
    internal static int TextSizeNow(){
        using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
        return key?.GetValue("TextScaleFactor") is int size?size:100;
    }
    [DllImport("user32.dll",EntryPoint="SetWindowPos")] static extern bool Lay(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    /// <summary>Two windows next to each other, on the screen of the first. Null when both are there. Places gives what they had before.</summary>
    internal static string? Beside(IntPtr left,IntPtr right,Action ready,CancellationToken token,out Action back){
        var before=new List<(IntPtr H,Rectangle At,bool Large)>();
        back=()=>{foreach(var (h,at,large) in before)if(Candidate(h)){if(!IsZoomed(h))Lay(h,0,at.X,at.Y,at.Width,at.Height,0x14);if(large)ShowWindowAsync(h,3);}};
        var work=System.Windows.Forms.Screen.FromHandle(left).WorkingArea;int half=work.Width/2;
        foreach(var (h,half0) in new[]{(left,new Rectangle(work.X,work.Y,half,work.Height)),(right,new Rectangle(work.X+half,work.Y,work.Width-half,work.Height))}){
            var want=half0;
            token.ThrowIfCancellationRequested();ready();Check(h);
            bool large=IsZoomed(h);
            if(large || IsIconic(h)){
                ShowWindowAsync(h,9);
                for(int i=0;i<30 && (IsZoomed(h) || IsIconic(h));i++)if(token.WaitHandle.WaitOne(40))token.ThrowIfCancellationRequested();
                if(token.WaitHandle.WaitOne(200))token.ThrowIfCancellationRequested();
            }
            before.Add((h,Bounds(h),large));
            // Windows counts an invisible rim as a part of the window. What can be seen should fill the half.
            for(int turn=0;turn<2;turn++){
                var all=Bounds(h);var seen=DwmFrame(h,9,out var r,Marshal.SizeOf<Rect>())==0?Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom):all;
                if(turn==1 && Near(seen,want))break;
                Lay(h,0,want.X-(seen.X-all.X),want.Y-(seen.Y-all.Y),want.Width+(all.Width-seen.Width),want.Height+(all.Height-seen.Height),0x14);
                if(token.WaitHandle.WaitOne(180))token.ThrowIfCancellationRequested();
            }
            var now=DwmFrame(h,9,out var f,Marshal.SizeOf<Rect>())==0?Rectangle.FromLTRB(f.Left,f.Top,f.Right,f.Bottom):Bounds(h);
            // Some windows can't get that narrow. Then the right one stays whole, and the left one takes what is left.
            if(h==right && now.Width>want.Width+19 && now.Width<=work.Width*3/4){
                want=new Rectangle(work.Right-now.Width,work.Y,now.Width,work.Height);var rest=new Rectangle(work.X,work.Y,work.Width-now.Width,work.Height);
                foreach(var (w,place) in new[]{(right,want),(left,rest)}){
                    var all=Bounds(w);var seen=DwmFrame(w,9,out var r,Marshal.SizeOf<Rect>())==0?Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom):all;
                    Lay(w,0,place.X-(seen.X-all.X),place.Y-(seen.Y-all.Y),place.Width+(all.Width-seen.Width),place.Height+(all.Height-seen.Height),0x14);
                    if(token.WaitHandle.WaitOne(180))token.ThrowIfCancellationRequested();
                }
                now=DwmFrame(right,9,out var again,Marshal.SizeOf<Rect>())==0?Rectangle.FromLTRB(again.Left,again.Top,again.Right,again.Bottom):Bounds(right);
            }
            if(!Near(now,want))return $"“{Clean(Name(h),50)}” didn’t take that place. It may not get that small.";
            // To the top without the keyboard focus. The left one gets the focus at the end.
            Lay(h,0,0,0,0,0,0x13);
        }
        ready();Focus(left);
        return null;
    }
    static bool Near(Rectangle a,Rectangle b)=>Math.Abs(a.Left-b.Left)<20 && Math.Abs(a.Right-b.Right)<20 && Math.Abs(a.Top-b.Top)<20 && Math.Abs(a.Bottom-b.Bottom)<20;
}
