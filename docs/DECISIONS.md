# Decisions

Short records of choices that were made, why, and what was rejected. Newest last.

## D-01 — Port the game as a native app, not a web page
**Context:** the user tried an HTML level viewer and rejected it: *"Doesn't work also I don't
want to run it as a web page but rather than a real application on my laptop."*
**Decision:** deliver a Windows `.exe`.
**Rejected:** Electron/web wrapper; hosting a local web server. Reason: the user was explicit.

## D-02 — C# / .NET 8 WPF for the UI
**Context:** machine has the .NET 8 SDK (8.0.428) + `Microsoft.WindowsDesktop.App` 8.0.34.
**Decision:** single custom-drawn WPF element (`GameView`) inside a `Viewbox`, no XAML pages
per screen, no MVVM framework, no third-party UI libraries.
**Why:** zero dependencies inside the project folder (only NuGet runtime packs during
publish), full control over a game-style canvas, hardware-accelerated vector drawing,
`MediaPlayer` for the MP3s.
**Rejected:** pygame (not installed), Rust/Node (no desktop UI out of the box),
WinForms (weaker vector drawing), multi-window XAML pages (unnecessary).

## D-03 — Keep every download inside the project folder
**Context:** user requirement.
**Decision:** `app/NuGet.config` sets `globalPackagesFolder = ..\work\nuget-packages` and a
single source (nuget.org). The game data lives in `assets/`, scratch build output in `work/`
(gitignored), and the published build in `dist/`. Test overrides use `TW_SAVE_DIR` inside `work/`.
**Consequence:** first publish downloads the runtime packs into `work/nuget-packages`.

## D-04 — One exe + `data/` folder, copied at build time
**Context:** needs level JSON, 45 JPGs, 79 MP3s, a TTF beside the exe.
**Decision:** csproj `<Content Include=… CopyToOutputDirectory="PreserveNewest" Link="data/…">`.
`Catalog` reads from `AppContext.BaseDirectory/data`. No embedded resources (keeps the exe
small and data swappable, e.g. if art for levels 46–75 is ever supplied).

## D-05 — Self-contained folder publish as the primary distribution
**Context:** the single-file self-contained exe (66 MB) failed to start inside the sandboxed
shell: first launch extracts bundled native libraries to `%TEMP%\.net\…`, which the sandbox
denied (0x800080A0). It worked when `DOTNET_BUNDLE_EXTRACT_BASE_DIR` pointed inside the
project. The normal folder publish (exe + runtime DLLs, 175 MB) starts everywhere without
extraction.
**Decision:** `dist\TrafficWonder\` = folder publish. `build.ps1 -SingleFile` still exists for
a smaller exe on machines with a normal `%TEMP%`.

## D-06 — Fixed 50 Hz simulation with an accumulator
**Context:** the original runs at 50 fps with no delta time.
**Decision:** `_simAcc += dt * speed * 50`, integer ticks while ≥ 1. Speeds 1×/2×/4× only
change how many ticks run per frame — physics are identical. Exact reproduction of timing
(stop-hand 30 ticks, pause 30 ticks, light counters).

## D-07 — Fidelity fixes after reading the AS3 instead of trusting the summary
Found and corrected while porting:
- `Utils.angleDifference` wraps to `[−π, π)` with the AS3 `%` sign quirks — reimplemented
  exactly; curves were wrong before.
- Braking applies per *segment under the front axle* every tick, not only when passing a
  knot; `ComputeCurves` uses the turn at the end of each segment.
- Red light re-arms whenever the front axle is on a controlled segment.
- AI `path` knots are followed without requiring link adjacency (`YoMap.createSingleCar`),
  only the first-offset is along `pos × first segment length`.
- Player `StartKnot = car.link`, `SpawnKnot = car.knot`; the spawn knot is excluded only as
  the *first* step out of the start knot (`YoPathMaker` first-move rule).

## D-08 — Approximate collisions with oriented boxes
**Context:** the original uses bitmap hit tests on car sprites; the port draws cars itself,
so no sprites exist.
**Decision:** OBB SAT test + the original's `minCrashDistance` pre-check; same-layer only;
AI–AI ignored. **Trade-off:** documented as a known gap in `STATUS.md`; may need tuning
after play-testing dense levels.

## D-09 — Levels 46–75 render a procedural fallback
**Context:** no artwork exists in the APK for those levels; the original fetched it from a
dead server.
**Decision:** draw the graph as roads on a dark-green ground, auto-fitted to the canvas, with
a visible "Community map · original art unavailable" badge. Reuse of other levels' art was
rejected for now (would mislead because the artwork would not match the roads).

## D-10 — Save location chosen at runtime
**Context:** in the sandboxed shell the exe could not create `%APPDATA%\TrafficWonder`.
**Decision:** `AppPaths.DataDir` probes candidates in order (`TW_SAVE_DIR`, Roaming,
LocalAppData, `<exe>\save`, `%TEMP%\TrafficWonder`) by writing a probe file; the same
directory holds `save.json` and `crash.log`.

## D-11 — Sound is lane-independent MP3 playback
**Context:** WPF `MediaPlayer` has no mixing graph.
**Decision:** one looped `MediaPlayer` for menu music, one for level music; one-shot cues get
their own short-lived `MediaPlayer`. Good enough; not the original's jukebox.

## D-12 — Testing stays headless and inside the process
**Context:** no browser preview was available; web tooling is not needed for a desktop app.
**Decision:** two CLI switches implemented in `SelfTest.cs`:
- `--selftest <file>`: opens all 75 levels, plans shortest routes with BFS (respecting the
  first-move rule and the "second visit to start knot" case), starts the run, ticks to an
  outcome. Writes a per-level table.
- `--shot <dir> [name]`: renders fixed scenarios to PNG with `RenderTargetBitmap`
  (`SavePng` calls `InvalidateVisual()` first — without it offscreen renders went stale).

## D-13 - Project-level auto-approval for the AI agent (dropped)

**Context:** the original working folder had an `opencode.json` that let an AI coding agent
run tool commands without confirmation while the author was away.
**Decision:** that file was a personal working setting and is not part of this repository.

## D-14 - Documentation set

**Context:** the author asked for a thorough set of `.md` files so a future contributor (or
AI agent) can pick the project up cold.
**Decision:** player-facing `README.md`, `CHANGELOG.md`, engineering docs in `docs/`
(ARCHITECTURE, DECISIONS, TESTING, DATA_PIPELINE, ROADMAP, TROUBLESHOOTING, GAME_RULES) and
the original working notes in `docs/notes/` (GOAL, STATUS, MASTERPLAN, HANDOFF).

## D-15 - Installer and releases

**Decision:** Inno Setup (`installer/TrafficWonder.iss`) builds a per-user installer, and
`tools/make-zip.ps1` builds the portable zip. Both are produced by `build.ps1 -Package` and
by the GitHub Actions workflow on a version tag; the binaries are attached to the GitHub
Release instead of being committed to git.
