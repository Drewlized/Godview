using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum WaitingState{Waiting,Ringing,Asking}
internal enum WaitingStep{None,Ring,Run,Missed}

/// <summary>One request that waits for its time. Text is the person's own words.</summary>
internal sealed record WaitingItem(Guid Id,DelayKind Kind,string Text,DateTimeOffset Made,DateTimeOffset Due)
{
    internal WaitingState State{get;set;}
    internal string Question{get;set;}="";
    internal DateTimeOffset Since{get;set;}
    internal int Sounds{get;set;}
    internal string Title=>Kind switch{
        DelayKind.Timer=>Text==""?"Timer":Text=="Alarm"?Text:"Timer: "+Text,
        DelayKind.Reminder=>Text==""?"Reminder":"Reminder: "+Text,
        _=>Capital(Text)};
    static string Capital(string s)=>s.Length>0?char.ToUpperInvariant(s[0])+s[1..]:s;
}

/// <summary>What waits, in memory. Pure code: the clock comes from outside, and nothing runs here.</summary>
internal sealed class WaitingList
{
    internal const int Most=10;
    // A PC that slept, or a long task, can make an action late. After this it is reported, not done.
    internal static readonly TimeSpan Late=TimeSpan.FromMinutes(5),AskFor=TimeSpan.FromMinutes(10),JustNow=TimeSpan.FromMinutes(2);
    readonly List<WaitingItem> items=new();
    internal IReadOnlyList<WaitingItem> Items=>items.OrderBy(i=>i.State==WaitingState.Waiting).ThenBy(i=>i.Due).ToArray();
    internal bool Any=>items.Count>0;
    internal bool Full=>items.Count>=Most;
    internal bool Has(WaitingItem item)=>items.Contains(item);
    internal WaitingItem Add(DelayRequest request,DateTimeOffset now){var item=new WaitingItem(Guid.NewGuid(),request.Kind,request.Text,now,request.Due);items.Add(item);return item;}
    internal void Load(IEnumerable<WaitingItem> saved){foreach(var item in saved.Take(Most))if(!items.Any(i=>i.Id==item.Id))items.Add(item);}
    internal bool Remove(WaitingItem item)=>items.Remove(item);

    /// <summary>What this item needs now. An action waits while the app or the person's voice is busy.</summary>
    internal static WaitingStep Next(WaitingItem item,DateTimeOffset now,bool free)
    {
        if(item.State==WaitingState.Asking)return now-item.Since>AskFor?WaitingStep.Missed:WaitingStep.None;
        if(item.State==WaitingState.Ringing || now<item.Due)return WaitingStep.None;
        if(item.Kind is not (DelayKind.Action or DelayKind.SoundBack or DelayKind.QuietBack))return WaitingStep.Ring;
        // After "mute for an hour" the sound comes back late rather than never.
        return now-item.Due>Late && item.Kind is not (DelayKind.SoundBack or DelayKind.QuietBack)?WaitingStep.Missed:free?WaitingStep.Run:WaitingStep.None;
    }

    /// <summary>
    /// A bare "stop" or "cancel that". It silences what rings or asks. Otherwise it drops the request made in the
    /// last two minutes, and "stop" also drops every waiting action. An older timer or reminder needs its name,
    /// so that ending a conversation does not lose it. So does the end of "mute for an hour": without it the PC stays silent.
    /// </summary>
    internal WaitingItem[] Stop(bool everyAction,DateTimeOffset now)
    {
        var gone=items.Where(i=>i.State!=WaitingState.Waiting).ToArray();
        if(gone.Length==0){
            var newest=items.Where(i=>now-i.Made<=JustNow).MaxBy(i=>i.Made);
            gone=items.Where(i=>i==newest || everyAction && i.Kind==DelayKind.Action).ToArray();
            if(gone.Length==0 && !everyAction && items.Count==1 && items[0].Kind is not (DelayKind.SoundBack or DelayKind.QuietBack))gone=items.ToArray();
        }
        foreach(var item in gone)items.Remove(item);
        return gone;
    }
    /// <summary>A later "mute" or "unmute" is the last word. The sound of an earlier "mute for an hour" must not come back into it.</summary>
    internal bool DropSoundBack()=>items.RemoveAll(i=>i.Kind==DelayKind.SoundBack)>0;
    /// <summary>The same for Do Not Disturb.</summary>
    internal bool DropQuietBack()=>items.RemoveAll(i=>i.Kind==DelayKind.QuietBack)>0;
    /// <summary>The items a "cancel the … timer" can mean.</summary>
    internal WaitingItem[] Named(DelayCommand command,DateTimeOffset now=default,TimeZoneInfo? zone=null)
    {
        DateTime Due(WaitingItem i)=>TimeZoneInfo.ConvertTime(i.Due,zone ?? TimeZoneInfo.Local).DateTime;
        var today=TimeZoneInfo.ConvertTime(now,zone ?? TimeZoneInfo.Local).Date;
        var kind=items.Where(i=>(command.Kind==null || i.Kind==command.Kind) && (command.Day switch{""=>true,"today" or "tonight"=>Due(i).Date==today,"tomorrow"=>Due(i).Date==today.AddDays(1),
            var d=>Due(i).DayOfWeek.ToString().Equals(d,StringComparison.OrdinalIgnoreCase)})).ToArray();
        if(command.Newest)return kind.OrderByDescending(i=>i.Made).Take(1).ToArray();
        string[] words=Words(command.Name);
        if(words.Length==0)return kind;
        var named=kind.Where(i=>{var own=Words(i.Text+" "+(i.Due-i.Made).TotalMinutes.ToString("0",CultureInfo.InvariantCulture)+" "+(i.Due-i.Made).TotalHours.ToString("0",CultureInfo.InvariantCulture));return words.All(own.Contains);}).ToArray();
        if(named.Length>0)return named;
        // "The alarm for seven", "for 6:30 am", "for four hundred am".
        var m=Regex.Match(string.Join(" ",words),@"^(?<h>\d{1,2})(?: (?<m>\d\d)| hundred)?(?: o ?clock)?(?: ?(?<ap>[ap]) ?m)?$");
        if(!m.Success)return named;
        int hour=int.Parse(m.Groups["h"].Value,CultureInfo.InvariantCulture),minute=m.Groups["m"].Success?int.Parse(m.Groups["m"].Value,CultureInfo.InvariantCulture):0;
        return kind.Where(i=>Due(i) is var at && at.Minute==minute && (m.Groups["ap"].Value switch{"a"=>at.Hour==hour%12,"p"=>at.Hour==hour%12+12,_=>at.Hour%12==hour%12})).ToArray();
    }
    static string[] Words(string s)=>Regex.Replace(s.ToLowerInvariant().Replace("'","").Replace("’",""),@"[^\p{L}\p{N}]+"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries)
        .Where(w=>w is not ("the" or "a" or "an" or "my" or "to" or "minute" or "minutes" or "hour" or "hours"))
        .Select(w=>Array.IndexOf(["zero","one","two","three","four","five","six","seven","eight","nine","ten"],w) is >0 and int n?n.ToString(CultureInfo.InvariantCulture):w switch{"fifteen"=>"15","twenty"=>"20","thirty"=>"30",_=>w}).ToArray();

    internal static string Left(TimeSpan t)
    {
        if(t<TimeSpan.Zero)t=TimeSpan.Zero;
        long s=(long)Math.Ceiling(t.TotalSeconds);
        return s<60?$"{s} s":s<600?$"{s/60}:{s%60:00}":s<3600?$"{(s+59)/60} min":s<86400?$"{s/3600} h {s%3600/60} min":$"{s/86400} d {s%86400/3600} h";
    }
    /// <summary>The same for a sentence: "1 hour 20 minutes".</summary>
    internal static string Long(TimeSpan t)
    {
        long s=(long)Math.Round(t.TotalSeconds);
        string Part(long n,string unit)=>n==0?"":$"{n} {unit}{(n==1?"":"s")}";
        var parts=new[]{Part(s/86400,"day"),Part(s%86400/3600,"hour"),Part(s%3600/60,"minute"),Part(s%60,"second")}.Where(p=>p!="").Take(2).ToArray();
        return parts.Length==0?"a moment":string.Join(" ",parts);
    }
    internal static string Clock(DateTimeOffset due,DateTimeOffset now,TimeZoneInfo zone,CultureInfo culture)
    {
        var at=TimeZoneInfo.ConvertTime(due,zone);int days=(at.Date-TimeZoneInfo.ConvertTime(now,zone).Date).Days;
        return (days==0?"":days==1?"tomorrow ":days==-1?"yesterday ":at.ToString("ddd d MMM ",culture))+"at "+at.ToString("t",culture);
    }
    internal string Text(DateTimeOffset now,TimeZoneInfo zone,CultureInfo culture)=>items.Count==0?"Nothing is waiting.":
        string.Join("\n",Items.Select(i=>$"“{i.Title}” "+(i.State switch{WaitingState.Ringing=>"is due now",WaitingState.Asking=>"waits for your yes",_=>Clock(i.Due,now,zone,culture)+", in "+Left(i.Due-now)})+"."));
}

/// <summary>Optional storage. The file itself is the setting: without it, nothing outlives the app. Turning it off deletes it.</summary>
internal sealed class WaitingStore(string path,Func<byte[],byte[]> protect,Func<byte[],byte[]> unprotect)
{
    sealed record Saved(int Version,WaitingItem[] Items);
    const int MaxBytes=256*1024;
    internal bool Enabled=>File.Exists(path);
    internal void TurnOn(IEnumerable<WaitingItem> items){Directory.CreateDirectory(Path.GetDirectoryName(path)!);Write(items);}
    internal void TurnOff()=>File.Delete(path);
    internal void Save(IEnumerable<WaitingItem> items){if(Enabled)Write(items);}
    void Write(IEnumerable<WaitingItem> items)
    {
        // An action that was asking had not been approved. It is not kept. A reminder with a password or a code in it stays in memory only.
        var data=protect(JsonSerializer.SerializeToUtf8Bytes(new Saved(1,items.Where(i=>i.State!=WaitingState.Asking && Kept(i)).ToArray())));
        string temp=path+".tmp";
        try{File.WriteAllBytes(temp,data);File.Move(temp,path,true);}
        finally{File.Delete(temp);}
    }
    internal static bool Kept(WaitingItem item)=>SecretRule.MayKeep(item.Text);
    internal WaitingItem[] Load()
    {
        if(!Enabled)return [];
        if(new FileInfo(path).Length>MaxBytes)throw new InvalidDataException("The waiting list is too large.");
        var saved=JsonSerializer.Deserialize<Saved>(unprotect(File.ReadAllBytes(path)));
        if(saved?.Version!=1 || saved.Items==null || saved.Items.Any(i=>i==null || i.Text==null || i.Text.Length>240 || !Enum.IsDefined(i.Kind) || i.Due-i.Made>DelayRequest.Longest+TimeSpan.FromMinutes(1)))
            throw new InvalidDataException("The waiting list is not readable.");
        // An earlier version kept everything.
        return saved.Items.Where(Kept).ToArray();
    }
}
