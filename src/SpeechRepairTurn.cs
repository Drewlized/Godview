using System;
using System.Windows;
using System.Windows.Controls;

namespace DrewOrbit;

public partial class Popup
{
    const string SpeechRepairQuestion="A speech file is damaged. Repair now?";
    const string SpeechRepairProgress="Repairing speech files…";
    bool repairingSpeech;
    string? missingSpeechAsset;

    void OfferSpeechRepair(string? missing=null){
        if(repairingSpeech)return;
        missingSpeechAsset=missing;
        // A task may still be waiting for approval while its microphone stops.
        if(mode==4){
            ConfirmRow.IsVisibleChanged-=AfterSpeechReview;
            ConfirmRow.IsVisibleChanged+=AfterSpeechReview;
            return;
        }
        ReferenceLink.Visibility=Visibility.Collapsed;
        string prompt=string.IsNullOrWhiteSpace(missing)?SpeechRepairQuestion:
            "Missing "+missing.Replace('\\','/')+". Repair now?";
        Thread("Voice unavailable",prompt);
        Notice("Voice unavailable",prompt,"Repair",StartSpeechRepair);
        SpeechRepairButton.Visibility=Visibility.Visible;
        Answer.TextChanged-=HideSpeechRepair;
        Answer.TextChanged+=HideSpeechRepair;
    }
    void AfterSpeechReview(object sender,DependencyPropertyChangedEventArgs e){
        if(ConfirmRow.Visibility!=Visibility.Collapsed)return;
        ConfirmRow.IsVisibleChanged-=AfterSpeechReview;
        Dispatcher.InvokeAsync(()=>{if(!Live && IsVisible)OfferSpeechRepair(missingSpeechAsset);});
    }
    void HideSpeechRepair(object sender,TextChangedEventArgs e){
        Answer.TextChanged-=HideSpeechRepair;
        SpeechRepairButton.Visibility=Visibility.Collapsed;
    }
    void SpeechRepairClick(object sender,RoutedEventArgs e){
        if(cardAction==StartSpeechRepair)ClearCard(invoking:true);
        StartSpeechRepair();
    }
    async void StartSpeechRepair(){
        if(repairingSpeech || mode==4)return;
        string? missing=missingSpeechAsset;
        repairingSpeech=true;
        try{
            Thread("Voice",SpeechRepairProgress);
            bool repaired=await RepairSpeechFiles(missing);
            if(Dispatcher.HasShutdownStarted)return;
            RefreshSpeechStatus();
            SpeechRepairResult(repaired);
        }catch(Exception ex){
            Flow(phrase,"speech repair failed "+ex.GetType().Name);
            if(!Dispatcher.HasShutdownStarted)SpeechRepairResult(false);
        }finally{repairingSpeech=false;}

        void SpeechRepairResult(bool success){
            string result=success?"Speech files repaired. Press the microphone again.":"Speech repair failed. Open Audio settings to try again.";
            if(mode==4 || Answer.Text!=SpeechRepairProgress){Caption(result);return;}
            Thread("Voice",result);
            NoteCard(result);
        }
    }
}
