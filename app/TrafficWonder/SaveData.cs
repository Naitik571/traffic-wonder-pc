using System.IO;
using System.Text.Json;

namespace TrafficWonder;

public sealed class CarRouteRecord
{
    public int Car { get; set; }
    public List<int> Path { get; set; } = new();
}

/// <summary>Persistent record for one level (mirrors profile/slotN/levelM in the original).</summary>
public sealed class LevelRecord
{
    public bool Finished { get; set; }
    public int BestScore { get; set; }
    public int FuelSaved { get; set; }
    public int Boxes { get; set; }
    public int ShUsed { get; set; }
    public int Crashes { get; set; }
    public List<int> StopHands { get; set; } = new();
    public List<CarRouteRecord> Routes { get; set; } = new();

    public List<int> RouteFor(int car)
    {
        foreach (var r in Routes)
            if (r.Car == car) return r.Path;
        return null;
    }

    public void SetRoute(int car, List<int> path)
    {
        Routes.RemoveAll(r => r.Car == car);
        if (path != null && path.Count > 0)
            Routes.Add(new CarRouteRecord { Car = car, Path = new List<int>(path) });
    }
}

public sealed class SaveData
{
    public bool UnlockAll { get; set; }
    public bool Muted { get; set; }
    // Original profile flags: one-time tutorial hints for "out of fuel" and "you can press rewind".
    public bool ShowOutfuelBalloon { get; set; } = true;
    public bool ShowRewindBalloon { get; set; } = true;
    // Original YoStorage keys: master_volume, type1_volume (effects), type2_volume (music),
    // show_autoplay (default 0), show_routes (default 1).
    public double MasterVolume { get; set; } = 1.0;
    public double SfxVolume { get; set; } = 1.0;
    public double MusicVolume { get; set; } = 0.75;
    public bool ShowAutoplay { get; set; } = false;
    public bool ShowRoutes { get; set; } = true;
    public List<LevelRecord> Levels { get; set; } = new();

    /// <summary>Settings toggle: both one-time tutorial banners on or off together.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool ShowHints
    {
        get => ShowOutfuelBalloon || ShowRewindBalloon;
        set { ShowOutfuelBalloon = value; ShowRewindBalloon = value; }
    }

    public LevelRecord Rec(int level)
    {
        while (Levels.Count <= level) Levels.Add(new LevelRecord());
        return Levels[level];
    }

    public LevelRecord RecOrNull(int level) => level >= 0 && level < Levels.Count ? Levels[level] : null;

    /// <summary>Stop hands already spent by finished attempts on every *other* level.</summary>
    public int HandsUsedElsewhere(int level)
    {
        int sum = 0;
        for (int i = 0; i < Levels.Count; i++)
            if (i != level) sum += Math.Max(0, Levels[i].ShUsed);
        return sum;
    }

    /// <summary>Hands that may be placed on this level right now.</summary>
    public int HandsAllowedOn(int level) => Math.Max(0, 18 - HandsUsedElsewhere(level));

    /// <summary>Console counter: the profile-wide budget left (18 minus every level's best usage).</summary>
    public int HandsRemaining(int level)
    {
        int used = 0;
        for (int i = 0; i < Levels.Count; i++) used += Math.Max(0, Levels[i].ShUsed);
        return Math.Max(0, 18 - used);
    }
}

/// <summary>
/// Chooses where saves and the crash log live. Prefers the per-user AppData folder, but some
/// locked-down machines refuse writes there, so it falls back to LocalAppData, a "save" folder
/// beside the exe, and finally the temp directory. TW_SAVE_DIR overrides everything (used by tests).
/// </summary>
public static class AppPaths
{
    private static string _dataDir;

    public static string DataDir
    {
        get
        {
            if (_dataDir != null) return _dataDir;
            var candidates = new List<string>();
            string env = Environment.GetEnvironmentVariable("TW_SAVE_DIR");
            if (!string.IsNullOrWhiteSpace(env)) candidates.Add(env);
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrafficWonder"));
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrafficWonder"));
            candidates.Add(Path.Combine(AppContext.BaseDirectory, "save"));
            candidates.Add(Path.Combine(Path.GetTempPath(), "TrafficWonder"));
            foreach (var c in candidates)
            {
                if (TryWritable(c)) { _dataDir = c; return _dataDir; }
            }
            _dataDir = candidates[^1];
            return _dataDir;
        }
    }

    private static bool TryWritable(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            string probe = Path.Combine(dir, ".write_probe");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }
}

public static class Store
{
    public static SaveData Data { get; private set; } = new();
    public static string SavePath { get; private set; }

    public static void Load()
    {
        try
        {
            string dir = AppPaths.DataDir;
            SavePath = Path.Combine(dir, "save.json");
            if (File.Exists(SavePath))
                Data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(SavePath), Catalog.JsonOpts) ?? new SaveData();
        }
        catch { Data = new SaveData(); }
        if (Data.Levels == null) Data.Levels = new();
    }

    public static void Save()
    {
        try
        {
            if (SavePath == null) Load();
            if (SavePath == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
            File.WriteAllText(SavePath, JsonSerializer.Serialize(Data, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* saving must never crash the game */ }
    }
}
