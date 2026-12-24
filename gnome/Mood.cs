namespace GnomeGarden;

/// <summary>What the brows can show.</summary>
public enum Mood
{
    Calm,
    Happy,
    Angry,
    Sad,
    Surprised,
    Sly,
    Tired,
}

/// <summary>Characters say in their own words how they feel, such as "warm, teasing". This finds the face for it.</summary>
public static class Moods
{
    /// <summary>Beginnings of words, so "tease" also finds "teasing" and "teased".</summary>
    private static readonly (Mood Mood, string[] Words)[] Known =
    [
        (Mood.Angry, ["ang", "annoy", "irrit", "cross", "grump", "gruff", "grumbl", "stern", "harsh", "cold", "furi", "snap", "indign", "impatien", "defiant", "sharp", "scold", "firm", "outrag", "offend", "protective"]),
        (Mood.Sad, ["sad", "sorr", "worr", "afraid", "anxi", "hurt", "lonel", "melanch", "wistful", "nervous", "concern", "regret", "scared", "fear", "apolog", "pain", "disappoint", "nostalg", "tender", "sympath", "uneas"]),
        (Mood.Surprised, ["surpris", "shock", "aston", "amaz", "curi", "startl", "intrigu", "wonder", "puzzl", "confus", "incredul", "bewild", "eager"]),
        (Mood.Sly, ["teas", "sly", "mischiev", "play", "smug", "sarcas", "dry", "suspic", "skeptic", "sceptic", "wry", "doubt", "secret", "conspir", "mock", "iron", "cunning", "whisper", "guard", "cauti", "wary"]),
        (Mood.Tired, ["tired", "sleep", "wear", "bored", "exhaust", "sigh", "slow", "drows", "resign", "reluct"]),
        (Mood.Happy, ["happ", "warm", "cheer", "glad", "pleas", "delight", "amus", "friend", "excit", "proud", "kind", "gentle", "fond", "laugh", "joy", "chuckl", "content", "soft", "welcom", "grateful", "hearty", "bright", "jolly", "satisf"]),
    ];

    /// <summary>The last word that says something counts: a grumpy character is "grumpy, amused", and always grumpy.</summary>
    public static Mood Of(string? words)
    {
        foreach (var word in (words ?? "").ToLowerInvariant().Split([' ', ',', '.', ';', '/', '-'], StringSplitOptions.RemoveEmptyEntries).Reverse())
        {
            foreach (var (mood, beginnings) in Known)
            {
                if (beginnings.Any(b => word.StartsWith(b, StringComparison.Ordinal)))
                {
                    return mood;
                }
            }
        }

        return Mood.Calm;
    }
}
