using DrewOrbit;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;

var passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);passed++;}
static HttpClient Client(Func<CancellationToken,Task<HttpResponseMessage>> make)=>new(new StubHandler(make)){BaseAddress=new Uri("http://127.0.0.1/")};
const string complete="data: {\"choices\":[{\"delta\":{\"content\":\"hello world.\"},\"finish_reason\":\"stop\"}]}\n";
Brain.CompletionTiming? result=null;
using(var client=Client(async token=>{await Task.Delay(40,token);return new(HttpStatusCode.OK){Content=new StringContent(complete,Encoding.UTF8,"text/event-stream")};})){
    string answer=await Brain.Complete(client,[],null,default,observe:timing=>result=timing);
    Check(answer=="hello world." && result is {Outcome:"complete",ContentChunks:1,OutputCharacters:12},"successful stream returns timing counters without response content in the sample");
    Check(result!.Value.TimeToFirstContentMs>=25 && result.Value.TotalMs>=result.Value.TimeToFirstContentMs && result.Value.StreamMs>=0,"delayed response separates first-content and total wall time");
}

var pendingContent="data: {\"choices\":[{\"delta\":{\"content\":\"partial\"}}]}\n";
using(var canceled=new CancellationTokenSource())
using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new WaitingStream(Encoding.UTF8.GetBytes(pendingContent)))}))){
    var work=Brain.Complete(client,[],null,canceled.Token,observe:timing=>result=timing);
    canceled.CancelAfter(80);
    bool threw=false;
    try{await work;}catch(OperationCanceledException){threw=true;}
    Check(threw && result is {Outcome:"canceled",ContentChunks:1,OutputCharacters:7},"cancellation during streaming is measured and remains an exception");
}

using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("data: {\"choices\":[{\"delta\":{\"content\":\"bad\"}}]}\n",Encoding.UTF8,"text/event-stream")}))){
    bool failed=false;
    try{await Brain.Complete(client,[],null,default,observe:timing=>result=timing);}catch(IOException){failed=true;}
    Check(failed && result is {Outcome:"failed",ContentChunks:1,OutputCharacters:3},"incomplete stream failure is recorded without weakening completion checks");
}

Console.WriteLine($"Verified {passed} Brain streaming timing checks.");

sealed class StubHandler(Func<CancellationToken,Task<HttpResponseMessage>> make):HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>make(token);
}

sealed class WaitingStream(byte[] prefix):Stream
{
    bool sent;
    public override bool CanRead=>true; public override bool CanSeek=>false; public override bool CanWrite=>false;
    public override long Length=>throw new NotSupportedException(); public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
    public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){
        if(!sent){sent=true;int count=Math.Min(buffer.Length,prefix.Length);prefix.AsMemory(0,count).CopyTo(buffer);return count;}
        await Task.Delay(Timeout.Infinite,token);return 0;
    }
    public override Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token)=>ReadAsync(buffer.AsMemory(offset,count),token).AsTask();
    public override void Flush()=>throw new NotSupportedException(); public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
    public override void SetLength(long value)=>throw new NotSupportedException(); public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
}
