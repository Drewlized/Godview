using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

// The Memory page of the settings panel, on the same list as spoken and typed requests.
public partial class Popup{
    void RestoreMemory(Pref p){memoryOff=p.MemoryOff;SettingsPanel.Extra=MemoryLines.Draw;}
    IReadOnlyList<MemoryItem> SavedLines(){
        try{return memory.List().Where(i=>i.Kind is PersonalMemory.Fact or PersonalMemory.Rule).ToArray();}
        catch(Exception ex) when(StorageProblem(ex)){return [];}
    }
    SettingsPage MemoryPage(){
        return new("Memory",()=>memoryOff?"Off":SavedLines().Count is >0 and var n?n+" saved":"",[
            new SwitchRow("Use what you asked me to remember",()=>!memoryOff,on=>{memoryOff=!on;lastMemory=null;Keep();},"It stays on this PC. Off keeps the lines and stops using them"),
            new MemoryRow(SavedLines,ChangeLine,ForgetLine,AskToClear,ClearLines,DropWindowsQuestion,why=>panelTrouble=why),
            new ButtonRow("Private notes and reply style",()=>"Open",()=>OpenMemory(this,new()),Leaves:true)]);
    }
    string? Line(Func<string?> work){
        try{return work();}
        catch(Exception ex) when(StorageProblem(ex)){return MemoryTrouble;}
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException){return ex.Message;}
    }
    // The same gate as for spoken and typed requests.
    string? ChangeLine(MemoryItem item,string text)=>Line(()=>PersonalMemory.Problem(text,item.Kind) is string why?why:
        memory.Replace(item.Id,text,false,item,item.Kind)?null:"That line had already changed. Nothing was saved.");
    string? ForgetLine(MemoryItem item)=>Line(()=>{
        if(!memory.Delete(item.Id,item))return "That line had already changed. Nothing was deleted.";
        lastMemory=null;return null;
    });
    // The question waits with every other question, so no "yes" in words can answer it.
    IReadOnlyList<MemoryItem> clearing=[];
    void AskToClear(Action<bool> show){clearing=SavedLines();AskCard(show);}
    // Only the lines that were there when it asked.
    string ClearLines(){
        var asked=clearing;clearing=[];
        DropWindowsQuestion();
        return Line(()=>ForgetAll(asked))??"";
    }
}
