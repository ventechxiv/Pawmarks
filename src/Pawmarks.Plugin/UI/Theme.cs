using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Pawmarks.Plugin.UI;

internal static class Theme
{
    public static readonly Vector4 Accent = new(0.80f, 0.66f, 0.98f, 1f);
    public static readonly Vector4 Muted = new(0.66f, 0.64f, 0.70f, 1f);
    public static readonly Vector4 Good = new(0.45f, 0.82f, 0.55f, 1f);
    public static readonly Vector4 Warn = new(0.96f, 0.72f, 0.33f, 1f);

    public static void Hint(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Muted);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    public static void Heading(string text)
    {
        ImGui.Spacing();
        ImGui.TextColored(Accent, text);
        ImGui.Separator();
    }
}
