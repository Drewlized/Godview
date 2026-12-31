using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>The logo and the name as pictures for the openings, drawn from the same lines as in Godview's own window.</summary>
internal static class OpeningLogo
{
    internal const int Size=1024,WordWide=1240,WordHigh=155;
    const string Wing="M 2,7 L 10,8 18,21 27,5 34,3 19,29 Q 18,31 16.6,29 Z",Star="M 17.8,1 Q 18.6,8 24,9 Q 18.6,10 17.8,16 Q 17,10 11.6,9 Q 17,8 17.8,1 Z";
    const string God="M16,4 C15,1.6 13,1.6 9,1.6 C3,1.6 1.5,2.5 1.5,8 S3,14.4 9,14.4 C15,14.4 16,13.5 16,10 V8 H9 M30,1.6 C24,1.6 22.5,2.5 22.5,8 S24,14.4 30,14.4 S37.5,13.5 37.5,8 S36,1.6 30,1.6 Z M44,1.6 H51 Q59,1.6 59,8 Q59,14.4 51,14.4 H44 Z";
    const string View="M64,1 L71.8,14.4 L79.6,1 M85.6,0.6 V15.4 M105,1.6 H93 V14.4 H105 M93,8 H103 M110,1 L115,14.4 121.5,3.4 128,14.4 133.5,1";

    static readonly Regex parts=new(@"[A-Z]|-?\d*\.?\d+",RegexOptions.CultureInvariant);
    // Reads the few drawing commands these paths use. All places are absolute.
    internal static GraphicsPath Path(string text){
        var path=new GraphicsPath(FillMode.Winding);var marks=parts.Matches(text);int i=0;char what='M';
        float x=0,y=0,sx=0,sy=0,bx=0,by=0;
        float N()=>float.Parse(marks[i++].Value,CultureInfo.InvariantCulture);
        while(i<marks.Count){
            bool fresh=char.IsLetter(marks[i].Value[0]);
            if(fresh)what=marks[i++].Value[0];
            char last=what;float nx=x,ny=y;
            switch(what){
                case 'M':x=sx=N();y=sy=N();path.StartFigure();what='L';bx=x;by=y;continue;
                case 'L':nx=N();ny=N();path.AddLine(x,y,nx,ny);break;
                case 'H':nx=N();path.AddLine(x,y,nx,y);break;
                case 'V':ny=N();path.AddLine(x,y,x,ny);break;
                case 'Q':{float qx=N(),qy=N();nx=N();ny=N();path.AddBezier(x,y,x+(qx-x)*2/3,y+(qy-y)*2/3,nx+(qx-nx)*2/3,ny+(qy-ny)*2/3,nx,ny);break;}
                case 'C':{float ax=N(),ay=N();bx=N();by=N();nx=N();ny=N();path.AddBezier(x,y,ax,ay,bx,by,nx,ny);x=nx;y=ny;continue;}
                case 'S':{float ax=2*x-bx,ay=2*y-by;bx=N();by=N();nx=N();ny=N();path.AddBezier(x,y,ax,ay,bx,by,nx,ny);x=nx;y=ny;continue;}
                case 'Z':path.CloseFigure();nx=sx;ny=sy;break;
                default:throw new FormatException("Unknown drawing command "+last);
            }
            x=nx;y=ny;bx=x;by=y;
        }
        return path;
    }
    static Bitmap Blank(int w,int h,out Graphics g){
        var b=new Bitmap(w,h,PixelFormat.Format32bppPArgb);g=Graphics.FromImage(b);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.Half;return b;
    }
    static LinearGradientBrush Across(float x0,float y0,float x1,float y1,params (float At,string Color)[] stops)=>new(new PointF(x0,y0),new PointF(x1,y1),Color.Black,Color.Black){
        WrapMode=WrapMode.TileFlipXY,InterpolationColors=new(stops.Length){Positions=[..Array.ConvertAll(stops,s=>s.At)],Colors=[..Array.ConvertAll(stops,s=>ColorTranslator.FromHtml(s.Color))]}};
    internal static Bitmap Draw(){
        var b=Blank(Size,Size,out var g);
        using(g){
            g.ScaleTransform(Size/42f,Size/42f);g.TranslateTransform(3,5.5f);
            using var wing=Path(Wing);using var all=Across(2,3,31,29,(0,"#e2ffff"),(.32f,"#53f7ff"),(.65f,"#4487ff"),(1,"#da9cff"));g.FillPath(all,wing);
            using var left=Path("M 2,7 L 10,8 18,21 Z");using var pale=new SolidBrush(ColorTranslator.FromHtml("#bcf9ff"));g.FillPath(pale,left);
            using var right=Path("M 18,21 L 34,3 19,29 Q 18,31 16.6,29 L 15,26 Z");using var violet=new SolidBrush(Color.FromArgb(115,0x92,0x5e,0xff));g.FillPath(violet,right);
            using var star=Path(Star);using var white=new SolidBrush(ColorTranslator.FromHtml("#eafdff"));g.FillPath(white,star);
        }
        return b;
    }
    internal static Bitmap Word(){
        var b=Blank(WordWide,WordHigh,out var g);
        using(g){
            const float k=1140/138f;g.TranslateTransform(50,(WordHigh-16*k)/2);g.ScaleTransform(k,k);
            using var god=Path(God);using var view=Path(View);
            using var pale=new Pen(ColorTranslator.FromHtml("#f1faff"),2){LineJoin=LineJoin.Round};g.DrawPath(pale,god);
            using var fill=Across(64,0,134,8,(0,"#77f8ff"),(.5f,"#92dfff"),(1,"#b9b3ff"));using var pen=new Pen(fill,2){LineJoin=LineJoin.Round};g.DrawPath(pen,view);
        }
        return b;
    }
    internal static byte[] Pixels(Bitmap b){
        var data=b.LockBits(new(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{var all=new byte[b.Width*b.Height*4];for(int y=0;y<b.Height;y++)Marshal.Copy(data.Scan0+y*data.Stride,all,y*b.Width*4,b.Width*4);return all;}
        finally{b.UnlockBits(data);}
    }
    /// <summary>Where the threads end when they form the logo: mostly on its edges. Four numbers for each of the two
    /// ends of a thread: place, place in the color change, and whether it belongs to the star.</summary>
    internal static float[] Points(byte[] logo,int count){
        var all=new float[count*8];long s=1234567;double Next()=>(s=s*16807%2147483647)/2147483647d;
        bool Full(int x,int y)=>logo[(y*Size+x)*4+3]>127;
        // The star, by its own shape, so that no picture has to be asked for every point.
        using var shape=Path(Star);using var mask=Blank(Size,Size,out var g);
        using(g){g.ScaleTransform(Size/42f,Size/42f);g.TranslateTransform(3,5.5f);g.FillPath(Brushes.White,shape);}
        var star=Pixels(mask);
        for(int i=0;i<count;){
            int x=6+(int)(Next()*1012),y=6+(int)(Next()*1012);
            if(!Full(x,y))continue;
            bool edge=!Full(x+5,y) || !Full(x-5,y) || !Full(x,y+5) || !Full(x,y-5);
            if(!edge && Next()>.16)continue;
            float lx=x/(float)Size*42-3,ly=y/(float)Size*42-5.5f;int o=i*8;
            all[o]=all[o+4]=(x/(float)Size-.5f)*1.5f*1.07f;all[o+1]=all[o+5]=-(y/(float)Size-.5f)*1.5f*1.07f;
            all[o+2]=all[o+6]=Math.Clamp((lx-2+(ly-3))/50,0,1);all[o+3]=all[o+7]=star[(y*Size+x)*4+3]>127?1:0;i++;
        }
        return all;
    }

    /// <summary>The pieces of the broken screen, a web around the middle. Triangles, eight numbers for each corner: its
    /// place, the middle of its piece, two random numbers, and how far it is from the edge of the piece.</summary>
    internal static float[] Pieces(){
        const int n=26;float[] rings=[.09f,.2f,.36f,.58f,.88f,1.28f,1.8f,2.5f,3.5f,5,7.5f,14];
        long s=4242;double Next()=>(s=s*16807%2147483647)/2147483647d;
        var turn=new double[n];for(int i=0;i<n;i++)turn[i]=(i+.75*(Next()-.5))/n*6.2832;
        var web=new PointF[rings.Length][];
        for(int k=0;k<rings.Length;k++){web[k]=new PointF[n];for(int i=0;i<n;i++){double b=turn[i]+(Next()-.5)*.10,q=rings[k]*(1+(Next()-.5)*.34);web[k][i]=new((float)(Math.Cos(b)*q),(float)(Math.Sin(b)*q));}}
        var all=new List<float>();
        void Add(params PointF[] p){
            float x=0,y=0;foreach(var a in p){x+=a.X/p.Length;y+=a.Y/p.Length;}
            float r1=(float)Next(),r2=(float)Next();
            for(int i=0;i<p.Length;i++){
                var a=p[i];var b=p[(i+1)%p.Length];double l=Math.Sqrt((b.X-a.X)*(b.X-a.X)+(b.Y-a.Y)*(b.Y-a.Y));if(l==0)l=1;
                float h=(float)(Math.Abs((b.X-a.X)*(a.Y-y)-(a.X-x)*(b.Y-a.Y))/l);
                all.AddRange([x,y,x,y,r1,r2,h,0,a.X,a.Y,x,y,r1,r2,0,0,b.X,b.Y,x,y,r1,r2,0,0]);
            }
        }
        static PointF Half(PointF a,PointF b)=>new((a.X+b.X)/2,(a.Y+b.Y)/2);
        // From the outside in, so that the middle lies on top.
        for(int k=rings.Length-1;k>0;k--)for(int i=0;i<n;i++){
            int j=(i+1)%n;PointF a=web[k-1][i],b=web[k-1][j],c=web[k][j],d=web[k][i];double v=Next();
            if(v<.35){Add(a,b,c);Add(a,c,d);}
            else if(v<.6){Add(a,b,d);Add(b,c,d);}
            else if(v<.8 && k>4){PointF e=Half(a,d),f=Half(b,c);Add(a,b,f,e);Add(e,f,c,d);}
            else Add(a,b,c,d);
        }
        for(int i=0;i<n;i++)Add(new(0,0),web[0][i],web[0][(i+1)%n]);
        return [..all];
    }
}
