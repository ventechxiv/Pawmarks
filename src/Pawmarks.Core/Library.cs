using System.Numerics;

namespace Pawmarks.Core;

/// <summary>Every waymark set on the wiki, by duty. Never changed once made; a wiki update makes a new one.</summary>
public sealed class Library
{
    /// <summary>Sets whose marks come closer than this belong to the same arena.</summary>
    private const float SameArena = 60f;

    // The wiki lists normal and Savage together under one duty number. The arenas are the same.
    private static readonly Dictionary<ushort, ushort> SharedWith = new()
    {
        [879] = 878, // Another Sil'dihn Subterrane
        [946] = 947, // Another Mount Rokkon
        [980] = 979, // Another Aloalo Island
    };

    public static readonly Library None = new(Enumerable.Empty<MarkSet>());

    private readonly Dictionary<ushort, IReadOnlyList<Spot>> duties;

    public Library(IEnumerable<MarkSet> sets)
    {
        duties = sets.GroupBy(s => Shared(s.Duty)).ToDictionary(g => g.Key, g => Arenas(g.Key, Named(g)));
        Total = duties.Values.Sum(d => d.Sum(s => s.Sets.Count));
    }

    private Library(Dictionary<ushort, IReadOnlyList<Spot>> duties)
    {
        this.duties = duties;
        Total = duties.Values.Sum(d => d.Sum(s => s.Sets.Count));
    }

    public int Total { get; }

    public IEnumerable<ushort> Duties => duties.Keys;

    public IReadOnlyList<Spot> For(ushort duty) => duties.GetValueOrDefault(Shared(duty)) ?? [];

    /// <summary>The arena of this duty that these marks are in, whatever it is called now.</summary>
    public Spot? At(ushort duty, IReadOnlyList<Vector3?> marks)
    {
        var near = For(duty).MinBy(s => s.DistanceTo(marks));
        return near is not null && near.DistanceTo(marks) < SameArena ? near : null;
    }

    /// <summary>
    /// The same library with your own sets added after the wiki's. The wiki's arenas keep their keys, so nothing chosen before is lost.
    /// </summary>
    public Library With(IEnumerable<MarkSet> own)
    {
        var all = new Dictionary<ushort, IReadOnlyList<Spot>>(duties);
        foreach (var set in own)
        {
            var duty = Shared(set.Duty);
            var spots = all.GetValueOrDefault(duty)?.ToList() ?? [];
            var near = spots.Count == 0 ? null : spots.MinBy(s => s.Sets.Min(o => o.DistanceTo(set)));
            if (near is not null && near.Sets.Any(o => o.DistanceTo(set) < SameArena))
                spots[spots.IndexOf(near)] = near with { Sets = [.. near.Sets, set] };
            else
                spots.Add(new Spot(spots.Count == 0 ? $"{duty}" : $"{duty}|{set.Choice}", [set]));
            all[duty] = spots;
        }

        return new Library(all);
    }

    public static ushort Shared(ushort duty) => SharedWith.GetValueOrDefault(duty, duty);

    /// <summary>The choice is remembered by title, so two sets of one duty must not share one.</summary>
    private static List<MarkSet> Named(IEnumerable<MarkSet> sets)
    {
        var used = new HashSet<string>();
        var result = new List<MarkSet>();
        foreach (var set in sets)
        {
            var title = set.Title;
            if (used.Contains(title) && set.OwnName.Length > 0)
                title = $"{set.Title}: {set.OwnName}";
            var full = title;
            for (var n = 2; !used.Add(title); n++)
                title = $"{full} ({n})";
            result.Add(set with { Title = title });
        }

        return result;
    }

    private static IReadOnlyList<Spot> Arenas(ushort duty, List<MarkSet> sets)
    {
        var arenas = new List<List<MarkSet>>();
        foreach (var set in sets)
        {
            var near = arenas.Where(a => a.Any(s => s.DistanceTo(set) < SameArena)).ToList();
            if (near.Count == 0)
            {
                arenas.Add([set]);
                continue;
            }

            near[0].Add(set);
            foreach (var other in near.Skip(1))
            {
                near[0].AddRange(other);
                arenas.Remove(other);
            }
        }

        return arenas.Select(a => new Spot(arenas.Count == 1 ? $"{duty}" : $"{duty}|{a[0].Title}", a)).ToList();
    }
}
