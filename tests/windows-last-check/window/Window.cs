using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// A made-up window for the trial: three tabs and a long list. It writes when it scrolled or changed its tab.
// "cover" instead makes a plain window that stays in front without taking the focus.
static class Window1 {
    static void Say(string text) { Console.Out.WriteLine(text + " " + Stopwatch.GetTimestamp()); Console.Out.Flush(); }
    [STAThread]
    static void Main(string[] a) {
        double N(int i) => double.Parse(a[i]);
        bool cover = a[0] == "cover";
        var window = new Window { Left = N(1), Top = N(2), Width = N(3), Height = N(4), Title = cover ? "Trial cover" : "Trial pages", WindowStartupLocation = WindowStartupLocation.Manual };
        if (cover) { window.Topmost = true; window.ShowActivated = false; window.Background = Brushes.Orange; window.Content = new Border(); } // Without content Windows never says it is drawn.
        else {
            var tabs = new TabControl();
            foreach (var name in new[] { "Music", "Pictures", "Letters" }) {
                var lines = new StackPanel();
                for (int i = 1; i <= 400; i++) lines.Children.Add(new TextBlock { Text = name + " line " + i, Height = 22 });
                var view = new ScrollViewer { Content = lines, VerticalScrollBarVisibility = ScrollBarVisibility.Visible };
                view.ScrollChanged += (_, e) => { if (e.VerticalChange != 0) Say("scroll"); };
                tabs.Items.Add(new TabItem { Header = name, Content = view });
            }
            tabs.SelectionChanged += (_, e) => { if (e.Source == tabs) Say("tab"); };
            window.Content = tabs;
            // A busy window answers slowly, which is when a late click can be missed.
            var busy = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(12) };
            busy.Tick += (_, _) => Thread.Sleep(14);
            busy.Start();
        }
        window.ContentRendered += (_, _) => Say("ready " + new WindowInteropHelper(window).Handle);
        new Application().Run(window);
    }
}
