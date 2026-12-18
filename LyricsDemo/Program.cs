using System;
using System.Diagnostics;
using System.Linq;
using AwAUI;
using AwAUI.Desktop;
using AwAUI.Platform;
using AwAUI.UI;
using AwAUI.Wayland;

namespace AwA.Lyrics;

internal static class Program
{
    static int Main(string[] args)
    {
        if (args.Contains("--help"))
        {
            Console.WriteLine("AwA.Lyrics [--locked] [--paused] [--normal] [--software] [--output NAME] [--frames N]");
            return 0;
        }

        int frames = 0;
        int count = Array.IndexOf(args, "--frames");
        if (count >= 0 && (count + 1 >= args.Length || !int.TryParse(args[count + 1], out frames)
            || frames is < 60 or > 100000 || args.Contains("--paused"))) return 2;
        int outputIndex = Array.IndexOf(args, "--output");
        if (outputIndex >= 0 && outputIndex + 1 >= args.Length) return 2;
        string? output = outputIndex >= 0 ? args[outputIndex + 1] : Environment.GetEnvironmentVariable("AWAUI_TEST_OUTPUT");

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AWAUI_LINUX_BACKEND")))
            Environment.SetEnvironmentVariable("AWAUI_LINUX_BACKEND", "wayland");
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AWAUI_RENDERER")))
            Environment.SetEnvironmentVariable("AWAUI_RENDERER", "vulkan");

        var platform = DesktopPlatform.Create();
        using var lifetime = platform as IDisposable;
        var display = output is null ? platform.Screens?.Primary : platform.Screens?.All.FirstOrDefault(s => s.Name == output);
        if (output is not null && display is null)
        {
            Console.Error.WriteLine($"找不到显示器 {output}。");
            return 2;
        }
        var area = display?.WorkingArea ?? new Rect(0, 0, 1280, 720);
        int width = (int)Math.Clamp(area.Width - 28, 300, Player.Width);
        var origin = new Point(area.Left + MathF.Round((area.Width - width) / 2),
            area.Top + MathF.Max(0, area.Height - Player.Height - 50));
        bool normal = args.Contains("--normal");
        using var player = new Player(width, !args.Contains("--paused"), frames);
        using var builder = AwAppBuilder.Create()
            .UsePlatform(platform)
            .UseGpuRenderer(!args.Contains("--software"))
            .UseDefaultTextEngine()
            .UseStyleSheet("root { background-color:transparent; }")
            .UseWindow(options =>
            {
                options.Title = "夜航来信 · 悬浮歌词";
                options.AppId = "awaui-lyrics";
                options.Size = new Size(width, Player.Height);
                options.Decorations = WindowDecorations.None;
                options.TransparentBackground = true;
                options.Backdrop = WindowBackdrop.Vibrancy;
                options.BackdropCornerRadius = 20;
                options.ShowActivated = false;
                options.CanActivate = false;
                if (normal) return;
                options.Position = origin;
                options.DesktopLayer = new DesktopLayerOptions { Output = display?.Name };
            })
            .ConfigureHost((host, context) => player.Attach(host, context, args.Contains("--locked")));
        int status = builder.Run(player);
        return frames > 0 && !player.Finished ? 1 : status;
    }
}

internal sealed partial class Player : Component, IDisposable
{
    internal const int Width = 720, Height = 204;
    const int ButtonWidth = 34, ButtonCount = 5;
    const int Previous = 0, Play = 1, Next = 2, Pin = 3, Quit = 4;
    const int Seek = 5, Drag = 6;
    readonly Ref<Element> _surface = new();
    readonly Stopwatch _clock = new();
    readonly FrameSample? _sample;
    readonly bool _autoplay;
    readonly int _width;
    UIHost _host = null!;
    Artwork _art = null!;
    WindowImpl Window => _host.Window;
    WindowInputRegion _controls = null!;
    bool _layer, _locked, _supportsInput;
    int _hover = -1, _pressed = -1;
    double _offset;
    Point _grab, _dragOrigin;
    bool _dragged;
    int ControlsX => _width - ButtonWidth * ButtonCount - 14;
    public bool Finished { get; private set; }

    public Player(int width, bool autoplay, int frames)
    {
        _width = width;
        _autoplay = autoplay;
        if (!autoplay) _offset = Score.Transition;
        if (frames > 0) _sample = new FrameSample(frames);
    }

    public void Attach(UIHost host, DesktopHostContext context, bool locked)
    {
        _host = host;
        host.ClearColor = Color.Transparent;
        _layer = (Window.Capabilities & WindowCapabilities.DesktopLayer) != 0;
        _supportsInput = _layer && (Window.Capabilities & WindowCapabilities.InputRegion) != 0;
        _controls = new WindowInputRegion(new Rect(ControlsX, 5, ButtonCount * ButtonWidth, 34));
        if (!_layer)
        {
            Console.WriteLine("普通窗口模式。合成器负责窗口定位，穿透已关闭。");
            // 平铺式合成器可能分配更大的客户区，透明空白处不应挡住下方的输入。
            if ((Window.Capabilities & WindowCapabilities.InputRegion) != 0)
                Window.SetInputRegion(new WindowInputRegion(new Rect(0, 0, _width, Height)));
            Window.NonClientHitTest = p => p.Y < 42 && p.X < ControlsX
                ? WindowHitTestKind.Caption : WindowHitTestKind.Default;
        }
        if (locked) SetLocked(true);
        _art = new Artwork(context.TextEngine, _width, Math.Clamp(Window.RenderScale, 1.25, 2));
        host.FrameCompleted += OnFrame;
        if (_autoplay) _clock.Start();
        Console.WriteLine($"platform={context.Platform.Name} layer={_layer} size={_width}x{Height} " +
            $"origin={Window.Position} locked={_locked} playing={_clock.IsRunning}");
    }

    protected override Node Build() => new PaintSurface
    {
        Id = "lyrics",
        Ref = _surface,
        Width = _width,
        Height = Height,
        Style = $"display:block;width:{_width}px;height:{Height}px;",
        Draw = Draw,
        OnPointerDown = Down,
        OnPointerMove = Move,
        OnPointerUp = Up,
        OnPointerLeave = _ => Hover(-1),
        OnPointerCancel = _ => { _pressed = -1; Hover(-1); Repaint(); },
    };

    void Repaint() => _surface.Current?.MarkDirty(ElementDirtyFlags.Paint);

    double Position => (_offset + _clock.Elapsed.TotalSeconds) % Score.Duration;

    void OnFrame(UIHost host)
    {
        if (!host.LastFrame.Rendered) return;
        if (_sample?.Observe(host) == true)
        {
            Finished = true;
            Window.Close();
            return;
        }
        if (_clock.IsRunning) Repaint();
    }

    void Hover(int button)
    {
        if (_hover == button) return;
        _hover = button;
        Repaint();
    }

    int Hit(Point p)
    {
        if (p.Y >= 5 && p.Y < 39 && p.X >= ControlsX && p.X < ControlsX + ButtonWidth * ButtonCount)
            return (int)((p.X - ControlsX) / ButtonWidth);
        if (_locked) return -1;
        if (p.Y >= Height - 31 && p.X >= 55 && p.X <= _width - 55) return Seek;
        return _layer ? Drag : -1;
    }

    void Down(PointerEvent e)
    {
        if (e.Button != PointerButtons.Left && e.PointerType == PointerType.Mouse) return;
        _pressed = Hit(e.Position);
        if (_pressed < 0) return;
        _surface.Current?.SetPointerCapture(e.PointerId);
        _grab = e.Position;
        _dragOrigin = Window.Position;
        _dragged = false;
        if (_pressed == Seek) Scrub(e.Position.X);
        Repaint();
    }

    void Move(PointerEvent e)
    {
        if (_pressed == Drag)
        {
            if (e.PointerType == PointerType.Mouse && (e.Buttons & PointerButtons.Left) == 0)
            {
                _pressed = -1;
                _surface.Current?.ReleasePointerCapture(e.PointerId);
                return;
            }
            DragTo(e.Position, released: false);
            return;
        }
        if (_pressed == Seek) Scrub(e.Position.X);
        Hover(Hit(e.Position));
    }

    void DragTo(Point local, bool released)
    {
        // Wayland 隐式抓取以按下时的原点为准。把实时边距再加进去会重复计算位移。
        Point origin = Window is WaylandWindow ? _dragOrigin : Window.Position;
        Point delta = local - _grab;
        if (!_dragged && MathF.Abs(delta.X) < 4 && MathF.Abs(delta.Y) < 4) return;
        _dragged = true;
        var next = origin + delta;
        // 换屏会重建角色并结束抓取，等松开时再切换。任何情况下都让控制栏留在可见区域内。
        var screens = Window.Screens;
        var screen = (released ? screens?.FromPoint(origin + local) : null) ?? screens?.FromWindow(Window);
        if (screen is not null)
        {
            var bounds = screen.WorkingArea;
            float x = Math.Clamp(next.X, MathF.Min(bounds.Left, bounds.Right - _width), bounds.Right - _width);
            float y = Math.Clamp(next.Y, bounds.Top, MathF.Max(bounds.Top, bounds.Bottom - Height));
            next = new Point(x, y);
        }
        Window.SetPosition(next);
    }

    void Up(PointerEvent e)
    {
        int button = _pressed;
        _pressed = -1;
        _surface.Current?.ReleasePointerCapture(e.PointerId);
        if (button == Drag && _dragged)
        {
            DragTo(e.Position, released: true);
            Console.WriteLine($"origin={Window.Position}");
        }
        else if (Hit(e.Position) == button)
        {
            switch (button)
            {
                case Previous: Jump(-1); break;
                case Next: Jump(1); break;
                case Play:
                    if (_clock.IsRunning) _clock.Stop();
                    else _clock.Start();
                    Console.WriteLine($"playing={_clock.IsRunning} at={Position:F3}");
                    break;
                case Pin: SetLocked(!_locked); break;
                case Quit: Window.Close(); return;
                case Seek: Console.WriteLine($"seek={Position:F3}"); break;
            }
        }
        Repaint();
    }

    void SetLocked(bool value)
    {
        if (!_supportsInput || !Window.SetInputRegion(value ? _controls : null)) return;
        _locked = value;
        Console.WriteLine($"locked={_locked}");
    }

    void Jump(int delta)
    {
        double line = Math.Floor(Position / Score.Seconds) + delta;
        SeekTo((line * Score.Seconds + Score.Duration + (_clock.IsRunning ? 0 : Score.Transition)) % Score.Duration);
        Console.WriteLine($"jump={Position:F3}");
    }

    void Scrub(float x) => SeekTo(Score.Duration * Math.Clamp((x - 63) / (_width - 126), 0, .99999));

    void SeekTo(double seconds)
    {
        bool playing = _clock.IsRunning;
        _clock.Reset();
        _offset = seconds;
        if (playing) _clock.Start();
        Repaint();
    }

    public void Dispose()
    {
        _clock.Stop();
        if (_host is not null) _host.FrameCompleted -= OnFrame;
        _art?.Dispose();
    }
}

internal sealed class FrameSample(int count)
{
    readonly double[] _intervals = new double[count];
    readonly double[] _raster = new double[count];
    int _index = -45;
    long _start, _last, _allocated, _dropped;

    public bool Observe(UIHost host)
    {
        long now = Stopwatch.GetTimestamp();
        if (_index < 0)
        {
            if (++_index == 0)
            {
                Console.WriteLine($"renderer={host.BackendName} scale={host.Window.RenderScale} pixels={host.Window.Surface.Size}");
                _start = _last = Stopwatch.GetTimestamp();
                _allocated = GC.GetAllocatedBytesForCurrentThread();
                _dropped = host.DroppedFrames;
            }
            return false;
        }
        _intervals[_index] = Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds;
        _last = now;
        _raster[_index++] = host.LastFrame.RasterMs;
        if (_index < count) return false;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - _allocated;
        Array.Sort(_intervals);
        Array.Sort(_raster);
        Console.WriteLine($"frames={count} fps={count / Stopwatch.GetElapsedTime(_start, now).TotalSeconds:F1} " +
            $"intervalP50={_intervals[count / 2]:F3}ms intervalP95={_intervals[count * 95 / 100]:F3}ms " +
            $"intervalP99={_intervals[count * 99 / 100]:F3}ms rasterP95={_raster[count * 95 / 100]:F3}ms " +
            $"dropped={host.DroppedFrames - _dropped} bytes/frame={bytes / count}");
        return true;
    }
}
