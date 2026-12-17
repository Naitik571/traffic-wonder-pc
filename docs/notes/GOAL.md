# Goal

> **Historical working notes** from the original build sessions, kept for context. Paths such as
> `work\`, `extracted\` and `opencode.json` refer to scratch files from that time and are not
> part of this repository. See the repo `README.md` for the current layout.

## One sentence

Turn the Android Adobe AIR game **Traffic Wonder 1.5.91** into a real, playable Windows
desktop application that runs natively from the files in this project folder.

## Why

The user rejected an HTML/browser level viewer: *"Doesn't work also I don't want to run it as
a web page but rather than a real application on my laptop."* The deliverable must behave
like an installed program: double-click an `.exe`, play with mouse and keyboard, progress is
saved, no browser tab, no server, no internet.

## Requirements (from the user)

1. **Native Windows application** (`.exe`) on the laptop — not a web page.
2. **All 75 levels** present in the original data remain selectable and playable.
3. **Everything downloaded or generated stays inside the project folder**
   (`C:\Users\shyam\Desktop\Projects\Traffic Wonder PC`): tools, packages, caches, artwork.
4. Fidelity to the original where it matters: 50 Hz fixed tick, fuel formula, braking,
   stop hands, traffic lights, boxes, biodiesel, bridges, medals, scoring.
5. Subagents and internet research are allowed when useful.
6. Keep a thorough set of `.md` documents in the project so future AI sessions can pick up
   the work cold (this set of files).

## Success criteria

| # | Criterion | Where it is checked |
|---|---|---|
| S1 | `dist\TrafficWonder\TrafficWonder.exe` launches with no console and shows the main menu | manual / `--shot` |
| S2 | Main menu → level select → level → GO → result card → next level all work with mouse only | manual / screenshots in `work/shots/` |
| S3 | Level 1 tutorial can be completed from a fresh save; score, medal and unlock are recorded in `save.json` | `--selftest`, manual |
| S4 | All 75 levels load, every coloured car has a route to its own building, every level starts and reaches an outcome | `--selftest` (0 unreachable, 0 start-refused) |
| S5 | Levels 1–45 show the original artwork with route overlay aligned 1:1; levels 46–75 render on the fallback road map | `--shot`, `work/overlays/` |
| S6 | Saving survives restart; closing the window never crashes; save works even where `%APPDATA%` is blocked | manual / code review (`AppPaths`) |
| S7 | Rebuild from source with one command (`build.ps1`) using only files in the project folder | run `build.ps1` |

## Non-goals

- Online leaderboards, profile restore, level submission — the original servers
  (`trafficwonderapp.com`) are dead and are not recreated.
- Ads / in-app purchases (AdMob, AndroidIAB) — stubbed out.
- Byte-for-byte emulation of the Flash display list. The port reproduces the rules and the
  layout; cars, lights and buildings are drawn procedurally on top of the original
  backgrounds.
- Recovering the missing artwork for levels 46–75 — it was never in the APK. Procedural
  fallback is used unless new art is supplied (see `ROADMAP.md`).
- Mobile / macOS / Linux builds.

## Constraints to respect when continuing

- Never write outside the project folder on purpose (test overrides use `TW_SAVE_DIR`).
- The original `.apk`, `extracted/` and `work/TrafficWonder.swf` are the source of truth;
  `extracted/_raw/scripts/` (ActionScript) outranks `extracted/manifest.json` and even
  parts of `GAME_RULES.md` when they disagree.
- Do not "fix" the original's quirky numbers (e.g. truck acceleration 0.01, the 18-hand
  profile budget, the 30-tick pause) — they are what make the levels solvable.
