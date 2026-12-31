using System.Net;
using System.Text.Json;
using Dalamud.Plugin.Services;
using Pawmarks.Core;

namespace Pawmarks.Plugin;

/// <summary>Keeps a copy of the wiki on this PC and checks for changes once a day. Sends nothing but the page requests.</summary>
internal sealed class WikiService : IDisposable
{
    private const string Raw = "https://raw.githubusercontent.com/wiki/Em-Six/FFXIVWaymarkPresets/";

    private readonly string file;
    private readonly IPluginLog log;
    private readonly HttpClient http;
    private readonly CancellationTokenSource stop = new();
    private WikiCache? cache;
    private DateTime lastTry;
    private int running;
    private volatile Library library = Library.None;
    private volatile string status = "Reading the wiki for the first time.";

    public WikiService(string folder, IPluginLog log)
    {
        this.log = log;
        file = Path.Combine(folder, "wiki.json");
        http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 2_000_000 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Pawmarks");
        Start(true);
    }

    public Library Library => library;

    public string Status => status;

    public bool Busy => Volatile.Read(ref running) != 0;

    /// <summary>Whether a check asked for by hand may start now.</summary>
    public bool MayAsk => !Busy && WikiTimes.MayAsk(lastTry, DateTime.UtcNow);

    /// <summary>Checks the wiki when the copy is a day old or missing pages. Cheap to call often.</summary>
    public void Tick(DateTime now)
    {
        if (!Busy && WikiTimes.Due(cache, lastTry, now))
            Start(false);
    }

    /// <summary>Checks now if it may, and says what it did.</summary>
    public string Refresh()
    {
        if (Busy)
            return "Already checking the wiki.";
        if (!MayAsk)
            return "The wiki was checked a moment ago. Try again in a minute.";
        Start(false);
        return "Checking the wiki.";
    }

    public void Dispose()
    {
        stop.Cancel();
        http.Dispose();
    }

    private void Start(bool loadOnly)
    {
        if (Interlocked.Exchange(ref running, 1) != 0)
            return;
        if (!loadOnly)
            lastTry = DateTime.UtcNow;
        _ = Task.Run(async () =>
        {
            try
            {
                if (loadOnly)
                    Load();
                else
                    await Download().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (stop.IsCancellationRequested)
                    return;
                log.Warning("Pawmarks could not read the wiki: {Type}", ex.GetType().Name);
                status = library.Total > 0 ? $"The wiki could not be reached. Using the copy from {When()}." : "The wiki could not be reached. It will be tried again soon.";
            }
            finally
            {
                Volatile.Write(ref running, 0);
            }
        });
    }

    private void Load()
    {
        if (!File.Exists(file))
            return;
        if (JsonSerializer.Deserialize<WikiCache>(File.ReadAllText(file)) is { } saved)
            Use(saved, saved.ToLibrary());
    }

    private async Task Download()
    {
        status = "Checking the wiki.";
        var read = await WikiReader.Read(Get, cache, DateTime.UtcNow).ConfigureAwait(false);
        stop.Token.ThrowIfCancellationRequested();
        var made = read.ToLibrary();
        if (made.Total == 0)
            throw new InvalidDataException("no waymark sets");
        Use(read, made);
        var part = file + ".new";
        await File.WriteAllTextAsync(part, JsonSerializer.Serialize(read), stop.Token).ConfigureAwait(false);
        File.Move(part, file, true);
    }

    private async Task<string?> Get(string page)
    {
        using var reply = await http.GetAsync(Raw + Uri.EscapeDataString(page) + ".md", stop.Token).ConfigureAwait(false);
        if (reply.StatusCode == HttpStatusCode.NotFound)
            return null;
        reply.EnsureSuccessStatusCode();
        return await reply.Content.ReadAsStringAsync(stop.Token).ConfigureAwait(false);
    }

    private void Use(WikiCache from, Library made)
    {
        cache = from;
        library = made;
        status = $"{made.Total} waymark sets from the wiki, checked {When()}."
            + (from.Failed == 0 ? string.Empty : $" {from.Failed} of its pages could not be reached, so some fights may be missing or out of date. They will be tried again soon.");
    }

    private string When() => cache is null ? "earlier" : cache.Checked.ToLocalTime().ToString("d MMM, HH:mm");
}
