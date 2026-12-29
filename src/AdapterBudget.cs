using System;
using Vortice.DXGI;

namespace DrewOrbit;

// A DXGI budget belongs to this process. It is a conservative scheduling
// hint, never a guarantee of what the separate server can allocate.
internal static class AdapterBudget
{
    internal static int? HeadroomMiB(string adapter)
    {
        if(string.IsNullOrWhiteSpace(adapter))return null;
        try{
            using var factory=DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            int? measured=null;
            for(uint index=0;factory.EnumAdapters1(index,out var current).Success;index++){
                using(current){
                    if(!string.Equals(current.Description1.Description.Trim(),adapter.Trim(),StringComparison.OrdinalIgnoreCase))continue;
                    if(measured.HasValue)return null; // duplicate names cannot establish device identity
                    using var info=current.QueryInterface<IDXGIAdapter3>();
                    var memory=info.QueryVideoMemoryInfo(0,MemorySegmentGroup.Local);
                    if(memory.Budget==0)return null;
                    measured=memory.CurrentUsage>=memory.Budget?0:checked((int)((memory.Budget-memory.CurrentUsage)>>20));
                }
            }
            return measured;
        }catch(Exception e) when(e is not OutOfMemoryException){return null;}
    }

    // Unknown capacity must not select unconditional GPU offload. Preserve the
    // smaller-model reserve and include every pinned model and projector byte.
    internal static bool NeedsFit(long pinnedBytes,int? reported,int? budget)
    {
        int? free=Limit(reported,budget);
        if(free is not >3072 || pinnedBytes<=0)return true;
        return pinnedBytes>((long)(free.Value-3072)<<20);
    }

    internal static int? Limit(int? reported,int? budget)=>
        reported is int a && budget is int b?Math.Min(a,b):reported??budget;
}
