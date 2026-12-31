using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>The settings that are not on the panel, and "undo that" for every setting, however it was changed.</summary>
public partial class Popup
{
    // Everything that words can change. The panel shows only its own rows.
    // A line that leads to a page can have the name of the setting on it, such as Orb.
    SettingRow[] OwnRows()=>[..PanelPages().SelectMany(p=>p.Shown).Where(r=>r is not PageRow).DistinctBy(r=>r.Name),..SettingWays.More(ReadMore,SetMore)];

    double barScale=1; // 1 is the bar as it always was.
    object ReadMore(string name)=>name switch{
        "Stay quiet during calls"=>quietCalls,
        "Stay quiet in full screen"=>quietScreens,
        "Do less on battery"=>saveBattery,
        "Particles"=>Spark.IsChecked==true,
        "Orb glow"=>Edge.IsChecked==true,
        SettingWays.ColorRow=>SettingWays.Colors[Math.Clamp(theme,0,SettingWays.Colors.Length-1)],
        SettingWays.ThemeRow=>SettingWays.Themes[Math.Clamp(skin,0,SettingWays.Themes.Length-1)],
        SettingWays.ShapeRow=>SettingWays.Shapes[Math.Clamp(miniStyle,0,SettingWays.Shapes.Length-1)],
        SettingWays.AnswerColorRow=>replyChoice.Color is {Length:>0} c?char.ToUpperInvariant(c[0])+c[1..]:SettingWays.Default,
        "Bar size"=>(double)Enumerable.Range(0,SettingWays.BarScale.Length).MinBy(i=>Math.Abs(SettingWays.BarScale[i]-barScale)),
        _=>(double)Math.Round(Radius.Value)};
    void SetMore(string name,object to){
        switch(name){
            case "Stay quiet during calls":QuietCalls.IsChecked=quietCalls=(bool)to;Keep();return;
            case "Stay quiet in full screen":quietScreens=(bool)to;Keep();return;
            case "Do less on battery":SaveBattery.IsChecked=saveBattery=(bool)to;ShowPower();Keep();return;
            case "Particles":Spark.IsChecked=(bool)to;break;
            case "Orb glow":Edge.IsChecked=(bool)to;break;
            case SettingWays.ColorRow:
                theme=Array.IndexOf(SettingWays.Colors,(string)to);
                if(OrbLooks.Own(design))panelTrouble="Saved. This orb has colors of its own, so you see it with one of the older orbs.";
                break;
            case SettingWays.ThemeRow:skin=Array.IndexOf(SettingWays.Themes,(string)to);break;
            case SettingWays.ShapeRow:miniStyle=Array.IndexOf(SettingWays.Shapes,(string)to);break;
            case SettingWays.AnswerColorRow:SaveReply(replyChoice with{Color=(string)to==SettingWays.Default?"":((string)to).ToLowerInvariant()});SampleSoon();return;
            case "Bar size":barScale=SettingWays.BarScale[Math.Clamp((int)(double)to,0,SettingWays.BarScale.Length-1)];Keep();dockLast=null;PollDock();return;
            default:Radius.Value=(double)to;break;
        }
        Look();
    }

    // --- Going back
    // What every setting was when the newest request began, or right after it changed one. In memory only.
    Dictionary<string,object> seenSettings=[];
    static object? Now2(SettingRow row)=>row switch{SwitchRow s=>s.Get(),ChoiceRow c=>c.Get(),SliderRow s=>s.Get(),PicksRow p=>p.Picks.Get(),ListRow l=>l.Get(),WordsRow w=>w.Get(),_=>null};
    void SeeSettings(){
        var now=new Dictionary<string,object>();
        foreach(var row in OwnRows())if(Now2(row) is {} value)now[row.Name]=value;
        seenSettings=now;
    }
    (SettingRow Row,object Was,object Is)[] ChangedSettings()=>[..
        from row in OwnRows() where seenSettings.ContainsKey(row.Name)
        let is2=Now2(row) where is2!=null && !Equals(is2,seenSettings[row.Name]) && !(is2 is double a && Math.Abs(a-(double)seenSettings[row.Name])<1e-6)
        select (row,seenSettings[row.Name],is2)];
    async Task<string> PutBack((SettingRow Row,object Was,object Is)[] changed){
        panelTrouble="";string? asks=null;
        foreach(var (row,was,now) in changed){
            if(!Equals(Now2(row),now))continue; // Changed again since. That choice is newer.
            switch(row){
                // Where turning it on asks first, going back to "on" asks too.
                case SwitchRow s:if(was is true && s.AskOn!=null)asks=await Apply(new(s,true));else s.Set((bool)was);break;
                case ChoiceRow c:c.Set((string)was);break;
                case SliderRow s:s.Set((double)was);s.Done?.Invoke();break;
                case PicksRow p:p.Picks.Set((string)was);break;
                case ListRow l:l.Set((string)was);break;
                case WordsRow w:w.Set((string)was);w.Done();break;
            }
        }
        panel?.Refresh();
        return asks??(panelTrouble!=""?panelTrouble:"It’s back the way it was.");
    }
}
