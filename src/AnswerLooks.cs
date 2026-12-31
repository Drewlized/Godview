using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace DrewOrbit;

/// <summary>Small pictures of the floating answer's styles, for the settings. They take their colors from the style itself.
/// Moving, a circle runs along and the words appear behind it.</summary>
internal static class AnswerLooks
{
    static readonly (string Id,string Sentence)[] about=[("Trail","Words with a light edge, straight on the screen"),("Ink","White words on a small black field")];
    internal static LookPick[] All()=>ReplyStyle.Looks.Select(l=>new LookPick(l.Name,l.Name,about.FirstOrDefault(a=>a.Id==l.Name).Sentence??"",()=>new Sample(l))).ToArray();
    internal static void Move(object picture,bool on){if(picture is Sample sample)sample.Go(on);}
    static SolidColorBrush Paint(System.Drawing.Color c){var b=new SolidColorBrush(Color.FromArgb(c.A,c.R,c.G,c.B));b.Freeze();return b;}

    sealed class Sample : Grid
    {
        const double Wide=92;
        readonly RectangleGeometry shown=new(new(0,0,Wide,40));
        readonly TranslateTransform along=new(Wide,0);
        internal Sample(ReplyLook look){
            // A page behind the words, because that is where they are read.
            Background=new SolidColorBrush(Color.FromRgb(0xDF,0xE6,0xEA));
            bool plate=look.Plate.A>0;
            var words=new Grid{Width=Wide,Height=40,HorizontalAlignment=HorizontalAlignment.Center,Clip=shown};
            if(plate)words.Children.Add(new Border{Background=Paint(look.Plate),CornerRadius=new(9),Height=30});
            var text=new TextBlock{Text="Like this",FontFamily=new("Segoe UI Semibold, Segoe UI"),FontWeight=FontWeights.SemiBold,FontSize=17,Foreground=Paint(look.Text),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            if(!plate && look.Halo.A>0)text.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(look.Halo.R,look.Halo.G,look.Halo.B),BlurRadius=5,ShadowDepth=0,Opacity=1};
            words.Children.Add(text);Children.Add(words);
            var dot=new Ellipse{Width=10,Height=10,Fill=Paint(look.Dot),RenderTransform=along,Margin=new(0,0,Wide+4,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            // From the left edge of the words to just behind them.
            dot.Margin=new(0);along.X=Wide/2+6;Children.Add(dot);
        }
        internal void Go(bool on){
            if(!on){shown.BeginAnimation(RectangleGeometry.RectProperty,null);along.BeginAnimation(TranslateTransform.XProperty,null);return;}
            var time=TimeSpan.FromSeconds(1.1);
            shown.BeginAnimation(RectangleGeometry.RectProperty,new RectAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(2.2),RepeatBehavior=RepeatBehavior.Forever,
                KeyFrames={new LinearRectKeyFrame(new(0,0,0,40),KeyTime.FromTimeSpan(TimeSpan.Zero)),new LinearRectKeyFrame(new(0,0,Wide,40),KeyTime.FromTimeSpan(time))}});
            along.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(2.2),RepeatBehavior=RepeatBehavior.Forever,
                KeyFrames={new LinearDoubleKeyFrame(-Wide/2,KeyTime.FromTimeSpan(TimeSpan.Zero)),new LinearDoubleKeyFrame(Wide/2+6,KeyTime.FromTimeSpan(time))}});
        }
    }
}
