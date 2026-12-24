using System.Text.RegularExpressions;

namespace GnomeGarden;

/// <summary>
/// Finds a bone, an animation or a blend shape by its name. Every program has its own: the head is "mixamorig_Head",
/// "J_Bip_C_Head", "Bip001 Head" or "head_2".
/// </summary>
public static partial class Names
{
    /// <summary>There is mostly one way to walk ahead, and more to walk elsewhere.</summary>
    private static readonly string[] Special = ["back", "bwd", "left", "right", "strafe", "start", "stop", "turn"];

    /// <summary>
    /// The shortest name with the first of these words in it, because longer ones mean something more special: "Head" and not
    /// "HeadTop_End", "Idle" and not "Idle_Gun". Null when there is none.
    /// </summary>
    public static string? Find(IEnumerable<string> names, params string[] words)
    {
        var all = names.Select(n => (Name: n, Letters: Letters(n))).OrderBy(n => Special.Any(n.Letters.Contains)).ThenBy(n => n.Name.Length).ToList();
        return words.Select(w => all.Find(n => n.Letters.Contains(w)).Name).FirstOrDefault(n => n is not null);
    }

    /// <summary>The same thing on the left and on the right, for example both feet: "mixamorig_LeftFoot" and "mixamorig_RightFoot".</summary>
    public static (string Left, string Right)? FindPair(IReadOnlyCollection<string> names, params string[] words)
    {
        foreach (var word in words)
        {
            if (Find(names.Where(n => IsLeft().IsMatch(n)), word) is { } left && Find(names.Where(n => IsRight().IsMatch(n)), word) is { } right)
            {
                return (left, right);
            }
        }

        return null;
    }

    /// <summary>"mixamorig:Jaw_01" is "mixamorigjaw".</summary>
    public static string Letters(string name) => string.Concat(name.Where(char.IsLetter)).ToLowerInvariant();

    /// <summary>The word, or an L that stands alone or begins or ends a word: "L_Foot", "foot.l", "FootL".</summary>
    [GeneratedRegex("[Ll]eft|LEFT|(?<![a-zA-Z])[Ll](?![a-z])|(?<=[a-z])L(?![a-zA-Z])")]
    private static partial Regex IsLeft();

    [GeneratedRegex("[Rr]ight|RIGHT|(?<![a-zA-Z])[Rr](?![a-z])|(?<=[a-z])R(?![a-zA-Z])")]
    private static partial Regex IsRight();
}
