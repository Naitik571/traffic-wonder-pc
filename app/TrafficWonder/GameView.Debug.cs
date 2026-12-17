using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TrafficWonder;

// ---------------------------------------------------------------------------
// Debug / verification hooks (only used by the --shot and --selftest modes).
// ---------------------------------------------------------------------------
public partial class GameView
{
    public LevelData DbgLevel => _level;
    public IReadOnlyList<CarRuntime> DbgCars => _cars;
    public bool DbgRunning => _running;
    public bool DbgResultShown => _resultShown;
    public bool DbgHasArt => _hasArt;
    public double DbgFuelUsed => _fuelUsed;
    public double DbgFuelMax => _fuelMax;
    public int DbgFuelRemaining => FuelRemaining;
    public bool DbgFuelRemains => _fuelRemains;
    public bool DbgPaused => _paused;
    public bool DbgConfirmWipe => _confirmWipe;
    public bool DbgPlacingHand => _placingHand;
    public int DbgLevelHands => _levelHands.Count;
    public double DbgPlannedFuel => PlannedFuelTotal();
    public int DbgBioPlanCars => _cars.Count(c => !c.IsAI && c.PlanBioBase > 0);
    public int DbgFuelSaved => _result?.FuelSaved ?? 0;
    public int DbgBoxes => _result?.Boxes ?? _boxesCollected;
    public int DbgTotalScore => _result?.Total ?? 0;
    public string DbgOutcome => _result == null ? _outcome.ToString() : _result.Outcome.ToString();
    public string DbgScreen => _screen.ToString();
    public int DbgMenuOverlay => _menuOverlay;
    public bool DbgHelpOpen => _helpOpen;
    public int DbgRecordsPage => _recordsPage;
    public bool DbgQuoteOpen => _quoteOpen;
    public bool DbgAutoplayDialog => _autoplayDialog;
    public double DbgMasterVolume => Store.Data.MasterVolume;
    public double DbgSfxVolume => Store.Data.SfxVolume;
    public double DbgMusicVolume => Store.Data.MusicVolume;
    public bool DbgShowAutoplay => Store.Data.ShowAutoplay;
    public bool DbgShowRoutes => Store.Data.ShowRoutes;
    public int DbgTopArtCount { get { int c = 0; for (int i = 0; i < 75; i++) if (_cat.GetTopArt(i).bmp != null) c++; return c; } }

    public int DbgTotalBoxes
    {
        get { int c = 0; if (_level != null) foreach (var k in _level.Knots) if (k.IsBox) c++; return c; }
    }

    public bool DbgCarReady(int carIndex)
    {
        foreach (var c in _cars) if (!c.IsAI && c.Index == carIndex) return c.Ready;
        return false;
    }

    public void DebugBoot()
    {
        _started = true;
        _pixelsPerDip = 1.0;
        _cat.Load();
        if (_cat.LoadError != null) { _fatal = true; _fatalMsg = _cat.LoadError; }
        Store.Load();
        Sound.Init(_cat);
        Sound.SetVolumes(Store.Data.MasterVolume, Store.Data.SfxVolume, Store.Data.MusicVolume);
        Sound.Muted = true;
        BuildMenuSim();
        _menuBg = _cat.GetMenuBackground();
        _menuPanelArt = _cat.GetMenuArt("panel");
        _menuSocialArt = _cat.GetMenuArt("social");
        _menuExitArt = _cat.GetMenuArt("exit");
        _clock.Restart();
        _lastTime = 0;
    }

    public void DebugShow(string screen)
    {
        _helpOpen = false;
        _resultShown = false;
        _fatal = false;
        _menuOverlay = 0;
        switch (screen)
        {
            case "menu": _screen = Screen.Menu; break;
            case "menu_records": _screen = Screen.Menu; _menuOverlay = 1; _recordsPage = 0; break;
            case "menu_settings": _screen = Screen.Menu; _menuOverlay = 2; break;
            case "levels": _screen = Screen.Levels; _page = 0; break;
            case "levels2": _screen = Screen.Levels; _page = 1; break;
            case "levels5": _screen = Screen.Levels; _page = 4; break;
            case "help": _screen = Screen.Menu; _helpOpen = true; break;
            case "fatal": _screen = Screen.Menu; _fatal = true; _fatalMsg = "Simulated fatal error for layout testing."; break;
        }
    }

    public void DebugOpen(int n)
    {
        OpenLevel(n);
    }

    public void DebugRouteCar(int carIndex, params int[] knots)
    {
        foreach (var c in _cars)
        {
            if (c.IsAI || c.Index != carIndex) continue;
            c.Route = new List<int>(knots);
            RebuildPlayerPlanned(c);
        }
    }

    public void DebugHover(int carIndex)
    {
        _hoverCar = null;
        foreach (var c in _cars) if (!c.IsAI && c.Index == carIndex) _hoverCar = c;
        _selectedCar = _hoverCar;
    }

    public bool DebugToggleHand(int knotId)
    {
        foreach (var k in _level.Knots)
        {
            if (k.Id != knotId || !k.CanHoldStopHand) continue;
            _mousePos = new Point(k.X * _viewScale + _viewOffX, k.Y * _viewScale + _viewOffY);
            ToggleStopHandAt(new Pt(k.X, k.Y));
            return _handSet.Contains(knotId);
        }
        return false;
    }

    public bool DebugStartRun()
    {
        StartRun();
        return _running;
    }

    public void DebugFuelLimit(double v) => _debugFuelOverride = v;

    public void DebugPause()
    {
        if (_running) ToggleGo();
    }

    public void DebugRewind() => RewindRun(withSound: false);

    public void DebugRequestReset() => RequestResetLevel();

    public void DebugConfirmReset() => ConfirmResetLevel();

    public void DebugPlaceHandMode(bool on)
    {
        if (_placingHand != on) TogglePlacementMode();
    }

    public bool DebugPlaceHandNear(double x, double y)
    {
        if (!_placingHand) return false;
        int before = _levelHands.Count;
        PlaceStopHandAt(new Pt(x, y));
        return _levelHands.Count > before;
    }

    public bool DebugRemoveHand(int knotId)
    {
        int before = _levelHands.Count;
        RemoveStopHand(knotId);
        return _levelHands.Count < before;
    }

    public void DebugStep(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            if (!_running) break;
            if (_paused) continue;   // same early-out as AdvanceGame: nothing advances while paused
            if (_pauseCounter > 0) { _pauseCounter--; continue; }
            _runFrames++;
            OnTick();
        }
    }

    public void DebugFinishScore()
    {
        if (_scoreCounting && _result != null) { _displayScore = _result.Total; _scoreCounting = false; }
    }

    /// <summary>Advances planning-mode frames (same as OnFrame: _frameCount++ then AdvanceGame) so the
    /// autoplay delay and result-card sound phases can be exercised without a real window.</summary>
    public void DebugAdvancePlanning(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            _frameCount++;
            if (_screen == Screen.Game) AdvanceGame(1.0 / Fps);
        }
    }

    public void DebugDragSim(int carIndex, params (double x, double y)[] path)
    {
        foreach (var c in _cars)
        {
            if (c.IsAI || c.Index != carIndex) continue;
            BeginDrawing(c);
            foreach (var (x, y) in path)
            {
                UpdateDrawing(new Pt(x, y));
                if (!_dragging) break;
            }
            if (_dragging) EndDrawing();
            break;
        }
    }

    public void DebugResetSave()
    {
        Store.Data.Levels.Clear();
        Store.Data.UnlockAll = false;
        Store.Data.ShowOutfuelBalloon = true;
        Store.Data.ShowRewindBalloon = true;
    }

    // ---- click simulation through the real hit-testing path (--uitest) -------------------
    public int DbgPlayerRouteKnots
    {
        get { int n = 0; foreach (var c in _cars) if (!c.IsAI) n += c.Route.Count; return n; }
    }

    public bool DbgHandPlaced(int knotId) => _handSet.Contains(knotId);

    /// <summary>Forces a full offscreen render so the HUD registers this frame's hit rectangles.</summary>
    public void DebugRender()
    {
        InvalidateVisual();
        Measure(new Size(W, H));
        Arrange(new Rect(0, 0, W, H));
        UpdateLayout();
        var rtb = new RenderTargetBitmap((int)W, (int)H, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(this);
    }

    public bool DbgHitExists(string id)
    {
        foreach (var h in _hits) if (h.Id == id) return true;
        return false;
    }

    /// <summary>Simulates a left click at the centre of the registered hit with this id, after a fresh
    /// render. Goes through HitAt/HandleHit exactly like OnMouseDown does.</summary>
    public bool DebugClickButton(string id)
    {
        DebugRender();
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            if (_hits[i].Id != id) continue;
            _mousePos = new Point(_hits[i].R.X + _hits[i].R.Width / 2, _hits[i].R.Y + _hits[i].R.Height / 2);
            return DebugMouseDownAt(_mousePos, MouseButton.Left);
        }
        return false;
    }

    /// <summary>Same dispatch as OnMouseDown: HUD hit first, else the level canvas.</summary>
    public bool DebugMouseDownAt(Point p, MouseButton button = MouseButton.Left)
    {
        _mousePos = ClampToCanvas(p);
        var hit = HitAt(_mousePos);
        if (hit != null) { HandleHit(hit, button); return true; }
        if (_screen == Screen.Game && !_helpOpen && !_resultShown)
        {
            HandleCanvasDown(button);
            return true;
        }
        return false;
    }

    public Point DebugWorldToCanvas(double x, double y) => new(x * _viewScale + _viewOffX, y * _viewScale + _viewOffY);

    public bool DebugClickKnot(int knotId, bool right = false)
    {
        if (_level == null) return false;
        var k = _level.Knots[knotId];
        return DebugMouseDownAt(DebugWorldToCanvas(k.X, k.Y), right ? MouseButton.Right : MouseButton.Left);
    }

    public int DbgFirstStopHandKnot()
    {
        if (_level == null) return -1;
        foreach (var k in _level.Knots) if (k.CanHoldStopHand) return k.Id;
        return -1;
    }

    public int DbgKnotCount => _level?.Knots.Count ?? 0;

    public static void SavePng(FrameworkElement element, string path)
    {
        // Offscreen there is no render loop, so force WPF to call OnRender again.
        element.InvalidateVisual();
        element.Measure(new Size(W, H));
        element.Arrange(new Rect(0, 0, W, H));
        element.UpdateLayout();
        var rtb = new RenderTargetBitmap((int)W, (int)H, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(element);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
