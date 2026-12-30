using System.Numerics;
using Pawmarks.Core;

namespace Pawmarks.Tests;

public class PlacerTests
{
    private sealed class Pretend : IGame, ISettings
    {
        public ushort Duty { get; set; }
        public bool WideOpen { get; set; }
        public bool Ready { get; set; } = true;
        public bool InCombat { get; set; }
        public Vector3 Position { get; set; } = new(100, 0, 100);
        public IReadOnlyList<Vector3?> Marks { get; set; } = new Vector3?[8];
        public Answer Next { get; set; }
        public bool Ignores { get; set; }
        public int Calls { get; private set; }
        public bool Enabled { get; set; } = true;
        public Dictionary<string, string> Choices { get; } = [];

        public Answer Place(MarkSet set)
        {
            Assert.False(InCombat);
            Calls++;
            if (Next == Answer.Done && !Ignores)
                Marks = set.Marks;
            return Next;
        }

        public Answer Clear()
        {
            Calls++;
            Marks = new Vector3?[8];
            return Answer.Done;
        }
    }

    private readonly Pretend game = new();
    private readonly List<string> said = [];
    private readonly Placer placer;
    private DateTime now = DateTime.UnixEpoch;

    public PlacerTests()
    {
        placer = new Placer(game, game, () => { }, said.Add)
        {
            Library = new Library(WikiParser.Sets("P",
                ParserTests.Block("First", ParserTests.Json(10, 100)) + ParserTests.Block("Second", ParserTests.Json(10, 110))
                + ParserTests.Block("Boss 1", ParserTests.Json(20, 100)) + ParserTests.Block("Boss 2", ParserTests.Json(20, 500))
                + ParserTests.Block("Boss 2 other", ParserTests.Json(20, 510)))),
        };
    }

    private void Run(double seconds = 5)
    {
        for (var end = now.AddSeconds(seconds); now < end; now = now.AddMilliseconds(250))
            placer.Tick(now);
    }

    private float? A => game.Marks[0]?.X;

    [Fact]
    public void Entering_puts_the_first_set_up_once()
    {
        game.Duty = 10;
        Run();
        Assert.Equal(100, A);
        Assert.Equal(1, game.Calls);
        game.Marks = new Vector3?[8];
        Run();
        Assert.Null(A);
        game.Duty = 0;
        Run();
        game.Duty = 10;
        Run();
        Assert.Equal(100, A);
    }

    [Fact]
    public void Nothing_happens_while_off_loading_or_in_a_duty_without_sets()
    {
        game.Enabled = false;
        game.Duty = 10;
        Run();
        game.Enabled = true;
        game.Ready = false;
        Run();
        game.Duty = 99;
        game.Ready = true;
        Run();
        Assert.Equal(0, game.Calls);
    }

    [Fact]
    public void Someone_elses_marks_stay_until_a_set_is_picked()
    {
        var theirs = new Vector3?[8];
        theirs[3] = Vector3.One;
        game.Marks = theirs;
        game.Duty = 10;
        Run();
        Assert.Same(theirs, game.Marks);
        placer.Choose(placer.Here!, placer.Here!.Sets[1]);
        Run();
        Assert.Equal(110, A);
        Assert.Equal("Second", game.Choices["10"]);
    }

    [Fact]
    public void Marks_that_appear_while_ours_are_on_their_way_stay()
    {
        game.Duty = 10;
        game.Ignores = true;
        Run(2);
        Assert.Equal(1, game.Calls);
        var theirs = new Vector3?[8];
        theirs[3] = Vector3.One;
        game.Marks = theirs;
        game.Ignores = false;
        Run(10);
        Assert.Same(theirs, game.Marks);
    }

    [Fact]
    public void Choice_is_used_next_time_and_a_vanished_choice_falls_back()
    {
        game.Choices["10"] = "Second";
        game.Duty = 10;
        Run();
        Assert.Equal(110, A);
        game.Choices["10"] = "No longer there";
        Assert.Equal("First", placer.Chosen(placer.Here!)!.Title);
    }

    [Fact]
    public void No_waymarks_takes_them_down_and_stays_that_way()
    {
        game.Duty = 10;
        Run();
        placer.Choose(placer.Here!, null);
        Run();
        Assert.Null(A);
        game.Duty = 0;
        Run();
        var calls = game.Calls;
        game.Duty = 10;
        Run();
        Assert.Equal(calls, game.Calls);
    }

    [Fact]
    public void Clearing_lasts_for_the_whole_duty()
    {
        game.Duty = 20;
        Run();
        placer.ClearNow();
        Run();
        Assert.Null(A);
        game.Position = new(500, 0, 100);
        Run();
        Assert.Null(A);
        placer.PlaceNow();
        Run();
        Assert.Equal(500, A);
    }

    [Fact]
    public void The_next_boss_gets_its_marks_when_near_and_out_of_combat()
    {
        game.Position = new(-300, 0, 100);
        game.Duty = 20;
        Run();
        Assert.Equal(100, A);
        game.Position = new(350, 0, 100);
        Run();
        Assert.Equal(100, A);
        game.InCombat = true;
        game.Position = new(480, 0, 100);
        Run();
        Assert.Equal(100, A);
        game.InCombat = false;
        Run();
        Assert.Equal(500, A);
        Assert.Equal(2, game.Calls);
    }

    [Fact]
    public void Wide_open_places_wait_until_a_boss_is_near()
    {
        game.WideOpen = true;
        game.Position = new(-300, 0, 100);
        game.Duty = 20;
        Run();
        Assert.Null(placer.Here);
        Assert.Equal(0, game.Calls);
        game.Position = new(90, 0, 100);
        Run();
        Assert.Equal(100, A);
    }

    [Fact]
    public void A_pick_made_in_combat_goes_up_afterwards()
    {
        game.Duty = 10;
        Run();
        game.InCombat = true;
        placer.Choose(placer.Here!, placer.Here!.Sets[1]);
        Run(60);
        Assert.Equal(100, A);
        game.InCombat = false;
        Run();
        Assert.Equal(110, A);
    }

    [Fact]
    public void Being_moved_inside_a_duty_is_not_entering_again()
    {
        game.Duty = 10;
        Run();
        placer.ClearNow();
        Run();
        game.Ready = false;
        Run();
        game.Ready = true;
        Run();
        Assert.Null(A);
    }

    [Theory]
    [InlineData(Answer.TooSoon, 4)]
    [InlineData(Answer.NotAllowedHere, 1)]
    public void Refusals_end(Answer answer, int calls)
    {
        game.Next = answer;
        game.Duty = 10;
        Run(60);
        Assert.Equal(calls, game.Calls);
        Assert.False(placer.Busy);
        Assert.Single(said);
    }

    [Fact]
    public void A_wiki_update_in_a_duty_changes_nothing_on_the_ground()
    {
        game.Duty = 10;
        Run();
        placer.Library = new Library(WikiParser.Sets("P", ParserTests.Block("New", ParserTests.Json(10, 105))));
        Run();
        Assert.Equal(1, game.Calls);
    }
}
