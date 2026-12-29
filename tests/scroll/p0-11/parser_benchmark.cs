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
    ("«scroll right»",null,true)
};
int reproduced=0;
foreach(var c in cases){
    string? old=DesktopReference.ScrollRequest(c.Phrase),next=DesktopCandidate.ScrollRequest(c.Phrase);
    if(next!=c.Expected)throw new Exception($"Unexpected candidate parse: {c.Phrase} → {next}");
    if(c.QuoteDefect){
        if(old is not ("scroll right" or "scroll left"))throw new Exception("Reference quotation defect not reproduced: "+c.Phrase);
        reproduced++;
    }else if(old!=next)throw new Exception("Grammar regression: "+c.Phrase);
}
Console.WriteLine($"PARSER_REGRESSION cases={cases.Length} quoted_reference_defects={reproduced}");
Func<string,string?> reference=DesktopReference.ScrollRequest,candidate=DesktopCandidate.ScrollRequest;
int Measure(Func<string,string?> parse,int rounds){
    int checksum=0;
    for(int i=0;i<rounds;i++)foreach(var c in cases)checksum+=parse(c.Phrase)?.Length??0;
    return checksum;
}
Measure(reference,100);Measure(candidate,100);
const int repeats=6,rounds=250;
for(int i=0;i<repeats;i++){
    foreach(var (name,parse) in i%2==0?new[]{("reference",reference),("candidate",candidate)}:new[]{("candidate",candidate),("reference",reference)}){
        long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
        int checksum=Measure(parse,rounds);
        double elapsed=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        Console.WriteLine($"PARSER_BENCH replicate={i} variant={name} n={rounds*cases.Length} ms={elapsed:F3} allocated_bytes={allocated} bytes_per_parse={(double)allocated/(rounds*cases.Length):F2} checksum={checksum}");
    }
}
Console.WriteLine("PASS parser reference comparison; no native input executed.");
