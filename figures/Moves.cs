using Godot;

namespace GnomeGarden;

/// <summary>How somebody stands and walks: with the animations of the model as far as it has any, or else gliding and bobbing.</summary>
public sealed class Moves
{
    private const float Fade = 0.2f;

    /// <summary>A person of 1.8 m walks 1.4 m in a second.</summary>
    private const float UsualStride = 0.78f;

    /// <summary>Who gets on slower than that in an animation without a name is not walking, in heights and seconds.</summary>
    private const float SlowestStride = 0.15f;

    /// <summary>What programs call an animation when nobody gave it a name.</summary>
    private static readonly string[] Nameless = ["mixamo", "take", "action", "anim", "default", "layer"];

    private readonly Node3D _model;
    private readonly Figure _figure;
    private readonly Feet? _feet;
    private readonly AnimationPlayer? _animations;
    private readonly string? _walk;
    private readonly string? _idle;
    private readonly float _stride = 1;
    private float _bobbed;

    /// <param name="model">The node that carries the model. What does not walk by itself is bobbed with it.</param>
    public Moves(Node3D model, Figure figure, Feet? feet)
    {
        (_model, _figure, _feet) = (model, figure, feet);
        _animations = model.FindChildren("*", nameof(AnimationPlayer), owned: false).Cast<AnimationPlayer>().FirstOrDefault(a => a.GetAnimationList().Length > 0);
        var names = _animations?.GetAnimationList().Where(n => n != "RESET").ToList() ?? [];
        _idle = figure.Choose(figure.Idle, "animation", names, "idle", "stand", "breath");
        _walk = figure.Choose(figure.Walk, "animation", names, "walk", "running", "jog", "run");
        if (_walk == _idle)
        {
            // "Drunk idle" has "run" in it.
            _walk = null;
        }

        if (_walk is null && _idle is null)
        {
            // The feet tell what it is.
            foreach (var name in names.Where(n => Nameless.Any(Names.Letters(n).Contains)))
            {
                if (_walk is null && Measure(name) is > SlowestStride)
                {
                    _walk = name;
                }
                else
                {
                    _idle ??= name;
                }
            }
        }

        if (_walk is not null)
        {
            _feet?.KeepInPlace(_animations!.GetAnimation(_walk));
            _stride = figure.Height * (figure.Stride > 0 ? figure.Stride : Measure(_walk) is > SlowestStride and var measured ? measured : UsualStride);
            _idle ??= AddStill(_walk);
        }

        foreach (var name in new[] { _walk, _idle }.OfType<string>())
        {
            _animations!.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
        }
    }

    public void Stand()
    {
        if (_idle is not null)
        {
            _animations!.Play(_idle);
        }
    }

    /// <summary>Stands there at once and not with the next picture, to be measured.</summary>
    public void Pose()
    {
        if (_idle is not null)
        {
            Stand();
            _animations!.Seek(0, update: true);
        }
    }

    /// <summary>To be called in every step of the physics.</summary>
    /// <param name="speed">Over the ground, without the waddle.</param>
    public void Go(float speed, float delta)
    {
        var isWalking = speed > 0.05f;
        if ((isWalking ? _walk ?? _idle : _idle) is { } name)
        {
            if (_animations!.CurrentAnimation != name)
            {
                _animations.Play(name, Fade);
            }

            _animations.SpeedScale = name == _walk ? speed / _stride : 1;
        }

        if (_walk is null)
        {
            Bob(isWalking ? speed : 0, delta);
        }
    }

    /// <summary>How much faster than on average the body is at this moment of the step.</summary>
    public float Push()
    {
        if (_figure.Waddle == 0 || _walk is null || _animations!.CurrentAnimation != _walk)
        {
            return 1;
        }

        // One round of the animation has two steps.
        var step = (float)(_animations.CurrentAnimationPosition / _animations.CurrentAnimationLength) * 2;
        return 1 + (_figure.Waddle * Mathf.Cos(Mathf.Tau * (step - _figure.MiddleOfStep)));
    }

    private float? Measure(string name)
    {
        _feet?.KeepInPlace(_animations!.GetAnimation(name));
        return _feet?.Measure(_animations!, name);
    }

    /// <summary>For a model that can only walk: a single moment of that, to stand around.</summary>
    private string AddStill(string walking)
    {
        var (walk, still) = (_animations!.GetAnimation(walking), new Animation());
        var moment = _feet?.Together(_animations, walking) ?? 0;
        for (var from = 0; from < walk.GetTrackCount(); from++)
        {
            var type = walk.TrackGetType(from);
            Variant? value = type switch
            {
                Animation.TrackType.Position3D => walk.PositionTrackInterpolate(from, moment),
                Animation.TrackType.Rotation3D => walk.RotationTrackInterpolate(from, moment),
                Animation.TrackType.Scale3D => walk.ScaleTrackInterpolate(from, moment),
                _ => null,
            };
            if (value is { } there)
            {
                var to = still.AddTrack(type);
                still.TrackSetPath(to, walk.TrackGetPath(from));
                still.TrackInsertKey(to, 0, there);
            }
        }

        const string Name = "standing";
        if (!_animations.HasAnimationLibrary(""))
        {
            _animations.AddAnimationLibrary("", new AnimationLibrary());
        }

        _animations.GetAnimationLibrary("").AddAnimation(Name, still);
        return Name;
    }

    /// <summary>Small hops from one side to the other, and back to the ground at the end of the last one.</summary>
    private void Bob(float speed, float delta)
    {
        var hop = _figure.Height * 0.35f;
        var next = _bobbed + (Mathf.Max(speed, hop) * delta / hop);
        _bobbed = speed > 0 || (_bobbed > 0 && (int)next == (int)_bobbed) ? next % 2 : 0;
        var high = Mathf.Abs(Mathf.Sin(_bobbed * Mathf.Pi));
        _model.Position = Vector3.Up * (0.04f * _figure.Height * high);
        _model.Rotation = new Vector3(0, 0, 0.04f * high * (_bobbed < 1 ? 1 : -1));
    }
}
