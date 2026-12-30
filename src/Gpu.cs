using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
namespace DrewOrbit;

sealed partial class Gpu : IDisposable {
    [DllImport("d3dcompiler_47.dll",CharSet=CharSet.Ansi)]
    static extern int D3DCompile(byte[] code,nuint len,string? source,IntPtr macros,IntPtr includes,string entry,string target,uint flags,uint fx,out IntPtr blob,out IntPtr errors);
    static unsafe byte[] ReadBlob(IntPtr b) {
        if(b==0)return Array.Empty<byte>();
        try{
            void** vt=*(void***)b;
            var data=((delegate* unmanaged[Stdcall]<IntPtr,IntPtr>)vt[3])(b);
            var size=((delegate* unmanaged[Stdcall]<IntPtr,nuint>)vt[4])(b);
            byte[] output=new byte[(int)size];Marshal.Copy(data,output,0,output.Length);
            return output;
        }finally{Marshal.Release(b);}
    }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Lazy<byte[]>> programs=new();
    static byte[] Shader(string name,string target,string file="Field.hlsl")=>
        programs.GetOrAdd(file+" "+name,_=>new(()=>Compile(name,target,file))).Value;
    static byte[] Compile(string name,string target,string file){
        using var s=typeof(Gpu).Assembly.GetManifestResourceStream(file)!;
        using var reader=new StreamReader(s);
        var source=Encoding.ASCII.GetBytes(reader.ReadToEnd());
        int result=D3DCompile(source,(nuint)source.Length,null,0,0,name,target,32768,0,out var data,out var errors);
        var message=Encoding.ASCII.GetString(ReadBlob(errors));
        var output=ReadBlob(data);
        if(result<0)throw new Exception(message);
        return output;
    }
    readonly Stack<IDisposable> all=new();
    T Keep<T>(T item) where T:IDisposable {all.Push(item);return item;}
    readonly ID3D11Device device;
    readonly ID3D11DeviceContext ctx;
    readonly ID3D11Buffer constants;
    readonly ID3D11VertexShader strands,plane;
    readonly ID3D11PixelShader shine,composite;
    readonly ID3D11Texture2D scene,output,staging;
    readonly ID3D11RenderTargetView sceneTarget,outputTarget;
    readonly ID3D11ShaderResourceView light;
    readonly ID3D11BlendState add;
    readonly ID3D11RasterizerState draw;
    readonly ID3D11SamplerState sample;
    readonly uint w,h,ss;
    public Gpu(int width,int height,bool soft){
        try{
            w=(uint)width;h=(uint)height;ss=(uint)(soft?1:(w<=370?4:2));
            device=Keep(D3D11.D3D11CreateDevice(soft?DriverType.Warp:DriverType.Hardware,DeviceCreationFlags.BgraSupport,new[]{FeatureLevel.Level_11_0}));
            ctx=Keep(device.ImmediateContext);
            constants=Keep(device.CreateBuffer(80,BindFlags.ConstantBuffer));
            strands=Keep(device.CreateVertexShader(Shader("strands","vs_5_0")));
            plane=Keep(device.CreateVertexShader(Shader("plane","vs_5_0")));
            shine=Keep(device.CreatePixelShader(Shader("shine","ps_5_0")));
            composite=Keep(device.CreatePixelShader(Shader("composite","ps_5_0")));
            scene=Keep(device.CreateTexture2D(new Texture2DDescription(Format.R16G16B16A16_Float,w*ss,h*ss,1,ss==4?8u:ss==2?7u:6u,BindFlags.RenderTarget|BindFlags.ShaderResource,ResourceUsage.Default,CpuAccessFlags.None,1,0,ResourceOptionFlags.GenerateMips)));
            output=Keep(device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,w,h,1,1,BindFlags.RenderTarget)));
            staging=Keep(device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,w,h,1,1,BindFlags.None,ResourceUsage.Staging,CpuAccessFlags.Read)));
            sceneTarget=Keep(device.CreateRenderTargetView(scene));
            outputTarget=Keep(device.CreateRenderTargetView(output));
            light=Keep(device.CreateShaderResourceView(scene));
            add=Keep(device.CreateBlendState(BlendDescription.Additive));
            draw=Keep(device.CreateRasterizerState(RasterizerDescription.CullNone));
            sample=Keep(device.CreateSamplerState(SamplerDescription.LinearClamp));
            ctx.RSSetState(draw);ctx.PSSetSampler(0,sample);
            ctx.VSSetConstantBuffer(0,constants);ctx.PSSetConstantBuffer(0,constants);
        } catch { Dispose();throw; }
    }
    public unsafe void Render(WriteableBitmap target,Span<float> values){
        values[8]=w;values[9]=h;values[11]=ss==4?2:ss==2?1:0;
        // The last four are for the newer orbs. Older callers leave them out.
        Span<float> all=stackalloc float[20];all.Clear();values.CopyTo(all);
        fixed(float* p=all)ctx.UpdateSubresource(constants,0,null,(IntPtr)p,0,0);
        int design=(int)(values[6]/16);
        if(OrbLooks.Own(design)){DrawOwn(design);Copy(target);return;}
        ctx.OMSetRenderTargets(sceneTarget,null);ctx.OMSetBlendState(add);
        ctx.ClearRenderTargetView(sceneTarget,new Color4(0,0,0,0));
        ctx.RSSetViewport(0,0,w*ss,h*ss);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip);
        ctx.VSSetShader(strands);ctx.PSSetShader(shine);ctx.DrawInstanced(770,133,0,0);
        ctx.OMSetRenderTargets(outputTarget,null);ctx.OMSetBlendState(null);
        ctx.GenerateMips(light);ctx.PSSetShaderResource(0,light);
        ctx.RSSetViewport(0,0,w,h);
        ctx.VSSetShader(plane);ctx.PSSetShader(composite);ctx.Draw(3,0);
        ctx.PSSetShaderResource(0,null!);
        Copy(target);
    }
    void Copy(WriteableBitmap target){
        ctx.CopyResource(staging,output);
        var mapped=ctx.Map(staging,0,MapMode.Read,Vortice.Direct3D11.MapFlags.None);
        try{
            target.WritePixels(new Int32Rect(0,0,(int)w,(int)h),mapped.DataPointer,checked((int)(mapped.RowPitch*h)),(int)mapped.RowPitch);
        } finally {ctx.Unmap(staging,0);}
    }
    public void Dispose(){while(all.TryPop(out var item))item.Dispose();}
}

