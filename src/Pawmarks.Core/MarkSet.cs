using System.Numerics;

namespace Pawmarks.Core;

/// <summary>One waymark set, from the wiki or saved by you. Marks are A, B, C, D, 1, 2, 3, 4; null means that mark is not used.</summary>
public sealed record MarkSet(ushort Duty, string Title, string Notes, string? Picture, string Page, IReadOnlyList<Vector3?> Marks)
{
    /// <summary>The name inside the set itself, used to tell apart sets under one heading.</summary>
    public string OwnName { get; init; } = string.Empty;

    /// <summary>What it was made from when you saved it yourself; null for the wiki's sets.</summary>
    public OwnSet? Mine { get; init; }

    /// <summary>How a choice of this set is remembered. Yours are marked, so a wiki set of the same name is never mistaken for it.</summary>
    public string Choice => Mine is null ? Title : "mine:" + Title;

    public const int Count = 8;

    /// <summary>How far a point is from the nearest mark of this set.</summary>
    public float DistanceTo(Vector3 point)
        => Marks.Where(m => m is not null).Min(m => Vector3.Distance(m!.Value, point));

    public float DistanceTo(MarkSet other) => DistanceTo(other.Marks);

    public float DistanceTo(IReadOnlyList<Vector3?> marks)
        => marks.Where(m => m is not null).Min(m => DistanceTo(m!.Value));

    /// <summary>Whether the marks on the ground are these. The game keeps thousandths, so allow for rounding.</summary>
    public static bool Same(IReadOnlyList<Vector3?> a, IReadOnlyList<Vector3?> b)
    {
        for (var i = 0; i < Count; i++)
        {
            if (a[i] is null != b[i] is null || (a[i] is { } x && b[i] is { } y && Vector3.Distance(x, y) > 0.05f))
                return false;
        }

        return true;
    }

    public static bool Empty(IReadOnlyList<Vector3?> marks) => marks.All(m => m is null);
}

/// <summary>One boss arena of a duty, with the sets to choose from there, the wiki's first and in its order.</summary>
public sealed record Spot(string Key, IReadOnlyList<MarkSet> Sets)
{
    public string Name => Sets[0].Title;

    public float DistanceTo(Vector3 point) => Sets.Min(s => s.DistanceTo(point));

    public float DistanceTo(IReadOnlyList<Vector3?> marks) => Sets.Min(s => s.DistanceTo(marks));
}
