using System.Numerics;

namespace Pawmarks.Core;

/// <summary>The game's answer to placing or clearing waymarks.</summary>
public enum Answer : byte
{
    Done = 0,
    TooSoon = 2,
    Busy = 3,
    InCombat = 4,
    NotAllowedHere = 5,
}

public interface IGame
{
    /// <summary>The duty you are in, 0 when in none. Stays the same while being moved inside a duty.</summary>
    ushort Duty { get; }

    /// <summary>A place with open ground between bosses, where marks only make sense once you are near one.</summary>
    bool WideOpen { get; }

    /// <summary>Loaded in, and not in a cutscene.</summary>
    bool Ready { get; }

    /// <summary>The game's own waymark presets work in this kind of duty. Only sure while <see cref="Ready"/>.</summary>
    bool Allowed { get; }

    bool InCombat { get; }

    Vector3 Position { get; }

    IReadOnlyList<Vector3?> Marks { get; }

    Answer Place(MarkSet set);

    Answer Clear();
}

public interface ISettings
{
    bool Enabled { get; }

    List<Pick> Picks { get; }

    /// <summary>Choices as 0.2.0 kept them, by <see cref="Spot.Key"/>. Each is turned into a <see cref="Pick"/> once its arena is known.</summary>
    Dictionary<string, string> Choices { get; }

    /// <summary>Sets saved from the ground.</summary>
    List<OwnSet> Mine { get; }
}
