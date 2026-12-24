using Godot;

namespace GnomeGarden;

/// <summary>Tufts of grass wherever the gnome can walk, but not on the path.</summary>
[GlobalClass]
public partial class Meadow : Node3D
{
    private const float PathWidth = 0.45f;

    [Export]
    public Material? Blade { get; set; }

    [Export]
    public int Tufts { get; set; } = 900;

    /// <summary>Needs the map of where he can walk.</summary>
    public void Grow(Rid map, Vector2 size, IReadOnlyList<Vector3> path)
    {
        // The same garden every time.
        var random = new RandomNumberGenerator { Seed = 3 };
        var blades = new List<Transform3D>();
        for (var i = 0; i < Tufts; i++)
        {
            var place = new Vector3(random.RandfRange(-size.X / 2, size.X / 2), 0, random.RandfRange(-size.Y / 2, size.Y / 2));
            var walkable = NavigationServer3D.MapGetClosestPoint(map, place) with { Y = 0 };
            if (walkable.DistanceTo(place) > 0.25f || path.Any(p => p.DistanceTo(place) < PathWidth))
            {
                continue;
            }

            var height = random.RandfRange(0.14f, 0.32f);
            for (var blade = 0; blade < 3; blade++)
            {
                var lean = new Basis(Vector3.Up, random.RandfRange(0, Mathf.Tau)) * new Basis(Vector3.Right, random.RandfRange(0.1f, 0.45f));
                blades.Add(new Transform3D(lean * Basis.FromScale(new Vector3(1, height, 1)), place));
            }
        }

        // One unit high and standing on its own origin, so the wind bends it from the ground up.
        var shape = new CylinderMesh { TopRadius = 0, BottomRadius = 0.045f, Height = 1, RadialSegments = 4, Rings = 1, CapTop = false, CapBottom = false };
        var arrays = shape.GetMeshArrays();
        arrays[(int)Mesh.ArrayType.Vertex] = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(v => v + (Vector3.Up * 0.5f)).ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        AddChild(new MultiMeshInstance3D { Multimesh = Many.Of(mesh, blades), MaterialOverride = Blade, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}
