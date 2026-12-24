using Godot;

namespace GnomeGarden;

/// <summary>
/// Somebody in the garden, by default the gnome: he walks where he is sent, around whatever is in the way, and looks at things.
/// </summary>
public partial class Gnome : CharacterBody3D
{
    private const float TurnSpeed = 7;

    private static readonly StringName PlaceForShaders = "gnome_place";

    /// <summary>The ways through the garden leave room for somebody a little wider than that.</summary>
    private const float WidestBody = 0.36f;

    /// <summary>Without getting any closer for so long, he gives up.</summary>
    private const double Patience = 2;

    /// <summary>A little lower than his own height.</summary>
    private const float JumpSpeed = 2.9f;

    private NavigationAgent3D _way = null!;
    private Body _body = null!;
    private Gaze _gaze = null!;
    private Node3D? _watched;
    private bool _turnsFully;
    private float _closest;
    private double _stuckFor;
    private float _bodyAngle;

    /// <summary>How often he still jumps.</summary>
    private int _jumps;

    /// <summary>His speed without the waddle.</summary>
    private Vector3 _pace;

    /// <summary>In units per second. The animation keeps up with it.</summary>
    [Export]
    public float Speed { get; set; } = 0.85f;

    /// <summary>What he looks like. Null is the gnome in Gnome.tscn.</summary>
    [Export]
    public Figure? Figure { get; set; }

    /// <summary>The camera is on him, so whatever stands in front of him gets a hole. Only one of all can have that.</summary>
    [Export]
    public bool IsInView { get; set; } = true;

    public Face Face { get; private set; } = null!;

    /// <summary>His head as it is turned now. The face points along x.</summary>
    public Transform3D HeadPlace => _gaze.Head;

    /// <summary>From the ground to his highest point.</summary>
    public float Height => _body.Figure.Height;

    /// <summary>The place for a speech bubble.</summary>
    public Vector3 AboveHead => GlobalPosition + (Vector3.Up * (Height + 0.1f));

    /// <summary>He has stopped: true when he is where he was sent, false when he could not get there or was stopped.</summary>
    public event Action<bool>? Stopped;

    public bool IsWalking { get; private set; }

    public override void _Ready()
    {
        _way = GetNode<NavigationAgent3D>("Way");
        _body = Dress();
        _gaze = new Gaze(this, _body);
        Face = new Face { Body = _body, Tilt = _gaze.Tilt };
        _body.Skeleton.AddChild(Face);
        _bodyAngle = GlobalRotation.Y;
    }

    /// <summary>Sends him there, or as close to it as he can get.</summary>
    public void GoTo(Vector3 target)
    {
        var map = _way.GetNavigationMap();
        var path = NavigationServer3D.MapGetPath(map, GlobalPosition, target, optimize: true);
        _way.TargetPosition = path.Length > 0 ? path[^1] : GlobalPosition;
        (IsWalking, _closest, _stuckFor, _watched) = (true, float.MaxValue, 0, null);
    }

    public void Stop()
    {
        if (IsWalking)
        {
            End(false);
        }
    }

    /// <summary>He jumps so many times, one after another.</summary>
    public void Jump(int times) => _jumps = times;

    /// <summary>Turns his head, and his body when it is far to the side. Null looks straight ahead. Walking somewhere ends it.</summary>
    /// <param name="fully">Turns the body all the way, as one does to talk with somebody.</param>
    public void Watch(Node3D? what, bool fully = false) => (_watched, _turnsFully) = (what, fully);

    public override void _Process(double delta)
    {
        if (IsInView)
        {
            RenderingServer.GlobalShaderParameterSet(PlaceForShaders, GlobalPosition + (Vector3.Up * (Height / 2)));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Move(delta);
        _gaze.Follow(IsWalking ? null : _watched, (float)delta);
        _bodyAngle = Mathf.LerpAngle(_bodyAngle, WantedAngle(), 1 - Mathf.Exp(-TurnSpeed * (float)delta));
        GlobalRotation = new Vector3(0, _bodyAngle, 0);
        _body.Moves.Go(_pace.Length(), (float)delta);
    }

    /// <summary>Takes the model of the figure instead of the gnome, when there is one.</summary>
    private Body Dress()
    {
        var gnome = GetNode<Node3D>("Model");
        if (Figure is null || Body.Make(this, Figure) is not { } body)
        {
            return Body.Of(this, gnome);
        }

        gnome.Free();
        body.Model.Name = "Model";
        var (solid, height) = (GetNode<CollisionShape3D>("Solid"), Figure.Height);
        solid.Shape = new CapsuleShape3D { Radius = Mathf.Min(0.2f * height, WidestBody), Height = 0.86f * height };
        solid.Position = Vector3.Up * (0.43f * height);
        return body;
    }

    private void Move(double delta)
    {
        var (wanted, push) = (Vector3.Zero, 1f);
        if (IsWalking && NavigationServer3D.MapGetIterationId(_way.GetNavigationMap()) > 0)
        {
            var left = _way.DistanceToTarget();
            _stuckFor = left < _closest - 0.02f ? 0 : _stuckFor + delta;
            _closest = Mathf.Min(_closest, left);
            if (_way.IsNavigationFinished())
            {
                End(true);
            }
            else if (_stuckFor > Patience && !IsOnDetour())
            {
                End(false);
            }
            else
            {
                wanted = (_way.GetNextPathPosition() - GlobalPosition) with { Y = 0 };
                wanted = wanted.Normalized() * Speed;
                push = _body.Moves.Push();
            }
        }

        // He starts and stops within a step instead of at once.
        _pace = _pace.MoveToward(wanted, (float)delta * 5);
        var fall = Velocity.Y - (9.8f * (float)delta);
        if (IsOnFloor())
        {
            fall = _jumps > 0 ? JumpSpeed : -0.5f;
            _jumps = Math.Max(0, _jumps - 1);
        }

        Velocity = (_pace * push) with { Y = fall };
        MoveAndSlide();
    }

    /// <summary>Around the pond, the way leads away from the target at first. That counts as getting on as long as he moves.</summary>
    private bool IsOnDetour() => new Vector2(GetRealVelocity().X, GetRealVelocity().Z).Length() > Speed * (1 - _body.Figure.Waddle) * 0.5f;

    private void End(bool hasArrived)
    {
        IsWalking = false;
        Stopped?.Invoke(hasArrived);
    }

    private float WantedAngle()
    {
        if (_pace.Length() > 0.1f)
        {
            return AngleTo(_pace);
        }

        if (_watched is { } watched && !IsWalking)
        {
            // The head goes first, and the body follows when that is not comfortable.
            var angle = AngleTo(watched.GlobalPosition - GlobalPosition);
            if (Mathf.Abs(Mathf.AngleDifference(_bodyAngle, angle)) > Mathf.DegToRad(_turnsFully || !_body.HasHead ? 8 : 35))
            {
                return angle;
            }
        }

        return _bodyAngle;
    }

    private static float AngleTo(Vector3 direction) => Mathf.Atan2(-direction.X, -direction.Z);
}
