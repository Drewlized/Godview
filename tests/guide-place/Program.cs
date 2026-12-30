using System;
using System.Drawing;
using DrewOrbit;

int bad=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)bad++;}
var window=new Rectangle(100,100,800,600);var button=new Rectangle(300,300,90,30);
var start=new GuidePlace(5,77,window,button);
Rectangle By(Rectangle r,int x,int y){r.Offset(x,y);return r;}

Check(!start.Moved(start),"nothing changed");
Check(!start.Moved(start with{Item=Rectangle.Inflate(button,8,8)}),"a hover effect that grows the button keeps the arrow");
Check(!start.Moved(start with{Item=By(button,3,-3)}),"a few pixels keep it");
Check(start.Moved(start with{Item=By(button,0,-40)}),"scrolling the item closes it");
Check(start.Moved(start with{Item=Rectangle.Empty}),"an item that left the screen closes it");
Check(start.Moved(start with{Bounds=By(window,20,0),Item=By(button,20,0)}),"moving the window closes it");
Check(start.Moved(start with{Bounds=new(100,100,900,600)}),"resizing the window closes it");
Check(start.Moved(new GuidePlace(9,88,window,button)),"another app over the tip closes it");
Check(!start.Moved(new GuidePlace(9,77,new(350,310,60,20),Rectangle.Empty)),"the app's own tooltip or menu keeps it");
Check(start.Moved(null),"a closed or minimized window closes it");
var text=start with{Item=Rectangle.Empty};
Check(!text.Moved(text) && text.Moved(text with{Bounds=By(window,0,9)}),"without an item it follows the window only");
Console.WriteLine(bad==0?"All guide place checks passed.":bad+" failed.");
return bad==0?0:1;
