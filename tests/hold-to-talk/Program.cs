using DrewOrbit;

int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    passed++;
}
var hold=new HoldToTalk();
Check(hold.Poll(0,false,true)==HoldAction.None,"nothing happens before a press");
Check(hold.Press(1000) && !hold.Press(1010),"a repeated key press is ignored");
Check(hold.Poll(5000,true,true)==HoldAction.None && hold.Active,"a long pause does not end the hold");
Check(hold.Poll(5025,false,true)==HoldAction.Send && !hold.Active,"release sends");
Check(hold.Poll(5050,false,true)==HoldAction.None,"release sends only once");
Check(hold.Press(6000) && hold.Poll(6000+HoldToTalk.ShortestMs-1,false,true)==HoldAction.Discard,"a slip is discarded");
Check(hold.Press(7000) && hold.Poll(7000+HoldToTalk.ShortestMs,false,true)==HoldAction.Send,"the shortest hold is sent");
Check(hold.Press(8000) && hold.Poll(39000,true,false)==HoldAction.None && !hold.Active,"capture that ended by itself is not ended twice");
Check(hold.Press(40000),"the key works again afterwards");
Console.WriteLine($"PASS {passed} hold to talk checks");
