using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Uia=System.Windows.Automation;
using Forms = System.Windows.Forms;
using Controls = System.Windows.Controls;
using Wpf = System.Windows;

namespace DrewOrbit;

internal static class VirtualPointerTest
{
    static bool WpfFixture=>Array.IndexOf(Environment.GetCommandLineArgs(),"--wpf-fixture")>=0;

    static string LongName(int step)=>"Activate test "+new string('x',320)+(step==4?" original":" changed");

    static void WpfTarget()
    {
        var panel=new Controls.Canvas { Width=400, Height=150 };
        var window=new Wpf.Window { Title="Godview WPF pointer test", Content=panel, Topmost=true,
            WindowStartupLocation=Wpf.WindowStartupLocation.CenterScreen, SizeToContent=Wpf.SizeToContent.WidthAndHeight };
        var button=new Controls.Button { Content="Activate test", Width=180, Height=45 };
        var decoy=new Controls.Button { Content="Other action", Width=180, Height=45, Visibility=Wpf.Visibility.Hidden };
        var toggle=new Controls.CheckBox { Content="Toggle test", Width=180, Height=35 };
        foreach(var control in new Controls.Control[]{button,decoy,toggle}){
            Controls.Canvas.SetLeft(control,30);
            Controls.Canvas.SetTop(control,control==toggle?90:30);
            panel.Children.Add(control);
        }
        var links=new Controls.TextBlock();
        Controls.Canvas.SetLeft(links,235);Controls.Canvas.SetTop(links,40);
        void ReplaceLink(){
            var link=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Example link"));
            Uia.AutomationProperties.SetName(link,"Example link");
            link.Click+=(_,_)=>File.WriteAllText("virtual-pointer-decoy.txt","link");
            links.Inlines.Clear();links.Inlines.Add(link);
        }
        panel.Children.Add(links);
        button.Click+=(_,_)=>File.AppendAllText("virtual-pointer-clicked.txt","clicked");
        decoy.Click+=(_,_)=>File.WriteAllText("virtual-pointer-decoy.txt","clicked");
        toggle.Checked+=(_,_)=>File.AppendAllText("virtual-pointer-toggled.txt","on");
        toggle.Unchecked+=(_,_)=>File.AppendAllText("virtual-pointer-toggled.txt","off");
        int step=0;
        var pump=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromMilliseconds(15) };
        pump.Tick+=(_,_)=>{
            if(!File.Exists($"pointer-request-{step}"))return;
            if(step is >=4 and <=6){
                if(step==6)button.ClearValue(Uia.AutomationProperties.NameProperty);
                else Uia.AutomationProperties.SetName(button,LongName(step));
                window.UpdateLayout();
                File.WriteAllText($"pointer-ready-{step}","renamed");step++;return;
            }
            if(step==8){
                button.Content="Replacement";ReplaceLink();window.UpdateLayout();
                File.WriteAllText("pointer-ready-8","replaced");step++;return;
            }
            if(step==9){
                button.Visibility=Wpf.Visibility.Hidden;decoy.Content="Replacement";
                decoy.Visibility=Wpf.Visibility.Visible;ReplaceLink();window.UpdateLayout();
                File.WriteAllText("pointer-ready-9","swapped");step++;return;
            }
            if(step==12){
                toggle.Visibility=Wpf.Visibility.Hidden;
                foreach(string name in new[]{"First note","Second note"}){
                    var field=new Controls.TextBox { Width=150, Height=32 };
                    Uia.AutomationProperties.SetName(field,name);
                    Controls.Canvas.SetLeft(field,name=="First note"?30:210);
                    Controls.Canvas.SetTop(field,90);
                    panel.Children.Add(field);
                }
                window.UpdateLayout();pump.Stop();
                File.WriteAllText("pointer-ready-12","fields");return;
            }
            if(step==10 || step==11){
                links.Visibility=Wpf.Visibility.Hidden;
                decoy.Width=330;decoy.Content=step==10?"Show recent projects":"Open project details";
                window.UpdateLayout();
                File.WriteAllText($"pointer-ready-{step}","wide");step++;return;
            }
            if(step==7){
                window.Left+=24;
                window.UpdateLayout();
                File.WriteAllText("pointer-ready-7","moved");step++;return;
            }
            Controls.Canvas.SetLeft(button,step==0?66:30);
            decoy.Visibility=step==2?Wpf.Visibility.Visible:Wpf.Visibility.Hidden;
            panel.UpdateLayout();
            var expected=step==2?decoy:button;
            if(panel.InputHitTest(new Wpf.Point(120,52)) is not Wpf.DependencyObject hit ||
               (hit!=expected && !expected.IsAncestorOf(hit)))return;
            if(button.TranslatePoint(new Wpf.Point(),panel).X!=(step==0?66:30))return;
            File.WriteAllText($"pointer-ready-{step}","ready");
            step++;
        };
        pump.Start();
        new Wpf.Application().Run(window);
    }

    internal static void Target()
    {
        if(WpfFixture){WpfTarget();return;}

        using var form = new Forms.Form { Text = "Godview pointer test target", StartPosition = Forms.FormStartPosition.CenterScreen, ClientSize = new Size(400, 150), TopMost = true };
        var button = new Forms.Button { Text = "Activate test", Location = new Point(30, 30), Size = new Size(180, 45) };
        button.Click += (_, _) => File.AppendAllText(Path.GetFullPath("virtual-pointer-clicked.txt"), "clicked");
        form.Controls.Add(button);
        var checkbox = new Forms.CheckBox { Text = "Toggle test", Location = new Point(30, 90), Size = new Size(180, 35) };
        checkbox.CheckedChanged += (_, _) => File.AppendAllText(Path.GetFullPath("virtual-pointer-toggled.txt"), checkbox.Checked ? "on" : "off");
        form.Controls.Add(checkbox);
        var original=button.Bounds;
        var decoy=new Forms.Button { Text="Other action", Bounds=original, Visible=false };
        decoy.Click+=(_,_)=>File.WriteAllText("virtual-pointer-decoy.txt","clicked");
        form.Controls.Add(decoy);
        // Acknowledge the mutation only once the target UI thread has applied it.
        using var pump=new Forms.Timer { Interval=15 };
        int step=0;
        pump.Tick+=(_,_)=>{
            if(!File.Exists($"pointer-request-{step}"))return;
            if(step is >=4 and <=6){
                button.AccessibleName=step==6?null:LongName(step);
                form.Update();
                File.WriteAllText($"pointer-ready-{step}","renamed");step++;return;
            }
            if(step==8){
                button.Text="Replacement";form.Update();
                File.WriteAllText("pointer-ready-8","replaced");step++;return;
            }
            if(step==9){
                button.Visible=false;decoy.Text="Replacement";decoy.Visible=true;decoy.BringToFront();form.Update();
                File.WriteAllText("pointer-ready-9","swapped");step++;return;
            }
            if(step==12){
                checkbox.Visible=false;
                foreach(string name in new[]{"First note","Second note"})
                    form.Controls.Add(new Forms.TextBox { AccessibleName=name, Width=150, Location=new Point(name=="First note"?30:210,90) });
                form.Update();pump.Stop();
                File.WriteAllText("pointer-ready-12","fields");return;
            }
            if(step==10 || step==11){
                decoy.Width=330;decoy.Text=step==10?"Show recent projects":"Open project details";
                form.Update();
                File.WriteAllText($"pointer-ready-{step}","wide");step++;return;
            }
            if(step==7){
                form.Left+=24;
                form.Update();
                File.WriteAllText("pointer-ready-7","moved");step++;return;
            }
            button.Left=step==0?original.Left+36:original.Left;
            decoy.Visible=step==2;
            if(step==2)decoy.BringToFront();
            form.Update();
            var center=new Point(original.Left+original.Width/2,original.Top+original.Height/2);
            if(form.GetChildAtPoint(center,Forms.GetChildAtPointSkip.Invisible)!=(step==2?decoy:button))return;
            if((step==0)==(button.Bounds==original))return;
            File.WriteAllText($"pointer-ready-{step}","ready");
            step++;
        };
        pump.Start();
        Forms.Application.Run(form);
    }

    // Hosted fixture only. Use the actual foreground capture and handoff checks.
    // No screenshots leave memory. This serial sample excludes the microphone and other displays.
    static async Task MeasureWindow(IntPtr handle,Action<int> change,string log)
    {
        var reader=new LiveCapture();
        async Task<Desktop.Snapshot> Read(){
            var frame=await reader.Read(()=>Desktop.CaptureMoment(handle),TimeSpan.FromSeconds(3),default);
            if(frame==null || frame.Image.Length==0 || !Desktop.CurrentLiveFrame(frame,handle))
                throw new Exception("Missing or stale fixture frame");
            return frame;
        }
        var before=await Read();
        change(7);
        if(Desktop.CurrentLiveFrame(before,handle) || Environment.TickCount64-before.At>=2000)
            throw new Exception("Old frame accepted or move was too slow to isolate geometry");
        var after=await Read();
        if(after.Area==before.Area)throw new Exception("Window never moved");
        File.AppendAllText(log,"\nCAPTURE moved=1 stale-refused=1 recovered=1");
        foreach(int fps in new[]{5,10}){
            var ages=new System.Collections.Generic.List<long>();
            using var process=Process.GetCurrentProcess();
            var cpu=process.TotalProcessorTime;
            var timer=Stopwatch.StartNew();
            while(timer.ElapsedMilliseconds<3000){
                long started=timer.ElapsedMilliseconds;
                var frame=await Read();
                ages.Add(Environment.TickCount64-frame.At);
                await Task.Delay(LiveCapture.DelayMs(fps,timer.ElapsedMilliseconds-started));
            }
            timer.Stop();
            process.Refresh();
            ages.Sort();
            long p95=ages[(int)Math.Ceiling(ages.Count*.95)-1];
            File.AppendAllText(log,$"\nCAPTURE target={fps} frames={ages.Count} elapsed_ms={timer.ElapsedMilliseconds} fps={ages.Count/timer.Elapsed.TotalSeconds:F2} age_p95_ms={p95} cpu_ms={(process.TotalProcessorTime-cpu).TotalMilliseconds:F0}");
        }

        var root=Uia.AutomationElement.FromHandle(handle);
        var button=root.FindFirst(Uia.TreeScope.Descendants,
            new Uia.PropertyCondition(Uia.AutomationElement.NameProperty,"Activate test"));
        if(button==null)throw new Exception("Missing pointer reference control");
        var rect=button.Current.BoundingRectangle;
        var point=new Point((int)(rect.Left+rect.Width/2),(int)(rect.Top+rect.Height/2));
        var original=await Read();
        if(!Symbols.Describe(point,handle,original).Contains("Activate test"))
            throw new Exception("Stable reference lost its accessibility label");
        change(8);
        Desktop.Snapshot updated=original;
        for(int i=0;i<20;i++){
            await Task.Delay(50);
            updated=await Read();
            if(button.Current.Name=="Replacement" && updated.Image!=original.Image)break;
        }
        if(button.Current.BoundingRectangle!=rect || button.Current.Name!="Replacement" ||
            updated.Area!=original.Area || updated.Title!=original.Title || updated.Image==original.Image)
            throw new Exception("Inconclusive in-place change");
        if(Symbols.Describe(point,handle,original)!="")
            throw new Exception("New label crossed into an earlier screenshot");
        if(!Symbols.Describe(point,handle,updated).Contains("Replacement"))
            throw new Exception("Fresh reference did not recover");
        File.AppendAllText(log,"\nLABEL stable=1 stale-refused=1 refreshed=1");

        // Real provider identities at fixture coordinates, with no physical cursor movement.
        Desktop.ControlIdentity Observe(Point at){
            var element=Desktop.ActionUnder(handle,at)??throw new Exception("No actionable element at "+at);
            return Desktop.IdentifyControl(element)??throw new Exception("Could not read identity at "+at);
        }
        Desktop.Pointing Anchor(Point at,Desktop.ControlIdentity identity)=>
            new Desktop.Pointing(handle,at,updated.Area,Environment.TickCount64,(uint)identity.Process,updated.Title)
                {QueuedControl=Task.FromResult<Desktop.ControlIdentity?>(identity)};
        var controls=new System.Collections.Generic.List<(Point At,Desktop.ControlIdentity Original)>();
        controls.Add((point,Observe(point)));
        if(WpfFixture){
            var link=root.FindFirst(Uia.TreeScope.Descendants,
                new Uia.PropertyCondition(Uia.AutomationElement.ControlTypeProperty,Uia.ControlType.Hyperlink));
            if(link==null)throw new Exception("Missing WPF hyperlink");
            var box=link.Current.BoundingRectangle;
            var at=new Point((int)(box.Left+box.Width/2),(int)(box.Top+box.Height/2));
            var observed=Observe(at);
            if(observed.Role!=Uia.ControlType.Hyperlink.Id)throw new Exception("Wrong link role");
            controls.Add((at,observed));
        }
        foreach(var (at,old) in controls)
            if(!Anchor(at,old).AcceptsControl(Observe(at)))throw new Exception("Stable control refused");
        change(9);
        foreach(var (at,old) in controls){
            var next=Observe(at);
            if(old.RuntimeId==next.RuntimeId || (old with {RuntimeId=next.RuntimeId})!=next)
                throw new Exception("Expected only runtime ID to change for "+old.Role);
            if(Anchor(at,old).AcceptsControl(next) || !Anchor(at,next).AcceptsControl(Observe(at)))
                throw new Exception("Replacement identity was accepted or recovery failed");
        }
        File.AppendAllText(log,$"\nIDENTITY stable={controls.Count} replaced-refused={controls.Count} fresh={controls.Count}");

        async Task<(Desktop.Snapshot Frame,Wpf.Rect Bounds)> Wide(int step,string caption){
            change(step);
            for(int retry=0;retry<12;retry++){
                await Task.Delay(75);
                var wideButton=root.FindFirst(Uia.TreeScope.Descendants,
                    new Uia.PropertyCondition(Uia.AutomationElement.NameProperty,caption));
                if(wideButton==null)continue;
                var bounds=wideButton.Current.BoundingRectangle;
                if(bounds.Width<=200 || !bounds.Contains(point.X,point.Y))
                    throw new Exception("Wide control was not at the test point");
                var frame=await Read();
                var hint=Symbols.Describe(point,handle,frame);
                if(hint.Contains("Possible icon shape"))throw new Exception("Wide label treated as a glyph");
                if(hint.Contains(caption))return (frame,bounds);
            }
            throw new Exception("Missing wide control label: "+caption);
        }
        MeasureCrop(log);
        var wideBefore=await Wide(10,"Show recent projects");
        var wideAfter=await Wide(11,"Open project details");
        if(wideAfter.Bounds!=wideBefore.Bounds || wideAfter.Frame.Image==wideBefore.Frame.Image ||
           Symbols.Describe(point,handle,wideBefore.Frame)!="" || Symbols.Describe(point,handle,wideAfter.Frame,
               new CancellationToken(true))!="")
            throw new Exception("Stale or canceled wide control hint accepted");
        File.AppendAllText(log,$"\nWIDE width={wideAfter.Bounds.Width} stable=1 stale-refused=1 fresh=1");
        Desktop.Pointing Pin(Desktop.Snapshot sample)=>new(handle,point,sample.Area,sample.At,sample.Process,sample.Title);
        var markedAt=Stopwatch.StartNew();
        var localView=await Symbols.PreparePoint(wideAfter.Frame,Pin(wideAfter.Frame),true,default);
        var localCost=markedAt.Elapsed.TotalMilliseconds;
        var remoteView=await Symbols.PreparePoint(wideAfter.Frame,Pin(wideAfter.Frame),false,default);
        var earlier=await Symbols.PreparePoint(wideBefore.Frame,Pin(wideBefore.Frame),true,default);
        if(localView.Image.Length==0 || !localView.Label.Contains("Open project details") ||
           remoteView.Image.Length==0 || remoteView.Label!="" || earlier.Label!="")
            throw new Exception("Pointer question mixed frames or leaked the local label");
        bool refusedPoint=false;
        try{await Symbols.PreparePoint(wideAfter.Frame,Pin(wideAfter.Frame) with {Title="Changed"},true,default);}
        catch(InvalidOperationException){refusedPoint=true;}
        if(!refusedPoint)throw new Exception("Wrong-window reference accepted");
        try{
            await Symbols.PreparePoint(wideAfter.Frame,Pin(wideAfter.Frame),true,new CancellationToken(true));
            throw new Exception("Canceled question continued");
        }catch(OperationCanceledException){}
        File.AppendAllText(log,FormattableString.Invariant($"\nPOINT_QUESTION local=1 remote-label=0 stale-label=0 wrong-window=0 canceled=1 local_ms={localCost:F2}"));
        change(12);
        MeasureKeyboard(handle,log);
    }

    // Swap focus inside the final input callback, including WPF fields sharing a window handle.
    static void MeasureKeyboard(IntPtr handle,string log){
        var root=Uia.AutomationElement.FromHandle(handle);
        Uia.AutomationElement Field(string name)=>root.FindFirst(Uia.TreeScope.Descendants,
            new Uia.PropertyCondition(Uia.AutomationElement.NameProperty,name)) ?? throw new Exception("Missing "+name);
        var first=Field("First note");
        var second=Field("Second note");
        Uia.ValuePattern Value(Uia.AutomationElement field)=>(Uia.ValuePattern)field.GetCurrentPattern(Uia.ValuePattern.Pattern);
        string Read(Uia.AutomationElement field)=>Value(field).Current.Value;
        void Focus(Uia.AutomationElement field){
            field.SetFocus();
            if(!SpinWait.SpinUntil(()=>Uia.AutomationElement.FocusedElement is {} f && Uia.Automation.Compare(f,field),1500))
                throw new Exception("Fixture did not change focus");
        }
        void Expect(string expected){
            if(!SpinWait.SpinUntil(()=>Read(first)==expected,1500) || Read(second)!="")
                throw new Exception("Unexpected keyboard delivery");
        }
        foreach(string action in new[]{"type","key"}){
            Focus(first);
            Desktop.Inspect(handle);
            bool moved=false,blocked=false;
            try{
                Desktop.Execute(handle,action,action=="type"?"wrong":"space",0,0,checkInput:done=>{
                    if(!done){Focus(second);moved=true;}
                });
            }catch(InvalidOperationException ex)when(moved && ex.Message=="The input field changed."){blocked=true;}
            if(!blocked)throw new Exception("Redirected "+action+" was not refused");
            Expect("");
        }
        Focus(first);
        Desktop.Inspect(handle);
        var owner=new DraftEvidence();
        if(Desktop.BindDraft(handle,owner,"type example","example")!=null)throw new Exception("Draft binding failed");
        bool changed=false,refused=false;
        try{
            Desktop.Execute(handle,"type","example",0,0,draftOwner:owner,checkInput:done=>{
                if(!done){Value(first).SetValue("mine");changed=true;}
            });
        }catch(InvalidOperationException ex)when(changed && ex.Message=="Draft field changed before writing."){refused=true;}
        if(!refused)throw new Exception("Changed draft was not preserved");
        Expect("mine");
        Value(first).SetValue("");
        Focus(first);
        Desktop.Inspect(handle);
        using var cancel=new CancellationTokenSource();
        try{
            Desktop.Execute(handle,"type","late",0,0,cancel.Token,checkInput:_=>cancel.Cancel());
            throw new Exception("Canceled typing was not refused");
        }catch(OperationCanceledException)when(cancel.IsCancellationRequested){}
        Expect("");
        Desktop.Execute(handle,"type","ok",0,0);
        Expect("ok");
        Desktop.Inspect(handle);
        Desktop.Execute(handle,"key","space",0,0);
        Expect("ok ");
        if(!Desktop.InsertFocused(handle,"again",default))throw new Exception("Focused dictation refused");
        Expect("ok again");
        File.AppendAllText(log,"\nKEYBOARD redirected-refused=2 draft-preserved=1 canceled=1 recovered=3 decoy=0");
    }

    // Same offset and size as a wide command. Compare equal regions so neither
    // implementation wins by finding an early difference. Excludes image decoding.
    static void MeasureCrop(string log){
        var area=new Rectangle(5,3,330,45);
        foreach(var format in new[]{System.Drawing.Imaging.PixelFormat.Format24bppRgb,System.Drawing.Imaging.PixelFormat.Format32bppArgb}){
            using var oldImage=new Bitmap(341,54,format);
            using var newImage=new Bitmap(341,54,format);
            using(var g=Graphics.FromImage(oldImage))g.Clear(Color.Navy);
            using(var g=Graphics.FromImage(newImage))g.Clear(Color.Navy);
            bool Rows()=>Symbols.SamePixels(oldImage,newImage,area,default);
            bool Scalar(){
                for(int y=area.Top;y<area.Bottom;y++)
                    for(int x=area.Left;x<area.Right;x++)
                        if(oldImage.GetPixel(x,y)!=newImage.GetPixel(x,y))return false;
                return true;
            }
            newImage.SetPixel(area.Right,area.Top,Color.Yellow);
            if(!Rows() || !Scalar() || Symbols.SamePixels(oldImage,newImage,area,new CancellationToken(true)) ||
               Symbols.SamePixels(oldImage,newImage,new Rectangle(12,3,330,45),default))
                throw new Exception("Crop bounds, padding or cancellation mismatch");
            int xLast=area.Right-1,yLast=area.Bottom-1;
            var normal=oldImage.GetPixel(xLast,yLast);
            newImage.SetPixel(xLast,yLast,format==System.Drawing.Imaging.PixelFormat.Format32bppArgb
                ?Color.FromArgb(254,normal):Color.FromArgb(normal.R,normal.G,normal.B+1));
            if(Rows() || Scalar())throw new Exception("Last pixel change missed");
            newImage.SetPixel(xLast,yLast,normal);
            if(!Rows())throw new Exception("Recovered crop refused");
            long Sample(Func<bool> compare){
                long start=Stopwatch.GetTimestamp();
                if(!compare())throw new Exception("Equal control pixels were rejected");
                return Stopwatch.GetTimestamp()-start;
            }
            long[] scalar=new long[31],rows=new long[31];
            for(int i=0;i<rows.Length;i++){
                if(i%2==0)scalar[i]=Sample(Scalar);
                rows[i]=Sample(Rows);
                if(i%2!=0)scalar[i]=Sample(Scalar);
            }
            Array.Sort(scalar);Array.Sort(rows);
            double Us(long ticks)=>ticks*1000000d/Stopwatch.Frequency;
            File.AppendAllText(log,FormattableString.Invariant($"\nCROP {format} 330x45 n=31 scalar_us_p50={Us(scalar[15]):F2} scalar_us_p95={Us(scalar[29]):F2} rows_us_p50={Us(rows[15]):F2} rows_us_p95={Us(rows[29]):F2}"));
        }
    }

    internal static void Run()
    {
        string log = Path.GetFullPath("virtual-pointer-test.txt");
        string fixture=Directory.CreateTempSubdirectory("gv-pointer-").FullName;
        string marker=Path.Combine(fixture,"virtual-pointer-clicked.txt");
        Process? target = null;
        try
        {
            Environment.SetEnvironmentVariable("ORBIT_TEST_NO_CURSOR", "1");
            string decoy=Path.Combine(fixture,"virtual-pointer-decoy.txt");
            target = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, WpfFixture?"--virtual-pointer-target --wpf-fixture":"--virtual-pointer-target") { UseShellExecute = false, WorkingDirectory=fixture }) ?? throw new Exception("Target failed to start");
            IntPtr handle = IntPtr.Zero;
            for (int i = 0; i < 100 && handle == IntPtr.Zero; i++)
            {
                Thread.Sleep(100);
                target.Refresh();
                handle = target.MainWindowHandle;
            }
            if (handle == IntPtr.Zero) throw new Exception("Target window did not appear");
            var report = Desktop.Inspect(handle);
            var match = Regex.Match(report, @"(?m)^(\d+)\s+Button\s+Activate test\b");
            if (!match.Success) throw new Exception("Button missing from: " + report);
            var before = Forms.Cursor.Position;
            using var cancel=new CancellationTokenSource();
            Desktop.PointerFeedback=(_,_,_)=>cancel.Cancel();
            try{
                Desktop.Execute(handle,"click",match.Groups[1].Value,0,0,cancel.Token,true);
                throw new Exception("Cancellation ignored");
            }catch(OperationCanceledException){}finally{Desktop.PointerFeedback=null;}
            Thread.Sleep(150);
            if(File.Exists(marker)||Forms.Cursor.Position!=before)throw new Exception("Canceled action leaked");
            void Change(int step){
                File.WriteAllText(Path.Combine(fixture,$"pointer-request-{step}"),"change");
                if(!SpinWait.SpinUntil(()=>File.Exists(Path.Combine(fixture,$"pointer-ready-{step}")),3000))
                    throw new TimeoutException("Fixture did not acknowledge step "+step);
            }
            foreach(int step in new[]{0,2,5}){
                if(step==5)Change(4);
                report=Desktop.Inspect(handle);
                var liveButton=Regex.Match(report,@"(?m)^(\d+)\s+Button\s+Activate test\b");
                if(!liveButton.Success)throw new Exception("Button missing before change");
                bool changed=false,refused=false;
                Desktop.PointerFeedback=(_,arrived,_)=>{
                    if(!arrived || changed)return;
                    if(step==5){
                        var element=Uia.AutomationElement.FromHandle(handle).FindFirst(Uia.TreeScope.Descendants,
                            new Uia.PropertyCondition(Uia.AutomationElement.NameProperty,LongName(4)));
                        if(element==null)throw new Exception("Long accessible name not exposed");
                        var bounds=element.Current.BoundingRectangle;
                        Change(step);
                        if(element.Current.Name!=LongName(5) || element.Current.BoundingRectangle!=bounds)
                            throw new Exception("Inconclusive suffix-only name change");
                    }else Change(step);
                    changed=true;
                };
                try{
                    Desktop.Execute(handle,"click",liveButton.Groups[1].Value,0,0,default,true);
                }catch(InvalidOperationException)when(changed){refused=true;}
                finally{Desktop.PointerFeedback=null;}
                Change(step+1);
                Thread.Sleep(150);
                if(!changed || !refused || File.Exists(marker) || File.Exists(decoy) || Forms.Cursor.Position!=before)
                    throw new Exception("Unsafe or inconclusive target change "+step);
            }
            report=Desktop.Inspect(handle);
            match=Regex.Match(report,@"(?m)^(\d+)\s+Button\s+Activate test\b");
            Desktop.Execute(handle, "click", match.Groups[1].Value, 0, 0, default, true);
            var after = Forms.Cursor.Position;
            for (int i = 0; i < 20 && !File.Exists(marker); i++) Thread.Sleep(50);
            if (!File.Exists(marker)) throw new Exception("Button was not invoked");
            if (before != after) throw new Exception("OS cursor changed during test");
            string toggleMarker=Path.Combine(fixture,"virtual-pointer-toggled.txt");
            if (File.Exists(toggleMarker)) File.Delete(toggleMarker);
            report = Desktop.Inspect(handle);
            var toggleMatch = Regex.Match(report, @"(?m)^(\d+)\s+CheckBox\s+Toggle test\b");
            if (!toggleMatch.Success) throw new Exception("Checkbox missing from: " + report);
            before = Forms.Cursor.Position;
            Desktop.Execute(handle, "click", toggleMatch.Groups[1].Value, 0, 0, default, true);
            after = Forms.Cursor.Position;
            for (int i = 0; i < 20 && !File.Exists(toggleMarker); i++) Thread.Sleep(50);
            if (!File.Exists(toggleMarker) || File.ReadAllText(toggleMarker) != "on") throw new Exception("Checkbox was not toggled on");
            if (before != after) throw new Exception("OS cursor changed during toggle test");
            if(File.ReadAllText(marker)!="clicked")throw new Exception("Duplicate button activation");
            if(File.Exists(decoy))throw new Exception("A late action hit the decoy");
            File.WriteAllText(log, "PASS canceled=1 moved=1 covered=1 decoy=0 stable-button=1 stable-toggle=1 OS cursor unchanged suffix-refused=1");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--measure-window-capture")>=0)
                Task.Run(()=>MeasureWindow(handle,Change,log)).GetAwaiter().GetResult();
            if(File.Exists(decoy) || File.ReadAllText(marker)!="clicked" || Forms.Cursor.Position!=before)
                throw new Exception("Unexpected input during identity checks");
        }
        catch (Exception ex)
        {
            File.WriteAllText(log, "FAIL: " + ex);
            Environment.ExitCode = 1;
        }
        finally
        {
            if (target != null && !target.HasExited)
            {
                target.CloseMainWindow();
                if (!target.WaitForExit(3000)) target.Kill();
            }
            target?.Dispose();
            try{Directory.Delete(fixture,true);}catch(IOException){}
        }
    }
}
