using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Pixels with their color already multiplied by their opacity, 0xAARRGGBB.
internal static class ReplyBlend{
    // a runs from 0 to 256.
    static uint Scaled(uint p,uint a)=>((p&0xFF00FF)*a>>8)&0xFF00FF | ((p>>8)&0xFF00FF)*a&0xFF00FF00;
    internal static uint Over(uint under,uint over,int a){
        if(a<=0 || over==0)return under;
        if(a<256)over=Scaled(over,(uint)a);
        uint cover=over>>24;
        return cover==255?over:over+Scaled(under,256-(cover+(cover>>7)));
    }
    // Puts a picture on another one. Each column has its own strength. Rows outside
    // from..to of the lower picture stay as they are.
    internal static void Put(Span<uint> under,int width,int from,int to,ReadOnlySpan<uint> over,int across,Point at,ReadOnlySpan<int> strength){
        int left=Math.Max(0,-at.X),right=Math.Min(across,width-at.X);
        if(right<=left)return;
        for(int y=Math.Max(0,from-at.Y),end=Math.Min(over.Length/across,to-at.Y);y<end;y++){
            var source=over.Slice(y*across+left,right-left);
            var target=under.Slice((y+at.Y)*width+at.X+left,right-left);
            var level=strength.Slice(left,right-left);
            for(int x=0;x<source.Length;x++)if(source[x]!=0)target[x]=Over(target[x],source[x],level[x]);
        }
    }
}

// The picture of one page of a reply. Windows reads it directly, so a new frame
// makes no copies. Only the part that changed is painted again.
internal sealed unsafe class ReplyCanvas:IDisposable{
    [StructLayout(LayoutKind.Sequential)] struct Header{public int Size,Width,Height;public short Planes,Bits;public int Compression,ImageSize,X,Y,Used,Important;}
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc,ref Header header,uint usage,out nint bits,nint section,uint offset);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    nint dc,section,prior,bits;
    internal readonly Size Size;
    internal readonly Bitmap Image;
    internal nint Dc=>dc;
    internal ReplyCanvas(Size size){
        Size=size;
        var header=new Header{Size=sizeof(Header),Width=size.Width,Height=-size.Height,Planes=1,Bits=32};
        dc=CreateCompatibleDC(0);section=dc==0?0:CreateDIBSection(dc,ref header,0,out bits,0,0);
        if(section==0 || (prior=SelectObject(dc,section))==0){Free();throw new InvalidOperationException("Windows had no room for the reply's picture.");}
        Image=new(size.Width,size.Height,size.Width*4,PixelFormat.Format32bppPArgb,bits);
    }
    internal Span<uint> Pixels=>new((void*)bits,Size.Width*Size.Height);
    internal void Clear(int from,int to)=>Pixels[(from*Size.Width)..(to*Size.Width)].Clear();
    void Free(){
        if(prior!=0)SelectObject(dc,prior);
        if(section!=0)DeleteObject(section);
        if(dc!=0)DeleteDC(dc);
        dc=section=prior=bits=0;
    }
    public void Dispose(){Image?.Dispose();Free();}
}
