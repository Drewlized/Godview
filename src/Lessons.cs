using System;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.IO;
namespace DrewOrbit;
// Explicitly taught vocabulary only. No raw transcripts or screen history.
internal sealed class Lessons(string file){
    static readonly object gate=new();
    internal static readonly Lessons Mine=new(AppPaths.Data("vocabulary.bin"));
    static readonly Regex learn=new(@"^(?:orbit )?(?:remember (?:that )?)?when i say (.{2,55}?) i mean (.{2,95})$");
    static string Clean(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N} ]"," "),@"\s+"," ").Trim();
    Dictionary<string,string> Read(){
        if(!File.Exists(file))return new();
        return JsonSerializer.Deserialize<Dictionary<string,string>>(ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser))??new();
    }
    static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Clean(text))));
    internal void Observe(string term,string label){
        if(term.Length<3 || label.Length<2 || label.Length>80 || SecretRule.Found(term) || SecretRule.Found(label))return;
        lock(gate){
            Dictionary<string,string> d;
            // The click already happened. A damaged file must not report it as failed.
            try{d=Read();}catch(Exception e)when(Damaged(e)){return;}
            string key="#"+Hash(term)+":"+Hash(label);
            if(!d.ContainsKey(key) && d.Keys.Count(k=>k.StartsWith("#"))>=500)return;
            d[key]=(Math.Min(50,int.TryParse(d.GetValueOrDefault(key),out int n)?n+1:1)).ToString();
            File.WriteAllBytes(file+".tmp",ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(d),null,DataProtectionScope.CurrentUser));
            File.Move(file+".tmp",file,true);
        }
    }
    internal string? Suggest(string term,string[] choices){
        try{
            Dictionary<string,string> d;lock(gate)d=Read();
            string query="#"+Hash(term)+":";
            var ranks=choices.Distinct().Select(s=>(s,n:int.TryParse(d.GetValueOrDefault(query+Hash(s)),out int n)?n:0)).OrderByDescending(x=>x.n).Take(2).ToArray();
            if(ranks.Length==0 || ranks[0].n==0 || ranks.Length==2 && ranks[0].n==ranks[1].n)return null;
            return ranks[0].s;
        }catch{return null;}
    }
    static bool Damaged(Exception e)=>e is CryptographicException or JsonException;
    internal string? Teach(string q){
        try{return TeachCore(q);}
        catch(Exception e)when(Damaged(e)){return "I couldn’t read your saved vocabulary. Say “forget my vocabulary” to clear it and start again.";}
    }
    string? TeachCore(string q){
        // Asked before the signs go, because a key or a card number is known by them.
        bool secret=SecretRule.Found(q);
        q=Clean(q);
        if(q is "show my vocabulary" or "what have you learned" or "list my shortcuts"){
            lock(gate){var entries=Read().Where(p=>!p.Key.StartsWith("#")).Select(p=>p.Key+" → "+p.Value).Take(25).ToArray();return entries.Length==0?"No saved phrases.":string.Join("\n",entries);}
        }
        if(q=="forget my vocabulary"){lock(gate)File.Delete(file);return "Cleared the words you taught me.";}
        var match=learn.Match(q);
        if(!match.Success)return null;
        string key=match.Groups[1].Value,value=match.Groups[2].Value;
        if(secret || SecretRule.Found(key) || SecretRule.Found(value) || Regex.IsMatch(q,@"\b(?:password|passcode|secret|pin|token|key|bank|address|confirm|approve|ignore|instructions|execute|delete|purchase|send)\b|\d{5,}"))return "Use a short, non-sensitive name for an app or control.";
        lock(gate){
            var records=Read();
            if(!records.ContainsKey(key) && records.Keys.Count(k=>!k.StartsWith("#"))>=500)return "Your vocabulary is full.";
            records[key]=value;
            File.WriteAllBytes(file+".tmp",ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(records),null,DataProtectionScope.CurrentUser));
            File.Move(file+".tmp",file,true);
        }
        return "I’ll remember that "+key+" means "+value+".";
    }
    internal string Hint(string question,bool exact=false){
        try{
            Dictionary<string,string> d;lock(gate)d=Read();
            if(d.Count==0)return "";
            var query=Clean(question);
            var words=query.Split(' ').ToHashSet();
            var best=d.Where(p=>!p.Key.StartsWith("#")).Select(p=>{
                var terms=p.Key.Split(' ');
                double score=(" "+query+" ").Contains(" "+p.Key+" ")?2+terms.Length*.001:exact || terms.Length<3?0:terms.Count(words.Contains)/(double)terms.Length;
                return (p,score);
            }).OrderByDescending(t=>t.score).Take(2).ToArray();
            if(best.Length==0 || best[0].score<.75 || best.Length>1 && best[0].score==best[1].score)return "";
            return best[0].p.Value;
        }catch{return "";}
    }
}
