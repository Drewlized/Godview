using DrewOrbit;
// Lines of "what was said <tab> the English it has to become", or "=" when it has to stay as it is.
int bad=0,n=0;
foreach(string file in new[]{"cases.txt","second.txt","third.txt","fourth.txt"}){
    int here=0,wrong=0;
    foreach(string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"../../..",file)).Where(l=>l!="" && l[0]!='#')){
        var p=line.Split('\t');string got=SpokenSpanish.Read(p[0]),want=p[1]=="="?p[0]:p[1];here++;
        if(!want.Split(" / ").Contains(got)){wrong++;Console.WriteLine($"WRONG {p[0]} -> {got}   (wanted {want})");}
    }
    Console.WriteLine($"{file}: {here-wrong} of {here}");bad+=wrong;n+=here;
}
// Every way to stop has to be a stop at once, and nothing else may be one.
foreach(string stop in new[]{"para","Para.","¡Para!","para ya","páralo","alto","¡Alto ahí!","detente","detén eso","basta","ya basta","cancela","cancélalo","no, para","no sigas","espera, para","stop","stop, por favor"}){n++;if(!StopRequest.Is(stop)){bad++;Console.WriteLine("NO STOP "+stop);}}
foreach(string not in new[]{"para mañana","para Ana","¿para?","para la música","alto volumen","cancela el temporizador","no","parada de autobús","es para ti","basta con un clic"}){n++;if(StopRequest.Is(not)){bad++;Console.WriteLine("A STOP? "+not);}}
Console.WriteLine($"{(bad==0?"PASS":"FAILED")} {n-bad} of {n}");return bad==0?0:1;
