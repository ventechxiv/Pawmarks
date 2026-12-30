using System.Numerics;

namespace Pawmarks.Core;

/// <summary>Decides when waymarks go up or come down. Call <see cref="Tick"/> a few times a second.</summary>
public sealed class Placer(IGame game, ISettings settings, Action save, Action<string> say)
{
    /// <summary>Marks already up when you load in arrive a moment later; look before placing.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan Between = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Reply = TimeSpan.FromSeconds(3);
    private const int MostTries = 4;
    private const float Near = 100f;
    /// <summary>How much nearer another boss must be, so standing between two does not flip back and forth.</summary>
    private const float Closer = 10f;

    private ushort duty;
    private DateTime? readySince;
    private string? handled;
    private bool handsOff;
    private bool placedHere;
    private IReadOnlyList<Vector3?>? ours;
    private Job? job;
    private Library? wiki;
    private Library library = Library.None;

    /// <summary>Set it to the wiki's sets; it gives those and your own.</summary>
    public Library Library
    {
        get => library;
        set
        {
            if (ReferenceEquals(wiki, value))
                return;
            wiki = value;
            Combine();
        }
    }

    public string Status { get; private set; } = string.Empty;

    public ushort Duty => duty;

    /// <summary>The arena you are at.</summary>
    public Spot? Here { get; private set; }

    public bool Busy => job is not null;

    /// <summary>The set to use there, or null for none.</summary>
    public MarkSet? Chosen(Spot spot)
    {
        if (!settings.Choices.TryGetValue(spot.Key, out var title))
            return spot.Sets[0];
        return title.Length == 0 ? null : spot.Sets.FirstOrDefault(s => s.Choice == title) ?? spot.Sets[0];
    }

    /// <summary>Remembers the choice, and changes the marks now when it is for where you are.</summary>
    public void Choose(Spot spot, MarkSet? set)
    {
        settings.Choices[spot.Key] = set?.Choice ?? string.Empty;
        save();
        if (duty == 0 || Here?.Key != spot.Key)
            return;
        handled = spot.Key;
        handsOff = false;
        job = new Job(set, true);
    }

    /// <summary>Puts up the chosen set now, whatever is there.</summary>
    public void PlaceNow()
    {
        if (Here is null)
        {
            Tell(duty == 0 ? "You are not in a duty." : "There are no waymarks for this place yet.");
            return;
        }

        if (Chosen(Here) is not { } set)
        {
            Tell("This fight is set to no waymarks. Pick a set first.");
            return;
        }

        handled = Here.Key;
        handsOff = false;
        job = new Job(set, true);
    }

    /// <summary>Takes the marks down and puts none up again in this duty unless asked.</summary>
    public void ClearNow()
    {
        if (duty == 0)
        {
            Tell("You are not in a duty.");
            return;
        }

        handsOff = true;
        job = new Job(null, true);
    }

    /// <summary>Keeps the marks on the ground, whoever put them there, and chooses them for this fight. False when nothing was saved.</summary>
    public bool SaveNow(string name)
    {
        name = OwnSet.Tidy(name);
        if (duty == 0 || game.Duty != duty || !game.Ready)
        {
            Tell("Waymarks can only be saved inside a duty.");
            return false;
        }

        if (name.Length == 0)
        {
            Tell("Give the waymarks a name first.");
            return false;
        }

        if (Library.For(duty).SelectMany(s => s.Sets).Any(s => s.Mine is not null && s.Title.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            Tell($"You already have a set called {name} here. Use another name, or delete that one first.");
            return false;
        }

        var marks = game.Marks;
        if (MarkSet.Empty(marks))
        {
            Tell("There are no waymarks on the ground to save.");
            return false;
        }

        var made = OwnSet.From(duty, name, marks);
        settings.Mine.Add(made);
        Combine();
        var spot = Library.For(duty).First(s => s.Sets.Any(o => ReferenceEquals(o.Mine, made)));
        settings.Choices[spot.Key] = spot.Sets.First(o => ReferenceEquals(o.Mine, made)).Choice;
        save();
        Here = Find();
        if (Here?.Key == spot.Key)
            handled = spot.Key;
        Tell(settings.Enabled ? $"Saved as {name}. These go up next time you enter this fight." : $"Saved as {name}, and picked for this fight.");
        return true;
    }

    /// <summary>Forgets a set of your own. The marks on the ground stay as they are.</summary>
    public void Delete(OwnSet set)
    {
        var spot = Library.For(set.Duty).FirstOrDefault(s => s.Sets.Any(o => ReferenceEquals(o.Mine, set)));
        if (!settings.Mine.Remove(set))
            return;
        if (spot is not null && settings.Choices.GetValueOrDefault(spot.Key) == spot.Sets.First(o => ReferenceEquals(o.Mine, set)).Choice)
            settings.Choices.Remove(spot.Key);
        save();
        Combine();
        if (duty != 0 && game.Ready)
        {
            var before = Here?.Key;
            Here = Find();
            if (Here?.Key != before)
                handled = Here?.Key;
        }

        Tell($"Deleted {set.Name}.");
    }

    private void Combine() => library = (wiki ?? Library.None).With(settings.Mine.Select(m => m.ToSet()).OfType<MarkSet>());

    /// <summary>Drops work that was not asked for by hand.</summary>
    public void Stop()
    {
        if (job is { ByHand: false })
            job = null;
    }

    public void Tick(DateTime now)
    {
        if (game.Duty != duty)
            Reset(game.Duty);
        if (duty == 0)
            return;
        if (!game.Ready)
        {
            readySince = null;
            return;
        }

        readySince ??= now;
        Here = Find();
        if (now - readySince < Settle)
            return;
        if (job is null)
            Consider();
        if (job is not null)
            Work(job, now);
    }

    private void Reset(ushort to)
    {
        duty = to;
        readySince = null;
        handled = null;
        handsOff = false;
        placedHere = false;
        ours = null;
        job = null;
        Here = null;
        Status = string.Empty;
    }

    private Spot? Find()
    {
        var spots = Library.For(duty);
        if (spots.Count < 2 && !game.WideOpen)
            return spots.FirstOrDefault();
        var at = game.Position;
        var best = spots.MinBy(s => s.DistanceTo(at));
        if (best is null)
            return null;
        var distance = best.DistanceTo(at);
        var current = Here is null ? null : spots.FirstOrDefault(s => s.Key == Here.Key);
        if (current is not null && current.DistanceTo(at) - distance < Closer)
            return current;
        // The first boss is wanted on the way in, however far the door is. After that, wait until the next one is near.
        return distance <= Near || (current is null && !game.WideOpen) ? best : current;
    }

    private void Consider()
    {
        if (!settings.Enabled || handsOff || Here is null || Here.Key == handled || game.InCombat)
            return;
        var marks = game.Marks;
        var free = MarkSet.Empty(marks) || (ours is not null && MarkSet.Same(marks, ours));
        handled = Here.Key;
        if (!free)
        {
            Tell("Waymarks were already up, so I left them. Pick a set to use yours instead.");
            return;
        }

        // With "no waymarks" chosen, take down our own from the last boss but have nothing to do on the way in.
        var set = Chosen(Here);
        if (set is not null || placedHere)
            job = new Job(set, false);
        else
            Status = "This fight is set to no waymarks.";
    }

    private void Work(Job work, DateTime now)
    {
        var marks = game.Marks;
        var wanted = work.Set?.Marks ?? new Vector3?[MarkSet.Count];
        if (MarkSet.Same(marks, wanted))
        {
            Finish(work);
            return;
        }

        // Someone else put marks up while ours were on their way. Theirs stay.
        if (!work.ByHand && !MarkSet.Empty(marks) && !(ours is not null && MarkSet.Same(marks, ours)))
        {
            job = null;
            Tell("Someone else put waymarks up, so I left them. Pick a set to use yours instead.");
            return;
        }

        if (game.InCombat)
        {
            Status = "Waiting for combat to end.";
            work.Next = now + Between;
            return;
        }

        if (now < work.Next)
            return;
        if (work.Tries >= MostTries)
        {
            job = null;
            Tell("The game did not change the waymarks. Try the button again in a moment.");
            return;
        }

        var answer = work.Set is null ? game.Clear() : game.Place(work.Set);
        switch (answer)
        {
            case Answer.Done:
                work.Tries++;
                work.Next = now + Reply;
                Status = work.Set is null ? "Taking the waymarks down." : "Putting the waymarks up.";
                break;
            case Answer.InCombat:
                work.Next = now + Between;
                break;
            case Answer.NotAllowedHere:
                job = null;
                Tell("The game does not allow waymarks here.");
                break;
            default:
                work.Tries++;
                work.Next = now + Between;
                break;
        }
    }

    private void Finish(Job work)
    {
        job = null;
        ours = work.Set?.Marks;
        placedHere = work.Set is not null;
        Tell(work.Set is null ? "Waymarks are down." : $"Waymarks up: {work.Set.Title}.");
    }

    private void Tell(string text)
    {
        Status = text;
        say(text);
    }

    private sealed class Job(MarkSet? set, bool byHand)
    {
        public MarkSet? Set { get; } = set;
        public bool ByHand { get; } = byHand;
        public int Tries { get; set; }
        public DateTime Next { get; set; }
    }
}
