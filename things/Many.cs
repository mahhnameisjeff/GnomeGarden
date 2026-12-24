using Godot;

namespace GnomeGarden;

/// <summary>Draws the same thing in many places at once.</summary>
public static class Many
{
    public static MultiMesh Of(Mesh mesh, IReadOnlyList<Transform3D> places)
    {
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = places.Count };
        for (var i = 0; i < places.Count; i++)
        {
            many.SetInstanceTransform(i, places[i]);
        }

        return many;
    }
}
