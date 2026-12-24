using Godot;

namespace GnomeGarden;

/// <summary>A speech bubble over somebody's head. The words appear as fast as they are spoken.</summary>
[GlobalClass]
public partial class Bubble : Panel
{
    private const float Widest = 400;
    private const float TailLength = 20;
    private const float Edge = 12;

    /// <summary>How long the last words stay when nothing follows.</summary>
    private const double Lingering = 2.5;

    private static readonly Color Ink = new(0.16f, 0.12f, 0.17f);

    private Label _text = null!;
    private Vector2 _tip;
    private double _shownFor;
    private double _seconds;
    private double _hidesIn = double.PositiveInfinity;
    private bool _isThinking;

    /// <summary>Where the head is, in the garden.</summary>
    public Vector3 Head { get; set; }

    /// <summary>What it says, also the part that has not appeared yet. Empty when there is nothing to see.</summary>
    public string Words => Visible && !_isThinking ? _text.Text : "";

    public override void _Ready()
    {
        _text = GetNode<Label>("Text");
        Visible = false;
    }

    /// <param name="seconds">How long it takes to say it.</param>
    public void Say(string text, double seconds)
    {
        // The pause at the end belongs to the time, but not to the words.
        Show(text, isThinking: false);
        (_shownFor, _seconds) = (0, Math.Max(0.1, (seconds * 0.95) - 0.2));
    }

    public void Think()
    {
        Show("...", isThinking: true);
        _shownFor = 0;
    }

    /// <summary>The words stay for a moment, all of them.</summary>
    public void Finish()
    {
        if (_isThinking)
        {
            Clear();
        }
        else if (Visible && double.IsPositiveInfinity(_hidesIn))
        {
            _hidesIn = Lingering;
        }
    }

    public void Clear() => Visible = false;

    public override void _Process(double delta)
    {
        if (!Visible || GetViewport().GetCamera3D() is not { } camera)
        {
            return;
        }

        if ((_hidesIn -= delta) <= 0)
        {
            Clear();
            return;
        }

        _shownFor += delta;
        _text.VisibleRatio = _isThinking ? (((int)(_shownFor * 3) % 3) + 1) / 3f : (float)Math.Min(1, _shownFor / _seconds);
        _tip = camera.UnprojectPosition(Head);
        var room = GetViewportRect().Size;
        var corner = _tip - new Vector2(Size.X / 2, Size.Y + TailLength);
        Position = corner.Clamp(new Vector2(Edge, Edge), (room - Size - new Vector2(Edge, Edge + TailLength)).Max(new Vector2(Edge, Edge))).Round();
        QueueRedraw();
    }

    /// <summary>The tail, over the lower edge of the panel. It points at the head as far as it can.</summary>
    public override void _Draw()
    {
        var x = Mathf.Clamp(_tip.X - Position.X, 34, Mathf.Max(34, Size.X - 34));
        var tip = new Vector2(Mathf.Clamp(_tip.X - Position.X, x - 24, x + 24), Size.Y + TailLength - 4);
        var (left, right) = (new Vector2(x - 11, Size.Y - 3), new Vector2(x + 11, Size.Y - 3));
        DrawColoredPolygon([left, right, tip], ((StyleBoxFlat)GetThemeStylebox("panel")).BgColor);
        DrawPolyline([left + new Vector2(0, 1.5f), tip, right + new Vector2(0, 1.5f)], Ink, 3, antialiased: true);
    }

    private void Show(string text, bool isThinking)
    {
        (_isThinking, _hidesIn) = (isThinking, double.PositiveInfinity);

        // As wide as the words, up to a limit, and then as many lines as it takes. Measured here, because a label that
        // breaks its lines by itself goes by the width it had before.
        var (font, size) = (_text.GetThemeFont("font"), _text.GetThemeFontSize("font_size"));
        var wide = Mathf.Min(Widest, Mathf.Ceil(font.GetStringSize(text, fontSize: size).X) + 2);
        var lines = Mathf.RoundToInt(font.GetMultilineStringSize(text, width: wide, fontSize: size).Y / font.GetHeight(size));
        var paper = GetThemeStylebox("panel");
        _text.Text = text;
        _text.VisibleRatio = 0;
        _text.Position = paper.GetOffset();
        var room = new Vector2(wide, (lines * font.GetHeight(size)) + ((lines - 1) * _text.GetThemeConstant("line_spacing")));
        _text.Size = room;
        Size = room + paper.GetMinimumSize();
        Visible = true;
    }
}
