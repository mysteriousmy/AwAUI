using System.Diagnostics;
using AwAUI.Headless;
using AwAUI.Platform;
using static AwAUI.UI.UnitTests.ScrollSupport;

namespace AwAUI.UI.UnitTests;

public class LocalScrollMeasurements
{
    [Fact]
    public void ScrollInputProbe()
    {
        var output = Environment.GetEnvironmentVariable("SCROLL_PROBE_OUT");
        if (output is null) return;
        using var writer = File.CreateText(output);
        writer.WriteLine("gesture,rows,n,inputB,frameB,p50us,p95us,p99us,frameMeanUs,releaseFrames,idle");
        Run(writer, "linux-pad-x", horizontal: true, inferred: true);
        Run(writer, "linux-pad-y", inferred: true);
        Run(writer, "linux-wayland-x", horizontal: true);
        Run(writer, "win-pad-x", horizontal: true, interpolate: true);
        Run(writer, "win-pad-y", interpolate: true);
        Run(writer, "win-touch-x", horizontal: true, touch: true, interpolate: true);
        Run(writer, "win-touch-y", touch: true, interpolate: true);
        Run(writer, "ios-pad-x", horizontal: true, physics: ScrollPhysics.Elastic);
        Run(writer, "android-touch-x", horizontal: true, touch: true, physics: ScrollPhysics.Stretch);
        Run(writer, "local-elastic-x", horizontal: true, local: ScrollPhysics.Elastic);
        Run(writer, "inrange", interpolate: true, inRange: true);
    }

    static void Run(TextWriter writer, string mode, bool horizontal = false, bool touch = false, bool inferred = false,
        bool interpolate = false, bool inRange = false, ScrollPhysics? physics = null, ScrollPhysics? local = null)
    {
        const int n = 1600, warmup = 1600, rows = 320;
        const double dt = 1000.0 / 120;
        var c = new ScrollController { Physics = local };
        var platform = new HeadlessPlatform { DefaultTrackpadBounce = true, DefaultInterpolatePreciseWheel = interpolate };
        using var host = CreateHost(platform, new ListApp { Rows = rows, Controller = c }, w: 320, h: 240,
            css: horizontal ? ScrollSupport.Css + " .row { width: 600px; }" : ScrollSupport.Css);
        var window = (HeadlessWindow)host.Window;
        var clock = new ManualUIClock();
        host.Root.Clock = clock;
        if (physics is not null) host.Pipeline.DefaultScrollPhysics = physics;
        host.RunFrame();
        var at = new Point(85, 74);
        Point Along(float position) => at + (horizontal ? new Point(position, 0) : new Point(0, position));
        if (inRange) { c.JumpTo(0, 2040); host.RunFrame(); }
        if (touch)
        {
            Pointer(window, RawPointerEventType.Down, at, PointerType.Touch, 7, PointerButtons.Left, PointerButtons.Left, 0);
            Pointer(window, RawPointerEventType.Move, Along(14), PointerType.Touch, 7, buttons: PointerButtons.Left, ms: 8);
        }
        double[] elapsed = new double[n];
        long inBytes = 0, frameBytes = 0;
        double frameMicros = 0, peak = 0;
        float previous = 0;
        for (int i = 0; i < n + warmup; i++)
        {
            double ms = 16 + i * dt;
            float current = (float)(48 - 36 * Math.Cos(i * Math.PI / 16));
            float delta = previous - current;
            previous = current;
            var phase = inferred ? ScrollPhase.None : i == 0 ? ScrollPhase.Began : ScrollPhase.Changed;
            long t0 = Stopwatch.GetTimestamp(), mem = GC.GetAllocatedBytesForCurrentThread();
            if (touch)
                Pointer(window, RawPointerEventType.Move, Along(14 + current), PointerType.Touch, 7, buttons: PointerButtons.Left, ms: ms);
            else
                window.TrackpadScroll(at, horizontal ? 0 : delta, horizontal ? delta : 0, phase,
                    timestamp: TimeSpan.FromMilliseconds(ms), device: PointerType.Touch);
            long mid = GC.GetAllocatedBytesForCurrentThread(), t1 = Stopwatch.GetTimestamp();
            Step(host, clock, dt);
            long after = GC.GetAllocatedBytesForCurrentThread(), t2 = Stopwatch.GetTimestamp();
            if (i < warmup) continue;
            peak = Math.Max(peak, Math.Abs(horizontal ? c.MotionX : c.MotionY));
            inBytes += mid - mem;
            frameBytes += after - mid;
            elapsed[i - warmup] = (t2 - t0) * 1e6 / Stopwatch.Frequency;
            frameMicros += (t2 - t1) * 1e6 / Stopwatch.Frequency;
        }
        if (touch)
            Pointer(window, RawPointerEventType.Up, Along(14 + previous), PointerType.Touch, 7, PointerButtons.Left, ms: 32000);
        else if (!inferred)
            window.TrackpadScroll(at, 0, 0, ScrollPhase.Ended, device: PointerType.Touch);
        int end = 0;
        while ((host.Pipeline.NeedsAnimationFrame || c.IsScrolling) && end < 500) { Step(host, clock, dt); end++; }
        Step(host, clock, 1550);
        bool idle = !c.IsScrolling && !host.Pipeline.NeedsAnimationFrame && !c.HasStretch;
        Array.Sort(elapsed);
        writer.WriteLine(FormattableString.Invariant($"{mode},{rows},{n},{(double)inBytes / n:F2},{(double)frameBytes / n:F2},{elapsed[n / 2]:F2},{elapsed[n * 95 / 100]:F2},{elapsed[n * 99 / 100]:F2},{frameMicros / n:F2},{end},{idle}"));
        writer.Flush();
        Assert.True(peak > 5);
        Assert.True(idle);
        if (!inRange) Assert.Equal(0, horizontal ? c.MotionX : c.MotionY);
    }
}
