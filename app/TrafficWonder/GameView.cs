using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TrafficWonder;

/// <summary>
/// The whole game is one custom-drawn WPF element laid out on the original 1166×768 art canvas.
/// A Viewbox in MainWindow scales it to any window size.
/// </summary>
public partial class GameView : FrameworkElement
{
    public const double W = 1166;
    public const double H = 768;
    private const double Fps = 50.0;

    private enum Screen { Menu, Levels, Game }
    private enum RunOutcome { None, Win, Crash, OutOfFuel }

    private sealed class ResultInfo
    {
        public RunOutcome Outcome;
        public int FuelSaved;
        public int Boxes;
        public int Total;
        public int ShUsed;
        public int Crashes;
        public bool Medal;
        public bool AllReady;
        public bool NewBest;
        public bool FirstFinish;
        public double Seconds;
    }

    private struct UiHit
    {
        public string Id;
        public Rect R;
    }

    // ------------------------------------------------------------------ core state
    private readonly Catalog _cat = new();
    private bool _fatal;
    private string _fatalMsg = "";
    private Screen _screen = Screen.Menu;
    private Screen _helpReturn = Screen.Menu;
    private bool _helpOpen;
    private readonly List<UiHit> _hits = new();
    private readonly Stopwatch _clock = new();
    private double _lastTime;
    private double _pixelsPerDip = 1.0;
    private bool _started;
    private int _frameCount;
    private string _hoverId;
    private Point _mousePos;

    // ------------------------------------------------------------------ menu
    private BitmapSource _menuBg;
    private BitmapSource _menuPanelArt;
    private BitmapSource _menuSocialArt;
    private BitmapSource _menuExitArt;
    private readonly List<CarRuntime> _menuCars = new();
    private double _menuAcc;
    private double _menuScale = 1;
    private double _menuOffX;
    private double _menuOffY;
    private int _menuOverlay;      // 0 = none, 1 = records, 2 = settings
    private int _recordsPage;

    // ------------------------------------------------------------------ level select
    private int _page;

    // ------------------------------------------------------------------ input state
    private bool _dragging;
    private CarRuntime _selectedCar;
    private CarRuntime _hoverCar;
    private int _lastDrawSoundFrame;

    // ------------------------------------------------------------------ public API
    public void Start()
    {
        if (_started) return;
        _started = true;

        _pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        _cat.Load();
        if (_cat.LoadError != null)
        {
            _fatal = true;
            _fatalMsg = _cat.LoadError;
        }
        Store.Load();
        Sound.Init(_cat);
        Sound.SetVolumes(Store.Data.MasterVolume, Store.Data.SfxVolume, Store.Data.MusicVolume);
        Sound.Muted = Store.Data.Muted;
        BuildMenuSim();

        _menuBg = _cat.GetMenuBackground();
        _menuPanelArt = _cat.GetMenuArt("panel");
        _menuSocialArt = _cat.GetMenuArt("social");
        _menuExitArt = _cat.GetMenuArt("exit");
        Sound.StartLoop("_snd_mainmenu_loop_", 0.28);

        _clock.Restart();
        _lastTime = 0;
        CompositionTarget.Rendering += OnFrame;
        InvalidateVisual();
    }

    public void Shutdown()
    {
        try
        {
            CompositionTarget.Rendering -= OnFrame;
            Store.Save();
            Sound.StopLoop();
        }
        catch { /* ignore */ }
    }

    private void OnFrame(object sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = now - _lastTime;
        _lastTime = now;
        if (dt < 0) dt = 0;
        if (dt > 0.1) dt = 0.1;
        _frameCount++;
        Advance(dt);
        InvalidateVisual();
    }

    private void Advance(double dt)
    {
        if (_fatal) return;

        if (_helpOpen)
        {
            if (_screen == Screen.Menu) AdvanceMenu(dt);
            return;
        }

        if (_screen == Screen.Menu || _screen == Screen.Levels)
        {
            // The original menu-map traffic keeps driving behind the CHALLENGES panel too.
            AdvanceMenu(dt);
        }
        else if (_screen == Screen.Game)
        {
            AdvanceGame(dt);
        }
    }

    // ------------------------------------------------------------------ menu animation (mainmenu.json traffic)
    private void BuildMenuSim()
    {
        _menuCars.Clear();
        var map = _cat.MenuMap;
        if (map == null) return;
        foreach (var spec in map.Cars)
        {
            var car = new CarRuntime
            {
                Index = _menuCars.Count,
                Spec = spec,
                Info = CarInfo.For(spec.Type),
                Color = spec.Type % 8,
                IsAI = true
            };
            car.Route = SanitizePath(map, spec.Path, requireLinks: false);
            if (car.Route.Count < 2) continue;
            var pts = car.Route.Select(id => new Pt(map.Knots[id].X, map.Knots[id].Y)).ToList();
            car.BasePoly = Polyline.Build(pts, pts[0], pts[^1], car.Info.IsTruck ? 0.7 : 0.5);
            car.BaseStartS = 0;
            car.S = 0;
            car.Speed = 0;
            car.UpdatePose();
            _menuCars.Add(car);
        }
        if (map.Knots.Count > 0)
        {
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            foreach (var k in map.Knots)
            {
                minX = Math.Min(minX, k.X); maxX = Math.Max(maxX, k.X);
                minY = Math.Min(minY, k.Y); maxY = Math.Max(maxY, k.Y);
            }
            double spanX = Math.Max(1, maxX - minX), spanY = Math.Max(1, maxY - minY);
            _menuScale = Math.Max(W / spanX, H / spanY);
            _menuOffX = W / 2 - (minX + maxX) / 2 * _menuScale;
            _menuOffY = H / 2 - (minY + maxY) / 2 * _menuScale;
        }
        // Spread the cars along their loops, preferring spots that are actually on screen and
        // not hidden behind the title panel.
        for (int i = 0; i < _menuCars.Count; i++)
        {
            var c = _menuCars[i];
            if (c.BasePoly == null || c.BasePoly.Total <= 1) continue;
            double chosen = i * 0.137;
            for (int k = 0; k < 100; k++)
            {
                double f = (k / 100.0 + i * 0.137) % 1.0;
                double s = f * c.BasePoly.Total;
                c.BasePoly.Sample(s, out var p, out _);
                double sx = p.X * _menuScale + _menuOffX, sy = p.Y * _menuScale + _menuOffY;
                // keep the traffic out from under the centred menu panel (x ~400..725)
                if ((sx < 380 || sx > 760) && sx > 40 && sx < W - 60 && sy > 100 && sy < H - 110) { chosen = f; break; }
            }
            c.S = chosen * c.BasePoly.Total;
            c.UpdatePose();
        }
    }

    private void AdvanceMenu(double dt)
    {
        foreach (var c in _menuCars)
        {
            if (c.BasePoly == null) continue;
            double target = c.Info.MaxSpeed * 0.55 * 50.0; // px per second
            c.Speed += (target - c.Speed) * Math.Min(1, dt * 2.0);
            c.S += c.Speed * dt;
            if (c.S >= c.BasePoly.Total - 1) c.S = 0;
            c.UpdatePose();
        }
        _menuAcc += dt;
    }

    // ------------------------------------------------------------------ navigation
    private void GoMenu()
    {
        if (_screen == Screen.Game) StopRun();
        _screen = Screen.Menu;
        _dragging = false;
        _helpOpen = false;
        _hoverId = null;
        _hoverCar = null;
        _menuOverlay = 0;
        _recordsPage = 0;
        Sound.StartLoop("_snd_mainmenu_loop_", 0.28);
    }

    private void GoLevels()
    {
        if (_screen == Screen.Game) StopRun();
        _screen = Screen.Levels;
        _dragging = false;
        _helpOpen = false;
        _hoverId = null;
        _page = Math.Clamp(_selectedLevelSafe() / 15, 0, 4);
        Sound.StartLoop("_snd_mainmenu_loop_", 0.28);
    }

    private int _selectedLevelSafe() => _level != null ? Math.Clamp(_level.Index, 0, 74) : 0;

    private bool IsUnlocked(int level)
    {
        if (Store.Data.UnlockAll) return true;
        if (level <= 0) return true;
        var prev = Store.Data.RecOrNull(level - 1);
        return prev != null && prev.Finished;
    }

    // ------------------------------------------------------------------ input: mouse
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_fatal) return;
        if (e.ChangedButton == MouseButton.Middle) return;
        _mousePos = e.GetPosition(this);
        _mousePos = ClampToCanvas(_mousePos);

        var hit = HitAt(_mousePos);
        if (hit != null)
        {
            HandleHit(hit, e.ChangedButton);
            return;
        }

        if (_screen == Screen.Game && !_helpOpen && !_resultShown)
        {
            HandleCanvasDown(e.ChangedButton);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_fatal) return;
        _mousePos = ClampToCanvas(e.GetPosition(this));

        if (_pendingDragCar != null && !_dragging)
            UpdatePendingDrag();

        if (_dragging)
        {
            if (_screen == Screen.Game && _level != null && _selectedCar != null)
                UpdateDrawing(ToWorld(_mousePos));
            return;
        }

        if (!_hitsRegisteredForThisFrame) return;
        string newHover = HitAt(_mousePos);
        CarRuntime newHoverCar = null;
        if (_screen == Screen.Game && _level != null && !_resultShown && !_helpOpen && newHover == null && !_running)
            newHoverCar = CarAt(ToWorld(_mousePos));

        bool changed = newHover != _hoverId || newHoverCar != _hoverCar;
        _hoverId = newHover;
        _hoverCar = newHoverCar;
        Cursor = (_hoverId != null || _hoverCar != null) ? Cursors.Hand : (_screen == Screen.Game ? Cursors.Cross : Cursors.Arrow);
        if (changed) InvalidateVisual();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.ChangedButton != MouseButton.Left) return;
        if (_dragging) EndDrawing();
        _pendingDragCar = null;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverId != null || _hoverCar != null)
        {
            _hoverId = null;
            _hoverCar = null;
            InvalidateVisual();
        }
    }

    private bool _hitsRegisteredForThisFrame;

    private static Point ClampToCanvas(Point p) => new(Math.Clamp(p.X, 0, W), Math.Clamp(p.Y, 0, H));

    private string HitAt(Point p)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(p)) return _hits[i].Id;
        return null;
    }

    private void RegisterHit(string id, Rect r) => _hits.Add(new UiHit { Id = id, R = r });

    private void HandleHit(string id, MouseButton button)
    {
        if (button == MouseButton.Right)
        {
            // right-clicking a level card clears its saved best record after confirmation-free reset? Keep cards read-only.
            return;
        }
        if (id == "help")
        {
            _helpReturn = _screen;
            _helpOpen = true;
            _hoverId = null;
            PlayClick();
            return;
        }
        if (id == "helpclose")
        {
            _helpOpen = false;
            PlayClick();
            return;
        }
        if (id == "quit")
        {
            Shutdown();
            Application.Current.Shutdown();
            return;
        }

        switch (_screen)
        {
            case Screen.Menu:
                HandleMenuHit(id);
                break;
            case Screen.Levels:
                HandleLevelsHit(id);
                break;
            case Screen.Game:
                HandleGameHit(id);
                break;
        }
    }

    private void HandleMenuHit(string id)
    {
        switch (id)
        {
            case "menu_single":      // original mainmenu0 -> SELECT_PROFILE / level select
                PlayClick();
                GoLevels();
                break;
            case "menu_leader":      // original mainmenu1 -> LEADERBOARD; the port shows its own records
                PlayClick();
                _menuOverlay = 1;
                _recordsPage = 0;
                _hoverId = null;
                break;
            case "menu_helpinfo":    // original mainmenu2 -> HELP_AND_INFO
                PlayClick();
                _helpReturn = Screen.Menu;
                _helpOpen = true;
                _hoverId = null;
                break;
            case "menu_settings":    // original mainmenu3 -> SETTINGS
                PlayClick();
                _menuOverlay = 2;
                _hoverId = null;
                break;
            case "menu_exit":        // original exit_btn
                Shutdown();
                Application.Current.Shutdown();
                break;
            case "overlay_close":
            case "overlay_back":
                PlayClick();
                _menuOverlay = 0;
                _hoverId = null;
                break;
            case "records_prev":
                if (_recordsPage > 0) { _recordsPage--; PlayClick(); }
                break;
            case "records_next":
                if (_recordsPage < RecordsPageCount - 1) { _recordsPage++; PlayClick(); }
                break;
            case "settings_sound":
                ToggleMute();
                break;
            case "settings_hints":
                Store.Data.ShowHints = !Store.Data.ShowHints;
                Store.Save();
                PlayClick();
                break;
            case "settings_autoplay":
                Store.Data.ShowAutoplay = !Store.Data.ShowAutoplay;
                Store.Save();
                PlayClick();
                break;
            case "settings_routes":
                Store.Data.ShowRoutes = !Store.Data.ShowRoutes;
                Store.Save();
                PlayClick();
                break;
            case "menu_facebook":
            case "menu_twitter":
            case "menu_support":
                OpenLink(id == "menu_facebook" ? "http://www.facebook.com/pages/Traffic-Wonder/330465386970870"
                    : id == "menu_twitter" ? "http://twitter.com/#!/trafficwonder"
                    : "mailto:support@trafficwonderapp.com");
                PlayClick();
                break;
            default:
                if (id.StartsWith("settings_", StringComparison.Ordinal) && id.Contains(':'))
                {
                    // volume slider step: settings_master:0..4 / settings_sfx:n / settings_music:n (0.25 steps)
                    int colon = id.IndexOf(':');
                    if (int.TryParse(id.AsSpan(colon + 1), out int step))
                    {
                        double v = Math.Clamp(step, 0, 4) * 0.25;
                        string which = id[..colon];
                        if (which == "settings_master") Store.Data.MasterVolume = v;
                        else if (which == "settings_sfx") Store.Data.SfxVolume = v;
                        else if (which == "settings_music") Store.Data.MusicVolume = v;
                        Sound.SetVolumes(Store.Data.MasterVolume, Store.Data.SfxVolume, Store.Data.MusicVolume);
                        Store.Save();
                        if (which == "settings_sfx" || which == "settings_master") Sound.Play("_snd_click_", 0.5);
                    }
                }
                break;
        }
    }

    private static void OpenLink(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { /* no shell / blocked in sandbox */ }
    }

    private int RecordsPageCount => Math.Max(1, (_cat.Levels.Count + RecordsPerPage - 1) / RecordsPerPage);
    private const int RecordsPerPage = 14;

    private void HandleLevelsHit(string id)
    {
        if (id == "backmenu") { PlayClick(); GoMenu(); return; }
        if (id == "unlockall")
        {
            Store.Data.UnlockAll = !Store.Data.UnlockAll;
            Store.Save();
            PlayClick();
            return;
        }
        if (id == "prevpage") { if (_page > 0) { _page--; PlayClick(); } return; }
        if (id == "nextpage") { if (_page < 4) { _page++; PlayClick(); } return; }
        if (id.StartsWith("lvl:", StringComparison.Ordinal) && int.TryParse(id.AsSpan(4), out int n))
        {
            if (n < 0 || n >= _cat.Levels.Count) return;
            if (!IsUnlocked(n))
            {
                Sound.Play("_snd_confirm_no_", 0.45);
                return;
            }
            PlayChoose();
            OpenLevel(n);
        }
    }

    private void ToggleMute()
    {
        Store.Data.Muted = !Store.Data.Muted;
        Sound.SetMuted(Store.Data.Muted);
        Store.Save();
        if (!Store.Data.Muted) PlayClick();
    }

    private void PlayClick() => Sound.Play("_snd_click_", 0.5);
    private void PlayChoose() => Sound.Play("_snd_level_chosen_", 0.5);

    // ------------------------------------------------------------------ input: keyboard
    public bool HandleKey(Key key)
    {
        if (_fatal) return false;

        if (_helpOpen)
        {
            if (key == Key.Escape || key == Key.Enter || key == Key.H || key == Key.F1)
            {
                _helpOpen = false;
                PlayClick();
                return true;
            }
            return false;
        }

        if (key == Key.M) { ToggleMute(); return true; }

        if (key == Key.H || key == Key.F1)
        {
            _helpReturn = _screen;
            _helpOpen = true;
            return true;
        }

        switch (_screen)
        {
            case Screen.Menu:
                if (_menuOverlay != 0)
                {
                    if (key == Key.Escape || key == Key.Enter || key == Key.Back) { PlayClick(); _menuOverlay = 0; return true; }
                    if (_menuOverlay == 1 && (key == Key.Left || key == Key.Right))
                    {
                        _recordsPage = Math.Clamp(_recordsPage + (key == Key.Left ? -1 : 1), 0, RecordsPageCount - 1);
                        PlayClick();
                        return true;
                    }
                    break;
                }
                if (key == Key.Enter || key == Key.Space) { PlayClick(); GoLevels(); return true; }
                if (key == Key.Escape) return true;
                break;

            case Screen.Levels:
                if (key == Key.Escape) { PlayClick(); GoMenu(); return true; }
                if (key == Key.Left) { if (_page > 0) _page--; return true; }
                if (key == Key.Right) { if (_page < 4) _page++; return true; }
                break;

            case Screen.Game:
                if (_quoteOpen)
                {
                    if (key == Key.Escape || key == Key.Enter || key == Key.Space) CloseQuote();
                    return true;
                }
                if (_autoplayDialog)
                {
                    if (key == Key.Escape || key == Key.Enter) { _autoplayDialog = false; Sound.Play("_snd_click_", 0.45); }
                    return true;
                }
                if (key == Key.Escape)
                {
                    if (_confirmWipe) { CancelResetLevel(); return true; }
                    if (_placingHand)
                    {
                        _placingHand = false;
                        Sound.Play("_snd_stophand_off_", 0.45);
                        return true;
                    }
                    if (_resultShown) { _resultShown = false; }
                    if (_running) StopRun();
                    GoLevels();
                    return true;
                }
                if (key == Key.Space) { ToggleGo(); return true; }
                if (key == Key.R) { if (_level != null && !_confirmWipe) RewindRun(); return true; }
                if (key == Key.Delete) { if (_level != null && !_confirmWipe) RequestResetLevel(); return true; }
                if (key == Key.D1 || key == Key.NumPad1) { SetSpeed(1); return true; }
                if (key == Key.D2 || key == Key.NumPad2) { SetSpeed(2); return true; }
                if (key == Key.D3 || key == Key.NumPad3) { SetSpeed(4); return true; }
                if (key == Key.Back || key == Key.Z) { UndoLastKnot(); return true; }
                if (key == Key.Enter)
                {
                    if (_confirmWipe) ConfirmResetLevel();
                    else ActivateResultPrimary();
                    return true;
                }
                break;
        }
        return false;
    }

    // ------------------------------------------------------------------ text + drawing primitives
    private static readonly Dictionary<uint, SolidColorBrush> BrushCache = new();
    private static readonly Dictionary<int, Typeface> TypefaceCache = new();
    private static readonly FontFamily UiFamily = new("Bahnschrift, Segoe UI");
    private static readonly FontFamily TitleFamily = new("Bahnschrift, Segoe UI");

    public static SolidColorBrush Br(uint argb)
    {
        if (!BrushCache.TryGetValue(argb, out var b))
        {
            b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            b.Freeze();
            BrushCache[argb] = b;
        }
        return b;
    }

    private static SolidColorBrush BrA(uint rgb, double alpha) =>
        new(Color.FromArgb((byte)Math.Clamp(alpha * 255, 0, 255), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

    private static Typeface Face(FontWeight weight, bool title = false)
    {
        int key = (title ? 1 : 0) * 10000 + weight.ToOpenTypeWeight();
        if (!TypefaceCache.TryGetValue(key, out var tf))
        {
            tf = new Typeface(title ? TitleFamily : UiFamily, FontStyles.Normal, weight, FontStretches.Normal);
            TypefaceCache[key] = tf;
        }
        return tf;
    }

    private FormattedText TextFt(string text, double size, Brush brush, FontWeight weight, double maxWidth = 0,
        TextAlignment align = TextAlignment.Left, bool wrap = false, int maxLines = 0, bool title = false)
    {
        var tf = new FormattedText(text ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            Face(weight, title), size, brush, _pixelsPerDip);
        if (maxWidth > 0)
        {
            tf.MaxTextWidth = maxWidth;
            tf.TextAlignment = align;
        }
        if (wrap)
            tf.Trimming = TextTrimming.None;
        else if (maxLines > 0)
            tf.Trimming = TextTrimming.CharacterEllipsis;
        if (maxLines > 0) tf.MaxLineCount = maxLines;
        return tf;
    }

    private void Text(DrawingContext dc, string text, double x, double y, double size, uint argb, FontWeight weight,
        double maxWidth = 0, TextAlignment align = TextAlignment.Left, bool wrap = false, int maxLines = 0, bool title = false)
    {
        var ft = TextFt(text, size, Br(argb), weight, maxWidth, align, wrap, maxLines, title);
        dc.DrawText(ft, new Point(x, y));
    }

    private void TextShadow(DrawingContext dc, string text, double x, double y, double size, uint argb, FontWeight weight,
        double maxWidth = 0, TextAlignment align = TextAlignment.Left, bool title = false)
    {
        Text(dc, text, x + 2, y + 3, size, 0x99000000, weight, maxWidth, align, false, 0, title);
        Text(dc, text, x, y, size, argb, weight, maxWidth, align, false, 0, title);
    }

    private static double TextW(FormattedText ft) => ft.WidthIncludingTrailingWhitespace;

    private static void RR(DrawingContext dc, Rect r, double radius, Brush fill, Pen pen = null)
    {
        double rad = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
        dc.DrawRoundedRectangle(fill, pen, r, rad, rad);
    }

    private static Pen MakePen(Brush brush, double thickness, PenLineCap cap = PenLineCap.Flat, PenLineJoin join = PenLineJoin.Miter)
    {
        var p = new Pen(brush, thickness) { StartLineCap = cap, EndLineCap = cap, LineJoin = join };
        return p;
    }

    private static void ShadowRR(DrawingContext dc, Rect r, double radius, double dy = 3, double alpha = 0.35)
    {
        RR(dc, new Rect(r.X + 1, r.Y + dy, r.Width, r.Height), radius, BrA(0x000000, alpha));
    }

    private static PointCollection Poly(params double[] xy)
    {
        var pc = new PointCollection();
        for (int i = 0; i + 1 < xy.Length; i += 2) pc.Add(new Point(xy[i], xy[i + 1]));
        pc.Freeze();
        return pc;
    }

    private static readonly Geometry CheckGeo = Geometry.Parse("M 2.5,7.5 L 6.2,11 L 13,2.6");
    private static readonly Geometry LockShackle = Geometry.Parse("M 4,10 L 4,6 A 5,5 0 0 1 14,6 L 14,10");

    /// <summary>Draws a button and registers its hit area. Returns nothing; hover is driven by _hoverId.</summary>
    private void Button(DrawingContext dc, string id, Rect r, string label, ButtonKind kind, bool enabled = true,
        double fontSize = 15, bool register = true)
    {
        bool hover = enabled && _hoverId == id;
        uint fill, border, fg;
        switch (kind)
        {
            case ButtonKind.Primary:
                fill = hover ? 0xFFFFD54A : 0xFFF2B705; border = 0x00000000; fg = 0xFF1A1405; break;
            case ButtonKind.Green:
                fill = hover ? 0xFF4FD873 : 0xFF34B757; border = 0x00000000; fg = 0xFF06180C; break;
            case ButtonKind.Danger:
                fill = hover ? 0xFFF26464 : 0xFFE5484D; border = 0x00000000; fg = 0xFFFFFFFF; break;
            case ButtonKind.Active:
                fill = 0xFFF2B705; border = 0xFFF2B705; fg = 0xFF1A1405; break;
            case ButtonKind.Ghost:
                fill = hover ? 0x33FFFFFFu : 0x00000000u; border = 0x00000000u; fg = enabled ? 0xFFF2F5F0u : 0xFF6B8077u; break;
            default: // Dark
                fill = hover ? 0xFF294237 : 0xE61A2A23; border = hover ? 0xFF4C7A66 : 0x662F4A3E; fg = enabled ? 0xFFF2F5F0 : 0xFF6B8077; break;
        }
        if (!enabled)
        {
            fill = 0xFF1A2420; border = 0xFF24332C; fg = 0xFF5C7066;
        }
        if (kind != ButtonKind.Ghost && kind != ButtonKind.Active && register)
            ShadowRR(dc, r, 10, 3, enabled ? 0.28 : 0.12);
        var pen = border != 0 ? MakePen(Br(border), 1.2) : null;
        RR(dc, r, 10, Br(fill), pen);

        var ft = TextFt(label, fontSize, Br(fg), FontWeights.Bold, r.Width, TextAlignment.Center);
        dc.DrawText(ft, new Point(r.X, r.Y + (r.Height - ft.Height) / 2 - 1));
        if (register && enabled) RegisterHit(id, r);
    }

    private enum ButtonKind { Dark, Primary, Green, Danger, Active, Ghost }

    private void FillRect(DrawingContext dc, double x, double y, double w, double h, uint argb) =>
        dc.DrawRectangle(Br(argb), null, new Rect(x, y, w, h));

    private static LinearGradientBrush VerticalGradient(uint top, uint bottom)
    {
        var b = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb((byte)(top >> 24), (byte)(top >> 16), (byte)(top >> 8), (byte)top), 0),
                new GradientStop(Color.FromArgb((byte)(bottom >> 24), (byte)(bottom >> 16), (byte)(bottom >> 8), (byte)bottom), 1)
            }
        };
        b.Freeze();
        return b;
    }

    private static LinearGradientBrush HorizontalGradient(uint left, uint right)
    {
        var b = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(1, 0),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb((byte)(left >> 24), (byte)(left >> 16), (byte)(left >> 8), (byte)left), 0),
                new GradientStop(Color.FromArgb((byte)(right >> 24), (byte)(right >> 16), (byte)(right >> 8), (byte)right), 1)
            }
        };
        b.Freeze();
        return b;
    }
}
