using Godot;

namespace GnomeGarden;

/// <summary>Measures how large a model is in the pose it has at this moment, whatever units and directions its file uses.</summary>
public static class Extent
{
    /// <summary>The box around everything that can be seen of it, or null when there is nothing to see.</summary>
    /// <param name="root">The box lies along the axes of this node.</param>
    public static Aabb? Of(Node3D root)
    {
        Aabb? box = null;
        foreach (var part in root.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().Where(p => p.Mesh is not null && p.IsVisibleInTree()))
        {
            var place = PlaceIn(root, part);
            var pulls = Pulls(part);
            for (var surface = 0; surface < part.Mesh.GetSurfaceCount(); surface++)
            {
                foreach (var point in Points(part.Mesh.SurfaceGetArrays(surface), pulls))
                {
                    var at = place * point;
                    box = box?.Expand(at) ?? new Aabb(at, Vector3.Zero);
                }
            }
        }

        return box;
    }

    /// <summary>Where a node is, seen from one above it. What hangs on a bone follows it only with the next picture, so that is worked out here.</summary>
    public static Transform3D PlaceIn(Node3D root, Node3D node)
    {
        if (node == root)
        {
            return Transform3D.Identity;
        }

        var parent = node.GetParentNode3D();
        var above = parent is null ? Transform3D.Identity : PlaceIn(root, parent);
        return node is BoneAttachment3D && parent is Skeleton3D skeleton && skeleton.FindBone(((BoneAttachment3D)node).BoneName) is >= 0 and var bone
            ? above * skeleton.GetBoneGlobalPose(bone)
            : above * node.Transform;
    }

    /// <summary>What each bone does to the points that hang on it.</summary>
    private static Transform3D[] Pulls(MeshInstance3D part)
    {
        if (part.Skin is not { } skin || part.GetNodeOrNull(part.Skeleton) is not Skeleton3D skeleton)
        {
            return [];
        }

        return [.. Enumerable.Range(0, skin.GetBindCount()).Select(i =>
        {
            var bone = skin.GetBindName(i) is { IsEmpty: false } name ? skeleton.FindBone(name) : skin.GetBindBone(i);
            return bone < 0 ? Transform3D.Identity : skeleton.GetBoneGlobalPose(bone) * skin.GetBindPose(i);
        })];
    }

    private static IEnumerable<Vector3> Points(Godot.Collections.Array mesh, Transform3D[] pulls)
    {
        var points = mesh[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var bones = mesh[(int)Mesh.ArrayType.Bones].AsInt32Array();
        var weights = mesh[(int)Mesh.ArrayType.Weights].AsFloat32Array();
        if (pulls.Length == 0 || bones.Length == 0)
        {
            return points;
        }

        var each = bones.Length / points.Length;
        return points.Select((point, i) =>
        {
            var at = Vector3.Zero;
            for (var j = i * each; j < (i + 1) * each; j++)
            {
                if (weights[j] > 0)
                {
                    at += pulls[bones[j]] * point * weights[j];
                }
            }

            return at;
        });
    }
}
