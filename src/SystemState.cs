using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Night light as Windows keeps it: one small block of bytes for the account. Pure code.</summary>
/// <remarks>
/// The block is read as a structure. Anything that is not exactly this shape is null, and then nothing is ever written:
/// a wrong byte would grey the switch out. Layout: 43 42 01 00, 0A 02 01 00, 2A 06 &lt;seconds&gt;, 2A 2B 0E &lt;length&gt; &lt;state&gt;, 00 00 00.
/// The state starts with 43 42 01 00, then 10 00 only while the light is on, then fields that stay as they are.
/// </remarks>
internal sealed record NightBlock(ulong Written,bool On,byte[] Before,ulong Changed,byte[] After)
{
    static readonly byte[] Mark=[0x43,0x42,1,0],Start=[0x43,0x42,1,0,0x0A,2,1,0,0x2A,6],Inner=[0x2A,0x2B,0x0E],End=[0,0,0];
    /// <summary>Windows keeps an empty block until night light was used for the first time.</summary>
    internal static bool Unused(byte[]? data)=>data==null || data.AsSpan().SequenceEqual<byte>([0x43,0x42,1,0,0x0A,2,1,0,0x2A,0x2A,0,0,0]);
    internal static NightBlock? Read(byte[]? data)
    {
        if(data==null || data.Length is <20 or >200)return null;
        int at=0;
        bool Take(byte[] want){if(!data.AsSpan(at).StartsWith(want))return false;at+=want.Length;return true;}
        ulong? Number(){ulong n=0;for(int shift=0;shift<64 && at<data.Length;shift+=7){byte b=data[at++];n|=(ulong)(b&127)<<shift;if(b<128)return n;}return null;}
        if(!Take(Start) || Number() is not {} written || !Take(Inner) || Number() is not {} length || length>(ulong)(data.Length-at) || at+(int)length+3!=data.Length)return null;
        int stop=at+(int)length;
        if(!Take(Mark))return null;
        bool on=Take([0x10,0]);
        int before=at;
        if(Take([0xD0,0x0A]) && Number()==null)return null;
        byte[] early=data[before..at];
        if(!Take([0xC6,0x14]) || Number() is not {} changed)return null;
        int after=at;
        if(Take([0xC2,0x1E]) && (at>=stop || data[at++]>1))return null;
        if(at!=stop-1 || data[at]!=0)return null;
        byte[] late=data[after..stop];
        at=stop;
        return Take(End)?new(written,on,early,changed,late):null;
    }
    internal byte[] Write()
    {
        static IEnumerable<byte> Number(ulong n){do{byte b=(byte)(n&127);n>>=7;yield return n>0?(byte)(b|128):b;}while(n>0);}
        byte[] state=[..Mark,..(On?new byte[]{0x10,0}:[]),..Before,0xC6,0x14,..Number(Changed),..After];
        return [..Start,..Number(Written),..Inner,..Number((ulong)state.Length),..state,..End];
    }
    internal NightBlock Switch(bool on,DateTimeOffset now)=>this with{On=on,Written=Math.Max(Written+1,(ulong)now.ToUnixTimeSeconds()),Changed=(ulong)now.ToFileTime()};
}

/// <summary>A screen size on trial. Only the first of yes, no and the clock decides.</summary>
internal sealed class ScreenTrial
{
    int ended;
    internal bool End()=>System.Threading.Interlocked.Exchange(ref ended,1)==0;
}
/// <summary>The changes that go back by themselves, one for each screen and one for which screens are on.</summary>
internal sealed class ScreenTrials
{
    readonly System.Collections.Concurrent.ConcurrentDictionary<string,ScreenTrial> open=new();
    /// <summary>What was tried here is no longer on trial. True when it was, so its way back is up to the caller.</summary>
    internal bool End(string what)=>open.TryRemove(what,out var trial) && trial.End();
    internal ScreenTrial Start(string what,System.Action back,int ms)
    {
        End(what);
        var trial=open[what]=new ScreenTrial();
        _=System.Threading.Tasks.Task.Run(async()=>{await System.Threading.Tasks.Task.Delay(ms);if(trial.End())back();});
        return trial;
    }
}

/// <summary>Which device, network or window the person means, and where a window goes. Pure code.</summary>
internal static class SystemPick
{
    /// <param name="Form">What Windows says the device is: 1 speakers, 3 headphones, 5 headset, 9 a screen.</param>
    internal sealed record Device(string Id,string Name,int Form=-1);
    static string Plain(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    static readonly string[] Empty=["the","my","a","old","new","other","device","output","sound","audio","one","default"];

    /// <summary>One device, or all that fit equally well.</summary>
    internal static Device[] Find(string said,IReadOnlyList<Device> devices)
    {
        string q=Plain(said);
        var exact=devices.Where(d=>Plain(d.Name)==q || Plain(Regex.Replace(d.Name,@"\s*\(.*$",""))==q).ToArray();
        if(exact.Length==1)return exact;
        // The person's own words in the name count more than the sort of device.
        string[] words=q.Split(' ').Except(Empty).ToArray();
        int Score(Device d){
            string name=" "+Plain(d.Name)+" ";int score=0;
            foreach(string w in words){
                if(name.Contains(" "+w+" ") || w.Length>3 && name.Contains(w) || name.Replace(" ","").Contains(w) && w.Length>3)score+=4;
                else if(Sort(w,d))score+=3;
                else return 0;
            }
            return score;
        }
        var scored=devices.Select(d=>(d,Score(d))).Where(x=>x.Item2>0).OrderByDescending(x=>x.Item2).ToArray();
        return scored.TakeWhile(x=>x.Item2==scored[0].Item2).Select(x=>x.d).ToArray();
    }
    /// <summary>The words themselves name a sort of device, whether it is there or not.</summary>
    internal static bool NamesDevice(string said)=>Regex.IsMatch(Plain(said),"\\b(?:head ?phones?|head ?set|ear ?(?:buds?|phones?)|air ?pods?|speakers?|sound ?bar|monitor|screen|display|tv|television|hdmi|bluetooth|laptop|pc|computer)\\b");
    internal static bool SaysOutput(string said)=>Regex.IsMatch(said,"\\b(?:sound|audio) (?:output|device)\\b",RegexOptions.IgnoreCase);
    internal static bool SaysWindow(string said)=>Regex.IsMatch(said,"\\b(?:windows?|apps?|programs?)\\b",RegexOptions.IgnoreCase);
    internal static bool SaysWifi(string said)=>Regex.IsMatch(said,"\\b(?:wi[- ]?fi|wireless)\\b",RegexOptions.IgnoreCase);
    static bool Sort(string word,Device d)
    {
        string name=Plain(d.Name);
        return word switch{
            "headphone" or "headphones" or "headset" or "earbuds" or "earphones" or "earphone" or "buds" or "airpods" or "phones"=>d.Form is 3 or 5 || Regex.IsMatch(name,"head ?phone|head ?set|ear ?(?:bud|phone)|\\bbuds|air ?pods|hands free"),
            "speaker" or "speakers" or "soundbar" or "laptop" or "pc" or "computer" or "desk"=>d.Form==1 && !Regex.IsMatch(name,"head ?phone|head ?set|\\bbuds|air ?pods") || Regex.IsMatch(name,"speaker|sound ?bar"),
            "monitor" or "screen" or "display" or "tv" or "television" or "hdmi"=>d.Form is 9 or 8 || Regex.IsMatch(name,"hdmi|display|monitor|\\btv\\b"),
            "webcam" or "camera"=>Regex.IsMatch(name,"cam\\b|webcam|camera|brio|c9\\d\\d"),
            _=>false};
    }
    internal static string Names(IEnumerable<string> names)
    {
        var all=names.ToArray();
        return all.Length switch{0=>"none",1=>all[0],_=>string.Join(", ",all[..^1])+" and "+all[^1]};
    }
    internal static string? Network(string said,IReadOnlyList<string> saved)
    {
        static string Tight(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]","");
        string q=Tight(said);
        var hits=saved.Where(s=>Tight(s)==q).ToArray();
        if(hits.Length==0 && q.Length>=4)hits=saved.Where(s=>Tight(s).Contains(q)).ToArray();
        return hits.Length==1?hits[0]:null;
    }

    /// <summary>A half or a quarter of the space that the taskbar leaves free.</summary>
    internal static System.Drawing.Rectangle Spot(System.Drawing.Rectangle work,string at,System.Drawing.Size now)
    {
        int w=work.Width/2,h=work.Height/2;
        if(at=="center"){
            int cw=Math.Min(now.Width,work.Width),ch=Math.Min(now.Height,work.Height);
            return new(work.X+(work.Width-cw)/2,work.Y+(work.Height-ch)/2,cw,ch);
        }
        bool left=at.EndsWith("left",StringComparison.Ordinal),right=at.EndsWith("right",StringComparison.Ordinal),top=at.StartsWith("top",StringComparison.Ordinal),bottom=at.StartsWith("bottom",StringComparison.Ordinal);
        return new(work.X+(right?w:0),work.Y+(bottom?h:0),left?w:right?work.Width-w:work.Width,top?h:bottom?work.Height-h:work.Height);
    }
    /// <summary>The seen frame against the wanted one. An app can refuse to get smaller, but its corner still has to be right.</summary>
    internal static (bool Moved,bool Fits) Placed(System.Drawing.Rectangle want,System.Drawing.Rectangle got,System.Drawing.Rectangle work)
    {
        bool near(int a,int b)=>Math.Abs(a-b)<=14;
        bool fits=near(want.X,got.X) && near(want.Y,got.Y) && near(want.Width,got.Width) && near(want.Height,got.Height);
        return (fits || (near(want.X,got.X) || near(want.Right,got.Right)) && (near(want.Y,got.Y) || near(want.Bottom,got.Bottom)),fits);
    }

    /// <summary>The desktops as Windows lists them: sixteen bytes for each. Zero when it lists none.</summary>
    internal static (int At,int Count) Desktop(byte[]? all,byte[]? now)
    {
        if(all==null || all.Length<16 || all.Length%16!=0)return (1,1);
        int count=all.Length/16;
        if(now is not {Length:16})return (0,count);
        for(int i=0;i<count;i++)if(all.AsSpan(i*16,16).SequenceEqual(now))return (i+1,count);
        return (0,count);
    }
}
