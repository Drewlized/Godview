using System.Text.RegularExpressions;
using DrewOrbit;
// When "find …", "copy …" and "type …" take the words behind them as they are, and when they are only said to somebody.
// Both sides count. dotnet run [-- list.txt] prints the sentences of a list that would act.
int failed=0,passed=0;
bool? Acts(string s)
{
    string c=Regex.Replace(s.Trim().TrimEnd('.','!','?'),"(?i)^(?:(?:please|just|okay|ok|now|then|so|well|and|can you|could you)[, ]+)+","");
    var m=Regex.Match(c,"(?i)^(?<v>find(?! out)(?: me)?|look for|look up|search(?: for)?|copy|type|insert|dictate)[ :,]+(?<x>.+)$");
    if(!m.Success)return null;
    string v=m.Groups["v"].Value.ToLowerInvariant(),x=m.Groups["x"].Value;
    return v=="copy"?SaidLiterally.ToCopy(c,x):v is "type" or "insert" or "dictate"?SaidLiterally.ToType(x):SaidLiterally.ForThePage(c,x);
}
if(args.Length>0){foreach(string l in File.ReadLines(args[0]))if(Acts(l)==true)Console.WriteLine(l);return 0;}
void Want(bool want,params string[] all){foreach(string s in all)if(Acts(s)==want)passed++;else{failed++;Console.WriteLine($"FAIL {(want?"must act":"must not act")}: {s}");}}
Want(true,"find red shoes","find shoes","find a red dress","find wireless headphones","look for recipes","find the return policy","please find blue running shoes","find winter jackets","look for kids backpacks","find laptops under 500 dollars","find desk lamps",
    "search for rainy days","search shoes","search where is my order","search for a gift for my mother","search for shoes that fit wide feet",
    "copy hello world","copy meet me at five","copy the quick brown fox jumps over the lazy dog","copy see you at nine","copy my new address is 5 Hill Road","copy: everything is ready","copy I'll be late","copy “me and you”",
    "type I love your dress","type hello how are you","type everything is fine","type your order is on its way","type in the morning we leave","type see you in your office","type the address is 5 Hill Road","type something is wrong with the printer","type what a day");
Want(false,"find me when you're done","find a way to tell him","find someone who makes you happy","find yourself a good doctor","find your seat please","find an uber","find me a taxi driver","find my blue umbrella","find a taxi","find me a ride to the airport","find the good in people","find peace","find something fun for tonight",
    "look for me at the station","find a new one then","find something else and leave this one alone","find a good middle ground","find more opportunities","find anything nice","find all you could wish for","search and rescue took all night","type is not important","type 2 diabetes is a common illness","type the words and press enter","look up when you walk","look for the good in people","look for a job","find a mechanic","find a cleaner for suede","find my old tax papers","find a new place for dinner","find him before it gets dark","find it and bring it here","find the answer to that","find the keys","search your heart","search yourself first",
    "just copy everything I do and pretty soon you'll fit in","copy everything I do","copy me and you'll be fine","copy my homework if you like","copy what she does","copy her style","copy from the best","copy him",
    "well, then just type in your street and your post code","just type in your name and press enter","type in your password when it asks","type whatever comes to mind","type anything you like","type your name here","type your password and wait","type in the code","type as fast as you can");
Console.WriteLine($"{passed} passed, {failed} failed");return failed==0?0:1;
