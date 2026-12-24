using Godot;

namespace GnomeGarden;

/// <summary>
/// Where somebody goes. When nobody asks anything of him, he goes from place to place and looks at things. Otherwise he goes where
/// he was sent, follows the player, or stays. He leaves the others enough room.
/// </summary>
[GlobalClass]
public partial class Wander : Node
{
    /// <summary>He comes so close to somebody and no closer.</summary>
    public const float Near = 1;

    /// <summary>Somebody he follows may go so far before he does, or he would never stand still.</summary>
    private const float Leash = 1.7f;

    /// <summary>Between two who stand next to each other.</summary>
    private const float Room = 1;

    /// <summary>He passes others with so much between them, and begins to step aside so long before.</summary>
    private const float Elbows = 0.7f;
    private const float Foresight = 2;

    /// <summary>In units per second.</summary>
    private const float StepAside = 0.7f;

    private readonly RandomNumberGenerator _random = new();
    private Place? _goal;
    private Visitor? _leader;
    private Vector3 _ledTo;
    private Vector3 _target;
    private bool _isAsked;
    private double _wait = 2;

    [Export]
    public Inhabitant Self { get; set; } = null!;

    [Export]
    public Gnome Gnome { get; set; } = null!;

    /// <summary>He has company, and does not go away by himself.</summary>
    public bool Waits { get; set; }

    /// <summary>He was told to stay, and does until he is asked for something else.</summary>
    public bool Stays { get; private set; }

    public bool IsFollowing => _leader is not null;

    /// <summary>He does something that he was asked for, so talking to him does not stop him.</summary>
    public bool IsBusy => IsFollowing || (_isAsked && Gnome.IsWalking);

    /// <summary>The place he stands at, or null on the way and anywhere else.</summary>
    public Place? At { get; private set; }

    /// <summary>Where he is going, or null when it has no name.</summary>
    public Place? Goal => Gnome.IsWalking ? _goal : null;

    /// <summary>Where he stands, or will stand in a moment.</summary>
    private Vector3 Spot => Gnome.IsWalking ? _target : Gnome.GlobalPosition;

    /// <summary>He has reached a place that he was asked to go to.</summary>
    public event Action<Place>? Reached;

    public override void _Ready()
    {
        Gnome.Stopped += OnStopped;

        // Only real corners stay in his path. Without this it has points on the straight parts too, and he would have to touch
        // each of them, even when somebody stands on it.
        var way = Gnome.GetNode<NavigationAgent3D>("Way");
        (way.SimplifyPath, way.SimplifyEpsilon) = (true, 0.05f);
    }

    public override void _Process(double delta)
    {
        if (_leader is { } leader)
        {
            Follow(leader.Spot);
            return;
        }

        if (Waits || Stays || Gnome.IsWalking || (_wait -= delta) > 0)
        {
            return;
        }

        var places = GetTree().GetNodesInGroup(Place.Group).OfType<Place>().Where(p => p != At && p != _goal && IsFree(p.GlobalPosition)).ToList();
        if (places.Count > 0)
        {
            Visit(places[_random.RandiRange(0, places.Count - 1)]);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Gnome.IsWalking)
        {
            return;
        }

        if (_leader is null && Self.Others.Any(o => !o.Gnome.IsWalking && Flat(o.Gnome.GlobalPosition - _target).Length() < Elbows))
        {
            // Somebody has stopped there meanwhile.
            Go(_target, _target - Gnome.GlobalPosition);
        }

        MakeWay((float)delta);
    }

    /// <param name="isAsked">In the conversation, so that <see cref="Reached"/> tells when he is there.</param>
    public void Visit(Place place, bool isAsked = false)
    {
        Forget();
        (_goal, _isAsked) = (place, isAsked);
        Go(place.GlobalPosition, (place.Sight ?? place).GlobalPosition - place.GlobalPosition);
    }

    public void GoTo(Vector3 point, bool isAsked = false)
    {
        Forget();
        _isAsked = isAsked;
        Go(point, point - Gnome.GlobalPosition);
    }

    /// <summary>He comes to somebody who stands there.</summary>
    public void ComeTo(Vector3 point)
    {
        Forget();
        _isAsked = true;
        if (Flat(point - Gnome.GlobalPosition) is var way && way.Length() > Near)
        {
            Go(point - (way.Normalized() * Near), way);
        }
        else
        {
            Gnome.Stop();
        }
    }

    public void Follow(Visitor leader)
    {
        Forget();
        (_leader, _ledTo) = (leader, Vector3.Inf);
    }

    public void Stay()
    {
        var at = At;
        Forget();
        (Stays, At) = (true, at);
        Gnome.Stop();
    }

    /// <summary>He may do what he likes again.</summary>
    public void GoAbout()
    {
        Forget();
        _wait = 1;
        Gnome.Stop();
    }

    private void Forget() => (_goal, At, _leader, _isAsked, Stays) = (null, null, null, false, false);

    /// <summary>There, or beside it when somebody else stands there or is on the way to it.</summary>
    /// <param name="ahead">Where he will look, so that beside it is not in front of what he wants to see.</param>
    private void Go(Vector3 point, Vector3 ahead)
    {
        _target = FindRoom(point, Flat(ahead).Normalized());
        Gnome.GoTo(_target);
    }

    private Vector3 FindRoom(Vector3 point, Vector3 ahead)
    {
        if (IsFree(point))
        {
            return point;
        }

        // One row after another, each from the middle to the sides.
        var beside = from row in new[] { 0, 1, 2 }
                     from column in new[] { 0, 1, -1, 2, -2 }
                     select point + (((ahead.Cross(Vector3.Up) * column) - (ahead * row)) * Room);
        return beside.Where(b => IsFree(b) && IsOnTheWays(b)).FirstOrDefault(point);
    }

    private bool IsOnTheWays(Vector3 point) => Flat(NavigationServer3D.MapGetClosestPoint(Gnome.GetWorld3D().NavigationMap, point) - point).Length() < 0.05f;

    private bool IsFree(Vector3 point) => Self.Others.All(o => Flat(o.Wander.Spot - point).Length() > Room * 0.9f);

    /// <summary>
    /// When somebody is in his way, he steps aside while he walks on, so nobody can block him for ever. Two who walk towards each other
    /// see the same from both ends, so they step to different sides.
    /// </summary>
    private void MakeWay(float delta)
    {
        var left = Flat(_target - Gnome.GlobalPosition).Length();
        foreach (var other in Self.Others)
        {
            var towards = Flat(Gnome.Velocity - other.Gnome.Velocity);
            if (towards.Length() < 0.3f)
            {
                continue;
            }

            towards = towards.Normalized();
            var (right, away) = (towards.Cross(Vector3.Up), Flat(other.Gnome.GlobalPosition - Gnome.GlobalPosition));
            var (ahead, aside) = (away.Dot(towards), away.Dot(right));
            if (ahead > 0 && ahead < Mathf.Min(left, Foresight) && Mathf.Abs(aside) < Elbows)
            {
                var step = right * (aside > 0 ? -1 : 1) * StepAside * delta;
                Gnome.GlobalPosition += IsOnTheWays(Gnome.GlobalPosition + step) ? step : Vector3.Zero;
            }
        }
    }

    private void Follow(Vector3 spot)
    {
        var away = Flat(spot - Gnome.GlobalPosition);
        if (Gnome.IsWalking && away.Length() < Near && IsFree(Gnome.GlobalPosition))
        {
            Gnome.Stop();
        }
        else if (away.Length() > (Gnome.IsWalking ? Near : Leash) && (!Gnome.IsWalking || spot.DistanceTo(_ledTo) > 0.3f))
        {
            _ledTo = spot;
            Go(spot, away);
        }
    }

    private void OnStopped(bool hasArrived)
    {
        At = hasArrived ? _goal : null;
        if (At is not null)
        {
            Gnome.Watch(At.Sight);
        }
        else if (_leader is not null)
        {
            Gnome.Watch(_leader);
        }

        _wait = hasArrived ? _random.RandfRange(4, 9) : 1;
        if (At is not null && _isAsked)
        {
            _isAsked = false;
            Reached?.Invoke(At);
        }
    }

    private static Vector3 Flat(Vector3 vector) => vector with { Y = 0 };
}
