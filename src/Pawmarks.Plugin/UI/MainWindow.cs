using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using Pawmarks.Core;

namespace Pawmarks.Plugin.UI;

internal sealed class MainWindow : Window
{
    private const string Nothing = "No waymarks";

    private readonly Configuration config;
    private readonly Placer placer;
    private readonly WikiService wiki;
    private readonly Func<ushort, string> dutyName;
    private readonly Action save;
    private readonly Action changelog;
    private readonly Action<Action> later;
    private readonly Version version;
    private Library? listed;
    private List<(ushort Duty, string Name)> duties = [];
    private string search = string.Empty;
    private string newName = string.Empty;
    private OwnSet? deleting;

    public MainWindow(Configuration config, Placer placer, WikiService wiki, Func<ushort, string> dutyName, Version version, Action save, Action changelog, Action<Action> later)
        : base("Pawmarks###PawmarksMain")
    {
        this.config = config;
        this.placer = placer;
        this.wiki = wiki;
        this.dutyName = dutyName;
        this.version = version;
        this.save = save;
        this.changelog = changelog;
        this.later = later;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(380, 240), MaximumSize = new Vector2(2000, 3000) };
        Size = new Vector2(460, 420);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        Now();
        ImGui.Spacing();
        if (ImGui.CollapsingHeader("Choose for other fights"))
            Others();
        if (ImGui.CollapsingHeader("My saved waymarks"))
            Mine();
        if (ImGui.CollapsingHeader("Settings"))
            Settings();
        ImGui.Spacing();
        Theme.Hint(wiki.Status);
    }

    private void Now()
    {
        if (placer.Duty == 0)
        {
            Theme.Hint("Enter a raid and its waymarks go up here.");
            return;
        }

        Theme.Heading(dutyName(placer.Duty));
        if (placer.NotAllowed)
        {
            Theme.Hint("The game does not allow waymark presets in this duty.");
            return;
        }

        var spots = placer.Library.For(placer.Duty);
        if (spots.Count == 0)
        {
            Theme.Hint("The wiki has no waymarks for this duty. You can save your own below.");
            ClearButton();
            if (placer.Status.Length > 0)
                Wrapped(placer.Status);
            SaveBox();
            return;
        }

        foreach (var spot in spots)
            Choice(spot, spots.Count > 1);

        using (ImRaii.Disabled(placer.Busy || placer.Here is null || placer.Chosen(placer.Here) is null))
        {
            if (ImGui.Button("Put them up"))
                later(placer.PlaceNow);
        }

        ImGui.SameLine();
        ClearButton();
        if (placer.Status.Length > 0)
            Wrapped(placer.Status);
        else if (placer.Here is null)
            Theme.Hint("Waymarks go up when you get near a boss.");

        if (placer.Here is { } here && placer.Chosen(here) is { } set)
            About(set);
        SaveBox();
    }

    private void SaveBox()
    {
        ImGui.Spacing();
        var room = ImGui.CalcTextSize("Save these").X + (ImGui.GetStyle().FramePadding.X * 2) + ImGui.GetStyle().ItemSpacing.X;
        ImGui.SetNextItemWidth(-room);
        ImGui.InputTextWithHint("##newname", "Name for the waymarks on the ground", ref newName, OwnSet.LongestName);
        ImGui.SameLine();
        using (ImRaii.Disabled(string.IsNullOrWhiteSpace(newName)))
        {
            if (ImGui.Button("Save these"))
            {
                later(() =>
                {
                    if (placer.SaveNow(newName))
                        newName = string.Empty;
                });
            }
        }

        Tip("Saves the waymarks on the ground now, whoever put them there, and picks them for this fight.");
    }

    private void Mine()
    {
        if (config.Mine.Count == 0)
        {
            Theme.Hint("None yet. In a duty, type a name and press Save these.");
            return;
        }

        for (var i = 0; i < config.Mine.Count; i++)
        {
            var set = config.Mine[i];
            using var id = ImRaii.PushId(i);
            Wrapped($"{set.Name} - {dutyName(set.Duty)}");
            if (!ReferenceEquals(deleting, set))
            {
                if (ImGui.SmallButton("Delete"))
                    deleting = set;
                continue;
            }

            ImGui.TextUnformatted("Delete it for good?");
            ImGui.SameLine();
            if (ImGui.SmallButton("Yes, delete"))
            {
                deleting = null;
                later(() => placer.Delete(set));
            }

            ImGui.SameLine();
            if (ImGui.SmallButton("Keep it"))
                deleting = null;
        }
    }

    private static string Label(MarkSet set) => set.Mine is null ? set.Title : $"{set.Title} (saved by you)";

    private static void Wrapped(string text)
    {
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }

    private void ClearButton()
    {
        if (ImGui.Button("Take them down"))
            later(placer.ClearNow);
        Tip("Takes the waymarks down and leaves them down for the rest of this duty.");
    }

    private void Choice(Spot spot, bool several)
    {
        if (several)
        {
            var here = placer.Here?.Key == spot.Key;
            using var color = ImRaii.PushColor(ImGuiCol.Text, here ? Theme.Good : Theme.Muted);
            Wrapped(here ? $"{spot.Name} (you are here)" : spot.Name);
        }

        var chosen = placer.Chosen(spot);
        if (placer.Gone(spot) is { } gone)
            Theme.Hint($"{gone} is no longer on the wiki. Pick another, or keep this one.");
        ImGui.SetNextItemWidth(-1);
        using var combo = ImRaii.Combo($"##{spot.Key}", chosen is null ? Nothing : Label(chosen));
        if (!combo)
            return;
        foreach (var set in spot.Sets)
        {
            if (ImGui.Selectable(Label(set), ReferenceEquals(set, chosen)))
                later(() => placer.Choose(spot, set));
            if (set.Notes.Length > 0)
                Tip(set.Notes);
        }

        ImGui.Separator();
        if (ImGui.Selectable(Nothing, chosen is null))
            later(() => placer.Choose(spot, null));
    }

    private static void About(MarkSet set)
    {
        if (set.Mine is not null)
            return;
        ImGui.Spacing();
        if (set.Notes.Length > 0)
            Theme.Hint(set.Notes);
        if (set.Picture is not null)
        {
            if (ImGui.SmallButton("See the picture"))
                Util.OpenLink(set.Picture);
            Tip("Opens in your browser.");
            ImGui.SameLine();
        }

        if (ImGui.SmallButton("Open the wiki page"))
            Util.OpenLink(WikiParser.Site + Uri.EscapeDataString(set.Page));
        Tip("Opens in your browser.");
    }

    private void Others()
    {
        if (!ReferenceEquals(listed, placer.Library))
        {
            listed = placer.Library;
            duties = [.. listed.Duties.Select(d => (d, dutyName(d))).Where(d => d.Item2.Length > 0).OrderByDescending(d => d.d)];
        }

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##search", "Search for a fight", ref search, 60);
        using var list = ImRaii.Child("##duties", new Vector2(0, 260), true);
        if (!list)
            return;
        foreach (var (duty, name) in duties)
        {
            if (duty == placer.Duty || !name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;
            var spots = placer.Library.For(duty);
            ImGui.TextUnformatted(name);
            foreach (var spot in spots)
                Choice(spot, spots.Count > 1);
            ImGui.Spacing();
        }
    }

    private void Settings()
    {
        var changed = false;
        var on = config.Enabled;
        if (ImGui.Checkbox("Put waymarks up when I enter a raid", ref on))
        {
            config.Enabled = on;
            if (!on)
                later(placer.Stop);
            changed = true;
        }

        var open = config.OpenInDuty;
        if (ImGui.Checkbox("Open this window when I enter a raid with waymarks", ref open))
        {
            config.OpenInDuty = open;
            changed = true;
        }

        var chat = config.ChatMessages;
        if (ImGui.Checkbox("Tell me in chat what it did (only you see it)", ref chat))
        {
            config.ChatMessages = chat;
            changed = true;
        }

        if (changed)
            save();
        using (ImRaii.Disabled(!wiki.MayAsk))
        {
            if (ImGui.SmallButton("Check the wiki now"))
                wiki.Refresh();
        }

        Tip("Once a minute at most.");

        ImGui.SameLine();
        if (ImGui.SmallButton("What's new"))
            changelog();
        ImGui.SameLine();
        ImGui.TextColored(Theme.Muted, $"Version {version}");
    }

    private static void Tip(string text)
    {
        if (!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            return;
        using var tip = ImRaii.Tooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 28);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }
}
