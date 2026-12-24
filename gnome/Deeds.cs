using Godot;
using Sarunio.Bridge;

namespace GnomeGarden;

/// <summary>What somebody can do and what he sees, in words for Sarunio, and the doing of it.</summary>
[GlobalClass]
public partial class Deeds : Node
{
    private const string Come = "come";
    private const string Follow = "follow";
    private const string Stay = "stay";
    private const string Leave = "leave";
    private const string Jump = "jump";

    /// <summary>So close to a place, one is there.</summary>
    private const float AtPlace = 2.6f;

    private Vector3 _called;

    [Export]
    public Inhabitant Self { get; set; } = null!;

    [Export]
    public Gnome Gnome { get; set; } = null!;

    [Export]
    public Wander Wander { get; set; } = null!;

    /// <summary>The garden says who that is.</summary>
    public Visitor Visitor { get; set; } = null!;

    /// <summary>He was sent away, so the conversation is over once he has said what he says.</summary>
    public bool IsLeaving { get; set; }

    /// <summary>Something has happened that he should say something about.</summary>
    public event Action<Happened>? Happened;

    private IEnumerable<Place> Places => GetTree().GetNodesInGroup(Place.Group).OfType<Place>();

    public override void _Ready() => Wander.Reached += place => Happened?.Invoke(new Happened($"{{{{char}}}} arrives at the {place.Title}, as {{{{user}}}} wanted."));

    /// <summary>All of it never changes, so he has to read it only once.</summary>
    public Abilities List() => new(
    [
        .. Places.OrderBy(p => p.Title, StringComparer.Ordinal).Select(p => new GameAction(IdOf(p), $"go to the {p.Title}{(p.ToFind.Length > 0 ? $" ({p.ToFind})" : "")}")),
        new GameAction(Come, "come here, to {{user}}"),
        new GameAction(Follow, "come along and follow {{user}}"),
        new GameAction(Stay, "stay here, wait, and stop following {{user}}"),
        new GameAction(Leave, "go away and do what you like"),
        new GameAction(Jump, "jump up and down"),
    ]);

    /// <summary>The player has just said something: "here" is where the player is now, and not when he has thought about it.</summary>
    public void Remember() => _called = Visitor.Spot;

    public void Do(string id)
    {
        IsLeaving = id == Leave;
        switch (id)
        {
            case Come:
                Wander.ComeTo(_called);
                break;

            case Follow:
                Wander.Follow(Visitor);
                break;

            case Stay:
                Wander.Stay();
                break;

            case Leave:
                // Not before he has said it.
                break;

            case Jump:
                Gnome.Jump(3);
                break;

            default:
                // When he waits at a place and talks about it, he goes on waiting.
                if (Places.FirstOrDefault(p => IdOf(p) == id) is { } place && (Wander.At != place || Wander.IsFollowing) && !(Wander.Stays && Closest(Gnome.GlobalPosition) == place))
                {
                    Wander.Visit(place, isAsked: true);
                }

                break;
        }
    }

    /// <summary>What he does and sees at this moment.</summary>
    public Surroundings Describe()
    {
        var at = Closest(Gnome.GlobalPosition);
        var here = at is null ? "on the grass" : $"at the {at.Title}";
        var doing = Wander.IsFollowing ? $"You are following {{{{user}}}} through the garden, and are {here} now."
            : Wander.Goal is { } goal ? $"You are walking to the {goal.Title}."
            : Gnome.IsWalking ? "You are walking across the grass."
            : Wander.Stays ? $"You are waiting {here}, because {{{{user}}}} asked you to."
            : $"You are standing {here}.";
        var seen = at is { ToFind.Length: > 0 } && Wander.Goal is null ? $" There you see: {at.ToFind}." : "";
        string Find(Vector3 somebody) => ((somebody - Gnome.GlobalPosition) with { Y = 0 }).Length() < 2.2f ? "right next to you"
            : Closest(somebody) is { } other && other != at ? $"at the {other.Title}"
            : "a few steps away from you";
        var others = string.Concat(Self.Others.Select(o => $" {o.Title} is {Find(o.Gnome.GlobalPosition)}."));
        return new Surroundings($"{doing}{seen} {{{{user}}}} is {Find(Visitor.Spot)}.{others}");
    }

    private Place? Closest(Vector3 point) => Places.Select(p => (Place: p, Away: ((p.GlobalPosition - point) with { Y = 0 }).Length())).Where(p => p.Away < AtPlace).OrderBy(p => p.Away).FirstOrDefault().Place;

    private static string IdOf(Place place) => place.Title;
}
