using System;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Render;
using AwAUI.Text;

namespace AwA.Lyrics;

internal static class Score
{
    public const double Seconds = 4;
    public const double Transition = .36;
    public static readonly string[] Lines =
    [
        "月亮把信投进了海里",
        "晚风拆开蓝色的信封",
        "潮汐轻轻念着你的名字",
        "一字一句落进我梦里",
        "等到远方的灯塔眨眼",
        "我把回信写在浪花里",
        "沿着星光慢慢游向你",
        "天亮前我们再见一面",
    ];

    public static double Duration => Seconds * Lines.Length;
}

internal sealed class Artwork : IDisposable
{
    static readonly string[] Families = ["Noto Sans CJK SC", "Source Han Sans SC", "Microsoft YaHei", "sans-serif"];
    static readonly string[] Digits = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ":"];
    readonly TextLayout[] _digits = new TextLayout[Digits.Length];
    readonly TextLayout _title;
    readonly Row[] _rows = new Row[Score.Lines.Length];

    public Artwork(TextEngine engine, int width, double scale)
    {
        _title = Shape(engine, "夜航来信", 14, 580, 1.1f);
        for (int i = 0; i < Digits.Length; i++) _digits[i] = Shape(engine, Digits[i], 12, 500, 0);
        using var raster = new SoftwareRenderBackend { RasterThreads = 1 };
        float size = MathF.Min(35, (width - 54) / 11f);
        for (int i = 0; i < _rows.Length; i++)
        {
            var text = Score.Lines[i];
            _rows[i] = new Row(raster, Shape(engine, text, size, 650, 1.4f), scale, text.Length, i);
        }
    }

    static TextLayout Shape(TextEngine engine, string text, float size, int weight, float spacing) =>
        engine.CreateLayout(text, new ParagraphStyle
        {
            WhiteSpace = WhiteSpace.NoWrap,
            TextStyle = new TextStyle
            {
                FontFamilies = Families, FontSize = size, FontWeight = weight, LetterSpacing = spacing,
            },
        });

    public void Title(DrawingContext dc, Color color) =>
        _title.Paint(dc, new Point(48, 22 - _title.Height * .5f), new Paint(color));

    public void Time(DrawingContext dc, int seconds, float left, float centerY, Color color)
    {
        for (int i = 0; i < 5; i++)
        {
            int digit = i switch
            {
                0 => seconds / 600,
                1 => seconds / 60 % 10,
                2 => 10,
                3 => seconds / 10 % 6,
                _ => seconds % 10,
            };
            var label = _digits[digit];
            label.Paint(dc, new Point(left + 4 - label.Width * .5f, centerY - label.Height * .5f), new Paint(color));
            left += i == 2 ? 4 : 7;
        }
    }

    public void Lyrics(DrawingContext dc, double seconds, int width)
    {
        int line = (int)(seconds / Score.Seconds);
        double local = seconds - line * Score.Seconds;
        float remaining = (float)Math.Max(0, 1 - local / Score.Transition);
        float shift = remaining * remaining * remaining;
        float center = width * .5f;
        dc.Save();
        dc.ClipRect(new Rect(0, 39, width, 136), antiAlias: false);
        for (int offset = -2; offset <= 1; offset++)
        {
            float distance = offset + shift;
            float visibility = Math.Clamp(2 - MathF.Abs(distance), 0, 1);
            if (visibility <= 0) continue;
            var row = _rows[(line + offset + _rows.Length) % _rows.Length];
            float focus = Math.Clamp(1 - MathF.Abs(distance), 0, 1);
            float y = 106 + 45 * distance;
            float zoom = .585f + .415f * focus;
            float time = offset == 0 ? (float)local : offset < 0 ? (float)Score.Seconds : 0;
            row.Draw(dc, center, y, zoom, focus, visibility, time);
        }
        dc.Restore();
    }

    public void Dispose()
    {
        foreach (var row in _rows) row.Dispose();
    }

    // 每行仅排版一次。四种绘制结果共用一张图，逐帧只移动、裁剪和混合已上传的纹理。
    sealed class Row : IDisposable
    {
        const float Padding = 16;
        static readonly Filter Soft = new(FilterOperation.Blur(1.65f));
        static readonly Filter Near = new(FilterOperation.Blur(3.2f));
        static readonly Filter Far = new(FilterOperation.Blur(6.2f));
        static readonly Color Pink = Color.FromRgb(255, 127, 199);
        readonly float[] _edges, _beats;
        readonly Bitmap _atlas;
        readonly int _height;
        readonly float _w, _h;
        readonly int _count;

        public Row(SoftwareRenderBackend raster, TextLayout layout, double resolution, int count, int index)
        {
            _count = count;
            _edges = new float[count + 1];
            _beats = new float[count + 1];
            // 这组原创短句的每个字均为单个 BMP 汉字，按排版的光标位置计算扫光边界。
            for (int i = 0; i <= count; i++)
                _edges[i] = Padding + layout.GetCaretRect(new TextPosition(i)).X;
            _edges[^1] = Padding + layout.Width;
            for (int i = 1; i <= count; i++)
                _beats[i] = _beats[i - 1] + (i == count ? 1.8f : (i + index) % 4 == 0 ? 1.26f : .88f);
            for (int i = 0; i < count; i++) _beats[i] = .055f + 3.78f * _beats[i] / _beats[^1];
            _beats[^1] = 3.835f;

            int w = (int)Math.Ceiling((layout.Width + 2 * Padding) * resolution);
            _height = (int)Math.Ceiling((layout.Height + 2 * Padding) * resolution);
            _w = (float)(w / resolution);
            _h = (float)(_height / resolution);
            using var dc = new DrawingContext();
            var stops = new GradientStop[]
            {
                new(0, Color.FromRgb(255, 94, 181)),
                new(1, Color.FromRgb(255, 176, 223)),
            };
            var accent = new LinearGradientBrush(new Point(Padding, 0),
                new Point(Padding + layout.Width, 0), stops.AsSpan());
            for (int i = 0; i < 4; i++)
            {
                dc.Save();
                dc.Translate(0, i * _h);
                var origin = new Point(Padding, Padding);
                var bounds = new Rect(0, 0, _w, _h);
                dc.ClipRect(bounds);
                switch (i)
                {
                    case 0:
                        layout.Paint(dc, origin, new Paint(Color.White));
                        break;
                    case 1:
                        layout.Paint(dc, origin, new Paint(accent));
                        break;
                    case 2:
                        PaintBlur(dc, layout, origin, bounds, Soft, Color.White, 1);
                        break;
                    case 3:
                        PaintBlur(dc, layout, origin, bounds, Far, Pink, .58f);
                        PaintBlur(dc, layout, origin, bounds, Near, Pink, .78f);
                        break;
                }
                dc.Restore();
            }
            var size = new PixelSize(w, 4 * _height);
            using var target = (BitmapRenderTarget)raster.CreateOffscreenTarget(size, resolution);
            target.Render(dc.Finish(), new RenderOptions(Color.Transparent));
            _atlas = new Bitmap(size);
            target.Bitmap.CopyTo(_atlas);
        }

        static void PaintBlur(DrawingContext dc, TextLayout layout, Point origin, Rect bounds, Filter filter,
            Color color, float opacity)
        {
            dc.PushLayer(new LayerOptions(opacity, BlendMode.SrcOver, bounds, filter));
            layout.Paint(dc, origin, new Paint(color));
            dc.PopLayer();
        }

        public void Draw(DrawingContext dc, float x, float y, float zoom, float focus, float visibility, float time)
        {
            float width = _w * zoom, height = _h * zoom;
            var target = new Rect(x - width / 2, y - height / 2, width, height);
            if (focus < 1) DrawPart(dc, 2, target, .48f * visibility * (1 - focus));
            if (focus <= 0) return;

            int word = 0;
            while (word < _count - 1 && time >= _beats[word + 1]) word++;
            float p = Math.Clamp((time - _beats[word]) / (_beats[word + 1] - _beats[word]), 0, 1);
            float left = target.X + _edges[word] * zoom;
            float right = target.X + _edges[word + 1] * zoom;
            float head = left + (right - left) * p;
            if (time <= _beats[0]) head = target.Left;
            if (time >= _beats[^1]) head = target.Right;

            // 轮廓连续铺底。用很窄的软边削弱扫光末端，避免每帧重新模糊或在两种字色间留缝。
            DrawPart(dc, 0, target, .72f * focus);
            if (head <= target.Left) return;
            float halo = focus * .57f;
            DrawPart(dc, 3, target, halo, target.Left, head - 3);
            for (int i = 0; i < 4; i++)
                DrawPart(dc, 3, target, halo * (.875f - i * .25f), head - 3 + i * 3, head + i * 3);
            float pulse = .48f * MathF.Sin(p * MathF.PI);
            if (pulse > 0) DrawPart(dc, 3, target, pulse * focus, left - 3, right + 3);
            DrawPart(dc, 1, target, focus, target.Left, head - .75f);
            DrawPart(dc, 1, target, .5f * focus, head - .75f, head + .75f);
        }

        void DrawPart(DrawingContext dc, int part, Rect target, float alpha, float left = -1e4f, float right = 1e4f)
        {
            float start = MathF.Max(left, target.Left);
            float end = MathF.Min(right, target.Right);
            if (start >= end || alpha <= 0) return;
            // 固定纹理源区。移动裁剪框即可扫光，变更源区会为每一帧重新生成缩小级别。
            bool clipped = start > target.Left || end < target.Right;
            if (clipped)
            {
                dc.Save();
                dc.ClipRect(new Rect(start, target.Y, end - start, target.Height), antiAlias: false);
            }
            var src = new Rect(0, part * _height, _atlas.Size.Width, _height);
            dc.DrawImage(_atlas, src, target, ImageSampling.Linear, alpha);
            if (clipped) dc.Restore();
        }

        public void Dispose() => _atlas.Dispose();
    }
}
