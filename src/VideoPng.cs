using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace DrewOrbit;

/// <summary>Opens a finished PNG far enough to know that it is a whole picture: size, average colours of a 4 by 4 grid, and how much of it is clear or solid.</summary>
internal sealed record VideoPng(int Width,int Height,double[,] Grid,double Clear,double Solid,double Spread)
{
    internal static VideoPng? Look(string path)
    {
        try{
            byte[] data=File.ReadAllBytes(path);
            if(data.Length<57||BinaryPrimitives.ReadUInt64BigEndian(data)!=0x89504E470D0A1A0A)return null;
            int width=0,height=0,channels=0;bool ended=false;
            using var packed=new MemoryStream();
            for(int at=8;at+12<=data.Length;){
                int size=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(at));
                if(size<0||size>data.Length-at-12)return null;
                var body=data.AsSpan(at+8,size);
                uint kind=BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at+4));
                if(kind==0x49484452){ // IHDR
                    width=BinaryPrimitives.ReadInt32BigEndian(body);height=BinaryPrimitives.ReadInt32BigEndian(body[4..]);
                    channels=body[9] switch{2=>3,6=>4,_=>0};
                    if(body[8]!=8||channels==0||body[12]!=0||width is <1 or >16384||height is <1 or >16384)return null;
                }else if(kind==0x49444154)packed.Write(body); // IDAT
                else if(kind==0x49454E44){ended=true;break;} // IEND
                at+=size+12;
            }
            if(!ended||width==0)return null;
            packed.Position=0;
            using var open=new ZLibStream(packed,CompressionMode.Decompress);
            int line=width*channels;byte[] now=new byte[line],before=new byte[line];
            var sum=new double[16,4];var count=new double[16];double clear=0,solid=0,low=255,high=0;
            for(int y=0;y<height;y++){
                int filter=open.ReadByte();
                if(filter is <0 or >4)return null;
                open.ReadExactly(now);
                for(int i=0;i<line;i++){
                    int left=i>=channels?now[i-channels]:0,up=before[i],corner=i>=channels?before[i-channels]:0;
                    now[i]+=(byte)(filter switch{1=>left,2=>up,3=>(left+up)/2,4=>Paeth(left,up,corner),_=>0});
                }
                for(int x=0;x<width;x++){
                    int p=x*channels,cell=y*4/height*4+x*4/width,alpha=channels==4?now[p+3]:255;
                    for(int c=0;c<3;c++)sum[cell,c]+=now[p+c];
                    sum[cell,3]+=alpha;count[cell]++;
                    if(alpha==0)clear++;else if(alpha==255)solid++;
                    double light=.3*now[p]+.6*now[p+1]+.1*now[p+2];
                    if(alpha>0){low=Math.Min(low,light);high=Math.Max(high,light);}
                }
                (now,before)=(before,now);
            }
            for(int i=0;i<16;i++)for(int c=0;c<4;c++)sum[i,c]/=Math.Max(1,count[i]);
            return new(width,height,sum,clear/((double)width*height),solid/((double)width*height),Math.Max(0,high-low));
        }catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException){return null;}
    }
    static int Paeth(int a,int b,int c)
    {
        int p=a+b-c,x=Math.Abs(p-a),y=Math.Abs(p-b),z=Math.Abs(p-c);
        return x<=y&&x<=z?a:y<=z?b:c;
    }
}
