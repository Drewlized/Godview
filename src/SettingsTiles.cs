using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DrewOrbit;

/// <summary>Tiles with small pictures, two beside each other. Only the one under the mouse, or the one the keyboard is on, moves.
/// The AI uses the same graphics card, so the others stand still, and each picture is made only when it comes into view.</summary>
public partial class SettingsPanel
{
    const double PictureWidth=132,PictureHeight=74;
    FrameworkElement Draw(LookPicks picks){
        var grid=new UniformGrid{Columns=2,Margin=new(0,8,-8,0)};
        var about=Quiet("");about.Margin=new(0,0,0,8);about.MinHeight=18;
        string group=Guid.NewGuid().ToString("N");
        var all=picks.All();
        RadioButton? moving=null;
        void Move(RadioButton? tile){
            if(moving==tile)return;
            if(moving?.Content is Border{Child:{} old})picks.Move?.Invoke(old,false);
            moving=tile;
            if(!still && moving?.Content is Border{Child:{} now})picks.Move?.Invoke(now,true);
        }
        void Say(string? id)=>about.Text=all.FirstOrDefault(o=>o.Id==(id??picks.Get()))?.Sentence??"";
        foreach(var one in all){
            var room=new Border{Width=PictureWidth,Height=PictureHeight,ClipToBounds=true};
            var tile=new RadioButton{Style=(Style)FindResource("Tile"),Content=room,Tag=one.Name,GroupName=group};
            AutomationProperties.SetName(tile,picks.Name+", "+one.Name);
            if(one.Sentence!="")AutomationProperties.SetHelpText(tile,one.Sentence);
            tile.Checked+=(_,_)=>Changed(()=>picks.Set(one.Id));
            tile.MouseEnter+=(_,_)=>{Move(tile);Say(one.Id);};
            tile.MouseLeave+=(_,_)=>{if(moving==tile)Move(null);Say(null);};
            tile.GotKeyboardFocus+=(_,_)=>{if(ByKeyboard){Move(tile);Say(one.Id);}};
            tile.LostKeyboardFocus+=(_,_)=>{if(moving==tile && !tile.IsMouseOver)Move(null);};
            grid.Children.Add(tile);
        }
        void Read(){
            string now=picks.Get();
            for(int i=0;i<all.Length;i++)((RadioButton)grid.Children[i]).IsChecked=all[i].Id==now;
            if(moving==null)Say(null);
        }
        Read();refresh.Add(Read);
        // One picture at a time, and only those in view, so the page opens at once.
        bool busy=false;
        void Fill(){
            if(busy || closed)return;
            for(int i=0;i<all.Length;i++){
                var room=(Border)((RadioButton)grid.Children[i]).Content;
                if(room.Child!=null || !InView(room))continue;
                busy=true;int at=i;
                Dispatcher.BeginInvoke(()=>{
                    busy=false;
                    if(closed || !grid.IsLoaded)return;
                    // A picture that can't be drawn leaves an empty tile. Its name still works.
                    try{room.Child=all[at].Picture() as UIElement??new Border();}catch(Exception){room.Child=new Border();}
                    if(moving==grid.Children[at] && !still && room.Child is {} fresh)picks.Move?.Invoke(fresh,true);
                    Fill();
                },DispatcherPriority.ContextIdle);
                return;
            }
        }
        bool InView(FrameworkElement room){
            // A page that is just being left can still hear the list scroll.
            if(!room.IsLoaded || !room.IsDescendantOf(Scroll))return false;
            double y=room.TransformToAncestor(Scroll).Transform(new(0,0)).Y;
            return y>-PictureHeight && y<Scroll.ActualHeight;
        }
        ScrollChangedEventHandler scrolled=(_,_)=>Fill();
        grid.Loaded+=(_,_)=>{Scroll.ScrollChanged+=scrolled;Dispatcher.BeginInvoke(Fill,DispatcherPriority.ContextIdle);};
        grid.Unloaded+=(_,_)=>Scroll.ScrollChanged-=scrolled;
        var page=new StackPanel();page.Children.Add(grid);page.Children.Add(about);
        if(picks.Play!=null){
            var play=new Button{Style=(Style)FindResource("Small"),Content="Play it",HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,0,0,8)};
            AutomationProperties.SetName(play,"Play the chosen "+picks.Name.ToLowerInvariant());
            play.Click+=(_,_)=>picks.Play(picks.Get());
            page.Children.Add(play);
        }
        return page;
    }
}
