[Flags]
internal enum PacketFlags:uint { None=0,Discontinuity=1,Silent=2,TimestampError=4 }
internal readonly record struct PacketStamp(long Generation,long Position,long Qpc100ns,int Frames,PacketFlags Flags);

// Single consumer. The owner must serialize Begin, Accept, retirement and reads.
// Positions are first-frame indices. GetBuffer already converts QPC to 100 ns.
// This estimates frequency only. It cannot certify absolute A/V synchronization.
internal sealed class PacketClock
{
    const long Second = 10_000_000, Window = 10 * Second, Spacing = Second / 12;
    const double MaxPpm = 2000, MaxResidual = 6000; // 600 us, synthetic probe budget
    readonly (long Position, long Qpc)[] samples = new (long, long)[121];
    long generation = -1, next, lastQpc, lastPosition, denseSince;
    int streamRate, start, count;
    double slope, intercept;
    internal bool Valid { get; private set; }
    internal bool TimestampValid { get; private set; }
    // Diagnostic estimate includes sparse two-point samples for the legacy probe.
    internal double? DriftPpm { get; private set; }
    internal int Observations => count;

    internal void Begin(long g)
    {
        if (g < 0 || g <= generation) throw new ArgumentException("Generation must advance");
        generation = g;
        streamRate = 0;
        Valid = true;
        ResetTime();
    }

    void ResetTime()
    {
        start = count = 0;
        TimestampValid = false;
        DriftPpm = null;
    }

    internal void Invalidate()
    {
        Valid = false;
        ResetTime();
    }

    // Caller supplies current time in the same QPC domain, never raw Stopwatch ticks.
    internal bool TryGetDrift(long g, long now100ns, out double ppm)
    {
        ppm = 0;
        if (g != generation || !Valid || !TimestampValid || count < 20 || lastQpc - denseSince < 2 * Second ||
            DriftPpm is not double value || now100ns < lastQpc ||
            now100ns - lastQpc > Second / 4 || lastQpc - samples[start].Qpc < 2 * Second)
            return false;
        ppm = value;
        return true;
    }

    // Conditional frequency bound, not a measurement of absolute clock offset.
    // Requires constant frequency and an independently established upper bound
    // on the error of each first-frame timestamp. Both endpoints can be wrong
    // in opposite directions. A smooth bias can pass every residual check.
    internal bool TryGetBoundedDrift(long g, long now100ns, long timestampError100ns,
        double tolerancePpm, out double ppm, out double errorPpm)
    {
        ppm = 0;
        errorPpm = double.PositiveInfinity;
        if (timestampError100ns < 0 || !double.IsFinite(tolerancePpm) || tolerancePpm < 0 ||
            !TryGetDrift(g, now100ns, out double estimate)) return false;
        var first = samples[start];
        double nominal = Ticks(lastPosition - first.Position);
        double elapsed = lastQpc - first.Qpc;
        double radius = 2.0 * timestampError100ns;
        if (elapsed <= radius) return false;
        double low = (nominal / (elapsed + radius) - 1) * 1e6;
        double high = (nominal / (elapsed - radius) - 1) * 1e6;
        errorPpm = Math.Max(Math.Abs(estimate - low), Math.Abs(estimate - high)) + 1e-6;
        if (errorPpm > tolerancePpm) return false;
        ppm = estimate;
        return true;
    }

    double Ticks(long frames) => frames * (double)Second / streamRate;

    internal bool Accept(PacketStamp p, int rate)
    {
        if (!Valid || p.Generation != generation) return false;
        if (rate <= 0 || p.Frames <= 0 || p.Position < 0 || p.Position > long.MaxValue - p.Frames ||
            (p.Flags & ~(PacketFlags.Silent | PacketFlags.TimestampError)) != 0 ||
            (streamRate != 0 && (rate != streamRate || p.Position != next)))
        {
            Invalidate();
            return false;
        }
        streamRate = rate;
        next = p.Position + p.Frames;
        long q = p.Qpc100ns;
        if ((p.Flags & PacketFlags.TimestampError) != 0 || q < 0)
        {
            ResetTime();
            return true;
        }

        if (TimestampValid)
        {
            long elapsed = q - lastQpc;
            double expected = Ticks(p.Position - lastPosition);
            // Check even packets skipped by decimation. A bad clock need not lose audio.
            if (elapsed <= 0 || elapsed > Window ||
                Math.Abs(elapsed - expected) > 2 * MaxResidual + .0021 * expected ||
                (DriftPpm.HasValue && Math.Abs((q - samples[start].Qpc) -
                    (intercept + slope * Ticks(p.Position - samples[start].Position))) > MaxResidual))
            {
                ResetTime();
                return true;
            }
        }
        if (!TimestampValid || q - lastQpc > Second / 4) denseSince = q;
        lastQpc = q;
        lastPosition = p.Position;
        TimestampValid = true;
        bool changed = false;
        while (count > 0 && q - samples[start].Qpc > Window)
        {
            start = (start + 1) % samples.Length;
            count--;
            changed = true;
        }
        if (count == 0 || q - samples[(start + count - 1) % samples.Length].Qpc >= Spacing)
        {
            if (count == samples.Length)
            {
                start = (start + 1) % samples.Length;
                count--;
            }
            samples[(start + count++) % samples.Length] = (p.Position, q);
            changed = true;
        }
        if (changed) Fit();
        return true;
    }

    void Fit()
    {
        DriftPpm = null;
        var origin = samples[start];
        if (count < 2 || samples[(start + count - 1) % samples.Length].Qpc - origin.Qpc < Second)
            return;

        // Subtract integer origins before conversion, even near Int64.MaxValue.
        // Rebuild sums on each window change to avoid accumulating roundoff for hours.
        double x = 0, y = 0, xx = 0, xy = 0;
        for (int i = 1; i < count; i++)
        {
            var point = samples[(start + i) % samples.Length];
            double a = Ticks(point.Position - origin.Position), b = point.Qpc - origin.Qpc;
            x += a;
            y += b;
            xx += a * a;
            xy += a * b;
        }
        slope = (xy - x * y / count) / (xx - x * x / count);
        intercept = (y - slope * x) / count;
        double ppm = (1 / slope - 1) * 1_000_000;
        if (!double.IsFinite(ppm) || Math.Abs(ppm) > MaxPpm)
        {
            ResetTime();
            return;
        }
        for (int i = 0; i < count; i++)
        {
            var point = samples[(start + i) % samples.Length];
            double error = (point.Qpc - origin.Qpc) - (intercept + slope * Ticks(point.Position - origin.Position));
            if (Math.Abs(error) > MaxResidual)
            {
                ResetTime();
                return;
            }
        }
        DriftPpm = ppm;
    }
}
