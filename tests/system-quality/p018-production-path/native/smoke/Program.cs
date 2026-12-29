using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;
using Godview.P018.Native;
using Microsoft.Diagnostics.Tracing.Session;

namespace Godview.P018.Native.Smoke;

internal static class Program
{
    private const uint CreateSuspended = 0x00000004;
    private const uint CreateNoWindow = 0x08000000;
    private const uint WaitObject0 = 0x00000000;
    private const uint WaitTimeout = 0x00000102;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcess(
        string applicationName, StringBuilder commandLine, IntPtr processAttributes,
        IntPtr threadAttributes, [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint creationFlags, IntPtr environment, string currentDirectory,
        ref StartupInfo startupInfo, out ProcessInformation processInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint ResumeThread(IntPtr thread);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateProcess(IntPtr process, uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    private sealed class SuspendedChild : IDisposable
    {
        private ProcessInformation _info;
        private bool _resumed;
        private bool _disposed;

        private SuspendedChild(ProcessInformation info) => _info = info;

        public int ProcessId => _info.dwProcessId;

        public static SuspendedChild Create()
        {
            string executable = Environment.ProcessPath
                ?? throw new InvalidOperationException("The smoke apphost path is unavailable.");
            var command = new StringBuilder($"\"{executable}\" --child");
            var startup = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>() };
            if (!CreateProcess(executable, command, IntPtr.Zero, IntPtr.Zero, false,
                    CreateSuspended | CreateNoWindow, IntPtr.Zero,
                    Environment.SystemDirectory, ref startup, out var info))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create suspended ETW fixture child.");
            return new SuspendedChild(info);
        }

        public void Resume()
        {
            if (_resumed) throw new InvalidOperationException("Fixture child already resumed.");
            if (ResumeThread(_info.hThread) == uint.MaxValue)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not resume ETW fixture child.");
            _resumed = true;
        }

        public void WaitForExit(TimeSpan timeout)
        {
            uint milliseconds = checked((uint)Math.Clamp(timeout.TotalMilliseconds, 1, uint.MaxValue - 1));
            uint result = WaitForSingleObject(_info.hProcess, milliseconds);
            if (result == WaitTimeout) throw new TimeoutException("ETW fixture child did not exit.");
            if (result != WaitObject0) throw new Win32Exception(Marshal.GetLastWin32Error(), "Waiting for ETW fixture child failed.");
            if (!GetExitCodeProcess(_info.hProcess, out var exitCode))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read ETW fixture child exit code.");
            if (exitCode != 0) throw new InvalidOperationException($"ETW fixture child exited with code {exitCode}.");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_info.hProcess != IntPtr.Zero)
            {
                if (WaitForSingleObject(_info.hProcess, 0) == WaitTimeout)
                {
                    _ = TerminateProcess(_info.hProcess, 1);
                    _ = WaitForSingleObject(_info.hProcess, 5000);
                }
                _ = CloseHandle(_info.hThread);
                _ = CloseHandle(_info.hProcess);
                _info.hThread = IntPtr.Zero;
                _info.hProcess = IntPtr.Zero;
            }
        }
    }

    private static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--child")
        {
            Thread.Sleep(900);
            return 0;
        }

        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (TraceEventSession.IsElevated() != true)
            throw new UnauthorizedAccessException("The isolated ETW smoke must run in an elevated hosted Windows test process.");

        ExpectArgumentFailure(() => EtwProcessObserver.Start(Array.Empty<int>()));
        ExpectArgumentFailure(() => EtwProcessObserver.Start(new[] { 0 }));

        var first = await RunCleanCycle("first");
        Console.WriteLine($"ETW_CLEAN cycle=first pid={first.Pid} start_qpc={first.StartQpc} stop_qpc={first.StopQpc} process_lifetime_ms={first.ProcessLifetimeMs:F3} resume_to_last_dequeue_ms={first.DeliveryMs:F3} start_event_to_callback_ms={first.StartEventToCallbackMs:F3} stop_event_to_callback_ms={first.StopEventToCallbackMs:F3} start_callback_to_queue_attempt_ms={first.StartCallbackToQueueAttemptMs:F3} stop_callback_to_queue_attempt_ms={first.StopCallbackToQueueAttemptMs:F3} start_queue_residence_ms={first.StartQueueResidenceMs:F3} stop_queue_residence_ms={first.StopQueueResidenceMs:F3} start_event_to_dequeue_ms={first.StartEventToDequeueMs:F3} stop_event_to_dequeue_ms={first.StopEventToDequeueMs:F3} kernel_lost={first.KernelLost} queue_dropped={first.QueueDropped}");

        var overflow = await RunOverflowCycle();
        Console.WriteLine($"ETW_OVERFLOW children={overflow.Children} kernel_lost={overflow.KernelLost} queue_dropped={overflow.QueueDropped} coverage_complete={overflow.CoverageComplete}");

        var restarted = await RunCleanCycle("restart");
        Console.WriteLine($"ETW_RESTART pid={restarted.Pid} start_qpc={restarted.StartQpc} stop_qpc={restarted.StopQpc} kernel_lost={restarted.KernelLost} queue_dropped={restarted.QueueDropped}");

        Console.WriteLine("PASS ETW process lifecycle delivery, monotonic QPC ordering, bounded-queue loss accounting and session restart.");
        return 0;
    }

    private static void ExpectArgumentFailure(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Invalid ETW PID allowlist was not rejected before session creation.");
    }

    private sealed record CleanResult(int Pid, long StartQpc, long StopQpc, double DeliveryMs, int KernelLost, long QueueDropped,
        double ProcessLifetimeMs, double StartEventToCallbackMs, double StopEventToCallbackMs,
        double StartCallbackToQueueAttemptMs, double StopCallbackToQueueAttemptMs,
        double StartQueueResidenceMs, double StopQueueResidenceMs,
        double StartEventToDequeueMs, double StopEventToDequeueMs);
    private sealed record OverflowResult(int Children, int KernelLost, long QueueDropped, bool CoverageComplete);

    private static async Task<CleanResult> RunCleanCycle(string label)
    {
        await using var observer = EtwProcessObserver.StartPaused(new[] { Environment.ProcessId }, capacity: 128);
        using var child = SuspendedChild.Create();
        observer.AllowProcessId(child.ProcessId);
        observer.StartProcessing();

        var clock = Stopwatch.StartNew();
        child.Resume();
        var observed = new List<ProcessLifecycleDelivery>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            await foreach (var delivery in observer.ReadAllTimedAsync(deadline.Token))
            {
                if (delivery.Observation.ProcessId != child.ProcessId) continue;
                observed.Add(delivery);
                if (observed.Any(x => x.Observation.Kind == "start") && observed.Any(x => x.Observation.Kind == "stop"))
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException($"ETW {label} cycle did not deliver both process events.");
        }

        clock.Stop();
        child.WaitForExit(TimeSpan.FromSeconds(5));
        var startDelivery = observed.SingleOrDefault(x => x.Observation.Kind == "start")
            ?? throw new InvalidOperationException($"ETW {label} cycle missed process-start.");
        var stopDelivery = observed.SingleOrDefault(x => x.Observation.Kind == "stop")
            ?? throw new InvalidOperationException($"ETW {label} cycle missed process-stop.");
        var start = startDelivery.Observation;
        var stop = stopDelivery.Observation;
        if (start.Sequence >= stop.Sequence || start.Qpc >= stop.Qpc)
            throw new InvalidOperationException("ETW process sequence/QPC ordering regressed.");
        foreach (var delivery in observed)
        {
            var item = delivery.Observation;
            if (item.CallbackQpc < item.Qpc || item.QueueWriteAttemptQpc < item.CallbackQpc
                || delivery.DequeuedQpc < item.QueueWriteAttemptQpc)
                throw new InvalidOperationException("ETW callback/queue/dequeue QPC ordering regressed.");
        }

        var loss = observer.SnapshotLoss();
        if (loss.KernelEventsLost != 0 || loss.CollectorQueueEventsDropped != 0 || !loss.CoverageComplete)
            throw new InvalidOperationException($"Clean ETW cycle has incomplete coverage: {loss}.");
        static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        return new CleanResult(child.ProcessId, start.Qpc, stop.Qpc, clock.Elapsed.TotalMilliseconds,
            loss.KernelEventsLost, loss.CollectorQueueEventsDropped,
            Ms(stop.Qpc - start.Qpc),
            Ms(start.CallbackQpc - start.Qpc), Ms(stop.CallbackQpc - stop.Qpc),
            Ms(start.QueueWriteAttemptQpc - start.CallbackQpc), Ms(stop.QueueWriteAttemptQpc - stop.CallbackQpc),
            Ms(startDelivery.DequeuedQpc - start.QueueWriteAttemptQpc),
            Ms(stopDelivery.DequeuedQpc - stop.QueueWriteAttemptQpc),
            Ms(startDelivery.DequeuedQpc - start.Qpc), Ms(stopDelivery.DequeuedQpc - stop.Qpc));
    }

    private static async Task<OverflowResult> RunOverflowCycle()
    {
        await using var observer = EtwProcessObserver.StartPaused(new[] { Environment.ProcessId }, capacity: 1);
        var children = new List<SuspendedChild>();
        try
        {
            for (int i = 0; i < 8; i++)
            {
                var child = SuspendedChild.Create();
                children.Add(child);
                observer.AllowProcessId(child.ProcessId);
            }

            observer.StartProcessing();
            foreach (var child in children) child.Resume();
            foreach (var child in children) child.WaitForExit(TimeSpan.FromSeconds(8));
            var wait = Stopwatch.StartNew();
            var loss = observer.SnapshotLoss();
            while (loss.CollectorQueueEventsDropped == 0 && wait.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(100);
                loss = observer.SnapshotLoss();
            }
            if (loss.KernelEventsLost < 0)
                throw new InvalidOperationException("ETW kernel event-loss counter is unknown.");
            if (loss.CollectorQueueEventsDropped == 0 || loss.CoverageComplete)
                throw new InvalidOperationException("Bounded ETW queue did not report the induced event overflow.");
            return new OverflowResult(children.Count, loss.KernelEventsLost,
                loss.CollectorQueueEventsDropped, loss.CoverageComplete);
        }
        finally
        {
            foreach (var child in children) child.Dispose();
        }
    }
}
