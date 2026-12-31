using DrewOrbit;
WhySlow.Processors=8;
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;Console.WriteLine("PASS "+name);}
var calm=new PcState(false,false,false,false,30);
string After(PcState pc,double total,bool failed,params ModelStep[] steps){var w=new WhySlow();w.Begin(0);foreach(var s in steps)w.Model(s);w.End((long)total,failed,pc);return w.Explain();}
ModelStep Card(double load,double first,double all)=>new(load,first,all,false);
ModelStep Slow(double first,double all)=>new(0,first,all,true);

Check(new WhySlow().Explain().Contains("haven’t done anything"),"nothing happened yet");
Check(After(calm with{CardTaken=true},14000,false,Slow(9000,12000))=="That took 14 seconds. Another program was using your graphics card, so the AI model ran on the slower processor.","a game had the card");
Check(!After(calm with{CardTaken=true},9000,false,Card(0,3000,8000)).Contains("graphics card"),"the card is not blamed when the model was on it");
Check(!After(calm with{CardTaken=true},9000,false).Contains("graphics card"),"nor when no model was asked");
Check(After(calm with{DriverPause=true},9000,false,Slow(3000,8000)).Contains("driver had a problem"),"a driver pause");
Check(!After(calm with{DriverPause=true},9000,false).Contains("driver"),"the driver is not blamed when no model was asked");
Check(!After(calm with{LowPower=true},20000,false,Card(0,2000,5000)).Contains("battery"),"battery is not blamed when the model was a small part");
Check(After(calm,7000,false,Card(5000,300,1000)).EndsWith("The AI model had to load first, which took 5 seconds."),"loading");
Check(!After(calm,60000,false,Card(3000,300,1000)).Contains("load first"),"a short load in a long task is not the reason");
Check(After(calm with{Processor=97},7000,false,Card(0,2000,4000)).Contains("keeping the processor busy"),"a busy processor");
Check(!After(calm with{Processor=97},10000,false,new ModelStep(0,2000,9000,true,70000)).Contains("other programs"),"Godview’s own model on the processor is not another program");
Check(After(calm with{Processor=97},10000,false,new ModelStep(0,2000,9000,true,20000)).Contains("Other programs were keeping"),"a small own share leaves the others to blame");
Check(!After(calm with{Processor=97},10000,false,new ModelStep(0,2000,9000,true)).Contains("other programs"),"nobody is blamed when the model’s share is unknown");
Check(!After(calm with{Processor=97,Own=60},7000,false).Contains("busy") && !After(calm with{Processor=97,Own=null},7000,false).Contains("busy"),"nor for Godview’s own work");
Check(!After(calm with{Processor=null},7000,false,Card(0,2000,4000)).Contains("busy"),"an unread processor is not blamed");
Check(After(calm with{LowPower=true},7000,false,Card(0,2000,5000)).Contains("battery"),"battery");
Check(After(calm,7000,false,Card(0,2000,5000)).Contains("needed 5 seconds of that. Nothing else"),"the model alone");
Check(After(calm,900,false)=="That took about a second. I didn’t find anything on the PC that slowed it down.","no reason is made up");
Check(After(calm with{ModelResting=true},100,true).StartsWith("That didn’t work, and the AI model kept failing"),"a failure with a reason");
Check(After(calm,100,true).Contains("the PC wasn’t the reason"),"a failure without one");

{
    var w=new WhySlow();var game=calm with{CardTaken=true};
    w.Begin(0);w.Model(Slow(7000,9000));Check(w.Remark(9000,game)==null,"7 seconds need no remark");w.End(9000,false,game);
    w.Begin(10000);for(int i=0;i<9;i++)w.Model(Slow(3000,4000));Check(w.Remark(60000,game)==null,"nor does a long task of short steps");w.End(60000,false,game);
    w.Begin(70000);w.Model(Slow(12000,14000));Check(w.Remark(85000,calm)==null,"no remark without a reason outside the request");
    Check(w.Remark(85000,game)=="That was slow because another program was using your graphics card, so the AI model ran on the slower processor.","one line after a real wait");w.End(85000,false,game);
    w.Begin(90000);w.Model(Slow(12000,14000));Check(w.Remark(105000,game)==null,"not again within ten minutes");w.End(105000,false,game);
    w.Begin(690000);w.Model(Slow(12000,14000));Check(w.Remark(705000,game)!=null,"later again");
}
foreach(string q in new[]{"Why was that so slow?","why did that take so long","Why are you so slow today?","what took so long","What took you so long?","why was it slow","okay why is this so slow","why did it fail","Why didn't that work?","why is it taking so long","why so slow","Why are you slow right now?"})
    Check(WhySlow.Asks(q),"asks: "+q);
foreach(string q in new[]{"why is Chrome so slow","why is my computer so slow","why was the war so long","search for why that took so long","why did you close it","why is the sky blue","what took place in 1945","Why is that button so small?","open the slow one","why did that company fail","why did it work"})
    Check(!WhySlow.Asks(q),"something else: "+q);
{
    string Fail(bool failed){var w=new WhySlow();w.Begin(0);w.End(3000,failed,calm);return w.Explain(true);}
    Check(Fail(false)=="As far as I can tell, that worked. It took 3 seconds.","asked why it failed when it didn’t");
    Check(Fail(true).StartsWith("That didn’t work"),"asked why it failed when it did");
    Check(WhySlow.AsksFailure("Why did it fail?") && WhySlow.AsksFailure("why didn't that work") && !WhySlow.AsksFailure("why was that so slow") && !WhySlow.AsksFailure("search for why it did fail"),"which of the two was asked");
}
Check(ProcessorUse.Share(50,200)==75 && ProcessorUse.Share(0,0)==null && ProcessorUse.Share(300,200)==0,"share of the processor");
Console.WriteLine(passed+" checks passed.");
