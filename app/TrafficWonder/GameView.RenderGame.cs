using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TrafficWonder;

// ---------------------------------------------------------------------------
// In-level rendering: artwork / fallback roads, routes, cars, lights, hands,
// HUD and the result card.
// ---------------------------------------------------------------------------
public partial class GameView
{
    private const double HudTop = 56;
    private const double HudBottom = 64;

    private void RenderGame(DrawingContext dc)
    {
        if (_level == null) { RenderLevelSelect(dc); return; }

        dc.DrawRectangle(Br(0xFF111814), null, new Rect(0, 0, W, H));

        // ---- world (clipped between the HUD bars, except the art backdrop which fills the canvas)
        if (_hasArt && _bg != null)
        {
            dc.DrawImage(_bg, new Rect(0, 0, W, H));
        }
        else
        {
            DrawFallbackGround(dc);
        }

        // The HUD now floats as pills and a bottom strip (original layout), so the map uses the whole canvas.
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, W, H)));
        dc.PushTransform(new TranslateTransform(_viewOffX, _viewOffY));
        dc.PushTransform(new ScaleTransform(_viewScale, _viewScale));

        if (!_hasArt) DrawRoadNetwork(dc);
        DrawStaticKnots(dc);
        if (Store.Data.ShowRoutes) DrawRoutes(dc);
        DrawGhost(dc);
        DrawTrafficLights(dc);
        // Layer-0 cars first, then the original Level{n}_Top foreground overlay, then the bridge layer.
        DrawCars(dc);

        dc.Pop();
        dc.Pop();
        dc.Pop();

        DrawHud(dc);

        if (_flashMsg.Length > 0 && _frameCount < _flashUntil)
        {
            var ft = TextFt(_flashMsg, 17, Br(0xFF1A1405), FontWeights.Bold, W - 520, TextAlignment.Center, wrap: true);
            double bw = Math.Max(360, ft.Width + 56);
            var r = new Rect((W - bw) / 2, H - HudBottom - 64, bw, 44);
            ShadowRR(dc, r, 12, 4, 0.4);
            RR(dc, r, 12, Br(0xFFFFD54A), MakePen(Br(0xFFFFF0B0), 1.2));
            dc.DrawText(ft, new Point(r.X + (bw - ft.Width) / 2, r.Y + (44 - ft.Height) / 2));
        }
        else if (_placingHand && !_resultShown)
        {
            var ft = TextFt("Stop hand: click a blue-ringed junction (within 100 px)  ·  right-click or Esc cancels",
                15, Br(0xFF0B120F), FontWeights.Bold);
            double bw = Math.Min(W - 24, Math.Max(420, ft.Width + 56));
            var r = new Rect((W - bw) / 2, H - HudBottom - 64, bw, 40);
            ShadowRR(dc, r, 12, 4, 0.4);
            RR(dc, r, 12, Br(0xFFFFD54A), MakePen(Br(0xFFFFF0B0), 1.2));
            dc.DrawText(ft, new Point(r.X + (bw - ft.Width) / 2, r.Y + (40 - ft.Height) / 2));
        }

        // Planning fuel tag near the selected car while drawing (original miniGasCounter): shows the
        // selected car's planned fuel; red when the whole planned route already spends the tank.
        var sel = _selectedCar;
        if (!_running && !_resultShown && !_confirmWipe && !_placingHand && sel != null && !sel.IsAI)
        {
            Pt wp = _dragging && _ghostVisible ? _ghostPoint : sel.B;
            double px = wp.X * _viewScale + _viewOffX, py = wp.Y * _viewScale + _viewOffY;
            // Original updateMiniGasCounter colours: red when every planned route exceeds the tank,
            // green when the selected route uses biodiesel, grey otherwise.
            bool over = PlannedFuelTotal() >= _fuelMax;
            uint col = over ? 0xFFFF5555 : sel.PlanBioBase > 0 ? 0xFF33AA33 : 0xFFAAAAAA;
            int own = (int)Math.Floor(sel.GetFuel(true));
            var tag = new Rect(Math.Clamp(px + 10, 8, W - 92), Math.Clamp(py - 40, 104, H - HudBottom - 34), 84, 26);
            RR(dc, tag, 7, Br(0xEE0B120F), MakePen(Br(col), 1.3));
            Icon(dc, FuelIcon, new Rect(tag.X + 6, tag.Y + 5, 12, 17), Br(col), 1.6);
            var tf = TextFt(own.ToString(), 13, Br(col), FontWeights.Bold, 56, TextAlignment.Right);
            dc.DrawText(tf, new Point(tag.X + 22, tag.Y + (26 - tf.Height) / 2));
        }

        if (_running && _paused && !_resultShown)
        {
            var r = new Rect(W / 2 - 150, HudTop + 14, 300, 42);
            ShadowRR(dc, r, 12, 4, 0.4);
            RR(dc, r, 12, Br(0xE61A1405), MakePen(Br(0xFFFFD54A), 1.6));
            var ft = TextFt("PAUSED — Space or ▶ RESUME to continue", 14, Br(0xFFFFD54A), FontWeights.Bold, 284, TextAlignment.Center);
            dc.DrawText(ft, new Point(r.X, r.Y + 11));
        }

        if (_pauseCounter > 0 && _running)
        {
            // The original freezes the simulation for 30 ticks on a pickup; show that clearly.
            var r = new Rect(W - 230, HudTop + 14, 200, 34);
            RR(dc, r, 10, Br(0xDD1A1405), MakePen(Br(0xFFFFD54A), 1.4));
            var ft = TextFt("Box collected  +10 000", 13.5, Br(0xFFFFD54A), FontWeights.Bold, 190, TextAlignment.Center);
            dc.DrawText(ft, new Point(r.X, r.Y + 8));
        }

        // ---- tutorial balloons (original YoBalloon PRESS_THE_YELLOW_CAR / PRESS_PLAY_TO_START)
        double stripTop = H - 58;
        if (!_resultShown && !_confirmWipe && !_quoteOpen && !_autoplayDialog && _level != null)
        {
            bool flashShowing = _flashMsg.Length > 0 && _frameCount < _flashUntil;
            if (!_running && !_placingHand && !flashShowing)
            {
                PlanningState(out int players, out bool allReady, out bool anyRoute, out bool yellow, out Point prompt);
                if (players > 0 && !anyRoute)
                {
                    string txt = yellow ? "Press the yellow car to draw its route." : "Press a coloured car to draw its route.";
                    double bx = Math.Clamp(prompt.X, 60, W - 60);
                    double by = Math.Clamp(prompt.Y - 24, 90, stripTop - 20);
                    DrawBalloon(dc, txt, bx, by, bx);
                }
                else if (allReady && !_hasRun)
                {
                    double gx = W - 16 - 66 + 33;   // centre of the play button cell
                    DrawBalloon(dc, "Press play to start the car driving along the path.", gx, stripTop - 14, gx);
                }
                else if (_hoverId == "g_hand" && !_placingHand)
                {
                    int left = Store.Data.HandsRemaining(_level.Index);
                    DrawBalloon(dc, $"Stop hands — {left} left, {_levelHands.Count} on map", 46, stripTop - 80, 46);
                }
                else if (anyRoute && !allReady && _level.Index != 5 && LevelHint(_level.Index) is string hint && hint.Length > 0)
                {
                    // Original YoBalloon tutorial captions, paraphrased (one per early level).
                    double bx = Math.Clamp(prompt.X, 220, W - 220);
                    DrawBalloon(dc, hint, bx, stripTop - 12, bx);
                }
                else if (anyRoute && !allReady && _level.Index == 5 && Store.Data.ShowAutoplay)
                {
                    DrawBalloon(dc, "Autoplay is on: the run starts by itself once every car has a route.", W / 2, stripTop - 12, W / 2);
                }
            }
        }

        if (_resultShown && _result != null) RenderResult(dc);
        RenderConfirmDialog(dc);
        RenderQuotePanel(dc);
        RenderAutoplayDialog(dc);
    }

    // ------------------------------------------------------------------ original sprite helpers
    /// <summary>Draws an exported symbol frame with its registration point (ox, oy) placed at
    /// (x, y) and rotated clockwise by deg (Flash rotation convention, same as WPF).</summary>
    private static void DrawSprite(DrawingContext dc, BitmapSource bmp, double ox, double oy, double x, double y, double deg)
    {
        if (bmp == null) return;
        dc.PushTransform(new RotateTransform(deg, x, y));
        dc.DrawImage(bmp, new Rect(x - ox, y - oy, bmp.PixelWidth, bmp.PixelHeight));
        dc.Pop();
    }

    private void DrawTopOverlay(DrawingContext dc)
    {
        if (_topBmp == null || _topInfo == null) return;
        dc.DrawImage(_topBmp, new Rect(_topInfo.X, _topInfo.Y, _topInfo.W, _topInfo.H));
    }

    // ------------------------------------------------------------------ original quote panel (levels 18, 22, 26, ...)
    private void RenderQuotePanel(DrawingContext dc)
    {
        if (!_quoteOpen) return;
        dc.DrawRectangle(Br(0xB8070C0A), null, new Rect(0, 0, W, H));
        double pw = 620, ph = 300;
        var panel = new Rect((W - pw) / 2, (H - ph) / 2, pw, ph);
        ShadowRR(dc, panel, 20, 8, 0.55);
        dc.DrawRoundedRectangle(VerticalGradient(0xFFEDF9FA, 0xFFB7DCE6), MakePen(Br(0xFFFFFFFF), 3), panel, 20, 20);
        dc.DrawRoundedRectangle(null, MakePen(Br(0x5560AECC), 1.5), new Rect(panel.X + 5, panel.Y + 5, panel.Width - 10, panel.Height - 10), 16, 16);
        var qf = TextFt("\u201C" + _quote + "\u201D", 22, Br(0xFF173848), FontWeights.Bold, pw - 80, TextAlignment.Center, wrap: true, maxLines: 6);
        dc.DrawText(qf, new Point(panel.X + 40, panel.Y + 34 + Math.Max(0, (ph - 110 - qf.Height) / 2)));
        Button(dc, "quote_close", new Rect(panel.X + (pw - 200) / 2, panel.Bottom - 68, 200, 44), "Close", ButtonKind.Primary, fontSize: 16);
    }

    // ------------------------------------------------------------------ original "turn off autoplay?" dialog (level 6, index 5)
    private void RenderAutoplayDialog(DrawingContext dc)
    {
        if (!_autoplayDialog) return;
        dc.DrawRectangle(Br(0xB8070C0A), null, new Rect(0, 0, W, H));
        double pw = 640, ph = 260;
        var panel = new Rect((W - pw) / 2, (H - ph) / 2, pw, ph);
        ShadowRR(dc, panel, 20, 8, 0.55);
        dc.DrawRoundedRectangle(VerticalGradient(0xFFEDF9FA, 0xFFB7DCE6), MakePen(Br(0xFFFFFFFF), 3), panel, 20, 20);
        dc.DrawRoundedRectangle(null, MakePen(Br(0x5560AECC), 1.5), new Rect(panel.X + 5, panel.Y + 5, panel.Width - 10, panel.Height - 10), 16, 16);
        Text(dc, "Turn off autoplay?", panel.X + 36, panel.Y + 24, 24, 0xFF173848, FontWeights.Bold);
        var mf = TextFt("Would you like to turn off autoplay from settings? so vehicles start driving manually by pressing play.",
            16.5, Br(0xFF2A4654), FontWeights.Normal, pw - 72, TextAlignment.Left, wrap: true);
        dc.DrawText(mf, new Point(panel.X + 36, panel.Y + 72));
        double bY = panel.Bottom - 70;
        Button(dc, "autoplay_keep", new Rect(panel.X + 36, bY, 220, 44), "No, keep autoplay", ButtonKind.Dark, fontSize: 15);
        Button(dc, "autoplay_off", new Rect(panel.Right - 36 - 240, bY, 240, 44), "Yes, turn it off", ButtonKind.Primary, fontSize: 15);
    }

    /// <summary>Paraphrased original tutorial balloon text for the early levels (YoBalloon captions in YoMap).</summary>
    private static string LevelHint(int levelIndex) => levelIndex switch
    {
        1 => "Vehicles will slow down on curves.",
        2 => "Vehicles will slow down on junctions.",
        3 => "Avoid crashes: two cars must never touch on the same height.",
        6 => "The less fuel you use, the more you save.",
        7 => "Some vehicles might go faster than others.",
        8 => "Speed depends on the engine size — big engines drink more fuel.",
        9 => "Stop hands let you hold a car at a junction for a moment.",
        11 => "Boxes can only be collected by a car of the same colour.",
        12 => "Try turning the blue car as well.",
        14 => "Garages refill your tank with biodiesel.",
        19 => "You can only control the coloured cars.",
        35 => "Traffic lights turn red and green — time your route.",
        _ => ""
    };

    // ------------------------------------------------------------------ backdrop without artwork (levels 46..75)
    private void DrawFallbackGround(DrawingContext dc)
    {
        dc.DrawRectangle(VerticalGradient(0xFF243A2E, 0xFF14231B), null, new Rect(0, 0, W, H));
        // subtle grass texture stripes
        var pen = MakePen(Br(0x0CFFFFFF), 2);
        for (int i = 0; i < 26; i++)
        {
            double y = 30 + i * 30;
            dc.DrawLine(pen, new Point(0, y), new Point(W, y + (i % 2 == 0 ? 8 : -8)));
        }
        var badge = new Rect(W - 372, HudTop + 12, 344, 34);
        RR(dc, badge, 10, Br(0xCC111A16), MakePen(Br(0x66F2B705), 1.2));
        var ft = TextFt("Community map · original art unavailable", 12.5, Br(0xFFFFD54A), FontWeights.Bold, 330, TextAlignment.Center, maxLines: 1);
        dc.DrawText(ft, new Point(badge.X, badge.Y + 8));
    }

    private void DrawRoadNetwork(DrawingContext dc)
    {
        if (_level?.Knots == null) return;
        var seen = new HashSet<long>();
        var casing = MakePen(Br(0xFF2A2F2C), 30 * _viewScale, PenLineCap.Round);
        var asphalt = MakePen(Br(0xFF4B524E), 24 * _viewScale, PenLineCap.Round);
        var dash = DashedPen(Br(0x99E9D98A), 1.6 * _viewScale, 3, 3);

        // two passes so casings never overwrite neighbouring asphalt
        for (int pass = 0; pass < 2; pass++)
        {
            foreach (var k in _level.Knots)
            {
                foreach (int nb in k.Links)
                {
                    if (nb < 0 || nb >= _level.Knots.Count) continue;
                    long key = k.Id < nb ? ((long)k.Id << 32) | (uint)nb : ((long)nb << 32) | (uint)k.Id;
                    if (!seen.Add(key)) continue;
                    var o = _level.Knots[nb];
                    var p1 = new Point(k.X, k.Y);
                    var p2 = new Point(o.X, o.Y);
                    if (pass == 0) dc.DrawLine(casing, p1, p2);
                    else { dc.DrawLine(asphalt, p1, p2); dc.DrawLine(dash, p1, p2); }
                }
            }
        }
    }

    // ------------------------------------------------------------------ knots: destinations, boxes, garages, bridges, hands
    private void DrawStaticKnots(DrawingContext dc)
    {
        if (_level == null) return;
        double inv = 1.0 / Math.Max(0.01, _viewScale);
        var whitePen = MakePen(Br(0xFFF7FAF6), 2.2 * inv);
        var darkPen = MakePen(Br(0xFF121815), 1.6 * inv);

        // pass 1: plain markers (only meaningful without art), bridges, garages
        foreach (var k in _level.Knots)
        {
            var p = new Point(k.X, k.Y);
            if (!_hasArt && k.Type == 0)
            {
                dc.DrawEllipse(Br(0xFFD8DEDA), darkPen, p, 4.2 * inv, 4.2 * inv);
            }
            else if (k.Type == 1)
            {
                // Stoppable junction: a small white ring marks where a stop hand can go.
                double ring = _hasArt ? 6.5 : 5.5;
                dc.DrawEllipse(Br(_hasArt ? 0xCC101613 : 0xFF101613), whitePen, p, ring * inv, ring * inv);
                dc.DrawEllipse(Br(0xFFF2B705), null, p, (_hasArt ? 2.8 : 2.6) * inv, (_hasArt ? 2.8 : 2.6) * inv);
            }
            if (_placingHand && k.CanHoldStopHand && !_handSet.Contains(k.Id))
            {
                // Placement mode: every junction that can take a stop hand gets a bright pulsing ring.
                double pulse = 0.55 + 0.35 * Math.Sin(_frameCount * 0.18);
                double ringR = (k.Type == 1 ? 13 : 11) * inv;
                dc.DrawEllipse(null, MakePen(BrA(0xFF6FD3FF, pulse), 2.2 * inv), p, ringR, ringR);
            }
            if (k.IsBridge)
            {
                double bw = 34 * inv, bh = 18 * inv;
                RR(dc, new Rect(k.X - bw, k.Y - bh, bw * 2, bh * 2), 5 * inv, Br(0xFF7A8580), MakePen(Br(0xFF2B322F), 2 * inv));
                dc.DrawLine(MakePen(Br(0xFFE6C84A), 2 * inv), new Point(k.X - bw + 6 * inv, k.Y), new Point(k.X + bw - 6 * inv, k.Y));
            }
            else if (k.IsGarage)
            {
                var gs = _cat.GetSprite("garage", 1);
                if (gs != null)
                {
                    // Original BioDieselGarage symbol frame 1 (idle), registration point (53, 47.5).
                    dc.DrawImage(gs, new Rect(k.X - 53, k.Y - 47.5, gs.PixelWidth, gs.PixelHeight));
                }
                else
                {
                    double r = 15 * inv;
                    dc.DrawEllipse(Br(0xFF0E2A16), MakePen(Br(0xFF4FD873), 2.4 * inv), p, r, r);
                    DrawLeaf(dc, k.X, k.Y, 9 * inv, Br(0xFF6BE68A));
                }
            }
        }

        // pass 2: stop hands (under destinations so a building stays readable)
        foreach (int id in _levelHands)
        {
            if (id < 0 || id >= _level.Knots.Count) continue;
            var k = _level.Knots[id];
            bool consumed = _handConsumed[id];
            double alpha = consumed ? 0.4 : 1.0;
            dc.PushOpacity(alpha);
            dc.DrawEllipse(Br(0xCC0E1512), MakePen(Br(consumed ? 0xFF7E958A : 0xFFFFFFFF), 2.4 * inv), new Point(k.X, k.Y), 17 * inv, 17 * inv);
            Icon(dc, HandIcon, new Rect(k.X - 10 * inv, k.Y - 11 * inv, 20 * inv, 22 * inv), Br(consumed ? 0xFF9DB3A7 : 0xFFFFFFFF), 2.0 * inv * 0.05 + 1.9);
            dc.Pop();
        }

        // pass 3: destinations and boxes
        foreach (var k in _level.Knots)
        {
            if (k.IsDest)
            {
                uint rgb = Palette.CarArgb[k.DestColor] & 0x00FFFFFF;
                uint dark = Blend(rgb, 0x000000, 0.35);
                uint light = Blend(rgb, 0xFFFFFF, 0.35);
                bool claimed = _destClaimed[k.Id];
                dc.PushOpacity(claimed ? 0.55 : 1.0);
                // Original YoLevels.setLevel: a destination uses the named clip from Level{n}_Top when
                // there is one (already baked into our overlay art); BuildingColor (frame = colour + 1,
                // registration point (60, 30)) is only the fallback when no clip exists (levels 46..75).
                var bs = _topBmp == null ? _cat.GetSprite("buildcol", Math.Clamp(k.DestColor, 0, 6) + 1) : null;
                if (bs != null)
                {
                    dc.DrawImage(bs, new Rect(k.X - 60, k.Y - 30, bs.PixelWidth, bs.PixelHeight));
                }
                else
                {
                    // shadow
                    dc.DrawRoundedRectangle(Br(0x55000000), null, new Rect(k.X - 13 * inv + 2, k.Y - 11 * inv + 3, 28 * inv, 24 * inv), 6 * inv, 6 * inv);
                    // building body
                    RR(dc, new Rect(k.X - 14 * inv, k.Y - 12 * inv, 28 * inv, 24 * inv), 6 * inv, Br(0xFF000000 | rgb),
                        MakePen(Br(0xFF0F1512), 2 * inv));
                    // roof chevron
                    var roof = new StreamGeometry();
                    using (var g = roof.Open())
                    {
                        g.BeginFigure(new Point(k.X - 8 * inv, k.Y + 1 * inv), false, false);
                        g.LineTo(new Point(k.X, k.Y - 8 * inv), true, true);
                        g.LineTo(new Point(k.X + 8 * inv, k.Y + 1 * inv), true, true);
                    }
                    roof.Freeze();
                    dc.DrawGeometry(null, MakePen(Br(0xFFFFFFFF), 2.6 * inv, PenLineCap.Round, PenLineJoin.Round), roof);
                    dc.DrawRectangle(Br(0xFF000000 | dark), null, new Rect(k.X - 3.5 * inv, k.Y + 3 * inv, 7 * inv, 9 * inv));
                }
                dc.Pop();
                if (claimed)
                {
                    dc.DrawEllipse(Br(0xFF101713), MakePen(Br(0xFFFFFFFF), 2.4 * inv), new Point(k.X, k.Y), 15 * inv, 15 * inv);
                    DrawCheck(dc, k.X, k.Y, 9 * inv, Br(0xFFFFFFFF), 3.0 * inv);
                }
                _ = light;
            }
            else if (k.IsBox && _boxVisible[k.Id])
            {
                // Original BoxesAsset symbol: frame = colour + 1, registration point (17, 13).
                var bx = _cat.GetSprite("box", Math.Clamp(k.BoxColor, 0, 6) + 1);
                if (bx != null)
                {
                    dc.DrawImage(bx, new Rect(k.X - 17, k.Y - 13, bx.PixelWidth, bx.PixelHeight));
                }
                else
                {
                    uint rgb = Palette.CarArgb[k.BoxColor] & 0x00FFFFFF;
                    var r = new Rect(k.X - 11 * inv, k.Y - 11 * inv, 22 * inv, 22 * inv);
                    dc.DrawRoundedRectangle(Br(0x55000000), null, new Rect(r.X + 2, r.Y + 3, r.Width, r.Height), 5 * inv, 5 * inv);
                    RR(dc, r, 5 * inv, Br(0xFFFFD54A), MakePen(Br(0xFF1A1405), 2 * inv));
                    dc.DrawRectangle(Br(0xFF1A1405), null, new Rect(k.X - 2.2 * inv, r.Y + 1 * inv, 4.4 * inv, r.Height - 2 * inv));
                    dc.DrawRectangle(Br(0xFFFFFFFF), null, new Rect(r.X + 1 * inv, k.Y - 2.2 * inv, r.Width - 2 * inv, 4.4 * inv));
                    dc.DrawRectangle(Br(0xFF000000 | rgb), null, new Rect(k.X - 2.4 * inv, k.Y - 2.4 * inv, 4.8 * inv, 4.8 * inv));
                }
            }
        }
    }

    private void DrawLeaf(DrawingContext dc, double cx, double cy, double s, Brush b)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(cx - s, cy + s), true, true);
            g.QuadraticBezierTo(new Point(cx - s * 0.9, cy - s * 0.9), new Point(cx + s, cy - s), true, true);
            g.QuadraticBezierTo(new Point(cx + s * 0.9, cy + s * 0.9), new Point(cx - s, cy + s), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(b, null, geo);
        dc.DrawLine(MakePen(Br(0xFF0E2A16), Math.Max(0.8, s * 0.16), PenLineCap.Round), new Point(cx - s * 0.7, cy + s * 0.7), new Point(cx + s * 0.4, cy - s * 0.4));
    }

    private void DrawCheck(DrawingContext dc, double cx, double cy, double s, Brush b, double thick)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(cx - s, cy + 0.05 * s), false, false);
            g.LineTo(new Point(cx - 0.25 * s, cy + 0.7 * s), true, true);
            g.LineTo(new Point(cx + s, cy - 0.65 * s), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(null, MakePen(b, thick, PenLineCap.Round, PenLineJoin.Round), geo);
    }

    private static uint Blend(uint rgb, uint toward, double t)
    {
        uint r = (uint)(((rgb >> 16) & 0xFF) * (1 - t) + ((toward >> 16) & 0xFF) * t);
        uint g = (uint)(((rgb >> 8) & 0xFF) * (1 - t) + ((toward >> 8) & 0xFF) * t);
        uint b = (uint)((rgb & 0xFF) * (1 - t) + (toward & 0xFF) * t);
        return (r << 16) | (g << 8) | b;
    }

    // ------------------------------------------------------------------ planned routes
    private void DrawRoutes(DrawingContext dc)
    {
        double inv = 1.0 / Math.Max(0.01, _viewScale);
        foreach (var c in _cars)
        {
            if (c.IsAI || c.Poly == null || c.Route == null || c.Route.Count == 0) continue;
            bool active = c == _selectedCar;
            bool ready = c.Ready;
            uint rgb = Palette.CarArgb[c.Color] & 0x00FFFFFF;
            float width = (active ? 8f : 6f) * (float)inv;

            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                var pts = c.Poly.Pts;
                g.BeginFigure(ToScreen(pts[0]), false, false);
                for (int i = 1; i < pts.Length; i++) g.LineTo(ToScreen(pts[i]), true, true);
            }
            geo.Freeze();
            double alpha = _running ? 0.72 : ready ? 0.9 : 0.95;

            dc.PushOpacity(alpha);
            dc.DrawGeometry(null, MakePen(Br(0xE6101613), width + 4.2 * inv, PenLineCap.Round, PenLineJoin.Round), geo);
            dc.DrawGeometry(null, MakePen(Br(0xFF000000 | rgb), width, PenLineCap.Round, PenLineJoin.Round), geo);
            // bright centre line so the colour reads over any artwork
            uint light = Blend(rgb, 0xFFFFFF, active ? 0.55 : 0.32);
            dc.DrawGeometry(null, DashedPen(Br(0xFF000000 | light), Math.Max(1.4, width * 0.28), 2.2, 2.2, PenLineJoin.Round), geo);
            dc.Pop();

            // direction arrowhead at the destination end
            if (c.Poly.Pts.Length >= 2)
            {
                var e = c.Poly.Pts[^1];
                var p = c.Poly.Pts[^2];
                double ang = Math.Atan2(e.Y - p.Y, e.X - p.X);
                if (Math.Abs(e.X - p.X) + Math.Abs(e.Y - p.Y) > 0.5)
                    DrawArrowHead(dc, e, ang, 11 * inv, Br(0xE6101613), Br(0xFF000000 | rgb), 2.2 * inv);
            }
        }
    }

    private static Pen DashedPen(Brush brush, double thickness, double dash, double gap, PenLineJoin join = PenLineJoin.Miter)
    {
        var p = new Pen(brush, thickness) { DashStyle = new DashStyle(new double[] { dash, gap }, 0), LineJoin = join };
        p.StartLineCap = PenLineCap.Round;
        p.EndLineCap = PenLineCap.Round;
        return p;
    }

    private static void DrawArrowHead(DrawingContext dc, Pt tip, double ang, double size, Brush outline, Brush fill, double outThick)
    {
        Pt u = new(Math.Cos(ang), Math.Sin(ang));
        Pt n = new(-u.Y, u.X);
        var a = tip - u * size * 1.35;
        var b1 = a + n * size * 0.85;
        var b2 = a - n * size * 0.85;
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(tip.X, tip.Y), true, true);
            g.LineTo(new Point(b1.X, b1.Y), true, true);
            g.LineTo(new Point(b2.X, b2.Y), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(fill, MakePen(outline, outThick, PenLineCap.Round, PenLineJoin.Round), geo);
    }

    private void DrawGhost(DrawingContext dc)
    {
        if (!_dragging || !_ghostVisible || _selectedCar == null || _selectedCar.Route.Count == 0) return;
        var cur = _level.Knots[_selectedCar.Route[^1]];
        double inv = 1.0 / Math.Max(0.01, _viewScale);
        uint rgb = Palette.CarArgb[_selectedCar.Color] & 0x00FFFFFF;
        dc.DrawLine(DashedPen(Br(0xFF000000 | Blend(rgb, 0xFFFFFF, 0.6)), 3.2 * inv, 2, 2), new Point(cur.X, cur.Y), new Point(_ghostPoint.X, _ghostPoint.Y));
        dc.DrawEllipse(Br(0xCCFFFFFF), MakePen(Br(0xFF101613), 1.8 * inv), new Point(_ghostPoint.X, _ghostPoint.Y), 5.5 * inv, 5.5 * inv);
    }

    // ------------------------------------------------------------------ traffic lights
    private void DrawTrafficLights(DrawingContext dc)
    {
        if (_level == null || _level.TrafficLights.Count == 0) return;
        double inv = 1.0 / Math.Max(0.01, _viewScale);
        for (int i = 0; i < _level.TrafficLights.Count; i++)
        {
            var l = _level.TrafficLights[i];
            int on = i < _lightOn.Length ? _lightOn[i] : 0;
            var c = new Point(l.X, l.Y);

            // Original TrafficLightAsset: frame = lightON + 1, registration point (20.25, 32),
            // rotated by the light's rotation, with a live countdown text field (secs).
            var ls = _cat.GetSprite("light", Math.Clamp(on, 0, 2) + 1);
            if (ls != null)
            {
                DrawSprite(dc, ls, 20.25, 32, l.X, l.Y, l.Rotation);
                int secs = i < _lightCounter.Length ? Math.Max(1, (int)Math.Floor(_lightCounter[i] * 0.02) + 1) : 1;
                dc.PushTransform(new RotateTransform(l.Rotation, l.X, l.Y));
                // mask the baked "8" digit and draw the real remaining seconds at the same spot
                dc.DrawRectangle(Br(0xFF121212), null, new Rect(l.X - 4.2, l.Y - 6.8, 12.2, 13.6));
                var tf = TextFt(secs.ToString(), 11, Br(0xFF999999), FontWeights.Bold, 12, TextAlignment.Center, false, 0, true);
                dc.DrawText(tf, new Point(l.X + 1.25 - tf.Width / 2, l.Y + 0.2 - tf.Height / 2));
                dc.Pop();
                continue;
            }

            dc.PushTransform(new RotateTransform(l.Rotation, l.X, l.Y));
            double bw = 11.5 * inv, bh = 29 * inv;
            var body = new Rect(l.X - bw, l.Y - bh, bw * 2, bh * 2);
            dc.DrawRoundedRectangle(Br(0x66000000), null, new Rect(body.X + 2 * inv, body.Y + 3 * inv, body.Width, body.Height), 5 * inv, 5 * inv);
            RR(dc, body, 5 * inv, Br(0xFF151B18), MakePen(Br(0xFFE9F0EC), 1.8 * inv));
            double cy = l.Y - bh + 9 * inv;
            double step = 10.5 * inv;
            double[] rad = { 4.1 * inv, 3.8 * inv, 3.8 * inv };
            uint[][] off = { new uint[] { 0xFF3A1515 }, new uint[] { 0xFF3A3315 }, new uint[] { 0xFF143A1E } };
            for (int lamp = 0; lamp < 3; lamp++)
            {
                double y = cy + lamp * step;
                bool lit = lamp == on;
                uint col = lit ? (lamp == 0 ? 0xFFFF3B3B : lamp == 1 ? 0xFFFFC93B : 0xFF3BE06A) : off[lamp][0];
                if (lit)
                {
                    uint glow = lamp == 0 ? 0xFF3B3Bu : lamp == 1 ? 0xFFC93Bu : 0x3BE06Au;
                    dc.DrawEllipse(BrA(glow, 0.35), null, new Point(l.X, y), rad[lamp] + 4 * inv, rad[lamp] + 4 * inv);
                }
                dc.DrawEllipse(Br(col), MakePen(Br(0xFF0B0F0D), 1.2 * inv), new Point(l.X, y), rad[lamp], rad[lamp]);
            }
            dc.Pop();
        }
    }

    // ------------------------------------------------------------------ cars
    private void DrawCars(DrawingContext dc)
    {
        double inv = 1.0 / Math.Max(0.01, _viewScale);
        // lower crash layer first, then upper (bridges), finished/hidden skipped.
        // A player car without a planned route is still drawn parked at its spawn knot
        // (UpdatePose falls back to SpawnPos/SpawnHeadingDeg when Poly is null) so the
        // player can see it and drag a route from it. Only AI cars need a usable path.
        for (int layer = 0; layer <= 1; layer++)
        {
            if (layer == 1) DrawTopOverlay(dc);
            foreach (var c in _cars)
            {
                if (c.Hidden || c.CrashLayer != layer) continue;
                if (c.IsAI && (c.Poly == null || c.Route == null || c.Route.Count == 0)) continue;
                DrawCar(dc, c, inv);
            }
        }
    }

    private void DrawCar(DrawingContext dc, CarRuntime c, double inv)
    {
        double h = c.HeadingDeg * Math.PI / 180.0;
        Pt u = new(Math.Cos(h), Math.Sin(h));
        Pt n = new(-u.Y, u.X);
        double bodyLen = c.Info.Length + (c.Info.IsTruck ? c.Info.Length2 : 0);
        double hw = c.Info.Width * 0.5;
        uint rgb = Palette.CarArgb[c.Color] & 0x00FFFFFF;
        uint darker = Blend(rgb, 0x000000, 0.42);
        uint lighter = Blend(rgb, 0xFFFFFF, 0.28);

        Pt rear = c.B;
        Pt front = c.B + u * bodyLen;
        bool selected = c == _selectedCar;
        bool idle = c.Speed < 0.01 && _running && !c.Finished;
        bool braking = c.RedLight >= 0 || c.StopHandCounter > 0 || c.Dea != 0;

        // ground shadow
        DrawQuadFill(dc, rear + new Pt(2 * inv, 3 * inv), front + new Pt(2 * inv, 3 * inv), n, hw, Br(0x55000000));

        // selection halo
        if (selected && !_running)
        {
            var halo = new Rect(c.B.X - 20 * inv, c.B.Y - 20 * inv, (bodyLen + 40) * inv, (hw * 2 + 40) * inv);
            _ = halo;
            dc.DrawEllipse(Br(0x33FFFFFF), MakePen(Br(0xCCFFFFFF), 2 * inv), new Point((rear.X + front.X) / 2, (rear.Y + front.Y) / 2),
                bodyLen * 0.58 + 8 * inv, hw + 13 * inv);
        }

        // ---- original sprite frames (Car / TruckHead), vector fallback when the PNG is missing
        var carSpr = _cat.GetSprite("car", CarFrame(c));
        if (carSpr != null)
        {
            // Car symbol: registration point (35.5, 30.95) at the rear axle B, rotated to the heading.
            DrawSprite(dc, carSpr, 35.5, 30.95, c.B.X, c.B.Y, c.HeadingDeg);
            if (c.Info.IsTruck)
            {
                // TruckHead cab: frames 33..40 of the Car symbol map to TruckHead frames 1..8,
                // placed at the front axle A and turned toward A1.
                int hf = Math.Clamp(CarFrame(c) - 32, 1, 8);
                var headSpr = _cat.GetSprite("truck", hf);
                double hx = c.A1.X - c.A.X, hy = c.A1.Y - c.A.Y;
                double hdeg = Math.Abs(hx) + Math.Abs(hy) > 1e-6 ? Math.Atan2(hy, hx) * 180.0 / Math.PI : c.HeadingDeg;
                DrawSprite(dc, headSpr, 22.5, 30.95, c.A.X, c.A.Y, hdeg);
            }
            DrawCarExtras(dc, c, inv, u, n, rear, front, bodyLen, hw, selected, idle, braking);
            return;
        }

        // wheels
        var wheelPen = MakePen(Br(0xFF0B0F0D), 4.2 * inv, PenLineCap.Round);
        foreach (double t in new[] { 0.18, 0.74 })
        {
            Pt wp = rear + u * (bodyLen * t);
            dc.DrawLine(wheelPen, ToScreen(wp + n * (hw + 0.5 * inv)), ToScreen(wp - n * (hw + 0.5 * inv)));
        }
        if (c.Info.IsTruck)
        {
            Pt wp = rear + u * (bodyLen * 0.5);
            dc.DrawLine(wheelPen, ToScreen(wp + n * (hw + 0.5 * inv)), ToScreen(wp - n * (hw + 0.5 * inv)));
            Pt wp2 = rear + u * (bodyLen * 0.86);
            dc.DrawLine(wheelPen, ToScreen(wp2 + n * (hw + 0.5 * inv)), ToScreen(wp2 - n * (hw + 0.5 * inv)));
        }

        if (c.Info.IsTruck)
        {
            // trailer
            Pt tr0 = rear;
            Pt tr1 = rear + u * (bodyLen * 0.68);
            DrawQuad(dc, tr0, tr1, n, hw, Br(0xFF000000 | darker), MakePen(Br(0xFF0B0F0D), 1.6 * inv), inv);
            // cab
            Pt cb0 = rear + u * (bodyLen * 0.72);
            Pt cb1 = front;
            DrawQuad(dc, cb0, cb1, n, hw * 0.96, Br(0xFF000000 | rgb), MakePen(Br(0xFF0B0F0D), 1.6 * inv), inv);
            // windscreen
            Pt w0 = rear + u * (bodyLen * 0.84);
            Pt w1 = rear + u * (bodyLen * 0.93);
            dc.DrawLine(MakePen(Br(0xCC16201C), hw * 1.55 * inv), ToScreen(w0), ToScreen(w1));
            // trailer ribs
            for (double t = 0.08; t < 0.62; t += 0.13)
            {
                Pt rp = rear + u * (bodyLen * t);
                dc.DrawLine(MakePen(Br(0x55101613), 1.5 * inv), ToScreen(rp + n * (hw * 0.75)), ToScreen(rp - n * (hw * 0.75)));
            }
        }
        else
        {
            // body (rounded look via two overlapping quads)
            DrawQuad(dc, rear, rear + u * bodyLen * 0.78, n, hw, Br(0xFF000000 | rgb), MakePen(Br(0xFF0B0F0D), 1.6 * inv), inv);
            // bonnet/nose
            DrawQuad(dc, rear + u * bodyLen * 0.74, front, n, hw * 0.86, Br(0xFF000000 | lighter), MakePen(Br(0xFF0B0F0D), 1.6 * inv), inv);
            // roof
            Pt rf0 = rear + u * (bodyLen * 0.26);
            Pt rf1 = rear + u * (bodyLen * 0.62);
            DrawQuadFill(dc, rf0, rf1, n, hw * 0.74, Br(0x33000000));
            // windscreen
            Pt w0 = rear + u * (bodyLen * 0.62);
            Pt w1 = rear + u * (bodyLen * 0.76);
            dc.DrawLine(MakePen(Br(0xDD18221E), hw * 1.42 * inv), ToScreen(w0), ToScreen(w1));
            // rear window
            Pt rw0 = rear + u * (bodyLen * 0.14);
            Pt rw1 = rear + u * (bodyLen * 0.24);
            dc.DrawLine(MakePen(Br(0xBB18221E), hw * 1.3 * inv), ToScreen(rw0), ToScreen(rw1));
        }

        // headlights
        dc.DrawEllipse(Br(0xFFFFF3B8), null, ToScreen(front - u * 2.5 * inv + n * (hw * 0.55)), 2.1 * inv, 2.1 * inv);
        dc.DrawEllipse(Br(0xFFFFF3B8), null, ToScreen(front - u * 2.5 * inv - n * (hw * 0.55)), 2.1 * inv, 2.1 * inv);

        // tail lights (bright while braking / stopped)
        uint tail = braking || idle ? 0xFFFF3B3B : 0xBB7A1A1A;
        dc.DrawEllipse(Br(tail), null, ToScreen(rear + u * 1.2 * inv + n * (hw * 0.58)), 2.0 * inv, 2.0 * inv);
        dc.DrawEllipse(Br(tail), null, ToScreen(rear + u * 1.2 * inv - n * (hw * 0.58)), 2.0 * inv, 2.0 * inv);

        DrawCarExtras(dc, c, inv, u, n, rear, front, bodyLen, hw, selected, idle, braking);
    }

    /// <summary>Port overlays drawn on top of a car sprite: the stop-hand / red-light ring and
    /// the planning name tag.</summary>
    private void DrawCarExtras(DrawingContext dc, CarRuntime c, double inv, Pt u, Pt n, Pt rear, Pt front,
        double bodyLen, double hw, bool selected, bool idle, bool braking)
    {
        _ = u; _ = n; _ = idle; _ = braking;

        // stop-hand / red-light halo around the car that is being held
        if ((c.StopHandCounter > 0 || c.RedLight >= 0) && _running && !c.Finished)
        {
            Pt mid = rear + u * (bodyLen * 0.5);
            dc.DrawEllipse(null, MakePen(Br(c.StopHandCounter > 0 ? 0xFFFFFFFF : 0xFFFF5555), 2.2 * inv), ToScreen(mid),
                bodyLen * 0.62 + 4 * inv, hw + 8 * inv);
        }

        // little name tag above a waiting player car (planning mode only)
        if (!_running && !c.IsAI && !_resultShown && (c == _hoverCar || selected) && c.Route != null && c.Route.Count > 1)
        {
            var ft = TextFt(c.Ready ? "Ready · drag to redraw" : "Drag to its " + Palette.ColorNames[c.Color].ToLowerInvariant() + " building", 11.5 * inv,
                Br(0xFFFFFFFF), FontWeights.Bold);
            double tw = ft.Width + 14 * inv;
            var tag = new Rect((rear.X + front.X) / 2 - tw / 2, rear.Y - (selected ? 66 : 34) * inv, tw, 20 * inv);
            RR(dc, tag, 6 * inv, Br(0xE6101613), MakePen(Br(c.Ready ? 0xFF4FD873 : 0xFFFFD54A), 1.2 * inv));
            dc.DrawText(ft, new Point(tag.X + 7 * inv, tag.Y + 2.5 * inv));
        }
    }

    private static void DrawQuadFill(DrawingContext dc, Pt a, Pt b, Pt n, double hw, Brush fill)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open()) AddQuad(g, a, b, n, hw);
        geo.Freeze();
        dc.DrawGeometry(fill, null, geo);
    }

    private static void DrawQuad(DrawingContext dc, Pt a, Pt b, Pt n, double hw, Brush fill, Pen pen, double inv)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open()) AddQuad(g, a, b, n, hw);
        geo.Freeze();
        dc.DrawGeometry(fill, pen, geo);
    }
}
