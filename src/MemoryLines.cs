using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DrewOrbit;

// The saved facts and rules on the settings panel. Change and Forget return a problem, or
// null when it worked. Clear asks first, with the question kept where all questions are.
internal sealed record MemoryRow(Func<IReadOnlyList<MemoryItem>> Items,Func<MemoryItem,string,string?> Change,Func<MemoryItem,string?> Forget,Action<Action<bool>> Clear,Func<string> Clearing,Action Kept,Action<string> Trouble):SettingRow("Saved lines");

static class MemoryLines{
    // Draws the row. The panel itself knows nothing about memory.
    internal static FrameworkElement? Draw(SettingsPanel panel,SettingRow any){
        if(any is not MemoryRow row)return null;
        var all=new StackPanel{Margin=new(0,6,0,10)};
        IReadOnlyList<MemoryItem> shown=[];
        bool asking=false,filled=false;
        int drawn=0; // A line from an earlier drawing changes nothing any more.
        Action? keep=null;
        var lines=new List<Action<MemoryItem>>();
        void Run(Func<string?> work){string? why=work();row.Trouble(why??"");panel.Refresh();}
        void Fill(){
            drawn++;keep=null;panel.Undo=null;lines.Clear();all.Children.Clear();
            foreach(var item in shown)all.Children.Add(Line(item));
            if(shown.Count==0){
                all.Children.Add(Words("Nothing is saved yet. Say “remember that my editor is Notepad” or “always use Chrome”.",panel));
                return;
            }
            var forget=Small("Forget everything",panel);
            forget.Click+=(_,_)=>{row.Trouble("");row.Clear(Ask);};
            forget.HorizontalAlignment=HorizontalAlignment.Left;forget.Margin=new(0,10,0,0);
            all.Children.Add(forget);
            if(!asking)return;
            forget.Visibility=Visibility.Collapsed;
            all.Children.Add(Words(shown.Count==1?"Forget this line? It can’t be undone.":$"Forget all {shown.Count} lines? This can’t be undone.",panel));
            var yes=Small("Forget all",panel);var no=Small("Keep",panel);no.Margin=new(8,0,0,0);
            yes.Click+=(_,_)=>Run(()=>{string said=row.Clearing();return said==""?null:said;});
            no.Click+=(_,_)=>row.Kept();
            var pair=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,8,0,0)};pair.Children.Add(yes);pair.Children.Add(no);
            all.Children.Add(pair);
            pair.Loaded+=(_,_)=>pair.BringIntoView();
        }
        void Ask(bool show){if(asking==show || panel.Going)return;asking=show;Fill();}
        FrameworkElement Line(MemoryItem item){
            var box=new TextBox{Text=item.Text,MaxLength=PersonalMemory.MaxLength,TextWrapping=TextWrapping.Wrap,Padding=new(9,7,9,7),VerticalAlignment=VerticalAlignment.Center};
            AutomationProperties.SetName(box,(item.Kind==PersonalMemory.Rule?"Rule: ":"Fact: ")+item.Text);
            AutomationProperties.SetHelpText(box,"Change the words and press Enter. Esc puts them back.");
            int mine=drawn;
            void Keep(){
                if(mine!=drawn)return;
                keep=null;panel.Undo=null;
                string text=box.Text.Trim();
                if(text==item.Text)return;
                // An empty line is not a way to forget by accident.
                if(text==""){box.Text=item.Text;return;}
                Run(()=>row.Change(item,text));
            }
            void Start(){
                keep=Keep;
                panel.Undo=()=>{if(box.Text==item.Text)return false;box.Text=item.Text;row.Trouble("");panel.Refresh();return true;};
            }
            box.GotKeyboardFocus+=(_,_)=>Start();
            lines.Add(next=>{
                bool typing=box.IsKeyboardFocused && box.Text!=item.Text && box.Text!=next.Text;
                item=next;if(!typing)box.Text=next.Text;
            });
            box.LostKeyboardFocus+=(_,_)=>Keep();
            box.PreviewKeyDown+=(_,e)=>{if(e.Key!=Key.Enter)return;e.Handled=true;Keep();if(mine==drawn)Start();};
            var x=new Button{Style=(Style)panel.FindResource("Icon"),Content=Geometry.Parse("M1,1 L10,10 M10,1 L1,10"),Margin=new(6,0,0,0),VerticalAlignment=VerticalAlignment.Center,ToolTip="Forget"};
            AutomationProperties.SetName(x,"Forget: "+item.Text);
            x.Click+=(_,_)=>{keep=null;Run(()=>row.Forget(item));};
            var line=new DockPanel{Margin=new(0,3,0,3)};DockPanel.SetDock(x,Dock.Right);
            line.Children.Add(x);line.Children.Add(box);
            return line;
        }
        void Read(){
            var now=row.Items();
            // A line that is being typed in stays as it is.
            if(filled && now.SequenceEqual(shown))return;
            // Only words changed. New boxes would lose the click or the focus that is on its way.
            if(filled && now.Select(i=>i.Id).SequenceEqual(shown.Select(i=>i.Id))){
                var old=shown;shown=now;
                for(int i=0;i<now.Count;i++)if(now[i]!=old[i])lines[i](now[i]);
                return;
            }
            if(now.Count==0 || !now.SequenceEqual(shown))asking=false;
            shown=now;filled=true;Fill();
        }
        Read();panel.Also(Read);
        panel.Leaving+=()=>keep?.Invoke();
        return all;
    }
    static Button Small(string text,SettingsPanel panel)=>new(){Style=(Style)panel.FindResource("Small"),Content=text};
    static TextBlock Words(string text,SettingsPanel panel)=>new(){Text=text,Style=(Style)panel.FindResource("Quiet"),Margin=new(0,8,0,0)};
}
