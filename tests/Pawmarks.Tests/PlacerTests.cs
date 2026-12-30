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
        public List<OwnSet> Mine { get; } = [];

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

    private static Vector3?[] Theirs(float x)
    {
        var marks = new Vector3?[8];
        marks[0] = new(x, 0, 100);
        marks[7] = new(x + 5, 1.5f, 90);
        return marks;
    }

    [Fact]
    public void Someone_elses_marks_can_be_saved_and_go_up_next_time()
    {
        game.Marks = Theirs(120);
        game.Duty = 10;
        Run();
        Assert.True(placer.SaveNow("  My   group's  "));
        Run();
        Assert.Equal(0, game.Calls);
        Assert.Equal(["First", "Second", "My group's"], placer.Here!.Sets.Select(s => s.Title));
        game.Duty = 0;
        Run();
        game.Marks = new Vector3?[8];
        game.Duty = 10;
        Run();
        Assert.True(MarkSet.Same(Theirs(120), game.Marks));
    }

    [Fact]
    public void Marks_can_be_saved_where_the_wiki_has_none()
    {
        game.Marks = Theirs(120);
        game.Duty = 99;
        Run();
        Assert.True(placer.SaveNow("Mine"));
        game.Marks = new Vector3?[8];
        Run();
        Assert.Equal(0, game.Calls);
        placer.PlaceNow();
        Run();
        Assert.Equal(120, A);

        // The wiki adding sets for it later does not take the place of yours.
        placer.Library = new Library(WikiParser.Sets("P", ParserTests.Block("Mine", ParserTests.Json(99, 100))));
        Run();
        Assert.NotNull(placer.Chosen(placer.Here!)!.Mine);
    }

    [Fact]
    public void Nothing_is_saved_without_marks_a_new_name_or_a_duty()
    {
        Assert.False(placer.SaveNow("Mine"));
        game.Duty = 99;
        Run();
        Assert.False(placer.SaveNow("Mine"));
        game.Marks = Theirs(120);
        Assert.False(placer.SaveNow("  "));
        Assert.True(placer.SaveNow("Mine"));
        Assert.False(placer.SaveNow("mine"));
        Assert.Single(game.Mine);
    }

    [Fact]
    public void Saving_far_from_the_wikis_arena_keeps_the_choice_made_there()
    {
        game.Choices["10"] = "Second";
        game.Duty = 10;
        Run();
        game.Position = new(900, 0, 100);
        game.Marks = Theirs(900);
        Assert.True(placer.SaveNow("Last phase"));
        Run();
        Assert.Equal(900, A);
        Assert.Equal("Second", placer.Chosen(placer.Library.For(10)[0])!.Title);
        Assert.Equal("Last phase", placer.Chosen(placer.Here!)!.Title);
    }

    [Fact]
    public void Deleting_leaves_the_ground_alone_and_goes_back_to_the_wikis_set()
    {
        game.Duty = 10;
        Run();
        game.Position = new(900, 0, 100);
        game.Marks = Theirs(900);
        placer.SaveNow("Far");
        placer.PlaceNow();
        Run();
        var calls = game.Calls;
        placer.Delete(game.Mine[0]);
        Run();
        Assert.Equal(calls, game.Calls);
        Assert.Equal(900, A);
        Assert.Empty(game.Mine);
        Assert.Equal("First", placer.Chosen(placer.Here!)!.Title);
    }

    [Fact]
    public void A_damaged_saved_set_is_skipped()
    {
        game.Mine.Add(new OwnSet { Duty = 10, Name = "Broken", Marks = [null, [1]] });
        game.Mine.Add(new OwnSet { Duty = 10, Name = "Empty", Marks = new float[]?[8] });
        placer.Library = Library.None;
        Assert.Empty(placer.Library.For(10));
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
