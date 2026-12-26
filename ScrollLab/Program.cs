using System;
using System.IO;
using AwAUI;
using AwAUI.Desktop;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.UI;
using ScrollLab;

using var builder = AwAppBuilder.Create().ConfigureHost(host =>
{
    // 仅调试用的无头窗口不声明平台偏好。桌面窗口直接使用当前后端的默认值。
    if (host.Window is HeadlessWindow && host.Pipeline.DefaultScrollPhysics == ScrollPhysics.None)
        host.Pipeline.DefaultScrollPhysics = OperatingSystem.IsMacOS() ? ScrollPhysics.Elastic : ScrollPhysics.Overpan;
});
static void Configure(WindowOptions options)
{
    options.Title = "AwAUI · Scroll Lab";
    options.Size = new Size(520, 800);
    options.MinWidth = 320;
    options.MinHeight = 570;
}
if (args.Length is 3 or 4 && args[0] == "--record")
{
    int fps = args.Length == 4 ? int.Parse(args[3]) : 60;
    int mode = int.Parse(args[2]);
    var platform = new HeadlessPlatform { DefaultInterpolatePreciseWheel = OperatingSystem.IsWindows() };
    var app = new App();
    using var host = builder.UsePlatform(platform).UseSoftwareRenderer().UseWindow(Configure).CreateHost(app);
    var clock = new ManualUIClock();
    host.Root.Clock = clock;
    host.RunFrame();
    var window = (HeadlessWindow)host.Window;
    app.Select(mode == 4 ? 0 : mode);
    host.RunFrame();
    using var output = File.Create(args[1]);
    Console.WriteLine("frame,t_ms,gesture,offset_x,max_x,width,overpan_x,offset_y,max_y,height,overpan_y,album,track");
    long ticks = 0;
    int phase = -1;
    static string Key(ScrollPhysics physics) => physics == ScrollPhysics.Elastic ? "elastic"
        : physics == ScrollPhysics.Stretch ? "stretch" : physics == ScrollPhysics.Overpan ? "overpan" : "none";
    for (int i = 0; i < fps * 16; i++)
    {
        int next = i / (2 * fps);
        if (next != phase)
        {
            phase = next;
            if (mode == 4)
            {
                var (scope, preset) = phase switch
                {
                    0 => (0, 2), 1 => (1, 3), 2 => (0, 1), 3 => (1, 0),
                    4 => (2, 2), 5 => (0, 3), 6 => (2, 0), _ => (0, 0)
                };
                app.ChooseScope(scope);
                app.Select(preset);
            }
            app.Replay(phase);
        }
        long end = (long)Math.Round((i + 1) * (double)TimeSpan.TicksPerSecond / fps);
        clock.Advance(TimeSpan.FromTicks(end - ticks));
        ticks = end;
        host.RunFrame();
        output.Write(window.Framebuffer!.ToRgbaUnpremultiplied());
        var albums = app.Albums;
        var list = app.List;
        double x = albums.OffsetX, maxX = albums.MaxOffset.X;
        double y = list.OffsetY, maxY = list.MaxOffset.Y;
        double ox = x - Math.Clamp(x, 0, maxX);
        double oy = y - Math.Clamp(y, 0, maxY);
        var global = host.Pipeline.DefaultScrollPhysics;
        Console.WriteLine(FormattableString.Invariant($"{i},{clock.Now.TotalMilliseconds:F4},{phase},{x:F5},{maxX:F3},{albums.ViewportSize.Width:F3},{ox:F5},{y:F5},{maxY:F3},{list.ViewportSize.Height:F3},{oy:F5},{Key(albums.Physics ?? global)},{Key(list.Physics ?? global)}"));
    }
    return 0;
}
return builder.Run<App>(args, Configure);
