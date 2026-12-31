using System.Text.RegularExpressions;
using DrewOrbit;
using static DrewOrbit.TabLinksRequest;

int passed=0,failed=0;
void check(bool good,string what){if(good)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
foreach(var (say,want) in new[]{
    ("copy the links of my open tabs","Clipboard LT"),("copy all my tab links",""),("copy the links from all my tabs","Clipboard LT"),("collect the URLs of all open tabs","Clipboard LT"),("get me the titles and links of my open tabs","Clipboard LT"),
    ("copy just the links of my tabs","Clipboard L"),("copy the titles of my open tabs","Clipboard T"),("please copy the links from the tabs in this window","Clipboard LT"),("can you grab the links of all my chrome tabs","Clipboard LT"),
    ("put the links of my open tabs into this email","Here LT"),("paste the links from my open tabs into my draft","Here LT"),("add the titles and links of all open tabs to this message","Here LT"),("put my open tabs in this document","Here LT"),("insert the links of my tabs here","Here LT"),("put the links of my open tabs in here","Here LT"),
    ("save my open tabs as a list","File LT"),("save the links of my open tabs to a new document","File LT"),("make a list of my open tabs","File LT"),("make me a list with the links of all my open tabs","File LT"),("write the titles of my tabs into a note","File T"),
    ("put the links of my open tabs into a new email","Mail LT"),("collect the links of my open tabs into a draft","Mail LT"),("draft an email with the links of my open tabs","Mail LT"),("copy my open tabs to the clipboard","Clipboard LT"),("put all my tabs in my clipboard","Clipboard LT")}){
    var r=Read(say);string got=r==null?"":r.Into+" "+(r.Links?"L":"")+(r.Titles?"T":"");
    check(got==want,$"\"{say}\": {got}, not {want}");
}
foreach(string say in new[]{"copy the link","copy this link","copy the link of this tab","copy the link of the tab","open tabs","open my tabs","close my tabs","save my tabs","list my tabs","get my tabs","show me my open tabs","how many tabs are open","put this tab in a new window","copy the links of my open tabs and send them","send the links of my open tabs to Anna",
    "don't copy the links of my tabs","copy the links of my tabs tomorrow","close all tabs","copy the title of this page","make a list of things to buy","put my open tabs on the left screen","copy the text from my tabs","make a new tab","bookmark all my tabs","move my tabs to a new window","copy the names of my files","put tabs in this document"})
    check(Read(say)==null,$"left to others: \"{say}\": {Read(say)}");

foreach(string url in new[]{"https://example.com/garden?topic=roses","https://www.youtube.com/watch?v=dQw4w9WgXcQ","https://docs.google.com/document/d/1AbCdEfGhIjKlMnOpQrStUvWxYz/edit","https://en.wikipedia.org/wiki/Rose#History","https://shop.example.com/item/123456?color=red&size=9","https://news.example.com/2026/12/31/a-long-title-that-says-something","https://github.com/a/b/issues/12?q=is%3Aopen+key","https://example.com/?country_code=US"})
    check(Kept(url)==null,$"kept out by mistake: {url}: {Kept(url)}");
foreach(string url in new[]{"https://example.com/?token=abcdef123","https://example.com/reset?resetToken=abcdef123","https://a.example.com/file?X-Amz-Signature=abcdef0123","https://example.com/#access_token=abcdef123&x=1","https://user:pass@example.com/","https://example.com/reset-password/9f86d081884c7d659a2f","https://example.com/invite/9f86d081884c7d659a2f",
    "https://accounts.example.com/x","https://www.paypal.com/myaccount","https://example.com/login","chrome://settings/passwords","chrome://newtab/","file:///C:/Users/me/a.pdf","about:blank","","https://meet.example.com/j/1?pwd=abcdef","https://example.com/?api_key=abcd1234"})
    check(Kept(url)!=null,"should stay out: "+url);

OpenTab T(string title,string url,bool here=false)=>new(title,url,Kept(url)??"",here);
OpenTab[] tabs=[T("Roses","https://example.com/roses"),T("My letter","https://mail.example.com/new",true),T("Roses again","https://example.com/roses"),T("Bank","https://www.paypal.com/x"),T("New tab","chrome://newtab/"),T("Tulips\r\nrm -rf","https://example.com/tulips"),new("tab 7","","it didn’t finish loading")];
var here=new TabLinksRequest(Place.Here,true,true);
check(here.Write(tabs)=="Roses: https://example.com/roses\r\nTulips rm -rf: https://example.com/tulips","each address once, the draft itself and private pages not, and no line of its own from a title: "+here.Write(tabs));
check(new TabLinksRequest(Place.Clipboard,true,false).Write(tabs)=="https://example.com/roses\r\nhttps://mail.example.com/new\r\nhttps://example.com/tulips","only links, the page in front too");
check(new TabLinksRequest(Place.File,false,true).Write(tabs)=="Roses\r\nMy letter\r\nRoses again\r\nTulips rm -rf","only titles");
check(Left(tabs)==" Left out: “Bank” (it is a page for signing in, paying or an account). “tab 7” (it didn’t finish loading).","what is left out is named: "+Left(tabs));
Console.WriteLine($"{passed} checks passed, {failed} failed.");return failed==0?0:1;

namespace DrewOrbit{static partial class Desktop{} }
