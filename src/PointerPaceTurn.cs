using System.Windows;
using System.Windows.Controls;

namespace DrewOrbit;

/// <summary>The pointer speed choice, in settings and by voice.</summary>
public partial class Popup
{
    PointerPace? chosenPace;
    double savedMouseSpeed=1;

    void RestorePace(Pref p){chosenPace=PointerPaceRequest.Saved(p.PointerPace);savedMouseSpeed=p.MouseSpeed;ApplyPace();}
    void ApplyPace(){
        var pace=PointerPaceRequest.Effective(chosenPace,savedMouseSpeed,ReducedMotion);
        Desktop.Pace=pace;
        foreach(Button button in PaceGrid.Children)Mark(button,(string)button.Tag==pace.ToString());
        PointerLabel.Text=chosenPace==null && ReducedMotion?"Pointer speed · instant while motion is reduced":"Pointer speed";
    }
    bool SavePace(PointerPace pace){
        chosenPace=pace;ApplyPace();
        MarkPreferenceRecoveryAuthorized();
        return Save();
    }
    void ChoosePace(object sender,RoutedEventArgs e){
        if(PointerPaceRequest.Saved((string)((Button)sender).Tag) is {} pace)SavePace(pace);
    }
    string? PaceTurn(string q){
        var before=Desktop.Pace;
        if(PointerPaceRequest.Read(q,before) is not {} pace)return null;
        return PointerPaceRequest.Reply(before,pace)+(SavePace(pace)?"":" I couldn’t save it, so it lasts until Godview closes.");
    }
}
