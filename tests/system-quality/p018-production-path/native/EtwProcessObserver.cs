using System.Collections.Generic;
using System.Linq;
using System.Threading.Channels;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;

namespace Godview.P018.Native;

public sealed record ProcessLifecycleObservation(
    long Sequence,
    string Kind,
    int ProcessId,
    int ParentProcessId,
    string ProcessName,
    long Qpc);

public sealed record EtwLossSnapshot(
    int KernelEventsLost,
    long CollectorQueueEventsDropped,
    bool CoverageComplete);

/// <summary>
/// Explicitly started, elevated-only ETW process lifecycle observer.
/// It stores events only for caller-allowlisted PIDs, never command lines or
/// process arguments, and exposes both kernel and collector queue loss.
/// Constructing this type does not start an ETW session.
/// </summary>
public sealed class EtwProcessObserver : IAsyncDisposable
{
    private readonly TraceEventSession _session;
    private readonly Channel<ProcessLifecycleObservation> _events;
    private readonly HashSet<int> _allowedProcessIds;
    private readonly Task _processingTask;
    private long _sequence;
    private long _queueDropped;
    private Exception? _processingFailure;
    private int _disposed;

    private EtwProcessObserver(IEnumerable<int> allowedProcessIds, int capacity)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("ETW process collection is Windows-only.");
        if (!TraceEventSession.IsElevated())
            throw new UnauthorizedAccessException("ETW kernel process observation requires an elevated isolated test process.");
        if (capacity is < 1 or > 65536)
            throw new ArgumentOutOfRangeException(nameof(capacity));

        _allowedProcessIds = allowedProcessIds.ToHashSet();
        if (_allowedProcessIds.Count is < 1 or > 64 || _allowedProcessIds.Any(pid => pid <= 0))
            throw new ArgumentException("A bounded allowlist of positive process IDs is required.", nameof(allowedProcessIds));

        _events = Channel.CreateBounded<ProcessLifecycleObservation>(
            new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });

        var sessionName = "Godview.P018.Process." + Guid.NewGuid().ToString("N");
        _session = new TraceEventSession(sessionName);
        _session.Source.Kernel.ProcessStart += OnProcessStart;
        _session.Source.Kernel.ProcessStop += OnProcessStop;
        _session.EnableKernelProvider(KernelTraceEventParser.Keywords.Process);

        _processingTask = Task.Run(() =>
        {
            try
            {
                _session.Source.Process();
            }
            catch (ObjectDisposedException)
            {
                // Expected when the owning test scope disposes the session.
            }
            catch (Exception error)
            {
                _processingFailure = error;
            }
            finally
            {
                _events.Writer.TryComplete(_processingFailure);
            }
        });
    }

    public static EtwProcessObserver Start(IEnumerable<int> allowedProcessIds, int capacity = 4096)
    {
        ArgumentNullException.ThrowIfNull(allowedProcessIds);
        return new EtwProcessObserver(allowedProcessIds, capacity);
    }

    public IAsyncEnumerable<ProcessLifecycleObservation> ReadAllAsync(
        CancellationToken cancellationToken = default) =>
        _events.Reader.ReadAllAsync(cancellationToken);

    public EtwLossSnapshot SnapshotLoss()
    {
        int kernelLost;
        try
        {
            kernelLost = _session.EventsLost;
        }
        catch
        {
            // Unknown loss accounting is not a complete-coverage result.
            kernelLost = -1;
        }

        var queueDropped = Interlocked.Read(ref _queueDropped);
        return new EtwLossSnapshot(
            kernelLost,
            queueDropped,
            kernelLost == 0 && queueDropped == 0 && _processingFailure is null);
    }

    private void OnProcessStart(ProcessTraceData data) => Publish("start", data);

    private void OnProcessStop(ProcessTraceData data) => Publish("stop", data);

    private void Publish(string kind, ProcessTraceData data)
    {
        if (!_allowedProcessIds.Contains(data.ProcessID))
            return;

        // TraceEvent instances are reused by the parser. Copy all required
        // scalar/string fields synchronously inside the callback.
        var observation = new ProcessLifecycleObservation(
            Interlocked.Increment(ref _sequence),
            kind,
            data.ProcessID,
            data.ParentID,
            data.ProcessName ?? string.Empty,
            data.TimeStampQPC);

        if (!_events.Writer.TryWrite(observation))
            Interlocked.Increment(ref _queueDropped);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        try
        {
            // TraceEventSession.Dispose stops the ETW session (StopOnDispose).
            _session.Dispose();
        }
        finally
        {
            _events.Writer.TryComplete();
        }

        try
        {
            await _processingTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new TimeoutException("ETW process observer did not quiesce within five seconds.");
        }
    }
}
