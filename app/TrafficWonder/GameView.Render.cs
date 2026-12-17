using System.Windows;
using System.Windows.Media;

namespace TrafficWonder;

// ---------------------------------------------------------------------------
// Rendering entry point + shell screens (menu, level select, help, fatal error).
// The in-level canvas lives in GameView.RenderGame.cs.
// ---------------------------------------------------------------------------
public partial class GameView
{
    protected override void OnRender(DrawingContext dc)
    {
        _hitsRegisteredForThisFrame = true;
        _hits.Clear();

        if (_fatal)
        {
            RenderFatal(dc);
            return;
        }

        switch (_screen)
        {
            case Screen.Menu:
                RenderMenu(dc);
                break;
            case Screen.Levels:
                RenderLevelSelect(dc);
                break;
            case Screen.Game:
                RenderGame(dc);
                break;
        }

        if (_helpOpen) RenderHelp(dc);
    }

    private void RenderFatal(DrawingContext dc)
    {
        dc.DrawRectangle(VerticalGradient(0xFF121916, 0xFF0A0E0C), null, new Rect(0, 0, W, H));
        Text(dc, "Traffic Wonder could not start", 60, 220, 34, 0xFFF2F5F0, FontWeights.Bold);
        var ft = TextFt(_fatalMsg ?? "Unknown error", 17, Br(0xFFB9C9C0), FontWeights.Normal,
            W - 120, TextAlignment.Left, wrap: true);
        dc.DrawText(ft, new Point(60, 284));
        Text(dc, "Re-run build.ps1 in the project folder, or copy the game's data folder next to the app.",
            60, 420, 15, 0xFF7E958A, FontWeights.Normal, W - 120, wrap: true);
    }

    // ------------------------------------------------------------------ helpers shared by screens
    private static readonly Geometry HandIcon = Geometry.Parse(
        "M 3,13 L 3,8 A 2,2 0 0 1 7,8 L 7,10 M 7,10 L 7,5 A 2,2 0 0 1 11,5 L 11,10 " +
        "M 11,10 L 11,6.5 A 2,2 0 0 1 15,6.5 L 15,11 " +
        "M 15,11 L 15,9 A 1.8,1.8 0 0 1 18.6,9 L 18.6,15 C 18.6,19.5 15.6,21.5 11.5,21.5 C 7.5,21.5 5.5,19 3,14");

    private static readonly Geometry FuelIcon = Geometry.Parse(
        "M 4,20 L 4,4 L 12,4 L 12,20 Z M 4,20 L 2.5,20 M 12,20 L 13.5,20 M 6,8 L 10,8 L 10,11 L 6,11 Z " +
        "M 12,8 L 15,8 L 16.5,10 L 16.5,16 A 1.3,1.3 0 1 1 13.9,16 L 13.9,11.5 L 12,10.5");

    private static readonly Geometry StarIcon = Geometry.Parse(
        "M 10,2 L 12.4,7.2 L 18,7.8 L 13.8,11.6 L 15,17.2 L 10,14.4 L 5,17.2 L 6.2,11.6 L 2,7.8 L 7.6,7.2 Z");

    private static readonly Geometry BoxIcon = Geometry.Parse(
        "M 3,7 L 12,3 L 21,7 L 21,17 L 12,21 L 3,17 Z M 3,7 L 12,11 L 21,7 M 12,11 L 12,21 M 7.5,5 L 16.5,9");

    private static readonly Geometry PlayIcon = Geometry.Parse("M 5,3 L 20,11 L 5,19 Z");

    private static readonly Geometry LockBody = Geometry.Parse("M 3,10 L 3,7 A 5,5 0 0 1 13,7 L 13,10 M 1,10 L 15,10 L 15,21 L 1,21 Z");

    // navy "pill" palette taken from the video's HUD / CHALLENGES panels
    private const uint NavTop = 0xF2161D42;
    private const uint NavBot = 0xF2080C22;
    private const uint NavLine = 0xD8E6EAFF;
    private const uint CyanHi = 0xFF35C2FF;

    private void Icon(DrawingContext dc, Geometry geo, Rect r, Brush brush, double stroke = 1.7)
    {
        double scale = Math.Min(r.Width / geo.Bounds.Width, r.Height / geo.Bounds.Height);
        double ox = r.X + (r.Width - geo.Bounds.Width * scale) / 2 - geo.Bounds.X * scale;
        double oy = r.Y + (r.Height - geo.Bounds.Height * scale) / 2 - geo.Bounds.Y * scale;
        var g = new TransformGroup();
        g.Children.Add(new ScaleTransform(scale, scale));
        g.Children.Add(new TranslateTransform(ox, oy));
        dc.PushTransform(g);
        var pen = MakePen(brush, stroke / scale, PenLineCap.Round, PenLineJoin.Round);
        dc.DrawGeometry(null, pen, geo);
        dc.Pop();
    }

    private static Color ColorOf(uint argb) =>
        Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    /// <summary>The original's rounded navy segment with a bright lavender-white outline.</summary>
    private void NavyPill(DrawingContext dc, Rect r, double radius = 13, double thick = 2.0, bool glow = false)
    {
        if (glow)
            dc.DrawRoundedRectangle(BrA(0xFF7FDBFF, 0.35), null, new Rect(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6), radius + 3, radius + 3);
        dc.DrawRoundedRectangle(BrA(0x000000, 0.38), null, new Rect(r.X + 1, r.Y + 3, r.Width, r.Height), radius, radius);
        dc.DrawRoundedRectangle(VerticalGradient(NavTop, NavBot), MakePen(Br(NavLine), thick), r, radius, radius);
    }

    /// <summary>Gold medal with green ribbons (top-right counters, level cards, result card).</summary>
    private void MedalRibbon(DrawingContext dc, Point c, double r, bool earned = true)
    {
        uint ribFront = earned ? 0xFF4ED86E : 0xFF6B7A90;
        uint ribBack = earned ? 0xFF2FA84A : 0xFF55627A;
        uint disc = earned ? 0xFFFFE15C : 0xFF8A97A8;
        uint rim = earned ? 0xFFFFF3A8 : 0xFFAEB9C8;
        var ribPen = MakePen(Br(earned ? 0xFF1E6B33 : 0xFF3A4558), Math.Max(0.8, r * 0.08));

        var g1 = new StreamGeometry();
        using (var g = g1.Open())
        {
            g.BeginFigure(new Point(c.X - r * 0.55, c.Y + r * 0.15), true, true);
            g.LineTo(new Point(c.X - r * 1.0, c.Y + r * 1.8), true, true);
            g.LineTo(new Point(c.X - r * 0.35, c.Y + r * 1.35), true, true);
            g.LineTo(new Point(c.X - r * 0.05, c.Y + r * 0.45), true, true);
        }
        g1.Freeze();
        dc.DrawGeometry(Br(ribBack), ribPen, g1);

        var g2 = new StreamGeometry();
        using (var g = g2.Open())
        {
            g.BeginFigure(new Point(c.X + r * 0.55, c.Y + r * 0.15), true, true);
            g.LineTo(new Point(c.X + r * 1.0, c.Y + r * 1.8), true, true);
            g.LineTo(new Point(c.X + r * 0.35, c.Y + r * 1.35), true, true);
            g.LineTo(new Point(c.X + r * 0.05, c.Y + r * 0.45), true, true);
        }
        g2.Freeze();
        dc.DrawGeometry(Br(ribFront), ribPen, g2);

        dc.DrawEllipse(Br(disc), MakePen(Br(rim), Math.Max(1.0, r * 0.12)), c, r, r);
        dc.DrawEllipse(null, MakePen(Br(earned ? 0xFFE0A81E : 0xFF73808F), Math.Max(1.0, r * 0.12)), c, r * 0.58, r * 0.58);
        dc.DrawEllipse(BrA(0xFFFFFFFF, 0.55), null, new Point(c.X - r * 0.34, c.Y - r * 0.36), r * 0.2, r * 0.2);
    }

    /// <summary>Opens a circular arrow (reset / rewind glyph) drawn as an arc polyline with an arrow head.</summary>
    private void ArcArrow(DrawingContext dc, Point c, double r, double a0Deg, double a1Deg, uint argb, double thick, double head = 4.6)
    {
        int steps = 16;
        var pts = new List<Point>();
        for (int i = 0; i <= steps; i++)
        {
            double a = (a0Deg + (a1Deg - a0Deg) * i / steps) * Math.PI / 180.0;
            pts.Add(new Point(c.X + Math.Cos(a) * r, c.Y + Math.Sin(a) * r));
        }
        var pen = MakePen(Br(argb), thick, PenLineCap.Round, PenLineJoin.Round);
        for (int i = 1; i < pts.Count; i++) dc.DrawLine(pen, pts[i - 1], pts[i]);
        // arrow head at the end point, along the tangent
        Point e = pts[^1], p = pts[^2];
        double ang = Math.Atan2(e.Y - p.Y, e.X - p.X);
        double dir = Math.Sign(a1Deg - a0Deg);
        double nx = -Math.Sin(ang) * dir, ny = Math.Cos(ang) * dir;
        double tx = Math.Cos(ang), ty = Math.Sin(ang);
        var g = new StreamGeometry();
        using (var gc = g.Open())
        {
            gc.BeginFigure(new Point(e.X + tx * head * 0.5, e.Y + ty * head * 0.5), true, true);
            gc.LineTo(new Point(e.X - tx * head * 0.6 + nx * head, e.Y - ty * head * 0.6 + ny * head), true, true);
            gc.LineTo(new Point(e.X - tx * head * 0.6 - nx * head, e.Y - ty * head * 0.6 - ny * head), true, true);
        }
        g.Freeze();
        dc.DrawGeometry(Br(argb), null, g);
    }

    // ------------------------------------------------------------------ main menu (original MainMenuAsset, symbol 950)
    // menu_panel.png is the 1852x1016 frame cropped to (466,170)-(892,712); the panel itself sits at
    // (482,189)-(874,695) in the asset. We map the panel centre (678,442) onto the canvas at (583,396)
    // with scale 0.85, which matches the proportions in the TalkAndroid video (~29% of screen width).
    private const double MenuArtScale = 0.85;
    private const double MenuPanelCropX = 466, MenuPanelCropY = 170, MenuPanelCropW = 427, MenuPanelCropH = 542;
    private const double MenuAnchorX = 678, MenuAnchorY = 442;
    private const double MenuScreenX = 583, MenuScreenY = 396;

    private static Point MenuArtPoint(double ax, double ay) =>
        new(MenuScreenX + (ax - MenuAnchorX) * MenuArtScale, MenuScreenY + (ay - MenuAnchorY) * MenuArtScale);

    private static Rect MenuArtRect(double x0, double y0, double x1, double y1) =>
        new(MenuArtPoint(x0, y0), MenuArtPoint(x1, y1));

    private void RenderMenu(DrawingContext dc)
    {
        dc.DrawRectangle(Br(0xFF101613), null, new Rect(0, 0, W, H));
        if (_menuBg != null)
            dc.DrawImage(_menuBg, new Rect(0, 0, W, H));
        else
            dc.DrawRectangle(VerticalGradient(0xFF22355F, 0xFF0E172E), null, new Rect(0, 0, W, H));

        // The original menu-map traffic keeps driving over the city artwork.
        dc.PushTransform(new TranslateTransform(_menuOffX, _menuOffY));
        dc.PushTransform(new ScaleTransform(_menuScale, _menuScale));
        foreach (var c in _menuCars)
        {
            if (c.BasePoly == null) continue;
            DrawMenuCar(dc, c);
        }
        dc.Pop();
        dc.Pop();

        // Twitter / Facebook icons, top-right: clickable, opening the original pages
        var socialR = new Rect(W - 24 - 107, 16, 107, 60);
        if (_menuSocialArt != null)
            dc.DrawImage(_menuSocialArt, socialR);
        if (_menuOverlay == 0)
        {
            var twR = new Rect(socialR.X, socialR.Y, socialR.Width / 2, socialR.Height);
            var fbR = new Rect(socialR.X + socialR.Width / 2, socialR.Y, socialR.Width / 2, socialR.Height);
            RegisterHit("menu_twitter", twR);
            RegisterHit("menu_facebook", fbR);
            if (_hoverId == "menu_twitter" || _hoverId == "menu_facebook")
            {
                var hr = _hoverId == "menu_twitter" ? twR : fbR;
                RR(dc, hr, 10, Br(0x26FFFFFF), MakePen(Br(0xFFFFE27A), 2.2));
            }
        }

        // EXIT button, bottom-right (original exit_btn)
        var exitR = new Rect(W - 20 - 135, H - 14 - 67, 135, 67);
        if (_menuExitArt != null)
        {
            dc.DrawImage(_menuExitArt, exitR);
            if (_menuOverlay == 0)
            {
                RegisterHit("menu_exit", exitR);
                if (_hoverId == "menu_exit")
                {
                    RR(dc, exitR, 12, Br(0x2EFFFFFF));
                    RR(dc, exitR, 12, null, MakePen(Br(0xFFFFE27A), 2.4));
                }
            }
        }

        // copyright + keyboard hints, bottom-left
        Text(dc, "© 2012 Yoambulante.com", 20, H - 34, 13, 0xE6FFFFFF, FontWeights.Bold);
        Text(dc, "H  help   ·   M  mute   ·   Enter  play", 20, H - 58, 12, 0xCCDCE6FF, FontWeights.Normal);

        if (_menuOverlay == 1) { RenderRecordsOverlay(dc); return; }
        if (_menuOverlay == 2) { RenderSettingsOverlay(dc); return; }

        // main panel: logo + SINGLE PLAYER / LEADERBOARD / HELP & INFO / SETTINGS
        var panelR = MenuArtRect(MenuPanelCropX, MenuPanelCropY, MenuPanelCropX + MenuPanelCropW, MenuPanelCropY + MenuPanelCropH);
        if (_menuPanelArt != null) dc.DrawImage(_menuPanelArt, panelR);
        else DrawMenuPanelFallback(dc, panelR);

        // hit areas (asset coordinates of the four button plates, x 503..853)
        var b0 = MenuArtRect(500, 392, 858, 454);
        var b1 = MenuArtRect(500, 461, 858, 522);
        var b2 = MenuArtRect(500, 530, 858, 591);
        var b3 = MenuArtRect(500, 599, 858, 660);
        MenuArtButton(dc, "menu_single", b0, "SINGLE PLAYER", true);
        MenuArtButton(dc, "menu_leader", b1, "LEADERBOARD", false);
        MenuArtButton(dc, "menu_helpinfo", b2, "HELP & INFO", false);
        MenuArtButton(dc, "menu_settings", b3, "SETTINGS", false);
    }

    private void MenuArtButton(DrawingContext dc, string id, Rect r, string fallbackLabel, bool primary)
    {
        bool hover = _hoverId == id;
        if (_menuPanelArt == null)
        {
            RR(dc, r, 9, Br(hover ? 0xFF2B4A7A : primary ? 0xFF1E5E8C : 0xFF1A2740), MakePen(Br(0xFF9FB4F0), 1.6));
            var ft = TextFt(fallbackLabel, 17, Br(0xFFFFFFFF), FontWeights.Bold, r.Width, TextAlignment.Center);
            dc.DrawText(ft, new Point(r.X, r.Y + (r.Height - ft.Height) / 2 - 1));
        }
        else if (hover)
        {
            RR(dc, r, 9, Br(0x2EFFFFFF));
            RR(dc, r, 9, null, MakePen(Br(primary ? 0xFFFFE27A : 0xFFDCE6FF), 2.4));
        }
        RegisterHit(id, r);
    }

    private void DrawMenuPanelFallback(DrawingContext dc, Rect panelR)
    {
        RR(dc, panelR, 16, Br(0xE61A2A3E), MakePen(Br(0xFF9FB4F0), 2));
        var logoTf = TextFt("TRAFFIC WONDER", 34, Br(0xFFFFD54A), FontWeights.Black, panelR.Width - 30, TextAlignment.Center, title: true);
        dc.DrawText(logoTf, new Point(panelR.X + 15, panelR.Y + 70));
    }

    // ------------------------------------------------------------------ menu overlay: records (port equivalent of LEADERBOARD)
    private void RenderRecordsOverlay(DrawingContext dc)
    {
        dc.DrawRectangle(Br(0x80081028), null, new Rect(0, 0, W, H));
        var panel = new Rect(196, 52, W - 392, H - 104);
        DrawGlassPanel(dc, panel, "RECORDS");
        NavySquareButton(dc, "overlay_back", new Rect(panel.X + 14, panel.Y + 12, 56, 38), "«");

        int total = _cat.Levels.Count;
        int cleared = 0, medals = 0;
        long overall = 0;
        for (int i = 0; i < total; i++)
        {
            var r = Store.Data.RecOrNull(i);
            if (r == null || !r.Finished) continue;
            cleared++;
            overall += Math.Max(0, r.BestScore);
            if (r.BestScore >= _cat.Levels[i].MinMedalScore) medals++;
        }

        double cx = panel.X + 24, cw = panel.Width - 48;
        double y = panel.Y + 78;

        var p1 = new Rect(cx, y, cw, 40);
        NavyPill(dc, p1, 11, 1.8);
        Text(dc, "overall score :", p1.X + 18, p1.Y + 9, 15.5, 0xFFDCE6FF, FontWeights.Bold);
        var ovf = TextFt(overall.ToString("N0"), 20, Br(0xFFFFFFFF), FontWeights.Bold, 260, TextAlignment.Right);
        dc.DrawText(ovf, new Point(p1.Right - 278, p1.Y + 6));
        y += 48;

        double half = (cw - 12) / 2;
        var p2 = new Rect(cx, y, half, 38);
        NavyPill(dc, p2, 11, 1.8);
        Text(dc, "levels cleared :", p2.X + 16, p2.Y + 9, 14, 0xFFDCE6FF, FontWeights.Bold);
        Text(dc, $"{cleared} / {total}", p2.X, p2.Y + 8, 17, 0xFFFFFFFF, FontWeights.Bold, p2.Width - 16, TextAlignment.Right);

        var p3 = new Rect(cx + half + 12, y, half, 38);
        NavyPill(dc, p3, 11, 1.8);
        Text(dc, "medals :", p3.X + 16, p3.Y + 9, 14, 0xFFDCE6FF, FontWeights.Bold);
        Text(dc, $"{medals} / {total}", p3.X, p3.Y + 8, 17, 0xFFFFE066, FontWeights.Bold, p3.Width - 16, TextAlignment.Right);
        y += 48;

        // best scores list, 2 columns x 7 rows
        int per = RecordsPerPage;
        int pages = RecordsPageCount;
        _recordsPage = Math.Clamp(_recordsPage, 0, pages - 1);
        int first = _recordsPage * per;
        double colW = (cw - 14) / 2;
        double rowH = 46;
        const double rowGap = 6;
        for (int slot = 0; slot < per; slot++)
        {
            int n = first + slot;
            if (n >= total) break;
            int col = slot / 7, row = slot % 7;
            var r = new Rect(cx + col * (colW + 14), y + row * rowH, colW, rowH - rowGap);
            var lv = _cat.Levels[n];
            var rec = Store.Data.RecOrNull(n);
            bool finished = rec != null && rec.Finished;
            bool medal = finished && rec.BestScore >= lv.MinMedalScore;

            dc.DrawRoundedRectangle(VerticalGradient(finished ? 0xF2161D42u : 0xB30C1230u, finished ? 0xF2080C22u : 0xB3060A1Au),
                MakePen(Br(finished ? NavLine : 0x668F9CD0), 1.4), r, 10, 10);

            Text(dc, "#" + (n + 1).ToString("00"), r.X + 12, r.Y + 9, 15, finished ? 0xFFFFFFFF : 0xFF93A2CE, FontWeights.Bold);
            string title = lv.Name ?? ("Level " + (n + 1));
            int dash = title.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0) title = title[(dash + 3)..];
            Text(dc, title, r.X + 52, r.Y + 11, 12.5, finished ? 0xFFDCE6FF : 0xFF7F8DB8, FontWeights.Normal, r.Width - 150, TextAlignment.Left, maxLines: 1);
            if (finished)
            {
                var sf = TextFt(rec.BestScore.ToString("N0"), 15, Br(medal ? 0xFFFFE066 : 0xFFFFFFFF), FontWeights.Bold, 80, TextAlignment.Right);
                dc.DrawText(sf, new Point(r.Right - 92, r.Y + 9));
                if (medal) MedalRibbon(dc, new Point(r.Right - 18, r.Y + 15), 8, true);
            }
            else
            {
                var sf = TextFt("—", 15, Br(0xFF7F8DB8), FontWeights.Bold, 30, TextAlignment.Right);
                dc.DrawText(sf, new Point(r.Right - 42, r.Y + 9));
            }
        }

        double py = panel.Bottom - 60;
        NavySquareButton(dc, "records_prev", new Rect(cx, py, 58, 40), "«", _recordsPage > 0);
        NavySquareButton(dc, "records_next", new Rect(panel.Right - 24 - 58, py, 58, 40), "»", _recordsPage < pages - 1);
        var pf = TextFt($"{first + 1} to {Math.Min(first + per, total)}", 16, Br(0xFFFFFFFF), FontWeights.Bold, 240, TextAlignment.Center);
        dc.DrawText(pf, new Point(panel.X + (panel.Width - 240) / 2, py + 9));
    }

    // ------------------------------------------------------------------ menu overlay: settings
    private void RenderSettingsOverlay(DrawingContext dc)
    {
        dc.DrawRectangle(Br(0x80081028), null, new Rect(0, 0, W, H));
        var panel = new Rect((W - 640) / 2, 76, 640, H - 152);
        DrawGlassPanel(dc, panel, "SETTINGS");
        NavySquareButton(dc, "overlay_back", new Rect(panel.X + 14, panel.Y + 12, 56, 38), "«");

        double cx = panel.X + 26, cw = panel.Width - 52;
        double y = panel.Y + 80;
        // Original YoMainMenu settings: master / sounds / music volume bars (0..100, stepped 25 here)
        // and the autoplay / show-routes switches.
        VolumeRow(dc, "settings_master", new Rect(cx, y, cw, 44), "master volume", Store.Data.MasterVolume); y += 50;
        VolumeRow(dc, "settings_sfx", new Rect(cx, y, cw, 44), "sounds volume", Store.Data.SfxVolume); y += 50;
        VolumeRow(dc, "settings_music", new Rect(cx, y, cw, 44), "music volume", Store.Data.MusicVolume); y += 58;
        ToggleRow(dc, "settings_sound", new Rect(cx, y, cw, 44), "master sound :", !Store.Data.Muted); y += 52;
        ToggleRow(dc, "settings_hints", new Rect(cx, y, cw, 44), "tutorial hints :", Store.Data.ShowHints); y += 52;
        ToggleRow(dc, "settings_autoplay", new Rect(cx, y, cw, 44), "autoplay :", Store.Data.ShowAutoplay); y += 52;
        ToggleRow(dc, "settings_routes", new Rect(cx, y, cw, 44), "show routes :", Store.Data.ShowRoutes); y += 52;

        var note = TextFt("Speed (x1 / x2 / x4), stop hands, rewind and reset live on the in-game bar.",
            12.5, Br(0xFF1C3350), FontWeights.Normal, cw, TextAlignment.Center, wrap: true);
        dc.DrawText(note, new Point(cx, Math.Min(y + 2, panel.Bottom - 40)));
    }

    private void VolumeRow(DrawingContext dc, string id, Rect r, string label, double value)
    {
        bool hover = _hoverId != null && _hoverId.StartsWith(id, StringComparison.Ordinal);
        NavyPill(dc, r, 12, 2.0, hover);
        if (hover) RR(dc, new Rect(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), 10, Br(0x22FFFFFF));
        Text(dc, label, r.X + 16, r.Y + 10, 15, 0xFFDCE6FF, FontWeights.Bold);
        double barX = r.X + 190, barW = r.Width - 190 - 78;
        var track = new Rect(barX, r.Y + r.Height / 2 - 7, barW, 14);
        RR(dc, track, 7, Br(0xFF0E1830), MakePen(Br(0xFF8F9CD0), 1.4));
        int step = (int)Math.Round(Math.Clamp(value, 0, 1) * 4);
        double fill = barW * (step / 4.0);
        if (fill > 2) RR(dc, new Rect(barX + 2, track.Y + 2, Math.Max(0, fill - 4), track.Height - 4), 5, Br(0xFF42B9F0));
        var vf = TextFt($"{step * 25}%", 14, Br(0xFFFFE066), FontWeights.Bold, 60, TextAlignment.Right);
        dc.DrawText(vf, new Point(barX + barW + 8, r.Y + 12));
        // five click zones (0%, 25%, 50%, 75%, 100%); the active zone is highlighted
        double zoneW = barW / 5.0;
        for (int z = 0; z < 5; z++)
        {
            var zr = new Rect(barX + z * zoneW, r.Y + 4, zoneW, r.Height - 8);
            if (z == step)
                RR(dc, new Rect(barX + z * zoneW + 2, track.Y - 5, zoneW - 4, track.Height + 10), 5, null, MakePen(Br(0xFFFFE27A), 2));
            RegisterHit(id + ":" + z, zr);
        }
    }

    private void ToggleRow(DrawingContext dc, string id, Rect r, string label, bool on)
    {
        bool hover = _hoverId == id;
        NavyPill(dc, r, 12, 2.0, hover);
        if (hover) RR(dc, new Rect(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), 10, Br(0x22FFFFFF));
        Text(dc, label, r.X + 18, r.Y + 13, 16, 0xFFDCE6FF, FontWeights.Bold);
        var pill = new Rect(r.Right - 104, r.Y + 8, 88, r.Height - 16);
        RR(dc, pill, 10, Br(on ? 0xFF2E9E52 : 0xFF3A4568), MakePen(Br(on ? 0xFF8DF0A8 : 0xFF8F9CD0), 1.6));
        var tf = TextFt(on ? "on" : "off", 16, Br(0xFFFFFFFF), FontWeights.Bold, pill.Width, TextAlignment.Center);
        dc.DrawText(tf, new Point(pill.X, pill.Y + (pill.Height - tf.Height) / 2));
        RegisterHit(id, r);
    }

    /// <summary>Frosted light panel with a dark header band, as used by CHALLENGES / LEADERBOARD / SETTINGS in the original.</summary>
    private void DrawGlassPanel(DrawingContext dc, Rect panel, string title)
    {
        ShadowRR(dc, panel, 20, 8, 0.45);
        dc.DrawRoundedRectangle(VerticalGradient(0xF2EAF6F8, 0xF2B9DDE6), MakePen(Br(0xFFFFFFFF), 3), panel, 20, 20);
        dc.DrawRoundedRectangle(null, MakePen(Br(0x5560AECC), 1.4), new Rect(panel.X + 5, panel.Y + 5, panel.Width - 10, panel.Height - 10), 16, 16);
        dc.PushClip(new RectangleGeometry(panel, 20, 20));
        dc.DrawRectangle(VerticalGradient(0xFF2A5068, 0xFF16303F), null, new Rect(panel.X, panel.Y, panel.Width, 62));
        FillRect(dc, panel.X, panel.Y + 60, panel.Width, 2, 0x55FFFFFF);
        dc.Pop();
        var tf = TextFt(title, 27, Br(0xFFFFFFFF), FontWeights.Black, panel.Width, TextAlignment.Center, title: true);
        dc.DrawText(TextFt(title, 27, Br(0xB3000000), FontWeights.Black, panel.Width, TextAlignment.Center, title: true), new Point(panel.X + 2, panel.Y + 16));
        dc.DrawText(tf, new Point(panel.X, panel.Y + 14));
    }

    private void NavySquareButton(DrawingContext dc, string id, Rect r, string label, bool enabled = true)
    {
        bool hover = enabled && _hoverId == id;
        if (hover)
            dc.DrawRoundedRectangle(BrA(0xFF7FDBFF, 0.35), null, new Rect(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6), 14, 14);
        NavyPill(dc, r, 11, 2.0);
        if (hover) RR(dc, new Rect(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), 9, Br(0x2EFFFFFF));
        var tf = TextFt(label, label.Length > 1 ? 16 : 22, Br(enabled ? 0xFFFFFFFF : 0xFF6B79A8), FontWeights.Bold, r.Width, TextAlignment.Center);
        dc.DrawText(tf, new Point(r.X, r.Y + (r.Height - tf.Height) / 2 - 1));
        if (enabled) RegisterHit(id, r);
    }

    private void DrawMenuCar(DrawingContext dc, CarRuntime c)
    {
        double h = c.HeadingDeg * Math.PI / 180.0;
        var u = new Pt(Math.Cos(h), Math.Sin(h));
        var n = new Pt(-u.Y, u.X);
        double bodyLen = c.Info.Length + (c.Info.IsTruck ? c.Info.Length2 : 0);
        double hw = c.Info.Width * 0.5;
        uint rgb = Palette.CarArgb[c.Color] & 0x00FFFFFF;

        Pt rear = c.B;
        Pt front = c.B + u * bodyLen;
        Pt mid = c.B + u * (bodyLen * 0.5);

        // shadow
        var shadow = new StreamGeometry();
        using (var g = shadow.Open())
        {
            AddQuad(g, rear + new Pt(2, 3), front + new Pt(2, 3), n, hw);
        }
        shadow.Freeze();
        dc.DrawGeometry(Br(0x55000000), null, shadow);

        // body
        var body = new StreamGeometry();
        using (var g = body.Open())
        {
            AddQuad(g, rear, front, n, hw);
        }
        body.Freeze();
        dc.DrawGeometry(Br(0xFF000000 | rgb), MakePen(Br(0xFF101410), 1.2), body);

        // windscreen + roof highlight
        if (c.Info.IsTruck)
        {
            Pt cab0 = c.B + u * (bodyLen - 18);
            Pt cab1 = c.B + u * (bodyLen - 2);
            dc.DrawLine(MakePen(Br(0xCC101010), 2), ToScreen(cab0 + n * (hw - 3)), ToScreen(cab1 + n * (hw - 3)));
            dc.DrawLine(MakePen(Br(0xCC101010), 2), ToScreen(cab0 - n * (hw - 3)), ToScreen(cab1 - n * (hw - 3)));
            dc.DrawLine(MakePen(Br(0x66101410), 1.2), ToScreen(c.B + u * 4), ToScreen(c.B + u * (bodyLen - 22)));
        }
        else
        {
            Pt ws0 = c.B + u * (bodyLen * 0.52);
            Pt ws1 = c.B + u * (bodyLen * 0.74);
            dc.DrawLine(MakePen(Br(0xAA18201C), hw * 0.95), ToScreen(ws0), ToScreen(ws1));
        }
        // headlights
        dc.DrawEllipse(Br(0xFFFFF2B0), null, ToScreen(front - u * 2 + n * (hw - 4)), 1.6, 1.6);
        dc.DrawEllipse(Br(0xFFFFF2B0), null, ToScreen(front - u * 2 - n * (hw - 4)), 1.6, 1.6);
        _ = mid;
    }

    private static Point ToScreen(Pt p) => new(p.X, p.Y);

    private static void AddQuad(StreamGeometryContext g, Pt a, Pt b, Pt n, double hw)
    {
        g.BeginFigure(ToScreen(a + n * hw), true, true);
        g.LineTo(ToScreen(b + n * hw), true, false);
        g.LineTo(ToScreen(b - n * hw), true, false);
        g.LineTo(ToScreen(a - n * hw), true, false);
    }

    // ------------------------------------------------------------------ level select (original CHALLENGES panel)
    private void RenderLevelSelect(DrawingContext dc)
    {
        // the original CHALLENGES panel floats over the animated menu-map city
        if (_menuBg != null)
        {
            dc.DrawImage(_menuBg, new Rect(0, 0, W, H));
            dc.PushTransform(new TranslateTransform(_menuOffX, _menuOffY));
            dc.PushTransform(new ScaleTransform(_menuScale, _menuScale));
            foreach (var c in _menuCars)
            {
                if (c.BasePoly == null) continue;
                DrawMenuCar(dc, c);
            }
            dc.Pop();
            dc.Pop();
        }
        else
        {
            dc.DrawRectangle(VerticalGradient(0xFF1B2A5C, 0xFF0C1338), null, new Rect(0, 0, W, H));
            var decoPen = MakePen(Br(0x14FFFFFF), 1.5);
            for (int i = 0; i < 9; i++)
            {
                double dy = 90 + i * 84;
                dc.DrawLine(decoPen, new Point(0, dy), new Point(W, dy - 40 + (i % 3) * 25));
            }
        }

        int total = _cat.Levels.Count;
        int pages = Math.Max(1, (total + 14) / 15);
        _page = Math.Clamp(_page, 0, pages - 1);

        double pw = 724, ph = H - 104;
        var panel = new Rect((W - pw) / 2, 50, pw, ph);
        DrawGlassPanel(dc, panel, "CHALLENGES");

        // back to menu («) + unlock-all toggle, on the header band
        NavySquareButton(dc, "backmenu", new Rect(panel.X + 14, panel.Y + 12, 56, 38), "«");
        bool unlock = Store.Data.UnlockAll;
        var box = new Rect(panel.Right - 166, panel.Y + 22, 20, 20);
        RR(dc, box, 5, unlock ? Br(0xFFFFE15C) : Br(0xFF0C1230), MakePen(Br(unlock ? 0xFFFFF3A8 : 0xFF8F9CD0), 1.6));
        if (unlock)
        {
            var chk = new TransformGroup();
            chk.Children.Add(new ScaleTransform(1.25, 1.25));
            chk.Children.Add(new TranslateTransform(box.X + 1.5, box.Y + 1.5));
            dc.PushTransform(chk);
            dc.DrawGeometry(null, MakePen(Br(0xFF1A1405), 2.4, PenLineCap.Round, PenLineJoin.Round), CheckGeo);
            dc.Pop();
        }
        Text(dc, "unlock all", box.Right + 8, panel.Y + 22, 13.5, 0xFFDCE6FF, FontWeights.Bold);
        RegisterHit("unlockall", new Rect(panel.Right - 172, panel.Y + 12, 160, 40));

        // overall score pill
        long overall = 0;
        for (int i = 0; i < total; i++)
        {
            var rec = Store.Data.RecOrNull(i);
            if (rec != null && rec.Finished) overall += Math.Max(0, rec.BestScore);
        }
        double cx = panel.X + 24, cw = panel.Width - 48;
        double y = panel.Y + 76;
        var p1 = new Rect(cx, y, cw, 40);
        NavyPill(dc, p1, 11, 1.8);
        Text(dc, "overall score :", p1.X + 18, p1.Y + 9, 15.5, 0xFFDCE6FF, FontWeights.Bold);
        var ovf = TextFt(overall.ToString("N0"), 20, Br(0xFFFFFFFF), FontWeights.Bold, 260, TextAlignment.Right);
        dc.DrawText(ovf, new Point(p1.Right - 278, p1.Y + 6));
        y += 50;

        // 5 x 3 grid of level buttons
        const double gap = 12;
        double gridTop = y, gridBottom = panel.Bottom - 86;
        double cwCard = (cw - 4 * gap) / 5;
        double chCard = (gridBottom - gridTop - 2 * gap) / 3;
        int first = _page * 15;
        for (int slot = 0; slot < 15; slot++)
        {
            int n = first + slot;
            if (n >= total) break;
            int col = slot % 5, row = slot / 5;
            var r = new Rect(cx + col * (cwCard + gap), gridTop + row * (chCard + gap), cwCard, chCard);
            DrawLevelCard(dc, n, r);
        }

        // pager: [«]  1 to 15  [»]
        double py = panel.Bottom - 64;
        NavySquareButton(dc, "prevpage", new Rect(panel.X + 24, py, 58, 40), "«", _page > 0);
        NavySquareButton(dc, "nextpage", new Rect(panel.Right - 24 - 58, py, 58, 40), "»", _page < pages - 1);
        int lastShown = Math.Min(total, first + 15);
        var pf = TextFt($"{first + 1} to {lastShown}", 16, Br(0xFF12304A), FontWeights.Bold, 240, TextAlignment.Center);
        dc.DrawText(pf, new Point(panel.X + (panel.Width - 240) / 2, py + 9));
    }

    private void DrawLevelCard(DrawingContext dc, int n, Rect r)
    {
        var lv = _cat.Levels[n];
        var rec = Store.Data.RecOrNull(n);
        bool unlocked = IsUnlocked(n);
        bool finished = rec != null && rec.Finished;
        bool medal = finished && rec.BestScore >= lv.MinMedalScore;
        string id = "lvl:" + n;
        bool hover = unlocked && _hoverId == id;
        bool hasArt = _cat.GetArt(n) != null;

        if (hover)
            dc.DrawRoundedRectangle(BrA(0xFF7FDBFF, 0.35), null, new Rect(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6), 16, 16);
        dc.DrawRoundedRectangle(BrA(0x000000, 0.35), null, new Rect(r.X + 1, r.Y + 4, r.Width, r.Height), 12, 12);
        dc.DrawRoundedRectangle(VerticalGradient(unlocked ? 0xF21D2A5E : 0xE6101838, unlocked ? 0xF20C1230 : 0xE6080C22),
            MakePen(Br(unlocked ? 0xC8A9BCF5 : 0x663A4A80), hover ? 2.6 : 1.8), r, 12, 12);

        uint numCol = unlocked ? 0xFFFFFFFF : 0xFF4E5D8C;
        Text(dc, (n + 1).ToString(), r.X + 14, r.Y + 8, 40, numCol, FontWeights.Black, r.Width - 20, TextAlignment.Left, title: true);

        string title = lv.Name ?? ("Level " + (n + 1));
        int dash = title.IndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0) title = title[(dash + 3)..];
        Text(dc, title, r.X + 14, r.Y + 56, 11.5, unlocked ? 0xFFC9D6FF : 0xFF5E6C9A, FontWeights.Bold, r.Width - 24, TextAlignment.Left, maxLines: 1);

        double sy = r.Bottom - 26;
        if (!unlocked)
        {
            Icon(dc, LockBody, new Rect(r.X + 12, sy - 2, 17, 18), Br(0xFF6B7BAE), 1.9);
            Text(dc, "clear " + n + " first", r.X + 34, sy + 2, 11, 0xFF6B7BAE, FontWeights.Normal, r.Width - 40, TextAlignment.Left, maxLines: 1);
        }
        else
        {
            Icon(dc, FuelIcon, new Rect(r.X + 11, sy - 2, 14, 18), Br(0xFFB9C8F0), 1.5);
            Text(dc, lv.MaxFuel.ToString(), r.X + 29, sy + 1, 12, 0xFFDCE6FF, FontWeights.Bold, 56, TextAlignment.Left, maxLines: 1);
            if (!hasArt)
                Text(dc, "no art", r.X + 82, sy + 2, 10, 0xFF93A2CE, FontWeights.Normal, 44, TextAlignment.Right, maxLines: 1);

            if (finished)
            {
                if (rec.ShUsed > 0)
                {
                    // Original map-card frames 3 / 5 ("solved using a stop hand"): red corner badge.
                    var corner = new StreamGeometry();
                    using (var cg = corner.Open())
                    {
                        cg.BeginFigure(new Point(r.Right - 28, r.Y), true, true);
                        cg.LineTo(new Point(r.Right, r.Y), true, true);
                        cg.LineTo(new Point(r.Right, r.Y + 28), true, true);
                    }
                    corner.Freeze();
                    dc.PushClip(new RectangleGeometry(r, 12, 12));
                    dc.DrawGeometry(Br(0xFFE5484D), null, corner);
                    dc.Pop();
                }
                if (medal) MedalRibbon(dc, new Point(r.Right - 26, sy + 4), 11, true);
                else
                {
                    var bc = new Point(r.Right - 16, r.Y + 16);
                    dc.DrawEllipse(Br(0xFFFF6F91), MakePen(Br(0xFFFFE0E8), 1.6), bc, 8, 8);
                }
                var sf = TextFt(rec.BestScore.ToString("N0"), 12, Br(medal ? 0xFFFFE066 : 0xFFDCE6FF), FontWeights.Bold, 74, TextAlignment.Right);
                dc.DrawText(sf, new Point(r.Right - 82, sy + 1));
            }
            else
            {
                var cf = TextFt("▶", 13, Br(0xFF7FE0FF), FontWeights.Bold, 30, TextAlignment.Right);
                dc.DrawText(cf, new Point(r.Right - 36, sy));
            }
        }

        if (hover)
        {
            RR(dc, r, 12, null, MakePen(Br(0xFFFFE27A), 2.6));
            RegisterHit(id, r);
        }
        else if (unlocked)
        {
            RegisterHit(id, r);
        }
    }

    // ------------------------------------------------------------------ help overlay
    private void RenderHelp(DrawingContext dc)
    {
        dc.DrawRectangle(Br(0x99081228), null, new Rect(0, 0, W, H));
        var panel = new Rect(130, 46, W - 260, H - 92);
        DrawGlassPanel(dc, panel, "How to play");

        double y = panel.Y + 82;
        double lx = panel.X + 36;

        void Row(string heading, string body, uint accent)
        {
            FillRect(dc, lx, y + 3, 4, 18, accent);
            Text(dc, heading, lx + 16, y, 16.5, 0xFF12304A, FontWeights.Bold);
            var bf = TextFt(body, 13.5, Br(0xFF1C3350), FontWeights.Normal, panel.Width - 100, TextAlignment.Left, wrap: true);
            dc.DrawText(bf, new Point(lx + 16, y + 24));
            y += 26 + bf.Height + 6;
        }

        Row("Draw a route", "Press and drag from a coloured car along the roads to a building of the same colour; drag back to remove a knot, right-click a car to clear its route. " +
            "The fuel tag beside your car shows that route's planned cost and turns red when all planned routes spend more than the tank holds.", 0xFFF2B705);
        Row("Stop hands", "Press the pink hand button above the fuel counter (or right-click a junction directly), then click a junction within 100 px (pulsing blue rings mark valid ones). " +
            "The first car that drives over a hand brakes and waits 30 ticks, then goes on, and that car pays 100 × its engine size in extra fuel. Click a placed hand to remove it. " +
            "The profile shares 18 hands; hands a winning run never used are returned. The badge on the button shows how many you have left.", 0xFFF6A6A6);
        Row("Play, pause, rewind, reset", "Once every coloured car has a destination, the green ▶ button (Space) starts the 50 Hz run; it turns into ■ to pause and ▶ resumes. " +
            "The curved back-arrow (R) rewinds: every car goes back to its start while routes and stop hands stay. The circular arrow (Delete) asks first, then wipes routes, hands and this level's recorded score (your finished medal stays). " +
            "The ≡ button returns to the level list.", 0xFF4ED86E);
        Row("Fuel and score", "The fuel counter shows fuel LEFT. Fuel = pixels driven × engine size per car, so shorter routes are cheaper. " +
            "At 0 it says \"no fuel\": cars ignore lights, hands and brakes and simply coast to a stop, ending the run. Boxes add 10 000, a biodiesel garage charges 10% for everything after it, and beating the medal score earns the medal.", 0xFFFFD54A);
        Row("Keys", "Space  play / pause   ·   R  rewind   ·   Delete  reset level   ·   1 / 2 / 3  speed x1/x2/x4   ·   Backspace or Z  undo   ·   Esc  back / cancel   ·   M  mute   ·   H  help", 0xFF33CCFF);

        ResultBarButton(dc, "helpclose", new Rect(panel.Right - 196, panel.Bottom - 64, 160, 44), "Got it", 17);
    }
}
