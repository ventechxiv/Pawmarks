using System.Numerics;

namespace Pawmarks.Core;

/// <summary>
/// The set chosen for one arena. It keeps the marks as well as the name, because the wiki's names and layout change:
/// the marks tell which arena it was for, and find the set again under a new name.
/// </summary>
public sealed class Pick
{
    public ushort Duty { get; set; }

    /// <summary><see cref="MarkSet.Choice"/> of the set; empty for no waymarks.</summary>
    public string Choice { get; set; } = string.Empty;

    /// <summary>The chosen set's marks, or any set's from that arena when the choice is no waymarks.</summary>
    public float[]?[] Marks { get; set; } = [];

    public static Pick Of(Spot spot, MarkSet? set)
        => new() { Duty = spot.Sets[0].Duty, Choice = set?.Choice ?? string.Empty, Marks = Stored.Pack((set ?? spot.Sets[0]).Marks) };
}

/// <summary>Marks as plain numbers for the settings file.</summary>
internal static class Stored
{
    public static float[]?[] Pack(IReadOnlyList<Vector3?> marks) => [.. marks.Select(m => m is { } at ? new[] { at.X, at.Y, at.Z } : null)];

    /// <summary>Null when these are not marks.</summary>
    public static Vector3?[]? Unpack(float[]?[]? stored)
    {
        if (stored is null || stored.Length != MarkSet.Count || stored.Any(m => m is not null && m.Length != 3))
            return null;
        var marks = stored.Select(m => m is null ? (Vector3?)null : new Vector3(m[0], m[1], m[2])).ToArray();
        return MarkSet.Empty(marks) ? null : marks;
    }
}
