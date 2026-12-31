using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Finds the parts of one display whose pixels really changed since the last
// frame. One instance per display, called by one thread at a time.
internal sealed class SceneChange{
    internal const int Tile=64;
    const int RestlessSeconds=5;
    readonly Size size;
    readonly int cols,rows;
    readonly ulong[] hashes;
    readonly byte[] seconds; // One bit per recent second in which the tile changed.
    long second=long.MinValue;
    bool primed;

    internal SceneChange(Size display){
        if(display.Width<=0 || display.Height<=0)throw new ArgumentOutOfRangeException(nameof(display));
        size=display;
        cols=(display.Width+Tile-1)/Tile;rows=(display.Height+Tile-1)/Tile;
        hashes=new ulong[cols*rows];seconds=new byte[hashes.Length];
    }

    // Rectangles are display-local. The first frame is entirely new.
    internal List<Rectangle> Update(ReadOnlySpan<byte> bgrx,int stride,long nowMs){
        if(stride<size.Width*4 || bgrx.Length<(long)stride*(size.Height-1)+size.Width*4)
            throw new ArgumentException("The frame is smaller than the display.");
        Advance(nowMs);
        var changed=new bool[hashes.Length];
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
            int i=y*cols+x;
            ulong hash=Hash(bgrx,stride,x*Tile,y*Tile,Math.Min(Tile,size.Width-x*Tile),Math.Min(Tile,size.Height-y*Tile));
            if(primed && hashes[i]==hash)continue;
            hashes[i]=hash;changed[i]=true;
            if(primed)seconds[i]|=1;
        }
        primed=true;
        return Merge(changed);
    }

    // A video or animation changes in every recent second. A scroll or an
    // opening dialog does not last that long.
    internal List<Rectangle> Restless(long nowMs){
        Advance(nowMs);
        const int mask=(1<<RestlessSeconds)-1;
        var on=new bool[seconds.Length];
        // The current second may have only just begun, so judge the complete ones.
        for(int i=0;i<on.Length;i++)on[i]=(seconds[i]>>1&mask)==mask;
        return Merge(on);
    }

    void Advance(long nowMs){
        long now=nowMs/1000;
        if(second==long.MinValue || now<second){Array.Clear(seconds);second=now;return;}
        long passed=now-second;
        if(passed==0)return;
        second=now;
        for(int i=0;i<seconds.Length;i++)seconds[i]=passed>=8?(byte)0:(byte)(seconds[i]<<(int)passed);
    }

    // Horizontal runs, then identical runs stacked. Separate changes stay separate.
    List<Rectangle> Merge(bool[] on){
        var done=new List<Rectangle>();
        var open=new List<Rectangle>();
        for(int y=0;y<rows;y++){
            var next=new List<Rectangle>();
            for(int x=0;x<cols;x++){
                if(!on[y*cols+x])continue;
                int start=x;
                while(x<cols && on[y*cols+x])x++;
                var run=Rectangle.FromLTRB(start*Tile,y*Tile,Math.Min(size.Width,x*Tile),Math.Min(size.Height,(y+1)*Tile));
                int above=open.FindIndex(r=>r.Left==run.Left && r.Width==run.Width);
                if(above>=0){run=Rectangle.Union(open[above],run);open.RemoveAt(above);}
                next.Add(run);
            }
            done.AddRange(open);
            open=next;
        }
        done.AddRange(open);
        return done;
    }

    // The fourth byte of a screen copy is not part of the picture.
    static ulong Hash(ReadOnlySpan<byte> pixels,int stride,int x,int y,int width,int height){
        const ulong rgb=0x00FFFFFF00FFFFFF;
        ulong a=0x9E3779B97F4A7C15,b=0xC2B2AE3D27D4EB4F;
        for(int row=0;row<height;row++){
            var line=pixels.Slice((y+row)*stride+x*4,width*4);
            var pairs=MemoryMarshal.Cast<byte,ulong>(line);
            for(int i=0;i<pairs.Length;i++){
                ulong v=pairs[i]&rgb;
                if((i&1)==0)a=BitOperations.RotateLeft(a^v,27)*0x9FB21C651E98DF25;
                else b=BitOperations.RotateLeft(b^v,29)*0xD6E8FEB86659FD93;
            }
            if((width&1)!=0)b=BitOperations.RotateLeft(b^(MemoryMarshal.Read<uint>(line[^4..])&0xFFFFFFu),29)*0xD6E8FEB86659FD93;
        }
        a^=BitOperations.RotateLeft(b,31);
        a^=a>>33;a*=0xFF51AFD7ED558CCD;
        return a^a>>33;
    }
}
