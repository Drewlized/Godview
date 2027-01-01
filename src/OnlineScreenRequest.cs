using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Each invocation belongs to one final, user-initiated screen question.
// The capture is a one-use input. A failed send never triggers a retry.
internal static class OnlineScreenRequest{
    internal static async Task<string> Run(bool allowed,Func<Task<string?>> capture,
        Func<string,Task<string>> send,Func<string,Task<string>> local,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(!allowed)return await local("");
        string? image=await capture();
        token.ThrowIfCancellationRequested();
        if(string.IsNullOrEmpty(image))return await local("I can't share this page");
        return await send(image);
    }
}
