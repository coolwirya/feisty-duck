using System;
using System.Threading;

namespace FeistyDuck.Platform;

/// <summary>Lightweight performance counters, written to the log every 15 s (helps diagnose CPU use).</summary>
public static class Stats
{
    static long _framesArrived, _analyses, _analysisTicks, _yunetRuns, _renders, _renderTicks;
    static long _lastFlush = Environment.TickCount64;
    public static string FrameInfo = "";

    public static void FrameArrived() => Interlocked.Increment(ref _framesArrived);
    public static void Analysis(long ticks) { Interlocked.Increment(ref _analyses); Interlocked.Add(ref _analysisTicks, ticks); }
    public static void YuNet() => Interlocked.Increment(ref _yunetRuns);
    public static void Render(long ticks) { _renders++; _renderTicks += ticks; }

    public static void MaybeFlush()
    {
        long now = Environment.TickCount64;
        if (now - _lastFlush < 15000) return;
        double secs = (now - _lastFlush) / 1000.0;
        _lastFlush = now;
        long a = Interlocked.Exchange(ref _analyses, 0);
        double ms(long t) => t * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        Log.Info(
            $"perf: camera {FrameInfo}, {Interlocked.Exchange(ref _framesArrived, 0) / secs:F1} frames/s | " +
            $"analysis {a / secs:F1}/s avg {(a == 0 ? 0 : ms(Interlocked.Exchange(ref _analysisTicks, 0)) / a):F1} ms " +
            $"(yunet runs {Interlocked.Exchange(ref _yunetRuns, 0)}) | " +
            $"render {_renders / secs:F1}/s avg {(_renders == 0 ? 0 : ms(_renderTicks) / _renders):F2} ms");
        _renders = 0;
        _renderTicks = 0;
    }
}
