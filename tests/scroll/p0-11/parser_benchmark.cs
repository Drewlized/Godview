using System.Diagnostics;
using DrewOrbit;

// Actual extracted production parsers and shared helper methods; no desktop.
var cases=new (string Phrase,string? Expected,bool QuoteDefect)[]{
    ("scroll right","scroll right",false),
    ("scroll to the left","scroll left",false),
    ("scroll left um left","scroll left",false),
    ("scroll right right","scroll right",false),
    ("scroll a bit to the right","scroll right small",false),
    ("scroll the spreadsheet slightly right","scroll right small",false),
    ("gently scroll the panel to the left","scroll left small smooth",false),
    ("let's scroll right","scroll right",false),
    ("let’s scroll right","scroll right",false),
    ("scroll down a little","scroll down small",false),
    ("scroll up","scroll up",false),
    ("go down","scroll down",false),
    ("keep scrolling","scroll repeat",false),
    ("scroll a little more","scroll repeat small",false),
    ("please scroll right, please","scroll right",false),
    ("move right",null,false),
    ("switch to the left tab",null,false),
    ("scroll to the right tab",null,false),
    ("don't scroll right",null,false),
    ("no scroll right",null,false),
    ("scroll left and right",null,false),
    ("scroll right then click",null,false),
    ("scroll right no left",null,false),
    ("scroll right, actually scroll left",null,false),
    ("scroll left instead of right",null,false),
    ("should I scroll right",null,false),
    ("I said scroll right",null,false),
    ("click the right button",null,false),
    ("scroll inside the left panel",null,false),
    ("desplázate a la derecha",null,false),
    ("no desplaces a la derecha",null,false),
    ("scroll a la derecha",null,false),
    ("\"scroll right\"",null,false),
    ("'scroll right'",null,true),
    ("‘scroll left’",null,true),
    ("\u0060scroll right\u0060",null,true),
    ("> scroll right",null,true),
    ("«scroll right»",null,true),
    ("can you scroll right","scroll right",false),
    ("scroll down down down","scroll down",false),
    ("scroll left, um, left","scroll left",false),
    ("please do not scroll down",null,false),
    ("scroll right, no, scroll left",null,false),
    ("no, scroll right",null,false),
    ("dictate scroll right",null,false),
    ("type scroll down",null,false),
    ("copy scroll right",null,false),
    ("search for scroll left",null,false),
    ("I heard scroll right",null,false),
    ("what happens if I scroll down",null,false),
    ("please explain scroll right",null,false),
    ("click here then scroll left",null,false),
    ("scroll until settings",null,false),
    ("show me the left panel",null,false),
    ("por favor desplázate a la izquierda",null,false),
    ("no hagas scroll a la derecha",null,false),
    ("cómo puedo desplazarme a la derecha",null,false),
    ("desplaza la hoja hacia abajo",null,false)
};
int reproduced=0;
foreach(var c in cases){
    string? old=DesktopReference.ScrollRequest(c.Phrase),next=DesktopCandidate.ScrollRequest(c.Phrase);
    if(next!=c.Expected)throw new Exception($"Unexpected candidate parse: {c.Phrase} → {next}");
    if(DesktopGenerated.ScrollRequest(c.Phrase)!=next)throw new Exception("Generated grammar differs: "+c.Phrase);
    if(c.QuoteDefect){
        if(old is not ("scroll right" or "scroll left"))throw new Exception("Reference quotation defect not reproduced: "+c.Phrase);
        reproduced++;
    }else if(old!=next)throw new Exception("Grammar regression: "+c.Phrase);
}
Console.WriteLine($"PARSER_REGRESSION cases={cases.Length} quoted_reference_defects={reproduced}");
Func<string,string?> reference=DesktopReference.ScrollRequest,candidate=DesktopCandidate.ScrollRequest,generated=DesktopGenerated.ScrollRequest;
// Compare equal-output workloads separately; don't credit quote rejection
// to regex construction alone. All three use the exact shared helpers.
var equivalent=cases.Where(c=>!c.QuoteDefect).ToArray();
int Measure(Func<string,string?> parse,int rounds,(string Phrase,string? Expected,bool QuoteDefect)[] workload){
    int checksum=0;
    for(int i=0;i<rounds;i++)foreach(var c in workload)checksum+=parse(c.Phrase)?.Length??0;
    return checksum;
}
Measure(reference,100,equivalent);Measure(candidate,100,equivalent);Measure(generated,100,equivalent);
const int repeats=6,rounds=200;
var variants=new[]{("reference",reference),("candidate",candidate),("generated",generated)};
for(int i=0;i<repeats;i++){
    // All six permutations, deterministic counterbalance.
    int[][] orders={new[]{0,1,2},new[]{2,1,0},new[]{1,2,0},new[]{0,2,1},new[]{2,0,1},new[]{1,0,2}};
    int? expectedChecksum=null;
    foreach(int k in orders[i]){
        var (name,parse)=variants[k];
        long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
        int checksum=Measure(parse,rounds,equivalent);
        double elapsed=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        if(expectedChecksum.HasValue&&expectedChecksum.Value!=checksum)throw new Exception("Equivalent workload checksum differs");
        expectedChecksum=checksum;
        Console.WriteLine($"PARSER_EQUIVALENT_BENCH replicate={i} variant={name} n={rounds*equivalent.Length} ms={elapsed:F3} allocated_bytes={allocated} bytes_per_parse={(double)allocated/(rounds*equivalent.Length):F2} checksum={checksum}");
    }
}
Console.WriteLine("PASS parser reference and source-generated comparison; no native input executed.");
