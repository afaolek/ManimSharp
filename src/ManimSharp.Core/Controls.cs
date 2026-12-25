using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Something that reacts to the mouse in the preview window.</summary>
public interface IControl
{
    bool Hit(Vector3 at);
    void Press(Vector3 at);
    void Drag(Vector3 at);
}

/// <summary>A knob on a line. Read Value from an updater to make a drawing follow it.</summary>
public class Slider : VGroup, IControl
{
    private readonly float _step;
    private float _value;

    public float Min { get; }
    public float Max { get; }

    public Slider(float min = 0, float max = 1, float? value = null, float length = 3, float step = 0)
    {
        (Min, Max, _step) = (min, max, step);
        Add(new Line(new(-length / 2, 0, 0), new(length / 2, 0, 0)) { StrokeWidth = 6 },
            new Dot(radius: 0.14f) { FillColor = Rgba.Yellow });
        FixedInFrame = true;
        Value = value ?? min;
    }

    public float Value
    {
        get => _value;
        set
        {
            var v = _step > 0 ? Min + MathF.Round((value - Min) / _step) * _step : value;
            _value = Math.Clamp(v, Min, Max);
            var line = Submobjects[0];
            Submobjects[1].MoveTo(Vector3.Lerp(line.Start, line.End, (_value - Min) / (Max - Min)));
        }
    }

    public bool Hit(Vector3 at)
    {
        var (min, max) = Bounds();
        return at.X >= min.X - 0.15f && at.X <= max.X + 0.15f && at.Y >= min.Y - 0.15f && at.Y <= max.Y + 0.15f;
    }

    public void Press(Vector3 at) => Drag(at);

    public void Drag(Vector3 at)
    {
        var line = Submobjects[0];
        var along = line.End - line.Start;
        Value = Min + Vector3.Dot(at - line.Start, along) / along.LengthSquared() * (Max - Min);
    }
}

/// <summary>
/// A box that runs your code when clicked. Add a label to it if you like. The code should change
/// values or objects; do not call Play or Wait in it.
/// </summary>
public class Button : VGroup, IControl
{
    private readonly Action _click;

    public Button(Action onClick, float width = 1.6f, float height = 0.6f)
    {
        _click = onClick;
        Add(new RoundedRectangle(width, height, 0.15f) { FillColor = Rgba.FromHex(0x444444), FillOpacity = 1 });
        FixedInFrame = true;
    }

    public bool Hit(Vector3 at)
    {
        var (min, max) = Submobjects[0].Bounds();
        return at.X >= min.X && at.X <= max.X && at.Y >= min.Y && at.Y <= max.Y;
    }

    public void Press(Vector3 at) => _click();
    public void Drag(Vector3 at) { }
}

public class Checkbox : VGroup, IControl
{
    private bool _checked;

    public Checkbox(bool isChecked = false, float size = 0.5f)
    {
        var tick = new VMobject { StrokeColor = Rgba.Green, StrokeWidth = 8 };
        tick.SetAsCorners(new(-size * 0.3f, 0, 0), new(-size * 0.05f, -size * 0.28f, 0), new(size * 0.35f, size * 0.3f, 0));
        Add(new Square(size), tick);
        FixedInFrame = true;
        Checked = isChecked;
    }

    public bool Checked
    {
        get => _checked;
        set => Submobjects[1].Opacity = (_checked = value) ? 1 : 0;
    }

    public bool Hit(Vector3 at)
    {
        var (min, max) = Submobjects[0].Bounds();
        return at.X >= min.X && at.X <= max.X && at.Y >= min.Y && at.Y <= max.Y;
    }

    public void Press(Vector3 at) => Checked = !Checked;
    public void Drag(Vector3 at) { }
}
