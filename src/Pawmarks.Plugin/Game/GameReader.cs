using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Event;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Pawmarks.Core;

namespace Pawmarks.Plugin.Game;

/// <summary>Reads where you are and asks the game to place or clear waymarks, the way its own preset list does.</summary>
internal sealed unsafe class GameReader(ICondition condition, IObjectTable objects) : IGame
{
    // The game allows its own waymark presets only in these kinds of duty.
    private const byte FirstAllowed = 1, WideOpenKind = 3;

    private static byte Kind => (byte)EventFramework.GetCurrentContentType();

    public ushort Duty
    {
        get
        {
            // Loading is left to Ready: being moved inside a duty must not look like entering it again.
            var main = GameMain.Instance();
            return main is null ? (ushort)0 : main->CurrentContentFinderConditionId;
        }
    }

    public bool WideOpen => Kind == WideOpenKind;

    public bool Ready => objects.LocalPlayer is not null && MarkingController.Instance() is not null
        && !condition[ConditionFlag.BetweenAreas] && !condition[ConditionFlag.BetweenAreas51]
        && !condition[ConditionFlag.OccupiedInCutSceneEvent] && !condition[ConditionFlag.DutyRecorderPlayback];

    public bool Allowed => Kind is >= FirstAllowed and <= WideOpenKind;

    public bool InCombat => condition[ConditionFlag.InCombat];

    public Vector3 Position => objects.LocalPlayer?.Position ?? default;

    public IReadOnlyList<Vector3?> Marks
    {
        get
        {
            var result = new Vector3?[MarkSet.Count];
            var marks = MarkingController.Instance()->FieldMarkers;
            for (var i = 0; i < result.Length; i++)
            {
                if (marks[i].Active)
                    result[i] = new Vector3(marks[i].X, marks[i].Y, marks[i].Z) / 1000f;
            }

            return result;
        }
    }

    public Answer Place(MarkSet set)
    {
        var placement = new MarkerPresetPlacement();
        for (var i = 0; i < MarkSet.Count; i++)
        {
            if (set.Marks[i] is not { } at)
                continue;
            placement.Active[i] = true;
            placement.X[i] = Thousandths(at.X);
            placement.Y[i] = Thousandths(at.Y);
            placement.Z[i] = Thousandths(at.Z);
        }

        return (Answer)MarkingController.Instance()->PlacePreset(&placement);
    }

    public Answer Clear() => (Answer)MarkingController.Instance()->ClearFieldMarkers();

    private static int Thousandths(float value) => (int)MathF.Round(value * 1000f);
}
