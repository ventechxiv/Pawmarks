using Dalamud.Plugin.Services;

namespace Pawmarks.Plugin.Game;

/// <summary>
/// Runs detection code so that no error can reach the game. Each spot is reported once per session, and only by type and
/// place: an exception message could contain a name, and the Dalamud log is a file too.
/// </summary>
internal sealed class Guard(IPluginLog log)
{
    private readonly HashSet<string> reported = [];

    public int Errors { get; private set; }

    public string? Last { get; private set; }

    public void Run(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Report(what, ex);
        }
    }

    public void Report(string what, Exception ex)
    {
        Errors++;
        Last = $"{what} ({ex.GetType().Name})";
        lock (reported)
        {
            if (!reported.Add(what + ex.GetType().Name))
                return;
        }

        log.Error("Pawmarks skipped a step: {What}, {Type}\n{Stack}", what, ex.GetType().FullName ?? "error", ex.StackTrace ?? string.Empty);
    }
}
