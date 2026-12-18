using System;
using AwAUI;
using AwAUI.Graphics;

namespace AwA.Lyrics;

internal sealed partial class Player
{
    static readonly Color Ink = Color.Parse("#f8f5ff");
    static readonly Color Accent = Color.Parse("#ff8aca");
    static readonly Color Muted = Color.Parse("#c1bacd");
    static readonly Color StrokeColor = Color.Parse("#fff5fc2c");
    static readonly Stroke Pen = new(1.65f, StrokeCap.Round, StrokeJoin.Round);
    static readonly VectorPath Triangle = new PathBuilder()
        .MoveTo(-4.5f, -6).LineTo(5, 0).LineTo(-4.5f, 6).Close().ToPath();
    static readonly VectorPath Back = new PathBuilder()
        .MoveTo(4.5f, -5.5f).LineTo(-4, 0).LineTo(4.5f, 5.5f).Close().ToPath();
    static readonly VectorPath Closed = new PathBuilder().MoveTo(-3.9f, -1)
        .LineTo(-3.9f, -4).CubicTo(new Point(-3.9f, -9), new Point(3.9f, -9), new Point(3.9f, -4))
        .LineTo(3.9f, -1).ToPath();
    static readonly VectorPath Open = new PathBuilder().MoveTo(-3.9f, -1)
        .LineTo(-3.9f, -4).CubicTo(new Point(-3.9f, -9), new Point(3.9f, -9), new Point(3.9f, -4)).ToPath();
    static readonly LinearGradientBrush Glass = new(new Point(0, 0), new Point(Width, Height),
        new GradientStop[] { new(0, Color.Parse("#242032ec")), new(.52f, Color.Parse("#191822e4")),
            new(1, Color.Parse("#291a2aea")) }.AsSpan());
    static readonly LinearGradientBrush Track = new(new Point(62, 0), new Point(Width - 62, 0),
        new GradientStop[] { new(0, Color.Parse("#ec68ab")), new(1, Color.Parse("#ffc1e4")) }.AsSpan());

    void Draw(DrawingContext dc, Rect box)
    {
        double position = Position;
        var panel = new RoundRect(new Rect(.5f, .5f, _width - 1, Height - 1), 20);
        dc.FillRoundRect(panel, Glass);
        dc.StrokeRoundRect(panel, StrokeColor, new Stroke(1));
        for (int i = 0; i < 5; i++)
        {
            float wave = (float)(.5 + .5 * Math.Sin(position * (6 + i * .8) + 1.6 * i));
            float h = _clock.IsRunning ? 4 + (i == 0 || i == 4 ? 7 : 14) * wave : 4;
            dc.FillRoundRect(new RoundRect(new Rect(21 + 4.5f * i, 22 - h / 2, 2.6f, h), 1.3f), Accent);
        }
        _art.Title(dc, Ink.WithAlpha(.89f));
        for (int i = 0; i < ButtonCount; i++)
        {
            dc.Save();
            dc.Translate(ControlsX + (i + .5f) * ButtonWidth, 22);
            DrawButton(dc, i);
            dc.Restore();
        }
        _art.Lyrics(dc, position, _width);
        float y = Height - 19;
        _art.Time(dc, (int)position, 20, y, Muted);
        _art.Time(dc, (int)Score.Duration, _width - 54, y, Muted);
        float thickness = _hover == Seek || _pressed == Seek ? 4 : 2.5f;
        float progress = (_width - 126) * (float)(position / Score.Duration);
        dc.FillRoundRect(new RoundRect(new Rect(63, y - thickness / 2, _width - 126, thickness), 2), Ink.WithAlpha(.17f));
        if (progress > 0)
            dc.FillRoundRect(new RoundRect(new Rect(63, y - thickness / 2, progress, thickness), 2), Track);
        dc.FillCircle(new Point(63 + progress, y), thickness + 1, Accent);
    }

    void DrawButton(DrawingContext dc, int index)
    {
        bool hover = _hover == index;
        Color color = hover || index == Play ? Ink : Muted;
        if (index == Pin && !_supportsInput) color = Muted.WithAlpha(.32f);
        if (index == Pin && _locked) color = Accent;
        if (hover || index == Play || (index == Pin && _locked))
        {
            var background = index == Quit ? Color.Parse("#ec5683") : index == Pin && _locked ? Accent : Ink;
            dc.FillCircle(default, 13.5f, background.WithAlpha(_pressed == index ? .24f : hover ? .17f : .09f));
        }

        switch (index)
        {
            case Previous:
                dc.FillPath(Back, color);
                dc.DrawLine(new Point(-5.5f, -5.4f), new Point(-5.5f, 5.4f), color, Pen);
                break;
            case Play:
                if (_clock.IsRunning)
                {
                    dc.FillRoundRect(new RoundRect(new Rect(-4, -5.5f, 2.8f, 11), 1), color);
                    dc.FillRoundRect(new RoundRect(new Rect(1.2f, -5.5f, 2.8f, 11), 1), color);
                }
                else dc.FillPath(Triangle, color);
                break;
            case Next:
                dc.FillPath(Triangle, color);
                dc.DrawLine(new Point(5.5f, -5.4f), new Point(5.5f, 5.4f), color, Pen);
                break;
            case Pin:
                dc.StrokePath(_locked ? Closed : Open, color, Pen);
                dc.StrokeRoundRect(new RoundRect(new Rect(-5.5f, -1, 11, 8), 2.4f), color, Pen);
                dc.FillCircle(new Point(0, 2.8f), 1.1f, color);
                break;
            case Quit:
                dc.DrawLine(new Point(-5, -5), new Point(5, 5), color, Pen);
                dc.DrawLine(new Point(-5, 5), new Point(5, -5), color, Pen);
                break;
        }
    }
}
