using Godot;

namespace GnomeGarden;

/// <summary>The camera: it follows whom the player is with, and turns with the right mouse button or the arrow keys.</summary>
[GlobalClass]
public partial class View : Node3D
{
    private const float Closest = 2.6f;
    private const float Farthest = 20;

    /// <summary>The layer of what is too large to look through a hole in it, like the crown of the tree.</summary>
    public const uint BlocksView = 4;

    /// <summary>To see his face while he talks.</summary>
    public const float TalkingDistance = 4.6f;

    private float _shownDistance;

    /// <summary>Where it left somebody, and how much of the way to the next one it has gone, from 0 to 1.</summary>
    private Vector3 _left;
    private float _gone = 1;

    public Camera3D Camera { get; private set; } = null!;

    /// <summary>Comes closer until it is off again.</summary>
    public bool IsClose { get; set; }

    public Gnome Followed { get; private set; } = null!;

    /// <summary>In degrees: around him, and down from above.</summary>
    [Export]
    public Vector2 Angle { get; set; } = new(25, 24);

    [Export]
    public float Distance { get; set; } = 9;

    public override void _Ready()
    {
        Camera = GetNode<Camera3D>("Camera");
        _shownDistance = Distance;
    }

    /// <summary>Goes over to somebody else, and is with the first one at once.</summary>
    public void Follow(Gnome somebody)
    {
        var isFirst = Followed is null;
        (Followed, _left, _gone) = (somebody, GlobalPosition, 0);
        if (isFirst)
        {
            Jump(Angle, Distance);
        }
    }

    /// <summary>Goes there at once instead of following slowly.</summary>
    public void Jump(Vector2 angle, float distance)
    {
        (Angle, Distance, GlobalPosition, _gone) = (angle, distance, Target, 1);
        Place(1);
        _shownDistance = FreeDistance();
        Place(1);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0:
                Turn(new Vector2(-motion.Relative.X, motion.Relative.Y) * 0.3f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                Distance = Mathf.Max(Closest, Distance * 0.88f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                Distance = Mathf.Min(Farthest, Distance / 0.88f);
                break;
        }
    }

    public override void _Process(double delta)
    {
        // While the player writes, the arrow keys move in the text.
        if (GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            Turn(Input.GetVector("ui_left", "ui_right", "ui_down", "ui_up") * 90 * (float)delta);
        }

        Place((float)delta);
    }

    /// <summary>Goes in front of what blocks the view. Under the crown of the tree there is no room for that, so there the hole has to do.</summary>
    private float FreeDistance()
    {
        var wanted = IsClose ? Mathf.Min(Distance, TalkingDistance) : Distance;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(GlobalPosition, GlobalPosition + (GlobalBasis.Z * (wanted + 0.5f)), BlocksView));
        var free = hit.Count == 0 ? wanted : hit["position"].AsVector3().DistanceTo(GlobalPosition) - 0.5f;
        return Mathf.Min(wanted, Mathf.Max(Closest, free));
    }

    /// <summary>His chest, however tall he is.</summary>
    private Vector3 Target => Followed.GlobalPosition + (Vector3.Up * (0.607f * Followed.Height));

    private void Turn(Vector2 by) => Angle = new Vector2(Mathf.Wrap(Angle.X + by.X, 0, 360), Mathf.Clamp(Angle.Y + by.Y, 6, 75));

    private void Place(float delta)
    {
        if (_gone < 1)
        {
            // The farther, the longer, but never so long that one has to wait for it.
            _gone = Mathf.Min(1, _gone + (delta / Mathf.Min(1.8f, 0.7f + (0.07f * _left.DistanceTo(Target)))));
            GlobalPosition = _left.Lerp(Target, Mathf.SmoothStep(0, 1, _gone));
        }
        else
        {
            GlobalPosition = GlobalPosition.Lerp(Target, 1 - Mathf.Exp(-5 * delta));
        }

        Rotation = new Vector3(Mathf.DegToRad(-Angle.Y), Mathf.DegToRad(Angle.X), 0);
        _shownDistance = Mathf.Lerp(_shownDistance, FreeDistance(), 1 - Mathf.Exp(-8 * delta));
        Camera.Position = new Vector3(0, 0, _shownDistance);
    }
}
