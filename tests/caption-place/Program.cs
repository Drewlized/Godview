using System;
using DrewOrbit;

int bad=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)bad++;}
string[] two=["A","B"];
var p=new CaptionPlace();
Check(p.Choose("B","A",two,false,3)=="B","a new caption opens on the display being worked on");
Check(p.Choose("A","A",two,true,3)=="B","it stays there while the same reply is showing");
Check(p.Choose("A","A",two,true,1)=="A","the next kind of caption moves to the new display");
Check(p.Choose("B","A",two,false,1)=="B","a caption that had gone opens on the current display");
Check(p.Choose("B","A",["A"],true,1)=="A","an unplugged display falls back to the main one");
Check(p.Choose(null,"A",two,false,1)=="A","no window means the main display");
Console.WriteLine(bad==0?"All caption place checks passed.":bad+" failed.");
return bad==0?0:1;
