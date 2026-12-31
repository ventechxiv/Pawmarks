using System.Numerics;

namespace Pawmarks.Core;

/// <summary>Waymarks saved from the ground under a name of your own. Kept in the settings file, so it stays plain.</summary>
public sealed class OwnSet
{
    public const int LongestName = 60;

    public ushort Duty { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>X, Y, Z of A, B, C, D, 1, 2, 3, 4; null means that mark is not used.</summary>
    public float[]?[] Marks { get; set; } = [];

    public static OwnSet From(ushort duty, string name, IReadOnlyList<Vector3?> marks)
        => new() { Duty = duty, Name = name, Marks = Stored.Pack(marks) };

    /// <summary>Null when the settings file holds something that is not a set.</summary>
    public MarkSet? ToSet()
    {
        if (string.IsNullOrWhiteSpace(Name) || Stored.Unpack(Marks) is not { } marks)
            return null;
        return new MarkSet(Duty, Name, string.Empty, null, string.Empty, marks) { Mine = this };
    }

    /// <summary>One line, not too long, and without the "##" that the window would hide.</summary>
    public static string Tidy(string name)
    {
        name = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        while (name.Contains("##", StringComparison.Ordinal))
            name = name.Replace("##", "#", StringComparison.Ordinal);
        return name.Length <= LongestName ? name : name[..LongestName].TrimEnd();
    }
}
