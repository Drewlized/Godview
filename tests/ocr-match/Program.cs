using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using DrewOrbit;
using Windows.Media.Ocr;

// Runs the real DetailReader matching code against a scripted OCR engine.
// StandIn.cs replaces GDI+ and Windows OCR, so no screen is captured and no
// recognition quality is measured. Runs on any operating system.
int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
var size=new Size(1920,1080);
RectangleF At(float cx,float cy,float w,float h)=>new(cx-w/2,cy-h/2,w,h);
// Box sizes from the two-scale deskew case in tests/live-capture.
IEnumerable<(string,RectangleF)> Seen(int scale,Rectangle tile,bool taller,params PointF[] at)=>
    at.Select(p=>scale==2 && taller?At(p.X,p.Y,66,46):At(p.X,p.Y,59,26))
      .Where(b=>RectangleF.Intersect(b,tile)==b).Select(b=>("pluto",b));
async Task<int> Find(bool display,bool taller,params PointF[] at){
    OcrEngine.Scene=(s,t)=>Seen(s,t,taller,at);
    return display?(await DetailReader.ReadDisplay(size,_=>{},"pluto",default)).X
        :(await DetailReader.Read(new Bitmap(size.Width,size.Height),"pluto",default)).X;
}
foreach(bool display in new[]{true,false}){
    string route=display?"display search":"window text click";
    foreach(bool taller in new[]{false,true})foreach(int x in new[]{400,960,1500})
        Check(await Find(display,taller,new PointF(x,500))==x,$"{route}, one label at {x}, taller second reading {taller}");
    foreach(bool taller in new[]{false,true}){
        Check(await Find(display,taller,new PointF(960,500),new PointF(960,560))==-2,$"{route}, two rows stay ambiguous, taller {taller}");
        Check(await Find(display,taller,new PointF(400,500),new PointF(1500,500))==-2,$"{route}, two tiles stay ambiguous, taller {taller}");
    }
    Check(await Find(display,false)==-1,route+", absent label");
}
// The left tile ends inside "drawing", three pixels after the letter w.
OcrEngine.Scene=(s,t)=>{
    var whole=new RectangleF(1040,500,140,30);
    return RectangleF.Intersect(whole,t)==whole?[("drawing",whole)]:
        t.Right==1120?[("draw",new RectangleF(1040,500,77,30))]:[];
};
Check((await DetailReader.ReadDisplay(size,_=>{},"draw",default)).X==-1,"part of a longer word cut by a tile edge is not a match");
Console.WriteLine(failed==0?"All passed":failed+" failed");
return failed==0?0:1;
