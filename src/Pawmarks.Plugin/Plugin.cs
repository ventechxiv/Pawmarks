using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Pawmarks.Core;
using Pawmarks.Plugin.Game;
using Pawmarks.Plugin.UI;

namespace Pawmarks.Plugin;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/pawmarks";

    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IChatGui chat;
    private readonly IFramework framework;
    private readonly IDataManager data;
    private readonly Guard guard;
    private readonly Configuration config;
    private readonly WikiService wiki;
    private readonly Placer placer;
    private readonly WindowSystem windows = new("Pawmarks");
    private readonly MainWindow main;
    private readonly WhatsNewWindow whatsNew;
    private DateTime nextTick;
    private ushort openedFor;

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IChatGui chat, IFramework framework, IObjectTable objects,
        ICondition condition, IDataManager data, IPluginLog log)
    {
        this.pi = pi;
        this.commands = commands;
        this.chat = chat;
        this.framework = framework;
        this.data = data;
        guard = new Guard(log);
        config = pi.GetPluginConfig() as Configuration ?? new Configuration();
        wiki = new WikiService(pi.GetPluginConfigDirectory(), log);
        placer = new Placer(new GameReader(condition, objects), config, Save, Say);

        var version = typeof(Plugin).Assembly.GetName().Version ?? new Version(0, 0, 0, 0);
        whatsNew = new WhatsNewWindow(config, Save);
        main = new MainWindow(config, placer, wiki, DutyName, version, Save, whatsNew.ShowAll, Later);
        windows.AddWindow(main);
        windows.AddWindow(whatsNew);

        pi.UiBuilder.Draw += Draw;
        pi.UiBuilder.OpenMainUi += OpenMain;
        pi.UiBuilder.OpenConfigUi += OpenMain;
        framework.Update += OnUpdate;
        commands.AddHandler(Command, new CommandInfo(OnCommand) { HelpMessage = "Open Pawmarks. Also: place · clear · save <name> · on · off · update · changelog" });
        whatsNew.ShowIfUpdated(version);
    }

    public void Dispose()
    {
        commands.RemoveHandler(Command);
        framework.Update -= OnUpdate;
        pi.UiBuilder.Draw -= Draw;
        pi.UiBuilder.OpenMainUi -= OpenMain;
        pi.UiBuilder.OpenConfigUi -= OpenMain;
        windows.RemoveAllWindows();
        wiki.Dispose();
    }

    private void Draw() => guard.Run("window", windows.Draw);

    private void OpenMain() => main.IsOpen = true;

    private void OnUpdate(IFramework _)
    {
        var now = DateTime.UtcNow;
        if (now < nextTick)
            return;
        nextTick = now.AddMilliseconds(250);
        guard.Run("waymarks", () =>
        {
            wiki.Tick(now);
            placer.Library = wiki.Library;
            placer.Tick(now);
            OpenOnEntering();
        });
    }

    private void OpenOnEntering()
    {
        if (placer.Duty == 0)
            openedFor = 0;
        if (placer.Duty == openedFor || placer.Here is null)
            return;
        openedFor = placer.Duty;
        if (config.OpenInDuty)
            main.IsOpen = true;
    }

    private void OnCommand(string command, string args) => guard.Run("command", () =>
    {
        args = args.Trim();
        if (args.Equals("save", StringComparison.OrdinalIgnoreCase) || args.StartsWith("save ", StringComparison.OrdinalIgnoreCase))
        {
            placer.SaveNow(args[4..]);
            return;
        }

        switch (args.ToLowerInvariant())
        {
            case "":
                main.Toggle();
                break;
            case "place":
                placer.PlaceNow();
                break;
            case "clear":
                placer.ClearNow();
                break;
            case "on":
                config.Enabled = true;
                Save();
                Say("On: waymarks go up when you enter a raid.");
                break;
            case "off":
                config.Enabled = false;
                placer.Stop();
                Save();
                Say("Off. /pawmarks place still works when you want it.");
                break;
            case "update":
                wiki.Refresh();
                Say("Checking the wiki.");
                break;
            case "changelog":
                whatsNew.ShowAll();
                break;
            default:
                Say("Try /pawmarks, /pawmarks place, /pawmarks clear, /pawmarks save <name>, /pawmarks on, /pawmarks off, /pawmarks update or /pawmarks changelog.");
                break;
        }
    });

    // Buttons are drawn at a moment when the game should not be changed; do the work in the next game update.
    private void Later(System.Action action) => framework.RunOnTick(() => guard.Run("button", action));

    /// <summary>Empty for a duty that is no longer in the game, such as an old Unreal trial.</summary>
    private string DutyName(ushort duty)
    {
        var name = data.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(duty)?.Name.ExtractText() ?? string.Empty;
        return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
    }

    private void Save()
    {
        try
        {
            pi.SavePluginConfig(config);
        }
        catch (Exception ex)
        {
            guard.Report("saving settings", ex);
        }
    }

    /// <summary>Shown only on this screen; nothing is sent to other players.</summary>
    private void Say(string text)
    {
        if (config.ChatMessages)
            chat.Print(text, "Pawmarks", null);
    }
}
