using Dalamud.Configuration;
using Pawmarks.Core;

namespace Pawmarks.Plugin;

[Serializable]
public sealed class Configuration : IPluginConfiguration, ISettings
{
    public int Version { get; set; } = 1;

    public bool Enabled { get; set; } = true;
    public bool OpenInDuty { get; set; } = true;
    public bool ChatMessages { get; set; } = true;
    public string LastSeenChangelog { get; set; } = string.Empty;
    public Dictionary<string, string> Choices { get; set; } = [];
    public List<Pick> Picks { get; set; } = [];
    public List<OwnSet> Mine { get; set; } = [];
}
