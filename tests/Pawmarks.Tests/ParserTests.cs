using System.Numerics;
using Pawmarks.Core;
using Pawmarks.Core.About;

namespace Pawmarks.Tests;

public class ParserTests
{
    internal static string Json(int duty, float x, float y = 0, float z = 100, string name = "n")
        => FormattableString.Invariant($$$"""{"Name":"{{{name}}}","MapID":{{{duty}}},"A":{"X":{{{x}}},"Y":{{{y}}},"Z":{{{z}}},"ID":0,"Active":true},"B":{"X":0,"Y":0,"Z":0,"ID":1,"Active":false}}""");

    internal static string Block(string heading, string json) => $"### {heading}\n```json\n{json}\n```\n";

    [Fact]
    public void Reads_title_notes_picture_and_marks()
    {
        var page = "## Fight\n### Clocks **here**\nStand [here](https://x.y/z).<br>\n```json\n" + Json(1006, 90.5f)
            + "\n```\n\n![](https://i.imgur.com/a.png)\n### Next\n```json\n" + Json(1006, 80) + "\n```";
        var sets = WikiParser.Sets("P", page);
        Assert.Equal(["Clocks here", "Next"], sets.Select(s => s.Title));
        Assert.Equal("Stand here.", sets[0].Notes);
        Assert.Equal("https://i.imgur.com/a.png", sets[0].Picture);
        Assert.Null(sets[1].Picture);
        Assert.Empty(sets[1].Notes);
        Assert.Equal(new Vector3(90.5f, 0, 100), sets[0].Marks[0]);
        Assert.All(sets[0].Marks.Skip(1), m => Assert.Null(m));
    }

    [Fact]
    public void Sub_headings_join_and_a_missing_heading_uses_the_sets_own_name()
    {
        var sets = WikiParser.Sets("P", "## F\n```json\n" + Json(1, 1, name: "Own") + "\n```\n### Boss\n#### (A/1)\n```json\n" + Json(1, 1) + "\n```");
        Assert.Equal(["Own", "Boss (A/1)"], sets.Select(s => s.Title));
    }

    [Theory]
    [InlineData("PRESET GOES HERE")]
    [InlineData("[1]")]
    [InlineData("{\"MapID\":99999999}")]
    [InlineData("{\"MapID\":5,\"A\":{\"Active\":true}}")]
    [InlineData("{\"MapID\":5,\"A\":{\"X\":1e30,\"Y\":0,\"Z\":0,\"Active\":true}}")]
    [InlineData("{\"MapID\":5,\"A\":5}")]
    [InlineData("{\"MapID\":\"5\",\"A\":{\"X\":1,\"Y\":0,\"Z\":0,\"Active\":true}}")]
    [InlineData("{\"MapID\":5,\"A\":{\"X\":1,\"Y\":0,\"Z\":0,\"Active\":false}}")]
    public void Odd_blocks_are_skipped(string json) => Assert.Empty(WikiParser.Sets("P", Block("T", json)));

    [Fact]
    public void Links_stay_on_this_wiki()
    {
        var links = WikiParser.Links("""
            * [a](https://github.com/Em-Six/FFXIVWaymarkPresets/wiki/Eden's-Gate-(Savage))
            * [b](https://github.com/Em-Six/FFXIVWaymarkPresets/wiki/Ultimates) [c](https://github.com/other/thing/wiki/No)
            * [d](https://github.com/Em-Six/FFXIVWaymarkPresets/wiki/Ultimates#part)
            """);
        Assert.Equal(["Eden's-Gate-(Savage)", "Ultimates"], links);
    }

    [Fact]
    public void Savage_shares_the_normal_sets_and_same_titles_are_told_apart()
    {
        var lib = new Library(WikiParser.Sets("P", Block("S", Json(878, 1)) + Block("S", Json(879, 2)) + Block("S", Json(878, 3))));
        Assert.Equal(["S", "S: n", "S: n (2)"], lib.For(879).Single().Sets.Select(s => s.Title));
        Assert.Same(lib.For(878), lib.For(879));
        Assert.Empty(lib.For(1));
    }

    [Fact]
    public async Task Reader_follows_links_and_keeps_the_old_copy_of_a_failed_page()
    {
        const string Base = "https://github.com/Em-Six/FFXIVWaymarkPresets/wiki/";
        var old = new WikiCache { Pages = { ["Bad"] = "old", ["Removed"] = "gone" } };
        var read = await WikiReader.Read(
            name => name switch
            {
                "Home" => Task.FromResult<string?>($"[a]({Base}One) [b]({Base}Bad) [c]({Base}Missing)"),
                "One" => Task.FromResult<string?>($"[a]({Base}Two) [h]({Base}Home)"),
                "Two" => Task.FromResult<string?>("two"),
                "Bad" => throw new HttpRequestException(),
                _ => Task.FromResult<string?>(null),
            },
            old, DateTime.UnixEpoch);
        Assert.Equal(["Bad", "Home", "One", "Two"], read.Pages.Keys.Order());
        Assert.Equal("old", read.Pages["Bad"]);
        Assert.Equal(1, read.Failed);
        await Assert.ThrowsAsync<HttpRequestException>(() => WikiReader.Read(_ => throw new HttpRequestException(), old, DateTime.UnixEpoch));
    }

    [Fact]
    public void The_wiki_is_read_daily_sooner_after_a_failure_and_by_hand_once_a_minute()
    {
        var now = DateTime.UnixEpoch.AddDays(100);
        var whole = new WikiCache { Checked = now.AddHours(-1) };
        var part = new WikiCache { Checked = now.AddHours(-1), Failed = 1 };
        Assert.True(WikiTimes.Due(null, default, now));
        Assert.False(WikiTimes.Due(whole, default, now));
        Assert.True(WikiTimes.Due(whole, default, now.AddHours(20)));
        Assert.True(WikiTimes.Due(part, now.AddMinutes(-16), now));
        Assert.False(WikiTimes.Due(part, now.AddMinutes(-14), now));
        Assert.False(WikiTimes.MayAsk(now.AddSeconds(-30), now));
        Assert.True(WikiTimes.MayAsk(now.AddSeconds(-61), now));
    }

    [Fact]
    public void Changelog_is_shipped_and_has_this_version()
        => Assert.Contains(ReleaseNotes.LoadEmbedded(), e => e.Version == new Version(0, 1, 0, 0) && e.Lines.Count > 0);
}
