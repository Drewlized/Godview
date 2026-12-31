using DrewOrbit;
// One list for every part of the program that has to know whether something is asked for.
// "talk" must never come out as an order. "ask" must never come out as told, as a question or as words for somebody.
// "know" must never come out as told or as words for somebody, or the question gets no answer.
// "beside" fits somebody in the room as well, "screen" only the computer.
// All are counted, because each side is easy to win alone. "~" in front marks a known miss: it is printed and doesn't fail.
// dotnet run -c Release [-- another-list.txt]
int talk=0,quiet=0,left=0,ask=0,clear=0,open=0,known=0,failed=0,know=0,answered=0,room=0,told=0;
string list=args.Length>0?args[0]:Path.Combine(AppContext.BaseDirectory,"cases.txt");
foreach(string line in File.ReadLines(list)){
    if(line.Length==0 || line[0]=='#')continue;
    bool miss=line[0]=='~';
    var parts=line.TrimStart('~').Split('\t',2);
    var kind=Asked.Of(parts[1]);
    bool good;
    if(parts[0]=="talk"){talk++;good=kind!=Asked.Kind.Order;if(kind==Asked.Kind.Open)left++;else if(good)quiet++;}
    else if(parts[0] is "beside" or "screen"){room++;good=Asked.Beside(parts[1])==(parts[0]=="beside");if(good)told++;}
    else if(parts[0]=="know"){know++;good=kind is not (Asked.Kind.Told or Asked.Kind.Passed);if(good)answered++;}
    else{ask++;good=kind is Asked.Kind.Order or Asked.Kind.Open;if(kind==Asked.Kind.Open)open++;else if(good)clear++;}
    if(good){if(miss)Console.WriteLine($"now right  {parts[0]}: {parts[1]}");continue;}
    if(miss)known++;else failed++;
    Console.WriteLine($"{(miss?"known":"FAILED")}  {parts[0]} came out as {kind}: {parts[1]}");
}
Console.WriteLine($"talk {talk}: {quiet} quiet, {left} left to the caller, {talk-quiet-left} taken for an order");
Console.WriteLine($"requests {ask}: {clear} clear, {open} left to the caller, {ask-clear-open} lost");
Console.WriteLine($"questions {know}: {answered} can be answered");
Console.WriteLine($"fits somebody in the room too, or not {room}: {told} right");
Console.WriteLine(failed==0?$"PASS, {known} known misses":$"{failed} failed");
return failed==0?0:1;
