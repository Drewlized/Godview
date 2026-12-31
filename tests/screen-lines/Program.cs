using DrewOrbit;
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
// A busy display: the wanted line stands far below what fits.
string Fill(string mark,int n)=>string.Join('\n',Enumerable.Range(1,n).Select(i=>$"{mark} message {i} about the garden"));
string busy=Fill("Older",60)+"\nCPU\n82 °C\nFan 1400\n"+Fill("Newer",60);
foreach(var (q,want) in new[]{("What is the CPU temperature on display 2?","82 °C"),("how hot is my CPU","82 °C"),("what does the fan say","Fan 1400")}){
    var got=ScreenLines.For(q,busy,1200);
    Check(got.Contains(want),$"“{q}” keeps “{want}”");
    Check(got.Length<=1200,$"“{q}” fits");
}
var order=ScreenLines.For("what is the CPU at",busy,1200).Split('\n').ToList();
Check(order.IndexOf("CPU")+1==order.IndexOf("82 °C"),"a label stays right above its value");
Check(order.IndexOf("Older message 1 about the garden")<order.IndexOf("CPU"),"the order of the screen stays");
Check(ScreenLines.For("What is the CPU at?","CPU\n82 °C",1200)=="CPU\n82 °C","short text stays whole");
Check(ScreenLines.For("what is on my screen",busy,1200).StartsWith("Older message 1 "),"with nothing to look for, it is the beginning");
Check(ScreenLines.For("invoice total",string.Concat(Enumerable.Repeat("word ",600))+"invoice total 512 euros",400).Contains("512"),"one very long line is cut around the match");
Check(ScreenLines.For("total","",400)=="" && ScreenLines.For("total","a\nb",0)=="","nothing in, nothing out");
var emoji=ScreenLines.For("x",string.Concat(Enumerable.Repeat("😀",300)),101);
Check(emoji.Length<=101 && !char.IsLowSurrogate(emoji[0]) && !char.IsHighSurrogate(emoji[^1]),"no half characters");
// Before, the reader's text was one line, so only the beginning was kept.
string before=busy.Replace('\n',' ')[..1200];
Check(!before.Contains("82 °C"),"the old way lost it (shows that the test means something)");
Console.WriteLine($"{passed} passed, {failed} failed.");
return failed==0?0:1;
