using System;
using System.Collections.Generic;
using DrewOrbit;

int bad=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)bad++;}
string Long(string s)=>s.PadRight(CaptionPacer.Long+20,'.');

var p=new CaptionPacer();
Check(p.Offer(Long("a"),2,5)==0,"the first line is drawn at once, even just after start");
Check(p.Offer(Long("b"),2,35)==50,"a long line inside the interval waits for the rest of it");
Check(p.Due(84)==null,"it is not due early");
Check(p.Due(85) is {} b && b==(Long("b"),2),"it is drawn when due, with the state it arrived in");
Check(p.Due(500)==null,"it is drawn once");

p=new();p.Offer(Long("a"),2,1000);
p.Offer(Long("b"),2,1010);p.Offer(Long("final answer"),3,1020);
Check(p.Due(1080) is {} last && last==(Long("final answer"),3),"the newest waiting line wins");

p=new();p.Offer(Long("a"),2,1000);p.Offer(Long("b"),2,1010);
Check(p.Offer("Stopped.",0,1020)==0,"a short line is drawn at once");
Check(p.Due(2000)==null,"an older waiting line cannot replace it");

p=new();p.Offer(Long("a"),2,1000);p.Offer(Long("b"),2,1010);
Check(p.Offer(Long("c"),2,1090)==0 && p.Due(2000)==null,"a line drawn after the interval also drops the older one");

p=new();p.Offer(Long("a"),2,1000);p.Offer(Long("b"),2,1010);p.Clear();
Check(p.Due(2000)==null,"clearing drops the waiting line");

// A reply streamed every 15 ms. Each redraw must be spaced, and the end must be shown.
p=new();var drawn=new List<(long At,string Text)>();long due=-1;string end="";
for(long t=1000;t<4000;t++){
    if(due>=0 && t>=due){due=-1;if(p.Due(t) is {} n)drawn.Add((t,n.Text));}
    if(t<3000 && t%15==0){
        end=Long("word "+t);int wait=p.Offer(end,3,t);
        if(wait==0)drawn.Add((t,end));else if(due<0)due=t+wait+10;
    }
}
bool spaced=true;
for(int i=1;i<drawn.Count;i++)spaced&=drawn[i].At-drawn[i-1].At>=CaptionPacer.Interval;
Check(spaced && drawn.Count>15,"streamed text keeps moving without redrawing too often");
Check(drawn[^1].Text==end,"the end of a streamed reply is always shown");
Console.WriteLine(bad==0?"All caption pace checks passed.":bad+" failed.");
return bad==0?0:1;
