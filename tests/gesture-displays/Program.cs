using DrewOrbit;
using System.Drawing;

int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new InvalidOperationException(name);
    Console.WriteLine("PASS "+name);passed++;
}
var main=new GestureDisplay("DISPLAY1",new Rectangle(0,0,1920,1080),true);
var left=new GestureDisplay("DISPLAY2",new Rectangle(-1080,0,1080,1920),false);
var above=new GestureDisplay("DISPLAY3",new Rectangle(0,-1200,1920,1200),false);
var layout=GestureDisplayLayout.Order([main,left,above]);
Check(layout.SequenceEqual([left,above,main]),"negative origins and vertical stacks have deterministic order");
Check(GestureDisplayLayout.Find(layout,"display1")==2,"selection uses the device identity");
Check(GestureDisplayLayout.Same(layout,GestureDisplayLayout.Order([above,main,left])),"enumeration order does not change the layout");
var removed=GestureDisplayLayout.Order([main,above]);
Check(!GestureDisplayLayout.Same(layout,removed) && GestureDisplayLayout.Find(removed,"DISPLAY2")==-1,"removed display is not replaced by another index");
var resized=GestureDisplayLayout.Order([main,left with{Bounds=new Rectangle(-1080,0,1080,1600)},above]);
Check(!GestureDisplayLayout.Same(layout,resized),"geometry changes invalidate active mapping");
var replaced=GestureDisplayLayout.Order([main,left with{Device="DISPLAY4"},above]);
Check(!GestureDisplayLayout.Same(layout,replaced) && GestureDisplayLayout.Find(replaced,"DISPLAY2")==-1,"replacement at identical bounds invalidates the selection");
Check(!GestureDisplayLayout.Same([],[]),"an empty layout cannot be used for control");
Console.WriteLine($"Gesture display checks: {passed} passed.");
