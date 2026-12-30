using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Forms = System.Windows.Forms;

namespace DrewOrbit;

internal static class VirtualPointerTest
{
    internal static void Target()
    {

        using var form = new Forms.Form { Text = "Orbit pointer test target", StartPosition = Forms.FormStartPosition.CenterScreen, ClientSize = new Size(400, 150), TopMost = true };
        var button = new Forms.Button { Text = "Activate test", Location = new Point(30, 30), Size = new Size(180, 45) };
        button.Click += (_, _) => File.WriteAllText(Path.GetFullPath("virtual-pointer-clicked.txt"), "clicked");
        form.Controls.Add(button);
        var checkbox = new Forms.CheckBox { Text = "Toggle test", Location = new Point(30, 90), Size = new Size(180, 35) };
        checkbox.CheckedChanged += (_, _) => File.WriteAllText(Path.GetFullPath("virtual-pointer-toggled.txt"), checkbox.Checked ? "on" : "off");
        form.Controls.Add(checkbox);
        Forms.Application.Run(form);
    }

    internal static void Run()
    {
        string log = Path.GetFullPath("virtual-pointer-test.txt");
        string marker = Path.GetFullPath("virtual-pointer-clicked.txt");
        Process? target = null;
        try
        {
            Environment.SetEnvironmentVariable("ORBIT_TEST_NO_CURSOR", "1");
            if (File.Exists(marker)) File.Delete(marker);
            target = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--virtual-pointer-target") { UseShellExecute = false }) ?? throw new Exception("Target failed to start");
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
            report=Desktop.Inspect(handle);
            match=Regex.Match(report,@"(?m)^(\d+)\s+Button\s+Activate test\b");
            Desktop.Execute(handle, "click", match.Groups[1].Value, 0, 0, default, true);
            var after = Forms.Cursor.Position;
            for (int i = 0; i < 20 && !File.Exists(marker); i++) Thread.Sleep(50);
            if (!File.Exists(marker)) throw new Exception("Button was not invoked");
            if (before != after) throw new Exception("OS cursor changed during test");
            string toggleMarker = Path.GetFullPath("virtual-pointer-toggled.txt");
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
            File.WriteAllText(log, "PASS: separate accessible button and checkbox acted without moving OS cursor");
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
        }
    }
}
