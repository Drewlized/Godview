using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace DrewOrbit;

/// <summary>
/// The small list in the lower right corner: what waits, how long, and a cross to cancel it. It never takes the
/// focus, so a click on it does not change which window the person works in, and it stays out of screen pictures.
/// </summary>
internal sealed class WaitingBoard:Window
{
    [DllImport("user32.dll")] static extern int GetWindowLong(nint h,int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(nint h,int i,int v);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint h,uint mode);
    readonly StackPanel rows=new();
    readonly Dictionary<Guid,(TextBlock Left,WaitingState State)> shown=new();
    readonly Action<WaitingItem> drop,approve;

    internal WaitingBoard(Action<WaitingItem> drop,Action<WaitingItem> approve)
    {
        this.drop=drop;this.approve=approve;
        Title="Godview waiting requests";
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;ShowActivated=false;Topmost=true;Focusable=false;
        SizeToContent=SizeToContent.WidthAndHeight;MaxWidth=360;FontFamily=new("Segoe UI Variable Text, Segoe UI");
        Content=new Border{Background=Paint("#F20C1422"),BorderBrush=Paint("#5053697E"),BorderThickness=new(1),CornerRadius=new(14),Padding=new(12,6,6,6),Child=rows};
        SourceInitialized+=(_,_)=>{
            var h=new WindowInteropHelper(this).Handle;
            // No activation, and not in Alt+Tab.
            SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000080);
            SetWindowDisplayAffinity(h,0x11);
            HwndSource.FromHwnd(h)!.AddHook(Message);
        };
        SizeChanged+=(_,_)=>Corner();
    }
    static nint Message(nint h,int message,nint w,nint l,ref bool handled)
    {
        if(message!=0x21)return 0;
        handled=true;return 3; // A click works without making this the active window.
    }
    static SolidColorBrush Paint(string color){var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));brush.Freeze();return brush;}
    /// <summary>The menu and settings open in the same corner. The list goes beside them, never over their buttons.</summary>
    internal Func<System.Drawing.Rectangle?[]>? Beside;
    internal void Corner(){
        if(OwnPlaces.Read(this) is not {} now || DockArea.At(System.Drawing.Point.Empty) is not {} main)return;
        var good=OwnPlaces.Corner(now.Size,main.Work,(int)Math.Round(14*main.Scale),Beside?.Invoke()??[]);
        if(good!=now)OwnPlaces.Move(this,good);
    }

    internal void Update(IReadOnlyList<WaitingItem> items,DateTimeOffset now)
    {
        // Rebuild only when the list changes, so a cross stays under the mouse while the time counts down.
        if(items.Count!=shown.Count || items.Any(i=>!shown.TryGetValue(i.Id,out var row) || row.State!=i.State)){
            rows.Children.Clear();shown.Clear();
            foreach(var item in items)Row(item);
        }
        foreach(var item in items)shown[item.Id].Left.Text=item.State switch{WaitingState.Ringing=>"now",WaitingState.Asking=>"asks",_=>WaitingList.Left(item.Due-now)};
        if(!IsVisible)Show();
        Corner();
    }
    void Row(WaitingItem item)
    {
        bool calls=item.State!=WaitingState.Waiting;
        var row=new DockPanel{Margin=new(0,2,0,2)};
        var cross=Press(item.State==WaitingState.Ringing?"OK":"✕",(item.State==WaitingState.Ringing?"Dismiss ":"Cancel ")+item.Title,()=>drop(item));
        DockPanel.SetDock(cross,Dock.Right);row.Children.Add(cross);
        if(item.State==WaitingState.Asking){var yes=Press("Do it","Do it now: "+item.Title,()=>approve(item));DockPanel.SetDock(yes,Dock.Right);row.Children.Add(yes);}
        var left=new TextBlock{Foreground=Paint(calls?"#FFBD7A":"#83F6FF"),FontSize=13,FontWeight=FontWeights.SemiBold,MinWidth=52,VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(left,Dock.Left);row.Children.Add(left);
        row.Children.Add(new TextBlock{Text=item.Title,ToolTip=item.Question!=""?item.Question:item.Title,Foreground=Paint("#E2EBFA"),FontSize=13,MaxWidth=200,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Margin=new(4,0,8,0)});
        rows.Children.Add(row);shown[item.Id]=(left,item.State);
    }
    static Border Press(string text,string name,Action act)
    {
        var button=new Button{Content=text,ToolTip=name,Focusable=false,MinWidth=26,Height=24,Padding=new(6,0,6,0),Margin=new(2,0,0,0),FontSize=12,Foreground=Paint("#E2EBFA"),Background=Paint("#1B2A3B"),BorderBrush=Paint("#2B435A"),Cursor=System.Windows.Input.Cursors.Hand};
        // The standard button turns light under the mouse and hides its light text.
        var face=new FrameworkElementFactory(typeof(Border));
        face.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));face.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        face.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));face.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(BorderBrushProperty));
        var words=new FrameworkElementFactory(typeof(ContentPresenter));
        words.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);words.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);words.SetValue(MarginProperty,new Thickness(6,0,6,0));
        face.AppendChild(words);button.Template=new(typeof(Button)){VisualTree=face};
        button.MouseEnter+=(_,_)=>button.Background=Paint("#2B4A63");button.MouseLeave+=(_,_)=>button.Background=Paint("#1B2A3B");
        AutomationProperties.SetName(button,name);
        button.Click+=(_,_)=>act();
        return new(){Child=button};
    }
}
