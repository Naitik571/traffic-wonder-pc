# Roadmap

Backlog of known polish and features, roughly in priority order. Anything here is optional
until the user asks for it; the current build is complete and playable as-is.

## 1. Decide what to do about art for levels 46–75 (needs user input)

The APK contains `Level{n}_BG` art only for levels 0–44. Those 30 levels currently render a
procedural fallback (dark-green ground + drawn road network + a "Community map · original
art unavailable" badge). Options:

| Option | Effort | Notes |
|---|---|---|
| Keep the procedural map | none | Current state. Honest, readable, zero risk. |
| Generate backgrounds along the graph | medium | Draw stone-style roads/grass following the knots so it looks closer to levels 1–45. No external assets. |
| Reuse art from other levels | low–medium | Needs a per-level mapping and will not line up with the painted roads. |
| Source replacement art | depends on user | Only with the user's permission and supplied/licensed files. |

Do not pick an option silently — ask the user first.

## 2. Play-test & balance pass (highest-value verification)

- Play levels 1–45 in order with real routes; record solutions as regression fixtures.
- The self-test only proves *naive* shortest routes run. It does not prove winnability or
  that medal scores are reachable.
- Check the 18-hand profile budget is usable across a full playthrough.
- Watch dense levels for collision differences (the port uses the AS3 hit pentagons, still
  not the original's per-pixel bitmap test).

## 3. Regression fixtures & optional solver

- Store real solutions in `work/fixtures/` as `{level, routes per car, expected outcome,
  expected score}` and extend `--selftest` to replay them.
- Optional: a route solver that searches over knot paths to prove every level is winnable
  and medals are attainable. Much larger effort.

## 4. Installer & releases (done in v1.0.0)

- `installer\TrafficWonder.iss` (Inno Setup 6) builds `dist\TrafficWonder-Setup-<version>.exe`:
  per-user install, Start Menu + optional desktop shortcut, uninstaller.
- `tools\make-zip.ps1` builds `dist\TrafficWonder-Portable-<version>.zip` for a no-install copy.
- `build.ps1 -Package` runs both. The GitHub Actions workflow does the same on every push and
  attaches both files to a GitHub Release when a `v*` tag is pushed.

## 5. Online features (out of scope for the offline port)

- The original's leaderboard, pyramid ranks / rank window and community maps come from the
  YoSend server (`YoCommunication`, `YoRankWindow`, `YoChallengesMap` world map). The port
  stays offline: LEADERBOARD shows local records, CHALLENGES is a local card grid, and the
  "pyramid rank level" line is not drawn.

## Done (for reference)

- Native WPF port, all 75 levels, menu, level select, route drawing, 50 Hz sim, stop hands,
  lights, boxes, biodiesel, bridges, medals, results, saves, sound.
- Headless `--selftest`, `--shot` and click-driven `--uitest` verification harnesses.
- `build.ps1`, `build.cmd`, installer + portable zip packaging, documentation set.
- Collision ported from the AS3 hit shapes (`YoCar.updateHits` 5-point hit pentagons +
  `TruckHead`, `CrashLayer`, `minCrashDistance` pre-check).
- Original exported art: cars, trucks + trailers, boxes, garages, traffic lights with live
  countdown, `Level{n}_Top` overlays on 45 levels (destinations, blink markers, bridge decks),
  `buildcol` colour plates on the 30 fallback levels (`tools\export-art.ps1` +
  `tools\clean-sprites.ps1`).
- Grouped sound mixer with master / sounds / music volumes, planning loop, run music by
  level band and ready count, and the original result / box / medal cue sequence.
- SETTINGS with the three volume sliders, master sound, tutorial hints, autoplay and
  show-routes switches; clickable Twitter / Facebook / support links.
- Quote panel before every 4th level from #18, level-6 "Turn off autoplay?" question,
  per-level tutorial caption balloons, stop-hand red badge on CHALLENGES cards.
- Installer (`installer\TrafficWonder.iss`), portable zip (`tools\make-zip.ps1`) and the
  release workflow (`.github\workflows\build.yml`); `build.ps1` self-test launches without a
  SmartScreen prompt.
