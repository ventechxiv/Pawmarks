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

    public static readonly Library None = new([]);

    private readonly Dictionary<ushort, IReadOnlyList<Spot>> duties;

    public Library(IEnumerable<MarkSet> sets)
    {
        duties = sets.GroupBy(s => Shared(s.Duty)).ToDictionary(g => g.Key, g => Arenas(g.Key, Named(g)));
        Total = duties.Values.Sum(d => d.Sum(s => s.Sets.Count));
    }

    public int Total { get; }

    public IEnumerable<ushort> Duties => duties.Keys;

    public IReadOnlyList<Spot> For(ushort duty) => duties.GetValueOrDefault(Shared(duty)) ?? [];

    private static ushort Shared(ushort duty) => SharedWith.GetValueOrDefault(duty, duty);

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
