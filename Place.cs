using Godot;

namespace GnomeGarden;

/// <summary>Somewhere in the garden with a name. The marker is where somebody stands who is there. A second one stands beside it.</summary>
[GlobalClass]
public partial class Place : Marker3D
{
    public const string Group = "places";

    /// <summary>To follow "the", for example "pond".</summary>
    [Export]
    public string Title { get; set; } = "";

    /// <summary>What is there, in a few words, so that he does not make it up.</summary>
    [Export]
    public string ToFind { get; set; } = "";

    /// <summary>What there is to look at.</summary>
    [Export]
    public Node3D? Sight { get; set; }

    public override void _Ready() => AddToGroup(Group);
}
