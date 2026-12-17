# Architecture

## Big picture

```
 TrafficWonder.exe  (WPF, net8.0-windows)
 ├─ App.xaml.cs          startup, crash handling, --shot / --selftest entry points
 ├─ MainWindow.xaml      one Viewbox containing GameView (canvas 1166×768, scales to any window)
 └─ GameView (partial, FrameworkElement)   ← the whole game
     ├─ GameView.cs           state, input (mouse/keyboard), 1 frame callback, UI primitives, main menu, level select, help
     ├─ GameView.Play.cs      level setup, route drawing, simulation tick, results, saves
     ├─ GameView.Render.cs    OnRender dispatcher + shell screens
     ├─ GameView.RenderGame.cs   in-level world drawing
     ├─ GameView.RenderHud.cs    HUD bars + result card
     └─ GameView.Debug.cs     hooks for --shot / --selftest
 Support:
 ├─ Models.cs            JSON DTOs (LevelData, Knot, CarSpec…), CarInfo (vehicle classes), Palette
 ├─ Sim.cs               Pt/Geo math, Polyline (spline sampling), CarRuntime (per-car state)
 ├─ Catalog.cs           loads data/levels, data/art, data/quotes, mainmenu.json, sound lookup
 ├─ SaveData.cs          AppPaths (writable dir selection), Store (save.json), LevelRecord
 ├─ Sound.cs             MediaPlayer wrappers (one-shots + looped music)
 └─ SelfTest.cs          headless verification driver
```

`data/` beside the exe is copied from `assets/` at build time by `TrafficWonder.csproj`
(levels JSON, `quotes.json`, 45 `Level{n}_BG` JPGs, `mainmenu_bg.jpg`, the TTF, 79 MP3s).

## Coordinate systems

| Space | Size | Notes |
|---|---|---|
| Canvas | 1166 × 768 | fixed layout of `GameView`, matches original `Level{n}_BG` art pixel-for-pixel |
| World (level) | level knot coordinates | 1:1 with the canvas when art exists (`_viewScale = 1`). Without art, the graph is auto-fitted into a box (`_viewScale`, `_viewOffX/Y`) |
| Screen | window | `Viewbox` scales the canvas uniformly; `MainWindow` never resizes the element |

`ToWorld(Point)` maps mouse positions into world space. Anything drawn in world space pushes
`Translate(_viewOffX,_viewOffY)` then `Scale(_viewScale)`, and multiplies pen widths/sizes by
`1/_viewScale` so they stay constant on screen.

## One frame

`CompositionTarget.Rendering` → `OnFrame` → `Advance(dt)` → `AdvanceGame(dt)`:

1. If `_pauseCounter > 0` (box pickup / biodiesel freeze, original 30 ticks) decrement and return.
2. `_simAcc += dt * _simSpeed * 50`; while `_simAcc ≥ 1`, run `OnTick()` (capped at 4000 ticks
   per frame; leftover > 40 ticks is dropped).
3. `InvalidateVisual()`; WPF calls `OnRender` which rebuilds `_hits` (UI hit rectangles) and
   paints the current screen.

`OnTick()` order (mirrors `YoMap.onMoveCars`):

1. Tick every traffic light (`TickLight`).
2. For every car: `ExecuteCar(c)`; AI cars that finished respawn while `LoopsLeft > 0`.
   For player cars accumulate `fuelUsed += c.GetFuel(false)` and count finished cars.
3. If fuel budget reached → `_fuelRemains = false` (cars enter coasting mode).
4. `CheckCollisions()` → if any, crash.
5. Outcomes: crash → Crash; all player cars finished → Win; fuel gone and total speed 0 →
   OutOfFuel.

### ExecuteCar (player and AI)

```
if front axle at end of polyline → Arrive (player: hidden, arrival counted, building marked)
seg      = route segment under the front axle (−1 = still on the spawn edge)
if seg ≥ 0:
    curve braking   : |curve| > 0.3 and speed > minCurveSpeed and |curve| > 0.5 → PressBrake
    stop rule       : from_knot.type == 1 and stops contains next knot → PressBrake
    traffic light   : segment has a red light → RedLight = it
speed priority:
    fuel gone (player)  → speed ×= 0.972 (≤0.05 → 0)
    RedLight ≥ 0        → if red: speed ×= 0.96 else clear
    StopHandCounter > 0 → speed ×= 0.96; when speed < 0.01 the 30-tick counter starts counting down
    Dea != 0            → speed = max(minCurveSpeed, speed − dea); done at minCurveSpeed
    else                → speed = min(maxSpeed, speed + acc)
PathProgress += speed
advance: for each route knot passed by the front axle this tick → OnPassKnot
clamp S at the end of the polyline; UpdatePose()
```

`PressBrake` = `dea = speed / BrakeDivisor` (60 / 50 / 45 / 110 by car class).

`OnPassKnot(c, i)` (front axle reaches route knot i):
- bridge knot → flip `CrashLayer` (over/under)
- player only: matching box visible → collect, +1 box, pause 30; stop hand present and not
  yet consumed → `StopHandCounter = 1`, `StopHandUsed++`; garage and not yet running →
  `BioRunning = (knotDist(i) − Length) × CarCc`, pause 30
- next segment has a red light → arm `RedLight`

## Spline and polyline (`Sim.cs`)

`Polyline.Build(route, spawn, head, tension)` reproduces `YoPathMaker.generateCarCurves`:
point `0` = spawn; route knot `i` sits at index `1 + 10·i`; the 9 points between knots are
the cardinal spline (tension 0.5, trucks 0.7) sampled at `j/10`. `Cum[]` is cumulative arc
length. `KnotDistance(i)` is the arc distance of route knot `i`. The front axle position is
`S + Length` (`A`); the rear axle is `S` (`B`); trucks also sample `A1` at
`S + Length + Length2`. `S` advances by `speed` per tick.

`CarRuntime.GetFuel(planning)`:
- planning: `round(max(poly.Total − Length, 0) × CarCc + 100 × StopHandUsed × CarCc)`
  (used only to show a planned-route figure; the HUD shows the budget while planning)
- running: `round(PathProgress × CarCc + 100 × StopHandUsed × CarCc)`, or with biodiesel:
  `round(BioRunning + (PathProgress × CarCc − BioRunning) × 0.1 + penalty)`

## Route drawing (`GameView.Play.cs`)

State: `_pendingDragCar` (mouse down on a car), `_dragging`, `_selectedCar`, `_ghostPoint`.

- Mouse down on a car → candidate. Moving > 5 px → `BeginDrawing` resets route to
  `[StartKnot]` where `StartKnot = car.link` (the original's `car.start`; the car's spawn
  knot `car.knot` is `from`, the only knot excluded as a *first* step).
- `UpdateDrawing(world)` loops: look at links of the current last knot, skip the previous
  knot (and the spawn knot on the first step), snap to a matching destination within 64 px,
  else commit the nearest link whose projection parameter `t ≥ 0.55` or whose knot is within
  34 px and whose line distance ≤ 65 px. Dragging back past `t < 0.45` of the previous edge
  pops the last knot. Ends on destination snap.
- `RebuildPlayerPlanned` rebuilds the polyline, `EdgeCurve[]` and `Ready`.
- Routes and stop hands are saved after every change (`SaveRoutes`, `SaveHands`).

## Simulation ↔ rendering data

`GameView.Play.cs` holds `_cars` (`List<CarRuntime>`), `_level`, `_lightOn[]`,
`_lightCounter[]`, `_boxVisible[]`, `_handConsumed[]`, `_destClaimed[]`, `_levelHands`
(stop-hand knot ids). Render code only reads these.

## Persistence (`SaveData.cs`)

```
%APPDATA%\TrafficWonder\save.json          (preferred)
 fallback → %LOCALAPPDATA%\TrafficWonder
 fallback → <exe folder>\save
 fallback → %TEMP%\TrafficWonder
TW_SAVE_DIR overrides everything (tests)
```

`SaveData { UnlockAll, Muted, Levels[] }`; `LevelRecord { Finished, BestScore, FuelSaved,
Boxes, ShUsed, Crashes, StopHands[], Routes[{Car,Path[]}] }`. Stop-hand budget is computed
from every level's `ShUsed` (18 total, per the original profile-wide budget).

## Input routing

- `GameView.OnMouseDown/Move/Up` → if the position is inside a registered UI hit rect
  (`_hits`, rebuilt each render) → button action; else game-canvas logic.
- Keyboard: `MainWindow.PreviewKeyDown` → `GameView.HandleKey(Key)`.
- Hover state (`_hoverId`, `_hoverCar`) is recomputed on mouse move using last frame's hits.

## Shutdown & errors

`App.xaml.cs` writes unhandled exceptions to `crash.log` (next to `save.json`) and shows a
message box. `MainWindow.Closing` → `GameView.Shutdown()` saves and stops audio.
