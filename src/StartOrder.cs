using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// The order of the start. What the window needs and what doesn't need the window is made beside it. What only the first
// request needs is made right behind it, also beside it. The icon near the clock comes when the window can already be used.
public partial class Popup{
    static Lazy<System.Drawing.Icon>? ownIcon;
    // Before the window is made. Nothing here changes anything, and whoever needs one of these sooner waits for the rest of it.
    static void MakeAhead(){
        ownIcon=new(()=>System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??System.Drawing.SystemIcons.Application);
        // The first picture of any thread starts the part of Windows' drawing that all of them share.
        OnTheSide(ThreadPriority.Normal,()=>{
            var first=new System.Windows.Media.ContainerVisual();first.Children.Add(new System.Windows.Media.DrawingVisual());
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        });
        OnTheSide(ThreadPriority.Normal,
            ()=>RuntimeHelpers.RunClassConstructor(typeof(Desktop).TypeHandle),
            ()=>JsonSerializer.Deserialize<Pref>("{}"), // .NET learns the shape of the settings once.
            ()=>_=ownIcon.Value);
    }
    static void OnTheSide(ThreadPriority priority,params Action[] parts){
        var side=new Thread(()=>{
            // Each of them is only early. When one fails, the place that needs it says so.
            foreach(var part in parts)try{part();}catch(Exception e){System.Diagnostics.Trace.WriteLine("Made ahead: "+e.GetType().Name);}
        }){IsBackground=true,Name="Made ahead",Priority=priority};
        side.SetApartmentState(ApartmentState.STA);side.Start();
    }

    // The list of skills and about two thousand small text rules get ready the first time they are used, which kept the
    // window's thread busy during the first request. Reading one made-up sentence gets them ready. Nothing is done with the answers.
    // Below everything else, because the speech model is read at the same time and Godview should hear soon.
    static bool rehearsed,talksFirst;
    void RehearseSoon(){
        if(rehearsed || check || fieldMode)return;
        rehearsed=true;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,async()=>{
            // Somebody who starts by talking waits for the speech model, and their request comes after it.
            if(talksFirst || Live)try{await StartRecognizer();}catch(Exception){} // The microphone reports it.
            OnTheSide(ThreadPriority.BelowNormal,RehearseSkills,()=>Rehearse("open the garden notes"),()=>Rehearse("what time is it"));
        });
        // The floating answer has a thread of its own, and starting it takes a moment.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,()=>{
            try{if(!Dispatcher.HasShutdownStarted)floating??=NewFloating();}
            catch(InvalidOperationException e){System.Diagnostics.Trace.WriteLine("Floating reply not made ahead: "+e.GetType().Name);} // The first answer tries again.
        });
    }
    static void RehearseSkills(){
        if(!Desktop.FastDesk.SkillsOn)return;
        SkillFinder.Possible("open my history");
        SkillFinder.Possible("open the garden notes"); // No skill, so every one of them is looked at.
    }
    static void Rehearse(string words){
        var now=DateTime.Now;var utc=DateTimeOffset.UtcNow;var here=TimeZoneInfo.Local;
        Action[] rules=[
            ()=>Intent.IsDiscussion(words),()=>Actions.CommandText(words),()=>SeveralThings.Maybe(words+" and then close it"),
            ()=>OwnWords.Read(words,[]),()=>SettingWays.Read(words,[]),()=>ChangeByVoice.Read(words),
            ()=>DirectRequest.Read(words,default,now),()=>ExplorerRequest.Read(words,default,now),()=>FileRequest.Read(words,false,now),
            ()=>SystemJob.Read(words),()=>DelayRequest.Read(words,utc,here),()=>DelayRequest.MuteUntil(words,utc,here),
            ()=>TaskHistoryRules.Command(words),()=>QuickAnswer.Read(words,utc.UtcDateTime,here,System.Globalization.CultureInfo.CurrentCulture),
            ()=>QuickPage.Read(words,now),()=>PageAnswer.Read(words),()=>CreativeWords.Read(words),()=>WatchAsk.Read(words),
            ()=>OpeningRequest.Read(words),()=>ReplyChange.Read(words,false),()=>Desktop.DirectLabel(words)];
        foreach(var rule in rules)try{rule();}catch(Exception e){System.Diagnostics.Trace.WriteLine("Rehearsal: "+e.GetType().Name);}
    }

    // The icon near the clock and its menu.
    readonly List<Action<Forms.ContextMenuStrip>> trayLines=[];
    // Lines that other parts add. They wait until the menu is there.
    void TrayLine(Action<Forms.ContextMenuStrip> add){if(tray?.ContextMenuStrip is {} menu)add(menu);else trayLines.Add(add);}
    void MakeTray(){
        if(tray!=null || Dispatcher.HasShutdownStarted)return;
        var made=new Forms.NotifyIcon{Icon=ownIcon?.Value??System.Drawing.SystemIcons.Application,Text=Edition.Name,ContextMenuStrip=new Forms.ContextMenuStrip()};
        made.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)Reveal(false);};
        var menu=made.ContextMenuStrip;
        menu.Items.Add("Open menu",null,(_,_)=>Reveal(false));
        menu.Items.Add("Show small bar",null,(_,_)=>ShowBar());
        menu.Items.Add("Talk",null,(_,_)=>Reveal(true));
        menu.Items.Add("Stop",null,(_,_)=>TaskAction("--stop"));
        menu.Items.Add("Stop and hide",null,(_,_)=>TaskAction("--hide"));
        var myJobs=menu.Items.Add("My jobs",null,(_,_)=>OpenJobs());
        menu.Opening+=(_,_)=>myJobs.Visible=NewParts.Jobs || NewParts.Routines;
        menu.Items.Add("Settings",null,(_,_)=>TaskAction("--settings"));
        menu.Items.Add("Quit",null,(_,_)=>Close());
        tray=made;
        foreach(var add in trayLines)add(menu);
        trayLines.Clear();
        ShowWaitingMenu();if(watches.Count>0)ShowWatchState();
        made.Visible=true;
    }
}
