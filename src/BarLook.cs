using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DrewOrbit;

// The bar's look. The orb above a dark blue bar stays the default. The plain bar is only the
// bar, black or white. Colors and sizes come from small-bar-settings/values.json.
static class BarLook{
    internal const double Height=38,Tall=106; // The bar, and the bar with room for its caption.
    internal static bool Plain {get;set;}
    internal static bool Light {get;set;}
    static string Pick(string orb,string dark,string light)=>!Plain?orb:Light?light:dark;
    internal static string Back=>Pick("#F10C1422","#000000","#FFFFFF");
    internal static string Text=>Pick("#ECF6FF","#FFFFFF","#06222E");
    internal static string Quiet=>Pick("#8DAAC0","#B3BABD","#49626D");
    internal static string Control=>Pick("#124359","#222627","#E3EEF2");
    internal static string Line=>Pick("#5053697E","#2D3335","#CBDDE4");
    internal static string Accent=>Pick("#77E6F6","#FF5C99","#C9125C");
}

public partial class Popup{
    // What each part had before the plain bar, so that the orb look comes back exactly.
    readonly Dictionary<(DependencyObject Part,DependencyProperty Of),object> orbLook=[];
    void Dress(DependencyObject part,DependencyProperty of,object value){
        orbLook.TryAdd((part,of),part.ReadLocalValue(of));
        part.SetValue(of,value);
    }
    // First, so that the orb look then sets its own sizes and colors on the usual parts.
    void UndressBar(){
        foreach(var ((part,of),value) in orbLook)
            if(value==DependencyProperty.UnsetValue)part.ClearValue(of);else part.SetValue(of,value);
        orbLook.Clear();
    }
    // Last, after the orb look.
    void DressBar(){
        if(!BarLook.Plain)return;
        Dress(MiniArt,VisibilityProperty,Visibility.Collapsed);
        Dress(Pill.RowDefinitions[0],RowDefinition.HeightProperty,new GridLength(0));
        Dress(MiniBar,Grid.RowProperty,1);
        Dress(MiniBar,MarginProperty,new Thickness(0));
        Dress(MiniBar,HeightProperty,BarLook.Height);
        Dress(MiniBar,MinWidthProperty,158d);
        Dress(MiniBar,Border.CornerRadiusProperty,new CornerRadius(BarLook.Height/2));
        Dress(MiniBar,Border.PaddingProperty,new Thickness(8,0,4,0));
        Dress(MiniBar,Border.BackgroundProperty,Brush(BarLook.Back));
        Dress(MiniBar,Border.BorderBrushProperty,Brush(serious?"#FF5245":BarLook.Line));
        // The glow has its switch under Look. No width, because others show and hide this button.
        Dress(GlowMini,MaxWidthProperty,0d);Dress(GlowMini,MarginProperty,new Thickness(0));
        Dress(PillDot,WidthProperty,9d);Dress(PillDot,HeightProperty,9d);
        Dress(PillTitle,TextBlock.FontSizeProperty,14d);
        Dress(PillTitle,TextBlock.ForegroundProperty,Brush(BarLook.Text));
        Dress(PillTitle,MarginProperty,new Thickness(2,0,12,0));
        Dress(CaptureLabel,TextBlock.ForegroundProperty,Brush(BarLook.Quiet));
        Dress(PillMic,WidthProperty,28d);Dress(PillMic,HeightProperty,28d);
        Dress(PillMic,ForegroundProperty,Brush(BarLook.Text));
        Dress(PillMic,BackgroundProperty,Brush(BarLook.Control));
        Dress(BarSettings,WidthProperty,28d);Dress(BarSettings,HeightProperty,28d);
        Dress(BarSettings,ForegroundProperty,Brush(BarLook.Text));
        if(FindName("HearLevel") is Panel level)
            foreach(var bar in level.Children)if(bar is System.Windows.Shapes.Shape shape)Dress(shape,System.Windows.Shapes.Shape.FillProperty,Brush(BarLook.Text));
        foreach(var card in new[]{CaptionPill,SmallCard}){
            Dress(card,Border.BackgroundProperty,Brush(BarLook.Back));
            Dress(card,Border.CornerRadiusProperty,new CornerRadius(18));
            Dress(card,Border.BorderThicknessProperty,new Thickness(1));
            Dress(card,Border.BorderBrushProperty,Brush(BarLook.Line));
        }
        Dress(PillText,TextBlock.ForegroundProperty,Brush(BarLook.Text));
        Dress(CardText,TextBlock.ForegroundProperty,Brush(BarLook.Text));
        Dress(CardTitle,TextBlock.ForegroundProperty,Brush(BarLook.Quiet));
        Dress(CardClose,ForegroundProperty,Brush(BarLook.Text));
        Dress(CardAction,BackgroundProperty,Brush(BarLook.Control));
        Dress(CardAction,ForegroundProperty,Brush(BarLook.Text));
        if(mini)Height=SmallHeight;
    }
    void ChooseBar(bool plain,bool light){
        BarLook.Plain=plain;BarLook.Light=light;
        panel?.Paint(light);
        SetLook();dockLast=null;RefreshPill();Keep();
    }
    SettingRow[] BarRows()=>[
        new ChoiceRow("Bar",["With orb","Plain"],()=>BarLook.Plain?"Plain":"With orb",v=>ChooseBar(v=="Plain",BarLook.Light),"Plain is only the small bar"),
        new ChoiceRow("Colors",["Dark","Light"],()=>BarLook.Light?"Light":"Dark",v=>ChooseBar(BarLook.Plain,v=="Light"),"For this panel and the plain bar")];
}
