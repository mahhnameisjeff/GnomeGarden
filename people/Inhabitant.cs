using Godot;

namespace GnomeGarden;

/// <summary>
/// Somebody who lives in the garden: his body, where he goes, and what he can do. One more needs only one more of
/// people/Inhabitant.tscn in Garden.tscn, with an id and a name of his own. He begins where that stands.
/// </summary>
[GlobalClass]
public partial class Inhabitant : Node3D
{
    /// <summary>The layer of the bodies, so that a click finds them.</summary>
    public const uint Bodies = 2;

    private const string Group = "inhabitants";

    /// <summary>Who he is in Sarunio: the name of a folder in its data/characters.</summary>
    [Export]
    public string Id { get; set; } = "";

    /// <summary>What he is called in the garden.</summary>
    [Export]
    public string Title { get; set; } = "";

    /// <summary>What he looks like. Null is the gnome in Gnome.tscn.</summary>
    [Export]
    public Figure? Figure { get; set; }

    public Gnome Gnome { get; private set; } = null!;

    public Wander Wander { get; private set; } = null!;

    public Deeds Deeds { get; private set; } = null!;

    /// <summary>Everybody else in the garden.</summary>
    public IEnumerable<Inhabitant> Others => AllIn(GetTree()).Where(i => i != this);

    /// <summary>Whom the player turns to after him. He himself when he is alone.</summary>
    public Inhabitant Next
    {
        get
        {
            var all = AllIn(GetTree());
            return all[(all.IndexOf(this) + 1) % all.Count];
        }
    }

    /// <summary>In the order of the scene.</summary>
    public static List<Inhabitant> AllIn(SceneTree tree) => [.. tree.GetNodesInGroup(Group).OfType<Inhabitant>()];

    /// <summary>Before his body gets ready, because that needs to know what it looks like.</summary>
    public override void _EnterTree()
    {
        AddToGroup(Group);
        (Gnome, Wander, Deeds) = (GetNode<Gnome>("Gnome"), GetNode<Wander>("Wander"), GetNode<Deeds>("Deeds"));
        Gnome.Figure = Figure ?? Gnome.Figure;
    }
}
