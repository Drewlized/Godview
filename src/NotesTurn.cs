using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace DrewOrbit;

/// <summary>Windows' own list of notifications. Asked only for a request, never watched, and nothing of it is kept.</summary>
internal static class WindowsNotes
{
    /// <summary>Null when Windows doesn't let programs read them.</summary>
    internal static async Task<Note[]?> Read(CancellationToken ct)
    {
        try{
            var listener=UserNotificationListener.Current;
            if(listener.GetAccessStatus()!=UserNotificationListenerAccessStatus.Allowed)return null;
            var all=await listener.GetNotificationsAsync(NotificationKinds.Toast).AsTask(ct).WaitAsync(TimeSpan.FromSeconds(4),ct);
            var notes=new List<Note>();
            foreach(var n in all){
                string app="Windows",id="",title="",body="";
                // A program that was removed still has its notification, but no name.
                try{app=n.AppInfo.DisplayInfo.DisplayName;id=n.AppInfo.AppUserModelId;}catch(Exception e)when(e is COMException or NullReferenceException or InvalidOperationException){}
                try{
                    var texts=n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(t=>t.Text??"").Where(t=>t.Trim()!="").ToArray()??[];
                    title=texts.FirstOrDefault()??"";body=string.Join(" ",texts.Skip(1));
                }catch(Exception e)when(e is COMException or NullReferenceException or InvalidOperationException){}
                notes.Add(new(n.Id,app,title,body,n.CreationTime,id));
            }
            return notes.ToArray();
        }catch(Exception e)when(e is COMException or UnauthorizedAccessException or TimeoutException or TypeLoadException or InvalidOperationException && !ct.IsCancellationRequested){return null;}
    }
    /// <summary>Takes them out of the list. The message or mail itself stays where it is.</summary>
    internal static async Task<int> Remove(IReadOnlyCollection<Note> notes,CancellationToken ct,Action guard)
    {
        foreach(var n in notes){ct.ThrowIfCancellationRequested();guard();try{UserNotificationListener.Current.RemoveNotification(n.Id);}catch(Exception e)when(e is COMException or ArgumentException){}}
        await Task.Delay(300,ct);
        var ids=notes.Select(n=>n.Id).ToHashSet();
        return await Read(ct) is {} left?notes.Count-left.Count(n=>ids.Contains(n.Id)):0;
    }
}
public static partial class Desktop
{
    /// <summary>Presses the notification itself in Windows' list, never a button on it such as "Reply" or "Accept". False when it isn't there once and clearly.</summary>
    internal static bool OpenNote(Note note,CancellationToken ct,Action guard)
    {
        if(note.Title.Trim().Length<2)return false;
        if(!NotesPanel(GetForegroundWindow()))WindowsKeys(ct,guard,0x5B,'N');
        if(!Until(()=>NotesPanel(GetForegroundWindow()),2500,ct))return false;
        nint panel=GetForegroundWindow();
        AutomationElement? Item()
        {
            try{
                var fits=Controls(AutomationElement.FromHandle(panel),ControlType.ListItem).Where(i=>{
                    // The list can put a whole program's notifications in one row. The row for this one holds no other row.
                    if(i.Current.IsOffscreen || !i.Current.IsEnabled || i.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem))!=null)return false;
                    return NotesSay.Shows(note,Controls(i,ControlType.Text).Select(t=>t.Current.Name).ToArray());
                }).Take(2).ToArray();
                return fits.Length==1 && fits[0].TryGetCurrentPattern(InvokePattern.Pattern,out _)?fits[0]:null;
            }catch(Exception e)when(e is ElementNotAvailableException or COMException){return null;}
        }
        AutomationElement? found=null;
        if(Until(()=>(found=Item())!=null,1500,ct)){
            guard();ct.ThrowIfCancellationRequested();
            if(GetForegroundWindow()!=panel)return false;
            try{((InvokePattern)found!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();return true;}catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
        }
        if(GetForegroundWindow()==panel){guard();SendEscape(ct);}
        return false;
    }
}
public partial class Popup
{
    long notesAsked=long.MinValue/2;
    bool notesJust; // The answer that is about to show is about notifications.
    // "Them" and "the last one" mean notifications only until something else was asked.
    void NotesMoveOn(){if(!notesJust)notesAsked=long.MinValue/2;notesJust=false;}
    bool NotesRecent=>Environment.TickCount64-notesAsked is >=0 and <=120_000;
    // "Clear them" is about the notifications that were just read, and not about the answer on the screen.
    bool NotesMeant(string q)=>NotesRecent && NotesRequest.Read(q,true,_=>null)!=null;
    Note? notesLast;
    const string NotesClosed="Windows doesn’t let me read your notifications, so I opened them. You can allow it in Settings, under Privacy, Notifications.";
    // Null when this is about something else.
    async Task<string?> NotesTurn(string q,IntPtr target,CancellationToken token)
    {
        bool recent=NotesRecent;
        if(NotesRequest.Read(q,recent,t=>DelayRequest.QuietUntil(t,DateTimeOffset.UtcNow,TimeZoneInfo.Local)) is not {} ask)return null;
        // "Don't" in "don't disturb me" is no refusal.
        if(ask.Kind!=NotesRequest.Do.Quiet && Intent.IsDiscussion(q))return null;
        if(ask.Kind==NotesRequest.Do.Quiet)return await QuietUntil(q,ask.Until!.Value,token);
        void Asked(Note? last=null){notesAsked=Environment.TickCount64;notesJust=true;notesLast=last;}
        // What stands in a notification stays out of the next request to a model.
        windowsPrivate=true;
        // All of them go the way that they always went: Windows' own button.
        if(ask is {Kind:NotesRequest.Do.Clear,App:""}){
            var job=new SystemJob(SystemJob.Do.Panel,"clear notifications");
            return await Everyday(q,job.Question,job.Summary,"Continue",ct=>RunSystem(job,q,target,ct),token);
        }
        // On a page, "open the notification" is the page's own.
        if(!recent && (ask.Kind is NotesRequest.Do.Open or NotesRequest.Do.ClearLast) && Desktop.Browser(target))return null;
        State(2,"Looking");
        var all=await WindowsNotes.Read(token);
        if(all==null){
            if(ask.App!="" && ask.Kind is NotesRequest.Do.Clear or NotesRequest.Do.Open)return null;
            await TaskCheckpoint(token);RequireReadyToDispatch();
            string shown=await Task.Run(()=>Desktop.Panel("notifications",token,RequireReadyToDispatch),token);
            return shown.StartsWith("Here are",StringComparison.Ordinal)?NotesClosed:shown;
        }
        var notes=NotesSay.From(all,ask.App);var now=DateTimeOffset.UtcNow;
        // "Clear my notifications from Facebook" can be about the page, and "anything from the store" about anything.
        if(notes.Length==0 && ask.App!="" && (ask.Kind is not (NotesRequest.Do.Last or NotesRequest.Do.List) || !NotesRequest.Names(q)))return null;
        // "Dismiss it" and "open it" after an answer mean the one that was read.
        var one=recent && ask.App=="" && notesLast is {} last && notes.Any(n=>n.Id==last.Id)?last:notes.FirstOrDefault();
        switch(ask.Kind){
            case NotesRequest.Do.Last:Asked(notes.FirstOrDefault());return NotesSay.Last(notes.FirstOrDefault(),now,ask.App);
            case NotesRequest.Do.List:Asked(notes.FirstOrDefault());return NotesSay.List(notes,now,ask.App);
        }
        if(one==null)return NotesSay.None(ask.App);
        if(ask.Kind==NotesRequest.Do.Open)return await Everyday(q,null,$"Open the notification from {one.App}?","Open",async ct=>{
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Opening");
            if(await Task.Run(()=>Desktop.OpenNote(one,ct,RequireReadyToDispatch),ct)){Asked();return $"Opened the notification from {one.App}.";}
            if(!System.Text.RegularExpressions.Regex.IsMatch(one.AppId,@"^[\w.{}\\ !-]{3,200}$"))return $"I couldn’t open that notification from {one.App}.";
            RequireReadyToDispatch();
            using(Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={@"shell:AppsFolder\"+one.AppId},UseShellExecute=false})){}
            return $"I couldn’t open the notification itself, so I asked Windows to open {one.App}.";
        },token);
        Note[] gone=ask.Kind==NotesRequest.Do.ClearLast?[one]:notes;
        // Several at once are asked about, like all of them.
        string question=$"Clear {(gone.Length==1?"the notification":$"{gone.Length} notifications")} from {one.App}? {(gone.Length==1?"It":"They")} can’t be brought back.";
        return await Everyday(q,gone.Length>1?question:null,question,"Continue",async ct=>{
            await TaskCheckpoint(ct);RequireReadyToDispatch();
            int n=await WindowsNotes.Remove(gone,ct,RequireReadyToDispatch);notesLast=null;
            return n==0?"That didn’t work. The notifications are still there.":gone.Length==1?$"Cleared the notification from {one.App}.":n==gone.Length?$"Cleared {n} notifications.":$"Cleared {n} of {gone.Length} notifications.";
        },token);
    }
    async Task<string> QuietUntil(string q,DateTimeOffset until,CancellationToken token)
    {
        if(waiting.Full)return $"{WaitingList.Most} things are already waiting. Cancel one first.";
        return await Everyday(q,null,$"Turn on Do Not Disturb until {Clock(until)}?","Continue",async ct=>{
            string said=await RunSystem(new(SystemJob.Do.Quiet,"on"),q,IntPtr.Zero,ct);
            // Only when it is on for sure. Otherwise there is nothing to turn off later.
            if(!said.StartsWith("Do Not Disturb is on",StringComparison.Ordinal))return said;
            waiting.DropQuietBack();
            waiting.Add(new(DelayKind.QuietBack,"turn off do not disturb",until),DateTimeOffset.UtcNow);WaitingChanged();
            return $"Do Not Disturb is on. It goes off {Clock(until)}, or say “turn off do not disturb”.";
        },token);
    }
}
