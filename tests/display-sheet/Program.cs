using DrewOrbit;
using System.Drawing;

int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new InvalidOperationException(name);
    Console.WriteLine("PASS "+name);passed++;
}
var landscape=DisplaySheet.Tile(new Rectangle(-1920,0,1920,1080),0,960,1440);
var portrait=DisplaySheet.Tile(new Rectangle(0,-1200,1200,1920),1,960,1440);
Check(landscape.Image==new Rectangle(0,450,960,540),"landscape is centered in its cell");
Check(portrait.Image==new Rectangle(990,0,900,1440),"portrait keeps aspect ratio and cell offset");
Check(landscape.ToDesktop(new Point(0,450),out var first) && first==new Point(-1919,1),"image pixel center maps to negative desktop origin");
Check(portrait.ToDesktop(new Point(1440,720),out var center) && center==new Point(600,-240),"stacked display maps to physical desktop coordinates");
Check(!landscape.ToDesktop(new Point(480,200),out _) && !portrait.ToDesktop(new Point(980,720),out _),"letterbox and cell gutters are not desktop pixels");
Check(portrait.ToImage(new Point(600,-240),out var image) && image==new Point(1440,720),"desktop point projects into the correct image cell");
Check(!portrait.ToImage(new Point(-1,-240),out _),"points on another display are rejected");
var native=DisplaySheet.Tile(new Rectangle(0,0,1920,1080),0,1920,1080);
Check(native.ToDesktop(new Point(1919,1079),out var edge) && edge==new Point(1919,1079),"native-size edge mapping is exact");
Check(DisplaySheet.Fit(Size.Empty,960,1440).IsEmpty,"invalid dimensions do not create a tile");
Console.WriteLine($"Display sheet checks: {passed} passed.");
