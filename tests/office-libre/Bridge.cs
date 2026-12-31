using System.Diagnostics;
using System.Dynamic;
using System.Runtime.InteropServices;
using System.Text.Json;

/// <summary>One object inside the real LibreOffice. It answers like the Automation bridge on Windows: late, and by name.</summary>
sealed class Far(Wire wire,int id):DynamicObject
{
    internal int Id=>id;
    public override bool TryInvokeMember(InvokeMemberBinder b,object?[]? args,out object? result){result=wire.Ask("call",id,b.Name,args??[]);return true;}
    public override bool TryGetMember(GetMemberBinder b,out object? result){result=wire.Ask("get",id,b.Name);return true;}
    public override bool TrySetMember(SetMemberBinder b,object? value){wire.Ask("set",id,b.Name,value);return true;}
}
sealed class Wire
{
    readonly Process python;internal int Calls;
    internal Wire(string script,int port)
    {
        python=Process.Start(new ProcessStartInfo("python3"){ArgumentList={script,port.ToString()},RedirectStandardInput=true,RedirectStandardOutput=true})!;
    }
    static object? Into(object? v)=>v switch{
        null or bool or string=>v,Far f=>new{@object=f.Id},Array a=>new{list=a.Cast<object?>().Select(Into).ToArray()},
        short s=>new{kind="short",value=(object)s},int i=>new{kind="long",value=(object)i},float f=>new{kind="float",value=(object)f},double d=>new{kind="double",value=(object)d},_=>throw new NotSupportedException(v.GetType().Name)};
    object? Out(JsonElement e)=>e.ValueKind switch{
        JsonValueKind.Null=>null,JsonValueKind.True=>true,JsonValueKind.False=>false,JsonValueKind.String=>e.GetString(),
        JsonValueKind.Number=>e.TryGetInt32(out int i) && !e.GetRawText().Contains('.')?i:(object)e.GetDouble(),
        _=>e.TryGetProperty("object",out var o)?new Far(this,o.GetInt32()):e.GetProperty("list").EnumerateArray().Select(Out).ToArray()};
    internal object? Ask(string what,int of,string name,params object?[] args)
    {
        Calls++;
        python.StandardInput.WriteLine(JsonSerializer.Serialize(new{@do=what,of,name,args=args.Select(Into).ToArray()}));
        string line=python.StandardOutput.ReadLine()??throw new InvalidOperationException("The bridge ended.");
        var answer=JsonDocument.Parse(line).RootElement;
        // The bridge on Windows gives every failure inside LibreOffice as "exception occurred".
        if(answer.TryGetProperty("error",out var error)){Last=error.GetString()!;throw new COMException(error.GetString(),unchecked((int)0x80020009));}
        return Out(answer.GetProperty("ok"));
    }
    internal string Last="";
    internal void End(){python.StandardInput.Close();python.WaitForExit(5000);}
}
