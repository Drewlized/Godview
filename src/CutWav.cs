using System;
using System.Buffers.Binary;

namespace DrewOrbit;

/// <summary>Reads the plain 16-bit, one-channel sound that the video tool or Windows makes. Pure code.</summary>
internal static class CutWav
{
    internal static float[]? Read(ReadOnlySpan<byte> all)
    {
        if(all.Length<44 || !all[..4].SequenceEqual("RIFF"u8) || !all[8..12].SequenceEqual("WAVE"u8))return null;
        bool plain=false;
        for(int at=12;at+8<=all.Length;){
            var name=all.Slice(at,4);uint said=BinaryPrimitives.ReadUInt32LittleEndian(all[(at+4)..]);
            int size=(int)Math.Min(said,(uint)(all.Length-at-8));
            var part=all.Slice(at+8,size);
            if(name.SequenceEqual("fmt "u8) && size>=16)
                plain=BinaryPrimitives.ReadUInt16LittleEndian(part[2..])==1 && BinaryPrimitives.ReadInt32LittleEndian(part[4..])==CutPauses.Rate && BinaryPrimitives.ReadUInt16LittleEndian(part[14..])==16;
            if(name.SequenceEqual("data"u8)){
                if(!plain)return null;
                var sound=new float[size/2];
                for(int i=0;i<sound.Length;i++)sound[i]=BinaryPrimitives.ReadInt16LittleEndian(part[(i*2)..])/32768f;
                return sound;
            }
            at+=8+size+(size&1);
        }
        return null;
    }
}
