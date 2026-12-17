# Status

> **Historical working notes** from the original build sessions, kept for context. Paths such as
> `work\`, `extracted\` and `opencode.json` refer to scratch files from that time and are not
> part of this repository. See the repo `README.md` for the current layout.

_Last updated: 2026-12-17_

## TL;DR

The native port **works end to end**. `dist\TrafficWonder\TrafficWonder.exe` is a
self-contained Windows desktop build with menu, level select, all 75 levels, route drawing,
the 50 Hz simulation, stop hands, traffic lights, boxes, biodiesel, bridges, medals, results,
saving and sound. 45 levels show original art; the other 30 use a labelled procedural
fallback. A headless self-test and screenshot harness exist for verification.

**2026-12-17 (late):** the known differences were closed out — sprite-accurate collision
(`YoCar.updateHits` shapes), original exported art (cars, trucks, boxes, garages, traffic
lights with live countdown, destination colour plates on the fallback levels, baked
`Level{n}_Top` overlays on 45 levels; `tools\clean-sprites.ps1` strips the green backdrop),
grouped sound mixer with master / sounds / music volumes and the original planning / run /
result cue sequence, SETTINGS with the three sliders + autoplay + show-routes switches,
clickable social icons, the quote panel before every 4th level from #18, the level-6 autoplay
question, per-level tutorial captions, stop-hand red badge on CHALLENGES cards, `dist\TrafficWonder-pc.zip`
(97.5 MB). Build is clean; self-test unchanged, 26 screenshots, `--uitest` 69/69 pass.
Still not play-tested by hand; levels 46–75 art left to the user.

**2026-12-17 (evening):** the main menu was rebuilt with the original `MainMenuAsset`
artwork (symbol 950 frame 1: logo panel, FOUR buttons, social icons, EXIT) over the original
background and its live driving traffic, the other screens were wired to the TalkAndroid video
findings (navy floating-pill HUD, light-glass result card "WELL DONE!", CHALLENGES level
select, records + settings overlays, tutorial balloons, light-glass help). Build is clean;
self-test, 24 screenshots and `--uitest` (53 checks, pass=53 fail=0) pass. **Still not
play-tested by hand** (see "Paused / next steps"). Levels 46–75 art is the remaining open
product decision for the user.

Earlier the same day: fuel, stop hands, pause, rewind and reset were re-checked line-by-line
against the decompiled AS3 (`YoMap.as`, `YoCar.as`, `YoUIConsole.as`, `YoKnot.as`) and the port
was corrected + wired to the HUD (details in "Completed → 2026-12-17 fidelity pass").

## Completed

### Reverse engineering & data (earlier phase)
- APK analysed: AIR launcher + `libCore.so` + `assets/TrafficWonderAndroid.swf`.
- SWF rebuilt from its header-stripped zlib body → `work/TrafficWonder.swf` (43,564,538 bytes).
- FFDec 26.6.0 export to `extracted/_raw/`: 360 `.as` scripts, 1259 images, 917 SVG shapes,
  79 MP3s, 1 TTF, 76 binaryData level blobs, 133 texts, 91 frames.
- Normalised JSON: `extracted/levels/level_00..74.json`, `index.json`, `mainmenu.json`
  (148 knots, 7 AI cars), `extracted/data/quotes.json`.
- `GAME_RULES.md` (~1000 lines): rules, constants, tick order, 75-level appendix.
- Graph overlays drawn over game art proved coordinates are 1:1 (`work/overlays/`).
- Dataset totals: 75 levels, 403 cars, 4570 knots, 35 traffic lights in 12 levels,
  111 stop-rule knots, 227 boxes, 19 bridges, 46 garages.

### Native application (`app/TrafficWonder`, C# / .NET 8 WPF)
- Project scaffolding, manifest (PerMonitorV2 DPI), single custom-drawn `GameView` on the
  original 1166×768 canvas inside a `Viewbox`.
- Data loading from `data/` beside the exe (`Catalog`, `System.Text.Json`).
- Main menu with original background, animated menu-map traffic and navigation.
- Level select: 5 pages × 15 cards, lock/medal/score/fuel/light badges, unlock-all toggle.
- Help overlay, fatal-error screen.
- Level canvas: original art or fallback road network, destinations, boxes, garages, bridges,
  stoppable-junction rings, stop hands, traffic lights, cars, planned routes with arrowheads.
- Route drawing: press-drag from car, progressive snapping, back-track pop, destination snap
  within 64 px, right-click clear, undo key, route persistence per level.
- Simulation at fixed 50 Hz with 1×/2×/4× accumulator:
  - `execute` speed priority chain: fuel coasting → red light → stop hand (30 ticks) →
    braking (`dea`) → accelerate.
  - per-segment curve braking and stop-rule braking using `ComputeCurves` (turn at the end
    of each segment / 0.7π).
  - AI cars follow `path`, start at `pos` along the first segment, loop `loops` times.
  - front-axle triggers: box collection (10 000 pts, 30-tick pause), stop hand use, biodiesel
    re-base, traffic-light arm, bridge crash-layer flip.
  - traffic light state machine (init yellow when green counter ≤ 50, yellow→red→green).
  - fuel: `round(distance × carCC + 100 × hands × carCC)`, biodiesel formula, planning-time
    penalty already included after a hand is used in a run.
  - collision: OBB SAT with `minCrashDistance` pre-check, AI–AI ignored, layers respected.
  - outcomes: Win (all coloured cars ready + arrived), Crash, OutOfFuel (cars coasted to 0).
- Results: fuel saved, boxes, hands, animated total, medal test, records/new-best, unused
  hands pruned, unlocks, sounds; next-level / replay / levels buttons.
- Save system with writable-folder fallback (`AppPaths.DataDir`): `%APPDATA%` → `%LOCALAPPDATA%`
  → `<exe>\save` → `%TEMP%\TrafficWonder`; override with `TW_SAVE_DIR`.
- Crash logging to `crash.log` in the same folder + friendly message box.
- Sound via WPF `MediaPlayer` (MP3 cues keyed by `_snd_*` fragments, looped menu/level music,
  mute persisted).
- Debug/verification harness: `--shot <dir> [name]`, `--selftest <file>`.
- Build tooling: `build.ps1` (folder publish, `-Fast`, `-SingleFile`, `-NoVerify`),
  `app/NuGet.config` pinning packages to `work/nuget-packages`,
  `Play Traffic Wonder.cmd`, `opencode.json` (auto-approval + instructions list).
- Documentation set (this folder).

### 2026-12-17 fidelity pass — fuel, stop hands, pause, rewind, reset (code complete, not play-tested)

Re-derived from AS3 and applied (see `GAME_RULES.md` §3.1, §3.2, §4.1–4.2, §5.4, §7.4 and
the new §10 "Port notes: fuel, stop hands, pause, rewind, reset"):

- **Fuel accumulation** — `_fuelUsed += Math.Floor(car.GetFuel(false))` each tick
  (`uint(getFuelConsummation(false))`); `fuelUsed` is rebuilt from each car's cumulative
  `pathProgress` every tick, so it is a total, not an increment. `fuelSaved` on the result
  is `max(0, (int)fuelMax − (int)fuelUsed)`.
- **"no fuel" state** — `_fuelRemains` is cleared once `fuelMax <= fuelUsed` in a tick and
  plays `_snd_out_of_fuel_`. From the next tick every player car takes the coast branch
  (`speed *= 0.972`, cut to 0 at ≤ 0.05) and skips lights, stop hands and braking; fuel
  keeps accruing but the display stops. The run ends with `OutOfFuel` when fuel is dry and
  the sum of player speeds is 0. AI cars are never affected.
- **Fuel gauge rewritten** — shows fuel **left** (`fuelMax − fuelUsed`, truncated to int),
  the literal words **"no fuel"** once dry, red border + pulsing glow (original
  `fuelglowred`) while dry. Before GO it shows the full tank.
- **Stop hands** — `g_hand` HUD button: click to enter placement mode (budget check →
  `_snd_confirm_no_` if none left), valid junctions (`type <= 1`, ≥ 2 links, no hand yet)
  get pulsing blue rings, click within **100 px** places a hand (`_snd_stophand_in_`), click
  an existing hand (28 px) removes it (`_snd_stophand_out_`), right-click places/removes at
  the cursor, right-click or Esc leaves placement mode (`_snd_stophand_off_`). Hand still
  triggers once, on the first player car crossing it: `StopHandCounter = 1`, `StopHandUsed++`,
  `_snd_stophand_pass_`, costs `100 × carCC` for that car. Placing/removing while planning is
  allowed; during a run only hand edits on the map are accepted, and clicking the hand button
  during a run is ignored.
- **GO / STOP / RESUME** — while running, the button (or Space) toggles `_paused`
  (`TrafficWonderApp.paused`): the tick does nothing while paused; label becomes
  `RESUME`; a "PAUSED" badge is drawn. A fresh GO resets the run state.
- **Rewind** (`g_reset` button, `R`, or the result card's Retry/Replay) — `_snd_reset_` +
  full run reset, keeping routes, stop hands and records.
- **Reset** (`g_wipe` button, `Delete`) — original `resetClick`: if nothing is drawn and no
  hand is placed, only `_snd_click_`; otherwise rewinds and opens a modal confirmation
  dialog with the original text ("Be aware, all progress on this level including score will
  be lost. Are you sure you still want to do this?"), `_snd_confirmation_`; **Cancel**
  (`_snd_confirm_no_`, Esc) or **Yes, reset everything** (`_snd_confirm_yes_`, Enter) which
  clears every player route + hand, saves, and zeroes `FuelSaved/Boxes/ShUsed/BestScore`
  while keeping `Finished` (so unlocked levels stay unlocked). The dialog blocks every click
  behind it.
- **HUD buttons** — Rewind, Reset, Stop hands and GO/STOP are now all rendered and clickable
  (`g_reset`, `g_wipe`, `g_hand`, `g_go`); previously only Reset and GO existed and none of
  the above was reachable.
- **Help overlay** rewritten for the above; keys row: Space GO/STOP/RESUME · R rewind ·
  Delete reset level · 1/2/3 speed · Backspace/Z undo · Esc back/cancel · M mute · H help.
- **Debug hooks + shots** — `GameView.Debug.cs` gained `DbgFuelMax/DbgFuelRemaining/
  DbgFuelRemains/DbgPaused/DbgConfirmWipe/DbgPlacingHand/DbgLevelHands/DbgPlannedFuel`,
  `DebugFuelLimit`, `DebugPause`, `DebugRewind`, `DebugRequestReset`, `DebugConfirmReset`,
  `DebugPlaceHandMode`, `DebugPlaceHandNear`, `DebugRemoveHand`. `--shot` gained
  `level0_paused`, `level0_dry`, `level0_confirm`, `level0_rewind`, `level15_placing`
  (21 PNGs total). `Shot()` now clears any forced fuel limit first so it cannot leak
  between scenarios.

### 2026-12-17 continuation — biodiesel estimate, tutorial hints, click-driven UI harness

- **Planning biodiesel estimate** — `CarRuntime.PlanBioBase` (Sim.cs) is set in
  `RebuildPlayerPlanned` to `(distance to the first garage knot on the route − car length) ×
  carCC`, cleared when there is no route; `GetFuel(planning: true)` then returns
  `round(PlanBioBase + (temp − PlanBioBase) × 0.1 + penalty)` like `getFuelConsummation(true)`
  with `bioDieselCounter > 0`. Simplification: the first garage is the base (the original's
  `+200`/`bioDieselCounter` re-base is not done a second time). `--selftest` now logs
  `plan=<planned fuel> bio=<cars whose plan passes a garage>` per level; on the winning
  levels `plan` equals `fuelUsed` exactly (0, 1, 2, 63, 65), and garage levels report
  `bio=1..5`.
- **Fuel tag colours** — red when `PlannedFuelTotal() ≥ _fuelMax`, green when the selected
  car's plan passes a garage, grey otherwise (matches `updateMiniGasCounter`).
- **One-time tutorial hints** — `IN_ORDER_TO_SAVE_FUEL` (levels 1–15 except 9, when the tank
  runs dry) and `YOU_CAN_PRESS_REWIND` (levels 1–15, first crash) show a 420-frame flash
  banner once per profile; `SaveData.ShowOutfuelBalloon` / `ShowRewindBalloon` (default
  true). Text is a short paraphrase; the original art balloons are not drawn.
- **Click-driven UI harness `--uitest <file>`** — `SelfTest.RunUiTest` renders a frame (so
  `_hits` is filled) and dispatches clicks at the registered hit rectangles through the real
  `HitAt` → `HandleHit` / `HandleCanvasDown` path via `DebugClickButton(col)`,
  `DebugClickKnot`, `DebugMouseDownAt`. 41 checks: GO/STOP/RESUME, fuel used/remaining,
  Rewind (button + `R`), Reset + modal dialog (Cancel, Yes, Esc, clicks behind ignored),
  stop-hand placement (button → junction click, 100 px miss rule, right-click toggle, budget
  count/refund, placing during a run rewinds), 500-fuel `OutOfFuel` + hint once, crash + hint
  once + result-card Try again. Result on `dist`: **pass=41 fail=0**.
- `DebugStep` now mirrors `AdvanceGame`'s `_paused` early-out (it had been ticking while
  paused, which the harness caught); `--shot` gained `level3_crash` (22 PNGs total).
- Docs: `GAME_RULES.md` §4.3 and §10 rows updated; `TESTING.md` §2b (`--uitest`) and §3
  updated; `HANDOFF.md` commands and source map.

### 2026-12-17 (late) — known differences closed out (sprites, collision, audio mixer, settings, dialogs)

- **Collision** — ported `YoCar.updateHits` / `checkCollisionAgainstCar` /
  `checkLinesIntersections` / `Utils.checkLineIntersection` (5-point hit pentagons per car,
  `TruckHead` pentagon for trucks, `CrashLayer` equality, AI–AI ignored, `minCrashDistance`
  pre-check); car frames follow `Car` frame = `type + 1` (level 41 special-cases: index 1 →
  frame 49, 0/2 → 50) and trucks draw `TruckHead` frames 1–8 at the front axle plus the
  trailer frame 33–40.
- **Original art** — FFDec export of `sprites\*` (cars, trucks, boxes, garages, traffic
  lights, destination colour plates, route/UI glyphs) and baked `Level{n}_Top` overlays
  (`top\top0..44.png` + `top_art.json` with world position, size, child names) via
  `tools\export-art.ps1`. `tools\clean-sprites.ps1` (called by it) flood-fills the opaque
  green backdrop FFDec bakes into `car\*` / `truck\*` from the border and de-spills the fringe.
  `Catalog.GetSprite` / `Catalog.GetTopArt` load them (options cached, `OnLoad`). Game draws
  `_Top` above cars of layer 0 / below layer 1; traffic lights show `light` frame `on+1`
  under a mask so the countdown is the live `floor(counter*0.02)+1`; destination buildings
  are baked in `_Top` (as `YoLevels.setLevel` uses the named clip), `buildcol` colour plates
  only on the 30 levels without `_Top`.
- **Sound** — `Sound.cs` rewritten as grouped mixer: `MasterVolume` / `SfxVolume` /
  `MusicVolume` (defaults 1 / 1 / 0.75, persisted in `SaveData.MasterVolume` etc., set via
  `Sound.SetVolumes`), one-shot `Play` / `PlayArrival` / `PlayBox(i)` / `PlayResultMedal`, loop
  channels (`StartLoop`, `StopLoop`, `StartRunMusic(level, ready)` picking
  `_snd_music{1|2|3}_cars{ready}_` with the original level bands <26 / ≥60 → 1, <46 → 2,
  else 3, `StartPlanningLoop`, `StopPlanningLoop`), fades via `DispatcherTimer`.
- **Settings** — `RenderSettingsOverlay` rewritten: three volume sliders (master / sounds /
  music, 5 click zones each, ids `settings_master|sfx|music:0..4`), toggles `settings_sound`,
  `settings_hints`, `settings_autoplay`, `settings_routes`; handlers in `HandleMenuHit`.
- **Menu** — `menu_facebook` / `menu_twitter` hit rects + hover highlight, `menu_support`;
  `OpenLink` opens the original pages (Facebook, Twitter) or `mailto:`.
- **Original flow** — quote panel (`RenderQuotePanel`, `quote_close`) on levels where
  `n >= 17 && (n-1) % 4 == 0`, opening with `_snd_balloon_`, closing with `_snd_balloon_hide_`;
  level-6 autoplay question (`RenderAutoplayDialog`, `autoplay_keep` / `autoplay_off`,
  `_autoplayDialog = Index == 5 && ShowAutoplay`); `CheckAutoplay()` auto-starts the run when
  every coloured car has been ready for 35 frames with `ShowAutoplay`; modal keys in
  `OnKeyDown`; result card sound phases (`OnScoreCountEnd`, `UpdateResultSounds`) with
  `_snd_score_panel_`, `_snd_start_count_up_` / `_snd_best_result_`, box / medal / end-count-up
  cues; `FinishRun` crash cue `_snd_finish_`, win `_snd_score_panel_`; `quote_close` and
  autoplay dialog gate every other click.
- **Tutorial captions** — `LevelHint` paraphrased `YoBalloon` captions for levels 2, 3, 4, 7,
  8, 10, 12, 13, 15, 20, 36 shown as banner balloons (and the autoplay hint on level 6).
- **CHALLENGES** — red corner badge on finished cards that used a stop hand (frames 3/5).
- **Harness** — `DebugAdvancePlanning`, new debug props (`DbgQuoteOpen`, `DbgAutoplayDialog`,
  `DbgMasterVolume`, `DbgSfxVolume`, `DbgMusicVolume`, `DbgShowAutoplay`, `DbgShowRoutes`,
  `DbgTopArtCount`), `--uitest` grew to 69 checks, `--shot` gained `level17_quote` and
  `level5_autoplay` (26 PNGs). `Catalog` now reads `quotes.json` as a plain JSON array.
- **Packaging** — `dist\TrafficWonder-pc.zip` (97.5 MB) generated from `dist\TrafficWonder`.
- **Build** — `build.ps1` self-test launch switched to `cmd /c start "" /wait` (CreateProcess)
  so a freshly published unsigned exe does not pop the SmartScreen dialog and block the build.

### 2026-12-17 (evening) — original main-menu rebuild + video findings wired in

- **Menu art shipped** (cropped from `work\menu-export\...\1.png`, 1852×1016): 
  `extracted\data\art\menu_panel.png` (427×542, crop (466,170)-(892,712): logo + the four
  button plates), `menu_social.png` (Twitter/Facebook), `menu_exit.png` (EXIT); csproj Content
  + `Catalog.GetMenuArt(name)` (cached, `BitmapCacheOption.OnLoad`), fields
  `_menuPanelArt/_menuSocialArt/_menuExitArt` in `GameView` (loaded in `Start()` **and**
  `DebugBoot()`), fallback panel kept if the PNGs are missing.
- **Menu layout** — `RenderMenu` draws the background, the still-animating `mainmenu.json`
  traffic, social icons (top-right, art only), EXIT (bottom-right), the panel art mapped with
  scale 0.85 and centred at (583,396) (panel ≈ 29 % of canvas width, original `mc` centred on
  screen centre), hover highlights. Hit rects over the four plate rows:
  `menu_single` → `GoLevels()`, `menu_leader` → RECORDS overlay, `menu_helpinfo` → help,
  `menu_settings` → SETTINGS overlay; `menu_exit` → quit. Menu traffic spawns avoid the panel.
- **RECORDS overlay** (`_menuOverlay == 1`) — overall score pill, levels cleared / medals
  pills, 2-column list of all 75 levels' best scores + medal ribbons, `records_prev` /
  `records_next` pager (14 per page), `overlay_back`.
- **SETTINGS overlay** (`_menuOverlay == 2`) — `settings_sound` (same as `M`),
  `settings_hints` → `SaveData.ShowHints` (both one-time hint flags together), note that the
  original autoplay/route switches and separate volume bars are not reproduced.
- **CHALLENGES level select** — light glass panel (dark teal header), `«` back, `unlock all`,
  overall-score pill, 5×3 grid of navy cards (number/title/fuel/medal/lock), `« n to m »`
  pager; floats over the menu-map city and the traffic keeps moving on `Screen.Levels`.
- **HUD restyled** (`GameView.RenderHud.cs`; all existing hit ids kept): top-left
  `#N · title · medal` pill; top-right `BEST/SCORE/TOTAL` pill, box counter, medal counter,
  `?` help; bottom strip fuel pill (can icon, remaining / red `no fuel` + pulse, tank bar),
  `#N | reset (g_wipe) | list (g_back)`, `x1 x2 x4` (`g_s1/2/4`, cyan glow on active),
  rewind (`g_reset`) + green ▶ / white ■ (`g_go`); pink round stop-hand button (`g_hand`) with
  count badge above the fuel pill. In-game world clip now full canvas; fuel tag clamp top 104.
- **Tutorial balloons** (`DrawBalloon`) — "Press the yellow car to draw its route." (pointing
  at the yellow/first player car while no route exists), "Press play to start the car driving
  along the path." (pointing at the play button when all cars are ready and `!_hasRun`),
  stop-hand hover hint.
- **Result card** — light glass panel, `WELL DONE!` (win) / `CRASH!` / `OUT OF FUEL!`,
  `fuel saved : [icon] n` + medal ribbon, `score required for medal : n` (green), `boxes
  collected`, `TOTAL`, bars RETRY/NEXT/LEVELS (`r_replay`, `r_primary`, `r_levels`); the old
  duplicate bottom-right Result buttons were removed. Help overlay restyled to the same light
  glass panel; text says "pulsing blue rings".
- **Fixed** — mojibake dashes/`·`/`▶` in `GameView.Play.cs` + `GameView.RenderGame.cs`;
  name tag no longer overlaps the fuel tag (raised for the selected car, hidden while the car
  has no route); placement hint bar no longer clips; `PlanningState` now also returns the
  prompt car's screen point.
- **Harness** — `--shot` gained `menu_records`, `menu_settings` (24 PNGs); `--uitest` grew to
  53 checks (menu buttons registered, SETTINGS open/toggle sound/toggle hints/close,
  LEADERBOARD overlay + pager, HELP & INFO open/close, SINGLE PLAYER → CHALLENGES → back);
  `DebugShow` accepts `menu_records`/`menu_settings`, resets `_menuOverlay`; `DbgScreen`,
  `DbgMenuOverlay`, `DbgHelpOpen`, `DbgRecordsPage`.

## Verified

| Check | Result |
|---|---|
| `dotnet build -c Release` | Build succeeded, 0 errors, 0 warnings |
| `TrafficWonder.exe --selftest` (build tree and `dist`) | 75/75 levels load; 275 player cars, **0 unreachable**; every level starts; outcomes: 5 wins / 70 crashes / 0 out of fuel / 0 timeouts using naive shortest routes (crashes are expected because shortest routes cross). Winners: levels 1, 2, 3, 64, 66 (indices 0, 1, 2, 63, 65). |
| `TrafficWonder.exe --shot` | 16 PNGs render correctly in `work/shots/` (menu, 3 level-select pages, help, fatal, fresh unrouted levels 2 & 3, level 1 plan/run/result, level 15 hands, levels 37 & 41 running, level 51 fallback plan/run) |
| `--shot` after the 2026-12-17 pass | 21 PNGs written, exit 0; the 5 new ones inspected visually: `level0_paused` (PAUSED badge + RESUME), `level0_dry` ("no fuel" + red glow, cars coasting), `level0_confirm` (modal reset dialog), `level0_rewind` (routes kept, cars back at start, full tank), `level15_placing` (blue rings on valid junctions + hint bar). `help.png` inspected: 5 rows fit inside the panel |
| Published `dist` build (2026-12-17) | `build.ps1` full run: 0 warnings, 0 errors; `--selftest` on `dist` exits 0, `cars=275 unreachable=0 levelsWithoutArt=30`, `wins=5 crashes=70 outOfFuel=0 timeouts=0 startRefused=0` |
| Fresh-level car visibility | `DrawCars` fix (only AI cars require a `Poly`); `--shot` scenarios `level1_fresh` / `level2_fresh` show the unrouted player car parked at its spawn |
| Level 58 vans | Route needs passing the start knot again to reach the spawn knot; app handles it (test BFS fixed) |
| `--uitest` on the published `dist` build (2026-12-17) | `summary: pass=41 fail=0` — GO/STOP/RESUME, gauge, Rewind, Reset dialog (Cancel/Yes/Esc/modal), stop-hand place/remove/100 px/run-rewind, OutOfFuel + hint, crash + hint + Try again, all through `HitAt`/`HandleHit`/`HandleCanvasDown` |
| `--selftest` plan fuel vs run fuel (2026-12-17) | Winning levels 1, 2, 3, 64, 66: `plan` equals `fuelUsed` exactly; `bio` count matches garage crossings; summary unchanged |
| `--shot` after the continuation | 22 PNGs (added `level3_crash`); inspected `level3_crash`: result card + rewind hint banner drawn |
| Build after the continuation | `build.ps1` full run: 0 warnings, 0 errors; `dist` republished; `--selftest` exit 0, summary unchanged |
| Build after the evening pass (2026-12-17) | `build.ps1` full run: 0 warnings, 0 errors; `dist\TrafficWonder` republished with `menu_panel.png` / `menu_social.png` / `menu_exit.png` in `data\art`; `--selftest` on `dist`: `cars=275 unreachable=0 levelsWithoutArt=30`, `wins=5 crashes=70 outOfFuel=0 timeouts=0 startRefused=0` |
| `--uitest` after the evening pass | `summary: pass=53 fail=0` (12 new menu / settings / records / help / level-select checks + the original 41) |
| `--shot` after the evening pass | 24 PNGs, exit 0; inspected `menu` (original logo panel + social icons + EXIT over live traffic), `menu_records`, `menu_settings`, `levels_p1/p5` (CHALLENGES glass panel over the moving map), `help` (light glass), `level1_fresh` (yellow-car balloon on the car), `level0_plan` (name tag above fuel tag, play balloon), `level0_result` (WELL DONE card, no duplicate buttons), `level0_paused`, `level0_dry`, `level0_confirm`, `level0_rewind`, `level15_placing` (hint bar fits), `level50_fallback` |
| Build after the late pass (2026-12-17) | `build.ps1` full run: 0 warnings, 0 errors; `--selftest` on `dist`: `cars=275 unreachable=0 levelsWithoutArt=30`, `wins=5 crashes=70 outOfFuel=0 timeouts=0 startRefused=0` (unchanged) |
| `--uitest` after the late pass | `summary: pass=69 fail=0` (16 new checks: volume slider steps, autoplay / show-routes switches, settings persistence, 45 `_Top` overlays loaded, quote panel open/close + absence on #17, autoplay question on #6 + turn-off, autoplay auto-start after all cars ready, rewind does not re-trigger autoplay) |
| `--shot` after the late pass | 26 PNGs, exit 0; inspected `menu_settings` (3 volume sliders with 5 click zones, master sound / tutorial hints / autoplay / show routes toggles), `level5_autoplay` (question dialog), `level17_quote` (quote panel with the original quote text), `level15_hands` (original car / truck / destination art, green-backdrop-free sprites), `level36_run` (traffic-light sprites with live countdown digit), `level50_run` (fallback: colour plates, boxes, sprites on the vector map) |
| `dist\TrafficWonder-pc.zip` | 97.5 MB zip of the published folder build for copying to another PC |

## Active

- **Paused mid-polish on 2026-12-17 at the user's request.** Code, build and `dist\` are in a
  consistent, verified state; the open items are listed under "Paused / next steps".
- `dist/` holds the **self-contained folder build** (175 MB, works everywhere, proven here).
  A single-file build (66 MB) is available via `build.ps1 -SingleFile`; it failed to start in
  the sandboxed shell because first-run extraction to `%TEMP%` was denied, but worked when
  `DOTNET_BUNDLE_EXTRACT_BASE_DIR` pointed inside the project. See `TROUBLESHOOTING.md`.

## Paused / next steps (in order)

1. **Hand play-test in a real window** (10 min): launch via
   `cmd /c "Play Traffic Wonder.cmd"`, play level 1 and 10 (stop-hand tutorial), and check
   (a) the fuel number counts down from the level's budget and never shows a negative
   number; (b) when it hits `no fuel` the cars coast to a stop and the result card appears;
   (c) the STOP HANDS button + clicking a ringed junction places a hand, costs
   `100 × carCC` extra fuel for that car, and holds the car 30 ticks; (d) STOP pauses,
   RESUME continues; (e) Rewind keeps the plan, Reset asks and then wipes routes + hands +
   the level's best score; (f) the new menu panel art, hover highlights and the
   LEADERBOARD / HELP & INFO / SETTINGS buttons, the pill HUD, the tutorial balloons and the
   "WELL DONE!" card. The button/dialog/placement/menu logic is now proven by `--uitest`
   (53 checks) — what remains is real-window feel: DPI/layout, mouse-coordinate mapping under
   the Viewbox, drag-drawing, audio.
2. ~~Fuel-tag estimate for biodiesel~~ — **done** (2026-12-17 continuation).
3. ~~Tutorial "out of fuel" / "rewind" balloons~~ — **done** as one-time flash banners
   (original art balloons not drawn; see `GAME_RULES.md` §10).
4. ~~Main menu look~~ — **done (2026-12-17 evening)**: rebuilt with the original
   `MainMenuAsset` frame-1 artwork (logo panel + four buttons, social icons, EXIT) over the
   original background and live traffic, plus RECORDS / SETTINGS overlays; see "Completed →
   2026-12-17 (evening)" and "Known gaps" §9 for the documented deviations.
5. **Levels 46–75 artwork** — still an open product decision (`ROADMAP.md` §1); fallback
   stays until the user chooses.
6. **Result card for OutOfFuel / Crash** — the original shows no congrats window on those
   outcomes (only on a win); the port shows its own result card for all outcomes. Existing
   design, unchanged unless the user objects.

## Known gaps / limitations

1. **No artwork for levels 46–75** (indices 45–74). Not recoverable from the APK. They show a
   dark-green procedural ground, drawn road network, knots and a badge. An art-reuse or
   custom-art plan is an open product decision (`ROADMAP.md`).
2. **Collision follows the AS3 shape test** (`YoCar.updateHits` 5-point hit pentagons +
   `TruckHead` pentagon + `checkLinesIntersections`, `CrashLayer`, `minCrashDistance`
   pre-check), ported in C# — it is no longer an OBB approximation. Still not the original's
   per-pixel bitmap test, so razor-thin passes may differ slightly; play-test dense levels.
3. **Sprites**: original exported frames are now drawn for cars, truck heads / trailers,
   boxes, garages, traffic lights (countdown redrawn live), destination colour plates the
   original's `BuildingColor`, i.e. only on the 30 fallback levels without `_Top`), and the
   baked `Level{n}_Top` overlays (destinations, blink markers, bridge decks; 45 levels).
   Still vector: stop-hand glyphs, route lines/arrowheads, light countdown digit mask,
   markers on fallback levels, and levels 46–75 art.
4. **Audio**: grouped mixer (master / sounds / music volumes, persisted 0..1 in 0.25 steps)
   with menu loop, planning loop, path-definition loop, per-band run music
   `_snd_music{1..3}_cars{1..6}_`, and effect cues including the score count-up / medal /
   box / result sounds. Not reproduced: per-speed music playlists and car engine sounds
   (there are none in the AS3 sound manager — only cues).
5. **Result-card extras**: on a win the port now runs the original beat sequence (score
   panel sound, best-result / start-count-up, animated total, box + medal cues, end count-up)
   and the quote panel opens before every 4th level from #18 (`YoMap` rule). No share text;
   the card also appears for crash / out-of-fuel (original shows its congrats window only on
   a win — unchanged port behaviour).
6. The self-test only proves *naive* routes run; it does not prove every level is winnable
   with the intended solution, nor that medal scores are reachable. Manual play-testing is
   the next verification step.
7. `build.ps1` was executed end to end on 2026-12-15 (build succeeded, 0 warnings, 0 errors,
   `dist\TrafficWonder` refreshed, self-test exit 0). On machines where unsigned PowerShell
   scripts are blocked, use `build.cmd` (double-click) or
   `powershell -ExecutionPolicy Bypass -File .\build.ps1`.
8. **Deliberate deviations in the 2026-12-17 pass** (all cosmetic / UI-level; the simulation
   itself follows the AS3):
   - The gas bar fill is `remaining / fuelMax` (linear, 0–100% of the level's tank). The
     original maps the *absolute* remaining amount through `fuelPercentage` (0–10000 → 70%,
     10000–20000 → 70–90%, 20000–40000 → 90–100% of the bar), which makes a 1000-fuel
     tutorial level show a 7%-full bar at the start. The number shown in the gauge is the
     original's (`uint(fuelMax − fuelUsed)` / `"no fuel"`).
   - Removing a placed hand by left-clicking it (28 px radius) and right-click on the map to
     place/toggle a hand are port conveniences; the original only places via the hand button
     + next click (100 px) and removes by clicking the hand.
   - The "PAUSED" badge and placement-mode hint bar are port additions.
   - `fuelglowred` is a drawn pulsing red border rather than the original animated sprite.
9. **Menu / HUD / CHALLENGES restyle (2026-12-17) — remaining deliberate deviations**:
   - Menu: Twitter/Facebook icons (and the support link) open the original pages / mailto in
     the default browser; the green profile-name field, profile rows, NEW PROFILE and
     `removeAds_btn` (never visible in this build) are not drawn; LEADERBOARD shows the
     port's local RECORDS overlay (the original's leaderboard comes from the YoSend server);
     SETTINGS reproduces the three volume sliders (master / sounds / music, stepped in 25%
     clicks instead of continuous drags), the master sound switch, tutorial hints and the
     autoplay / show-routes switches.
   - HUD: the stop-hand button is the port's rounded button above the fuel pill (not the
     original square sprite); icons are vector glyphs; the collapse chevron tab is not drawn
     (it is timeline-only in the SWF, not scripted); box/medal counters count the local
     profile; the in-game map uses the whole canvas.
   - CHALLENGES: the original's world-map is a draggable `YoChallengesMap`, the port keeps a
     5×3 card grid with a pager; "solved using a stop hand" cards now get the red corner
     badge and medal cards are highlighted; the "pyramid rank level" line and mini rank
     window come from the online leaderboard (`YoCommunication` / `YoRankWindow`) and are
     not reproduced offline; `unlock all` is a port convenience.
   - Help overlay / RECORDS / SETTINGS / result card / quote panel / autoplay question use the
     video's light-glass + navy style drawn in vector, not the original's exported panels;
     quote panel shows the quote text (no share buttons); autoplay question text paraphrased.
   - Tutorial balloons: the original `YoBalloon` captions (PRESS_THE_YELLOW_CAR, AVOID_CRASHES,
     BOXES_CAN_BE_ONLY_COLLECTED, TRAFFIC_LIGHTS_ARE, …) are shown as paraphrased one-time
     banner balloons; the original art balloons are not drawn.
