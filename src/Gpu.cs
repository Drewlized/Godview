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
    // One device for every orb: the window's, the small bar's and the pictures in Settings.
    // It ends with the last of them. Only the window thread uses it.
    sealed class Card:IDisposable{
        static readonly Card?[] now=new Card?[2];
        readonly Stack<IDisposable> all=new();
        readonly bool soft;
        int users;
        internal readonly ID3D11Device Device;
        internal readonly ID3D11DeviceContext Context;
        internal readonly ID3D11Buffer Constants;
        internal readonly ID3D11BlendState Add,Plain;
        internal readonly ID3D11RasterizerState Draw;
        internal readonly ID3D11SamplerState Sample;
        readonly Dictionary<string,ID3D11VertexShader> corners=new();
        readonly Dictionary<string,ID3D11PixelShader> colors=new();
        // What a compute program works out before the drawing: the program, where it writes, and how the drawing reads it.
        internal sealed record Prepared(ID3D11ComputeShader Program,ID3D11UnorderedAccessView Write,ID3D11ShaderResourceView Read);
        readonly Dictionary<string,Prepared> prepared=new();
        T Keep<T>(T item) where T:IDisposable {all.Push(item);return item;}
        Card(bool soft){
            this.soft=soft;
            try{
                Device=Keep(D3D11.D3D11CreateDevice(soft?DriverType.Warp:DriverType.Hardware,DeviceCreationFlags.BgraSupport,new[]{FeatureLevel.Level_11_0}));
                Context=Keep(Device.ImmediateContext);
                Constants=Keep(Device.CreateBuffer(80,BindFlags.ConstantBuffer));
                Add=Keep(Device.CreateBlendState(BlendDescription.Additive));
                // Light adds up as it is. The strands in Field.hlsl are weighted by their cover instead.
                Plain=Keep(Device.CreateBlendState(new BlendDescription(Blend.One,Blend.One)));
                Draw=Keep(Device.CreateRasterizerState(RasterizerDescription.CullNone));
                Sample=Keep(Device.CreateSamplerState(SamplerDescription.LinearClamp));
                Context.RSSetState(Draw);Context.PSSetSampler(0,Sample);
                Context.VSSetConstantBuffer(0,Constants);Context.PSSetConstantBuffer(0,Constants);
            }catch{Dispose();throw;}
        }
        internal ID3D11VertexShader Corner(string name,string file)=>corners.TryGetValue(file+name,out var s)?s:corners[file+name]=Keep(Device.CreateVertexShader(Shader(name,"vs_5_0",file)));
        internal ID3D11PixelShader Color(string name,string file)=>colors.TryGetValue(file+name,out var s)?s:colors[file+name]=Keep(Device.CreatePixelShader(Shader(name,"ps_5_0",file)));
        internal Prepared Before(string name,string file,uint count,uint size){
            if(prepared.TryGetValue(file+name,out var one))return one;
            var program=Keep(Device.CreateComputeShader(Shader(name,"cs_5_0",file)));
            var buffer=Keep(Device.CreateBuffer(new BufferDescription(count*size,BindFlags.ShaderResource|BindFlags.UnorderedAccess,ResourceUsage.Default,CpuAccessFlags.None,ResourceOptionFlags.BufferStructured,size)));
            return prepared[file+name]=new(program,Keep(Device.CreateUnorderedAccessView(buffer)),Keep(Device.CreateShaderResourceView(buffer)));
        }
        ID3D11ShaderResourceView? noise;
        internal unsafe ID3D11ShaderResourceView Noise{get{
            if(noise!=null)return noise;
            fixed(ushort* p=Gpu.Noise()){
                var table=Keep(Device.CreateTexture3D(new Texture3DDescription(Format.R16_UNorm,34,34,34,1,BindFlags.ShaderResource,ResourceUsage.Immutable),new SubresourceData((IntPtr)p,34*2,34*34*2)));
                return noise=Keep(Device.CreateShaderResourceView(table));
            }
        }}
        internal static Card Take(bool soft){
            var card=now[soft?1:0]??=new Card(soft);
            card.users++;return card;
        }
        internal void Leave(){
            if(--users>0)return;
            Forget();Dispose();
        }
        // After an error the next orb starts with a new device.
        internal void Forget(){if(now[soft?1:0]==this)now[soft?1:0]=null;}
        public void Dispose(){while(all.TryPop(out var item))item.Dispose();}
    }
    readonly Stack<IDisposable> all=new();
    T Keep<T>(T item) where T:IDisposable {all.Push(item);return item;}
    readonly Card card;
    readonly ID3D11Device device;
    readonly ID3D11DeviceContext ctx;
    readonly ID3D11Texture2D output;
    // For light that is added up. An orb that is drawn in one pass doesn't need it, and it is the biggest part.
    ID3D11Texture2D? scene;ID3D11RenderTargetView? sceneTarget;ID3D11ShaderResourceView? light;
    // Finished pictures come back to the processor through these. Each waits for its turn, the window doesn't.
    internal const int Ahead=2;
    readonly ID3D11Texture2D[] staging=new ID3D11Texture2D[Ahead];
    int first,waiting;
    // Pictures that are being drawn.
    internal int Waiting=>waiting;
    readonly ID3D11RenderTargetView outputTarget;
    readonly uint w,h,ss;
    public Gpu(int width,int height,bool soft){
        w=(uint)width;h=(uint)height;ss=(uint)(soft?1:(w<=370?4:2));
        card=Card.Take(soft);device=card.Device;ctx=card.Context;
        try{
            output=Keep(device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,w,h,1,1,BindFlags.RenderTarget)));
            for(int i=0;i<Ahead;i++)staging[i]=Keep(device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,w,h,1,1,BindFlags.None,ResourceUsage.Staging,CpuAccessFlags.Read)));
            outputTarget=Keep(device.CreateRenderTargetView(output));
        } catch { Dispose();throw; }
    }
    void NeedLight(bool on){
        if(on==(light!=null))return;
        light?.Dispose();sceneTarget?.Dispose();scene?.Dispose();light=null;sceneTarget=null;scene=null;
        if(!on)return;
        scene=device.CreateTexture2D(new Texture2DDescription(Format.R16G16B16A16_Float,w*ss,h*ss,1,ss==4?8u:ss==2?7u:6u,BindFlags.RenderTarget|BindFlags.ShaderResource,ResourceUsage.Default,CpuAccessFlags.None,1,0,ResourceOptionFlags.GenerateMips));
        sceneTarget=device.CreateRenderTargetView(scene);
        light=device.CreateShaderResourceView(scene);
    }
    // Draws one picture and waits for it.
    public void Render(WriteableBitmap target,Span<float> values){Begin(values);Collect(target,true);}
    // Gives the card one picture to draw and returns at once.
    internal unsafe void Begin(Span<float> values){
        if(waiting==Ahead)throw new InvalidOperationException("Collect a picture first.");
        // Another orb may have used the device since.
        ctx.PSSetShaderResource(0,null!);
        values[8]=w;values[9]=h;values[11]=ss==4?2:ss==2?1:0;
        // The last four are for the newer orbs. Older callers leave them out.
        Span<float> all=stackalloc float[20];all.Clear();values.CopyTo(all);
        fixed(float* p=all)ctx.UpdateSubresource(card.Constants,0,null,(IntPtr)p,0,0);
        int design=(int)(values[6]/16);
        if(OrbLooks.Own(design)){DrawOwn(design);Send();return;}
        NeedLight(true);
        ctx.OMSetRenderTargets(sceneTarget!,null);ctx.OMSetBlendState(card.Add);
        ctx.ClearRenderTargetView(sceneTarget!,new Color4(0,0,0,0));
        ctx.RSSetViewport(0,0,w*ss,h*ss);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip);
        Prepare("strandMiddles","Field.hlsl",385*133,32,5,133);
        ctx.VSSetShader(card.Corner("strands","Field.hlsl"));ctx.PSSetShader(card.Color("shine","Field.hlsl"));ctx.DrawInstanced(770,133,0,0);
        ctx.OMSetRenderTargets(outputTarget,null);ctx.OMSetBlendState(null);
        ctx.GenerateMips(light!);ctx.PSSetShaderResource(0,light!);
        ctx.RSSetViewport(0,0,w,h);
        ctx.VSSetShader(card.Corner("plane","Field.hlsl"));ctx.PSSetShader(card.Color("composite","Field.hlsl"));ctx.Draw(3,0);
        ctx.PSSetShaderResource(0,null!);
        Send();
    }
    // Runs a compute program and hands its result to the corners that are drawn next.
    void Prepare(string name,string file,uint count,uint size,uint x,uint y){
        var one=card.Before(name,file,count,size);
        ctx.VSSetShaderResource(1,null!);
        ctx.CSSetConstantBuffer(0,card.Constants);ctx.CSSetShader(one.Program);
        ctx.CSSetUnorderedAccessView(0,one.Write);ctx.Dispatch(x,y,1);
        ctx.CSSetUnorderedAccessView(0,null!);
        ctx.VSSetShaderResource(1,one.Read);
    }
    void Send(){
        ctx.CopyResource(staging[(first+waiting++)%Ahead],output);
        ctx.Flush();
    }
    // Takes the newest finished picture. False when none is finished yet. Without wait it never
    // holds up the window, also while the AI keeps the card busy.
    internal bool Collect(WriteableBitmap target,bool wait=false){
        MappedSubresource mapped=default;ID3D11Texture2D? ready=null;
        while(waiting>0){
            var next=staging[first];
            var result=ctx.Map(next,0,MapMode.Read,wait?Vortice.Direct3D11.MapFlags.None:Vortice.Direct3D11.MapFlags.DoNotWait,out var one);
            if(result.Code==StillDrawing)break;
            if(result.Failure && ready!=null){ctx.Unmap(ready,0);ready=null;}
            result.CheckError();
            if(ready!=null)ctx.Unmap(ready,0);
            (ready,mapped)=(next,one);
            first=(first+1)%Ahead;waiting--;
        }
        if(ready==null)return false;
        try{
            target.WritePixels(new Int32Rect(0,0,(int)w,(int)h),mapped.DataPointer,checked((int)(mapped.RowPitch*h)),(int)mapped.RowPitch);
        } finally {ctx.Unmap(ready,0);}
        return true;
    }
    const int StillDrawing=unchecked((int)0x887A000A);
    // After an error. The next orb then starts with a new device.
    internal void Broken()=>card.Forget();
    bool gone;
    public void Dispose(){
        if(gone)return;
        gone=true;light?.Dispose();sceneTarget?.Dispose();scene?.Dispose();
        while(all.TryPop(out var item))item.Dispose();
        card.Leave();
    }
}

