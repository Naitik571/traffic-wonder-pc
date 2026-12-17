# Traffic Wonder — PC Edition

**The 2012 Android classic, running as a real Windows desktop game.** No browser, no Android emulator, no Adobe AIR runtime, no internet connection.

Traffic Wonder (YoAmbulante, 2012) was an Adobe AIR puzzle game: every coloured car needs a road drawn from its parking spot to a building of the same colour, and then the cars have to get there without running out of fuel or crashing into each other. This project rebuilds the whole game as a native **C# / WPF** application for Windows, using the original's 75 levels, artwork, sounds and rules.

[![Latest release](https://img.shields.io/github/v/release/Naitik571/traffic-wonder-pc?display_name=tag&sort=semver)](https://github.com/Naitik571/traffic-wonder-pc/releases/latest)
[![Build](https://github.com/Naitik571/traffic-wonder-pc/actions/workflows/build.yml/badge.svg)](https://github.com/Naitik571/traffic-wonder-pc/actions/workflows/build.yml)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20(x64)-0078D6)
![Runtime](https://img.shields.io/badge/.NET-8.0%20(bundled)-512BD4)
[![Licence](https://img.shields.io/badge/licence-MIT%20(code)%20%C2%B7%20assets%20%C2%A9%20YoAmbulante-lightgrey)](LICENSE)

![Traffic Wonder PC Edition main menu](docs/screenshots/menu.png)

## Download & install

Grab the latest installer from the **[Releases page](https://github.com/Naitik571/traffic-wonder-pc/releases/latest)**.

| File | What it is |
|---|---|
| `TrafficWonder-Setup-<version>.exe` | Installer. Installs for your user only, so no administrator prompt. Adds Start Menu and optional desktop shortcuts and an uninstaller. |
| `TrafficWonder-Portable-<version>.zip` | No install needed. Extract anywhere and run `TrafficWonder.exe`. |

**Requirements:** 64-bit Windows 10 (version 1809 or newer) or Windows 11. The .NET 8 runtime is bundled, so there is nothing else to install. About 400 MB of disk space.

> **Windows SmartScreen:** the builds are not code-signed, so Windows may show "Windows protected your PC" the first time. Click **More info → Run anyway**. The game is fully offline and asks for no permissions.

**Your progress** is saved in `%APPDATA%\TrafficWonder\save.json` (with fallbacks if that folder is not writable). Uninstalling the game does not delete your save.

## Screenshots

| Draw the route | Plan around traffic |
|:-:|:-:|
| ![Level 1, route drawn](docs/screenshots/level0_plan.png) | ![Level 15 with several routes](docs/screenshots/level15_hands.png) |
| **Lights, boxes, garages, bridges** | **75 challenges** |
| ![Level 37 with traffic lights](docs/screenshots/level36_run.png) | ![Challenge select screen](docs/screenshots/levels_p1.png) |

## Features

- **All 75 levels** from the original, with the original artwork on levels 1 to 45 and a labelled, procedurally drawn map for levels 46 to 75 (their artwork was delivered by a server that no longer exists).
- **The original rules, reconstructed from the game code:** 50 ticks-per-second simulation, the exact fuel formula, braking curves, stop hands, traffic lights, bonus boxes, biodiesel garages, bridges, medals and scoring.
- **Mouse-driven route drawing** with junction snapping, drag-back to undo a knot, and right-click to clear a route.
- **Original sprites and sound:** cars, trucks, buildings, traffic lights, menu artwork and 79 sound effects and music loops, with separate master, sound and music volume sliders.
- **Saves progress** per level: best score, fuel saved, boxes, stop hands, routes and settings.
- **Keyboard shortcuts** for everything: play, pause, rewind, speed, mute and help.
- **Zero dependencies at runtime:** one self-contained folder, no installer required, no network access.

## How to play

1. Pick **Single Player** and choose a level. Every coloured car needs a road drawn from it to a building of the same colour: drag from the car along the roads to the building. Routes snap to junctions; drag back over a knot to undo it.
2. Watch the fuel gauge. Fuel is charged for the distance actually driven, multiplied by the car's engine size. The gauge shows what is **left**; at zero the cars simply coast to a stop.
3. Press **GO** (or `Space`). The cars drive your roads at the same time. If two cars touch at the same height, the run ends in a crash.
4. Use **stop hands** to hold a car at a ringed junction for a moment, and route around traffic lights, which hold cars on red.
5. Collect **boxes** (+10,000 points), and pass through **biodiesel garages** to make all driving after them cost 10% fuel.
6. Finish every car to win, and try to beat the level's medal score.

### Controls

| Input | Action |
|---|---|
| Drag from a coloured car | Draw its route; snaps to junctions and to the matching building. Drag back to undo a knot |
| Right-click a car | Clear its route |
| **STOP HANDS** button, then click a ringed junction | Place a stop hand; click a placed hand (or right-click a junction) to remove it; right-click or `Esc` leaves placement mode |
| `Space` | GO; while the cars are moving, STOP / RESUME (pause) |
| `R` | Rewind: stop the run and put the cars back, keeping routes and stop hands |
| `Delete` | Reset the level (asks first; wipes routes, stop hands and this level's recorded score) |
| `1` / `2` / `3` | Simulation speed 1× / 2× / 4× |
| `Backspace` / `Z` | Undo the last knot on the selected car |
| `Esc` | Cancel a dialog or placement mode, otherwise back to level select |
| `M` | Mute / unmute |
| `H` / `F1` | How-to-play overlay |
| `Enter` | Confirm the reset dialog, or the primary action on the result card (Next level / Retry) |

The full reconstructed rule book, with every constant and a per-level appendix, is in [`docs/GAME_RULES.md`](docs/GAME_RULES.md).

## Build from source

**Requirements:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and Windows 10/11. To build the installer as well, install [Inno Setup 6](https://jrsoftware.org/isdl.php).

```powershell
# from the repository root
.\build.ps1                # self-contained build -> dist\TrafficWonder\TrafficWonder.exe, then runs the self-test
.\build.ps1 -Package       # also builds dist\TrafficWonder-Setup-1.0.0.exe and dist\TrafficWonder-Portable-1.0.0.zip
.\build.ps1 -Fast          # quick framework-dependent dev build
.\build.ps1 -SingleFile    # one-file exe -> dist\TrafficWonder-single
```

If PowerShell refuses to run the script, use `build.cmd` (same arguments) or `powershell -ExecutionPolicy Bypass -File .\build.ps1`. NuGet packages are downloaded into `work\nuget-packages`, inside the project folder.

Every push is built and self-tested by GitHub Actions, and pushing a `v*` tag publishes the installer and portable zip as a GitHub Release.

### Verification

The app can test itself without a visible window:

```powershell
$env:TW_SAVE_DIR = "$PWD\work\savedata"
dist\TrafficWonder\TrafficWonder.exe --selftest "$PWD\work\selftest.txt"   # all 75 levels load, every car can reach a building
dist\TrafficWonder\TrafficWonder.exe --shot "$PWD\work\shots"              # render reference screenshots
dist\TrafficWonder\TrafficWonder.exe --uitest "$PWD\work\uitest.txt"       # click-driven checks
```

Expected self-test summary: `cars=275 unreachable=0 levelsWithoutArt=30`. See [`docs/TESTING.md`](docs/TESTING.md) for details.

## Project layout

```
├─ app/
│  ├─ NuGet.config
│  └─ TrafficWonder/            C# / WPF source (net8.0-windows)
│     ├─ GameView*.cs           game state, input, simulation glue, rendering, HUD
│     ├─ Sim.cs, Models.cs      maths, splines, car runtime, JSON models
│     ├─ Catalog.cs, Sound.cs   loads assets/, grouped sound mixer
│     ├─ SaveData.cs            save file location and format
│     ├─ SelfTest.cs            --selftest / --shot / --uitest harness
│     ├─ TrafficWonder.csproj, app.manifest, app.ico
├─ assets/                      game data copied beside the exe at build time
│  ├─ levels/                   75 levels + index + main menu map
│  ├─ art/                      level backgrounds, menu art, sprites, _Top overlays
│  ├─ fonts/, sounds/, quotes.json
├─ installer/
│  └─ TrafficWonder.iss         Inno Setup script (per-user installer)
├─ tools/
│  ├─ export-art.ps1, clean-sprites.ps1   regenerate artwork from the original SWF (optional)
│  └─ make-zip.ps1              portable zip packager
├─ docs/                        architecture, rules, testing, troubleshooting, screenshots…
├─ .github/workflows/build.yml  CI: build, self-test, package, release on tags
├─ build.ps1 / build.cmd        one-command build (and -Package for installer + zip)
├─ LICENSE                      MIT for the port's code; original assets remain YoAmbulante's
└─ CHANGELOG.md
```

`dist/`, `work/` and the .NET `bin/` and `obj/` folders are build output and are not tracked.

## Documentation

| Read this | For |
|---|---|
| [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) | How the C# / WPF app is structured and how one frame is simulated and drawn |
| [`docs/GAME_RULES.md`](docs/GAME_RULES.md) | The reconstructed rule book: constants, formulas, per-level data |
| [`docs/TESTING.md`](docs/TESTING.md) | How `--selftest`, `--shot` and `--uitest` work, plus a manual smoke checklist |
| [`docs/TROUBLESHOOTING.md`](docs/TROUBLESHOOTING.md) | Fixes for build, launch, save and audio problems |
| [`docs/DECISIONS.md`](docs/DECISIONS.md) | Why the stack, packaging and save paths are what they are |
| [`docs/DATA_PIPELINE.md`](docs/DATA_PIPELINE.md) | How the APK became levels, art and sounds (only needed for re-extraction) |
| [`docs/ROADMAP.md`](docs/ROADMAP.md) | Known gaps and ideas for future work |
| [`docs/notes/`](docs/notes/) | Historical working notes from the original build sessions |
| [`CHANGELOG.md`](CHANGELOG.md) | Dated log of what changed |

## Credits & licence

- **Traffic Wonder** © 2012 [YoAmbulante.com](https://www.yoambulante.com). Original game design, artwork, levels, sounds and name belong to their author.
- The **port's own source code** (the C# / WPF app in `app/`, the build scripts and the installer script) is released under the [MIT Licence](LICENSE).
- The original game assets in `assets/` are **not** covered by the MIT Licence. They are included for personal study and preservation, and the project is not intended for profit. If you are a rights holder and would like something removed, please open an issue.
- This is an unofficial fan preservation project and is not affiliated with or endorsed by YoAmbulante.

## Known limitations

- **Levels 46 to 75** have no original artwork (it was never inside the APK); they are drawn on a procedural background and labelled as such in game.
- **Leaderboards** are local only. The original online servers are gone.
- The builds are **not code-signed**, so SmartScreen may warn on first launch.
- Not yet play-tested end to end by hand on a second PC; the automated harnesses cover all 75 levels, the menus and the HUD.
