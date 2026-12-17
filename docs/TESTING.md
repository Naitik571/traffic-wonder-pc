# Testing

Everything is verified without a browser, using two command-line switches on the exe itself.

## 1. Headless self-test — `--selftest`

```powershell
$env:TW_SAVE_DIR = "work\savedata"          # keep test saves inside the project
dist\TrafficWonder\TrafficWonder.exe --selftest work\selftest.txt
Get-Content work\selftest.txt -TotalCount 8
```

What it does (`SelfTest.RunSelfTest`):

1. Clears the save for the test run.
2. For each level 0…74: opens it, checks the index, records whether art exists.
3. For every coloured car, plans a **shortest route by BFS** to a destination of its colour,
   respecting the original's first-move rule (the spawn knot cannot be the first step; coming
   back to the start knot later is allowed and opens the spawn knot) and applies it with
   `DebugRouteCar` (which rebuilds the spline and `Ready`).
4. Starts the run (`DebugStartRun`) and steps single ticks until an outcome or 30 000 ticks.
5. Writes a per-level line: `Lnn  art|---  cars  players  fuel  medal  frames  outcome  fuelUsed  saved  boxes  score`.

**How to read the result**

| Field | Expected |
|---|---|
| `unreachable=0` | every coloured car has at least one route to its own colour building |
| `startRefused=0` | every level had all cars ready after the BFS plan |
| `timeouts=0` | every level reached Win / Crash / OutOfFuel |
| `outcome=Crash` | **normal** for the naive shortest routes — independent shortest paths cross each other. Only levels with non-crossing shortest paths end in `Win`. |

Latest run (2026-12-15, build tree and `dist`): 75/75 loaded, `cars=275 unreachable=0
levelsWithoutArt=30`, `wins=5 crashes=70 outOfFuel=0 timeouts=0 startRefused=0`.
Wins: levels 1, 2, 3, 64, 66 (0-based 0, 1, 2, 63, 65). Level 1: 356 ticks, fuel 886/1000,
score 114 (medal 100) — a complete, valid result.

## 2. Screenshot harness — `--shot`

```powershell
dist\TrafficWonder\TrafficWonder.exe --shot work\shots           # all scenarios
dist\TrafficWonder\TrafficWonder.exe --shot work\shots menu      # just one
```

Renders scenarios offscreen with `RenderTargetBitmap` using the real `OnRender` path and
saves 1166×768 PNGs. Scenarios (`SelfTest.RunShots`):

| File | Shows |
|---|---|
| `menu.png` | main menu: original background + animated traffic, original `MainMenuAsset` panel art (logo, SINGLE PLAYER / LEADERBOARD / HELP & INFO / SETTINGS), social icons, EXIT |
| `menu_records.png` | LEADERBOARD button → local RECORDS overlay (overall score, cleared, medals, 2-column level list, pager) |
| `menu_settings.png` | SETTINGS button → settings overlay (master / sounds / music volume sliders at 100 / 100 / 75%, master sound, tutorial hints, autoplay, show routes switches) |
| `levels_p1/p2/p5.png` | CHALLENGES level select pages 1, 2, 5 over the menu-map city (overall score pill, 5×3 grid, locks, medals, "no art" badges) |
| `help.png` | how-to-play overlay (light glass panel) |
| `fatal.png` | fatal-error screen |
| `level1_fresh.png` | level 2 on a fresh save, **no routes**: the player car visible at its start knot, "Press the yellow car to draw its route." balloon pointing at it |
| `level2_fresh.png` | level 3 on a fresh save, **no routes**: both player cars visible at their starts |
| `level0_plan.png` | level 1 with routes drawn and one car hovered (route + tag) |
| `level0_run.png` | level 1 after 90 ticks |
| `level0_result.png` | level 1 result card (Win): "WELL DONE!", fuel saved, score required for medal, boxes, TOTAL, RETRY / NEXT / LEVELS |
| `level15_hands.png` | level 15 with two stop hands placed on the map |
| `level36_run.png` | level 37 (traffic lights) running, 140 ticks |
| `level40_run.png` | level 41 running |
| `level50_fallback.png` | level 51 procedural map, routes drawn |
| `level50_run.png` | level 51 running |
| `level0_paused.png` | level 1 running, then STOP pressed: PAUSED badge, `▶ RESUME` button, cars frozen |
| `level0_dry.png` | level 1 with a forced 500-fuel tank, stepped until `no fuel`: red gauge + glow, cars coasting, `OutOfFuel` result card |
| `level0_confirm.png` | level 1 with a route, Reset pressed: modal "Reset this level?" dialog |
| `level0_rewind.png` | level 1 run 140 ticks then Rewind: routes still drawn, cars back at their starts, full tank |
| `level15_placing.png` | level 15 in stop-hand placement mode: pulsing blue rings on valid junctions, hint bar, highlighted stop-hand button |
| `level3_crash.png` | level 4 with crossing routes: the simulated crash and its result card, plus the one-time "you can press Rewind" hint banner |
| `level17_quote.png` | level 18 opens with the original quote panel ("Anyone who has never made a mistake…") over the level |
| `level5_autoplay.png` | level 6 with `ShowAutoplay` on: the "Turn off autoplay?" question dialog |

`work\shots\shot_log.txt` lists what was written (or the exception if something failed).

Look for: route colours matching car colours, arrowheads on destinations, stop-hand glyphs
(solid white = unused, dimmed = used), traffic lights reflecting `_lightOn`, the floating
navy pill HUD (top-left `#N · title · medal`; top-right BEST/SCORE, boxes, medals, `?`;
bottom strip fuel pill, `#N | reset | list`, `x1 x2 x4` with cyan active glow, rewind + green
▶; pink round stop-hand button with count badge above the fuel pill), the dry state reading
`no fuel` (never a negative number), tutorial balloons, and the light-glass result card /
CHALLENGES / menu overlays.

Note: the screenshot harness renders `OnRender` offscreen; it does not click buttons. The
fuel / hand / reset scenarios drive the state through `GameView.Debug.cs` hooks
(`DebugPause`, `DebugFuelLimit`, `DebugStartRun`/`DebugStep`, `DebugRequestReset`,
`DebugRewind`, `DebugPlaceHandMode`). To exercise the **real hit-testing path** use `--uitest`
below.

## 2b. Click-driven UI harness — `--uitest`

```powershell
$env:TW_SAVE_DIR = "$PWD\work\uidata"
dist\TrafficWonder\TrafficWonder.exe --uitest "$PWD\work\uitest.txt"
Get-Content work\uitest.txt
```

Drives the HUD the same way a real click does: each frame is rendered so `_hits` is filled,
then the click is dispatched at the registered rectangle's centre through `HitAt` → `HandleHit`
(buttons, confirm dialog) or `HandleCanvasDown` (knots / canvas). Expected last line:
`summary: pass=69 fail=0`. It covers, on the published build:

- Menu: `menu_single` / `menu_leader` / `menu_helpinfo` / `menu_settings` / `menu_exit` are
  registered; SETTINGS opens, its sound toggle flips mute and its hints toggle flips
  `ShowHints`, back returns; LEADERBOARD opens the records overlay and the pager advances;
  HELP & INFO opens and `helpclose` returns; SINGLE PLAYER → CHALLENGES → `backmenu` → menu.
- `g_go` starts the run; fuel is consumed; the gauge equals `budget − used`.
- `g_go` again pauses (`_paused`), `DebugStep` advances nothing while paused, `g_go`
  resumes and fuel moves again.
- `g_reset` / `R`: run stops, route kept, full tank restored.
- `g_wipe` / `Delete`: nothing drawn → no dialog; with a route → modal dialog; clicks behind
  it are ignored; Cancel keeps the route; Yes wipes routes and the level's recorded
  score/boxes/hands while keeping `Finished`. `Esc` cancels the dialog.
- `g_hand` → click a valid junction places a hand, placement ends, budget counts it, clicking
  the hand or right-clicking removes/refunds it; a click > 100 px from any valid junction
  places nothing; placing a hand during a run rewinds the run.
- A 500-fuel tank ends `OutOfFuel`, gauge reads `no fuel` / 0, the out-of-fuel hint is shown
  once and saved.
- A crossing-route crash shows the rewind hint once and the result card's **Try again**
  rewinds keeping the routes.
- SETTINGS: the volume slider rows register 5 click zones each (`settings_master:0..4`,
  `settings_sfx:0..4`, `settings_music:0..4`); clicking a zone sets 0 / 0.25 / 0.5 / 0.75 / 1
  and restores 1 / 1 / 0.75; `settings_autoplay` and `settings_routes` flip
  `ShowAutoplay` / `ShowRoutes` and persist; back returns to the menu.
- 45 levels load a `_Top` overlay (`DbgTopArtCount`).
- Level 18 (`index 17`) opens the quote panel with `quote_close`; clicking it closes it;
  level 17 has none. Level 6 with autoplay on shows the question (`autoplay_off` turns
  autoplay off, saves, closes). With autoplay on, planning all routes then advancing frames
  starts the run by itself; Rewind stops it and does not re-trigger autoplay.

## 3. What the harness cannot prove

- That each level is **winnable** with the intended routes and that the medal score is
  reachable. Needs manual play or a solver.
- Collision feel vs the original (the port now uses the AS3's 5-point hit pentagons, but
  still not the original's per-pixel bitmap test).
- Audio and input feel.
- Real-window rendering: DPI scaling, layout at the actual window size, mouse-coordinate
  mapping under the `Viewbox` and drag-drawing (`OnMouseMove`) are not covered by `--uitest`,
  which dispatches already-canvas-space points. Try those by hand once per release.

## 4. Manual smoke checklist (2 minutes)

1. Launch the installed **Traffic Wonder** shortcut (or `dist\TrafficWonder\TrafficWonder.exe`); menu music plays, traffic moves behind the panel.
2. **Play** → page 1 shows only level 1 unlocked → click level 1.
3. Drag from the yellow car to the yellow-roofed building; the route snaps and the tag says
   "Ready". Press **GO**. Car drives, arrives, result card shows a score ≥ 100 and a star.
4. **Next level** opens level 2; level 1 now shows its score and star in the level select.
5. Close and reopen the exe: level 1 still finished, level 2 unlocked.
6. Open help (`H`), close with `Esc`; mute with `M` and confirm the button text changes.
7. Level select → **Unlock all levels** → open level 37 (art), level 51 (fallback) and level 75.
8. Open a never-played level (e.g. 4): the player car(s) are visible at their start knot(s) with
   no route drawn; drag a route from one to confirm drawing works from a parked car.

## 5. Regression fixtures

None stored yet. When real solutions are found during play-testing, record them as
`{level, per-car knot lists, expected outcome/score}` in `work/fixtures/` and extend
`--selftest` to replay them (see `ROADMAP.md`).
