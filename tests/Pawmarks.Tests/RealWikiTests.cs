using Pawmarks.Core;

namespace Pawmarks.Tests;

/// <summary>Set PAWMARKS_WIKI to a folder with a copy of the wiki to run these. The wiki itself is not kept in this repo.</summary>
public class RealWikiTests
{
    [Fact]
    public async Task Whole_wiki_reads_cleanly()
    {
        var folder = Environment.GetEnvironmentVariable("PAWMARKS_WIKI");
        Assert.SkipWhen(folder is null, "PAWMARKS_WIKI is not set");
        var read = await WikiReader.Read(
            async page => File.Exists(Path.Combine(folder!, page + ".md")) ? await File.ReadAllTextAsync(Path.Combine(folder!, page + ".md")) : null,
            null, DateTime.UtcNow);
        var blocks = Directory.GetFiles(folder!, "*.md").Sum(f => File.ReadAllText(f).Split("\"MapID\"").Length - 1);
        var lib = read.ToLibrary();
        foreach (var duty in lib.Duties.Order())
        {
            foreach (var spot in lib.For(duty))
                TestContext.Current.TestOutputHelper!.WriteLine($"{spot.Key}: {string.Join(" / ", spot.Sets.Select(s => s.Title))}");
        }

        Assert.Equal(blocks, lib.Total);
        Assert.All(lib.Duties.SelectMany(d => lib.For(d)).SelectMany(s => s.Sets), s => Assert.NotEmpty(s.Title));
        Assert.Equal(7, lib.For(761).Count);
        Assert.Equal(3, lib.For(879).Count);
        Assert.Equal(4, lib.For(946).Count);
        Assert.Equal(6, lib.For(1018).Count);
        Assert.Equal(3, lib.For(1079).Count);
        Assert.Single(lib.For(1006));
    }
}
