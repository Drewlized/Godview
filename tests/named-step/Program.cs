using System.Reflection;
using System.Text.RegularExpressions;
using DrewOrbit;

// Which first step needs no model, and which steps of the model may be taken without a question.
// Only the built application's own rules, with made-up windows. No model, no window, no profile.
const BindingFlags Any=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
var app=typeof(Desktop).Assembly;
Type T(string name)=>app.GetType("DrewOrbit."+name,true)!;
int passed=0,failed=0;
void Check(bool ok,string name,string saw=""){
    Console.WriteLine((ok?"PASS ":"FAIL ")+name+(ok?"":"\n     saw: "+saw));
    if(ok)passed++;else failed++;
}
object? Call(string type,string name,params object?[] a){
    var m=T(type).GetMethod(name,Any);
    return m==null?"(no such rule)":m.Invoke(null,[..a,..m.GetParameters().Skip(a.Length).Select(p=>p.DefaultValue)]);
}
var seen=T("SeenControl");
string Step(string goal,params string[] controls){
    var list=Array.CreateInstance(seen,controls.Length);
    for(int i=0;i<controls.Length;i++){
        var c=controls[i].Split(':',2);
        list.SetValue(Activator.CreateInstance(seen,i+1,c[0].TrimEnd('*'),c[1],c[0].EndsWith('*')),i);
    }
    var step=Call("Operator","NamedStep",goal,list);
    return step is null?"":step as string??controls[int.Parse((string)step.GetType().GetProperty("Value")!.GetValue(step)!)-1].Split(':',2)[1];
}
string[] paper=["Hyperlink:World","Hyperlink:Business","Hyperlink:Sports","Hyperlink:Culture","Button:Menu","Hyperlink:Log in","Edit:Search The Daily Ledger"];
string[] planner=["Button:Today","Button:Previous month","Button:Next month","TabItem:Day","TabItem:Week","TabItem*:Month","TabItem:Agenda","Button:New event","Button:Settings"];
string[] shop=["Hyperlink:Home","Hyperlink:Orders","Hyperlink:Cart","Button:Buy now","Button:Checkout","Hyperlink:Add to cart","Hyperlink:Returns & refunds"];
foreach(var (goal,controls,want) in new (string,string[],string)[]{
    ("take me to the sports section",paper,"Sports"),("open the culture page",paper,"Culture"),("Can you show me the business section please?",paper,"Business"),
    ("show me next month",planner,"Next month"),("go to the week view",planner,"Week"),("switch to the agenda",planner,"Agenda"),
    ("open my cart",shop,"Cart"),("show me my orders",shop,"Orders"),("go to returns and refunds",shop,"Returns & refunds"),
    ("make the page fit the window",["Button:Zoom out","Button:Zoom in","Button:Fit to window","Button:Find"],"Fit to window"),
    ("the page doesn't fit the window",["Button:Zoom out","Button:Fit to window"],""),
    // Already there, not there, or more than a name.
    ("switch to the month view",planner,""),("take me to the travel section",paper,""),("open my cart and remove the lamp",shop,""),
    ("go to my orders and show me the last one",shop,""),("show me something about sports",paper,""),("open the first one",shop,""),
    ("don't open my cart",shop,""),("why does it always open my cart",shop,""),("I like the sports section",paper,""),
    // Two with one name, and names that do something lasting.
    ("open my cart",["Hyperlink:Cart","Button:Cart"],""),("go to checkout",shop,""),("open buy now",shop,""),("go to log in",paper,""),("show me new event",planner,""),
    })Check(Step(goal,controls)==want,"first step for \""+goal+"\": "+(want==""?"left to the model":want),Step(goal,controls));

bool Click(string kind,string label,string goal)=>Call("Desktop","OrdinaryClick",kind,label,goal) is true;
foreach(var (kind,label,goal,want) in new[]{
    ("Button","Next month","show me next month",true),("Button","Previous week","go to the previous week",true),("Button","Next photo","show me the next photo",true),
    ("Button","Fit to window","make the page fit the window",true),("Button","Zoom to fit","zoom so that it fits",false),("Button","Fit to window","close the window",false),
    ("Button","Next month","show me my month",false),("Button","Next payment","show me the next payment",false),("Button","Delete next week","delete next week",false),
    ("Button","Next month","don't show me next month",false),
    })Check(Click(kind,label,goal)==want,"\""+goal+"\" "+(want?"may":"may not")+" press "+kind+" \""+label+"\"");

bool Way(string kind,string label,string goal,params string[] others)=>Call("Desktop","OnTheWay",kind,label,goal,others) is true;
foreach(var (kind,label,goal,others,want) in new (string,string,string,string[],bool)[]{
    ("Hyperlink","Track package","show me the tracking for the last one",["Orders","Order details"],true),
    ("Hyperlink","Shipping details","how much is shipping to Spain, open that",["Cart"],true),
    ("TabItem","Lyrics and credits","open the lyrics",["Queue"],true),
    // Another control shares the word, so the name does not settle it.
    ("Hyperlink","Track package","show me the tracking for the last one",["Track another package"],false),
    // A button does something. A link can be named after an action too.
    ("Button","Track package","show me the tracking for the last one",[],false),("Hyperlink","Cancel tracking","show me the tracking",[],false),
    ("Hyperlink","Return package","where is my package",[],false),("Hyperlink","Write a review","read the reviews",[],false),("Hyperlink","Delete playlist","open the playlist",[],false),
    ("Hyperlink","Subscribe for sports","show me sports",[],false),("Hyperlink","Weather","take me to the sports section",["Sports"],false),("Hyperlink","Show more","show me the tracking",[],false),
    ("Hyperlink","Track package","don't open the tracking",[],false),
    })Check(Way(kind,label,goal,others)==want,"\""+goal+"\" "+(want?"may":"may not")+" go by "+kind+" \""+label+"\""+(others.Length>0?" beside "+string.Join(", ",others):""));

bool Sorts(string label,string goal,string kind="ListItem")=>Call("Desktop","SortChoice",kind,label,goal) is true;
foreach(var (label,goal,want) in new[]{
    ("Price: low to high","sort them by lowest price",true),("Price: low to high","sort by price, cheapest first",true),("Price: high to low","sort these by highest price",true),
    ("Avg. customer review","sort them by rating",true),("Most popular","order them by popularity",true),("Newest arrivals","sort by most recent",true),
    // The other way round, another order, a product, or no request to sort.
    ("Price: high to low","sort them by lowest price",false),("Price: low to high","sort them by price",false),("Customer rating","sort them by lowest price",false),
    ("Best rated headphones 2026","sort them by rating",false),("Price: low to high","what is the lowest price",false),("Price: low to high","don't sort by lowest price",false),
    ("Price: low to high","order the cheapest one",false),("Place order: lowest price","sort them by lowest price",false),
    })Check(Sorts(label,goal)==want,"\""+goal+"\" "+(want?"may":"may not")+" choose \""+label+"\"");
bool Filters(string label,string goal)=>Call("Desktop","FilterTick","CheckBox",label,goal) is true;
foreach(var (label,goal,want) in new[]{
    ("Free shipping","only show the ones with free shipping",true),("In stock","just show me what is in stock, only the ones in stock",true),("Waterproof","filter by waterproof",true),
    ("In stock","only show the ones with free shipping",false),("Free shipping","does this have free shipping",false),("Free shipping","don't only show free shipping",false),
    ("I agree to the terms","only the ones where I agree to the terms",false),("Share my location","only show share my location",false),
    })Check(Filters(label,goal)==want,"\""+goal+"\" "+(want?"may":"may not")+" tick \""+label+"\"");

string[] results=["Shop","Home and kitchen","Gift cards","Aria 2 wireless headphones","Pulse Buds true wireless earbuds","Terms and conditions apply"];
bool First(string goal,string label,params string[] links)=>Call("Desktop","FirstAsked",goal,label,links) is true;
Check(First("search for wireless headphones and open the first result",results[3],results),"the first result is the highest title");
Check(!First("search for wireless headphones and open the first result",results[4],results),"the second title is not the first result");
Check(!First("search for wireless headphones and open the cheapest one",results[3],results),"\"the cheapest one\" is not the first");
Check(!First("don't open the first result",results[3],results),"a no stays a no");
Check(First("open the top story and scroll down to the comments","City council approves new tram line","The Daily Ledger","Sports","City council approves new tram line"),"a headline with \"new\" in it is still a headline");
Check(!First("open the first result","Add this to my cart now","Add this to my cart now"),"a first link that starts with a verb keeps its question");
Check(!First("open the first result","Buy now and save","Buy now and save"),"a first link that buys something keeps its question");
Check(Way("ListItem","Sam Carter · Lunch on Friday? · 9:14 AM","open the email from Sam Carter","Mira Okafor · Photos · Monday"),"a row with the sender's name opens");
Check(!Way("ListItem","Greenfield Power · Your December bill · 10:02 AM","open the email from Sam Carter","Sam Carter · Lunch"),"a row of someone else does not");
Check(!Way("ListItem","Sam Carter · Lunch","open the email from Sam Carter","Sam Carter · Holiday"),"two rows of the same sender stay a question");
Check(Box("search my mail for the electric bill","2 Edit Search mail [row 1/5]\n9 Edit Address and search bar [row 1/5]\n")=="2","the mail's own search box, not the address bar");

foreach(var (label,goal,want) in new[]{("Equalizer","set the equalizer to rock",true),("Playlists","open my road trip playlist and shuffle it",true),("Orders","where is my order",true),
    ("Equalizer","switch on the lyrics",false),("Playlists","don't open my playlist",false),("Delete playlist","open my road trip playlist",false),("Checkout","open my cart",false)})
    Check(Click("Button",label,goal)==want,"\""+goal+"\" "+(want?"may":"may not")+" go by Button \""+label+"\"");
string Left(string goal,string[] did,params string[] controls)=>By("NamedLeft",goal,did,controls);
string By(string rule,string goal,string[] did,params string[] controls){
    var list=Array.CreateInstance(seen,controls.Length);
    for(int i=0;i<controls.Length;i++){var c=controls[i].Split(':',2);list.SetValue(Activator.CreateInstance(seen,i+1,c[0].TrimEnd('*'),c[1],c[0].EndsWith('*')),i);}
    var step=Call("Operator",rule,goal,list,did.ToList());
    return step is null?"":step as string??controls[int.Parse((string)step.GetType().GetProperty("Value")!.GetValue(step)!)-1].Split(':',2)[1];
}
const string both="open the preferences and switch to the audio tab";
string[] pressed=["Click Button “Preferences” in Tunebox"],inside=["Button:Preferences","TabItem*:General","TabItem:Audio","TabItem:Library"];
Check(Left(both,pressed,inside)=="Audio","the named tab that is left comes next",Left(both,pressed,inside));
Check(Left(both,[..pressed,"Click TabItem “Audio” in Tunebox"],inside)=="","nothing named is left");
Check(Left("open the preferences and delete the audio profile",pressed,["Button:Preferences","Button:Delete","TabItem:General"])=="","\"Delete\" is never taken this way");
Check(Left(both,pressed,["TabItem:Audio","Button:Preferences","Hyperlink:Audio"])=="","two controls with the name stay a question");

string[] inbox=["Button:Compose","CheckBox:Select all","Button:Delete","ListItem:Greenfield Power · Your December bill is ready · 10:02 AM","ListItem:Sam Carter · Lunch on Friday? · 9:14 AM"];
Check(By("Beside","open the email from Sam Carter",[],inbox)==inbox[4][9..],"the row of the sender, when the model took the one above",By("Beside","open the email from Sam Carter",[],inbox));
Check(By("Beside","open the email from Dana Brook",[],inbox)=="","no row of that sender, no press");
Check(By("Beside","delete the newest email",[],inbox)=="","\"Delete\" is never taken this way either");
Check(By("Beside","open the email from Sam Carter",[],[..inbox,"ListItem:Sam Carter · Photos · Monday"])=="","two mails of that sender stay a question");
Check(By("Beside","go forward two months",[],["Button:Next month","Button:Back","Button:Forward","Button:Reload"])=="","\"forward two months\" is not the browser's Forward",By("Beside","go forward two months",[],["Button:Next month","Button:Back","Button:Forward","Button:Reload"]));
Check(By("Beside","click the blue one",[],inbox)=="","a request that names a control itself is asked about");

string Box(string goal,string tree){
    var found=Call("Operator","FindBox",goal,Regex.Matches(tree,@"(?m)^(\d+) Edit ([^\r\n]*)"));
    return found is Match m?m.Groups[1].Value:found as string??"";
}
const string reader="7 Edit Page number [row 1/5]\n8 Edit Find [row 1/5]\n9 Button Next match";
Check(Box("find the word warranty in this document",reader)=="8","text to find goes to the find box, not to the page number",Box("find the word warranty in this document",reader));
Check(Box("put warranty in here",reader)=="","without a word about finding, two boxes stay a question");
Check(Box("find warranty","3 Edit Find\n4 Edit Search\n")=="","two find boxes stay a question");
Check(Box("find a home for my cat","3 Edit Page number\n4 Edit Name\n")=="","no find box, no guess");

bool Done(string goal,string step)=>Call("Desktop","ClickComplete",goal,step) is true;
Check(Done("show me next month","Click Button “Next month” in Dayplan"),"\"show me next month\" ends after that one press");
Check(!Done("show me next month","Click Button “Previous month” in Dayplan"),"another press does not end it");
Check(!Done("go to my orders and show me the last one","Click Hyperlink “Orders” in Shop"),"the first of two steps does not end it");
Check(Call("Desktop","AskedLabel","show me next month") is "next month" && Call("Desktop","AskedLabel","click Save as draft") is "save as draft","the answer names what was asked for");

Check(Done("make the page fit the window","Click Button “Fit to window” in Manual"),"\"make the page fit the window\" ends after \"Fit to window\"");
Check(Click("Button","Next match","find the word warranty"),"a search may go to the next match");
Check(!Click("Button","Next match","open the next story"),"\"Next match\" needs a search");

const string orders="Click Hyperlink “Orders” in Your shop",track="Click Hyperlink “Track package” in Orders",bar="Click Edit “Address and search bar” in Track package";
bool Look(string goal,string next,bool allowed,params string[] did)=>Call("Operator","MayBeFinished",goal,did.ToList(),next,allowed) is true;
const string tracking="go to my orders and show me the tracking for the last one";
Check(Look(tracking,bar,false,orders,track),"a press that is not allowed after two steps: first look whether it is done");
Check(Look(tracking,orders,true,orders,track),"back to an earlier press: first look whether it is done");
Check(Look(tracking,"Click Hyperlink “Orders” in Track package",true,orders,track),"the same press in a window with another title counts as earlier");
Check(!Look(tracking,track,true,orders),"an allowed new step is simply taken");
Check(!Look(tracking,bar,false),"nothing was done yet, so nothing is finished");
Check(!Look("write to Sam and send it","Click Button “Send” in Mail",false,"Type “hello” in Mail"),"\"Send\" still waits: that is never called done");
Check(!Look("open the first story and press approve","Click Button “Approve” in News",false,orders),"a step the person named is still open");
Check(!Look("open settings and choose the blue theme","Click Button “Blue theme” in Settings",false,orders),"a named setting is still open");

foreach(var (label,goal) in new[]{("End membership","show me my membership"),("Pause membership","show me my membership"),("Refund tickets","show me my tickets"),("Archive messages","show me my messages"),("Reschedule delivery","show me my next delivery"),("Make playlist public","show me my playlist"),("Deploy project","show me my projects"),("Bid on auction","show me the auction"),("Set as default address","show me my address")})
    Check(!Way("Hyperlink",label,goal,"Home","Search"),$"“{label}” does something, so “{goal}” doesn't press it");
foreach(var (label,goal) in new[]{("Track package","show me the tracking for the last one"),("Message history","show me my messages"),("Play trailer","play the trailer"),("Membership details","show me my membership")})
    Check(Way("Hyperlink",label,goal,"Home","Search"),$"“{label}” is on the way to “{goal}”");
Check(!Look("write hello to Sam","Press enter in Chat",false,"Type “hello” in Chat"),"an Enter that still waits is never called done");

Check(Call("Operator","Without","2 Edit Search\n3 Button Search\n13 ComboBox Sort by\n","3") is "2 Edit Search\n13 ComboBox Sort by\n","a press made twice is taken out of the list, and only that one");

Console.WriteLine($"\n{passed} passed, {failed} failed.");
return failed;
