using System;
namespace DrewOrbit;
internal static class TypedAdapterSmoke
{
    static void Main()
    {
        var owner = new ConversationOrchestrator("isolated refusal control");
        var adapter = new P010TypedAdapter(owner);
        if (adapter.Publish("missing", null!, 1) != null ||
            adapter.Record(null!) != null || adapter.Consume(null!, 1) ||
            adapter.Invalidate())
            throw new Exception("Unconfigured authority must refuse");
        Console.WriteLine("PASS genuine W03 adapter refusal smoke");
    }
}
