using Godot;

namespace GnomeGarden;

/// <summary>Watches the feet of a model in an animation: that tells how fast it really walks.</summary>
/// <param name="owner">Who has the model. It faces -z, as everything in Godot that moves.</param>
/// <param name="height">Of the model in the garden.</param>
public sealed class Feet(Node3D owner, Skeleton3D skeleton, int left, int right, float height)
{
    private const int Moments = 40;

    /// <summary>In heights and seconds.</summary>
    public float Measure(AnimationPlayer animations, string name)
    {
        var all = Watch(animations, name);
        var between = (float)animations.GetAnimation(name).Length / all.Length;

        // Whichever foot is on the ground pushes it back, while the other one comes forward. At the ends of a step that is not so
        // clear, so the usual speed counts and not the average.
        var speeds = all.Select((now, i) => all[(i + 1) % all.Length] is var next ? Mathf.Max(next.Left.Z - now.Left.Z, next.Right.Z - now.Right.Z) / between : 0).Order().ToList();
        return speeds[speeds.Count / 2] / height;
    }

    /// <summary>The moment at which the feet are closest to each other, in seconds.</summary>
    public double Together(AnimationPlayer animations, string name)
    {
        var all = Watch(animations, name);
        return animations.GetAnimation(name).Length * Array.IndexOf(all, all.MinBy(m => m.Left.DistanceTo(m.Right))) / (double)all.Length;
    }

    /// <summary>In some animations the model really walks away and jumps back at the end. The garden moves it already, so that is taken out.</summary>
    public void KeepInPlace(Animation walk)
    {
        for (var track = 0; track < walk.GetTrackCount(); track++)
        {
            var keys = walk.TrackGetKeyCount(track);
            if (walk.TrackGetType(track) != Animation.TrackType.Position3D || keys < 2 || walk.TrackIsCompressed(track))
            {
                continue;
            }

            var first = walk.TrackGetKeyValue(track, 0).AsVector3();
            var way = walk.TrackGetKeyValue(track, keys - 1).AsVector3() - first;
            if ((UnitsOf(walk.TrackGetPath(track)) * way).Length() < height * 0.1f)
            {
                continue;
            }

            var (begin, end) = (walk.TrackGetKeyTime(track, 0), walk.TrackGetKeyTime(track, keys - 1));
            for (var key = 0; key < keys; key++)
            {
                var share = (float)((walk.TrackGetKeyTime(track, key) - begin) / (end - begin));
                walk.TrackSetKeyValue(track, key, walk.TrackGetKeyValue(track, key).AsVector3() - (way * share));
            }
        }
    }

    /// <summary>What a step in the units of this track is in the garden.</summary>
    private Basis UnitsOf(NodePath path)
    {
        var bone = path.GetSubNameCount() > 0 ? skeleton.FindBone(path.GetConcatenatedSubNames()) : -1;
        var parent = bone < 0 ? -1 : skeleton.GetBoneParent(bone);
        var units = Extent.PlaceIn(owner, skeleton).Basis;
        return parent < 0 ? units : units * skeleton.GetBoneGlobalPose(parent).Basis;
    }

    private (Vector3 Left, Vector3 Right)[] Watch(AnimationPlayer animations, string name)
    {
        var length = animations.GetAnimation(name).Length;
        animations.Play(name);
        return [.. Enumerable.Range(0, Moments).Select(i =>
        {
            animations.Seek(length * i / Moments, update: true);
            var place = Extent.PlaceIn(owner, skeleton);
            return (place * skeleton.GetBoneGlobalPose(left).Origin, place * skeleton.GetBoneGlobalPose(right).Origin);
        })];
    }
}
