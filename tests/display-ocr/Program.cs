using System.Diagnostics;
using System.Reflection;
using DrewOrbit;
using Windows.Media.Ocr;

// Run the built application's actual display search with synthetic monitors.
// Always supply the drawing callback. Never capture the user's desktop.
var monitor=typeof(Desktop).GetNestedType("Monitor",BindingFlags.NonPublic)!;
var locate=typeof(Desktop).GetMethod("LocateScreen",BindingFlags.Static|BindingFlags.NonPublic)!;
var monitors=Array.CreateInstance(monitor,1);
var panel=new Rectangle(-640,0,640,300);
monitors.SetValue(Activator.CreateInstance(monitor,1,"LEFT",panel,true),0);
async Task<(Rectangle area,string text)> Find(string query,Action<Graphics,Rectangle> paint){
    return await (Task<(Rectangle,string)>)locate.Invoke(null,[query,CancellationToken.None,monitors,paint,null,null])!;
}

Console.WriteLine("OCR "+OcrEngine.TryCreateFromUserProfileLanguages()?.RecognizerLanguage.LanguageTag);
int hit=0,wrong=0,miss=0,reject=0;
var times=new List<double>();
foreach(string family in new[]{"Arial","Segoe UI","Consolas"})
foreach(int size in new[]{16,24,36,48}){
    using var font=new Font(family,size,GraphicsUnit.Pixel);
    foreach(var (query,shown,expected) in new[]{
        ("425","425",true),("425","-425",false),("-425","-425",true),("-425","425",false),
        ("425","+425",false),("425","425%",false),("425","4.25",false),("4.25","4.25",true),
        ("425","$425",false),("425","4250",false),("425%","425%",true),("PLUTO","PLUTO",true)
    }){
        var clock=Stopwatch.StartNew();
        var (area,message)=await Find(query,(g,r)=>{
            g.Clear(Color.White);
            g.DrawString(shown,font,Brushes.Black,100,100);
        });
        times.Add(clock.Elapsed.TotalMilliseconds);
        bool good=expected && !area.IsEmpty && new Rectangle(panel.Left+100,100,160,80).Contains(area.X+4,area.Y+4);
        string decision;
        if(good){hit++;decision="hit";}
        else if(!area.IsEmpty){wrong++;decision="WRONG";}
        else if(expected){miss++;decision="miss";}
        else{reject++;decision="reject";}
        Console.WriteLine($"{family} {size} {query} {shown} {decision} {times[^1]:F2} {message}");
    }
}
times.Sort();
Console.WriteLine($"hits={hit} wrong={wrong} misses={miss} rejected={reject} p50={times[(times.Count-1)/2]:F2} p95={times[(int)Math.Ceiling(.95*times.Count)-1]:F2} ms");
int stale=0;
foreach(string change in new[]{"stable","prefix","suffix","far","move","duplicate"}){
    int draws=0;
    using var font=new Font("Arial",36,GraphicsUnit.Pixel);
    var (area,message)=await Find("425",(g,r)=>{
        g.Clear(Color.White);
        bool changed=++draws>1;
        g.DrawString("425",font,Brushes.Black,changed && change=="move"?300:100,100);
        if(!changed)return;
        switch(change){
            case "prefix":g.DrawString("-",font,Brushes.Black,86,100);break;
            case "suffix":g.DrawString("%",font,Brushes.Black,164,100);break;
            case "far":g.FillRectangle(Brushes.Gray,470,30,15,15);break;
            case "duplicate":g.DrawString("425",font,Brushes.Black,380,150);break;
        }
    });
    bool ok=draws>=2 && area.IsEmpty==(change is not ("stable" or "far"));
    Console.WriteLine($"{change} {(ok?"PASS":"FAIL")} {message}");
    if(!ok)stale++;
}
monitors=Array.CreateInstance(monitor,2);
monitors.SetValue(Activator.CreateInstance(monitor,1,"LEFT",panel,true),0);
monitors.SetValue(Activator.CreateInstance(monitor,2,"RIGHT",new Rectangle(0,0,640,300),false),1);
foreach(string change in new[]{"stable","duplicate","unrelated","late removal"}){
    int left=0,right=0;
    var (area,message)=await Find("PLUTO",(g,r)=>{
        using var font=new Font("Arial",36,GraphicsUnit.Pixel);
        g.Clear(Color.White);
        if(r.Left<0){
            if(Interlocked.Increment(ref left)<3 || change!="late removal")
                g.DrawString("PLUTO",font,Brushes.Black,100,100);
        }else if(Interlocked.Increment(ref right)>1 && change!="stable")
            g.DrawString(change=="duplicate"?"PLUTO":"VENUS",font,Brushes.Black,180,120);
    });
    bool ok=right==2 && left>=2 && (change is "duplicate" or "late removal"?area.IsEmpty:panel.Contains(area));
    Console.WriteLine($"Two displays {change} {(ok?"PASS":"FAIL")} {message}");
    if(!ok)stale++;
}
return wrong>0 || stale>0 || hit==0?1:0;
