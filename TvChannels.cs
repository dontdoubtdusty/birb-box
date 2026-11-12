using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

// The TV's channel lineup; nothing in here draws or plays.
//  - TV/channels.txt (made with a default lineup the first time) says what each channel number shows:
//      archive <collection>   public-domain videos from that Internet Archive collection
//      folder <name>          your own videos in TV/<name>
//    Sub-folders of TV that aren't listed get the free numbers from 2 up. Every other number is snow.
//  - Each channel broadcasts on its own clock: a program has a start time, so you tune in mid-show and
//    flipping away and back finds it further along, like the radio's folder stations.
//  - Internet Archive: a search for the collection's public-domain videos (kept in TV/cache for a week),
//    then one item's file list to pick an episode. Both run in the background; results reach the main thread
//    through a queue, the same way WebStations does it.
// While developing, the TV folder sits in the project (next to BirdsApp.csproj, git-ignored); in a Release copy, next to the .exe.
public class TvChannels
{
    private static readonly string[] Playable = { ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".webm", ".mpg", ".mpeg", ".wmv", ".ogv" };
    private const int SearchRows = 300;              // how many of a collection's most-watched items to pick from
    private static readonly TimeSpan CacheAge = TimeSpan.FromDays(7);
    private const float JoinLateShare = 0.7f;        // a first tune lands somewhere in the first 70% of a show
    private const double RetryDelay = 30;            // seconds before looking again after a channel found nothing

    public string Folder { get; }
    private readonly Dictionary<int, TvChannel> channels = new();
    private readonly ConcurrentQueue<Action> finished = new();
    private static readonly Stopwatch clock = Stopwatch.StartNew();    // the channels' clock; keeps running while paused
    public static double Now => clock.Elapsed.TotalSeconds;

    public TvChannels()
    {
        Folder = Path.Combine(Assets.ProjectFolder ?? AppContext.BaseDirectory, "TV");
    }

    public TvChannel? Get(int number) => channels.TryGetValue(number, out TvChannel? channel) ? channel : null;

    // Reads the lineup and the folders. Called on load; cheap, so it can run again when the set is switched on.
    public void Load()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string lineupPath = Path.Combine(Folder, "channels.txt");
            if (!File.Exists(lineupPath)) File.WriteAllText(lineupPath, DefaultLineup);
            ReadLineup(File.ReadAllLines(lineupPath));
        }
        catch (Exception e)
        {
            EventLog.Add($"The TV couldn't read its channels: {e.Message}");
        }
    }

    // Runs the background results on the main thread. Call every frame.
    public void Update()
    {
        while (finished.TryDequeue(out Action? action)) action();
    }

    private const string DefaultLineup =
        "# Birb Cube TV channels. One line per channel: the number (2 to 13), a colon, then what plays.\r\n" +
        "#   archive <collection>   public-domain videos from that Internet Archive collection (needs the internet)\r\n" +
        "#   folder <name>          your own videos in the folder of that name, here in the TV folder\r\n" +
        "# Sub-folders of TV that aren't listed here get the free channel numbers from 2 up.\r\n" +
        "# Videos: mp4, m4v, mkv, avi, mov, webm, mpg, wmv, ogv.\r\n" +
        "3: archive classic_tv\r\n" +
        "5: archive classic_cartoons\r\n" +
        "7: archive classic_tv_commercials\r\n";

    // Fills the channels from the lineup lines, then gives unlisted folders the free numbers.
    private void ReadLineup(string[] lines)
    {
        var kept = new Dictionary<int, TvChannel>(channels);    // channels keep their clock when the lineup is read again
        channels.Clear();
        var listedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            int colon = line.IndexOf(':');
            if (colon < 0 || !int.TryParse(line[..colon].Trim(), out int number)) continue;
            if (number < Tv.LowestChannel || number > Tv.HighestChannel) continue;
            string[] words = line[(colon + 1)..].Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2) continue;

            TvChannel? channel = words[0].ToLowerInvariant() switch
            {
                "archive" => new TvChannel(number, TvSource.Archive, words[1].Trim()),
                "folder" => new TvChannel(number, TvSource.Folder, words[1].Trim()),
                _ => null,
            };
            if (channel == null) continue;
            if (channel.Source == TvSource.Folder) listedFolders.Add(channel.Key);
            channels[number] = Reuse(kept, channel);
        }

        int next = Tv.LowestChannel;
        foreach (string folder in Directory.GetDirectories(Folder).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            string name = Path.GetFileName(folder);
            if (name.Equals("cache", StringComparison.OrdinalIgnoreCase) || listedFolders.Contains(name)) continue;
            while (next <= Tv.HighestChannel && channels.ContainsKey(next)) next++;
            if (next > Tv.HighestChannel) break;
            channels[next] = Reuse(kept, new TvChannel(next, TvSource.Folder, name));
        }

        foreach (TvChannel channel in channels.Values.Where(c => c.Source == TvSource.Folder)) ScanFolder(channel);
    }

    // The same channel from before (same number and source) keeps its program and clock.
    private static TvChannel Reuse(Dictionary<int, TvChannel> kept, TvChannel fresh)
    {
        return kept.TryGetValue(fresh.Number, out TvChannel? old) && old.Source == fresh.Source && old.Key == fresh.Key ? old : fresh;
    }

    private void ScanFolder(TvChannel channel)
    {
        string path = Path.Combine(Folder, channel.Key);
        channel.Files = Directory.Exists(path)
            ? Directory.GetFiles(path, "*", SearchOption.AllDirectories).Where(f => Playable.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList()
            : new List<string>();
    }

    // ---------------- PROGRAMS ----------------

    // What the channel is showing right now, and how far into it; asks for the next program if the last one ended.
    // Null while one is still being found (or there's nothing to find).
    public TvProgram? Showing(TvChannel channel)
    {
        TvProgram? program = channel.Program;
        if (program != null && program.Length > 0 && Now - program.StartedAt >= program.Length) program = null;
        if (program == null) Advance(channel, joinLate: channel.Program == null && !channel.EverShown);
        return channel.Program;
    }

    // The program ended or wouldn't play: on to the next one, starting now.
    public void Advance(TvChannel channel) => Advance(channel, joinLate: false);

    private void Advance(TvChannel channel, bool joinLate)
    {
        channel.Program = null;
        if (channel.Finding || Now < channel.RetryAt) return;
        if (channel.Source == TvSource.Folder)
        {
            if (channel.Files.Count == 0) return;
            string file = channel.Files[Random.Shared.Next(channel.Files.Count)];
            channel.Program = new TvProgram(file, Path.GetFileNameWithoutExtension(file), 0, Now);
            channel.EverShown = true;
            return;
        }
        channel.Finding = true;
        string collection = channel.Key;
        Task.Run(async () =>
        {
            TvProgram? found = null;
            string? error = null;
            try { found = await FindArchiveProgram(collection, joinLate); }
            catch (Exception e) { error = e.Message; }
            finished.Enqueue(() =>
            {
                channel.Finding = false;
                channel.Program = found;
                channel.EverShown |= found != null;
                channel.Offline = found == null;
                if (found == null) channel.RetryAt = Now + RetryDelay;
                if (error != null && !channel.ReportedError)
                {
                    EventLog.Add($"TV channel {channel.Number} ({channel.Name}) found nothing to show: {error}");
                    channel.ReportedError = true;
                }
            });
        });
    }

    // One random episode from the collection: a random item from its public-domain list, then a random video file in it.
    private async Task<TvProgram?> FindArchiveProgram(string collection, bool joinLate)
    {
        List<string> items = await ArchiveItems(collection);
        if (items.Count == 0) return null;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            string id = items[Random.Shared.Next(items.Count)];
            using JsonDocument doc = JsonDocument.Parse(await WebStations.Http.GetStringAsync($"https://archive.org/metadata/{Uri.EscapeDataString(id)}/files"));
            if (!doc.RootElement.TryGetProperty("result", out JsonElement files)) continue;

            var videos = new List<(string name, double length)>();
            foreach (JsonElement file in files.EnumerateArray())
            {
                string name = file.TryGetProperty("name", out JsonElement n) ? n.GetString() ?? "" : "";
                if (!name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) continue;
                double length = file.TryGetProperty("length", out JsonElement l) ? ParseLength(l.GetString()) : 0;
                if (length > 0) videos.Add((name, length));
            }
            if (videos.Count == 0) continue;

            (string pick, double seconds) = videos[Random.Shared.Next(videos.Count)];
            string url = $"https://archive.org/download/{Uri.EscapeDataString(id)}/{string.Join('/', pick.Split('/').Select(Uri.EscapeDataString))}";
            double into = joinLate ? Random.Shared.NextDouble() * seconds * JoinLateShare : 0;
            return new TvProgram(url, Path.GetFileNameWithoutExtension(pick).Replace('_', ' '), seconds, Now - into);
        }
        return null;
    }

    // The collection's public-domain video items, from the cache if it's under a week old, else from the search.
    private async Task<List<string>> ArchiveItems(string collection)
    {
        string cacheFolder = Path.Combine(Folder, "cache");
        string cachePath = Path.Combine(cacheFolder, collection + ".txt");
        if (File.Exists(cachePath) && DateTime.Now - File.GetLastWriteTime(cachePath) < CacheAge)
        {
            List<string> cached = File.ReadAllLines(cachePath).Where(l => l.Length > 0).ToList();
            if (cached.Count > 0) return cached;
        }

        string query = $"collection:({collection}) AND mediatype:movies AND licenseurl:*publicdomain*";
        string url = "https://archive.org/advancedsearch.php?q=" + Uri.EscapeDataString(query) +
                     $"&fl[]=identifier&rows={SearchRows}&sort[]=downloads+desc&output=json";
        using JsonDocument doc = JsonDocument.Parse(await WebStations.Http.GetStringAsync(url));
        var items = doc.RootElement.GetProperty("response").GetProperty("docs").EnumerateArray()
            .Select(d => d.GetProperty("identifier").GetString() ?? "").Where(s => s.Length > 0).ToList();
        if (items.Count > 0)
        {
            Directory.CreateDirectory(cacheFolder);
            File.WriteAllLines(cachePath, items);
        }
        return items;
    }

    // "1519.65" or "25:19" or "1:02:03", in seconds; 0 if it can't be read.
    private static double ParseLength(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)) return seconds;
        double total = 0;
        foreach (string part in text.Split(':'))
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return 0;
            total = total * 60 + v;
        }
        return total;
    }
}

public enum TvSource { Archive, Folder }

// One channel: where its shows come from, and what it's broadcasting now.
public class TvChannel
{
    public int Number { get; }
    public TvSource Source { get; }
    public string Key { get; }                   // the collection or the folder name
    public string Name => Source == TvSource.Folder ? Key : Key.Replace('_', ' ');
    public List<string> Files = new();           // a folder channel's videos
    public TvProgram? Program;
    public bool Finding;                         // a program is being looked up in the background
    public bool Offline;                         // the last lookup found nothing (no internet, or an empty collection)
    public double RetryAt;                       // after a failed lookup, wait until then before trying again
    public bool EverShown;                       // later programs start from their beginning
    public bool ReportedError;

    public TvChannel(int number, TvSource source, string key)
    {
        Number = number;
        Source = source;
        Key = key;
    }
}

// One show on a channel. Length 0: not known (folder videos); it plays to its end.
// StartedAt is on TvChannels' clock, so how far in it is = Now - StartedAt.
public record TvProgram(string Source, string Title, double Length, double StartedAt);
