using Godot;

namespace GnomeGarden;

/// <summary>A picket fence around the garden. Also shown in the editor.</summary>
[Tool]
[GlobalClass]
public partial class Fence : Node3D
{
    private const float Gap = 0.42f;
    private const float Height = 1.05f;

    /// <summary>The full length of the sides, in x and z.</summary>
    [Export]
    public Vector2 Size { get; set; } = new(21.6f, 17.6f);

    [Export]
    public Material? Wood { get; set; }

    public override void _Ready()
    {
        var (x, z) = (Size.X / 2, Size.Y / 2);
        var pickets = new List<Transform3D>();
        foreach (var (from, to) in new[] { (new Vector3(-x, 0, -z), new Vector3(x, 0, -z)), (new(x, 0, -z), new(x, 0, z)), (new(x, 0, z), new(-x, 0, z)), (new(-x, 0, z), new(-x, 0, -z)) })
        {
            AddSide(from, to, pickets);
        }

        Add(new BoxMesh { Size = new Vector3(0.2f, Height, 0.06f) }, pickets);
        Add(new PrismMesh { Size = new Vector3(0.2f, 0.16f, 0.06f) }, [.. pickets.Select(p => p.Translated(Vector3.Up * ((Height + 0.16f) / 2)))]);
    }

    private void AddSide(Vector3 from, Vector3 to, List<Transform3D> pickets)
    {
        var length = from.DistanceTo(to);
        var turned = Basis.LookingAt(to - from).Rotated(Vector3.Up, Mathf.Pi / 2);
        var count = Mathf.RoundToInt(length / Gap);
        for (var i = 0; i < count; i++)
        {
            pickets.Add(new Transform3D(turned, from.Lerp(to, (float)i / count) + (Vector3.Up * ((Height / 2) + 0.05f))));
        }

        foreach (var height in new[] { 0.35f, 0.85f })
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(length, 0.1f, 0.05f) },
                MaterialOverride = Wood,
                Transform = new Transform3D(turned, from.Lerp(to, 0.5f) + (Vector3.Up * height)),
            });
        }

        var body = new StaticBody3D { Transform = new Transform3D(turned, from.Lerp(to, 0.5f) + Vector3.Up) };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(length, 2, 0.2f) } });
        AddChild(body);
    }

    private void Add(Mesh mesh, List<Transform3D> places) => AddChild(new MultiMeshInstance3D { Multimesh = Many.Of(mesh, places), MaterialOverride = Wood });
}
