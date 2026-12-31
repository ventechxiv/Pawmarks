namespace Pawmarks.Core;

/// <summary>What was last read from the wiki, kept on disk.</summary>
public sealed class WikiCache
{
    public DateTime Checked { get; set; }
    public Dictionary<string, string> Pages { get; set; } = [];

    /// <summary>Pages that could not be reached last time. An older copy is used for them if there is one.</summary>
    public int Failed { get; set; }

    public Library ToLibrary() => new(Pages.SelectMany(p => WikiParser.Sets(p.Key, p.Value)));
}

/// <summary>When to look at the wiki again.</summary>
public static class WikiTimes
{
    private static readonly TimeSpan Fresh = TimeSpan.FromHours(20);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(1);

    public static bool Due(WikiCache? cache, DateTime lastTry, DateTime now)
        => now - lastTry > RetryAfter && (cache is null || cache.Failed > 0 || now - cache.Checked > Fresh);

    /// <summary>Whether a check asked for by hand may start.</summary>
    public static bool MayAsk(DateTime lastTry, DateTime now) => now - lastTry > Pause;
}

/// <summary>Starts at the wiki's front page and follows its links to its other pages.</summary>
public static class WikiReader
{
    private const string Front = "Home";
    private const int MostPages = 80;

    /// <param name="get">Fetches one page's text by name; null when the wiki has no such page.</param>
    /// <param name="old">Kept for any page that could not be read this time.</param>
    public static async Task<WikiCache> Read(Func<string, Task<string?>> get, WikiCache? old, DateTime now)
    {
        var pages = new Dictionary<string, string>();
        var seen = new HashSet<string> { Front };
        var next = new List<string> { Front };
        var failed = 0;
        while (next.Count > 0)
        {
            var found = new List<string>();
            foreach (var group in next.Chunk(4))
            {
                foreach (var (name, text, ok) in await Task.WhenAll(group.Select(n => One(n))).ConfigureAwait(false))
                {
                    if (!ok)
                        failed++;
                    if (text is null)
                        continue;
                    pages[name] = text;
                    found.AddRange(WikiParser.Links(text).Where(l => seen.Count < MostPages && seen.Add(l)));
                }
            }

            next = found;
        }

        return new WikiCache { Checked = now, Pages = pages, Failed = failed };

        async Task<(string Name, string? Text, bool Ok)> One(string name)
        {
            try
            {
                return (name, await get(name).ConfigureAwait(false), true);
            }
            catch (Exception ex) when (name != Front && ex is HttpRequestException or TaskCanceledException or IOException)
            {
                return (name, old?.Pages.GetValueOrDefault(name), false);
            }
        }
    }
}
