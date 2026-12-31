using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DrewOrbit;
// The real window: only the small bar opens by itself, the menu opens in a corner, and an approval is always visible.
public partial class Popup{
    [StructLayout(LayoutKind.Sequential)] struct BarEdges{internal int L,T,R,B;}
    [DllImport("user32.dll",EntryPoint="GetWindowRect")] static extern bool EdgesOf(nint h,out BarEdges r);
    async Task Picture(string file){
        await Task.Delay(450);
        UpdateLayout();
        var image=new RenderTargetBitmap((int)Math.Ceiling(ActualWidth),(int)Math.Ceiling(ActualHeight),96,96,PixelFormats.Pbgra32);
        image.Render(this);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using var stream=File.Create(file+".png");png.Save(stream);
    }
    async Task BarPhase(){
        System.Drawing.Rectangle Where(){EdgesOf(new WindowInteropHelper(this).Handle,out var r);return System.Drawing.Rectangle.FromLTRB(r.L,r.T,r.R,r.B);}
        Speak.IsChecked=false;Follow.IsChecked=false;
        await Picture("bar");
        Expect(mini && Opacity==1 && IsVisible,"starts as the small bar",(mini,Opacity,IsVisible));
        // An error during a task.
        Script("error");await Ask("click the save button");await Picture("error");
        Expect(mini,"an error keeps the small bar",CardText.Text);
        // Something that needs approval.
        Navigate.IsChecked=false;Script("click|Button:Save","done|Finished.");
        _=Ask("click the save button",wait:false);
        Expect(await Until(()=>mode==4),"an approval is waiting",mode);
        await Picture("review");
        Expect(mini && SmallCard.IsVisible && Approve.IsVisible && Approve.ActualHeight>10,"the approval is visible beside the small bar",(mini,SmallCard.IsVisible,Approve.IsVisible));
        var bounds=Approve.TransformToAncestor(this).TransformBounds(new Rect(Approve.RenderSize));
        Expect(bounds.Bottom<=ActualHeight && bounds.Right<=ActualWidth,"the whole approve button is inside the window",bounds);
        string asked=CardText.Text;Run(null);AskForVoiceSetup();
        await Task.Delay(100);
        Expect(mode==4 && CardText.Text==asked && Approve.IsVisible,"the microphone does not change or drop a waiting question",CardText.Text);
        // The bar steps aside for a check and returns with the approval still there.
        var h=new WindowInteropHelper(this).Handle;
        await Task.Run(()=>OwnBar.StepAside(h));
        await Task.Delay(2200);
        Expect(await Until(()=>SeenByWindows(h)) && Approve.IsVisible,"an approval comes back after the bar steps aside");
        Cancel(this,new());await Until(()=>session==null);
        Expect(!Approve.IsVisible,"stopping removes the approval");
        Navigate.IsChecked=true;
        // The menu is asked for.
        TaskAction("--open");await Picture("menu");
        Expect(!mini,"the menu opens when asked");
        // A private desktop has no pointer position, so place the window on each real display directly.
        foreach(var screen in System.Windows.Forms.Screen.AllScreens){
            var area=DockArea.At(new System.Drawing.Point(screen.Bounds.Left+screen.Bounds.Width/2,screen.Bounds.Top+screen.Bounds.Height/2))!.Value;
            SetMini(false);dockLast=null;ApplyDock(area);await Task.Delay(300);
            var menu=Where();
            Expect(area.Work.Contains(menu) && area.Work.Right-menu.Right<40 && area.Work.Bottom-menu.Bottom<40,"the menu sits in the lower right corner of this display",(menu,area.Work,area.Scale));
            Mini(this,new());dockLast=null;ApplyDock(area);await Task.Delay(300);
            var small=Where();
            Expect(mini && area.Work.Contains(small) && small.Top-area.Work.Top<60 && Math.Abs(small.Left+small.Width/2-(area.Work.Left+area.Work.Width/2))<3,"the small bar sits at the top center of this display",(small,area.Work,area.Scale));
        }
        Dismiss(this,new());ShowBar();await Task.Delay(200);
        Expect(mini && IsVisible,"shown again as the small bar");
        TaskAction("--settings");await Picture("settings");
        // Settings are a window of their own now, and the small bar stays.
        var speeds=PanelPages().SelectMany(p=>p.Shown).OfType<ChoiceRow>().FirstOrDefault(r=>r.Name=="Pointer speed");
        Expect(PanelOpen && speeds?.Options.Length==4,"settings hold the four pointer speeds",(PanelOpen,speeds?.Options.Length));
        panel?.Leave(true);CloseOptions();SetMini(true);
        // Windows without animations starts at the fastest pace.
        SavePace(PointerPace.Normal);
        string said=await Ask("move the mouse slower");
        Expect(Desktop.Pace==PointerPace.Slow,"the pointer slows down by voice",said);
    }
    [DllImport("user32.dll",EntryPoint="IsWindowVisible")] static extern bool SeenByWindows(nint h);
}
