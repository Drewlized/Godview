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
    const int SpareMiB=2048;

    // Unknown free memory means no. The first request then loads the model as before.
    internal static bool Room(long bytes,bool card,Func<int?> cardFree,Func<int?> memoryFree)=>
        bytes>0 && (card ? !AdapterBudget.NeedsFit(bytes,null,cardFree())
            : memoryFree() is int free && free>=(bytes>>20)+SpareMiB);
    internal static int? FreeMemoryMiB(){
        var memory=new Memory{Length=(uint)Marshal.SizeOf<Memory>()};
        return GlobalMemoryStatusEx(ref memory)?(int)Math.Min(int.MaxValue,memory.Free>>20):null;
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
