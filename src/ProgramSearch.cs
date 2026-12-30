using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>"Search for mouse" in the program in front instead of on the web. Place: "plain", "here" or "settings".</summary>
internal sealed record ProgramSearch(string Text,string Place)
{
    const string Here=@"(?:(?:right )?(?:in )?here|(?:in|on|inside|within) (?:this|the current) (?:app|application|program|window)|in (?:the )?(?:windows )?(?<s>settings)(?: app)?)";
    const string Within=@"(?:(?:in )?here|(?:in )?(?:this|the current) (?:app|application|program|window)|(?:in )?(?:the )?(?:windows )?(?<s>settings)(?: app)?)";
    internal static ProgramSearch? Read(string q)
    {
        if(q.Length>220 || Intent.IsDiscussion(q) || WindowsControl.OnlyAsks(q))return null;
        string said=Actions.WithoutPlease(Actions.CommandText(q).TrimEnd(' ','.','!'));
        var m=Regex.Match(said,"(?i)^search "+Within+" for (?<t>.+)$");
        if(!m.Success)m=Regex.Match(said,"(?i)^(?:search for|search|look for|look up|find) (?<t>.+?) "+Here+"$");
        string place=m.Groups["s"].Success?"settings":"here";
        if(!m.Success){m=Regex.Match(said,"(?i)^search for (?<t>.+)$");place="plain";}
        if(!m.Success)return null;
        string raw=m.Groups["t"].Value.Trim(),text=SpokenRepair.Unquote(raw);
        if(text.Length is <1 or >160 || Regex.IsMatch(text,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]") || PrivateText.Details(text))return null;
        if(text!=raw)return new(text,place);
        if(Regex.IsMatch(text,@"(?i)^(?:it|this|that|these|those|them|something|anything)$|^for |\b(?:and|then) (?:then |click|open|press|send|submit|play|select|choose|type|turn|change|delete)|\b(?:online|on (?:the )?(?:web|internet)|(?:on|in|with|using) (?:google|bing|youtube|wikipedia|github|amazon|spotify|chrome|edge|firefox|brave|the browser|my browser))\b|\b(?:in|on) (?:my |the |this )?(?:files?|folders?|documents|downloads|desktop|pictures|computer|pc|laptop|drive|page|site|website|tab)$"))return null;
        return new(text,place);
    }
    /// <summary>Whether these words mean the program in front. A plain search stays on the web everywhere but in Windows Settings.</summary>
    internal bool Means(bool windowsSettings,string title)=>windowsSettings || Place=="here" || Place=="settings" && Regex.IsMatch(title,@"(?i)\bsettings\b");
    /// <summary>A search field by its own name. A page address, a replacement or a secret is not one.</summary>
    internal static bool Field(string name,string help,string id)
    {
        string said=name.Trim().Length>0?name:help+" "+id;
        return Regex.IsMatch(said,@"(?i)\b(?:search|find|filter|buscar|rechercher|suchen|suche|pesquisar|cerca)\b|search(?:box|field|input|text|bar)|検索|搜索|검색") &&
            !Regex.IsMatch(said,@"(?i)\b(?:address|url|replace|command)\b") && !PhraseGuard.Secret(name,help,id);
    }
    /// <summary>Windows Settings keeps its own search field beside the one of a page, such as the list of installed apps.</summary>
    internal static bool SettingsField(string name)=>Regex.IsMatch(name,@"(?i)\bfind a setting\b");
    /// <summary>"Go back" as the whole request.</summary>
    internal static bool Back(string q)=>!Intent.IsDiscussion(q) && !WindowsControl.OnlyAsks(q) &&
        Regex.IsMatch(WindowsSettings.RequestWords(q),"^(?:go back|take me back|go back (?:one|a) (?:page|screen|step)|(?:go )?(?:back )?to the previous (?:page|screen))$");
    /// <summary>A program's own Back button, perhaps with its shortcut: "Back", "Back (Alt + Left Arrow)".</summary>
    internal static bool BackButton(string name)=>Regex.IsMatch(name.Trim(),@"(?i)^(?:go )?back(?: ?\(.{1,40}\))?$");
}

public static partial class Desktop
{
    static AutomationElement[] SearchFields(IntPtr h,bool settings)
    {
        var fields=Controls(AutomationElement.FromHandle(h),ControlType.Edit).Where(e=>{
            var c=e.Current;
            return ProgramSearch.Field(c.Name??"",c.HelpText??"",c.AutomationId??"") && UsableText(e) && InWindow(h,e);
        }).ToArray();
        return settings && fields.Length>1 && fields.Where(e=>ProgramSearch.SettingsField(e.Current.Name??"")).ToArray() is {Length:1} own?own:fields;
    }
    /// <summary>Null when these words don't mean this program. Otherwise the text is in its one search field, or why not.</summary>
    internal static string? SearchProgram(IntPtr h,ProgramSearch search,CancellationToken token,Action guard)
    {
        if(h==0 || Browser(h))return null;
        // A web search works from everywhere, also with a protected program in front.
        bool settings=InSettings(h);
        if(!search.Means(settings,Name(h)))return null;
        if(ProcessName(Check(h)) is "explorer" or "searchhost" or "searchapp" or "startmenuexperiencehost")return null;
        BrowserFocus(h,token);
        var idle=Measure();
        var fields=SearchFields(h,settings);
        if(fields.Length==0)return search.Place=="plain"?null:"I see no search field in this program.";
        if(fields.Length>1)return "I see "+fields.Length+" search fields here. Click the one you mean, then say “type” and the words.";
        var box=fields[0];
        guard();token.ThrowIfCancellationRequested();RequireFocus(h);idle.RequireUnchanged();
        box.SetFocus();
        for(int i=0;i<16 && !ExactFocus(box);i++)if(token.WaitHandle.WaitOne(40))token.ThrowIfCancellationRequested();
        if(!ExactFocus(box))return "I couldn’t put the cursor in the search field, so I typed nothing.";
        var again=SearchFields(h,settings);
        if(again.Length!=1 || !Automation.Compare(again[0],box))throw Error("The search field changed. I typed nothing.");
        guard();token.ThrowIfCancellationRequested();RequireFocus(h);idle.RequireUnchanged();
        if(!ExactFocus(box) || box.Current.IsPassword)throw Error("Focus changed before typing.");
        // Real typing: a search field can ignore text that a program sets. An earlier search is replaced.
        var keys=new List<Input>();
        if(Val(box).Length>0)keys.AddRange([Key(17),Key(65),Key(65,2),Key(17,2)]);
        foreach(char ch in search.Text){keys.Add(Key(0,4,ch));keys.Add(Key(0,6,ch));}
        Send(keys.ToArray());
        for(int i=0;i<20;i++){
            if(token.WaitHandle.WaitOne(40))token.ThrowIfCancellationRequested();
            try{if(Val(box)==search.Text)return "“"+search.Text+"” is in the search field here. If nothing shows up, say “press enter”.";}
            catch(ElementNotAvailableException){break;}
        }
        return "I typed “"+search.Text+"” in the search field, but couldn’t read it back.";
    }
    /// <summary>Presses the one Back button of a program that isn't a browser. Null when it has none, or more than one.</summary>
    internal static string? BackInProgram(IntPtr h,CancellationToken token,Action guard)
    {
        if(h==0 || Browser(h))return null;
        Check(h);BrowserFocus(h,token);
        var idle=Measure();
        AutomationElement[] Buttons()=>Controls(AutomationElement.FromHandle(h),ControlType.Button).Where(b=>!b.Current.IsOffscreen && ProgramSearch.BackButton(b.Current.Name??"") && InWindow(h,b)).ToArray();
        var found=Buttons();
        if(found.Length!=1)return null;
        if(!found[0].Current.IsEnabled)return "There’s nothing to go back to here.";
        if(!found[0].TryGetCurrentPattern(InvokePattern.Pattern,out var press))return null;
        guard();token.ThrowIfCancellationRequested();RequireFocus(h);idle.RequireUnchanged();
        var now=Buttons();
        if(now.Length!=1 || !Automation.Compare(now[0],found[0]) || !now[0].Current.IsEnabled)throw Error("The Back button changed. I pressed nothing.");
        RequireFocus(h);((InvokePattern)press).Invoke();
        return "Pressed Back.";
    }
}
public partial class Popup
{
    async Task<string?> SearchProgramTurn(string q,IntPtr target,CancellationToken token)
    {
        if(target==0 || Navigate.IsChecked!=true)return null;
        if(ProgramSearch.Back(q)){
            await TaskCheckpoint(token);
            return await Task.Run(()=>Desktop.BackInProgram(target,token,RequireReadyToDispatch),token);
        }
        if(ProgramSearch.Read(q) is not {} search || search.Place=="plain" && FileRequest.Read(q,false,DateTime.Now)!=null)return null;
        await TaskCheckpoint(token);
        return await Task.Run(()=>Desktop.SearchProgram(target,search,token,RequireReadyToDispatch),token);
    }
}
