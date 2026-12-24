using Godot;

namespace GnomeGarden;

/// <summary>
/// One thing that a face can do with blend shapes, for example to open the mouth. More than one mesh may take part in it, such
/// as the face and the teeth.
/// </summary>
public sealed class Shapes
{
    private readonly List<(MeshInstance3D Part, int Shape)> _all = [];

    private Shapes()
    {
    }

    /// <summary>The first of these names that the model has. Null when it has none of them.</summary>
    /// <param name="names">In small letters and without signs. Programs put something before them, so only the end counts, except for very short names.</param>
    public static Shapes? Find(Node model, params string[] names)
    {
        var known = new List<(string Name, MeshInstance3D Part, int Shape)>();
        foreach (var part in model.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            for (var i = 0; i < part.GetBlendShapeCount(); i++)
            {
                known.Add((Names.Letters(((ArrayMesh)part.Mesh).GetBlendShapeName(i)), part, i));
            }
        }

        foreach (var name in names)
        {
            var found = new Shapes();
            found._all.AddRange(known.Where(k => name.Length > 2 ? k.Name.EndsWith(name, StringComparison.Ordinal) : k.Name == name).Select(k => (k.Part, k.Shape)));
            if (found._all.Count > 0)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Several things at once, such as the left and the right brow. Null when there is none of them.</summary>
    public static Shapes? Both(Shapes? one, Shapes? other)
    {
        if (one is not null && other is not null)
        {
            one._all.AddRange(other._all);
        }

        return one ?? other;
    }

    /// <param name="how">From 0 to 1.</param>
    public void Set(float how)
    {
        foreach (var (part, shape) in _all)
        {
            part.SetBlendShapeValue(shape, Mathf.Clamp(how, 0, 1));
        }
    }
}
