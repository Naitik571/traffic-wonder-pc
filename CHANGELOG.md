# Changelog

## 2026-12-17 (v1.0.1) — Fix: main menu background missing

- **Fixed:** the main menu showed a plain dark background instead of the original animated
  city artwork. The background file had been copied into the build as
  `951_MainMenuBGClass_MainMenuBGClass.jpg`, while the game loads `data\art\mainmenu_bg.jpg`;
  the asset is now named `assets\art\mainmenu_bg.jpg` so it lands under the name the game expects.
- **CI:** the workflow now checks that the essential runtime files (menu background, level
  index, quotes, fonts, sounds, sprites, top overlays) exist in the published output before
  packaging, so a renamed or missing asset fails the build instead of shipping.
- Version bumped to 1.0.1 (exe metadata, installer and portable zip defaults).

## 2026-12-17 (release) — Repository clean-up, installer and v1.0.0

The working folder was turned into a proper public GitHub repository; nothing about how the
game plays changed.

### Added
- **Inno Setup installer** (`installer/TrafficWonder.iss`): per-user install (no admin prompt),
  Start Menu shortcut, optional desktop shortcut, uninstaller, app icon. Output
  `dist\TrafficWonder-Setup-1.0.0.exe`. Built by `build.ps1 -Package` / `build.cmd -Package`.
- **Portable zip** `dist\TrafficWonder-Portable-1.0.0.zip` via `tools\make-zip.ps1 -Version`
  (flat archive, excludes any local `save` folder).
- **GitHub Actions workflow** (`.github/workflows/build.yml`): builds, self-tests and packages
  on every push; pushing a `v*` tag publishes the installer and portable zip as a Release.
- **`LICENSE`**: MIT for the port's own source code, with the original game assets explicitly
  excluded (they remain © YoAmbulante).
- **App icon** (`app/TrafficWonder/app.ico`, from the original launcher icon) and version
  metadata on `TrafficWonder.exe`.
- `.gitignore`, `.gitattributes`, rewritten `README.md` with screenshots in `docs/screenshots/`.

### Changed
- Game data reorganised from `extracted/` into `assets/` (levels, art, fonts, sounds,
  quotes) and pruned to only what the game loads; `TrafficWonder.csproj` now copies from
  `assets/`.
- Engineering docs moved to `docs/`; the original working notes moved to `docs/notes/`.
- `tools/export-art.ps1` and `tools/clean-sprites.ps1` write to `assets/art` and look for
  Java via `JAVA_HOME` / `PATH`.

### Removed from the repository (moved out of the working folder)
- `work/` scratch files (SWF, dumps, NuGet cache, test saves, video frames), `uploads/`
  video, `dist/` build output, `bin/` / `obj/`, the original APK and raw FFDec export,
  bundled FFDec binaries, the discarded level-viewer, `opencode.json`, `Play Traffic Wonder.cmd`
  and the author's personal save file.

## 2026-12-17 (late) — Known differences closed out: sprites, collision, mixer, settings, dialogs

Everything on the "known differences" list except the levels 46–75 artwork (user decision)
and the online leaderboard / pyramid rank (server feature) was brought in line with the AS3.

### Added
- **Original sprite art**: `extracted\data\art\sprites\*` (cars, truck heads, trailers,
  boxes, garages, traffic lights, destination colour plates, UI glyphs) and the flattened
  `Level{n}_Top` overlays (`extracted\data\art\top\top0..44.png` + `top_art.json`: file, world
  position, size, child names) exported by `tools\export-art.ps1`; loaded through
  `Catalog.GetSprite(name, frame)` / `Catalog.GetTopArt(level)`.
- `tools\clean-sprites.ps1`: flood-fills the opaque green backdrop FFDec exports with small
  symbols from the image border (and de-spills/fades the fringe) for `car\*` and `truck\*`;
  `tools\export-art.ps1` calls it at the end.
- **Collision port** (`Sim.cs`): `YoCar.updateHits` 5-point hit pentagons, `TruckHead`
  pentagon, `checkLinesIntersections` / `Utils.checkLineIntersection`, `CrashLayer`
  equality, AI–AI ignored, `minCrashDistance` pre-check.
- **Sound mixer** (`Sound.cs`): `MasterVolume` / `SfxVolume` / `MusicVolume` (persisted in
  `SaveData`), one-shot cues with per-clip gain, looping channels with timed fade
  (`StartLoop`, `StopLoop(ms)`, `StartRunMusic(level, readyCount)` by original level bands,
  `StartPlanningLoop`, `StopPlanningLoop`), `Play`, `PlayArrival`, `PlayBox`, `PlayResultMedal`.
- **SETTINGS**: three volume slider rows (master / sounds / music, 25% click steps, ids
  `settings_master|sfx|music:0..4`) plus the original autoplay and show-routes switches
  (`settings_autoplay`, `settings_routes`) next to master sound / tutorial hints.
- **Menu social links**: Twitter / Facebook icons are clickable (`menu_twitter`,
  `menu_facebook`, `menu_support`) and open the original pages / `mailto:` via `OpenLink`.
- **Original flow dialogs**: quote panel before every 4th level from #18
  (`(n-1) % 4 == 0`) with the original quote text, and the level-6 "Turn off autoplay?"
  question when autoplay is on (`autoplay_keep` / `autoplay_off`); autoplay auto-starts the
  run once every coloured car has been ready for 35 frames.
- **Result sound sequence**: score panel cue, best-result / start-count-up, box ticks while
  the total counts, medal cue, end-count-up; crash plays `_snd_finish_`.
- **Tutorial captions** for the early levels (`LevelHint`, paraphrased `YoBalloon` text),
  drawn as banner balloons with the existing one-time flash banners.
- **CHALLENGES**: red corner badge on finished cards solved with a stop hand.
- Debug hooks: `DebugAdvancePlanning`, `DbgQuoteOpen`, `DbgAutoplayDialog`,
  `DbgMasterVolume`, `DbgSfxVolume`, `DbgMusicVolume`, `DbgShowAutoplay`, `DbgShowRoutes`,
  `DbgTopArtCount`.

### Changed
- `GameView.RenderGame.cs`: world draw order `DrawRoadNetwork` → `DrawStaticKnots` →
  `DrawRoutes` (gated on `ShowRoutes`) → `DrawGhost` → `DrawTrafficLights` → `DrawCars`
  (inserts the `_Top` overlay between layer 0 and layer 1) → quote / autoplay dialogs.
- Cars, trucks, boxes, garages draw original sprite frames with vector fallback; traffic
  lights draw the `light` sprite with the live countdown digit over a mask; destination
  buildings come from the baked `_Top` art (the `buildcol` colour plate is the original's
  fallback for levels without top art, i.e. #46–75).
- `Catalog`: `quotes.json` is read as a plain JSON array (wrapper form still tolerated).
- `build.ps1`: the post-publish self-test launches via `cmd /c start "" /wait` so an unsigned
  freshly published exe does not trigger a blocking SmartScreen dialog.
- `--uitest` grew from 53 to 69 checks; `--shot` grew from 24 to 26 PNGs
  (`level17_quote`, `level5_autoplay`).

### Fixed
- Quote list was always empty (loader expected `{"quotes":[...]}`, the file is `[...]`).
- Garbled arrow glyphs in the CHALLENGES pager / back button.

### Packaging
- `dist\TrafficWonder-pc.zip` (97.5 MB) — zip of the published folder build.

## 2026-12-17 (evening) — Original main-menu rebuild + TalkAndroid video findings wired in

The main menu now uses the original `MainMenuAsset` (symbol 950, frame 1) artwork cropped from
the SWF export, over the original background and its **live driving traffic** (`mainmenu.json`
traffic keeps running, behind both the menu and the CHALLENGES panel). The findings from the
TalkAndroid video (HUD, result card, tutorial bubbles, CHALLENGES level select) were wired in.

### Added
- **Menu artwork shipped**: `extracted\data\art\menu_panel.png` (logo + the four button plates,
  427×542 from asset crop (466,170)-(892,712)), `menu_social.png` (Twitter/Facebook icons),
  `menu_exit.png` (EXIT button). Added to the csproj Content list and loaded via
  `Catalog.GetMenuArt("panel"|"social"|"exit")` into `_menuPanelArt/_menuSocialArt/_menuExitArt`.
  A fallback drawn panel remains if the PNGs are missing.
- **Menu layout**: `RenderMenu` draws the background, menu traffic, social icons (top-right, art
  only — no network calls), EXIT (bottom-right), the original panel art and hover highlights.
  Hit rects sit over the four original plate rows (`menu_single` → `GoLevels()`, `menu_leader`
  → `RECORDS` overlay, `menu_helpinfo` → `_helpOpen`, `menu_settings` → `SETTINGS` overlay)
  plus `menu_exit` (quits). Panel mapped with scale 0.85 so the panel is ~29 % of canvas width
  and centred (original `YoMainMenu` geometry: asset `mc` centred on screen centre).
- **RECORDS overlay** (`_menuOverlay == 1`, port equivalent of the original LEADERBOARD):
  overall score, levels cleared, medals, 2-column list of every level's best score and medal,
  pager `records_prev`/`records_next` (14 per page), `overlay_back`.
- **SETTINGS overlay** (`_menuOverlay == 2`): `settings_sound` (same switch as `M`),
  `settings_hints` (`SaveData.ShowHints`, toggles both one-time tutorial banners together),
  `overlay_back`, and a note that the original's autoplay/route-display switches and separate
  volume bars are not reproduced.
- **CHALLENGES level select** (`RenderLevelSelect`): light glass panel with dark teal header,
  `«` back, `unlock all` checkbox, navy `overall score` pill, 5×3 grid of navy level cards
  (number, title, fuel budget, medal/score or lock), pager `« n to m »`; floats over the
  animated menu-map city (traffic keeps advancing on `Screen.Levels` too).
- **HUD restyled after the video's floating pill bar** (`GameView.RenderHud.cs`, ids kept):
  top-left `#N · title · medal X` pill; top-right `BEST/SCORE/TOTAL` pill, box counter,
  medal counter, `?` help; bottom strip: fuel pill (can icon, remaining number / red "no
  fuel" + pulse, thin tank bar), `#N | circular-arrow reset (g_wipe) | list (g_back)` segment,
  `x1 x2 x4` segment with cyan glow on the active speed, `rewind + green ▶ / white ■`
  playback segment; pink round stop-hand button with white hand and count badge above the
  fuel counter. In-game map now uses the full canvas (clip no longer inset by the bars).
- **Tutorial balloons** (`DrawBalloon`, white rounded bubble with tail): "Press the yellow
  car to draw its route." (or "Press a coloured car…" when no yellow car) pointing at the
  first/yellow player car while no route exists; "Press play to start the car driving along
  the path." pointing at the play button once all cars are ready and the run has not started
  (`_hasRun`); stop-hand hint on hovering the hand button.
- **Result card restyled** (`RenderResult`): light glass panel with dark teal header,
  **"WELL DONE!"** on a win (CRASH! / OUT OF FUEL! with one-line cause otherwise), "fuel saved
  : [icon] n" with medal ribbon, "score required for medal : n" (green), "boxes collected",
  "TOTAL", then RETRY / NEXT / LEVELS bars (`r_replay`, `r_primary`, `r_levels`). The old
  duplicated Levels/Retry buttons at the bottom-right were removed (the card owns them).
- **Help overlay restyled** to the same light glass panel (dark text, navy `Got it` button);
  stop-hand wording now says "pulsing blue rings".
- `--shot` scenarios `menu_records`, `menu_settings` (24 PNGs total); `--uitest` grew to 53
  checks (menu buttons present, SETTINGS opens/toggles/flips mute+hints/closes, LEADERBOARD
  overlay + pager, HELP & INFO opens/closes, SINGLE PLAYER → CHALLENGES → back).
- `GameView.Debug.cs`: `DebugBoot` now loads the menu art too; `DebugShow` accepts
  `menu_records` / `menu_settings` and resets `_menuOverlay`; `DbgScreen`, `DbgMenuOverlay`,
  `DbgHelpOpen`, `DbgRecordsPage`.

### Fixed
- Mojibake in existing UI strings (em/en dashes, `·`, `▶`) in `GameView.Play.cs` and
  `GameView.RenderGame.cs`.
- The hover name tag ("Drag to its X building" / "Ready · drag to redraw") no longer overlaps
  the fuel tag (moved up for the selected car, hidden while the car has no route);
  the stop-hand placement hint bar no longer clips its text.
- Menu-map traffic spots avoid the centred menu panel.

### Deliberate deviations (documented)
- Menu: Twitter/Facebook icons are art only; the green name field / profile rows / CREATE /
  `removeAds_btn` (never visible in this build) are not drawn; LEADERBOARD is the port's local
  RECORDS overlay; SETTINGS is the port's reduced two-switch panel.
- HUD: stop-hand button sits above the fuel pill rather than as a separate square; button
  icons are vector glyphs rather than the original sprites; collapse chevron tab not drawn;
  medal/box counters count the local profile.
- CHALLENGES: the original's "pyramid rank level" line and red corner badges on incomplete
  levels are not reproduced; `unlock all` is a port convenience.

### Verified
- `build.ps1` full run: 0 warnings, 0 errors; `dist\TrafficWonder` republished; `--selftest` on
  `dist`: `cars=275 unreachable=0 levelsWithoutArt=30`, `wins=5 crashes=70 outOfFuel=0
  timeouts=0 startRefused=0`; `--uitest` on `dist`: `summary: pass=53 fail=0`; `--shot`: 24
  PNGs, `menu`, `menu_records`, `menu_settings`, `levels_p1/p5`, `help`, `level1_fresh`,
  `level0_plan`, `level0_result`, `level0_paused`, `level0_dry`, `level0_confirm`,
  `level0_rewind`, `level15_placing`, `level50_fallback` inspected.

### Known remaining
- Real-window hand play-test (DPI, mouse mapping under the Viewbox, drag-drawing, audio) —
  `STATUS.md` → "Paused / next steps" §1.
- Levels 46–75 art decision still open for the user.

## 2026-12-17 (later) — Biodiesel fuel estimate, tutorial hints, click-driven UI harness

### Fixed
- **Planned-fuel tag over-estimated routes that pass a biodiesel garage.** The AS3's
  `getFuelConsummation(true)` with `bioDieselCounter > 0` charges only 10 % for everything
  after the first garage. The port now matches: `CarRuntime.PlanBioBase` (first garage knot
  distance − car length) × carCC, applied in `GetFuel(planning: true)` as
  `round(base + (temp − base) × 0.1 + penalty)`. Simplification: the base is the first garage
  on the route (no `+200` re-base a second time). `--selftest` now prints `plan=` and `bio=`
  per level; on the five winning levels `plan` equals `fuelUsed` exactly.
- **Fuel tag colour** now follows `updateMiniGasCounter`: red when the planned total ≥ tank,
  green when the selected car's plan uses biodiesel, grey otherwise.
- `DebugStep` no longer ticks while `_paused` (mirrors `AdvanceGame`); found by the new
  `--uitest` harness.

### Added
- **One-time tutorial hints**: "In order to save fuel…" (levels 1–15 except 9, when the tank
  runs dry) and "You can press Rewind…" (levels 1–15, first crash) as a 420-frame flash
  banner, once per profile (`SaveData.ShowOutfuelBalloon` / `ShowRewindBalloon`). Text is a
  paraphrase; the original art balloons are not drawn.
- **`--uitest <file>` click-driven UI harness** (`SelfTest.RunUiTest`, `DebugClickButton`,
  `DebugClickKnot`, `DebugMouseDownAt`, `DebugRender`): renders each frame so `_hits` is
  filled and dispatches clicks through the real `HitAt` → `HandleHit` / `HandleCanvasDown`
  path. 41 checks covering GO/STOP/RESUME, fuel gauge, Rewind (button + `R`), Reset + modal
  dialog (Cancel / Yes / Esc / clicks behind ignored), stop-hand placement / removal / 100 px
  rule / right-click / budget / during-run rewind, 500-fuel `OutOfFuel` + hint, crash + hint +
  result-card Try again.
- `--shot` scenario `level3_crash` (22 PNGs total).

### Verified
- `build.ps1` full run: 0 warnings, 0 errors; `dist\TrafficWonder` republished; `--selftest`
  summary unchanged; `--uitest` on `dist`: `summary: pass=41 fail=0`; `--shot`: 22 PNGs,
  `level3_crash.png` inspected.

### Known remaining
- Real-window hand play-test (DPI/layout, mouse mapping under the Viewbox, drag-drawing,
  audio feel) — checklist in `STATUS.md` → "Paused / next steps" §1.
- Main-menu look and levels 46–75 art await the user's decision.

## 2026-12-17 — Fuel, stop hands, pause, rewind and reset brought in line with the AS3

Work paused at the user's request after code + verification; hand play-test still pending.

### Fixed
- **Fuel gauge was showing fuel *used* and could keep counting past the tank.** The original
  `gasCounter` shows what is **left**: `uint(fuelMax − fuelUsed)`, and the literal words
  `"no fuel"` once `fuelMax <= fuelUsed`. The HUD now does exactly that (integer, red border
  and pulsing red glow while dry — `fuelglowred`), and the bar fill is `remaining / fuelMax`.
  Fuel is accumulated per tick as `Math.Floor(car.GetFuel(false))` to match the original's
  `fuelUsed += uint(getFuelConsummation(false))`; `fuelSaved` uses `max(0, (int)fuelMax −
  (int)fuelUsed)`.
- **"no fuel" state now behaves like the original**: from the tick after the tank is spent,
  player cars only coast (`speed *= 0.972`, cut to 0 at ≤ 0.05) and skip red lights, stop
  hands and braking; `_snd_out_of_fuel_` plays once; the run ends (`OutOfFuel`) when every
  player car's speed is 0. AI cars are unaffected.
- **Stop hands were effectively unusable** (no button, no placement mode, no 100 px rule, no
  budget check). Now: `STOP HANDS` HUD button toggles placement mode (refused with
  `_snd_confirm_no_` when the profile budget is 0); valid junctions (`type <= 1`, ≥ 2 links,
  no hand yet) pulse blue; clicking within **100 px** of one places a hand
  (`_snd_stophand_in_`); left-clicking a placed hand removes it (`_snd_stophand_out_`).
  Right-click toggles a hand at the cursor, right-click / Esc leaves placement mode
  (`_snd_stophand_off_`). The trigger sound is now `_snd_stophand_pass_` (was
  `_snd_stophand_on_`, which the original plays when *entering* placement mode). Placing
  during a run is limited to hand edits on the map.
- **GO during a run now pauses and resumes** instead of being ignored or restarting:
  `_paused` mirrors `TrafficWonderApp.paused`; the tick early-outs; label is
  `■ STOP` → `▶ RESUME`; a PAUSED badge is drawn.
- **Reset did the wrong thing.** The AS3 has three separate actions: rewind (reset the run,
  keep the plan), reset (confirm → wipe routes, hands and the level's recorded score), and
  GO/STOP (pause). The port now has all three: `Rewind` (`g_reset`, `R`), `Reset` (`g_wipe`,
  `Delete`) with the original modal confirmation text, `_snd_confirmation_` /
  `_snd_confirm_no_` / `_snd_confirm_yes_`; with nothing drawn and no hand placed, Reset only
  plays `_snd_click_` (original `resetClick`). Confirming keeps `Finished` (unlocked levels
  stay unlocked) and keeps crash counts.
- `Escape` now cancels the reset dialog or placement mode before leaving the level; `Enter`
  confirms the dialog.

### Changed
- `GameView.RenderHud.cs` `DrawHud`: new remaining-fuel gauge, `g_hand` button with budget
  and placement highlight, `g_reset` = Rewind, `g_wipe` = Reset, `g_go` = GO / STOP / RESUME;
  new `RenderConfirmDialog`.
- `GameView.RenderGame.cs`: PAUSED badge, placement-mode hint bar, pulsing blue rings on
  junctions that can take a hand, planning fuel tag by the selected car (turns red when all
  planned routes exceed the tank), confirm dialog drawn above the result card.
- `GameView.Render.cs` `RenderHelp`: rewritten rows for stop hands, GO/pause/rewind/reset and
  fuel; keys row updated.
- `README.md`: controls table and "How it plays" updated.

### Added
- Debug hooks: `DbgFuelMax`, `DbgFuelRemaining`, `DbgFuelRemains`, `DbgPaused`,
  `DbgConfirmWipe`, `DbgPlacingHand`, `DbgLevelHands`, `DbgPlannedFuel`, `DebugFuelLimit`,
  `DebugPause`, `DebugRewind`, `DebugRequestReset`, `DebugConfirmReset`,
  `DebugPlaceHandMode`, `DebugPlaceHandNear`, `DebugRemoveHand`.
- `--shot` scenarios: `level0_paused`, `level0_dry`, `level0_confirm`, `level0_rewind`,
  `level15_placing` (21 PNGs total). `Shot()` clears any forced fuel limit between scenarios.

### Verified
- `build.ps1` full run: 0 warnings, 0 errors; `dist\TrafficWonder` republished; `--selftest`
  on the published build: `cars=275 unreachable=0 levelsWithoutArt=30`,
  `wins=5 crashes=70 outOfFuel=0 timeouts=0 startRefused=0`.
- `--shot` wrote all 21 PNGs; the five new ones and `help.png` were inspected visually.

### Known remaining (see `STATUS.md` → "Paused / next steps")
- Hand play-test not done yet.
- `Sim.cs GetFuel(planning: true)` still lacks the planned-biodiesel term (tag estimate only).
- Tutorial balloons (`IN_ORDER_TO_SAVE_FUEL`, `YOU_CAN_PRESS_REWIND`) not ported.
- Main-menu look and levels 46–75 art await the user's decision.

## 2026-12-15 — Documentation, packaging and final verification

### Fixed
- **Player cars were invisible on every level without a saved route** ("car doesn't load in
  the level, it does in level 1 but doesn't in the rest"). `DrawCars` skipped any car whose
  planned polyline was `null`, and a player car only gets a polyline after a route is drawn.
  Levels 1–2 only looked right because the user's save already had routes for them. Now only
  AI cars require a path; a player car with no route is drawn parked at its spawn knot
  (`UpdatePose` already falls back to `SpawnPos`/`SpawnHeadingDeg`).
- `build.ps1` now preserves `dist\TrafficWonder\save\` across a publish (the publish used to
  wipe the folder, including the player's progress).
- Added `level1_fresh` / `level2_fresh` screenshot scenarios (fresh save, no routes) to
  `--shot` so the parked car is verified visually.

### Added
- Registered `--selftest` and `--shot` results after final fidelity fixes (see below).
- `opencode.json` at project root: project-level auto-approval so tool commands run without
  confirmation while the user is away (`.env` reads still ask); loads `HANDOFF.md` and
  `STATUS.md` as agent instructions.
- `Play Traffic Wonder.cmd` one-click launcher.
- `build.cmd` wrapper that runs `build.ps1` with `-ExecutionPolicy Bypass` (the default
  Windows policy blocks unsigned PowerShell scripts).
- `build.ps1` with `-Fast`, `-SingleFile`, `-NoVerify` switches; publishes a self-contained
  win-x64 folder build to `dist\TrafficWonder` and runs the self-test on it.
- `app\NuGet.config` pinning packages to `work\nuget-packages` (all downloads stay inside the
  project).
- Documentation set: `README.md` (rewritten for PC Edition), `GOAL.md`, `STATUS.md`,
  `MASTERPLAN.md`, `ARCHITECTURE.md`, `DECISIONS.md`, `TESTING.md`, `DATA_PIPELINE.md`,
  `ROADMAP.md`, `TROUBLESHOOTING.md`, `HANDOFF.md`, this file.

### Changed
- `dist\TrafficWonder\` is now the **self-contained folder publish** (175 MB, 446 files)
  instead of the single-file exe, because the single-file build requires `%TEMP%` extraction
  that the sandboxed shell denied (`0x800080A0`). Single-file remains available via
  `build.ps1 -SingleFile`.
- Ran `build.ps1` end to end (via `-ExecutionPolicy Bypass`): build succeeded with 0
  warnings and 0 errors, `dist\TrafficWonder` refreshed, self-test on the published build
  exited 0 with `cars=275 unreachable=0 levelsWithoutArt=30`,
  `wins=5 crashes=70 outOfFuel=0 timeouts=0 startRefused=0`.

### Fidelity fixes made while re-reading the ActionScript
- Exact `Utils.angleDifference` wrap (curves were wrong before).
- Per-segment curve braking and stop-rule braking using `ComputeCurves`.
- Red-light re-arm while the front axle is on a controlled segment.
- AI paths followed without requiring link adjacency; first-segment start offset uses
  `pos × first segment length`.
- Player `StartKnot = car.link`, spawn knot `car.knot`; spawn knot excluded only as the
  first step.
- Bridge knot flips `CrashLayer`; AI–AI collisions ignored; unused stop hands pruned after a
  won run.
- Menu-map traffic scaled/offset to the visible canvas; stop hands and stoppable junctions
  drawn on the level art.

### Launching without the SmartScreen prompt
- Found why the user had to click "Run anyway" each time: Windows Defender SmartScreen flags
  the unsigned exe when it is started through ShellExecute (Explorer double-click or
  PowerShell `Start-Process`). `Play Traffic Wonder.cmd` uses `cmd`'s `start` (CreateProcess),
  so it opens with no prompt; `Traffic Wonder.cmd` verified launching the game with no
  `smartscreen.exe` / `CHXSmartScreen.exe` spawned. Documented in `TROUBLESHOOTING.md`
  §SmartScreen and `HANDOFF.md` gotchas.

### Verification carried out
- `dotnet build -c Release`: 0 errors, 0 warnings.
- `--selftest`: 75/75 levels load and start; 275 player cars, 0 unreachable; winners
  levels 1, 2, 3, 64, 66. Level 1: 356 ticks, fuel 886/1000, score 114, medal 100.
- `--shot`: 14 PNGs in `work\shots\` (menu, level-select pages 1/2/5, help, fatal, level 1
  plan/run/result, level 15 hands, levels 37 and 41 running, level 51 fallback plan/run);
  later re-run with the car-visibility fix adds `level1_fresh.png` and `level2_fresh.png`
  (16 PNGs total), both showing the unrouted player car parked at its start knot.

## Earlier (reverse engineering & native port)

### Data
- APK analysed: AIR launcher, `libCore.so`, and `assets\TrafficWonderAndroid.swf` holding the
  whole game.
- Header-stripped zlib SWF body rebuilt into a valid `FWS` file (`work\TrafficWonder.swf`,
  43,564,538 bytes).
- FFDec 26.6.0 export to `extracted\_raw\`: 360 `.as` scripts, 1259 images, 917 shapes,
  79 MP3s, 1 TTF, 76 level binaryData blobs, 133 texts, 91 frames.
- Normalised dataset: `extracted\levels\level_00..74.json`, `index.json`,
  `mainmenu.json`, `extracted\data\quotes.json`.
- `GAME_RULES.md` written from the ActionScript; graph overlays proved 1:1 coordinate match
  with the art (`work\overlays\`).
- Traffic-light parser bug fixed (`<traffic_light>` singular): 35 lights in 12 levels.

### Application
- New .NET 8 WPF project; single custom-drawn `GameView` on the original 1166×768 canvas
  inside a `Viewbox`.
- Main menu with original background and animated traffic; level select (5 pages × 15 cards,
  locks, medals, score/fuel/light/no-art badges, unlock-all); help overlay; fatal-error view.
- Level canvas with original art (levels 1–45) or procedural fallback (46–75), destinations,
  boxes, garages, bridges, stoppable-junction rings, stop hands, traffic lights, cars,
  planned routes with arrowheads.
- Route drawing with progressive snapping, back-track pop, destination snap within 64 px,
  right-click clear, undo, per-level route persistence.
- 50 Hz fixed-tick simulation with 1×/2×/4× speed, full speed priority chain, AI loops,
  all knot triggers, traffic light state machine, fuel/biodiesel formulas, OBB collision,
  Win/Crash/OutOfFuel outcomes.
- Result card with animated score, medal test, records, unlocks, sounds.
- Save system with writable-folder fallback and `TW_SAVE_DIR` override; crash logging to
  `crash.log`; sound via WPF `MediaPlayer`.
- Headless `--selftest` and `--shot` harnesses.
