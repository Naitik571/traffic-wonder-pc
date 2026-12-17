using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace TrafficWonder;

// ---------------------------------------------------------------------------
// Gameplay: level setup, route drawing, simulation and results.
// Simulation rules follow GAME_RULES.md (reconstructed from the original AS3).
// ---------------------------------------------------------------------------
public partial class GameView
{
    private LevelData _level;
    private BitmapSource _bg;
    private bool _hasArt;

    private List<CarRuntime> _cars = new();
    private int _totalPlayers;

    private List<int> _levelHands = new();
    private readonly HashSet<int> _handSet = new();
    private bool[] _boxVisible = Array.Empty<bool>();
    private bool[] _handConsumed = Array.Empty<bool>();
    private bool[] _destClaimed = Array.Empty<bool>();
    private int[] _lightOn = Array.Empty<int>();
    private int[] _lightCounter = Array.Empty<int>();

    private bool _running;
    private bool _hasRun;          // a run was started on this visit (hides the "press play" balloon)
    private bool _paused;          // original TrafficWonderApp.paused: STOP during a run pauses/resumes
    private bool _placingHand;     // original showingStopHands: next map click places a stop hand
    private bool _confirmWipe;     // original reset confirm dialog is open
    private bool _resultShown;
    private RunOutcome _outcome = RunOutcome.None;
    private ResultInfo _result;
    private bool _crashed;
    private bool _fuelRemains = true;
    private int _pauseCounter;
    private int _runFrames;
    private int _boxesCollected;
    private double _fuelUsed;
    private double _fuelMax;
    private double _debugFuelOverride;   // --shot / --selftest only: forces a smaller tank
    private double _simSpeed = 1;
    private double _simAcc;
    private bool _scoreCounting;
    private double _displayScore;
    private double _scoreStep;

    // world -> screen transform (identity for levels with artwork)
    private double _viewScale = 1;
    private double _viewOffX;
    private double _viewOffY;

    // drawing interaction
    private CarRuntime _pendingDragCar;
    private Point _mouseDownPos;
    private bool _ghostVisible;
    private Pt _ghostPoint;

    // messages
    private string _flashMsg = "";
    private int _flashUntil;
    private string _quote = "";
    private int _quoteStartFrame;
    private bool _quoteOpen;          // original QuotePanelAni modal (quote levels every 4th from 17)
    private bool _autoplayDialog;     // original "turn off autoplay?" dialog shown on level 5 (index 5)

    // original foreground overlay (Level{n}_Top) and result-sound sequence
    private BitmapSource _topBmp;
    private TopArtLevel _topInfo;
    private int _allReadySince = -1;
    private int _resultSoundPhase;
    private int _resultSoundCounter;
    private int _resultBoxesLeft;

    private const double BorderPad = 34;

    // ------------------------------------------------------------------ opening a level
    private void OpenLevel(int n)
    {
        if (n < 0 || n >= _cat.Levels.Count) return;
        _level = _cat.Levels[n];
        _bg = _cat.GetArt(n);
        _hasArt = _bg != null;
        _screen = Screen.Game;
        _helpOpen = false;
        _resultShown = false;
        _running = false;
        _paused = false;
        _placingHand = false;
        _confirmWipe = false;
        _dragging = false;
        _pendingDragCar = null;
        _selectedCar = null;
        _hoverCar = null;
        _hoverId = null;
        _ghostVisible = false;
        _flashMsg = "";
        _outcome = RunOutcome.None;
        _simSpeed = 1;
        _hasRun = false;
        _quoteOpen = false;
        _autoplayDialog = false;
        _allReadySince = -1;
        _resultSoundPhase = 0;
        _resultBoxesLeft = 0;
        var top = _cat.GetTopArt(n);
        _topBmp = top.bmp;
        _topInfo = top.info;

        int knotCount = _level.Knots.Count;
        _boxVisible = new bool[knotCount];
        _handConsumed = new bool[knotCount];
        _destClaimed = new bool[knotCount];

        var rec = Store.Data.RecOrNull(n);
        _levelHands = new List<int>();
        if (rec?.StopHands != null)
            foreach (int id in rec.StopHands)
                if (id >= 0 && id < knotCount && _level.Knots[id].CanHoldStopHand && !_levelHands.Contains(id))
                    _levelHands.Add(id);
        _handSet.Clear();
        foreach (int id in _levelHands) _handSet.Add(id);

        SetupCars();
        UpdateViewTransform();

        // Original YoMap: a quote panel opens every 4th level starting at index 17
        // ((selected_level - 1) % 4 == 0 → showQuote((selected_level - 17) / 4)).
        _quote = "";
        if (n >= 17 && (n - 1) % 4 == 0)
        {
            int qi = (n - 17) / 4;
            if (qi >= 0 && qi < _cat.Quotes.Count) _quote = _cat.Quotes[qi] ?? "";
        }
        _quoteStartFrame = _frameCount;
        _quoteOpen = _quote.Length > 0;
        if (_quoteOpen) Sound.Play("_snd_balloon_", 0.5);
        // Original: level 5 asks once whether to turn off autoplay when it is still enabled.
        _autoplayDialog = n == 5 && Store.Data.ShowAutoplay;

        ResetRunState(keepSelection: false);
        _selectedCar = null;
        Sound.StopLoop(500);
        Sound.StartPlanningLoop();
        InvalidateVisual();
    }

    private void CloseQuote()
    {
        if (!_quoteOpen) return;
        _quoteOpen = false;
        Sound.Play("_snd_balloon_hide_", 0.5);
    }

    /// <summary>
    /// Keeps only in-range knot ids and drops consecutive duplicates. AI paths in the original data
    /// are followed regardless of link adjacency (YoMap.createSingleCar just adds each knot), so
    /// link continuity is only enforced for player-saved routes.
    /// </summary>
    private static List<int> SanitizePath(LevelData lv, List<int> path, bool requireLinks = true)
    {
        var res = new List<int>();
        if (path == null) return res;
        foreach (int id in path)
        {
            if (id < 0 || id >= lv.Knots.Count) break;
            if (res.Count > 0)
            {
                if (id == res[^1]) continue;
                if (requireLinks && !lv.Knots[res[^1]].Links.Contains(id)) break;
            }
            res.Add(id);
        }
        return res;
    }

    private void SetupCars()
    {
        _cars = new List<CarRuntime>();
        _totalPlayers = 0;
        var rec = Store.Data.RecOrNull(_level.Index);
        for (int i = 0; i < _level.Cars.Count; i++)
        {
            var spec = _level.Cars[i];
            var car = new CarRuntime
            {
                Index = i,
                Spec = spec,
                Info = CarInfo.For(spec.Type),
                Color = spec.Type % 8,
                IsAI = spec.Type % 8 == 7,
            };

            if (car.IsAI)
            {
                var path = SanitizePath(_level, spec.Path, requireLinks: false);
                if (path.Count < 2 && spec.Knot >= 0 && spec.Knot < _level.Knots.Count &&
                    spec.Link >= 0 && spec.Link < _level.Knots.Count && spec.Knot != spec.Link &&
                    _level.Knots[spec.Knot].Links.Contains(spec.Link))
                {
                    path = new List<int> { spec.Knot, spec.Link };
                }
                car.Route = path;
                if (path.Count >= 2)
                {
                    var k0 = _level.Knots[path[0]];
                    var k1 = _level.Knots[path[1]];
                    car.SpawnKnot = path[0];
                    car.StartKnot = path[0];
                    car.SpawnPos = new Pt(k0.X, k0.Y);
                    car.SpawnHeadingDeg = Math.Atan2(k1.Y - k0.Y, k1.X - k0.X) * 180.0 / Math.PI;
                }
                else
                {
                    car.SpawnKnot = car.StartKnot = spec.Knot;
                    if (spec.Knot >= 0 && spec.Knot < _level.Knots.Count)
                        car.SpawnPos = new Pt(_level.Knots[spec.Knot].X, _level.Knots[spec.Knot].Y);
                }
                car.LoopsLeft = spec.Loops;
                car.Ready = false;
            }
            else
            {
                _totalPlayers++;
                var d1 = _level.Knots[Math.Clamp(spec.Knot, 0, _level.Knots.Count - 1)];
                var d2 = _level.Knots[Math.Clamp(spec.Link, 0, _level.Knots.Count - 1)];
                car.SpawnKnot = d1.Id;
                car.StartKnot = d2.Id;
                double dx = d2.X - d1.X, dy = d2.Y - d1.Y;
                car.SpawnPos = new Pt(d1.X + dx * spec.Pos, d1.Y + dy * spec.Pos);
                car.SpawnHeadingDeg = Math.Atan2(dy, dx) * 180.0 / Math.PI;

                // Saved route (accepted only when it is continuous and starts at the start knot)
                var saved = rec?.RouteFor(i);
                var clean = SanitizePath(_level, saved);
                if (clean.Count >= 2 && clean[0] == car.StartKnot && !(clean.Count == 2 && clean[1] == car.SpawnKnot))
                    car.Route = clean;
            }

            if (car.IsAI) BuildAiBase(car);
            _cars.Add(car);
        }
    }

    private void BuildAiBase(CarRuntime car)
    {
        if (car.Route.Count < 2) { car.BasePoly = null; car.BaseStartS = 0; car.StartS = 0; return; }
        var pts = car.Route.Select(id => new Pt(_level.Knots[id].X, _level.Knots[id].Y)).ToList();
        car.BasePoly = Polyline.Build(pts, pts[0], pts[^1], car.Info.IsTruck ? 0.7 : 0.5);
        // YoCar.seekAndShift advances until (progress in first segment) / segment length >= pos.
        // Route knot 0 sits at Cum[1], route knot 1 at Cum[11]; that span is the first real segment.
        double firstSeg = car.BasePoly.Cum.Length > 11 ? car.BasePoly.Cum[11] - car.BasePoly.Cum[1] : 0;
        if (firstSeg <= 1e-6) firstSeg = car.BasePoly.Total;
        car.BaseStartS = Math.Clamp(car.Spec.Pos, 0, 1) * firstSeg;
        car.BasePoly.Sample(car.BaseStartS, out _, out var tan);
        car.StartHeadingDeg = Math.Atan2(tan.Y, tan.X) * 180.0 / Math.PI;
    }

    private void UpdateViewTransform()
    {
        if (_hasArt || _level == null || _level.Knots.Count == 0)
        {
            _viewScale = 1; _viewOffX = 0; _viewOffY = 0;
            return;
        }
        double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
        foreach (var k in _level.Knots)
        {
            minX = Math.Min(minX, k.X); maxX = Math.Max(maxX, k.X);
            minY = Math.Min(minY, k.Y); maxY = Math.Max(maxY, k.Y);
        }
        double ax0 = 26, ax1 = W - 26, ay0 = 62, ay1 = H - 86;
        double bw = Math.Max(1, maxX - minX) + 2 * BorderPad;
        double bh = Math.Max(1, maxY - minY) + 2 * BorderPad;
        double scale = Math.Min((ax1 - ax0) / bw, (ay1 - ay0) / bh);
        scale = Math.Clamp(scale, 0.2, 1.15);
        double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
        _viewScale = scale;
        _viewOffX = (ax0 + ax1) / 2 - cx * scale;
        _viewOffY = (ay0 + ay1) / 2 - cy * scale;
    }

    private Pt ToWorld(Point p) => new((p.X - _viewOffX) / _viewScale, (p.Y - _viewOffY) / _viewScale);

    // ------------------------------------------------------------------ planning / run reset
    private void InitLights()
    {
        int n = _level.TrafficLights.Count;
        _lightOn = new int[n];
        _lightCounter = new int[n];
        for (int i = 0; i < n; i++)
        {
            var spec = _level.TrafficLights[i];
            int on = spec.Type == 0 ? 0 : 2;          // 0 red, 1 yellow, 2 green
            int counter = spec.Counter - 1;
            if (on == 2 && counter <= 50) on = 1;     // YELLOW_LIMIT = FRAME_RATE = 50
            _lightOn[i] = on;
            _lightCounter[i] = counter;
        }
    }

    private void TickLight(int i)
    {
        var spec = _level.TrafficLights[i];
        if (_lightOn[i] == 0 && _lightCounter[i] <= 0)
        {
            _lightOn[i] = 2;
            _lightCounter[i] = spec.GreenLimit;
        }
        else if (_lightOn[i] == 2 && _lightCounter[i] < 50)
        {
            _lightOn[i] = 1;
        }
        else if (_lightOn[i] == 1 && _lightCounter[i] <= 0)
        {
            _lightOn[i] = 0;
            _lightCounter[i] = spec.RedLimit;
        }
        _lightCounter[i]--;
    }

    private void ResetRunState(bool keepSelection)
    {
        if (_level == null) return;
        _running = false;
        _paused = false;
        _placingHand = false;
        _resultShown = false;
        _outcome = RunOutcome.None;
        _dragging = false;
        _pendingDragCar = null;
        _ghostVisible = false;
        _pauseCounter = 0;
        _runFrames = 0;
        _fuelUsed = 0;
        _fuelMax = _debugFuelOverride > 0 ? _debugFuelOverride
            : _level.MaxFuel > 0 ? Math.Min(_level.MaxFuel, 1000000) : 10000;
        _boxesCollected = 0;
        _crashed = false;
        _fuelRemains = true;
        _simAcc = 0;
        _scoreCounting = false;
        _displayScore = 0;
        _result = null;

        InitLights();
        Array.Clear(_handConsumed);
        Array.Clear(_destClaimed);
        for (int i = 0; i < _boxVisible.Length; i++) _boxVisible[i] = false;
        foreach (var k in _level.Knots) if (k.IsBox) _boxVisible[k.Id] = true;

        foreach (var c in _cars)
        {
            c.Speed = 0; c.Dea = 0; c.PathProgress = 0; c.BioRunning = 0;
            c.StopHandCounter = 0; c.StopHandUsed = 0;
            c.RedLight = -1; c.CrashLayer = 0; c.NextTrigger = 0;
            c.Crashed = false; c.Finished = false; c.Hidden = false;
            c.PlayerBoxes = 0; c.PlayerArrived = 0;
            c.LoopsLeft = c.Spec.Loops;

            if (c.IsAI)
            {
                c.SimRoute = new List<int>(c.Route);
                c.Poly = c.BasePoly;
                c.S = c.BaseStartS;
                c.Ready = false;
            }
            else
            {
                c.SimRoute = new List<int>(c.Route);
                RebuildPlayerPlanned(c);
            }
            c.UpdatePose();
        }
        if (!keepSelection) { _selectedCar = null; _hoverCar = null; }
        _allReadySince = -1;
        if (_screen == Screen.Game) Sound.StartPlanningLoop();
    }

    private void ResetPlanning()
    {
        ResetRunState(keepSelection: false);
        _selectedCar = null;
    }

    // ------------------------------------------------------------------ route polyline for a player's planned route
    private bool IsOwnDestination(int knotId, CarRuntime c)
    {
        if (knotId < 0 || knotId >= _level.Knots.Count) return false;
        var k = _level.Knots[knotId];
        return k.IsDest && k.DestColor == c.Color;
    }

    /// <summary>
    /// Segment curves exactly as YoPathMaker.generateCarCurves computes them: segment i runs from
    /// knot i to knot i+1 (or head) and its curve is the turn at the END of that segment, divided
    /// by PART_PI (0.7Ï€) and clamped to [-1, 1].
    /// </summary>
    private static double[] ComputeCurves(IReadOnlyList<Pt> pts, Pt spawn, Pt head)
    {
        int n = pts.Count;
        var curves = new double[n];
        double partPi = Math.PI * 0.7;
        for (int i = 0; i < n; i++)
        {
            Pt start = pts[i];
            Pt end = (i + 1 < n) ? pts[i + 1] : head;
            Pt next = (i + 2 < n) ? pts[i + 2] : head;
            double dir1 = Math.Atan2(end.Y - start.Y, end.X - start.X);
            double dir2 = Math.Atan2(next.Y - end.Y, next.X - end.X);
            curves[i] = Math.Clamp(Geo.AngleDiff(dir1, dir2) / partPi, -1, 1);
        }
        return curves;
    }

    private void RebuildPlayerPlanned(CarRuntime c, Pt? headOverride = null)
    {
        if (c.IsAI) { c.Poly = c.BasePoly; return; }
        if (c.Route == null || c.Route.Count == 0)
        {
            c.Poly = null;
            c.EdgeCurve = null;
            c.PlanBioBase = 0;
            c.Ready = false;
            c.S = 0;
            c.UpdatePose();
            return;
        }
        var pts = c.Route.Select(id => new Pt(_level.Knots[id].X, _level.Knots[id].Y)).ToList();
        Pt head = headOverride ?? pts[^1];
        c.Poly = Polyline.Build(pts, c.SpawnPos, head, c.Info.IsTruck ? 0.7 : 0.5);
        c.EdgeCurve = ComputeCurves(pts, c.SpawnPos, head);
        // Planning-side biodiesel (YoCar.setupBioDiesel / getFuelConsummation(true)): the first garage
        // knot on the route re-bases the estimate, so the rest of the route costs 10%. The runtime
        // does the same from the same knot distance (OnPassKnot -> BioRunning).
        c.PlanBioBase = 0;
        for (int i = 0; i < c.Route.Count; i++)
        {
            int kid = c.Route[i];
            if (kid < 0 || kid >= _level.Knots.Count || !_level.Knots[kid].IsGarage) continue;
            c.PlanBioBase = Math.Max(0, (c.Poly.KnotDistance(i) - c.Info.Length) * c.Info.CarCc);
            break;
        }
        c.S = 0;
        c.Ready = !headOverride.HasValue && c.Route.Count >= 2 && IsOwnDestination(c.Route[^1], c);
        c.UpdatePose();
    }

    private void SaveRoutes()
    {
        if (_level == null) return;
        var rec = Store.Data.Rec(_level.Index);
        foreach (var c in _cars)
        {
            if (c.IsAI) continue;
            var path = (c.Route != null && c.Route.Count >= 2) ? c.Route : null;
            rec.SetRoute(c.Index, path);
        }
        Store.Save();
    }

    private void SaveHands()
    {
        if (_level == null) return;
        Store.Data.Rec(_level.Index).StopHands = new List<int>(_levelHands);
        Store.Save();
    }

    // ------------------------------------------------------------------ play / pause (original playClick) / rewind / reset
    private void ToggleGo()
    {
        if (_level == null) return;
        if (_resultShown) { ActivateResultPrimary(); return; }
        if (_running)
        {
            // Original playClick while animating toggles TrafficWonderApp.paused: nothing is reset.
            _paused = !_paused;
            Sound.Play(_paused ? "_snd_click_" : "_snd_play_", 0.5);
            return;
        }
        StartRun();
    }

    private void StartRun()
    {
        if (_running || _level == null) return;
        // As in the original, the run only starts once every coloured car has a destination.
        bool allReady = true;
        foreach (var c in _cars) if (!c.IsAI && !c.Ready) { allReady = false; break; }
        if (!allReady)
        {
            Sound.Play("_snd_confirm_no_", 0.45);
            _flashMsg = "Every coloured car needs a route to its matching building first.";
            _flashUntil = _frameCount + 170;
            return;
        }
        _dragging = false;
        _pendingDragCar = null;
        _ghostVisible = false;
        _confirmWipe = false;
        ResetRunState(keepSelection: true);
        _selectedCar = null;
        _hoverCar = null;
        _running = true;
        _hasRun = true;
        _paused = false;
        _simAcc = 0;
        Sound.Play("_snd_play_", 0.5);
        // Original startCars music: _snd_music{1|2|3}_cars{ready count}_ (level band picks 1..3).
        int ready = 0;
        foreach (var c in _cars) if (!c.IsAI && c.Ready) ready++;
        Sound.StopPlanningLoop();
        Sound.StartRunMusic(_level.Index, ready);
    }

    /// <summary>Planning-state summary used by the tutorial balloons in RenderGame.</summary>
    private void PlanningState(out int players, out bool allReady, out bool anyRoute, out bool yellow, out Point prompt)
    {
        players = 0; allReady = true; anyRoute = false; yellow = false; prompt = default;
        foreach (var c in _cars)
        {
            if (c.IsAI) continue;
            players++;
            allReady &= c.Ready;
            if (c.Route != null && c.Route.Count > 1) anyRoute = true;
            if (c.Color == 0) yellow = true;
            // first player car (preferring the yellow one, as the original's "press the yellow car" balloon)
            if (c.Color == 0 || prompt == default)
                prompt = new Point(c.B.X * _viewScale + _viewOffX, c.B.Y * _viewScale + _viewOffY);
        }
    }

    /// <summary>Score as it stands right now (fuel left + collected boxes), for the live SCORE pill.</summary>
    private int LiveScore()
    {
        int fuelSaved = Math.Max(0, (int)_fuelMax - (int)_fuelUsed);
        return fuelSaved + _boxesCollected * 10000;
    }

    /// <summary>Medals earned across the profile (top-right medal counter).</summary>
    private int ProfileMedals()
    {
        int m = 0;
        int n = Math.Min(_cat.Levels.Count, Store.Data.Levels.Count);
        for (int i = 0; i < n; i++)
        {
            var r = Store.Data.Levels[i];
            if (r != null && r.Finished && r.BestScore >= _cat.Levels[i].MinMedalScore) m++;
        }
        return m;
    }

    /// <summary>Leaves the run without rewinding (used when navigating away from the level).</summary>
    private void StopRun()
    {
        _running = false;
        _paused = false;
        _placingHand = false;
        _confirmWipe = false;
        _resultShown = false;
        _outcome = RunOutcome.None;
        _dragging = false;
        _pendingDragCar = null;
        _quoteOpen = false;
        _autoplayDialog = false;
        Sound.StopPlanningLoop();
    }

    /// <summary>Original rewind_btn -> rewindClick -> resetCars(): stop the run, put every car back at its
    /// spawn, restore boxes, lights, stop hands and fuel. Routes and placed stop hands are kept.</summary>
    private void RewindRun(bool withSound = true)
    {
        if (_level == null) return;
        if (withSound) Sound.Play("_snd_reset_", 0.5);
        _confirmWipe = false;
        Sound.StopLoop(500);
        ResetRunState(keepSelection: false);
        _selectedCar = null;
        _hoverCar = null;
    }

    /// <summary>Sum of the player cars' planning fuel (YoCar.getFuelConsummation(true)).</summary>
    private double PlannedFuelTotal()
    {
        double sum = 0;
        foreach (var c in _cars) if (!c.IsAI) sum += c.GetFuel(true);
        return sum;
    }

    /// <summary>Original reset_btn -> resetClick. With nothing drawn and no stop hand placed it only clicks;
    /// otherwise it rewinds and asks before wiping routes, stop hands and the recorded score.</summary>
    private void RequestResetLevel()
    {
        if (_level == null) return;
        double planned = PlannedFuelTotal();
        if (planned <= 0 && _levelHands.Count == 0)
        {
            Sound.Play("_snd_click_", 0.5);
            return;
        }
        RewindRun(withSound: false);
        _placingHand = false;
        _confirmWipe = true;
        Sound.Play("_snd_confirmation_", 0.45);
    }

    private void CancelResetLevel()
    {
        _confirmWipe = false;
        Sound.Play("_snd_confirm_no_", 0.45);
    }

    /// <summary>Original resetAllCarsPaths: wipe every player route and stop hand and zero the level's
    /// recorded score and hands while keeping its "finished" flag (unlocks stay as they were).</summary>
    private void ConfirmResetLevel()
    {
        if (_level == null || !_confirmWipe) return;
        _confirmWipe = false;
        Sound.Play("_snd_confirm_yes_", 0.5);
        RewindRun(withSound: false);
        _dragging = false;
        _pendingDragCar = null;
        foreach (var c in _cars)
        {
            if (c.IsAI) continue;
            c.Route.Clear();
            RebuildPlayerPlanned(c);
        }
        _levelHands.Clear();
        _handSet.Clear();
        _selectedCar = null;
        _hoverCar = null;
        SaveRoutes();
        SaveHands();
        var rec = Store.Data.Rec(_level.Index);
        rec.FuelSaved = 0;
        rec.Boxes = 0;
        rec.ShUsed = 0;
        rec.BestScore = 0;   // original resetToZero(): fuel_saved/boxes/sh_used = 0, finished kept
        Store.Save();
    }

    private void SetSpeed(int mult)
    {
        if (_simSpeed == mult) return;
        _simSpeed = mult;
        Sound.Play(mult == 1 ? "_snd_times1_" : mult == 2 ? "_snd_times2_" : "_snd_times4_", 0.35);
    }

    /// <summary>Original gasCounter while running: uint(fuelMax - fuelUsed); 0 once the tank is dry.</summary>
    private int FuelRemaining => _fuelRemains ? (int)Math.Max(0, Math.Floor(_fuelMax) - _fuelUsed) : 0;

    // ------------------------------------------------------------------ helpers for the HUD / debug hooks

    private void AdvanceGame(double dt)
    {
        if (_level == null) return;

        if (_running)
        {
            if (_paused) return;   // original: onMoveCars early-outs on TrafficWonderApp.paused, nothing advances
            if (_pauseCounter > 0) { _pauseCounter--; return; }
            _simAcc += dt * _simSpeed * Fps;
            int guard = 0;
            while (_simAcc >= 1.0 && _running && guard < 4000)
            {
                _simAcc -= 1.0;
                _runFrames++;
                OnTick();
                guard++;
            }
            if (_simAcc > 40) _simAcc = 0;
        }
        else if (_resultShown)
        {
            if (_scoreCounting)
            {
                _displayScore = Math.Min(_result.Total, _displayScore + _scoreStep);
                if (_displayScore >= _result.Total) { _scoreCounting = false; OnScoreCountEnd(); }
            }
            else UpdateResultSounds();
        }
        else
        {
            CheckAutoplay();
        }
    }

    /// <summary>Original show_autoplay: once every coloured car is ready, start the run by itself
    /// after a short delay (equivalent to valid_autoplay + definePathCounter &gt; 35).</summary>
    private void CheckAutoplay()
    {
        if (!Store.Data.ShowAutoplay || _level == null || _hasRun) { _allReadySince = -1; return; }
        if (_dragging || _quoteOpen || _autoplayDialog || _confirmWipe || _helpOpen || _placingHand) { _allReadySince = -1; return; }
        int total = 0; bool allReady = true;
        foreach (var c in _cars)
        {
            if (c.IsAI) continue;
            total++;
            if (!c.Ready) allReady = false;
        }
        if (total == 0 || !allReady) { _allReadySince = -1; return; }
        if (_allReadySince < 0) { _allReadySince = _frameCount; return; }
        if (_frameCount - _allReadySince >= 35)
        {
            _allReadySince = -1;
            StartRun();
        }
    }

    private void OnScoreCountEnd()
    {
        if (_result == null) return;
        Sound.Play("_snd_end_count_up_", 0.5);
        if (_result.Boxes > 0)
        {
            _resultSoundPhase = 1;
            _resultSoundCounter = 0;
            _resultBoxesLeft = _result.Boxes;
        }
        else
        {
            _resultSoundPhase = 2;
            PlayResultMedal();
        }
    }

    private void UpdateResultSounds()
    {
        if (_resultSoundPhase != 1 || _result == null) return;
        _resultSoundCounter++;
        if (_resultSoundCounter % 35 != 0) return;
        if (_resultBoxesLeft > 0)
        {
            _resultBoxesLeft--;
            Sound.Play("_snd_win_box_", 0.5);
        }
        if (_resultBoxesLeft <= 0)
        {
            _resultSoundPhase = 2;
            PlayResultMedal();
        }
    }

    private void PlayResultMedal()
    {
        if (_result == null || _level == null) return;
        if (_result.Total >= _level.MinMedalScore)
            Sound.Play(_result.NewBest ? "_snd_medal_" : "_snd_medal_simple_", 0.42);
    }

    private void OnTick()
    {
        for (int i = 0; i < _lightOn.Length; i++) TickLight(i);

        _fuelUsed = 0;
        double sumSpeed = 0;
        int finishedPlayers = 0;

        foreach (var c in _cars)
        {
            ExecuteCar(c);
            if (c.IsAI)
            {
                if (c.Finished && c.LoopsLeft > 0)
                {
                    c.LoopsLeft--;
                    BeginAi(c);
                }
            }
            else
            {
                sumSpeed += c.Speed;
                // Original: this.fuelUsed += uint(car.getFuelConsummation(false)) — integer per car, every tick.
                _fuelUsed += Math.Floor(c.GetFuel(false));
                if (c.Finished) finishedPlayers++;
            }
        }

        if (_fuelRemains && _fuelMax <= _fuelUsed)
        {
            _fuelRemains = false;
            Sound.Play("_snd_out_of_fuel_", 0.5);
            // Original YoMap.onMoveCars: one-time IN_ORDER_TO_SAVE_FUEL balloon on levels 1–15 except 9.
            if (Store.Data.ShowOutfuelBalloon && _level.Index != 8 && _level.Index < 15)
            {
                Store.Data.ShowOutfuelBalloon = false;
                Store.Save();
                _flashMsg = "In order to save fuel, vehicles must get to their goals using the shortest path possible.";
                _flashUntil = _frameCount + 420;
            }
        }

        CheckCollisions();

        if (_crashed) { FinishRun(RunOutcome.Crash); return; }
        if (_totalPlayers > 0 && finishedPlayers == _totalPlayers) { FinishRun(RunOutcome.Win); return; }
        if (!_fuelRemains && sumSpeed == 0) { FinishRun(RunOutcome.OutOfFuel); return; }
    }

    private void BeginAi(CarRuntime c)
    {
        c.S = c.BaseStartS;
        c.Speed = 0;
        c.Dea = 0;
        c.PathProgress = 0;
        c.RedLight = -1;
        c.Finished = false;
        c.Hidden = false;
        c.NextTrigger = 0;
        c.UpdatePose();
    }

    private void PressBrake(CarRuntime c)
    {
        c.Dea = c.Speed / c.Info.BrakeDivisor;
    }

    private void Arrive(CarRuntime c)
    {
        if (c.Finished) return;
        c.Finished = true;
        c.Speed = 0;
        c.Dea = 0;
        if (!c.IsAI && c.Ready)
        {
            c.Hidden = true;
            if (c.PlayerArrived == 0)
            {
                c.PlayerArrived = 1;
                if (c.Route.Count > 0) _destClaimed[c.Route[^1]] = true;
                Sound.PlayArrival(c.Index);
            }
        }
        c.UpdatePose();
    }

    private void ExecuteCar(CarRuntime c)
    {
        var knots = c.SimRoute;
        var poly = c.Poly;
        if (poly == null || knots == null || knots.Count <= 1)
        {
            Arrive(c);
            return;
        }
        if (c.S + c.Info.Length >= poly.Total - 1e-9)
        {
            // the front axle has reached the end of the route
            if (c.IsAI) { if (!c.Finished) { c.Finished = true; c.Speed = 0; c.UpdatePose(); } return; }
            Arrive(c);
            return;
        }
        if (c.Finished) return;

        int n = knots.Count;
        double aDist = c.S + c.Info.Length;

        // The segment the front axle is currently on: segment i leaves route knot i and runs to
        // knot i+1. -1 means the front axle is still on the spawn edge (from_knot == null).
        // Both checks below (curve braking, stop rule) are applied every frame while the axle is
        // on that segment, exactly like YoCar.execute.
        int seg = -1;
        for (int i = 0; i <= n - 2; i++)
        {
            if (poly.KnotDistance(i) <= aDist + 1e-6) seg = i; else break;
        }
        if (seg >= 0)
        {
            double curve = c.EdgeCurve != null && seg < c.EdgeCurve.Length ? c.EdgeCurve[seg] : 0;
            if (curve != 0 && Math.Abs(curve) > 0.3)
            {
                if (c.Speed > c.Info.MinCurveSpeed && Math.Abs(curve) > 0.5) PressBrake(c);
            }
            var from = _level.Knots[knots[seg]];
            if (seg + 1 < n && from.Type == 1 && from.Stops.Count > 0 && from.Stops.Contains(knots[seg + 1]))
                PressBrake(c);
            // As in moveAxis: while the front axle sits on a segment controlled by a red light,
            // the light keeps holding the car (covers lights that turn red mid-segment).
            if (seg + 1 < n)
            {
                int tl = FindLight(knots[seg], knots[seg + 1]);
                if (tl >= 0 && _lightOn[tl] == 0) c.RedLight = tl;
            }
        }

        // --- the speed machine (priority order preserved from YoCar.execute)
        if (!_fuelRemains && !c.IsAI)
        {
            c.Speed *= 0.972;
            if (c.Speed <= 0.05) c.Speed = 0;
        }
        else if (c.RedLight >= 0)
        {
            if (_lightOn[c.RedLight] == 0)
            {
                c.Speed *= 0.96;
                if (c.Speed < 0.01) c.Speed = 0;
            }
            else c.RedLight = -1;
        }
        else if (c.StopHandCounter > 0)
        {
            c.Speed *= 0.96;
            if (c.Speed < 0.01)
            {
                c.Speed = 0;
                c.StopHandCounter++;
                if (c.StopHandCounter >= 30) c.StopHandCounter = 0;
            }
        }
        else if (c.Dea != 0)
        {
            c.Speed = Math.Max(c.Info.MinCurveSpeed, c.Speed - c.Dea);
            if (c.Speed == c.Info.MinCurveSpeed) c.Dea = 0;
        }
        else
        {
            c.Speed = Math.Min(c.Info.MaxSpeed, c.Speed + c.Info.Acc);
        }

        c.PathProgress += c.Speed;

        // --- advance along the chain (front axle carries the triggers)
        double oldA = c.S + c.Info.Length;
        double newS = c.S + c.Speed;
        double newA = newS + c.Info.Length;
        double end = poly.Total;

        for (int i = c.NextTrigger; i < n; i++)
        {
            double kd = poly.KnotDistance(i);
            if (kd <= oldA + 1e-9) { c.NextTrigger = i + 1; continue; }
            if (kd > newA) break;
            OnPassKnot(c, i);
            c.NextTrigger = i + 1;
        }

        if (newA > end)
        {
            double over = newA - end;
            c.PathProgress = Math.Max(0, c.PathProgress - over);
            c.S = Math.Max(0, end - c.Info.Length);
        }
        else
        {
            c.S = newS;
        }
        c.UpdatePose();
    }

    private void OnPassKnot(CarRuntime c, int i)
    {
        int kid = c.SimRoute[i];
        var k = _level.Knots[kid];

        // Bridges: the front axle moving onto the segment that leaves a bridge knot flips the
        // car between the upper and lower crash layers (moveAxis, YoCar.as).
        if (k.IsBridge) c.CrashLayer = c.CrashLayer == 0 ? 1 : 0;

        if (!c.IsAI)
        {
            if (k.IsBox && _boxVisible[kid] && k.BoxColor == c.Color)
            {
                _boxVisible[kid] = false;
                _boxesCollected++;
                c.PlayerBoxes++;
                _pauseCounter = 30;
                Sound.PlayBox(_boxesCollected);
            }
            else if (_handSet.Contains(kid) && !_handConsumed[kid])
            {
                _handConsumed[kid] = true;
                c.StopHandCounter = 1;
                c.StopHandUsed++;
                Sound.Play("_snd_stophand_pass_", 0.5);   // YoMap.carStopHandCollected -> SND_STOPHAND_PASS
            }
            if (k.IsGarage && c.BioRunning == 0)
            {
                double triggerOverallPath = c.Poly.KnotDistance(i);
                c.BioRunning = (triggerOverallPath - c.Info.Length) * c.Info.CarCc;
                _pauseCounter = 30;
                Sound.Play("_snd_biodiesel_", 0.5);
            }
        }

        if (i + 1 < c.SimRoute.Count)
        {
            int tl = FindLight(kid, c.SimRoute[i + 1]);
            if (tl >= 0 && _lightOn[tl] == 0) c.RedLight = tl;
        }
    }

    private int FindLight(int from, int to)
    {
        for (int i = 0; i < _level.TrafficLights.Count; i++)
        {
            var l = _level.TrafficLights[i];
            if (l.Knot == from && l.StopAt == to) return i;
        }
        return -1;
    }

    // ------------------------------------------------------------------ collisions (original 5-point hit pentagons)
    /// <summary>Original frame choice for the car sprite / probes: type + 1, except level 40 where
    /// AI cars 0 / 2 use frame 50 and car 1 uses frame 49 (YoCar constructor).</summary>
    private int CarFrame(CarRuntime c)
    {
        if (_level != null && _level.Index == 40)
        {
            if (c.Index == 1) return 49;
            if (c.Index == 0 || c.Index == 2) return 50;
        }
        return c.Spec.Type + 1;
    }

    /// <summary>Fills Hits / HeadHits exactly like YoCar.updateHits: the probe pentagon is rotated by the
    /// vehicle heading around the sprite origin. For cars that origin is the rear axle B and the heading
    /// is the direction B→A (atan2 of a - b); for trucks the trailer origin is A - length·dir(A-B) with
    /// heading dir(A-B), and the cab sits at A with heading dir(A1-A).</summary>
    private void UpdateCollisionProbes(CarRuntime c)
    {
        int frame = CarFrame(c);
        Pt[] local;
        if (frame == 49 || frame == 50) local = Geo.SpecialCarHits;
        else if (c.Info.Slot == 4 && frame >= 33 && frame <= 40) local = Geo.CarHits[4];
        else local = Geo.CarHits[Math.Clamp(c.Info.Slot, 0, 5)];

        if (c.Info.IsTruck)
        {
            double bx = c.A.X - c.B.X, by = c.A.Y - c.B.Y;
            double bl = Math.Sqrt(bx * bx + by * by);
            if (bl > 1e-9) { bx /= bl; by /= bl; } else { double r = c.HeadingDeg * Math.PI / 180.0; bx = Math.Cos(r); by = Math.Sin(r); }
            double ox = c.A.X - c.Info.Length * bx, oy = c.A.Y - c.Info.Length * by;
            for (int k = 0; k < 5; k++) c.Hits[k] = Geo.RotateLocal(ox, oy, bx, by, local[k]);

            double hx = c.A1.X - c.A.X, hy = c.A1.Y - c.A.Y;
            double hl = Math.Sqrt(hx * hx + hy * hy);
            if (hl > 1e-9) { hx /= hl; hy /= hl; } else { hx = bx; hy = by; }
            for (int k = 0; k < 5; k++) c.HeadHits[k] = Geo.RotateLocal(c.A.X, c.A.Y, hx, hy, Geo.TruckHeadHits[k]);
        }
        else
        {
            double dx = c.A.X - c.B.X, dy = c.A.Y - c.B.Y;
            double l = Math.Sqrt(dx * dx + dy * dy);
            if (l > 1e-9) { dx /= l; dy /= l; } else { double r = c.HeadingDeg * Math.PI / 180.0; dx = Math.Cos(r); dy = Math.Sin(r); }
            for (int k = 0; k < 5; k++) c.Hits[k] = Geo.RotateLocal(c.B.X, c.B.Y, dx, dy, local[k]);
        }
    }

    /// <summary>YoCar.checkCollisionAgainstCar: body-vs-body, then the cab's probes against the other body
    /// (and both cabs when both are trucks).</summary>
    private static bool CarsCollide(CarRuntime a, CarRuntime b)
    {
        bool hit = Geo.PentagonsIntersect(a.Hits, b.Hits);
        if (!hit)
        {
            if (a.Info.IsTruck)
            {
                hit = Geo.PentagonsIntersect(a.HeadHits, b.Hits);
                if (!hit && b.Info.IsTruck)
                {
                    hit = Geo.PentagonsIntersect(a.HeadHits, b.HeadHits);
                    if (!hit) hit = Geo.PentagonsIntersect(a.Hits, b.HeadHits);
                }
            }
            else if (b.Info.IsTruck)
            {
                hit = Geo.PentagonsIntersect(a.Hits, b.HeadHits);
            }
        }
        return hit;
    }

    private void CheckCollisions()
    {
        int n = _cars.Count;
        foreach (var c in _cars)
            if (!c.Finished && !c.Hidden) UpdateCollisionProbes(c);
        for (int i = 0; i < n; i++)
        {
            var a = _cars[i];
            if (a.Finished || a.Hidden) continue;
            for (int j = i + 1; j < n; j++)
            {
                var b = _cars[j];
                if (b.Finished || b.Hidden) continue;
                if (a.IsAI && b.IsAI) continue;
                if (a.CrashLayer != b.CrashLayer) continue;
                if (Pt.Dist(a.B, b.B) >= Math.Max(a.Info.MinCrashDistance, b.Info.MinCrashDistance)) continue;
                if (!CarsCollide(a, b)) continue;

                a.Crashed = true;
                b.Crashed = true;
                _crashed = true;
                Sound.Play("_snd_crash_", 0.6);
                // Original onMoveCars: one-time YOU_CAN_PRESS_REWIND balloon (levels 1–15).
                if (Store.Data.ShowRewindBalloon && _level.Index < 15)
                {
                    Store.Data.ShowRewindBalloon = false;
                    Store.Save();
                    _flashMsg = "You can press Rewind (R) to try again — your routes and stop hands are kept.";
                    _flashUntil = _frameCount + 420;
                }
                return;
            }
        }
    }

    private void FinishRun(RunOutcome outcome)
    {
        _running = false;
        _outcome = outcome;
        int shUsed = 0, crashes = 0;
        bool allReady = true;
        foreach (var c in _cars)
        {
            if (c.IsAI) continue;
            shUsed += c.StopHandUsed;
            allReady &= c.Ready;
        }
        foreach (var c in _cars) if (c.Crashed) crashes++;

        // Original YoCongrats: Math.max(0, fuelMax - fuelUsed); fuelUsed is integral per tick.
        int fuelSaved = Math.Max(0, (int)_fuelMax - (int)_fuelUsed);
        int total = fuelSaved + _boxesCollected * 10000;
        bool medal = total >= _level.MinMedalScore;
        bool won = outcome == RunOutcome.Win && allReady;

        var rec = Store.Data.Rec(_level.Index);
        bool first = !rec.Finished;
        bool newBest = false;
        if (won)
        {
            if (!rec.Finished || total > rec.BestScore)
            {
                rec.Finished = true;
                rec.BestScore = total;
                rec.FuelSaved = fuelSaved;
                rec.Boxes = _boxesCollected;
                rec.ShUsed = shUsed;
                newBest = true;
            }
            // Like the original congrats window: stop hands that were not used are removed.
            int removed = _levelHands.RemoveAll(id => !_handConsumed[id]);
            if (removed > 0)
            {
                _handSet.Clear();
                foreach (int id in _levelHands) _handSet.Add(id);
                rec.StopHands = new List<int>(_levelHands);
            }
            Store.Save();
        }
        else if (outcome == RunOutcome.Crash)
        {
            rec.Crashes++;
            Store.Save();
        }

        _result = new ResultInfo
        {
            Outcome = outcome,
            FuelSaved = fuelSaved,
            Boxes = _boxesCollected,
            Total = total,
            ShUsed = shUsed,
            Crashes = crashes,
            Medal = medal,
            AllReady = allReady,
            NewBest = newBest,
            FirstFinish = first && won,
            Seconds = _runFrames / Fps
        };
        _resultShown = true;
        _scoreCounting = true;
        _displayScore = 0;
        _scoreStep = total > 10000 ? Math.Ceiling(total / 160.0)
            : total > 1000 ? Math.Ceiling(total / 120.0)
            : total > 100 ? Math.Ceiling(total / 80.0)
            : Math.Max(1, Math.Ceiling(total / 40.0));

        _resultSoundPhase = 0;
        _resultSoundCounter = 0;
        _resultBoxesLeft = 0;
        if (won)
        {
            // Original YoCongrats: _snd_score_panel_ on show; a new record plays start_count_up,
            // otherwise best_result; end_count_up for each total, win_box per box, then the medal.
            Sound.Play("_snd_score_panel_", 0.5);
            Sound.Play(newBest ? "_snd_start_count_up_" : "_snd_best_result_", 0.5);
        }
        else if (outcome == RunOutcome.Crash)
        {
            Sound.Play("_snd_finish_", 0.5);
        }
    }

    private void ActivateResultPrimary()
    {
        if (!_resultShown || _result == null) return;
        if (_result.Outcome == RunOutcome.Win) Sound.Play("_snd_score_panel_hide_", 0.45);
        if (_result.Outcome == RunOutcome.Win && _result.AllReady)
        {
            int next = _level.Index + 1;
            if (next < _cat.Levels.Count) { PlayChoose(); OpenLevel(next); }
            else { GoLevels(); }
        }
        else
        {
            PlayClick();
            RewindRun(withSound: false);
            _selectedCar = null;
        }
    }

    // ------------------------------------------------------------------ in-game HUD hits
    private void HandleGameHit(string id)
    {
        // Modal dialogs: nothing behind them reacts.
        if (_quoteOpen)
        {
            if (id == "quote_close") CloseQuote();
            return;
        }
        if (_autoplayDialog)
        {
            if (id == "autoplay_off")
            {
                Store.Data.ShowAutoplay = false;
                Store.Save();
                _autoplayDialog = false;
                PlayClick();
            }
            else if (id == "autoplay_keep")
            {
                _autoplayDialog = false;
                PlayClick();
            }
            return;
        }
        // The reset confirmation dialog is modal: nothing behind it reacts.
        if (_confirmWipe && id != "confirm_yes" && id != "confirm_no") return;
        if (_resultShown && _result != null && _result.Outcome == RunOutcome.Win &&
            (id == "r_replay" || id == "r_levels"))
            Sound.Play("_snd_score_panel_hide_", 0.45);
        switch (id)
        {
            case "g_back": PlayClick(); GoLevels(); break;
            case "g_go": ToggleGo(); break;
            case "g_reset": RewindRun(); break;
            case "g_wipe": RequestResetLevel(); break;
            case "g_hand": TogglePlacementMode(); break;
            case "confirm_yes": ConfirmResetLevel(); break;
            case "confirm_no": CancelResetLevel(); break;
            case "g_clear":
                if (_running || _resultShown) return;
                foreach (var c in _cars) if (!c.IsAI) { c.Route.Clear(); RebuildPlayerPlanned(c); }
                _selectedCar = null;
                SaveRoutes();
                PlayClick();
                break;
            case "g_s1": SetSpeed(1); break;
            case "g_s2": SetSpeed(2); break;
            case "g_s4": SetSpeed(4); break;
            case "g_help": _helpReturn = Screen.Game; _helpOpen = true; _hoverId = null; PlayClick(); break;
            case "r_primary": ActivateResultPrimary(); break;
            case "r_replay":
                if (_resultShown && _result != null && _result.Outcome == RunOutcome.Win)
                    RewindRun();   // original congrats retry_btn -> rewindClick
                else ActivateResultPrimary();
                break;
            case "r_levels": PlayClick(); GoLevels(); break;
        }
    }

    // ------------------------------------------------------------------ canvas interaction: selecting, drawing routes, stop hands
    private void HandleCanvasDown(MouseButton button)
    {
        if (_level == null || _resultShown || _helpOpen || _confirmWipe || _quoteOpen || _autoplayDialog) return;
        // A placed stop-hand icon can be clicked in planning; while a run is animating only
        // stop-hand placement clicks are accepted (they rewind the run, as in the original).
        if (_running && !_placingHand) return;
        Pt world = ToWorld(_mousePos);

        if (button == MouseButton.Right)
        {
            if (_placingHand)
            {
                _placingHand = false;
                Sound.Play("_snd_stophand_off_", 0.45);
                return;
            }
            var carHit = CarAt(world);
            if (carHit != null)
            {
                if (carHit.Route.Count > 0)
                {
                    carHit.Route.Clear();
                    RebuildPlayerPlanned(carHit);
                    if (_selectedCar == carHit) _selectedCar = null;
                    SaveRoutes();
                    Sound.Play("_snd_stophand_off_", 0.4);
                }
                return;
            }
            ToggleStopHandAt(world);
            return;
        }

        if (button == MouseButton.Left)
        {
            int handKnot = StopHandAt(world);
            if (handKnot >= 0 && !_running)
            {
                RemoveStopHand(handKnot);
                return;
            }
            if (_placingHand)
            {
                PlaceStopHandAt(world);
                return;
            }
            if (_running) return;
            var c = CarAt(world);
            if (c != null)
            {
                _pendingDragCar = c;
                _mouseDownPos = _mousePos;
                _selectedCar = c;
                _hoverCar = null;
                _dragging = false;
            }
        }
    }

    private CarRuntime CarAt(Pt world)
    {
        CarRuntime best = null;
        double bd = double.MaxValue;
        foreach (var c in _cars)
        {
            if (c.IsAI || c.Hidden) continue;
            double h = c.HeadingDeg * Math.PI / 180.0;
            var u = new Pt(Math.Cos(h), Math.Sin(h));
            double bodyLen = c.Info.Length + (c.Info.IsTruck ? c.Info.Length2 : 0);
            var center = c.B + u * (bodyLen * 0.5 - 2);
            double radius = bodyLen * 0.5 + 12;
            double d = world.DistanceTo(center);
            if (d <= radius && d < bd) { bd = d; best = c; }
        }
        return best;
    }

    private void BeginDrawing(CarRuntime c)
    {
        _pendingDragCar = null;
        _dragging = true;
        _selectedCar = c;
        _hoverCar = null;
        _ghostVisible = false;
        c.Route = new List<int> { c.StartKnot };
        RebuildPlayerPlanned(c);
        _lastDrawSoundFrame = -100;
        Sound.Play("_snd_path_definition1_", 0.35);
    }

    private static double ParamOnSegment(Pt a, Pt b, Pt p)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double len2 = dx * dx + dy * dy;
        if (len2 < 1e-9) return 0;
        return ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2;
    }

    /// <summary>
    /// Selection rule (GAME_RULES Â§6.2 simplified for progressive dragging): only edges leaving the
    /// current knot are considered; the nearest such edge wins. A knot is committed when the pointer
    /// has passed the edge midpoint (or reached the knot); dragging back past the previous midpoint pops it.
    /// Reaching a matching destination within 64 px snaps the route and ends the drag.
    /// </summary>
    private void UpdateDrawing(Pt world)
    {
        var c = _selectedCar;
        if (!_dragging || c == null || c.Route.Count == 0) return;

        bool changed = false;
        bool added = false;
        _ghostVisible = false;

        for (int guard = 0; guard < 16; guard++)
        {
            int curId = c.Route[^1];
            var cur = _level.Knots[curId];
            var curPos = new Pt(cur.X, cur.Y);
            if (c.Route.Count >= 2 && IsOwnDestination(curId, c)) break;

            int prevId = c.Route.Count >= 2 ? c.Route[^2] : c.SpawnKnot;
            int bestId = -1;
            bool stick = false;
            double bestD = double.MaxValue;
            Pt bestProj = curPos;
            int ghostId = -1;
            double ghostD = double.MaxValue;
            Pt ghostPt = curPos;

            foreach (int nbId in cur.Links)
            {
                if (nbId < 0 || nbId >= _level.Knots.Count || nbId == curId) continue;
                var nb = _level.Knots[nbId];
                var nbPos = new Pt(nb.X, nb.Y);
                bool isPrev = nbId == prevId;
                bool isSpawnAtStart = nbId == c.SpawnKnot && c.Route.Count <= 1;
                if (isPrev || isSpawnAtStart) continue;

                if (IsOwnDestination(nbId, c) && nbPos.DistanceTo(world) < Geo.MinFingerDistance2)
                {
                    bestId = nbId; stick = true; bestProj = nbPos; bestD = 0;
                    break;
                }

                var proj = Geo.ClosestPointOnLine(curPos, nbPos, world);
                double d = proj.DistanceTo(world);
                if (d < ghostD) { ghostD = d; ghostId = nbId; ghostPt = proj; }

                double t = ParamOnSegment(curPos, nbPos, world);
                double distToKnot = world.DistanceTo(nbPos);
                if (!(t >= 0.55 || distToKnot <= 34)) continue;
                if (d > 65) continue;
                if (d < bestD) { bestD = d; bestId = nbId; bestProj = proj; }
            }

            if (!stick && c.Route.Count > 1)
            {
                var pk = _level.Knots[prevId];
                var pPos = new Pt(pk.X, pk.Y);
                double tPrev = ParamOnSegment(pPos, curPos, world);
                double dPrev = world.DistanceTo(Geo.ClosestPointOnLine(pPos, curPos, world));
                if (tPrev < 0.45 && dPrev < 55 && (bestId < 0 || dPrev <= bestD + 2))
                {
                    c.Route.RemoveAt(c.Route.Count - 1);
                    changed = true;
                    _ghostVisible = false;
                    continue;
                }
            }

            if (bestId < 0)
            {
                if (ghostId >= 0 && ghostD < 70)
                {
                    _ghostVisible = true;
                    _ghostPoint = ghostPt;
                }
                break;
            }

            c.Route.Add(bestId);
            changed = true;
            added = true;
            _ghostVisible = false;

            if (stick)
            {
                RebuildPlayerPlanned(c);
                PlayDraw(2);
                Sound.Play("_snd_reach_target_", 0.4);
                EndDrawing(save: true);
                return;
            }
        }

        if (changed)
        {
            RebuildPlayerPlanned(c);
            if (added) PlayDraw(1);
        }
    }

    private void PlayDraw(int which)
    {
        if (_frameCount - _lastDrawSoundFrame < 4) return;
        _lastDrawSoundFrame = _frameCount;
        Sound.Play(which == 2 ? "_snd_path_definition2_" : "_snd_path_definition1_", 0.35);
    }

    private void EndDrawing(bool save = true)
    {
        _dragging = false;
        _pendingDragCar = null;
        _ghostVisible = false;
        if (_selectedCar != null && !_selectedCar.IsAI)
        {
            RebuildPlayerPlanned(_selectedCar);
            if (save) SaveRoutes();
        }
    }

    private void UndoLastKnot()
    {
        if (_level == null || _running || _resultShown) return;
        var c = _selectedCar ?? _hoverCar;
        if (c == null || c.IsAI || c.Route.Count <= 1) return;
        c.Route.RemoveAt(c.Route.Count - 1);
        RebuildPlayerPlanned(c);
        SaveRoutes();
        PlayClick();
    }

    // ---- stop hands (original: hand_mc button -> showingStopHands -> click map within 100 px of a knot)
    private const double StopHandPlaceRadius = 100;   // original checkForStopHandPositioning: len < 100
    private const double StopHandClickRadius = 28;    // clicking a placed hand icon removes it

    private void TogglePlacementMode()
    {
        if (_level == null || _resultShown || _confirmWipe) return;
        if (_placingHand)
        {
            _placingHand = false;
            Sound.Play("_snd_stophand_off_", 0.45);
            return;
        }
        int available = Store.Data.HandsAllowedOn(_level.Index) - _levelHands.Count;
        if (available <= 0)
        {
            Sound.Play("_snd_confirm_no_", 0.45);
            _flashMsg = Store.Data.HandsAllowedOn(_level.Index) <= 0
                ? "No stop hands left. Re-solve levels using fewer hands to earn them back."
                : "You have placed all the stop hands available for this level.";
            _flashUntil = _frameCount + 170;
            return;
        }
        _placingHand = true;
        _selectedCar = null;
        Sound.Play("_snd_stophand_on_", 0.45);
    }

    private int StopHandAt(Pt world)
    {
        int best = -1;
        double bd = StopHandClickRadius;
        foreach (int id in _levelHands)
        {
            if (id < 0 || id >= _level.Knots.Count) continue;
            var k = _level.Knots[id];
            double d = world.DistanceTo(new Pt(k.X, k.Y));
            if (d < bd) { bd = d; best = id; }
        }
        return best;
    }

    private bool HasHandBudget()
    {
        int allowed = Store.Data.HandsAllowedOn(_level.Index);
        if (_levelHands.Count < allowed) return true;
        Sound.Play("_snd_confirm_no_", 0.45);
        _flashMsg = allowed <= 0
            ? "No stop hands left. Re-solve levels using fewer hands to earn them back."
            : "You have placed all the stop hands available for this level.";
        _flashUntil = _frameCount + 170;
        return false;
    }

    private void AddStopHand(int knotId)
    {
        if (_handSet.Contains(knotId) || !HasHandBudget()) return;
        ResetRunState(keepSelection: false);   // original resets cars + redraws paths before creating the hand
        _placingHand = false;
        _levelHands.Add(knotId);
        _handSet.Add(knotId);
        Sound.Play("_snd_stophand_in_", 0.5);
        SaveHands();
    }

    private void RemoveStopHand(int knotId)
    {
        if (!_handSet.Contains(knotId)) return;
        if (_running) RewindRun(withSound: false);
        else ResetRunState(keepSelection: false);   // original removeStopHand resets cars when not animating
        _placingHand = false;
        _levelHands.Remove(knotId);
        _handSet.Remove(knotId);
        Sound.Play("_snd_stophand_out_", 0.5);
        SaveHands();
    }

    /// <summary>Original checkForStopHandPositioning: nearest knot with type <= 1, 2+ links, no hand yet,
    /// within 100 px. Rewinds first (resetCars), then creates the hand.</summary>
    private void PlaceStopHandAt(Pt world)
    {
        int best = -1;
        double bd = StopHandPlaceRadius;
        foreach (var k in _level.Knots)
        {
            if (!k.CanHoldStopHand || _handSet.Contains(k.Id)) continue;
            double d = world.DistanceTo(new Pt(k.X, k.Y));
            if (d < bd) { bd = d; best = k.Id; }
        }
        if (_running) RewindRun(withSound: false);
        else ResetRunState(keepSelection: false);
        _placingHand = false;
        if (best < 0) return;
        if (!HasHandBudget()) return;
        _levelHands.Add(best);
        _handSet.Add(best);
        Sound.Play("_snd_stophand_in_", 0.5);
        SaveHands();
    }

    /// <summary>Right-click shortcut: place/remove a stop hand at the nearest valid knot (100 px).</summary>
    private void ToggleStopHandAt(Pt world)
    {
        int best = -1;
        double bd = StopHandPlaceRadius;
        foreach (var k in _level.Knots)
        {
            if (!k.CanHoldStopHand) continue;
            double d = world.DistanceTo(new Pt(k.X, k.Y));
            if (d < bd) { bd = d; best = k.Id; }
        }
        if (best < 0)
        {
            _selectedCar = null;
            return;
        }
        if (_handSet.Contains(best)) { RemoveStopHand(best); return; }
        AddStopHand(best);
    }

    // ------------------------------------------------------------------ mouse movement hook used by GameView.OnMouseMove
    private void UpdatePendingDrag()
    {
        if (_pendingDragCar == null || _dragging) return;
        if ((_mousePos - _mouseDownPos).Length > 5)
        {
            BeginDrawing(_pendingDragCar);
            UpdateDrawing(ToWorld(_mousePos));
        }
    }
}
