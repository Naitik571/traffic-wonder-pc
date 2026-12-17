using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace TrafficWonder;

/// <summary>
/// Verification harness (not used during normal play):
///   TrafficWonder.exe --shot &lt;outDir&gt;      renders a fixed set of screens/scenarios to PNG
///   TrafficWonder.exe --selftest &lt;outFile&gt;  runs headless checks over all 75 levels
///   TrafficWonder.exe --uitest &lt;outFile&gt;    drives the HUD with simulated clicks (PASS/FAIL list)
/// </summary>
public static class SelfTest
{
    private static readonly StringBuilder Log = new();

    private static void Say(string s) => Log.AppendLine(s);

    // ------------------------------------------------------------------ helpers
    private static List<int> ShortestRoute(LevelData lv, CarRuntime car)
    {
        int start = car.StartKnot;
        int spawn = car.SpawnKnot;
        int n = lv.Knots.Count;
        int startCopy = n;                  // second visit of the start knot: all its links are allowed
        var prev = new Dictionary<int, int> { [start] = -1 };
        var q = new Queue<int>();

        // First move out of the start knot cannot be the spawn knot (YoPathMaker's first-move exclusion).
        var first = lv.Knots[start];
        bool startIsDest = first.IsDest && first.DestColor == car.Color;
        foreach (int nb in first.Links)
        {
            if (nb < 0 || nb >= n || nb == spawn || prev.ContainsKey(nb)) continue;
            prev[nb] = start;
            q.Enqueue(nb);
        }

        int found = startIsDest ? start : -1;
        while (found < 0 && q.Count > 0)
        {
            int cur = q.Dequeue();
            var k = cur == startCopy ? first : lv.Knots[cur];
            if (cur != startCopy && k.IsDest && k.DestColor == car.Color) { found = cur; break; }
            foreach (int nb in k.Links)
            {
                if (nb < 0 || nb >= n) continue;
                if (nb == start)
                {
                    // Coming back to the start knot is allowed; from there the spawn knot opens up.
                    if (!prev.ContainsKey(startCopy)) { prev[startCopy] = cur; q.Enqueue(startCopy); }
                    continue;
                }
                if (prev.ContainsKey(nb)) continue;
                prev[nb] = cur;
                q.Enqueue(nb);
            }
        }

        var path = new List<int>();
        if (found < 0) return path;
        for (int at = found; at != -1; at = prev[at]) path.Add(at == startCopy ? start : at);
        path.Reverse();
        return path;
    }

    private static int PlanAll(GameView gv)
    {
        var lv = gv.DbgLevel;
        int planned = 0;
        foreach (var c in gv.DbgCars.ToList())
        {
            if (c.IsAI) continue;
            var path = ShortestRoute(lv, c);
            if (path.Count >= 2)
            {
                gv.DebugRouteCar(c.Index, path.ToArray());
                planned++;
            }
            else Say($"  ! car {c.Index} ({c.DisplayName}) has no route to a {Palette.ColorNames[c.Color]} building");
        }
        return planned;
    }

    // ------------------------------------------------------------------ screenshots
    public static void RunShots(string outDir, string firstOnly = null)
    {
        Directory.CreateDirectory(outDir);
        try
        {
            ResetSaveFile();
            var gv = new GameView { Width = GameView.W, Height = GameView.H };
            gv.DebugBoot();

            void Shot(string name, Action setup)
            {
                if (firstOnly != null && !firstOnly.Equals(name, StringComparison.OrdinalIgnoreCase)) return;
                gv.DebugShow("menu");
                gv.DebugFuelLimit(0);
                setup();
                var path = Path.Combine(outDir, name + ".png");
                GameView.SavePng(gv, path);
                Say("wrote " + name + ".png");
            }

            Shot("menu", () => gv.DebugShow("menu"));
            Shot("menu_records", () => gv.DebugShow("menu_records"));
            Shot("menu_settings", () => gv.DebugShow("menu_settings"));
            Shot("levels_p1", () => gv.DebugShow("levels"));
            Shot("levels_p2", () => gv.DebugShow("levels2"));
            Shot("levels_p5", () => gv.DebugShow("levels5"));
            Shot("help", () => gv.DebugShow("help"));
            Shot("fatal", () => gv.DebugShow("fatal"));

            // Fresh level: no routes at all. Player cars must still be drawn parked at their spawn.
            Shot("level1_fresh", () =>
            {
                gv.DebugResetSave();
                gv.DebugOpen(1);
                gv.DebugHover(0);
            });

            Shot("level2_fresh", () =>
            {
                gv.DebugResetSave();
                gv.DebugOpen(2);
                gv.DebugHover(-1);
            });

            // Original overlays: quote panel (every 4th level from index 17) and the level-6 autoplay question.
            Shot("level17_quote", () =>
            {
                gv.DebugResetSave();
                gv.DebugOpen(17);
            });

            Shot("level5_autoplay", () =>
            {
                gv.DebugResetSave();
                Store.Data.ShowAutoplay = true;
                gv.DebugOpen(5);
                Store.Data.ShowAutoplay = false;
            });

            Shot("level0_plan", () =>
            {
                gv.DebugOpen(0);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugHover(0);
            });

            Shot("level0_run", () =>
            {
                gv.DebugOpen(0);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugStartRun();
                gv.DebugStep(90);
            });

            Shot("level0_result", () =>
            {
                gv.DebugOpen(0);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugStartRun();
                gv.DebugStep(6000);
                gv.DebugFinishScore();
            });

            Shot("level15_hands", () =>
            {
                gv.DebugOpen(14);
                gv.DebugResetSave();
                PlanAll(gv);
                var lv = gv.DbgLevel;
                int placed = 0;
                foreach (var k in lv.Knots)
                {
                    if (!k.CanHoldStopHand || k.Type != 1) continue;
                    if (gv.DebugToggleHand(k.Id)) placed++;
                    if (placed >= 2) break;
                }
                gv.DebugHover(0);
            });

            Shot("level36_run", () =>
            {
                gv.DebugOpen(36);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugStartRun();
                gv.DebugStep(140);
            });

            Shot("level40_run", () =>
            {
                gv.DebugOpen(40);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugStartRun();
                gv.DebugStep(140);
            });

            Shot("level50_fallback", () =>
            {
                gv.DebugOpen(50);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugHover(0);
            });

            Shot("level50_run", () =>
            {
                gv.DebugOpen(50);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugStartRun();
                gv.DebugStep(140);
            });

            // ---- pause / rewind / reset / dry tank / stop-hand placement mode
            Shot("level0_paused", () =>
            {
                gv.DebugOpen(0);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugStartRun();
                gv.DebugStep(80);
                gv.DebugPause();
            });

            Shot("level0_dry", () =>
            {
                gv.DebugOpen(0);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugFuelLimit(500);
                gv.DebugStartRun();
                int guard = 0;
                while (gv.DbgRunning && gv.DbgFuelRemains && guard++ < 6000) gv.DebugStep(1);
                gv.DebugStep(8);
            });

            Shot("level0_confirm", () =>
            {
                gv.DebugOpen(0);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugRequestReset();
            });

            Shot("level0_rewind", () =>
            {
                gv.DebugOpen(0);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugStartRun();
                gv.DebugStep(140);
                gv.DebugRewind();
            });

            Shot("level15_placing", () =>
            {
                gv.DebugOpen(14);
                gv.DebugResetSave();
                PlanAll(gv);
                gv.DebugPlaceHandMode(true);
            });

            Shot("level3_crash", () =>
            {
                gv.DebugOpen(3);
                gv.DebugResetSave();
                Store.Data.ShowRewindBalloon = true;   // earlier scenarios may have consumed the one-time hint
                PlanAll(gv);
                gv.DebugStartRun();
                int guard = 0;
                while (gv.DbgRunning && guard++ < 4000) gv.DebugStep(1);
                gv.DebugStep(4);
            });

            Say("done");
        }
        catch (Exception ex)
        {
            Say("EXCEPTION " + ex);
        }
        File.WriteAllText(Path.Combine(outDir, "shot_log.txt"), Log.ToString());
    }

    private static void ResetSaveFile()
    {
        Store.Load();
        Store.Data.Levels.Clear();
        Store.Data.UnlockAll = false;
        Store.Data.ShowOutfuelBalloon = true;
        Store.Data.ShowRewindBalloon = true;
        Store.Save();
    }

    // ------------------------------------------------------------------ click-driven UI harness (--uitest)
    /// <summary>Drives the HUD through the same HitAt/HandleHit/HandleCanvasDown path as a real mouse
    /// click at a registered hit rectangle, and checks the fuel / stop-hand / pause / rewind / reset flows.
    /// (Still not a substitute for a human look at the window — but it proves the buttons and dialogs react.)</summary>
    public static void RunUiTest(string outFile)
    {
        int pass = 0, fail = 0;
        void SayUi(string s) { Log.AppendLine(s); }
        try
        {
            ResetSaveFile();
            var gv = new GameView { Width = GameView.W, Height = GameView.H };
            gv.DebugBoot();
            gv.DebugShow("menu");

            void Check(string name, bool ok)
            {
                if (ok) pass++; else fail++;
                SayUi((ok ? "PASS " : "FAIL ") + name);
            }

            void PlanAll(GameView g)
            {
                var lv = g.DbgLevel;
                foreach (var c in g.DbgCars.ToList())
                {
                    if (c.IsAI) continue;
                    var path = ShortestRoute(lv, c);
                    if (path.Count >= 2) g.DebugRouteCar(c.Index, path.ToArray());
                }
            }

            SayUi("Traffic Wonder UI click harness " + DateTime.Now.ToString("u"));

            // ---- 0. main menu (original MainMenuAsset layout): buttons, settings, records, help, level select
            gv.DebugRender();
            Check("menu shows SINGLE PLAYER / LEADERBOARD / HELP & INFO / SETTINGS / EXIT",
                gv.DbgHitExists("menu_single") && gv.DbgHitExists("menu_leader") && gv.DbgHitExists("menu_helpinfo") &&
                gv.DbgHitExists("menu_settings") && gv.DbgHitExists("menu_exit"));

            gv.DebugClickButton("menu_settings");
            gv.DebugRender();
            Check("SETTINGS opens from the menu", gv.DbgMenuOverlay == 2 && gv.DbgHitExists("settings_sound") && gv.DbgHitExists("settings_hints"));
            bool muted0 = Store.Data.Muted;
            gv.DebugClickButton("settings_sound");
            Check("SETTINGS sound toggle flips mute", Store.Data.Muted != muted0);
            gv.DebugClickButton("settings_sound");
            bool hints0 = Store.Data.ShowHints;
            gv.DebugClickButton("settings_hints");
            Check("SETTINGS hints toggle flips the tutorial hints", Store.Data.ShowHints != hints0);
            gv.DebugClickButton("settings_hints");
            gv.DebugClickButton("overlay_back");
            Check("overlay back returns to the menu", gv.DbgMenuOverlay == 0 && gv.DbgScreen == "Menu");

            gv.DebugClickButton("menu_leader");
            gv.DebugRender();
            Check("LEADERBOARD opens the local records overlay", gv.DbgMenuOverlay == 1 && gv.DbgHitExists("records_next"));
            gv.DebugClickButton("records_next");
            Check("records pager advances", gv.DbgRecordsPage == 1);
            gv.DebugClickButton("overlay_back");
            Check("records overlay closes", gv.DbgMenuOverlay == 0);

            gv.DebugClickButton("menu_helpinfo");
            Check("HELP & INFO opens the help overlay", gv.DbgHelpOpen);
            gv.DebugClickButton("helpclose");
            Check("help close returns to the menu", !gv.DbgHelpOpen && gv.DbgScreen == "Menu");

            gv.DebugClickButton("menu_single");
            Check("SINGLE PLAYER opens the CHALLENGES level select", gv.DbgScreen == "Levels");
            gv.DebugClickButton("backmenu");
            Check("level select back returns to the menu", gv.DbgScreen == "Menu");

            // ---- 1. level 1: GO / STOP / RESUME, Rewind, Reset + confirmation dialog
            gv.DebugOpen(0);
            gv.DebugResetSave();
            gv.DebugClickButton("g_wipe");
            Check("Reset with nothing drawn does not open a dialog", !gv.DbgConfirmWipe);

            PlanAll(gv);
            int routeKnots = gv.DbgPlayerRouteKnots;
            gv.DebugRender();
            Check("HUD registers GO, Rewind, Reset and Stop hands",
                gv.DbgHitExists("g_go") && gv.DbgHitExists("g_reset") && gv.DbgHitExists("g_wipe") && gv.DbgHitExists("g_hand"));
            Check("level 1 planned route exists", routeKnots >= 2);

            gv.DebugClickButton("g_go");
            Check("GO button starts the run", gv.DbgRunning && !gv.DbgPaused);
            gv.DebugStep(60);
            double fuelAfter60 = gv.DbgFuelUsed;
            Check("running consumes fuel", fuelAfter60 > 0);
            Check("gauge shows remaining fuel = budget - used",
                gv.DbgFuelRemaining == (int)(gv.DbgFuelMax - fuelAfter60) && gv.DbgFuelRemaining > 0);

            gv.DebugClickButton("g_go");
            Check("STOP button pauses the run", gv.DbgRunning && gv.DbgPaused);
            gv.DebugStep(60);
            Check("simulation does not advance while paused", Math.Abs(gv.DbgFuelUsed - fuelAfter60) < 1e-9);
            gv.DebugClickButton("g_go");
            Check("RESUME button continues the run", gv.DbgRunning && !gv.DbgPaused);
            gv.DebugStep(30);
            Check("fuel advances again after resume", gv.DbgFuelUsed > fuelAfter60);

            gv.DebugClickButton("g_reset");
            Check("Rewind stops the run and keeps the route", !gv.DbgRunning && gv.DbgPlayerRouteKnots == routeKnots);
            Check("Rewind restores the full tank", gv.DbgFuelUsed == 0 && gv.DbgFuelRemains && gv.DbgFuelRemaining == (int)Math.Floor(gv.DbgFuelMax));

            gv.DebugClickButton("g_go");
            gv.DebugStep(40);
            gv.DebugClickButton("g_wipe");
            Check("Reset asks first and stops the run", gv.DbgConfirmWipe && !gv.DbgRunning);
            gv.DebugRender();
            Check("confirm dialog registers Cancel and Yes", gv.DbgHitExists("confirm_yes") && gv.DbgHitExists("confirm_no"));
            bool behind = gv.DebugClickButton("g_hand");
            Check("the dialog is modal: clicks behind it are ignored", behind && gv.DbgConfirmWipe && !gv.DbgPlacingHand && !gv.DbgRunning);
            gv.DebugClickButton("confirm_no");
            Check("Cancel closes the dialog and keeps the route", !gv.DbgConfirmWipe && gv.DbgPlayerRouteKnots == routeKnots);

            var rec0 = Store.Data.Rec(0);
            rec0.Finished = true; rec0.BestScore = 123; rec0.FuelSaved = 123;
            gv.DebugClickButton("g_wipe");
            gv.DebugClickButton("confirm_yes");
            Check("Yes wipes routes and the level's recorded score, keeps Finished",
                !gv.DbgConfirmWipe && gv.DbgPlayerRouteKnots == 0 && rec0.BestScore == 0 && rec0.FuelSaved == 0 && rec0.Finished);

            // keyboard: R rewind, Delete reset (uses the same handlers as the buttons)
            PlanAll(gv);
            gv.HandleKey(Key.Space);
            gv.DebugStep(20);
            gv.HandleKey(Key.R);
            Check("R key rewinds and keeps the route", !gv.DbgRunning && gv.DbgFuelUsed == 0 && gv.DbgPlayerRouteKnots == routeKnots);
            gv.HandleKey(Key.Delete);
            Check("Delete key opens the reset dialog", gv.DbgConfirmWipe);
            gv.HandleKey(Key.Escape);
            Check("Esc cancels the reset dialog before leaving the level", !gv.DbgConfirmWipe && gv.DbgLevel != null && gv.DbgLevel.Index == 0);

            // ---- 2. stop hands: button -> placement mode -> click a ringed junction -> hand placed / removed
            gv.DebugOpen(9);
            gv.DebugResetSave();
            int k = gv.DbgFirstStopHandKnot();
            Check("level 10 has a junction that can take a stop hand", k >= 0);
            if (k >= 0)
            {
                // Budget for a level = HandsAllowedOn (18 minus hands used on other levels) minus the
                // hands currently placed here. ShUsed only records the best result once a level is finished.
                int handsBefore = Store.Data.HandsAllowedOn(9) - gv.DbgLevelHands;
                gv.DebugClickButton("g_hand");
                Check("STOP HANDS button enters placement mode", gv.DbgPlacingHand);
                gv.DebugClickKnot(k);
                Check("clicking a valid junction places a hand", gv.DbgHandPlaced(k) && gv.DbgLevelHands == 1);
                Check("placement mode ends after placing", !gv.DbgPlacingHand);
                Check("budget counts the placed hand", Store.Data.HandsAllowedOn(9) - gv.DbgLevelHands == handsBefore - 1);
                gv.DebugClickKnot(k);
                Check("clicking a placed hand removes it", !gv.DbgHandPlaced(k) && gv.DbgLevelHands == 0);
                Check("removing a hand refunds it", Store.Data.HandsAllowedOn(9) - gv.DbgLevelHands == handsBefore);
                gv.DebugClickKnot(k, right: true);
                Check("right-click on a junction places a hand", gv.DbgHandPlaced(k) && gv.DbgLevelHands == 1);
                gv.DebugClickKnot(k, right: true);
                Check("right-click again removes it", !gv.DbgHandPlaced(k) && gv.DbgLevelHands == 0);

                // placing during a run is allowed and rewinds the run (as in the original checkForStopHandPositioning)
                var lv = gv.DbgLevel;
                gv.DebugClickKnot(k, right: true);
                PlanAll(gv);
                gv.DebugClickButton("g_go");
                Check("run started with a hand placed", gv.DbgRunning);
                gv.DebugStep(10);
                gv.DebugClickButton("g_hand");
                gv.DebugClickKnot(k);
                int extra = -1;
                foreach (var o in lv.Knots) if (o.Id != k && gv.DbgHandPlaced(o.Id)) extra = o.Id;
                Check("placing a hand during a run rewinds the run (new hand lands beside the existing one)",
                    !gv.DbgRunning && gv.DbgFuelUsed == 0 && extra >= 0 && gv.DbgLevelHands == 2);
                if (extra >= 0) gv.DebugClickKnot(extra);
                gv.DebugClickKnot(k);
                Check("both hands removed again", gv.DbgLevelHands == 0);

                // 100 px rule: on level 1 the corner (10,10) is 322 px from every junction that can
                // hold a hand, so a click there places nothing and leaves placement mode.
                gv.DebugOpen(0);
                gv.DebugResetSave();
                gv.DebugClickButton("g_hand");
                Check("placement mode can be entered even with no route drawn", gv.DbgPlacingHand);
                gv.DebugMouseDownAt(gv.DebugWorldToCanvas(10, 10));
                Check("a click more than 100 px from a valid junction places nothing", gv.DbgLevelHands == 0 && !gv.DbgPlacingHand);
            }

            // ---- 3. dry tank: "no fuel" ends in OutOfFuel and shows the hint once
            gv.DebugOpen(0);
            gv.DebugResetSave();
            PlanAll(gv);
            gv.DebugFuelLimit(500);
            gv.DebugClickButton("g_go");
            int guard = 0;
            while (gv.DbgRunning && guard++ < 6000) gv.DebugStep(1);
            Check("a 500-fuel tank ends the run OutOfFuel", gv.DbgOutcome == "OutOfFuel");
            Check("gauge reads zero / no fuel at the end", !gv.DbgFuelRemains && gv.DbgFuelRemaining == 0);
            Check("out-of-fuel hint shown once and stored", !Store.Data.ShowOutfuelBalloon);
            Check("result card appears for OutOfFuel", gv.DbgResultShown);
            gv.DebugFuelLimit(0);

            // ---- 4. crash: rewind hint once, Try again rewinds keeping the plan
            gv.DebugOpen(3);
            gv.DebugResetSave();
            PlanAll(gv);
            int crashRoute = gv.DbgPlayerRouteKnots;
            gv.DebugClickButton("g_go");
            guard = 0;
            while (gv.DbgRunning && guard++ < 4000) gv.DebugStep(1);
            Check("naive crossing routes crash (level 4)", gv.DbgOutcome == "Crash");
            Check("rewind hint shown once and stored", !Store.Data.ShowRewindBalloon);
            gv.DebugClickButton("r_primary");
            Check("Try again rewinds and keeps the routes", !gv.DbgResultShown && !gv.DbgRunning && gv.DbgPlayerRouteKnots == crashRoute);

            // ---- 5. settings (volume sliders, autoplay, show routes), quote panel, autoplay dialog/auto-start
            gv.DebugShow("menu");
            gv.DebugClickButton("menu_settings");
            gv.DebugRender();
            Check("SETTINGS has volume sliders, autoplay and show-routes switches",
                gv.DbgHitExists("settings_master:2") && gv.DbgHitExists("settings_sfx:4") && gv.DbgHitExists("settings_music:0") &&
                gv.DbgHitExists("settings_autoplay") && gv.DbgHitExists("settings_routes"));
            gv.DebugClickButton("settings_master:1");
            Check("master volume slider step sets 25%", Math.Abs(gv.DbgMasterVolume - 0.25) < 1e-6);
            gv.DebugClickButton("settings_sfx:4");
            Check("sounds volume slider step sets 100%", Math.Abs(gv.DbgSfxVolume - 1.0) < 1e-6);
            gv.DebugClickButton("settings_music:0");
            Check("music volume slider step sets 0%", Math.Abs(gv.DbgMusicVolume) < 1e-6);
            gv.DebugClickButton("settings_master:4");
            gv.DebugClickButton("settings_music:3");
            Check("volume steps restored (1 / 1 / 0.75)", Math.Abs(gv.DbgMasterVolume - 1) < 1e-6 && Math.Abs(gv.DbgSfxVolume - 1) < 1e-6 && Math.Abs(gv.DbgMusicVolume - 0.75) < 1e-6);
            bool ap0 = gv.DbgShowAutoplay;
            gv.DebugClickButton("settings_autoplay");
            Check("autoplay switch flips", gv.DbgShowAutoplay != ap0);
            bool sr0 = gv.DbgShowRoutes;
            gv.DebugClickButton("settings_routes");
            Check("show routes switch flips", gv.DbgShowRoutes != sr0);
            gv.DebugClickButton("settings_routes");
            if (gv.DbgShowAutoplay) gv.DebugClickButton("settings_autoplay");
            gv.DebugClickButton("overlay_back");
            Check("settings closed; autoplay off and routes on", !gv.DbgShowAutoplay && gv.DbgShowRoutes && gv.DbgMenuOverlay == 0);
            Check("45 levels carry the original _Top overlay art", gv.DbgTopArtCount == 45);

            gv.DebugOpen(17);
            gv.DebugRender();
            Check("level 18 opens the original quote panel", gv.DbgQuoteOpen && gv.DbgHitExists("quote_close"));
            gv.DebugClickButton("quote_close");
            Check("quote panel closes", !gv.DbgQuoteOpen);
            gv.DebugOpen(16);
            Check("level 17 has no quote panel", !gv.DbgQuoteOpen);

            Store.Data.ShowAutoplay = true;
            gv.DebugOpen(5);
            gv.DebugRender();
            Check("level 6 asks to turn autoplay off when it is enabled", gv.DbgAutoplayDialog && gv.DbgHitExists("autoplay_off"));
            gv.DebugClickButton("autoplay_off");
            Check("turning autoplay off closes the dialog and saves it", !gv.DbgShowAutoplay && !gv.DbgAutoplayDialog);
            Store.Data.ShowAutoplay = true;
            gv.DebugOpen(0);
            gv.DebugResetSave();
            PlanAll(gv);
            gv.DebugAdvancePlanning(60);
            Check("autoplay starts the run once every car is ready", gv.DbgRunning);
            gv.DebugRewind();
            gv.DebugAdvancePlanning(2);
            Check("rewind stops the run and does not re-trigger autoplay", !gv.DbgRunning && !gv.DbgResultShown);
            Store.Data.ShowAutoplay = false;

            SayUi($"summary: pass={pass} fail={fail}");
        }
        catch (Exception ex)
        {
            SayUi("EXCEPTION " + ex);
            SayUi($"summary: pass={pass} fail={fail}");
        }
        if (!string.IsNullOrEmpty(outFile))
        {
            var fi = new FileInfo(outFile);
            if (fi.Directory != null) Directory.CreateDirectory(fi.DirectoryName!);
            File.WriteAllText(outFile, Log.ToString());
        }
    }

    // ------------------------------------------------------------------ headless self-test
    public static void RunSelfTest(string outFile)
    {
        try
        {
            ResetSaveFile();
            var gv = new GameView { Width = GameView.W, Height = GameView.H };
            gv.DebugBoot();
            if (gv.DbgLevel == null)
            {
                // boot doesn't open a level; load catalog stats through a first open
            }

            Say("Traffic Wonder self-test " + DateTime.Now.ToString("u"));
            Say("levels in catalog: " + (gv.DbgLevel == null ? "n/a" : "ok"));

            int totalCars = 0, unreachable = 0, noArt = 0, wins = 0, crashes = 0, fuelOut = 0, timeouts = 0, notReady = 0;
            var lines = new StringBuilder();

            for (int n = 0; n < 75; n++)
            {
                gv.DebugOpen(n);
                var lv = gv.DbgLevel;
                if (lv == null) { Say($"level {n}: FAILED TO LOAD"); continue; }
                if (lv.Index != n) Say($"level {n}: index mismatch {lv.Index}");
                bool hasArt = gv.DbgHasArt;
                if (!hasArt) noArt++;

                int planned = 0;
                foreach (var c in gv.DbgCars.ToList())
                {
                    if (c.IsAI) continue;
                    totalCars++;
                    var path = ShortestRoute(lv, c);
                    if (path.Count < 2) { unreachable++; Say($"level {n}: car {c.Index} ({c.DisplayName}) unreachable"); continue; }
                    gv.DebugRouteCar(c.Index, path.ToArray());
                    if (gv.DbgCarReady(c.Index)) planned++;
                }
                if (planned == 0) { Say($"level {n}: no player cars"); continue; }
                double plannedFuel = gv.DbgPlannedFuel;
                int bioCars = gv.DbgBioPlanCars;

                bool started = gv.DebugStartRun();
                if (!started) notReady++;
                int frames = 0;
                while (gv.DbgRunning && frames < 30000)
                {
                    gv.DebugStep(1);
                    frames++;
                }
                string outcome = gv.DbgOutcome;
                if (outcome == "Win") wins++;
                else if (outcome == "Crash") crashes++;
                else if (outcome == "OutOfFuel") fuelOut++;
                else timeouts++;
                lines.AppendLine($"L{n,2} {(hasArt ? "art" : "---")} cars={lv.Cars.Count} players={planned} fuel={lv.MaxFuel} medal={lv.MinMedalScore} frames={frames} outcome={outcome} fuelUsed={gv.DbgFuelUsed:0} saved={gv.DbgFuelSaved} boxes={gv.DbgBoxes}/{gv.DbgTotalBoxes} score={gv.DbgTotalScore} plan={plannedFuel:0} bio={bioCars}");
            }

            Say($"summary: cars={totalCars} unreachable={unreachable} levelsWithoutArt={noArt}");
            Say($"shortest-route runs: wins={wins} crashes={crashes} outOfFuel={fuelOut} timeouts={timeouts} startRefused={notReady}");
            Say("---- per level ----");
            Say(lines.ToString());
        }
        catch (Exception ex)
        {
            Say("EXCEPTION " + ex);
        }
        if (!string.IsNullOrEmpty(outFile))
        {
            var fi = new FileInfo(outFile);
            if (fi.Directory != null) Directory.CreateDirectory(fi.DirectoryName!);
            File.WriteAllText(outFile, Log.ToString());
        }
    }
}
