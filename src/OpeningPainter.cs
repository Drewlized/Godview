using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Box=Vortice.Mathematics.Box;
using Size=System.Drawing.Size;

namespace DrewOrbit;

/// <summary>Draws one moment of an opening with the graphics card, for one display. The same code serves the screen
/// and the pictures in the check. Used by one thread.</summary>
internal sealed class OpeningPainter:IDisposable
{
    internal const int MostLines=70000,FewestLines=16000;

    // --- Shaders
    [DllImport("d3dcompiler_47.dll",CharSet=CharSet.Ansi)]
    static extern int D3DCompile(byte[] code,nuint length,string? source,nint macros,nint includes,string entry,string target,uint flags,uint effects,out nint blob,out nint errors);
    static unsafe byte[] Take(nint blob){
        if(blob==0)return [];
        try{
            void** table=*(void***)blob;
            var data=((delegate* unmanaged[Stdcall]<nint,nint>)table[3])(blob);
            var size=((delegate* unmanaged[Stdcall]<nint,nuint>)table[4])(blob);
            return new ReadOnlySpan<byte>((void*)data,(int)size).ToArray();
        }finally{Marshal.Release(blob);}
    }
    internal static byte[] Compile(byte[] source,string name,string? target=null){
        int result=D3DCompile(source,(nuint)source.Length,"Openings.hlsl",0,0,name,target??(name is "screen" or "thread" or "shard"?"vs_5_0":"ps_5_0"),32768,0,out var data,out var errors);
        string message=Encoding.ASCII.GetString(Take(errors));var output=Take(data);
        if(result<0)throw new InvalidOperationException("Opening shader "+name+": "+message);
        return output;
    }
    static byte[] Source(){
        using var stream=typeof(OpeningPainter).Assembly.GetManifestResourceStream("Openings.hlsl")!;using var copy=new MemoryStream();stream.CopyTo(copy);return copy.ToArray();
    }
    internal static readonly string[] Every=["screen","thread","light","crystal","eclipse","eye","title","down","up","finish","shard","glass","still"];
    static string[] Needed(int mode)=>[..mode switch{<0=>new[]{"eye"},Opening.Glassy=>["crystal","shard","glass","still"],1=>["thread","light","eclipse"],_=>["thread","light","crystal"]},"screen","title","down","up","finish"];
    /// <summary>The finished programs. Making them takes about half a second, so they are kept in a file until the source changes.</summary>
    static Dictionary<string,byte[]> Programs(int mode,string? folder){
        var source=Source();string mark=Convert.ToHexString(SHA256.HashData(source))[..16];
        var tasks=Needed(mode).ToDictionary(n=>n,n=>Task.Run(()=>{
            string? file=folder==null?null:Path.Combine(folder,$"{n}-{mark}.cso");
            // A file has its own check, so a damaged one is made again.
            try{if(file!=null && File.Exists(file)){var kept=File.ReadAllBytes(file);if(kept.Length>40 && SHA256.HashData(kept.AsSpan(32)).AsSpan().SequenceEqual(kept.AsSpan(0,32)))return kept[32..];}}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
            var made=Compile(source,n);
            if(file!=null)try{
                Directory.CreateDirectory(folder!);
                foreach(var old in Directory.EnumerateFiles(folder!,n+"-*"))if(old!=file)File.Delete(old);
                string part=file+"."+Guid.NewGuid().ToString("N")+".tmp";File.WriteAllBytes(part,[..SHA256.HashData(made),..made]);File.Move(part,file,true);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
            return made;
        }));
        return tasks.ToDictionary(t=>t.Key,t=>t.Value.GetAwaiter().GetResult());
    }

    // --- Device
    readonly Stack<IDisposable> all=new();
    T Keep<T>(T item) where T:IDisposable{all.Push(item);return item;}
    readonly Opening opening;
    readonly ID3D11DeviceContext context;
    readonly ID3D11Buffer constants;
    readonly ID3D11VertexShader screen;
    readonly ID3D11VertexShader? thread,shard;
    readonly ID3D11PixelShader? light,glass,still;
    readonly ID3D11PixelShader back,title,down,up,finish;
    readonly ID3D11Buffer? points,pieces;
    readonly uint corners;
    readonly ID3D11InputLayout? layout,shardLayout;
    readonly ID3D11ShaderResourceView logo,word;
    readonly ID3D11BlendState add,over;
    readonly bool software;
    internal ID3D11Device Device{get;}
    internal string Card{get;}="";
    internal string CardName{get;}="";

    /// <param name="software">Windows' own drawing on the processor. For checks only.</param>
    /// <param name="cache">Where the finished shaders are kept. Null keeps nothing.</param>
    internal OpeningPainter(Opening opening,bool software=false,string? cache=null){
        this.opening=opening;this.software=software;
        try{
            Device=Keep(D3D11.D3D11CreateDevice(software?DriverType.Warp:DriverType.Hardware,DeviceCreationFlags.BgraSupport,[FeatureLevel.Level_11_0]));
            context=Keep(Device.ImmediateContext);
            using(var dxgi=Device.QueryInterface<IDXGIDevice1>()){
                using var adapter=dxgi.GetAdapter();Card=adapter.Description.Description.TrimEnd('\0');
                // Windows without a driver draws on the processor. That would only stutter.
                if(!software && adapter.Description.VendorId==0x1414)throw new NotSupportedException("No graphics driver.");
                dxgi.MaximumFrameLatency=1;
                // Not behind everything else: while the AI loads, single pictures then waited for it and the film stuttered. It keeps
                // to a quarter of the card by itself (OpeningPace), and makes room for games and other programs.
                var id=adapter.Description.Luid;CardName=CardUse.Name((uint)id.HighPart,(uint)id.LowPart);
            }
            var programs=Programs(opening.Mode,cache);
            constants=Keep(Device.CreateBuffer((uint)Marshal.SizeOf<Values>(),BindFlags.ConstantBuffer));
            screen=Keep(Device.CreateVertexShader(programs["screen"]));
            ID3D11PixelShader Pixel(string name)=>Keep(Device.CreatePixelShader(programs[name]));
            back=Pixel(opening.Mode<0?"eye":opening.Mode==1?"eclipse":"crystal");
            title=Pixel("title");down=Pixel("down");up=Pixel("up");finish=Pixel("finish");
            using var picture=OpeningLogo.Draw();using var name=OpeningLogo.Word();
            var pixels=OpeningLogo.Pixels(picture);logo=Picture(pixels,picture.Size);word=Picture(OpeningLogo.Pixels(name),name.Size);
            if(opening.Threads){
                thread=Keep(Device.CreateVertexShader(programs["thread"]));light=Pixel("light");
                points=Keep(Device.CreateBuffer(OpeningLogo.Points(pixels,MostLines),BindFlags.VertexBuffer));
                layout=Keep(Device.CreateInputLayout([new InputElementDescription("LOGO",0,Format.R32G32B32A32_Float,0,0)],programs["thread"]));
            }
            if(opening.Glass){
                shard=Keep(Device.CreateVertexShader(programs["shard"]));glass=Pixel("glass");still=Pixel("still");
                var web=OpeningLogo.Pieces();corners=(uint)web.Length/8;pieces=Keep(Device.CreateBuffer(web,BindFlags.VertexBuffer));
                shardLayout=Keep(Device.CreateInputLayout([new InputElementDescription("CORNER",0,Format.R32G32B32A32_Float,0,0),new InputElementDescription("PIECE",0,Format.R32G32B32A32_Float,16,0)],programs["shard"]));
            }
            add=Keep(Device.CreateBlendState(new BlendDescription(Blend.One,Blend.One)));over=Keep(Device.CreateBlendState(new BlendDescription(Blend.One,Blend.InverseSourceAlpha)));
            context.RSSetState(Keep(Device.CreateRasterizerState(RasterizerDescription.CullNone)));
            context.PSSetSampler(0,Keep(Device.CreateSamplerState(SamplerDescription.LinearClamp)));
            context.VSSetConstantBuffer(0,constants);context.PSSetConstantBuffer(0,constants);
        }catch{Dispose();throw;}
    }
    ID3D11ShaderResourceView Picture(byte[] pixels,Size size){
        var texture=Keep(Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,(uint)size.Width,(uint)size.Height,1,0,BindFlags.ShaderResource|BindFlags.RenderTarget,ResourceUsage.Default,CpuAccessFlags.None,1,0,ResourceOptionFlags.GenerateMips)));
        context.UpdateSubresource(pixels,texture,0,(uint)size.Width*4,0);
        var view=Keep(Device.CreateShaderResourceView(texture));context.GenerateMips(view);return view;
    }

    // --- The real screen, for the glass. Only here in the card's memory, and gone with the painter.
    readonly List<(ID3D11ShaderResourceView Picture,OpeningPath.View View,Size Size)> screens=new();
    /// <param name="pixels">Blue, green, red and an unused byte for each pixel, from the top.</param>
    internal unsafe void Show(nint pixels,Size size,OpeningPath.View view){
        var texture=Keep(Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,(uint)size.Width,(uint)size.Height,1,0,BindFlags.ShaderResource|BindFlags.RenderTarget,ResourceUsage.Default,CpuAccessFlags.None,1,0,ResourceOptionFlags.GenerateMips)));
        context.UpdateSubresource(texture,0,null,pixels,(uint)size.Width*4,0);
        var from=Keep(Device.CreateShaderResourceView(texture));context.GenerateMips(from);screens.Add((from,view,size));
    }
    void Pieces(Canvas c,float t){
        v.Cover=OpeningPath.Cover(opening,t);bool whole=OpeningPath.Whole(opening,t);
        context.OMSetBlendState(over);
        foreach(var own in new[]{true,false})foreach(var s in screens){
            // Until it breaks there is only this display's own picture, also behind the cracks.
            if((s.View==c.View)!=own || whole && !own)continue;
            v.FromX0=s.View.X;v.FromY0=s.View.Y;v.FromStepX=s.View.StepX;v.FromStepY=s.View.StepY;v.FromW=s.Size.Width;v.FromH=s.Size.Height;Send();
            context.PSSetShaderResource(5,s.Picture);
            if(whole){context.VSSetShader(screen);Cover(still!);}
            context.IASetInputLayout(shardLayout);context.IASetVertexBuffer(0,pieces!,32);context.VSSetShader(shard);context.PSSetShader(glass);context.Draw(corners,0);
            context.IASetInputLayout(null);
        }
        context.VSSetShader(screen);context.PSUnsetShaderResource(5);context.OMSetBlendState(null);
    }

    // --- One display
    internal sealed class Canvas:IDisposable{
        readonly Stack<IDisposable> all=new();
        internal readonly (ID3D11RenderTargetView To,ID3D11ShaderResourceView From,uint W,uint H)[] Steps;
        internal readonly Size Size,Inner;
        internal readonly OpeningPath.View View;
        internal Canvas(ID3D11Device device,Size size,Size inner,OpeningPath.View view){
            Size=size;Inner=inner;View=view;Steps=new (ID3D11RenderTargetView,ID3D11ShaderResourceView,uint,uint)[8];
            try{
                uint w=(uint)inner.Width,h=(uint)inner.Height;
                for(int i=0;i<8;i++){
                    // The first is the picture itself, with smaller copies for the flight. The others hold the glow.
                    var texture=device.CreateTexture2D(new Texture2DDescription(Format.R16G16B16A16_Float,w,h,1,i==0?0u:1u,BindFlags.RenderTarget|BindFlags.ShaderResource,ResourceUsage.Default,CpuAccessFlags.None,1,0,i==0?ResourceOptionFlags.GenerateMips:ResourceOptionFlags.None));all.Push(texture);
                    var to=device.CreateRenderTargetView(texture,new RenderTargetViewDescription(texture,RenderTargetViewDimension.Texture2D));all.Push(to);
                    var from=device.CreateShaderResourceView(texture);all.Push(from);
                    Steps[i]=(to,from,w,h);w=Math.Max(2,w/2);h=Math.Max(2,h/2);
                }
            }catch{Dispose();throw;}
        }
        public void Dispose(){while(all.TryPop(out var item))item.Dispose();}
    }
    /// <param name="share">The part of the full sharpness that is drawn. The last step always has the size of the display.</param>
    internal Canvas Make(Size size,OpeningPath.View view,double share){
        share=Math.Min(share,2560d/Math.Max(size.Width,size.Height));if(share>1)share=1;
        return new(Device,size,new(Math.Max(16,(int)(size.Width*share)),Math.Max(16,(int)(size.Height*share))),view);
    }

    /// <summary>Where the circle of the small bar is, in the picture's own measure, its main color, and how far away the side displays are.</summary>
    internal readonly record struct Scene(float X,float Y,float Radius,float Reach,bool Wide,float Side,int Color=Blue);
    /// <summary>The main color of Godview's circle, as red, green and blue.</summary>
    internal const int Blue=0x7FF3FF;
    // Next to the normal color, so that the normal one changes nothing.
    static float Tint(int color,int shift)=>(float)Math.Pow(Math.Max(1,color>>shift&255)/(double)(Blue>>shift&255),2.2);

    [StructLayout(LayoutKind.Sequential)] struct Values{
        internal float W,H,X,Y, StepX,StepY,Time,Hit, Back,Air,Name,First, LandX,LandY,Size,Edge, In,Out,Rays,Light, Wide,Side;internal int Mode;internal float LogoLevel, PixelX,PixelY,FromX,FromY, WordLevel,Share,Spare1,Spare2, OrbX,OrbY,OrbRadius,Whole, FromX0,FromY0,FromStepX,FromStepY, FromW,FromH,Cover,Spare3, Red,Green,Blue,Jump;
    }
    Values v;
    unsafe void Send(){fixed(Values* p=&v)context.UpdateSubresource(constants,0,null,(nint)p,0,0);}
    void Aim(ID3D11RenderTargetView to,float w,float h){context.OMSetRenderTargets(to);context.RSSetViewport(0,0,w,h);}
    void Cover(ID3D11PixelShader how){context.PSSetShader(how);context.Draw(3,0);}

    /// <summary>A still moment that flies to the small bar. Its scene is drawn once, and then only the last step is.</summary>
    /// <param name="At">The moment that is seen.</param><param name="Fresh">Draw it now. Otherwise the canvas still has it.</param>
    internal readonly record struct Frozen(float At,bool Fresh,float In);

    void Set(Canvas c,float t,int lines,Scene scene){
        var o=opening;var (w,h)=(c.Inner.Width,c.Inner.Height);
        var (x,y,size,edge)=OpeningPath.Land(o,t,scene.X,scene.Y,scene.Radius,scene.Reach);
        var (fadeIn,fadeOut)=OpeningPath.Fade(o,t);
        float stepX=c.View.StepX*c.Size.Width/w,stepY=c.View.StepY*c.Size.Height/h,k=2/stepX;
        v=new(){W=w,H=h,X=c.View.X,Y=c.View.Y,StepX=stepX,StepY=stepY,Time=t,Hit=o.Hit,Back=o.Back,Air=OpeningPath.Air(o,t),Name=o.Name,
            LandX=x,LandY=y,Size=size,Edge=edge,In=fadeIn,Out=fadeOut,Rays=OpeningPath.Rays(o,t),Light=110000f/Math.Max(1,lines)*.34f,
            Wide=scene.Wide?1:0,Side=scene.Side,Mode=o.Mode,LogoLevel=Math.Max(0,MathF.Log2(OpeningLogo.Size/(.75f*k))),
            WordLevel=Math.Max(0,MathF.Log2(OpeningLogo.WordWide/(.62f*k))),Share=w/(float)c.Size.Width,
            OrbX=scene.X,OrbY=scene.Y,OrbRadius=scene.Radius,Whole=o.Whole,Red=Tint(scene.Color,16),Green=Tint(scene.Color,8),Blue=Tint(scene.Color,0),Jump=o.Jumps?o.Land:99};
    }
    internal void Draw(Canvas c,float t,int lines,Scene scene,ID3D11RenderTargetView output,Frozen? frozen=null){
        var o=opening;var (w,h)=(c.Inner.Width,c.Inner.Height);var main=c.Steps[0];
        if(frozen is not {Fresh:false})DrawScene(c,frozen?.At??t,lines,scene);
        Set(c,t,lines,scene);if(frozen is {} f){
            v.In=f.In;
            // A still picture has edges. It becomes a round one before it leaves its place.
            if(!o.Jumps){v.Air=0;v.Edge=v.Size*OpeningPath.Round(o,t,scene.Reach);}
        }
        context.OMSetBlendState(null);context.PSUnsetShaderResource(0);
        context.IASetInputLayout(null);context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);context.VSSetShader(screen);
        Aim(output,c.Size.Width,c.Size.Height);
        if(t>=o.Land && frozen==null || frozen is {Fresh:true})context.GenerateMips(main.From);
        v.W=c.Size.Width;v.H=c.Size.Height;v.StepX=c.View.StepX;v.StepY=c.View.StepY;Send();
        context.PSSetShaderResource(0,main.From);context.PSSetShaderResource(1,c.Steps[1].From);
        // Once the glass is whole, nothing may be behind it: it fades into the real screen.
        if(o.Glass && screens.Count>0 && OpeningPath.Whole(o,t))context.ClearRenderTargetView(output,new Vortice.Mathematics.Color4(0,0,0,0));else Cover(finish);
        if(o.Glass && screens.Count>0)Pieces(c,t);
        context.PSUnsetShaderResource(0);context.PSUnsetShaderResource(1);
        context.OMSetRenderTargets((ID3D11RenderTargetView?)null!);
    }
    void DrawScene(Canvas c,float t,int lines,Scene scene){
        var o=opening;var (w,h)=(c.Inner.Width,c.Inner.Height);Set(c,t,lines,scene);
        if(o.Glass){v.Back=99;v.Air=0;}
        context.PSUnsetShaderResource(0);context.PSUnsetShaderResource(1);
        var main=c.Steps[0];Aim(main.To,w,h);Send();
        context.OMSetBlendState(null);context.IASetInputLayout(null);context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.VSSetShader(screen);context.PSSetShaderResource(2,logo);context.PSSetShaderResource(3,word);
        Cover(back);
        if(o.Glass){v.Back=o.Back;Send();}
        context.OMSetBlendState(add);
        if(thread!=null){
            context.IASetInputLayout(layout);context.IASetVertexBuffer(0,points!,16);context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            context.VSSetShader(thread);context.PSSetShader(light);context.Draw((uint)(2*Math.Clamp(lines,1,MostLines)),0);
            context.IASetInputLayout(null);context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);context.VSSetShader(screen);
        }
        if(t>o.Name)Cover(title);
        // The glow: seven smaller pictures, and back up again.
        context.OMSetBlendState(null);
        for(int i=1;i<8;i++){
            var to=c.Steps[i];context.PSUnsetShaderResource(0);Aim(to.To,to.W,to.H);
            v.PixelX=1f/to.W;v.PixelY=1f/to.H;v.First=i==1?1:0;Send();context.PSSetShaderResource(0,c.Steps[i-1].From);Cover(down);
        }
        context.OMSetBlendState(add);
        for(int i=7;i>1;i--){
            var to=c.Steps[i-1];context.PSUnsetShaderResource(0);Aim(to.To,to.W,to.H);
            v.PixelX=1f/to.W;v.PixelY=1f/to.H;v.FromX=1f/c.Steps[i].W;v.FromY=1f/c.Steps[i].H;Send();context.PSSetShaderResource(0,c.Steps[i].From);Cover(up);
        }
    }

    /// <summary>Draws a moment off the screen and waits for it. Also gives the pixels, when they are wanted.</summary>
    internal Bitmap? Still(Canvas c,float t,int lines,Scene scene,bool read,Frozen? frozen=null){
        uint w=(uint)c.Size.Width,h=(uint)c.Size.Height;
        using var texture=Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,w,h,1,1,BindFlags.RenderTarget));
        using var target=Device.CreateRenderTargetView(texture);
        Draw(c,t,lines,scene,target,frozen);
        uint sw=read?w:1,sh=read?h:1;
        using var copy=Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,sw,sh,1,1,BindFlags.None,ResourceUsage.Staging,CpuAccessFlags.Read));
        if(read)context.CopyResource(copy,texture);else context.CopySubresourceRegion(copy,0,0,0,0,texture,0,new Box(0,0,0,1,1,1));
        var map=context.Map(copy,0,MapMode.Read,Vortice.Direct3D11.MapFlags.None);
        try{
            if(!read)return null;
            var b=new Bitmap((int)w,(int)h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            var data=b.LockBits(new(Point.Empty,b.Size),System.Drawing.Imaging.ImageLockMode.WriteOnly,b.PixelFormat);var row=new byte[w*4];
            for(int y=0;y<h;y++){Marshal.Copy(map.DataPointer+(int)(y*map.RowPitch),row,0,row.Length);Marshal.Copy(row,0,data.Scan0+y*data.Stride,row.Length);}
            b.UnlockBits(data);return b;
        }finally{context.Unmap(copy,0);}
    }
    public void Dispose(){
        if(all.Count>1){context?.ClearState();context?.Flush();}
        while(all.TryPop(out var item))item.Dispose();
    }
}
