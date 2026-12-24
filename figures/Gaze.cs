using Godot;

namespace GnomeGarden;

/// <summary>Where somebody looks. The head turns there, whatever way its bone lies in the model.</summary>
public sealed class Gaze
{
    /// <summary>So far ahead there is something to look at when there is nothing else.</summary>
    private const float Ahead = 3;

    private readonly Node3D _owner;
    private readonly Body _body;
    private readonly Node3D _sight = new() { TopLevel = true };

    public Gaze(Node3D owner, Body body)
    {
        (_owner, _body) = (owner, body);
        owner.AddChild(_sight);
        _sight.GlobalPosition = Straight;
        if (!body.HasHead)
        {
            return;
        }

        // The directions of the body as the bone sees them. The side of the bone that is closest to the face has to point at the thing.
        var seen = body.Skeleton.GetBoneGlobalRest(body.Head).Basis.Orthonormalized().Inverse() * body.Directions;
        var (ahead, up) = (seen.X, seen.Y);
        var face = (int)ahead.Abs().MaxAxisIndex();
        up[face] = 0;
        var pointing = Vector3.Zero;
        pointing[face] = Mathf.Sign(ahead[face]);
        Tilt = Mathf.Atan2(pointing.Dot(seen.Y), pointing.Dot(ahead));
        var turning = new LookAtModifier3D
        {
            BoneName = body.Skeleton.GetBoneName(body.Head),
            ForwardAxis = (SkeletonModifier3D.BoneAxis)((face * 2) + (ahead[face] < 0 ? 1 : 0)),
            PrimaryRotationAxis = up.Abs().MaxAxisIndex(),
            UseAngleLimitation = true,
            SymmetryLimitation = true,
            PrimaryLimitAngle = Mathf.DegToRad(130),
            SecondaryLimitAngle = Mathf.DegToRad(50),
        };
        body.Skeleton.AddChild(turning);
        turning.TargetNode = turning.GetPathTo(_sight);
        turning.ModificationProcessed += () => Head = body.Skeleton.GlobalTransform * body.Skeleton.GetBoneGlobalPose(body.Head) * new Transform3D(seen, Vector3.Zero);
    }

    /// <summary>The head as it is turned now. The face points along x.</summary>
    public Transform3D Head { get; private set; }

    /// <summary>How much higher than the face the bone points, in radians.</summary>
    public float Tilt { get; }

    private Vector3 Straight => _owner.GlobalPosition + (_owner.GlobalBasis * new Vector3(0, _body.EyeHeight, -Ahead));

    /// <summary>To be called in every step of the physics.</summary>
    /// <param name="what">Null looks straight ahead.</param>
    public void Follow(Node3D? what, float delta)
    {
        _sight.GlobalPosition = _sight.GlobalPosition.Lerp(what?.GlobalPosition ?? Straight, 1 - Mathf.Exp(-6 * delta));
        if (!_body.HasHead)
        {
            Head = _owner.GlobalTransform * new Transform3D(new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), Vector3.Up * _body.EyeHeight);
        }
    }
}
