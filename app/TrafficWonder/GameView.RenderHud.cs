using System.Windows;
using System.Windows.Media;

namespace TrafficWonder;

// ---------------------------------------------------------------------------
// HUD and the result card, laid out after the original screens in the video:
//   bottom strip  [fuel can + number] [#N | reset | list] [x1 x2 x4] [rewind | play]
//   hand button   pink round button with a white hand + count badge, above the fuel counter
//   top-right     BEST/SCORE pill, box counter, medal counter, help
//   result card   light glass panel, "WELL DONE!", navy rows, RETRY / NEXT bars
// ---------------------------------------------------------------------------
public partial class GameView
{
    private double _fuelShown;

    private void NavyBar(DrawingContext dc, Rect r)
    {
        dc.DrawRoundedRectangle(BrA(0x000000, 0.35), null, new Rect(r.X + 1, r.Y + 2.5, r.Width, r.Height), 11, 11);
        dc.DrawRoundedRectangle(VerticalGradient(NavTop, NavBot), MakePen(Br(0xB0DCE4FF), 1.8), r, 11, 11);
    }

    private void ResultBarButton(DrawingContext dc, string id, Rect r, string label, double fontSize = 21)
    {
        bool hover = _hoverId == id;
        if (hover)
            dc.DrawRoundedRectangle(BrA(0xFF7FDBFF, 0.35), null, new Rect(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6), 14, 14);
        dc.DrawRoundedRectangle(BrA(0x000000, 0.35), null, new Rect(r.X + 1, r.Y + 3, r.Width, r.Height), 11, 11);
        dc.DrawRoundedRectangle(VerticalGradient(hover ? 0xF22A3B7A : 0xF2182256, hover ? 0xF2121840 : 0xF2090E28),
            MakePen(Br(hover ? 0xFFFFFFFF : NavLine), hover ? 2.4 : 2.0), r, 11, 11);
        var lf = TextFt(label, fontSize, Br(0xFFFFFFFF), FontWeights.Black, r.Width, TextAlignment.Center);
        dc.DrawText(TextFt(label, fontSize, Br(0x66000000), FontWeights.Black, r.Width, TextAlignment.Center), new Point(r.X + 1.5, r.Y + (r.Height - lf.Height) / 2 + 1));
        dc.DrawText(lf, new Point(r.X, r.Y + (r.Height - lf.Height) / 2 - 1));
        RegisterHit(id, r);
    }

    /// <summary>White rounded speech balloon with a tail pointing down to (tipX, bottomY + 10).</summary>
    private void DrawBalloon(DrawingContext dc, string text, double tailX, double bottomY, double tipX)
    {
        var ft = TextFt(text, 14.5, Br(0xFF12233A), FontWeights.Bold);
        double bw = ft.Width + 34, bh = 36;
        double bx = Math.Clamp(tailX - bw / 2, 10, W - bw - 10);
        var r = new Rect(bx, bottomY - bh, bw, bh);

        var tail = new StreamGeometry();
        using (var g = tail.Open())
        {
            g.BeginFigure(new Point(tipX - 9, (double)bottomY - 1), true, true);
            g.LineTo(new Point(tipX + 9, (double)bottomY - 1), true, true);
            g.LineTo(new Point(tipX, bottomY + 11), true, true);
        }
        tail.Freeze();
        dc.DrawGeometry(BrA(0x000000, 0.3), null, new RectangleGeometry(new Rect(r.X + 1, r.Y + 4, r.Width, r.Height), 12, 12));
        dc.DrawGeometry(Br(0xFFFFFFFF), MakePen(Br(0xFF16233A), 1.5, PenLineCap.Round, PenLineJoin.Round), tail);
        RR(dc, r, 12, Br(0xFFFFFFFF), MakePen(Br(0xFF16233A), 1.5));
        // hide the tail's top edge behind the bubble body
        FillRect(dc, tipX - 7, bottomY - 3, 14, 4, 0xFFFFFFFF);
        dc.DrawText(ft, new Point(r.X + 17, r.Y + (bh - ft.Height) / 2 - 1));
    }

    private void DrawHud(DrawingContext dc)
    {
        if (_level == null) return;
        var rec = Store.Data.RecOrNull(_level.Index);
        double stripY = H - 58;
        double stripH = 46;

        // ---------------- top-left: level pill (#N + name + medal target)
        string num = "#" + (_level.Index + 1);
        string name = _level.Name ?? ("Level " + (_level.Index + 1));
        int dash = name.IndexOf(" - ", StringComparison.Ordinal);
        string title = dash > 0 ? name[(dash + 3)..] : name;
        var numFt = TextFt(num, 21, Br(0xFFFFFFFF), FontWeights.Black, 0, TextAlignment.Left, false, 0, true);
        var ttlFt = TextFt(title, 15, Br(0xFFDCE6FF), FontWeights.Bold, 250, TextAlignment.Left, false, 1);
        var medFt = TextFt("medal " + _level.MinMedalScore, 12.5, Br(0xFFFFE066), FontWeights.Bold);
        double pillW = Math.Clamp(14 + numFt.Width + 12 + ttlFt.Width + 12 + medFt.Width + 16, 180, 520);
        var lr = new Rect(16, 12, pillW, 38);
        NavyPill(dc, lr, 13, 2.0);
        dc.DrawText(numFt, new Point(lr.X + 14, lr.Y + (lr.Height - numFt.Height) / 2));
        double tx = lr.X + 14 + numFt.Width + 12;
        dc.DrawText(ttlFt, new Point(tx, lr.Y + (lr.Height - ttlFt.Height) / 2));
        double mx = tx + ttlFt.Width + 12;
        dc.DrawText(medFt, new Point(mx, lr.Y + (lr.Height - medFt.Height) / 2));

        // ---------------- top-right: help, medal counter, box counter, BEST/SCORE pill
        double rx = W - 16;
        var helpR = new Rect(rx - 38, 12, 38, 38); rx -= 38 + 8;
        bool helpHover = _hoverId == "g_help";
        NavyPill(dc, helpR, 12, 2.0, helpHover);
        if (helpHover) RR(dc, new Rect(helpR.X + 2, helpR.Y + 2, helpR.Width - 4, helpR.Height - 4), 10, Br(0x22FFFFFF));
        var qf = TextFt("?", 21, Br(0xFFFFFFFF), FontWeights.Black, helpR.Width, TextAlignment.Center);
        dc.DrawText(qf, new Point(helpR.X, helpR.Y + (helpR.Height - qf.Height) / 2 - 1));
        RegisterHit("g_help", helpR);

        var medalR = new Rect(rx - 74, 12, 74, 38); rx -= 74 + 8;
        NavyPill(dc, medalR, 12, 2.0);
        MedalRibbon(dc, new Point(medalR.X + 22, medalR.Y + 15), 8.5, true);
        var mf = TextFt(ProfileMedals().ToString(), 18, Br(0xFFFFFFFF), FontWeights.Bold, 38, TextAlignment.Left);
        dc.DrawText(mf, new Point(medalR.X + 38, medalR.Y + (medalR.Height - mf.Height) / 2 - 1));

        int totalBoxes = 0;
        foreach (var k in _level.Knots) if (k.IsBox) totalBoxes++;
        var boxR = new Rect(rx - 88, 12, 88, 38); rx -= 88 + 8;
        NavyPill(dc, boxR, 12, 2.0);
        Icon(dc, BoxIcon, new Rect(boxR.X + 12, boxR.Y + 9, 22, 22), Br(0xFFFFFFFF), 1.8);
        var bf = TextFt(_boxesCollected + "/" + totalBoxes, 15.5, Br(0xFFFFFFFF), FontWeights.Bold, 52, TextAlignment.Left);
        dc.DrawText(bf, new Point(boxR.X + 38, boxR.Y + (boxR.Height - bf.Height) / 2 - 1));

        string pillLabel, pillVal;
        if (_running) { pillLabel = "SCORE"; pillVal = LiveScore().ToString("N0"); }
        else if (_resultShown && _result != null) { pillLabel = "TOTAL"; pillVal = _displayScore.ToString("0"); }
        else { pillLabel = "BEST"; pillVal = rec != null && rec.Finished ? rec.BestScore.ToString("N0") : "—"; }
        var bestR = new Rect(rx - 180, 12, 180, 38);
        NavyPill(dc, bestR, 12, 2.0);
        var bl = TextFt(pillLabel, 12.5, Br(0xFFB9C8F0), FontWeights.Bold);
        dc.DrawText(bl, new Point(bestR.X + 14, bestR.Y + (bestR.Height - bl.Height) / 2));
        var bv = TextFt(pillVal, 19, Br(0xFFFFFFFF), FontWeights.Black, 108, TextAlignment.Right);
        dc.DrawText(bv, new Point(bestR.Right - 122, bestR.Y + (bestR.Height - bv.Height) / 2 - 1));

        // ---------------- bottom-left: fuel segment (shows fuel LEFT, or "no fuel" once dry)
        bool dry = !_fuelRemains;
        int remaining = FuelRemaining;
        if (_running) _fuelShown = remaining;
        var fuelR = new Rect(16, stripY, 172, stripH);
        if (dry)
        {
            // original fuelglowred: a red glow pulses around the counter when the tank runs dry
            double pulse = 0.35 + 0.35 * Math.Sin(_frameCount * 0.22);
            dc.DrawRoundedRectangle(null, MakePen(BrA(0xFFE5484D, pulse), 4), new Rect(fuelR.X - 5, fuelR.Y - 5, fuelR.Width + 10, fuelR.Height + 10), 16, 16);
        }
        NavyPill(dc, fuelR, 13, 2.0);
        Icon(dc, FuelIcon, new Rect(fuelR.X + 14, fuelR.Y + 9, 22, 26), Br(dry ? 0xFFFF6B6B : 0xFFDCE6FF), 1.9);
        var ff = TextFt(dry ? "no fuel" : remaining.ToString("N0"), dry ? 17 : 22, Br(dry ? 0xFFFF7A7A : 0xFFFFFFFF), FontWeights.Black, 100, TextAlignment.Right);
        dc.DrawText(ff, new Point(fuelR.X + 46, fuelR.Y + 5 + (31 - ff.Height) / 2 - 1));
        // thin tank bar along the bottom inside the pill
        double tank = Math.Max(1, Math.Floor(_fuelMax));
        double pct = dry ? 0 : Math.Clamp(remaining / tank, 0, 1);
        var barR = new Rect(fuelR.X + 46, fuelR.Bottom - 11, fuelR.Width - 60, 4);
        RR(dc, barR, 2, Br(0xFF070A1C), null);
        if (pct > 0.001)
        {
            uint col = pct < 0.25 ? 0xFFE5484D : pct < 0.5 ? 0xFFF2B705 : 0xFF4ED86E;
            dc.PushClip(new RectangleGeometry(barR, 2, 2));
            dc.DrawRectangle(Br(col), null, new Rect(barR.X, barR.Y, Math.Max(3, barR.Width * pct), barR.Height));
            dc.Pop();
        }

        // ---------------- stop-hand button (pink round button + count badge), above the fuel counter
        int left = Store.Data.HandsRemaining(_level.Index);
        int onMap = _levelHands.Count;
        bool placing = _placingHand;
        if (!_resultShown)
        {
            var handR = new Rect(14, stripY - 74, 64, 64);
            bool handHover = _hoverId == "g_hand";
            RegisterHit("g_hand", handR);
            if (placing)
                dc.DrawRoundedRectangle(BrA(0xFFFFD54A, 0.45), null, new Rect(handR.X - 5, handR.Y - 5, handR.Width + 10, handR.Height + 10), 19, 19);
            dc.DrawRoundedRectangle(BrA(0x000000, 0.38), null, new Rect(handR.X + 1, handR.Y + 3, handR.Width, handR.Height), 15, 15);
            dc.DrawRoundedRectangle(VerticalGradient(NavTop, NavBot),
                MakePen(Br(placing ? 0xFFFFE15C : handHover ? 0xFFFFFFFF : NavLine), placing || handHover ? 3.0 : 2.2), handR, 15, 15);
            var pc = new Point(handR.X + 30, handR.Y + 29);
            dc.DrawEllipse(Br(0xFFF06A8C), MakePen(Br(0xFFFFC2D2), 1.6), pc, 21, 21);
            dc.DrawEllipse(BrA(0xFFFFFFFF, 0.22), null, new Point(pc.X - 7, pc.Y - 8), 10, 7);
            dc.DrawEllipse(BrA(0xFFB8305A, 0.45), null, new Point(pc.X + 3, pc.Y + 9), 15, 9);
            Icon(dc, HandIcon, new Rect(pc.X - 11, pc.Y - 13, 22, 25), Br(0xFFFFFFFF), 2.1);
            // count badge (hands left)
            var bc = new Point(handR.Right - 8, handR.Bottom - 8);
            dc.DrawEllipse(Br(0xFFFFFFFF), MakePen(Br(0xFF0B1030), 1.8), bc, 14, 14);
            var nb = TextFt(left.ToString(), 14, Br(0xFF0B1030), FontWeights.Black, 26, TextAlignment.Center);
            dc.DrawText(nb, new Point(bc.X - 13, bc.Y - nb.Height / 2 - 1));
        }

        // ---------------- bottom-right segments
        // On the result screen the card itself carries RETRY / NEXT / LEVELS (as in the original),
        // so the bottom strip just stays out of the way.
        if (_resultShown) return;

        double xPlay = W - 16 - 124;        // playback: rewind 58 + play 66
        double xSpeed = xPlay - 8 - 144;    // speed: 3 x 48
        double xLevel = xSpeed - 8 - 132;   // level: #N 44 + reset 44 + list 44

        // --- level segment: #N | circular-arrow reset | list icon (levels)
        var lvlR = new Rect(xLevel, stripY, 132, stripH);
        NavyPill(dc, lvlR, 13, 2.0);
        var numTxt = TextFt("#" + (_level.Index + 1), 15, Br(0xFFFFFFFF), FontWeights.Bold, 44, TextAlignment.Center);
        dc.DrawText(numTxt, new Point(lvlR.X, lvlR.Y + (stripH - numTxt.Height) / 2 - 1));

        var resetCell = new Rect(lvlR.X + 44, lvlR.Y, 44, stripH);
        bool resetHover = _hoverId == "g_wipe";
        if (resetHover) RR(dc, new Rect(resetCell.X + 2, resetCell.Y + 4, resetCell.Width - 4, resetCell.Height - 8), 10, Br(0x2EFFFFFF));
        ArcArrow(dc, new Point(resetCell.X + resetCell.Width / 2, resetCell.Y + stripH / 2 - 1), 10.5, 150, 390,
            resetHover ? 0xFFFFE27A : 0xFFFFFFFFu, 3.0, 5.0);
        RegisterHit("g_wipe", resetCell);

        var listCell = new Rect(lvlR.X + 88, lvlR.Y, 44, stripH);
        bool listHover = _hoverId == "g_back";
        if (listHover) RR(dc, new Rect(listCell.X + 2, listCell.Y + 4, listCell.Width - 4, listCell.Height - 8), 10, Br(0x2EFFFFFF));
        var lp = MakePen(Br(listHover ? 0xFFFFE27A : 0xFFFFFFFFu), 3.0, PenLineCap.Round);
        double lcx = listCell.X + 13, lcy = listCell.Y + stripH / 2;
        dc.DrawLine(lp, new Point(lcx, lcy - 8), new Point(lcx + 18, lcy - 8));
        dc.DrawLine(lp, new Point(lcx, lcy), new Point(lcx + 18, lcy));
        dc.DrawLine(lp, new Point(lcx, lcy + 8), new Point(lcx + 18, lcy + 8));
        RegisterHit("g_back", listCell);

        // --- speed segment: x1 x2 x4, active one glows cyan
        var spR = new Rect(xSpeed, stripY, 144, stripH);
        NavyPill(dc, spR, 13, 2.0);
        string[] spLabels = { "x1", "x2", "x4" };
        int[] spMults = { 1, 2, 4 };
        string[] spIds = { "g_s1", "g_s2", "g_s4" };
        for (int i = 0; i < 3; i++)
        {
            var cell = new Rect(spR.X + i * 48, spR.Y, 48, stripH);
            bool active = _simSpeed == spMults[i];
            bool hover = _hoverId == spIds[i];
            if (active)
            {
                double pulse = 0.42 + 0.2 * Math.Sin(_frameCount * 0.15);
                dc.DrawRoundedRectangle(BrA(0xFF7FDBFF, pulse), null, new Rect(cell.X, cell.Y - 4, cell.Width, stripH + 8), 15, 15);
                RR(dc, new Rect(cell.X + 4, cell.Y + 5, cell.Width - 8, stripH - 10), 10,
                    VerticalGradient(0xFF66D8FF, 0xFF1C98E0), MakePen(Br(0xFFC4F2FF), 1.8));
            }
            else if (hover && _running)
                RR(dc, new Rect(cell.X + 4, cell.Y + 5, cell.Width - 8, stripH - 10), 10, Br(0x2EFFFFFF));
            var lf = TextFt(spLabels[i], 16, Br(active ? 0xFFFFFFFF : _running ? 0xFFDCE6FF : 0xFF8C9BC8), FontWeights.Black, cell.Width, TextAlignment.Center);
            dc.DrawText(lf, new Point(cell.X, cell.Y + (stripH - lf.Height) / 2 - 1));
            if (_running) RegisterHit(spIds[i], cell);
        }

        // --- playback segment: rewind (curved back arrow) + play / stop / resume
        var pbR = new Rect(xPlay, stripY, 124, stripH);
        NavyPill(dc, pbR, 13, 2.0);
        var rwCell = new Rect(pbR.X, pbR.Y, 58, stripH);
        bool rwHover = _hoverId == "g_reset";
        if (rwHover) RR(dc, new Rect(rwCell.X + 3, rwCell.Y + 5, rwCell.Width - 6, stripH - 10), 10, Br(0x2EFFFFFF));
        ArcArrow(dc, new Point(rwCell.X + rwCell.Width / 2 + 1, rwCell.Y + stripH / 2 - 1), 11, 30, -150,
            rwHover ? 0xFFFFE27A : 0xFFFFFFFFu, 3.2, 5.6);
        RegisterHit("g_reset", rwCell);

        var goCell = new Rect(pbR.X + 58, pbR.Y, 66, stripH);
        bool goHover = _hoverId == "g_go";
        if (_running && !_paused)
        {
            // STOP: white square
            if (goHover) RR(dc, new Rect(goCell.X + 3, goCell.Y + 5, goCell.Width - 6, stripH - 10), 10, Br(0x2EFFFFFF));
            RR(dc, new Rect(goCell.X + 22, goCell.Y + 13, 22, 20), 4, Br(goHover ? 0xFFFFE27A : 0xFFFFFFFF), MakePen(Br(0xFF0B1030), 1.4));
        }
        else
        {
            // green play triangle (planning or RESUME after a pause)
            if (_paused)
            {
                double pulse2 = 0.3 + 0.25 * Math.Sin(_frameCount * 0.2);
                dc.DrawRoundedRectangle(BrA(0xFF6FE88A, pulse2), null, new Rect(goCell.X + 2, goCell.Y + 2, goCell.Width - 4, stripH - 4), 13, 13);
            }
            if (goHover) RR(dc, new Rect(goCell.X + 3, goCell.Y + 5, goCell.Width - 6, stripH - 10), 10, Br(0x2EFFFFFF));
            var tri = new StreamGeometry();
            using (var g = tri.Open())
            {
                g.BeginFigure(new Point(goCell.X + 25, goCell.Y + 11), true, true);
                g.LineTo(new Point(goCell.X + 47, goCell.Y + stripH / 2), true, true);
                g.LineTo(new Point(goCell.X + 25, goCell.Y + stripH - 11), true, true);
            }
            tri.Freeze();
            dc.DrawGeometry(Br(goHover ? 0xFF7BF28E : 0xFF4FE06A), MakePen(Br(0xFF0B3A16), 1.8, PenLineCap.Round, PenLineJoin.Round), tri);
        }
        RegisterHit("g_go", goCell);
    }

    // ------------------------------------------------------------------ reset confirmation (original dialog.confirm)
    private void RenderConfirmDialog(DrawingContext dc)
    {
        if (!_confirmWipe) return;
        dc.DrawRectangle(Br(0xB8070C0A), null, new Rect(0, 0, W, H));
        // The original only pauses the run behind the dialog; here the run was already rewound
        // (resetClick calls resetCars() before opening the confirm box, exactly as in YoMap.as).
        double pw = 640, ph = 258;
        var panel = new Rect((W - pw) / 2, (H - ph) / 2, pw, ph);
        ShadowRR(dc, panel, 20, 8, 0.55);
        RR(dc, panel, 20, Br(0xFF16231D), MakePen(Br(0xFFE5484D), 2));
        Text(dc, "Reset this level?", panel.X + 36, panel.Y + 24, 26, 0xFFF2F5F0, FontWeights.Bold);
        const string msg = "Be aware, all progress on this level including score will be lost. Are you sure you still want to do this?";
        var mf = TextFt(msg, 16.5, Br(0xFFC9D6CF), FontWeights.Normal, pw - 72, TextAlignment.Left, wrap: true);
        dc.DrawText(mf, new Point(panel.X + 36, panel.Y + 78));
        double bY = panel.Bottom - 72;
        Button(dc, "confirm_no", new Rect(panel.X + 36, bY, 240, 46), "Cancel", ButtonKind.Dark, fontSize: 16);
        Button(dc, "confirm_yes", new Rect(panel.Right - 36 - 260, bY, 260, 46), "Yes, reset everything", ButtonKind.Danger, fontSize: 15.5);
    }

    // ------------------------------------------------------------------ result card (original "WELL DONE!" light panel)
    private void RenderResult(DrawingContext dc)
    {
        var res = _result;
        if (res == null) return;

        dc.DrawRectangle(Br(0x99081228), null, new Rect(0, 0, W, H));

        bool win = res.Outcome == RunOutcome.Win && res.AllReady;
        bool crash = res.Outcome == RunOutcome.Crash;
        double pw = 500, ph = win ? 512 : 452;
        var panel = new Rect((W - pw) / 2, (H - ph) / 2 + 2, pw, ph);

        ShadowRR(dc, panel, 22, 10, 0.5);
        dc.DrawRoundedRectangle(VerticalGradient(0xFFEDF9FA, 0xFFB7DCE6), MakePen(Br(0xFFFFFFFF), 3), panel, 20, 20);
        dc.DrawRoundedRectangle(null, MakePen(Br(0x5560AECC), 1.5), new Rect(panel.X + 5, panel.Y + 5, panel.Width - 10, panel.Height - 10), 16, 16);

        // dark teal header band with rounded top corners
        dc.PushClip(new RectangleGeometry(panel, 20, 20));
        dc.DrawRectangle(VerticalGradient(0xFF2D5870, 0xFF173848), null, new Rect(panel.X, panel.Y, pw, 86));
        FillRect(dc, panel.X, panel.Y + 84, pw, 2, 0x66FFFFFF);
        dc.Pop();

        string head = win ? "WELL DONE!" : crash ? "CRASH!" : "OUT OF FUEL!";
        double headSize = win ? 38 : 31;
        var hf = TextFt(head, headSize, Br(0xFFFFFFFF), FontWeights.Black, pw, TextAlignment.Center, false, 0, true);
        dc.DrawText(TextFt(head, headSize, Br(0x99000000), FontWeights.Black, pw, TextAlignment.Center, false, 0, true), new Point(panel.X + 2, panel.Y + (win ? 16 : 9)));
        dc.DrawText(hf, new Point(panel.X, panel.Y + (win ? 15 : 8)));
        if (!win)
        {
            string sub = crash
                ? "Two cars touched — reroute so their roads never cross at the same height."
                : "The fuel ran out and every car coasted to a stop.";
            var sf = TextFt(sub, 12, Br(0xFFDCE6FF), FontWeights.Bold, pw - 30, TextAlignment.Center, false, 1);
            dc.DrawText(sf, new Point(panel.X + 15, panel.Y + 54));
        }

        // score breakdown bars
        double bx = panel.X + 22, bw = pw - 44;
        double y = panel.Y + 98;

        var r1 = new Rect(bx, y, bw, 46);
        NavyBar(dc, r1);
        Text(dc, "fuel saved :", r1.X + 18, r1.Y + 12, 17, 0xFFFFFFFF, FontWeights.Bold);
        var v1 = TextFt(res.FuelSaved.ToString("N0"), 20, Br(0xFFFFFFFF), FontWeights.Bold, 120, TextAlignment.Right);
        dc.DrawText(v1, new Point(r1.Right - 70 - 120, r1.Y + (46 - v1.Height) / 2 - 1));
        Icon(dc, FuelIcon, new Rect(r1.Right - 70 - 120 - v1.Width - 28, r1.Y + 11, 19, 24), Br(0xFFDCE6FF), 1.8);
        MedalRibbon(dc, new Point(r1.Right - 32, r1.Y + 19), 14, res.Medal);

        y += 54;
        var r2 = new Rect(bx, y, bw, 40);
        NavyBar(dc, r2);
        Text(dc, "score required for medal :", r2.X + 18, r2.Y + 10, 14.5, 0xFFDCE6FF, FontWeights.Bold);
        var v2 = TextFt(_level.MinMedalScore.ToString("N0"), 17, Br(0xFF4BE070), FontWeights.Black, 120, TextAlignment.Right);
        dc.DrawText(v2, new Point(r2.Right - 18 - 120, r2.Y + (40 - v2.Height) / 2 - 1));

        y += 48;
        var r3 = new Rect(bx, y, bw, 40);
        NavyBar(dc, r3);
        Text(dc, "boxes collected :", r3.X + 18, r3.Y + 10, 14.5, 0xFFDCE6FF, FontWeights.Bold);
        var v3 = TextFt($"{res.Boxes}  × 10 000", 16, Br(0xFFFFE066), FontWeights.Bold, 150, TextAlignment.Right);
        dc.DrawText(v3, new Point(r3.Right - 18 - 150, r3.Y + (40 - v3.Height) / 2 - 1));

        y += 48;
        var r4 = new Rect(bx, y, bw, 54);
        NavyBar(dc, r4);
        Text(dc, "TOTAL :", r4.X + 18, r4.Y + 14, 19, 0xFFFFFFFF, FontWeights.Black);
        var v4 = TextFt(_displayScore.ToString("0"), 30, Br(0xFFFFE066), FontWeights.Black, 220, TextAlignment.Right, false, 0, true);
        dc.DrawText(v4, new Point(r4.Right - 18 - 220, r4.Y + (54 - v4.Height) / 2 - 1));

        // RETRY / NEXT / LEVELS bars (same order as the original: RETRY then NEXT)
        double by = panel.Y + 320;
        if (win)
        {
            ResultBarButton(dc, "r_replay", new Rect(bx, by, bw, 50), "RETRY");
            ResultBarButton(dc, "r_primary", new Rect(bx, by + 60, bw, 50), _level.Index + 1 < _cat.Levels.Count ? "NEXT" : "DONE");
            ResultBarButton(dc, "r_levels", new Rect(bx, by + 120, bw, 42), "LEVELS", 16);
        }
        else
        {
            ResultBarButton(dc, "r_primary", new Rect(bx, by, bw, 50), "RETRY");
            ResultBarButton(dc, "r_levels", new Rect(bx, by + 60, bw, 46), "LEVELS");
        }
    }
}
