using Godot;

namespace GnomeGarden;

/// <summary>
/// What somebody in the garden looks like: a 3D model, and what has to be known about it to move it. Only the model is needed.
/// See figures/README.md.
/// </summary>
[GlobalClass]
public partial class Figure : Resource
{
    /// <summary>What was told already.</summary>
    private static readonly HashSet<string> Told = [];

    /// <summary>The file with the character, for example a .glb.</summary>
    [Export]
    public PackedScene? Model { get; set; }

    /// <summary>From the ground to the highest point. The gnome has 1.4, with his hat.</summary>
    [Export(PropertyHint.Range, "0.3,3,0.01,or_greater,suffix:m")]
    public float Height { get; set; } = 1.4f;

    /// <summary>Less than 1 is slimmer than the model, and more is wider.</summary>
    [Export(PropertyHint.Range, "0.5,2,0.01")]
    public float Width { get; set; } = 1;

    /// <summary>For somebody who walks sideways or backwards: 90, -90 or 180 puts that right.</summary>
    [Export(PropertyHint.Range, "-180,180,1,suffix:°")]
    public float Turn { get; set; }

    /// <summary>More than 1 brightens dark colors, for a model that looks too dark next to the garden.</summary>
    [Export(PropertyHint.Range, "0.5,2,0.01")]
    public float Lift { get; set; } = 1;

    /// <summary>Other pictures for the model, by the name of the material: the same shape in other colors.</summary>
    [Export]
    public Godot.Collections.Dictionary<string, Texture2D> Pictures { get; set; } = [];

    /// <summary>The animation for walking. Empty looks for a name with "walk" in it.</summary>
    [ExportGroup("When it is not found by itself")]
    [Export]
    public string Walk { get; set; } = "";

    /// <summary>The animation for standing around. Empty looks for a name with "idle" in it.</summary>
    [Export]
    public string Idle { get; set; } = "";

    /// <summary>The bone that turns the head. Empty looks for a name with "head" in it.</summary>
    [Export]
    public string Head { get; set; } = "";

    /// <summary>How far the walk animation gets in a second, in heights of the figure. 0 measures it. Smaller makes the feet faster.</summary>
    [Export(PropertyHint.Range, "0,3,0.01,or_greater")]
    public float Stride { get; set; }

    /// <summary>In the middle of each step the feet of some animations go faster, by this share, and as much slower between two
    /// steps. The body does the same, so it waddles instead of sliding.</summary>
    [Export(PropertyHint.Range, "0,0.9,0.01")]
    public float Waddle { get; set; }

    /// <summary>The middle of a step, in the time between two steps. Only for waddling.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float MiddleOfStep { get; set; }

    /// <summary>The names of materials that have their picture on the second layout of the model, as the eyes of the gnome do.</summary>
    [Export]
    public string[] SecondLayout { get; set; } = [];

    /// <summary>The name that was set, or one that has the first of these words in it.</summary>
    /// <param name="what">What has these names, for example "bone".</param>
    public string? Choose(string wanted, string what, IEnumerable<string> names, params string[] words)
    {
        if (wanted.Length > 0)
        {
            if (names.FirstOrDefault(n => n.Equals(wanted, StringComparison.OrdinalIgnoreCase)) is { } name)
            {
                return name;
            }

            Warn($"asks for the {what} \"{wanted}\", but the model has only these: {string.Join(", ", names)}");
        }

        return Names.Find(names, words);
    }

    /// <param name="problem">Goes on after the name of the file, and says what to do.</param>
    public void Warn(string problem)
    {
        var text = $"{(ResourcePath.Length > 0 ? ResourcePath.GetFile() : "The figure")} {problem}.";
        if (Told.Add(text))
        {
            GD.PushWarning(text);
        }
    }
}
