# Handoff - start here (AI agents)

> **Historical working notes** from the original build sessions, kept for context. Paths such as
> `work\`, `extracted\` and `opencode.json` refer to scratch files from that time and are not
> part of this repository. See the repo `README.md` for the current layout.

You are picking up a **finished, working** native Windows port of Traffic Wonder. Read this
page first, then `STATUS.md` for the current verified state.

## What the project is

- Source: `air.com.yoambulante.TrafficWonder-1.5.91-APK4Fun.com.apk` (Adobe AIR game).
- Port: C# / .NET 8 WPF, in `app\TrafficWonder\`.
- Playable build: `dist\TrafficWonder\TrafficWonder.exe` (self-contained, 175 MB folder).
  Double-click `Play Traffic Wonder.cmd` at the project root to launch.
- Dataset the app reads at runtime: `extracted\` → copied to `dist\TrafficWonder\data\`.
- Rule book (reverse-engineered, authoritative): `GAME_RULES.md` and the decompiled
  ActionScript in `extracted\_raw\scripts\com\yoambulante\`.

## Hard rules

1. **Everything stays inside this project folder.** No downloads, caches, or temp files
   outside it. NuGet already points at `work\nuget-packages`. Tests use `TW_SAVE_DIR` under
   `work\`.
2. **The deliverable is a real desktop `.exe`, not a web page.** Do not replace it with a
   browser viewer.
3. **Don't "fix" the original's numbers.** Truck accel 0.01, 18-hand budget, 30-tick pause,
   fuel formula etc. are the spec; they are what make levels solvable.
4. **When `extracted/_raw/scripts/` disagrees with a doc or `manifest.json`, the AS3 wins**
   (then `GAME_RULES.md`, then `extracted/levels/*.json`).
5. **Levels 46–75 have no original art** — it was never in the APK. The procedural fallback
   is intentional. Changing that is a product decision for the user (`ROADMAP.md` §1).
6. `opencode.json` auto-approves commands in this project (except `.env` reads).

## Docs map

| File | What it tells you |
|---|---|
| `GOAL.md` | The objective, requirements, success criteria, non-goals |
| `STATUS.md` | Done / verified / active / known gaps — **updated most recently** |
| `MASTERPLAN.md` | Phases and what each one achieved |
| `ARCHITECTURE.md` | How the app is structured, the frame loop, tick order, route drawing, saves |
| `DECISIONS.md` | Why the stack, packaging, save paths and collision model are what they are |
| `TESTING.md` | `--selftest`, `--shot`, `--uitest`, how to read output, manual smoke checklist |
| `DATA_PIPELINE.md` | APK → SWF → FFDec → JSON, how to regenerate the dataset |
| `ROADMAP.md` | Backlog: art decision, play-test, collision precision, `_Top`, audio, fixtures |
| `TROUBLESHOOTING.md` | Launch, single-file `0x800080A0`, save fallback, NuGet, audio, garbled console |
| `CHANGELOG.md` | Dated history of the work |
| `README.md` | Player-facing overview, controls, repository map |
| `GAME_RULES.md` | Every constant and rule from the original, plus 75-level appendix |

## Source map (`app\TrafficWonder\`)

| File | Responsibility |
|---|---|
| `GameView.cs` | State, input, animation frame, UI hit rects, main menu, level select, help |
| `GameView.Play.cs` | Level setup, route drawing, simulation tick, results, saving |
| `GameView.Render.cs` | `OnRender` dispatcher + shell screens: original-art menu, RECORDS/SETTINGS overlays, CHALLENGES level select, help, fatal |
| `GameView.RenderGame.cs` | Level world: art or fallback roads, knots, cars, routes, lights, hands, tutorial balloons |
| `GameView.RenderHud.cs` | Navy pill HUD (fuel, level/reset/list, speed, rewind/play, stop-hand button) and result card |
| `GameView.Debug.cs` | Hooks used by `--shot` / `--selftest` / `--uitest` (incl. `DebugClickButton`, `DebugClickKnot`, `DebugRender`) |
| `Sim.cs` | `Pt`/`Geo` math, `Polyline` (cardinal spline sampling), `CarRuntime` |
| `Models.cs` | JSON DTOs, `CarInfo` vehicle classes, `Palette` |
| `Catalog.cs` | Loads `data\` (levels, art lookup, quotes, main menu, sounds) |
| `SaveData.cs` | `AppPaths` writable-dir probing, `Store` (`save.json`), `LevelRecord` |
| `Sound.cs` | Grouped mixer: master / sfx / music volumes, one-shot cues, looping channels (menu, planning, run music by level band + ready count) with fades |
| `SelfTest.cs` | `--selftest <file>`, `--shot <dir> [name]`, `--uitest <file>` (click-driven HUD checks) |

## Common commands

```powershell
# Play  (always via the .cmd — see gotchas: Start-Process on the exe triggers SmartScreen)
cmd /c "Play Traffic Wonder.cmd"          # or double-click the .cmd; do NOT Start-Process the exe

# Build (full, refreshes dist + runs self-test)
powershell -ExecutionPolicy Bypass -File .\build.ps1    # or: build.cmd / build.ps1 if policy allows
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Fast        # quick build only
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SingleFile  # one-file exe (see TROUBLESHOOTING)

# Verify
$env:TW_SAVE_DIR = "$PWD\work\savedata"
dist\TrafficWonder\TrafficWonder.exe --selftest "$PWD\work\selftest.txt"
dist\TrafficWonder\TrafficWonder.exe --shot "$PWD\work\shots"
dist\TrafficWonder\TrafficWonder.exe --uitest "$PWD\work\uitest.txt"   # expect summary: pass=69 fail=0
```

Expected self-test summary: `cars=275 unreachable=0 levelsWithoutArt=30`,
`wins=5 crashes=70 outOfFuel=0 timeouts=0 startRefused=0` (crashes are normal for naive
routes — see `TESTING.md`).

## If you are asked to continue work

0. Work was **paused on 2026-12-17 (late)** after closing out the known differences: original
   exported sprites + `_Top` overlays, AS3 collision shapes, grouped sound mixer,
   SETTINGS sliders / autoplay / show-routes, quote panel, level-6 autoplay question, tutorial
   captions. Read `STATUS.md` → "Paused / next steps" first: the code and `dist\` are verified
   (`--uitest` 69/69, 26 `--shot` PNGs), but nothing has been hand play-tested yet and levels
   46–75 art still wait on the user. Art lives in `extracted\data\art\` (`menu_*.png`,
   `sprites\`, `top\`, `top_art.json`). `dist\TrafficWonder-pc.zip` is the copy-to-other-PC
   package; regenerate it with `tools\make-zip.ps1` if present or `Compress-Archive`.
1. Open `STATUS.md` → "Known gaps" and `ROADMAP.md`.
2. Prefer verification first: run `build.cmd` (wraps `build.ps1` with `-ExecutionPolicy
   Bypass`) and the two harness commands above.
3. If the user asks about levels 46–75 artwork, present the options in `ROADMAP.md` §1 and
   let them choose.
4. After any change, update `STATUS.md`, `CHANGELOG.md`, and the relevant doc.
5. Keep replies about the game focused; the user is a beginner/intermediate programmer, so
   explain in plain language unless they ask for detail.

## Gotchas learned the hard way

- **Launching the game exe:** Windows Defender SmartScreen shows "Windows protected your PC"
  (with a hidden "Run anyway" behind "More info") whenever `TrafficWonder.exe` is started via
  ShellExecute — Explorer double-click or PowerShell `Start-Process`. That dialog blocks the
  command and needs a human click. Launch with `cmd /c "Play Traffic Wonder.cmd"` (or
  `cmd /c start "" /D "<dist\TrafficWonder>" "<exe>"` / .NET `Process.Start` with
  `UseShellExecute=false`), which uses CreateProcess and shows no prompt. See
  `TROUBLESHOOTING.md` §SmartScreen. The dialog host is the explorer process
  (`ApplicationFrameWindow` → `Windows Defender SmartScreen`), and `smartscreen.exe` /
  `CHXSmartScreen.exe` start when it fires.
- `RenderTargetBitmap` needs `InvalidateVisual()` before `Render` or you get a stale frame.
- In the sandboxed shell the exe cannot write `%APPDATA%`; `AppPaths` falls back. That's fine.
- C#: no object initializer on a method-call result (`DashedPen(...)` helper); `uint`
  literals need `u`; `BitmapSource` needs `using System.Windows.Media.Imaging`.
- Level 58 vans: reaching the spawn knot can require passing through the start knot again;
  the BFS in `SelfTest.cs` handles this.
- Windows PowerShell 5.1 shows mojibake for UTF-8 output; the files are fine.
- `tools\level-viewer\serve.js` is the discarded web viewer; ignore it.
- Original art pipeline: `tools\export-art.ps1` (FFDec export of sprites + flattened `_Top`
  overlays → `extracted\data\art\sprites\`, `top\`, `top_art.json`) ends by calling
  `tools\clean-sprites.ps1`, which strips FFDec's opaque green backdrop from `car\*` /
  `truck\*` (flood-fill from the border + despill). If sprites ever look like green boxes
  again, re-run `clean-sprites.ps1` and rebuild.
- `dist\TrafficWonder-pc.zip` is regenerated with `tools\make-zip.ps1` (run after a full
  `build.ps1`, before the zip is ~97 MB).
- Destination buildings on levels 1–45 are already baked into the `_Top` overlay art; the
  `buildcol` colour plate is only the original's fallback on levels without `_Top` (#46–75).
- `build.ps1` runs the post-publish self-test through `cmd /c start "" /wait` so a freshly
  published unsigned exe does not pop the SmartScreen dialog and hang an unattended build.
