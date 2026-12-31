using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

/// <summary>Cities, countries and time zone names a person says, and the zone Windows knows them by.</summary>
internal static class QuickPlaces
{
    // The name shown is the one said, with capitals. "a=B" shows B when a was said.
    const string List=
        "Europe/London:london,england,uk=the UK,the uk=the UK,united kingdom=the UK,great britain,britain,scotland,wales,edinburgh,glasgow,manchester,liverpool,birmingham england=Birmingham,cardiff,belfast,northern ireland|"+
        "Europe/Dublin:dublin,ireland|Europe/Lisbon:lisbon,portugal,porto|Atlantic/Reykjavik:iceland,reykjavik|"+
        "Europe/Paris:paris,france,nice,lyon,marseille,monaco|Europe/Madrid:madrid,spain,barcelona,seville,valencia,ibiza|Atlantic/Canary:canary islands=the Canary Islands,tenerife|"+
        "Europe/Berlin:berlin,germany,munich,hamburg,frankfurt,cologne|Europe/Rome:rome,italy,milan,venice,florence,naples,vatican city|Europe/Amsterdam:amsterdam,netherlands=the Netherlands,holland,rotterdam|"+
        "Europe/Brussels:brussels,belgium|Europe/Luxembourg:luxembourg|Europe/Zurich:zurich,switzerland,geneva|Europe/Vienna:vienna,austria,salzburg|Europe/Prague:prague,czech republic=the Czech Republic,czechia|"+
        "Europe/Warsaw:warsaw,poland,krakow|Europe/Budapest:budapest,hungary|Europe/Bratislava:bratislava,slovakia|Europe/Ljubljana:ljubljana,slovenia|Europe/Zagreb:zagreb,croatia,dubrovnik|Europe/Belgrade:belgrade,serbia|"+
        "Europe/Sarajevo:sarajevo,bosnia|Europe/Tirane:tirana,albania|Europe/Copenhagen:copenhagen,denmark|Europe/Oslo:oslo,norway|Europe/Stockholm:stockholm,sweden,gothenburg|Europe/Helsinki:helsinki,finland|Europe/Malta:malta|"+
        "Europe/Athens:athens,greece,crete,santorini|Asia/Nicosia:cyprus|Europe/Bucharest:bucharest,romania|Europe/Sofia:sofia,bulgaria|Europe/Kyiv:kyiv,kiev,ukraine|Europe/Vilnius:vilnius,lithuania|Europe/Riga:riga,latvia|Europe/Tallinn:tallinn,estonia|"+
        "Europe/Istanbul:istanbul,turkey,ankara,antalya|Europe/Moscow:moscow,saint petersburg|Europe/Minsk:minsk,belarus|"+
        "Asia/Jerusalem:jerusalem,israel,tel aviv|Asia/Beirut:beirut,lebanon|Asia/Amman:amman,jordan|Asia/Baghdad:baghdad,iraq|Asia/Riyadh:riyadh,saudi arabia,jeddah,mecca|Asia/Kuwait:kuwait|Asia/Qatar:qatar,doha|Asia/Bahrain:bahrain|"+
        "Asia/Dubai:dubai,abu dhabi,uae=the UAE,the uae=the UAE,united arab emirates=the UAE|Asia/Muscat:oman,muscat|Asia/Tehran:tehran,iran|Asia/Baku:baku,azerbaijan|Asia/Tbilisi:tbilisi,georgia the country=Georgia|Asia/Yerevan:yerevan,armenia|"+
        "Asia/Kabul:kabul,afghanistan|Asia/Karachi:karachi,pakistan,lahore,islamabad|Asia/Kolkata:india,mumbai,delhi,new delhi,bangalore,kolkata,chennai,hyderabad,goa|Asia/Colombo:sri lanka,colombo|Asia/Kathmandu:nepal,kathmandu|"+
        "Asia/Dhaka:bangladesh,dhaka|Asia/Tashkent:uzbekistan,tashkent|Asia/Almaty:almaty|Asia/Yangon:myanmar,yangon|Asia/Bangkok:bangkok,thailand,phuket,chiang mai|Asia/Ho_Chi_Minh:vietnam,hanoi,ho chi minh city,saigon|Asia/Phnom_Penh:cambodia,phnom penh|"+
        "Asia/Jakarta:jakarta|Asia/Makassar:bali|Asia/Singapore:singapore|Asia/Kuala_Lumpur:malaysia,kuala lumpur|Asia/Manila:philippines=the Philippines,the philippines=the Philippines,manila|Asia/Hong_Kong:hong kong|Asia/Macau:macau|"+
        "Asia/Shanghai:china,beijing,shanghai,shenzhen,guangzhou|Asia/Taipei:taiwan,taipei|Asia/Seoul:seoul,south korea,korea,busan|Asia/Pyongyang:north korea|Asia/Tokyo:tokyo,japan,osaka,kyoto,hiroshima,sapporo,okinawa|"+
        "Australia/Sydney:sydney,canberra|Australia/Melbourne:melbourne|Australia/Brisbane:brisbane,queensland,gold coast=the Gold Coast|Australia/Adelaide:adelaide|Australia/Darwin:darwin|Australia/Perth:perth|Australia/Hobart:tasmania,hobart|"+
        "Pacific/Auckland:new zealand,auckland,wellington,christchurch|Pacific/Fiji:fiji|Pacific/Honolulu:hawaii,honolulu,maui|Pacific/Guam:guam|Pacific/Tahiti:tahiti|"+
        "Africa/Cairo:cairo,egypt|Africa/Johannesburg:south africa,johannesburg,cape town,durban|Africa/Lagos:nigeria,lagos,abuja|Africa/Nairobi:kenya,nairobi|Africa/Addis_Ababa:ethiopia,addis ababa|Africa/Accra:ghana,accra|"+
        "Africa/Casablanca:morocco,casablanca,marrakesh|Africa/Algiers:algeria,algiers|Africa/Tunis:tunisia,tunis|Africa/Dar_es_Salaam:tanzania,zanzibar|Africa/Kampala:uganda,kampala|Africa/Harare:zimbabwe,harare|Africa/Dakar:senegal,dakar|"+
        "America/New_York:new york,new york city,nyc=New York,manhattan,brooklyn,boston,massachusetts,philadelphia,pennsylvania,pittsburgh,washington dc=Washington DC,washington d.c.=Washington DC,dc=Washington DC,miami,orlando,tampa,jacksonville,atlanta,georgia,charlotte,raleigh,north carolina,south carolina,virginia,west virginia,maryland,baltimore,delaware,new jersey,connecticut,rhode island,vermont,new hampshire,maine,ohio,cleveland,columbus,cincinnati,buffalo|"+
        "America/Detroit:detroit,michigan|America/Indiana/Indianapolis:indianapolis,indiana|America/Kentucky/Louisville:louisville|"+
        "America/Chicago:chicago,illinois,houston,dallas,austin,san antonio,fort worth,new orleans,louisiana,memphis,nashville,minneapolis,minnesota,milwaukee,wisconsin,st louis,st. louis,saint louis,missouri,kansas city,oklahoma,oklahoma city,tulsa,iowa,des moines,omaha,arkansas,little rock,alabama,birmingham,mississippi|"+
        "America/Denver:denver,colorado,utah,salt lake city,new mexico,albuquerque,santa fe,wyoming,montana,el paso|America/Boise:boise|America/Phoenix:phoenix,arizona,tucson,scottsdale|"+
        "America/Los_Angeles:los angeles,la=Los Angeles,l.a.=Los Angeles,california,san francisco,san diego,san jose california=San Jose,sacramento,oakland,silicon valley,hollywood,las vegas,vegas,nevada,reno,seattle,washington state,portland|"+
        "America/Anchorage:alaska,anchorage|America/Puerto_Rico:puerto rico,san juan|America/Toronto:toronto,ontario,ottawa,montreal,quebec|America/Winnipeg:winnipeg,manitoba|America/Regina:saskatchewan,regina|"+
        "America/Edmonton:calgary,edmonton,alberta|America/Vancouver:vancouver,british columbia|America/Halifax:halifax,nova scotia|America/St_Johns:newfoundland|"+
        "America/Mexico_City:mexico city,guadalajara,monterrey|America/Cancun:cancun|America/Tijuana:tijuana|America/Havana:cuba,havana|America/Jamaica:jamaica,kingston|America/Nassau:bahamas=the Bahamas,the bahamas=the Bahamas|America/Santo_Domingo:dominican republic=the Dominican Republic,santo domingo|"+
        "America/Guatemala:guatemala|America/Costa_Rica:costa rica|America/Panama:panama|America/El_Salvador:el salvador|America/Tegucigalpa:honduras|America/Managua:nicaragua|America/Bogota:colombia,bogota,medellin|America/Caracas:venezuela,caracas|"+
        "America/Lima:peru,lima|America/Guayaquil:ecuador,quito|America/La_Paz:bolivia|America/Santiago:chile,santiago|America/Argentina/Buenos_Aires:argentina,buenos aires|America/Montevideo:uruguay|America/Asuncion:paraguay|America/Sao_Paulo:sao paulo,são paulo,rio de janeiro,rio,brasilia|"+
        "Etc/UTC:utc=UTC,gmt=GMT,greenwich,greenwich mean time,zulu";
    static readonly Dictionary<string,(string Zone,string Name)> Places=Read(List);
    // Said about a clock and not about a place.
    static readonly Dictionary<string,(string Zone,string Name)> Clocks=Read(
        "America/New_York:eastern=Eastern,east coast=the East Coast,the east coast=the East Coast,est=Eastern,edt=Eastern,et=Eastern|America/Chicago:central=Central,cst=Central,cdt=Central,ct=Central|"+
        "America/Denver:mountain=Mountain,mst=Mountain,mdt=Mountain|America/Los_Angeles:pacific=Pacific,west coast=the West Coast,the west coast=the West Coast,pacific coast=the Pacific Coast,the pacific coast=the Pacific Coast,pst=Pacific,pdt=Pacific,pt=Pacific|Europe/Paris:cet=Central European,cest=Central European,central european=Central European|Asia/Tokyo:jst=Japan|Asia/Kolkata:ist=India");
    // One country, several clocks. Two well-known cities answer it.
    static readonly Dictionary<string,(string Name,string[] Cities)> Wide=new(){
        ["usa"]=("The US",["new york","los angeles"]),["us"]=("The US",["new york","los angeles"]),["united states"]=("The US",["new york","los angeles"]),["america"]=("The US",["new york","los angeles"]),
        ["canada"]=("Canada",["toronto","vancouver"]),["australia"]=("Australia",["sydney","perth"]),["russia"]=("Russia",["moscow"]),["brazil"]=("Brazil",["sao paulo"]),["mexico"]=("Mexico",["mexico city"]),
        ["indonesia"]=("Indonesia",["jakarta","bali"]),["texas"]=("Texas",["dallas"]),["florida"]=("Florida",["miami"]),["tennessee"]=("Tennessee",["nashville"]),["kentucky"]=("Kentucky",["louisville"]),["kansas"]=("Kansas",["kansas city"]),
        ["nebraska"]=("Nebraska",["omaha"]),["idaho"]=("Idaho",["boise"]),["oregon"]=("Oregon",["portland"]),["kazakhstan"]=("Kazakhstan",["almaty"])};

    static Dictionary<string,(string,string)> Read(string list)
    {
        var d=new Dictionary<string,(string,string)>();
        foreach(string row in list.Split('|')){
            int c=row.IndexOf(':');
            foreach(string name in row[(c+1)..].Split(',')){var p=name.Split('=');d.Add(p[0],(row[..c],p.Length>1?p[1]:Capitals(p[0])));}
        }
        return d;
    }
    static string Capitals(string s)=>string.Join(" ",s.Split(' ').Select((w,i)=>i>0 && w is "de" or "the" or "of"?w:char.ToUpperInvariant(w[0])+w[1..]));
    static string Key(string s)
    {
        s=s.Trim().ToLowerInvariant();
        if(s.EndsWith(" time zone",StringComparison.Ordinal))s=s[..^5];
        foreach(string end in new[]{" time"," standard time"," daylight time"})if(s.EndsWith(end,StringComparison.Ordinal) && Clocks.ContainsKey(s[..^end.Length]))return s[..^end.Length];
        if(s.EndsWith(" time",StringComparison.Ordinal))s=s[..^5];
        if(s.StartsWith("the ",StringComparison.Ordinal) && !Places.ContainsKey(s) && !Clocks.ContainsKey(s))s=s[4..];
        return s;
    }
    /// <summary>The zones for a place, or empty when it isn't known. Clock is true for "Eastern" and its like.</summary>
    internal static (string Name,string Zone)[] Find(string said,out string? country,out bool clock)
    {
        country=null;clock=false;string key=Key(said);
        if(key is "u.s" or "u.s." or "u.s.a" or "the us" or "states")key="us";
        if(Clocks.TryGetValue(key,out var c)){clock=true;return [(c.Name,c.Zone)];}
        if(Places.TryGetValue(key,out var p))return [(p.Name,p.Zone)];
        // "Paris, France", "Austin Texas". The second place must fit the first: "Paris Texas" isn't in France.
        foreach(var (city,area) in Split(key))if(Fits(Places[city].Zone,area))return [(Places[city].Name,Places[city].Zone)];
        if(Wide.TryGetValue(key,out var wide)){country=wide.Name;return wide.Cities.Select(x=>(Places[x].Name,Places[x].Zone)).ToArray();}
        return [];
    }
    /// <summary>A place on the list, also with a second place that says which one: "Paris Texas".</summary>
    internal static bool Known(string said)
    {
        string key=Key(said);
        return Places.ContainsKey(key) || Wide.ContainsKey(key) || Split(key).Any(x=>Areas(x.Area).Length>0);
    }
    static IEnumerable<(string City,string Area)> Split(string key)
    {
        int cut=key.IndexOf(',');
        if(cut>0){string city=key[..cut].Trim();if(Places.ContainsKey(city))yield return (city,key[(cut+1)..].Trim());yield break;}
        foreach(string whole in Places.Keys)if(key.StartsWith(whole+" ",StringComparison.Ordinal))yield return (whole,key[(whole.Length+1)..]);
    }
    const string E="America/New_York",C="America/Chicago",M="America/Denver",W="America/Los_Angeles";
    static readonly string[] America=[E,C,M,W,"America/Detroit","America/Indiana/Indianapolis","America/Kentucky/Louisville","America/Boise","America/Phoenix","America/Anchorage","Pacific/Honolulu","America/Puerto_Rico"];
    // Countries and states with more than one clock on the list.
    static readonly Dictionary<string,string[]> Several=new(){
        ["usa"]=America,["us"]=America,["united states"]=America,["america"]=America,
        ["canada"]=["America/Toronto","America/Winnipeg","America/Regina","America/Edmonton","America/Vancouver","America/Halifax","America/St_Johns"],
        ["australia"]=["Australia/Sydney","Australia/Melbourne","Australia/Brisbane","Australia/Adelaide","Australia/Darwin","Australia/Perth","Australia/Hobart"],
        ["mexico"]=["America/Mexico_City","America/Cancun","America/Tijuana"],["indonesia"]=["Asia/Jakarta","Asia/Makassar"],["spain"]=["Europe/Madrid","Atlantic/Canary"],
        ["china"]=["Asia/Shanghai","Asia/Hong_Kong","Asia/Macau"],["ireland"]=["Europe/Dublin","Europe/London"],
        ["texas"]=[C,M],["florida"]=[E,C],["tennessee"]=[C,E],["kentucky"]=["America/Kentucky/Louisville",E,C],["indiana"]=["America/Indiana/Indianapolis",C],["michigan"]=["America/Detroit"],
        ["kansas"]=[C,M],["nebraska"]=[C,M],["idaho"]=["America/Boise",W],["oregon"]=[W,"America/Boise"]};
    // "Orlando FL".
    static readonly Dictionary<string,string[]> States=new[]{
        (E,"ct dc de ga ma md me nc nh nj ny oh pa ri sc va vt wv"),(C,"al ar ia il la mn mo ms nd ok sd wi"),(M,"co mt nm ut wy"),(W,"ca nv wa washington"),("America/Phoenix","az"),("America/Anchorage","ak"),("Pacific/Honolulu","hi"),("Europe/London","uk")}
        .SelectMany(x=>x.Item2.Split(' ').Select(s=>(s,new[]{x.Item1}))).Concat(new[]{("tx","texas"),("fl","florida"),("tn","tennessee"),("ky","kentucky"),("in","indiana"),("mi","michigan"),("ks","kansas"),("ne","nebraska"),("id","idaho"),("or","oregon")}.Select(x=>(x.Item1,Several[x.Item2])))
        .ToDictionary(x=>x.Item1,x=>x.Item2);
    static string[] Areas(string s)
    {
        s=Key(s);
        return Several.TryGetValue(s,out var many)?many:States.TryGetValue(s,out many)?many:Places.TryGetValue(s,out var one)?[one.Zone]:Wide.TryGetValue(s,out var wide)?wide.Cities.Select(x=>Places[x].Zone).ToArray():[];
    }
    // Every further place must fit: "Portland, Oregon, USA".
    static bool Fits(string zone,string area)=>area.Split(',').All(a=>Areas(a.Trim()).Contains(zone));
    internal static TimeZoneInfo? Zone(string id){try{return TimeZoneInfo.FindSystemTimeZoneById(id);}catch(Exception e) when(e is TimeZoneNotFoundException or InvalidTimeZoneException){return null;}}
    internal static IEnumerable<string> Ids=>Places.Values.Concat(Clocks.Values).Select(x=>x.Zone).Distinct();
}
