using DrewOrbit;
// When the AI model would have made up a number, a search page may open instead. Which questions may, and which never.
// dotnet run -- answers.tsv (kind, question, answer) counts what happens to saved answers of the model.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
if(args.Length>0){
    foreach(var g in File.ReadLines(args[0]).Select(l=>l.Split('\t')).Where(x=>x.Length>=3).GroupBy(x=>x[0]).OrderBy(g=>g.Key)){
        int same=0,cut=0,open=0,unknown=0,own=0,no=0;
        foreach(var x in g){
            string shown=HonestTalk.Shown(x[1],x[2],true,out var why);
            if(AnswerPage.Missing(x[1],x[2],why)){if(AnswerPage.For(x[1],false)!=null)open++;else unknown++;}
            else if(why==HonestTalk.Why.OwnLife)own++;else if(why==HonestTalk.Why.NotDone)no++;else if(shown==x[2])same++;else cut++;
            if(args.Length>1)Console.WriteLine($"{why}{(AnswerPage.Missing(x[1],x[2],why) && AnswerPage.For(x[1],false)!=null?"+page":"")} | {x[1]} | {x[2]}");
        }
        Console.WriteLine($"{g.Key}: {g.Count()} · unchanged {same} · a part left out {cut} · page opens {open} · only “I don’t know” {unknown} · own life {own} · can’t do {no}");
    }
    return 0;
}
foreach(string q in new[]{"how much does a gallon of milk cost right now?","how much does a flight to Denver cost","what is the price of copper today","Can you tell me how much a new roof is going to cost?",
    "how long is the flight from Boston to Madrid","how long does it take to drive from Austin to Houston?","what time does Target close tonight","when does the post office open tomorrow","who is winning the hockey game",
    "tell me the exchange rate for euros","what are gas prices near me","I want to know how much a new kitchen costs right now","exchange rate between Sweden and Norway","how fast can I get from Leeds to York by train right now","how long will it take for me to get to the airport in Dallas"})
    Check(AnswerPage.For(q,false) is {} p && QuickPage.Allowed(p.Url) && p.Url.StartsWith("https://www.google.com/search?q=",StringComparison.Ordinal),$"“{q}” may be looked up");
foreach(string q in new[]{
    // It points at something nobody named.
    "how much does it cost?","how much is that going to cost me","how long did she drive to get here?","when does this place close tonight","how much does the blue one cost","how long is your flight","is it far to walk there from here","what time does my shop open tomorrow","how much do they want for the price of it",
    // Told, not asked. Or words for somebody else.
    "the price of gas is too high right now","I wonder who won, the traffic was awful","ask Tom how much the tickets cost right now","she told me how much the flight costs right now",
    // Private.
    "how much does cancer treatment cost right now","how much do divorce lawyers cost right now","what is the price of an abortion today","how much money does the bank at 5551234567 cost",
    // Somebody's money, somebody with a title, an address, a medicine or a test.
    "how much does Nora Field earn right now","how much does Ben owe Nora right now","what is the price of insulin right now","how much does a paternity test cost right now","how much does an ultrasound cost today",
    "what time does Dr. Field open tomorrow","how much is the price of the house at 9 Elm Street","how long does it take to drive from 9 Elm Lane to York",
    // Only the person knows which one.
    "how much does the electrician want today","how much does the nanny cost now","how long is the drive to grandpa's cabin","when does the kids' school open tomorrow","how much does the whole thing cost now","who is winning the match right now",
    "how much does a yacht cost right now, just kidding",
    // Too short to search.
    "traffic","price of gas is high here","the score?","how much"})
    Check(AnswerPage.For(q,false)==null,$"“{q}” opens nothing");
Check(AnswerPage.For("how much does a gallon of milk cost right now",true)==null,"nothing opens while another sound plays");
Check(AnswerPage.For("hey can you tell me how much a new roof costs right now",false)?.Url.EndsWith("?q=how%20much%20a%20new%20roof%20costs%20right%20now",StringComparison.Ordinal)==true,"only the question itself is searched");
// Only what changes leads to a page. The person's own life and a broken promise never do.
HonestTalk.Why Why(string q,string a){HonestTalk.Shown(q,a,true,out var w);return w;}
Check(Why("how much does a gallon of milk cost right now","A gallon of milk costs about 3 dollars and 50 cents.")==HonestTalk.Why.Changes,"a made-up price leads to a page");
Check(Why("do i have any meetings today","You have two meetings today.")!=HonestTalk.Why.Changes,"the calendar never does");
Check(Why("what is the capital of France","The capital of France is Paris.")==HonestTalk.Why.None,"a plain fact stays an answer");
Check(AnswerPage.Missing("how long does it take to drive from Austin to Houston","I don’t know where you are, so I can’t say.",HonestTalk.Why.None),"an answer that gives up leads to a page");
Check(!AnswerPage.Missing("how long does it take to drive from Austin to Houston","It takes a while, and you can’t avoid the traffic.",HonestTalk.Why.None),"an answer that says something stays");
Check(!AnswerPage.Missing("what is on my calendar","I can’t see your calendar from here.",HonestTalk.Why.None),"the calendar never leads to a page");
Check(!AnswerPage.Missing("write a poem about the weather","I can’t.",HonestTalk.Why.None),"a text that was asked for never leads to a page");
Console.WriteLine($"{passed} passed, {failed} failed");return failed==0?0:1;
