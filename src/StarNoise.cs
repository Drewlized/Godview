using System;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace DrewOrbit;

// The random numbers at the whole places that the star cloud in Orbs.hlsl looks up, the same as h3 there gives.
// Working them out for every point of every picture was most of what that orb cost.
sealed class StarNoise:IDisposable{
    // The first part is for places from -4 to 29 and never changes. The two small ones follow the drift.
    internal const int Side=34,Small=8,Deep=Side+2*Small;
    readonly ID3D11Texture3D table;
    internal readonly ID3D11ShaderResourceView View;
    int first,second;
    internal StarNoise(ID3D11Device device,ID3D11DeviceContext context,float t){
        table=device.CreateTexture3D(new Texture3DDescription(Format.R16_UNorm,Side,Side,Deep,1,BindFlags.ShaderResource));
        try{View=device.CreateShaderResourceView(table);}catch{table.Dispose();throw;}
        Write(context,-4,Side,0);
        (first,second)=Drift(t);Write(context,first,Small,Side);Write(context,second,Small,Side+Small);
    }
    internal static (int,int) Drift(float t)=>((int)MathF.Floor(t*.07f)-3,(int)MathF.Floor(8f-t*.06f)-3);
    // Before each picture. Something is written about once in eight seconds.
    internal void Follow(ID3D11DeviceContext context,float t){
        var (a,b)=Drift(t);
        if(a!=first)Write(context,first=a,Small,Side);
        if(b!=second)Write(context,second=b,Small,Side+Small);
    }
    unsafe void Write(ID3D11DeviceContext context,int from,int side,int z){
        fixed(ushort* p=Numbers(from,side))context.UpdateSubresource(table,0,new Vortice.Mathematics.Box(0,0,z,side,side,z+side),(IntPtr)p,(uint)side*2,(uint)(side*side*2));
    }
    internal static ushort[] Numbers(int from,int side){
        static float Part(float v)=>v-MathF.Floor(v);
        var all=new ushort[side*side*side];
        for(int z=0,at=0;z<side;z++)for(int y=0;y<side;y++)for(int x=0;x<side;x++){
            float a=Part((x+from)*.1031f),b=Part((y+from)*.1031f),c=Part((z+from)*.1031f),d=a*(c+31.32f)+b*(b+31.32f)+c*(a+31.32f);
            all[at++]=(ushort)MathF.Round(Part((a+d+(b+d))*(c+d))*65535);
        }
        return all;
    }
    public void Dispose(){View.Dispose();table.Dispose();}
}
