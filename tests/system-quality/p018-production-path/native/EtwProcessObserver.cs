using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Linq;
using System.Threading.Channels;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;

namespace Godview.P018.Native;

public sealed record ProcessLifecycleObservation(
    long Sequence,
    string Kind,
    int ProcessId,
    int ParentProcessId,
    string ProcessName,
    long Qpc,
    long CallbackQpc,
    long QueueWriteAttemptQpc);

public sealed record ProcessLifecycleDelivery(
    ProcessLifecycleObservation Observation,
    long DequeuedQpc);

public sealed record EtwLossSnapshot(
    int KernelEventsLost,
    long CollectorQueueEventsDropped,
    bool CoverageComplete);

/// <summary>
/// Explicitly started, elevated-only ETW process lifecycle observer.
/// It stores events only for caller-allowlisted PIDs, never command lines or
/// process arguments, and exposes both kernel and collector queue loss.
/// Session activation occurs only through the explicit Start/StartPaused factory.
/// </summary>
public sealed class EtwProcessObserver : IAsyncDisposable
{
    private readonly TraceEventSession _session;
    private readonly Channel<ProcessLifecycleObservation> _events;
    private readonly HashSet<int> _allowedProcessIds;
    private readonly object _allowlistGate = new();
    private Task? _processingTask;
    private int _processingStarted;
    private long _sequence;
    private long _queueDropped;
    private Exception? _processingFailure;
    private int _disposed;

    private EtwProcessObserver(IEnumerable<int> allowedProcessIds, int capacity)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("ETW process collection is Windows-only.");
        if (TraceEventSession.IsElevated() != true)
            throw new UnauthorizedAccessException("ETW kernel process observation requires an elevated isolated test process.");
        if (capacity is < 1 or > 65536)
            throw new ArgumentOutOfRangeException(nameof(capacity));

        _allowedProcessIds = new HashSet<int>();
        var examined = 0;
        foreach (var processId in allowedProcessIds)
        {
            if (++examined > 256 || processId <= 0)
                throw new ArgumentException("A bounded allowlist of positive process IDs is required.", nameof(allowedProcessIds));
            _allowedProcessIds.Add(processId);
            if (_allowedProcessIds.Count > 64)
                throw new ArgumentException("At most 64 process IDs may be allowlisted.", nameof(allowedProcessIds));
        }
        if (_allowedProcessIds.Count == 0)
            throw new ArgumentException("At least one process ID must be allowlisted.", nameof(allowedProcessIds));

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
        try
        {
            // Enable the kernel provider before accessing Source: TraceEventSession.Source
            // implicitly starts a normal session, after which kernel-provider activation is rejected.
            _session.EnableKernelProvider(KernelTraceEventParser.Keywords.Process);
            _session.Source.Kernel.ProcessStart += OnProcessStart;
            _session.Source.Kernel.ProcessStop += OnProcessStop;
        }
        catch
        {
            // Do not leak a partially created kernel session if provider setup fails.
            _session.Dispose();
            throw;
        }

    }

    public static EtwProcessObserver Start(IEnumerable<int> allowedProcessIds, int capacity = 4096)
    {
        var observer = StartPaused(allowedProcessIds, capacity);
        try
        {
            observer.StartProcessing();
            return observer;
        }
        catch
        {
            observer.DisposeAsync().AsTask().GetAwaiter().GetResult();
            throw;
        }
    }

    /// <summary>
    /// Starts the ETW kernel session and enables process events, but defers
    /// consuming the ETW buffer until StartProcessing. This allows a test to
    /// enroll an exact PID before queued process-start events are delivered.
    /// </summary>
    public static EtwProcessObserver StartPaused(IEnumerable<int> allowedProcessIds, int capacity = 4096)
    {
        ArgumentNullException.ThrowIfNull(allowedProcessIds);
        return new EtwProcessObserver(allowedProcessIds, capacity);
    }

    public void StartProcessing()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (Interlocked.CompareExchange(ref _processingStarted, 1, 0) != 0)
            throw new InvalidOperationException("ETW event processing can be started only once.");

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

    public void AllowProcessId(int processId)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (processId <= 0)
            throw new ArgumentOutOfRangeException(nameof(processId));

        lock (_allowlistGate)
        {
            if (_allowedProcessIds.Contains(processId))
                return;
            if (_allowedProcessIds.Count >= 64)
                throw new InvalidOperationException("The ETW process allowlist is full.");
            _allowedProcessIds.Add(processId);
        }
    }

    public IAsyncEnumerable<ProcessLifecycleObservation> ReadAllAsync(
        CancellationToken cancellationToken = default) =>
        _events.Reader.ReadAllAsync(cancellationToken);

    /// <summary>
    /// Returns QPC stamps for callback receipt, queue-write attempt and consumer dequeue.
    /// QueueWriteAttemptQpc is deliberately not called queue admission: TryWrite can fail.
    /// </summary>
    public async IAsyncEnumerable<ProcessLifecycleDelivery> ReadAllTimedAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var observation in _events.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            yield return new ProcessLifecycleDelivery(observation, Stopwatch.GetTimestamp());
    }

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
        lock (_allowlistGate)
        {
            if (!_allowedProcessIds.Contains(data.ProcessID))
                return;
        }

        // TraceEvent instances are reused by the parser. Copy all required
        // scalar/string fields synchronously inside the callback.
#pragma warning disable CS0618 // Exact QPC ticks are required for cross-source ordering.
        var qpc = data.TimeStampQPC;
#pragma warning restore CS0618
        var callbackQpc = Stopwatch.GetTimestamp();
        var observation = new ProcessLifecycleObservation(
            Interlocked.Increment(ref _sequence),
            kind,
            data.ProcessID,
            data.ParentID,
            data.ProcessName ?? string.Empty,
            qpc,
            callbackQpc,
            Stopwatch.GetTimestamp());

        if (!_events.Writer.TryWrite(observation))
            Interlocked.Increment(ref _queueDropped);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        // TraceEventSession.Dispose stops the ETW session (StopOnDispose).
        // The processing task completes the channel only after callbacks quiesce.
        _session.Dispose();

        if (_processingTask is null)
            _events.Writer.TryComplete(_processingFailure);

        if (_processingTask is not null)
        {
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
}
