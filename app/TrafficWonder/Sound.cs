using System.IO;
using System.Windows.Media;
using System.Windows.Threading;

namespace TrafficWonder;

/// <summary>
/// Audio mixer following YoSoundManager / YoSound:
///   three persisted volume groups (master, effects/type1, music/type2),
///   one-shot effect cues, and three looping channels (menu / run music, planning
///   loop, path-definition loop) with fade in / fade out.
/// </summary>
public static class Sound
{
    public static bool Muted;
    public static Catalog _catalog;

    // YoSoundManager.master_volume / type1_volume / type2_volume (0..1, persisted in SaveData).
    public static double MasterVolume = 1.0;
    public static double SfxVolume = 1.0;
    public static double MusicVolume = 0.75;

    private static readonly Dictionary<string, string> FileCache = new();

    private sealed class Channel
    {
        public MediaPlayer Player;
        public string Key;
        public double Base;       // clip gain (includes the per-sound init volume)
        public bool IsMusic;      // true = type2 group, false = type1 group
        public double Current;    // current linear gain 0..1 (before group volumes)
        public double FadeFrom, FadeTo, FadeMs, FadePos;
        public bool FadingOut;
        public bool Stopped;
    }

    private sealed class OneShot
    {
        public MediaPlayer Player;
        public double Base;
        public double Started;
        public double LengthMs;
    }

    private static Channel _music;     // mainmenu_loop / musicN_carsK / credits_loop
    private static Channel _planning;  // snd_drawing while planning
    private static readonly List<OneShot> Shots = new();
    private static DispatcherTimer _timer;
    private static DateTime _t0 = DateTime.UtcNow;

    public static void Init(Catalog catalog)
    {
        _catalog = catalog;
        EnsureTimer();
    }

    private static void EnsureTimer()
    {
        if (_timer != null) return;
        try
        {
            var app = System.Windows.Application.Current;
            if (app == null) return;
            _timer = new DispatcherTimer(DispatcherPriority.Background, app.Dispatcher) { Interval = TimeSpan.FromMilliseconds(33) };
            _timer.Tick += (_, _) => Tick();
            _timer.Start();
        }
        catch { _timer = null; }
    }

    private static string Find(string key)
    {
        if (_catalog == null) return null;
        if (FileCache.TryGetValue(key, out var f)) return f;
        string path = _catalog.FindSound(key);
        FileCache[key] = path;
        return path;
    }

    private static double NowMs => (DateTime.UtcNow - _t0).TotalMilliseconds;

    private static double GroupGain(bool music)
        => Muted ? 0 : Math.Clamp(MasterVolume, 0, 1) * Math.Clamp(music ? MusicVolume : SfxVolume, 0, 1);

    private static void ApplyChannel(Channel c)
    {
        if (c?.Player == null || c.Stopped) return;
        try { c.Player.Volume = Math.Clamp(c.Current * GroupGain(c.IsMusic), 0, 1); } catch { }
    }

    // ------------------------------------------------------------------ one-shot cues
    public static void Play(string key, double volume = 0.55)
    {
        if (Muted) return;
        try
        {
            string path = Find(key);
            if (path == null) return;
            var player = new MediaPlayer();
            player.Open(new Uri(path, UriKind.Absolute));
            player.Volume = Math.Clamp(volume * InitVolume(key) * GroupGain(false), 0, 1);
            player.Play();
            Shots.Add(new OneShot { Player = player, Base = volume * InitVolume(key) });
            if (Shots.Count > 20) Shots.RemoveAt(0);
        }
        catch { /* audio is optional */ }
    }

    /// <summary>YoSound.setInitialVolume values (default 1).</summary>
    private static double InitVolume(string key)
    {
        if (key.Contains("count_up0")) return 0.7;
        if (key.Contains("credits_loop")) return 1.75;
        return 1.0;
    }

    public static void PlayArrival(int carIndex)
    {
        int n = (Math.Abs(carIndex) % 12) + 1;
        Play("_snd_car" + n + "_arrived_", 0.5);
    }

    /// <summary>Original box pickup cue: snd_box1..snd_box10 chosen by boxesCollected.</summary>
    public static void PlayBox(int boxesCollected)
    {
        int n = Math.Clamp(((boxesCollected - 1) % 10) + 1, 1, 10);
        Play("_snd_box" + n + "_", 0.55);
    }

    // ------------------------------------------------------------------ channels
    private static Channel StartChannel(Channel existing, string key, double baseGain, bool music, double fadeInMs)
    {
        try
        {
            if (existing != null && existing.Key == key && !existing.Stopped)
            {
                existing.FadeFrom = existing.Current;
                existing.FadeTo = baseGain;
                existing.FadeMs = fadeInMs;
                existing.FadePos = 0;
                existing.FadingOut = false;
                if (existing.Player != null && !Muted) existing.Player.Play();
                return existing;
            }
            StopChannel(existing, 0);
            string path = Find(key);
            if (path == null) return null;
            var player = new MediaPlayer();
            player.Open(new Uri(path, UriKind.Absolute));
            var ch = new Channel { Player = player, Key = key, Base = baseGain, IsMusic = music };
            player.MediaEnded += (_, _) =>
            {
                try { if (!ch.Stopped && ch.Player != null) { ch.Player.Position = TimeSpan.Zero; ch.Player.Play(); } } catch { }
            };
            ch.Current = fadeInMs > 0 ? 0 : baseGain;
            ch.FadeFrom = ch.Current; ch.FadeTo = baseGain; ch.FadeMs = fadeInMs; ch.FadePos = 0;
            player.Volume = Math.Clamp(ch.Current * GroupGain(music), 0, 1);
            player.Play();
            return ch;
        }
        catch { return null; }
    }

    private static void StopChannel(Channel c, double fadeOutMs)
    {
        if (c == null) return;
        if (fadeOutMs <= 0 || c.Player == null)
        {
            try { c.Player?.Stop(); c.Player?.Close(); } catch { }
            c.Stopped = true;
            return;
        }
        c.FadeFrom = c.Current;
        c.FadeTo = 0;
        c.FadeMs = fadeOutMs;
        c.FadePos = 0;
        c.FadingOut = true;
    }

    private static void Tick()
    {
        double now = NowMs;
        // one-shot players: refresh gain while they play (and drop them after 30 s)
        for (int i = Shots.Count - 1; i >= 0; i--)
        {
            var s = Shots[i];
            if (now - s.Started > 30000) { try { s.Player.Close(); } catch { } Shots.RemoveAt(i); continue; }
            try { s.Player.Volume = Math.Clamp(s.Base * GroupGain(false), 0, 1); } catch { }
        }
        foreach (var c in new[] { _music, _planning })
        {
            if (c == null) continue;
            if (c.FadeMs > 0 && c.FadePos < c.FadeMs)
            {
                c.FadePos = Math.Min(c.FadeMs, c.FadePos + 33);
                double t = c.FadePos / c.FadeMs;
                c.Current = c.FadeFrom + (c.FadeTo - c.FadeFrom) * t;
                if (c.FadePos >= c.FadeMs && c.FadingOut)
                {
                    try { c.Player?.Stop(); c.Player?.Close(); } catch { }
                    c.Stopped = true;
                    if (ReferenceEquals(c, _music)) _music = null; else _planning = null;
                    continue;
                }
            }
            ApplyChannel(c);
        }
    }

    // ------------------------------------------------------------------ music channel (type 2)
    /// <summary>Generic looping music cue (menu loop, credits loop). Fades in over 1000 ms like
    /// YoSound.fadeIn(1000,true).</summary>
    public static void StartLoop(string key, double volume = 0.30, double fadeInMs = 1000)
    {
        EnsureTimer();
        _music = StartChannel(_music, key, volume, true, fadeInMs);
    }

    /// <summary>Stops the music channel with a 500 ms fade (YoSound.fadeOut(500,true)).</summary>
    public static void StopLoop(double fadeOutMs = 500)
    {
        StopChannel(_music, fadeOutMs);
        if (fadeOutMs <= 0) _music = null;
    }

    /// <summary>
    /// YoMap.startCars music rule:
    ///   level &lt; 26 or level &gt;= 60  → music3_cars{min(ready,6)}
    ///   level &lt; 46               → music2_cars{...}
    ///   else (46..59)             → music1_cars{...}
    /// ready = number of player cars that have a route (0 → no music).
    /// </summary>
    public static void StartRunMusic(int levelIndex, int readyCars)
    {
        EnsureTimer();
        int t = Math.Clamp(readyCars, 0, 6);
        if (t <= 0) { StopChannel(_music, 500); return; }
        int music = (levelIndex < 26 || levelIndex >= 60) ? 3 : levelIndex < 46 ? 2 : 1;
        string key = "_snd_music" + music + "_cars" + t + "_";
        _music = StartChannel(_music, key, 0.32, true, 0);
    }

    // ------------------------------------------------------------------ planning loop (snd_drawing, type 2)
    /// <summary>YoMap.playPlanningModeLoop — snd_drawing fades in over 3000 ms while planning.</summary>
    public static void StartPlanningLoop()
    {
        EnsureTimer();
        _planning = StartChannel(_planning, "_snd_drawing_", 0.30, true, 3000);
    }

    public static void StopPlanningLoop(bool fade = true)
    {
        StopChannel(_planning, fade ? 500 : 0);
        if (!fade) _planning = null;
    }

    public static void SetMuted(bool muted)
    {
        Muted = muted;
        try
        {
            if (_music != null) { if (muted) _music.Player.Pause(); else if (!_music.Stopped && !_music.FadingOut) _music.Player.Play(); }
            if (_planning != null) { if (muted) _planning.Player.Pause(); else if (!_planning.Stopped) _planning.Player.Play(); }
            ApplyChannel(_music);
            ApplyChannel(_planning);
        }
        catch { }
    }

    /// <summary>Applies new group volumes immediately (settings sliders).</summary>
    public static void SetVolumes(double master, double sfx, double music)
    {
        MasterVolume = Math.Clamp(master, 0, 1);
        SfxVolume = Math.Clamp(sfx, 0, 1);
        MusicVolume = Math.Clamp(music, 0, 1);
        ApplyChannel(_music);
        ApplyChannel(_planning);
    }
}
