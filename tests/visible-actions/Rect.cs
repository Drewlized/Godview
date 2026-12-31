// The one WPF type that ActionMotion.cs names, so this test also runs without Windows.
namespace System.Windows{
    public readonly record struct Rect(double X,double Y,double Width,double Height){
        public static Rect Empty=>new(double.PositiveInfinity,double.PositiveInfinity,double.NegativeInfinity,double.NegativeInfinity);
        public bool IsEmpty=>Width<0;public double Left=>X;public double Top=>Y;public double Right=>X+Width;public double Bottom=>Y+Height;
    }
}
