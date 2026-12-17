using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TrafficWonder;

public sealed class QuoteList
{
    public List<string> Quotes { get; set; } = new();
}

/// <summary>One level's flattened Level{n}_Top overlay (top_art.json, written by tools\export-art.ps1).</summary>
public sealed class TopArtLevel
{
    public string File { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public List<string> Children { get; set; } = new();
}

public sealed class TopArtFile
{
    public Dictionary<string, TopArtLevel> Levels { get; set; } = new();
}

/// <summary>Loads levels, artwork, quotes and the menu map from the app's data folder.</summary>
public sealed class Catalog
{
    public string DataRoot { get; private set; }
    public string ArtRoot { get; private set; }
    public string SoundRoot { get; private set; }
    public List<LevelIndexEntry> Index { get; private set; } = new();
    public List<LevelData> Levels { get; private set; } = new();
    public List<string> Quotes { get; private set; } = new();
    public LevelData MenuMap { get; private set; }
    public string LoadError { get; private set; }

    private readonly Dictionary<int, string> _artFiles = new();
    private readonly Dictionary<int, BitmapSource> _artCache = new();
    private BitmapSource _menuBg;
    private bool _menuBgTried;
    private readonly Dictionary<string, BitmapSource> _menuArt = new();
    private readonly Dictionary<string, BitmapSource> _sprites = new();
    private readonly Dictionary<int, (BitmapSource bmp, TopArtLevel info)> _topArt = new();
    private TopArtFile _topIndex;
    private bool _topIndexTried;

    public static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public int LevelCount => Levels.Count;

    public void Load()
    {
        try
        {
            DataRoot = Path.Combine(AppContext.BaseDirectory, "data");
            ArtRoot = Path.Combine(DataRoot, "art");
            SoundRoot = Path.Combine(DataRoot, "sounds");

            string levelsDir = Path.Combine(DataRoot, "levels");
            var index = JsonSerializer.Deserialize<LevelIndex>(File.ReadAllText(Path.Combine(levelsDir, "index.json")), JsonOpts);
            Index = index?.Levels ?? new();
            for (int i = 0; i < Index.Count; i++)
            {
                string file = Path.Combine(levelsDir, Index[i].File);
                var lv = JsonSerializer.Deserialize<LevelData>(File.ReadAllText(file), JsonOpts);
                if (lv != null) { lv.Index = i; Levels.Add(lv); }
            }

            try
            {
                // quotes.json is a plain JSON array of strings; tolerate the {"quotes":[...]} wrapper too.
                string qtext = File.ReadAllText(Path.Combine(DataRoot, "quotes.json")).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
                if (qtext.StartsWith("["))
                    Quotes = JsonSerializer.Deserialize<List<string>>(qtext, JsonOpts) ?? new();
                else
                {
                    var q = JsonSerializer.Deserialize<QuoteList>(qtext, JsonOpts);
                    Quotes = q?.Quotes ?? new();
                }
            }
            catch { Quotes = new(); }

            try
            {
                MenuMap = JsonSerializer.Deserialize<LevelData>(File.ReadAllText(Path.Combine(levelsDir, "mainmenu.json")), JsonOpts);
            }
            catch { MenuMap = null; }

            if (Directory.Exists(ArtRoot))
            {
                var rx = new Regex(@"Level(\d+)_BG", RegexOptions.IgnoreCase);
                foreach (var f in Directory.GetFiles(ArtRoot, "*.jpg"))
                {
                    var m = rx.Match(Path.GetFileName(f));
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int n)) _artFiles[n] = f;
                }
            }

            if (Levels.Count == 0)
                LoadError = "No level files were found in " + levelsDir + ". Run build.ps1 to copy them.";
        }
        catch (Exception ex)
        {
            LoadError = "Could not load game data: " + ex.Message;
        }
    }

    public BitmapSource GetArt(int levelIndex)
    {
        if (_artCache.TryGetValue(levelIndex, out var cached)) return cached;
        if (!_artFiles.TryGetValue(levelIndex, out var path)) return null;
        try
        {
            var bmp = LoadBitmap(path);
            _artCache[levelIndex] = bmp;
            return bmp;
        }
        catch { return null; }
    }

    public BitmapSource GetMenuBackground()
    {
        if (_menuBgTried) return _menuBg;
        _menuBgTried = true;
        string p = Path.Combine(ArtRoot, "mainmenu_bg.jpg");
        if (!File.Exists(p)) return null;
        try { _menuBg = LoadBitmap(p); } catch { _menuBg = null; }
        return _menuBg;
    }

    /// <summary>
    /// Original MainMenuAsset (symbol 950, frame 1) pieces exported from the SWF and cropped:
    /// "panel" = logo + the four menu buttons, "social" = Twitter/Facebook icons, "exit" = EXIT button.
    /// </summary>
    public BitmapSource GetMenuArt(string name)
    {
        if (_menuArt.TryGetValue(name, out var cached)) return cached;
        BitmapSource bmp = null;
        string p = Path.Combine(ArtRoot, "menu_" + name + ".png");
        if (File.Exists(p))
        {
            try { bmp = LoadBitmap(p); } catch { bmp = null; }
        }
        _menuArt[name] = bmp;
        return bmp;
    }

    /// <summary>
    /// Original symbol frame exported from the SWF (tools\export-art.ps1 → data\art\sprites\name\frame.png).
    /// name = car | truck | box | garage | buildcol | light; frame is 1-based like gotoAndStop.
    /// </summary>
    public BitmapSource GetSprite(string name, int frame)
    {
        string key = name + "/" + frame;
        if (_sprites.TryGetValue(key, out var cached)) return cached;
        BitmapSource bmp = null;
        string p = Path.Combine(ArtRoot, "sprites", name, frame + ".png");
        if (File.Exists(p))
        {
            try { bmp = LoadBitmap(p); } catch { bmp = null; }
        }
        _sprites[key] = bmp;
        return bmp;
    }

    /// <summary>The flattened Level{n}_Top foreground overlay for art levels, or null.</summary>
    public (BitmapSource bmp, TopArtLevel info) GetTopArt(int levelIndex)
    {
        if (_topArt.TryGetValue(levelIndex, out var cached)) return cached;
        if (!_topIndexTried)
        {
            _topIndexTried = true;
            try
            {
                string j = Path.Combine(ArtRoot, "top_art.json");
                if (File.Exists(j)) _topIndex = JsonSerializer.Deserialize<TopArtFile>(File.ReadAllText(j), JsonOpts);
            }
            catch { _topIndex = null; }
        }
        (BitmapSource, TopArtLevel) res = (null, null);
        if (_topIndex?.Levels != null && _topIndex.Levels.TryGetValue(levelIndex.ToString(), out var info) && info != null)
        {
            try
            {
                string p = Path.Combine(ArtRoot, info.File.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(p)) res = (LoadBitmap(p), info);
            }
            catch { res = (null, null); }
        }
        _topArt[levelIndex] = res;
        return res;
    }

    public static BitmapSource LoadBitmap(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    public string FindSound(string fragment)
    {
        if (!Directory.Exists(SoundRoot)) return null;
        foreach (var f in Directory.GetFiles(SoundRoot, "*.mp3"))
            if (Path.GetFileName(f).Contains(fragment, StringComparison.OrdinalIgnoreCase)) return f;
        return null;
    }
}
