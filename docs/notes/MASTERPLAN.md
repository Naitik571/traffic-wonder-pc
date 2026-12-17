# Masterplan

> **Historical working notes** from the original build sessions, kept for context. Paths such as
> `work\`, `extracted\` and `opencode.json` refer to scratch files from that time and are not
> part of this repository. See the repo `README.md` for the current layout.

The path from "an APK file" to "a finished desktop game", with the state of each phase.

```
 Phase 0  Recon & extraction          ██████████  done
 Phase 1  Rules reconstruction        ██████████  done
 Phase 2  Native app MVP             ██████████  done
 Phase 3  Fidelity & polish           ███████░░░  in progress
 Phase 4  Art for levels 46–75        ░░░░░░░░░░  open decision
 Phase 5  Play-test & balance pass    ██░░░░░░░░  started (self-test only)
 Phase 6  Packaging & hand-off        ████████░░  portable build + docs done
```

## Phase 0 — Recon & extraction (done)

**Goal:** understand the APK and get every asset out.

- Identified the game as Adobe AIR; game logic is in `assets/TrafficWonderAndroid.swf`.
- Rebuilt the stripped SWF header → `work/TrafficWonder.swf`.
- FFDec 26.6.0 export → `extracted/_raw/` (scripts, images, shapes, sounds, fonts,
  binaryData).
- Normalised 75 levels + menu map + quotes into JSON (`extracted/levels/`, `extracted/data/`).

## Phase 1 — Rules reconstruction (done)

**Goal:** write down exactly how the original plays so the port can be checked against it.

- Read the ActionScript (`YoMap`, `YoCar`, `YoPathMaker`, `YoTrafficLight`, `YoKnot`, `Utils`,
  `YoLevels`, `YoStorage`, `YoCommunication`) and `GAME_RULES.md`.
- Resolved the parser bug that hid traffic lights (`<traffic_light>` singular).
- Proved coordinates are 1:1 with the art by overlaying graphs on the backgrounds.

## Phase 2 — Native app MVP (done)

**Goal:** a real `.exe` that can open any level, draw a route, run traffic and report a score.

- .NET 8 WPF project; one custom-drawn `GameView` on the 1166×768 canvas.
- Menu → level select → game → result card loop.
- 50 Hz fixed-tick simulation: car priority chain, curves, stop rules, lights, boxes,
  biodiesel, bridges, fuel, collisions, win/crash/out-of-fuel.
- Local saves, sound, crash log.
- Headless harness: `--selftest` and `--shot`.

## Phase 3 — Fidelity & polish (current)

**Goal:** close the gaps between the port and the original that a player would notice.

Done in this phase: per-segment curve braking, exact angle wrap, AI first-segment start
offset, AI paths not requiring links, red-light re-arm while on a segment, bridge layer flip,
stop-hand expiry after a won run, save-folder fallback, menu traffic scaled to the canvas,
stop hands and stoppable junctions drawn on the art, lighter HUD.

Still open (see `ROADMAP.md` for the detailed list):
- Collision precision vs the original's pixel tests.
- Original music playlist / engine sounds.
- Result-card celebration details (quote bubble, medal flourish).
- On-image look of the drawn destinations/boxes on levels 1–45 (currently vector markers on
  top of the painted buildings — works, but the original animated the painted buildings).

## Phase 4 — Art for levels 46–75 (open decision)

The 30 remaining levels have no `Level{n}_BG` art anywhere in the APK. Options, cheapest
first:

1. **Keep the procedural map** (current): dark-green ground + drawn roads. Honest and readable.
2. **Reuse art from levels with a similar layout** — needs a mapping per level, checked
   visually against the graph, and will not line up with painted roads.
3. **Generate new backgrounds** (e.g. draw road surfaces along the graph in the same stone
   style as the originals, with grass/rock fills). Medium effort, no external assets.
4. **Source replacement art** with the user's permission.

This needs the user's input — do not silently pick 2 or 4.

## Phase 5 — Play-test & balance pass

**Goal:** prove every level is winnable, that medals are attainable, and that no crash exists
on dense levels.

- Self-test already shows all 75 levels load, start, and reach an outcome with naive routes.
- Next: play through levels 1–45 in order, record real solutions (knot ids) as regression
  fixtures, confirm medals, confirm the 18-hand budget is usable.
- Tune only if something is provably broken; the original numbers are the spec.

## Phase 6 — Packaging & hand-off (mostly done)

- `dist/TrafficWonder/` self-contained folder build, `Play Traffic Wonder.cmd`, `build.ps1`.
- This documentation set; `opencode.json` auto-approves tools inside this project.
- Optional later: an installer or zip for another laptop.
