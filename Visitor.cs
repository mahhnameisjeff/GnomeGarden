using Godot;

namespace GnomeGarden;

/// <summary>
/// The player's place in the garden: a ring of light on the ground, under the mouse. "Come here" and "follow me" mean this
/// place. Where the mouse points at no ground, it is right in front of the camera.
/// </summary>
[GlobalClass]
public partial class Visitor : Node3D
{
    private const float Reach = 25;

    private MeshInstance3D _ring = null!;
    private Vector2? _pointer;
    private double _time;

    [Export]
    public View View { get; set; } = null!;

    /// <summary>On the ground, where somebody can walk.</summary>
    public Vector3 Spot { get; private set; }

    public override void _Ready()
    {
        _ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.27f, OuterRadius = 0.33f, Rings = 40, RingSegments = 8 },
            Scale = new Vector3(1, 0.15f, 1),
            Position = Vector3.Up * 0.05f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1, 0.97f, 0.72f, 0.85f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        };
        AddChild(_ring);
    }

    public override void _Input(InputEvent input)
    {
        if (input is InputEventMouseMotion motion)
        {
            // While the player looks around, the mouse points at nothing.
            _pointer = (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) == 0 ? motion.Position : null;
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseExit)
        {
            _pointer = null;
        }
    }

    public override void _Process(double delta)
    {
        var pointed = _pointer is { } pointer ? FindGround(pointer) : null;
        _ring.Visible = pointed is not null;
        _ring.Scale = new Vector3(1, 0.15f, 1) * (1 + (0.06f * Mathf.Sin((float)(_time += delta) * 3)));
        var from = View.Followed.GlobalPosition;
        var toCamera = (View.Camera.GlobalPosition - from) with { Y = 0 };
        Spot = OnTheWays(pointed ?? (from + (toCamera.Normalized() * 1.6f)));
        GlobalPosition = pointed ?? Spot;
    }

    private Vector3? FindGround(Vector2 pointer)
    {
        var (from, direction) = (View.Camera.ProjectRayOrigin(pointer), View.Camera.ProjectRayNormal(pointer));
        return new Plane(Vector3.Up, 0).IntersectsRay(from, direction) is { } point && point.DistanceTo(from) < Reach ? point : null;
    }

    private Vector3 OnTheWays(Vector3 point)
    {
        var map = GetWorld3D().NavigationMap;
        return NavigationServer3D.MapGetIterationId(map) == 0 ? point : NavigationServer3D.MapGetClosestPoint(map, point) with { Y = 0 };
    }
}
