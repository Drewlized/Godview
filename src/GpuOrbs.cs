using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Mathematics;

namespace DrewOrbit;

// Draws the orbs in Orbs.hlsl. Everything is made on first use, so nobody pays for an
// orb they don't have.
sealed partial class Gpu{
    const string Orbs="Orbs.hlsl";
    // Points: a vertex program, corners of one piece, how many pieces, and strip or separate triangles.
    readonly record struct Layer(string Vertex,uint Corners,uint Pieces,bool Strip);
    readonly record struct Recipe(string Pixel,Layer[] Light);
    // Star cloud with tables instead of sums: 1 for five of its seven noises, 2 for all. Only tests/orb-load turns it on, to compare the two.
    internal static int StarTable;
    static Recipe Of(int design)=>design switch{
        OrbLooks.Eye=>new("eyeOrb",[]),
        OrbLooks.StarCloud=>new(StarTable==2?"starCloudTables":StarTable==1?"starCloudLight":"starCloudOrb",[]),
        OrbLooks.Storm=>new("stormOrb",[]),
        OrbLooks.Swarm=>new("grain",[new("swarm",6,15000,false)]),
        OrbLooks.Jellyfish=>new("thread",[new("jellyBell",6,96*30,false),new("jellyArms",112,45,true),new("jellyThreads",130,40,true),new("jellyHeart",194,4,true)]),
        _=>throw new ArgumentOutOfRangeException(nameof(design))
    };
    static readonly ConcurrentDictionary<int,Task> reading=new();
    // Reads the programs of one orb beside the window thread. False until they are there, and then done runs.
    // A program that can't be read counts as ready. Drawing then reports the reason. The older twelve share theirs.
    internal static bool Ready(int design,Action done){
        if(!OrbLooks.Own(design))design=0;
        bool mine=false;
        var task=reading.GetOrAdd(design,d=>{mine=true;return new Task(()=>Read(d));});
        if(mine && !task.IsCompleted)try{task.Start();}catch(InvalidOperationException){}
        if(task.IsCompleted)return true;
        task.ContinueWith(_=>done(),TaskContinuationOptions.ExecuteSynchronously);
        return false;
    }
    // Settings shows every orb. Its programs are read one after another while the panel opens.
    static int early;
    internal static void ReadAll(){
        if(System.Threading.Interlocked.Exchange(ref early,1)!=0)return;
        Task.Run(async()=>{
            foreach(var look in OrbLooks.All){
                var read=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                if(!Ready(look.Design,()=>read.TrySetResult()))await read.Task;
            }
        });
    }
    static void Read(int design){
        try{
            if(!OrbLooks.Own(design)){
                Shader("strandMiddles","cs_5_0");Shader("strands","vs_5_0");Shader("shine","ps_5_0");
                Shader("plane","vs_5_0");Shader("composite","ps_5_0");return;
            }
            var recipe=Of(design);
            Shader("plane","vs_5_0",Orbs);Shader(recipe.Pixel,"ps_5_0",Orbs);
            foreach(var layer in recipe.Light)Shader(layer.Vertex,"vs_5_0",Orbs);
            if(design==OrbLooks.Swarm)Shader("swarmGrains","cs_5_0",Orbs);
            if(recipe.Light.Length>0)Shader("glow","ps_5_0",Orbs);
        }catch(Exception e){System.Diagnostics.Trace.WriteLine("Orb program unavailable: "+e.GetType().Name);}
    }
    ID3D11VertexShader Corner(string name)=>card.Corner(name,Orbs);
    ID3D11PixelShader Color(string name)=>card.Color(name,Orbs);
    void DrawOwn(int design,float t){
        var recipe=Of(design);string last=recipe.Pixel;
        if(StarTable>0 && design==OrbLooks.StarCloud)ctx.PSSetShaderResource(2,card.Stars(t));
        NeedLight(recipe.Light.Length>0);
        if(recipe.Light.Length>0){
            last="glow";
            ctx.OMSetRenderTargets(sceneTarget!,null);ctx.OMSetBlendState(card.Plain);
            ctx.ClearRenderTargetView(sceneTarget!,new Color4(0,0,0,0));
            ctx.RSSetViewport(0,0,w*ss,h*ss);
            ctx.PSSetShader(Color(recipe.Pixel));
            if(design==OrbLooks.Swarm)Prepare("swarmGrains",Orbs,15000,24,250,1);
            foreach(var layer in recipe.Light){
                ctx.IASetPrimitiveTopology(layer.Strip?PrimitiveTopology.TriangleStrip:PrimitiveTopology.TriangleList);
                ctx.VSSetShader(Corner(layer.Vertex));ctx.DrawInstanced(layer.Corners,layer.Pieces,0,0);
            }
        }
        ctx.OMSetRenderTargets(outputTarget,null);ctx.OMSetBlendState(null);
        if(recipe.Light.Length>0){ctx.GenerateMips(light!);ctx.PSSetShaderResource(0,light!);}
        ctx.RSSetViewport(0,0,w,h);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.VSSetShader(Corner("plane"));ctx.PSSetShader(Color(last));ctx.Draw(3,0);
        ctx.PSSetShaderResource(0,null!);
    }
}
