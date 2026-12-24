using Godot;

namespace GnomeGarden;

/// <summary>The model of a figure in the garden: as high as wanted, on its feet, facing ahead, and searched for what can be moved.</summary>
public sealed class Body
{
    /// <summary>The eyes are so much higher than the joint of the head, in heights.</summary>
    private const float EyesAboveJoint = 0.1126f;

    /// <summary>Of somebody whose head is not found, in heights.</summary>
    private const float UsualEyes = 0.85f;

    private readonly Node3D _owner;

    private Body(Node3D owner, Figure figure, Node3D model, Skeleton3D skeleton, bool hasHead)
    {
        (_owner, Figure, Model, Skeleton, HasHead) = (owner, figure, model, skeleton, hasHead);
        Head = hasHead ? skeleton.FindBone(FindHead(figure, skeleton)) : 0;
    }

    public Figure Figure { get; }

    public Node3D Model { get; }

    /// <summary>Has the head, or a single bone that carries the whole model when there is no head.</summary>
    public Skeleton3D Skeleton { get; }

    /// <summary>The bone.</summary>
    public int Head { get; }

    /// <summary>False for a model that can only turn as a whole.</summary>
    public bool HasHead { get; }

    public Moves Moves { get; private set; } = null!;

    /// <summary>The directions of the body, as the skeleton sees them: x to where the face points, y up, z to its right.</summary>
    public Basis Directions { get; private set; }

    /// <summary>Above the ground.</summary>
    public float EyeHeight { get; private set; }

    /// <summary>The gnome in Gnome.tscn, just as he stands there.</summary>
    public static Body Of(Node3D owner, Node3D gnome)
    {
        var figure = GD.Load<Figure>("res://figures/gnorbert.tres");
        var body = new Body(owner, figure, gnome, gnome.FindChildren("*", nameof(Skeleton3D), owned: false).Cast<Skeleton3D>().First(), hasHead: true);
        body.Moves = new Moves(gnome, figure, body.FindFeet());
        body.Finish();
        return body;
    }

    /// <summary>Puts the model of the figure into the garden, as a child of the owner. Null, and a warning, when there is nothing to put there.</summary>
    public static Body? Make(Node3D owner, Figure figure)
    {
        if (figure.Model is null)
        {
            figure.Warn("has no model: open it in Godot and choose the file of your character as its Model");
            return null;
        }

        var file = figure.Model.ResourcePath is { Length: > 0 } path ? path.GetFile() : "its model";
        var inside = figure.Model.Instantiate();
        if (inside is not Node3D thing)
        {
            inside.Free();
            figure.Warn($"cannot use {file}, because that is not a 3D model: choose a .glb file as its Model");
            return null;
        }

        var (model, skeleton) = (new Node3D(), thing.FindChildren("*", nameof(Skeleton3D), owned: false).Cast<Skeleton3D>().FirstOrDefault(s => FindHead(figure, s) is not null));
        var body = new Body(owner, figure, model, skeleton ?? Carry(model, thing), skeleton is not null);
        if (skeleton is not null)
        {
            model.AddChild(thing);
        }

        owner.AddChild(model);
        body.TurnAhead(thing);
        if (!body.Fit(thing))
        {
            owner.RemoveChild(model);
            model.Free();
            figure.Warn($"shows nothing, because there is no shape in {file}: export the character again together with its mesh");
            return null;
        }

        // Bones that one of the animations leaves out go back to where they were, instead of staying where the other one left them.
        foreach (var animations in thing.FindChildren("*", nameof(AnimationPlayer), owned: false).Cast<AnimationPlayer>())
        {
            animations.Deterministic = thing.FindChildren("*", nameof(Skeleton3D), owned: false).Count > 0;
        }

        // Stretched out in the file, it is not as high as it is standing.
        body.Moves = new Moves(model, figure, body.FindFeet());
        body.Moves.Pose();
        body.Fit(thing);
        body.Finish();
        return body;
    }

    private static string? FindHead(Figure figure, Skeleton3D skeleton) => figure.Choose(figure.Head, "bone", NamesOf(skeleton), "head", "neck");

    private static List<string> NamesOf(Skeleton3D skeleton) => [.. Enumerable.Range(0, skeleton.GetBoneCount()).Select(skeleton.GetBoneName)];

    /// <summary>Hangs a model without a head on a bone, so that it can nod and lean as a whole.</summary>
    private static Skeleton3D Carry(Node3D model, Node3D thing)
    {
        var skeleton = new Skeleton3D();
        skeleton.AddBone("all");
        var bone = new BoneAttachment3D { BoneName = "all" };
        model.AddChild(skeleton);
        skeleton.AddChild(bone);
        bone.AddChild(thing);
        return skeleton;
    }

    private void Finish()
    {
        var place = Extent.PlaceIn(_owner, Skeleton);
        var (ahead, up) = ((place.Basis.Inverse() * Vector3.Forward).Normalized(), (place.Basis.Inverse() * Vector3.Up).Normalized());
        Directions = new Basis(ahead, up, ahead.Cross(up));
        EyeHeight = HasHead ? (place * Skeleton.GetBoneGlobalPose(Head)).Origin.Y + (EyesAboveJoint * Figure.Height) : UsualEyes * Figure.Height;
        Moves.Stand();
        Toon.Paint(Model, Figure);
    }

    /// <summary>A character faces +z in a .glb, and -z in Godot. Which side its left foot is on tells it more surely.</summary>
    private void TurnAhead(Node3D thing)
    {
        var angle = 0f;
        if (FindPair("foot", "ankle", "hand") is { } pair)
        {
            Vector3 Place(int bone) => Extent.PlaceIn(_owner, pair.On) * pair.On.GetBoneGlobalRest(bone).Origin;
            var ahead = (Place(pair.Left) - Place(pair.Right)).Cross(Vector3.Up);
            angle = Mathf.Snapped(Mathf.Atan2(ahead.X, ahead.Z), Mathf.Pi / 2);
        }

        var turn = new Basis(Vector3.Up, Mathf.Pi - angle + Mathf.DegToRad(Figure.Turn));
        thing.Transform = new Transform3D(turn.Scaled(new Vector3(Figure.Width, 1, Figure.Width)), Vector3.Zero) * thing.Transform;
    }

    /// <summary>As high as wanted, with the feet on the ground and the middle above it. False when there is nothing to see.</summary>
    private bool Fit(Node3D thing)
    {
        if (Extent.Of(Model) is not { Size.Y: > 0 } box)
        {
            return false;
        }

        var size = Figure.Height / box.Size.Y;
        thing.Transform = new Transform3D(Basis.FromScale(Vector3.One * size), -size * (box.GetCenter() with { Y = box.Position.Y })) * thing.Transform;
        return true;
    }

    private Feet? FindFeet() => FindPair("foot", "ankle") is { } pair ? new Feet(_owner, pair.On, pair.Left, pair.Right, Figure.Height) : null;

    /// <summary>The bones for the same thing on both sides.</summary>
    private (Skeleton3D On, int Left, int Right)? FindPair(params string[] words)
    {
        foreach (var skeleton in Model.FindChildren("*", nameof(Skeleton3D), owned: false).Cast<Skeleton3D>())
        {
            if (Names.FindPair(NamesOf(skeleton), words) is { } pair)
            {
                return (skeleton, skeleton.FindBone(pair.Left), skeleton.FindBone(pair.Right));
            }
        }

        return null;
    }
}
