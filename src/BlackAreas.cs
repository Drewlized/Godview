using System;
using System.Drawing;

namespace DrewOrbit;

// PrintWindow can draw an app's frame yet leave its video or game area pure
// black. Fill only solid black blocks, from a checked copy of the same window
// on screen. Text, shadows and everything PrintWindow did draw stay untouched.
// A see-through area is black too, and Windows cannot always say which it is.
// So a block is never filled where any other window lies behind this one.
internal static class BlackAreas{
    const int Block=16;

    // At least a tenth of the sampled points must be pure black. Dark themes that
    // use pure black also qualify. For them the fill changes nothing visible.
    internal static bool Suspect(int width,int height,Func<int,int,bool> black){
        int count=0;
        for(int i=1;i<=12;i++)for(int j=1;j<=10;j++)
            if(black(i*width/13,j*height/11))count++;
        return count>=12;
    }

    // Styles that let the screen behind show through. 0x80000 is layered and
    // 0x200000 has no surface of its own. Backdrops 2 and up are Mica and Acrylic.
    internal static bool MayShowThrough(int style,bool shaped,int backdrop)=>
        (style&0x280000)!=0 || shaped || backdrop>=2;

    // Both pictures use three bytes per pixel and the same row length. Only blocks
    // fully inside the limits and clear of every window behind are filled.
    // Returns how many were.
    internal static int Fill(Span<byte> frame,ReadOnlySpan<byte> screen,int stride,int left,int top,int right,int bottom,ReadOnlySpan<Rectangle> behind){
        if(frame.Length!=screen.Length || left<0 || top<0 || right*3>stride || (long)bottom*stride>frame.Length)
            throw new ArgumentException("Unexpected picture layout.");
        int filled=0;
        for(int y=top;y+Block<=bottom;y+=Block)for(int x=left;x+Block<=right;x+=Block){
            bool solid=true;
            foreach(var other in behind)solid&=!other.IntersectsWith(new Rectangle(x,y,Block,Block));
            for(int row=y;row<y+Block && solid;row++)
                solid=frame.Slice(row*stride+x*3,Block*3).IndexOfAnyExcept((byte)0)<0;
            if(!solid)continue;
            bool changed=false;
            for(int row=y;row<y+Block;row++){
                var source=screen.Slice(row*stride+x*3,Block*3);
                changed|=source.IndexOfAnyExcept((byte)0)>=0;
                source.CopyTo(frame.Slice(row*stride+x*3,Block*3));
            }
            if(changed)filled++;
        }
        return filled;
    }
}
