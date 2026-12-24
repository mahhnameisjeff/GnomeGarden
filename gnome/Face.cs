using Godot;

namespace GnomeGarden;

/// <summary>What he does besides talking.</summary>
public enum Bearing
{
    Normal,
    Listening,
    Thinking,
}

/// <summary>
/// Moves the mouth, the brows, the head and the arms while he talks, on top of the animation that plays. The gnome has no mouth,
/// but his beard hides that. What another model does not have, the head does instead.
/// </summary>
[GlobalClass]
public partial class Face : SkeletonModifier3D
{
    /// <summary>Of the whole model, for somebody without a head to move. It would fall over with more.</summary>
    private const float Leaning = 0.4f;

    private Skeleton3D _skeleton = null!;
    private int _beard;
    private int _jaw;
    private int _leftBrow;
    private int _rightBrow;
    private int _leftArm;
    private int _rightArm;
    private int _leftForearm;
    private int _rightForearm;
    private Shapes? _open;
    private Shapes? _angry;
    private Shapes? _worried;
    private Shapes? _raised;

    /// <summary>How much of the voice and of the mood the head shows.</summary>
    private float _nod = 0.07f;
    private float _moody = 1;
    private float _leaning = 1;

    private float[] _loudness = [];
    private int _perSecond = 1;
    private double _spokenFor = double.PositiveInfinity;
    private double _seconds;
    private double _time;
    private float _mouth;
    private float _talking;
    private Pose _pose;

    public Body Body { get; init; } = null!;

    /// <summary>How much higher than the face the bone of the head points, in radians.</summary>
    public float Tilt { get; init; }

    public Mood Mood { get; private set; }

    public Bearing Bearing { get; set; }

    /// <summary>How far the mouth is open, or the beard is down, from 0 to 1.</summary>
    public float Mouth => _mouth;

    /// <param name="loudness">Of the sentence, from 0 to 1.</param>
    public void Say(float[] loudness, int perSecond, double seconds, Mood mood) =>
        (_loudness, _perSecond, _seconds, _spokenFor, Mood) = (loudness, perSecond, seconds, 0, mood);

    /// <summary>The last sentence is over, or was interrupted.</summary>
    public void StopTalking() => _spokenFor = double.PositiveInfinity;

    public void CalmDown() => Mood = Mood.Calm;

    public override void _Ready()
    {
        _skeleton = GetSkeleton();
        (_beard, _leftBrow, _rightBrow) = (_skeleton.FindBone("beard_2"), _skeleton.FindBone("lef_eyebrow"), _skeleton.FindBone("right_eyebrow"));
        (_leftArm, _rightArm, _leftForearm, _rightForearm) = (_skeleton.FindBone("left_arm"), _skeleton.FindBone("right_arm"), _skeleton.FindBone("left_arm.001"), _skeleton.FindBone("right_arm.001"));

        // The names are those of ARKit, of Ready Player Me, of VRoid and of whoever makes it by hand.
        _open = Shapes.Find(Body.Model, "jawopen", "mouthopen", "visemeaa", "vaa", "mtha", "aa", "ah", "a");
        _angry = Shapes.Both(Shapes.Find(Body.Model, "browdownleft", "browdownl", "brwangry", "browsangry", "browangry"), Shapes.Find(Body.Model, "browdownright", "browdownr"));
        _worried = Shapes.Find(Body.Model, "browinnerup", "brwsorrow", "browssad", "browsad");
        _raised = Shapes.Both(Shapes.Find(Body.Model, "browouterupleft", "browouterupl", "brwsurprised", "browsup", "browup"), Shapes.Find(Body.Model, "browouterupright", "browouterupr"));
        _jaw = _open is null && Names.Find(Enumerable.Range(0, _skeleton.GetBoneCount()).Select(_skeleton.GetBoneName), "jaw") is { } jaw ? _skeleton.FindBone(jaw) : -1;
        if (_beard < 0 && _jaw < 0 && _open is null)
        {
            _nod = 0.12f;
        }

        if (_leftBrow < 0 && (_angry ?? _worried ?? _raised) is null)
        {
            _moody = 2;
        }

        _leaning = Body.HasHead ? 1 : Leaning;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        _time += delta;
        _spokenFor += delta;
        var isTalking = _spokenFor < _seconds;
        var moment = (int)(_spokenFor * _perSecond);
        var loud = isTalking && moment < _loudness.Length ? _loudness[moment] : 0;

        // Opens at once and closes a little slower, like a mouth.
        _mouth = Mathf.Lerp(_mouth, loud, Ease(loud > _mouth ? 40 : 18, delta));
        _talking = Mathf.Lerp(_talking, isTalking ? 1 : 0, Ease(4, delta));
        var mood = Pose.Of(Mood);
        _pose = _pose.Towards(mood with { Up = mood.Up * _moody, Tilt = mood.Tilt * _moody } + Pose.Of(Bearing), Ease(7, delta));

        // The directions of the body: forward, up and to the right.
        var (forward, up, side) = (Body.Directions.X, Body.Directions.Y, Body.Directions.Z);
        Turn(Body.Head, side, Tilt + (_leaning * (_pose.Up + (_nod * _mouth))));
        Turn(Body.Head, up, _leaning * _pose.Aside);
        Turn(Body.Head, forward, _leaning * (_pose.Tilt + (_talking * 0.05f * Mathf.Sin((float)_time * 1.9f))));
        Turn(_beard, side, -0.32f * _mouth);
        Move(_beard, up * (-0.035f * _mouth));
        Turn(_jaw, side, -0.3f * _mouth);
        Brow(_leftBrow, 1);
        Brow(_rightBrow, -1);
        _open?.Set(0.8f * _mouth);
        _angry?.Set(_pose.Frown / 0.42f);
        _worried?.Set(-_pose.Frown / 0.55f);
        _raised?.Set(_pose.Lift / 0.042f);

        // One hand at a time, and never the same way twice.
        Gesture(_leftArm, _leftForearm, Mathf.Max(0, Mathf.Sin((float)_time * 1.3f) + (0.4f * Mathf.Sin((float)_time * 3.7f))));
        Gesture(_rightArm, _rightForearm, Mathf.Max(0, -Mathf.Sin((float)_time * 1.3f) + (0.4f * Mathf.Sin((float)_time * 2.9f))));
    }

    private static float Ease(float speed, double delta) => 1 - Mathf.Exp(-speed * (float)delta);

    private void Brow(int bone, int side)
    {
        // Frowning lowers the inner ends.
        Turn(bone, Body.Directions.X, _pose.Frown * side);
        Move(bone, Body.Directions.Y * (_pose.Lift + (side > 0 ? _pose.OneBrow : 0) + (0.008f * _mouth)));
    }

    private void Gesture(int arm, int forearm, float how)
    {
        Turn(arm, Body.Directions.Z, 0.35f * how * _talking);
        Turn(forearm, Body.Directions.Z, 0.9f * how * _talking);
    }

    /// <summary>Around an axis of the model, whatever way the bone itself lies. Nothing for a bone that the model does not have.</summary>
    private void Turn(int bone, Vector3 axis, float angle)
    {
        if (bone >= 0)
        {
            var parent = TurnOfParent(bone);
            _skeleton.SetBonePoseRotation(bone, parent.Inverse() * new Quaternion(axis, angle) * parent * _skeleton.GetBonePoseRotation(bone));
        }
    }

    private void Move(int bone, Vector3 by)
    {
        if (bone >= 0)
        {
            _skeleton.SetBonePosePosition(bone, _skeleton.GetBonePosePosition(bone) + (TurnOfParent(bone).Inverse() * by));
        }
    }

    private Quaternion TurnOfParent(int bone) =>
        _skeleton.GetBoneParent(bone) is >= 0 and var parent ? _skeleton.GetBoneGlobalPose(parent).Basis.GetRotationQuaternion() : Quaternion.Identity;

    /// <param name="Lift">Of both brows, in units of the model.</param>
    /// <param name="Frown">In radians; less than 0 looks worried.</param>
    /// <param name="OneBrow">How much higher one of them is.</param>
    /// <param name="Up">The head, in radians.</param>
    private readonly record struct Pose(float Lift, float Frown, float OneBrow, float Up, float Aside, float Tilt)
    {
        public static Pose Of(Mood mood) => mood switch
        {
            Mood.Happy => new(0.022f, -0.12f, 0, 0.06f, 0, 0.05f),
            Mood.Angry => new(-0.014f, 0.42f, 0, -0.06f, 0, 0),
            Mood.Sad => new(0.016f, -0.55f, 0, -0.12f, 0, 0.06f),
            Mood.Surprised => new(0.042f, -0.1f, 0, 0.1f, 0, 0),
            Mood.Sly => new(-0.008f, 0.18f, 0.04f, 0, 0.08f, -0.1f),
            Mood.Tired => new(-0.018f, -0.2f, 0, -0.14f, 0, 0.08f),
            _ => default,
        };

        public static Pose Of(Bearing bearing) => bearing switch
        {
            Bearing.Listening => new(0.02f, 0, 0, 0, 0, 0.2f),
            Bearing.Thinking => new(0.01f, 0, 0.025f, 0.14f, 0.3f, 0),
            _ => default,
        };

        public static Pose operator +(Pose a, Pose b) => new(a.Lift + b.Lift, a.Frown + b.Frown, a.OneBrow + b.OneBrow, a.Up + b.Up, a.Aside + b.Aside, a.Tilt + b.Tilt);

        public Pose Towards(Pose to, float share) => new(
            Mathf.Lerp(Lift, to.Lift, share), Mathf.Lerp(Frown, to.Frown, share), Mathf.Lerp(OneBrow, to.OneBrow, share),
            Mathf.Lerp(Up, to.Up, share), Mathf.Lerp(Aside, to.Aside, share), Mathf.Lerp(Tilt, to.Tilt, share));
    }
}
