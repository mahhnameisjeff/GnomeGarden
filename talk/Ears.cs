using Godot;
using Sarunio.Bridge;

namespace GnomeGarden;

/// <summary>From where the player hears somebody. The camera is the player's head.</summary>
public sealed class Ears
{
    /// <summary>In milliseconds of real time: Sarunio wants to know it 20 times a second at most.</summary>
    private const ulong Pause = 50;

    /// <summary>A smaller change cannot be heard.</summary>
    private const double Least = 0.02;

    /// <summary>From the other end of the garden he is still understood.</summary>
    private const double Quietest = 0.25;

    private VoicePlace? _told;
    private ulong _toldAt;

    /// <summary>In a new conversation the voice is close and in the middle again, so the next answer is what is true now.</summary>
    public void Forget() => _told = null;

    /// <returns>What Sarunio has to know now, or null when it knows it.</returns>
    public VoicePlace? Listen(Camera3D camera, Vector3 head)
    {
        var now = Time.GetTicksMsec();
        var place = Hear(camera, head);
        if (_told is { } told && (now - _toldAt < Pause || (Math.Abs(place.Volume - told.Volume) < Least && Math.Abs(place.Side - told.Side) < Least)))
        {
            return null;
        }

        (_told, _toldAt) = (place, now);
        return place;
    }

    private static VoicePlace Hear(Camera3D camera, Vector3 head)
    {
        var seen = camera.GlobalTransform.AffineInverse() * head;
        var side = seen.X / Math.Max(0.01, new Vector2(seen.X, seen.Z).Length());
        return new VoicePlace(Math.Round(Math.Clamp(View.TalkingDistance / Math.Max(0.01, seen.Length()), Quietest, 1), 2), Math.Round(side, 2));
    }
}
