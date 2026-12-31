using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// llama-server drops its model after three idle minutes and loads it again for
// the next request. Waking it when the microphone starts moves that wait to the
// time that the person is still speaking.
internal static class EngineRest{
    [StructLayout(LayoutKind.Sequential)] struct Memory{public uint Length,Load;public ulong Total,Free,PageTotal,PageFree,VirtualTotal,VirtualFree,Extended;}
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GlobalMemoryStatusEx(ref Memory memory);
    [DllImport("kernel32.dll")] static extern bool QueryUnbiasedInterruptTime(out ulong time);
    // How long this PC has slept since Windows started. Only the difference between two readings means something.
    internal static Func<long> AsleepMs=()=>QueryUnbiasedInterruptTime(out ulong awake)?Environment.TickCount64-(long)(awake/10_000):0;
    internal const long Slept=2000; // The two clocks don't tick at the same moment.
    const int SpareMiB=2048;

    // Unknown free memory means no. The first request then loads the model as before.
    internal static bool Room(long bytes,bool card,Func<int?> cardFree,Func<int?> memoryFree)=>
        bytes>0 && (card ? !AdapterBudget.NeedsFit(bytes,null,cardFree())
            : memoryFree() is int free && free>=(bytes>>20)+SpareMiB);
    internal static int? FreeMemoryMiB(){
        var memory=new Memory{Length=(uint)Marshal.SizeOf<Memory>()};
        return GlobalMemoryStatusEx(ref memory)?(int)Math.Min(int.MaxValue,memory.Free>>20):null;
    }

    /// <summary>The same request, with the training on (1) or off (0). The engine leaves it on wherever nothing is said, so every request says it.</summary>
    internal static byte[] WithLesson(byte[] payload,bool on){
        ReadOnlySpan<byte> head=on?"{\"lora\":[{\"id\":0,\"scale\":1}],"u8:"{\"lora\":[{\"id\":0,\"scale\":0}],"u8;
        var all=new byte[head.Length+payload.Length-1];
        head.CopyTo(all);payload.AsSpan(1).CopyTo(all.AsSpan(head.Length));
        return all;
    }

    // Reads the fixed rules of the next requests into the engine, piece by piece. A request that comes in between waits
    // for one small piece at most, and what is already read stays read.
    internal static async Task<bool> Read(HttpClient http,string rules,int slot,int piece,CancellationToken token,bool? learned=null){
        for(int end=Math.Min(piece,rules.Length);;end=Math.Min(end+piece,rules.Length)){
            var ask=JsonSerializer.SerializeToUtf8Bytes(new {model="local",messages=new object[]{new{role="system",content=rules[..end]},new{role="user",content=""}},id_slot=slot,temperature=0.0,max_tokens=1,stream=false});
            if(learned is {} on)ask=WithLesson(ask,on);
            using var body=new ByteArrayContent(ask);body.Headers.ContentType=new("application/json");
            using var reply=await http.PostAsync("v1/chat/completions",body,token).ConfigureAwait(false);
            if(!reply.IsSuccessStatusCode)return false;
            if(end==rules.Length)return true;
        }
    }

    // Reading /props neither wakes the model nor keeps it awake.
    internal static async Task<bool> Resting(HttpClient http,CancellationToken token){
        try{
            using var quick=CancellationTokenSource.CreateLinkedTokenSource(token);
            quick.CancelAfter(TimeSpan.FromSeconds(2));
            using var reply=await http.GetAsync("props",quick.Token).ConfigureAwait(false);
            if(!reply.IsSuccessStatusCode)return false;
            using var props=JsonDocument.Parse(await reply.Content.ReadAsStringAsync(quick.Token).ConfigureAwait(false));
            return props.RootElement.TryGetProperty("is_sleeping",out var resting) && resting.ValueKind==JsonValueKind.True;
        }catch(Exception e)when(Expected(e)){return false;}
    }
    static bool Expected(Exception e)=>e is HttpRequestException or IOException or OperationCanceledException or JsonException or ObjectDisposedException or InvalidOperationException;

    // True when a resting model was asked to wake and answered. An active one is left alone.
    internal static async Task<bool> Wake(HttpClient http,Func<bool> room,CancellationToken token){
        if(!await Resting(http,token).ConfigureAwait(false))return false;
        try{
            if(!room())return false;
            // Splitting one word needs the model but runs nothing on it.
            using var word=new StringContent("{\"content\":\"hi\"}",Encoding.UTF8,"application/json");
            using var awake=await http.PostAsync("tokenize",word,token).ConfigureAwait(false);
            return awake.IsSuccessStatusCode;
        }catch(Exception e)when(Expected(e)){
            return false; // The next request reports a real problem.
        }
    }
}
