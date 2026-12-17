# Traffic Wonder — Game Rules (port specification)

Reverse-engineered from the shipped ActionScript. Every rule below cites the file and function it comes
from; the tables are the data, the quotes are the proof.

* **Code:** the decompiled ActionScript `com/yoambulante/*.as` and `TrafficWonderApp.as` (raw
  extraction output; not shipped in this repo, see `DATA_PIPELINE.md`)
* **Levels:** the level XML blobs `*_LevelXML_N.bin` (75 plain-XML files, indices 0–74; raw
  extraction output, not shipped; the normalised copies are in `assets/levels/`)
* **Distances:** stage pixels. **Time:** frames at a fixed 50 Hz (`Utils.FRAME_RATE = 50`), so every
  speed in the code is *pixels per frame*, not per second.

> The single most important structural fact: **the level XML contains no road geometry and no artwork.**
> A level is a graph of points; the drivable-looking roads come from the `Level{n}_BG` / `Level{n}_Top`
> bitmaps, and the XML points were authored to sit on top of them. See §1.4.

---

## 0. Constants

| Constant | Value | Where |
|---|---|---|
| Frame rate | 50 | `Utils.FRAME_RATE`; `stage.frameRate = Utils.FRAME_RATE` |
| Stage / canvas | 1280×752, art canvas 1166×768 | `TrafficWonderApp.GRAPHICS_WIDTH_INIT = 1166` |
| Levels | 75 | `YoLevels.TOTAL_LEVELS` |
| Box value | 10000 | `YoLevels.BOXES_VALUE` |
| Stop hands per profile | 18 | `YoLevels.INITAL_STOPHANDS_AVAILABLE` |
| Profile slots | 3 | `profiles = new Vector.<YoProfile>(3,true)` |
| Cars per level (max) | 16 | `YoLevel.cleanUpLevelData` wipes 16 car sub-objects |
| Spline points per knot | 10 | `YoPathMaker.numSteps` |
| Sim speed multipliers | 1, 2, 4, 500 | `YoMap.selected_times_console` |

---

## 1. Knots — the road graph

### 1.1 XML form

```xml
<map name="Tutorial 1 - Conduct a car" max_fuel="1000" min_medal_score="100" colored_path="false">
  <knot id="14" type="2" links="13" stops="" x="937" y="476"/>
```

`id` is a knot identifier, **not** an array index of anything else, but it must equal the knot's position in
document order, because both lookup and collection are position-based:

```actionscript
public function getKnotById(param1:uint) : YoKnot
{ return this.knots[param1]; }
// YoMap.populate:
this.knots[this.i] = _loc2_;
```

`links` lists **knot ids** of adjacent knots (undirected — each side must list the other).

### 1.2 The `type` field

`YoKnot` constructor parses it verbatim: `this.type = uint(param1.@type);`

| type | Meaning | Count in 75 shipped levels |
|---|---|---|
| 0 | plain road node (spline anchor / junction) | 3886 |
| 1 | junction that may carry a `stops` rule | 101 |
| 2–8 | destination bay, **colour = type − 2** | 65, 62, 58, 40, 16, 5, 45 |
| 9 | destination for colour 7 (grey) — **no shipped level uses it** | 0 |
| 10–16 | box/pickup knot, **colour = type − 10** | 47, 38, 60, 33, 13, 1, 35 |
| 17 | biodiesel garage | 46 |
| 18 | bridge | 19 |

Three separate code paths establish the `type − 2` and `type − 10` encodings:

```actionscript
// YoMap.createSingleCar — a destination accepts only its own colour:
if(int(_loc3_.type - 2) == this.car.color) { this.car.setReady(true,_loc3_); }

// YoPathMaker.add — the same test while the player draws:
else if(int(param1.type - 2) == this.car.color) { this.target_reached = param1; }

// YoPathMaker.generateCarCurves — a box is collected by its own colour:
if(this.seg2.from_knot.type - 10 == this.car.color) { this.seg2.trigger = 1; }
```

`YoKnot` gives box knots a sprite frame of `type − 9`: `if(this.type > 9 && this.type < 17) { this.box = new BoxesAsset(); ... this.box.gotoAndStop(this.type - 9); }`

### 1.3 Behavioural flags

**Stop hands** are allowed only on types 0 and 1 with at least two links:

```actionscript
// YoKnot.placeStopHand
if(this.type > 1 || this.totalLinks < 2) { return false; }
```

and `YoMap.checkForStopHandPositioning` repeats the same predicate (`type <= 1 && totalLinks > 1`) plus a
placement radius of 100 px.

**The `stops` list** is a static "must brake here" rule, parsed only for type 1:

```actionscript
this.totalStops = 0;
_loc2_ = String(param1.@stops).split(",");
if(this.type == 1 && _loc2_[0] != "") { ... this.stops_ids[_loc3_] = uint(_loc2_[_loc3_]); ... }
```

It is enforced in `YoCar.execute` — a car brakes when the edge it is about to enter is listed on the knot it
is leaving:

```actionscript
if(this.axis.segment.from_knot != null && this.axis.segment.from_knot.totalStops > 0
   && this.axis.segment.from_knot.existsInStopsList(this.axis.segment.to_knot)) { this.pressBreak(); }
```

111 knots across the shipped levels carry a non-empty `stops` value, but only 93 of them are type 1 — the
other 18 sit on types 0, 12, 13, 14, 16 and 17 and are silently ignored, because the parser only reads `stops`
when `type == 1`. That is an authoring bug in the shipped data, not a rule; a reimplementation should either
honour `stops` on every type or keep the same silent drop, but must decide once.

**Bridges (18)** set a level-wide flag and flip the car between two canvas layers, which is what makes an
over/under crossing work:

```actionscript
// YoMap.populate
if(_loc2_.type == 18) { this.isTherAnyBridge = true; }

// YoCar.moveAxis
if(param1.segment.from_knot.type == 18) {
   this.crashLayer = this.crashLayer == 0 ? 1 : 0;
   if(this.crashLayer == 1) { this.createCarCopyOnTop(); } else { this.destroyCarCopy(); }
}
```

Collision is then filtered by `crashLayer` (§3.6), so cars on different layers pass through each other.

**Biodiesel (17)** is a garage that resets a car's fuel meter partway along its route; the trigger is
`this.seg2.trigger = 3` in `YoPathMaker`, consumed in `YoCar.moveAxis` (§4.3).

### 1.4 How knots are actually drawn

`TrafficWonderApp.renderKnots` draws *only* junction dots, and only for plain grey knots with more than one
link:

```actionscript
case 0: case 1: _loc3_ = 11184810; break;      // 0xAAAAAA
case 17: _loc3_ = 16747167; break;
case 18: _loc3_ = 16777215; break;
default: _loc3_ = Utils.getCarColor(param1.type - 2);
...
if(_loc3_ == 11184810 && param1.totalLinks > 1) { ... this.knots_canvas.graphics.drawCircle(param1.x,param1.y,5); }
```

Destinations, boxes, garages and bridges are **sprites**, not drawings: the buildings come from
`LevelsLinks.bin` (§1.5) and the road surface comes from the background bitmap. For a port this means the
XML alone is not enough — you need `Level{n}_BG` art, or you must re-style the roads yourself. The
`work/overlays/` PNGs in this repo were produced by drawing the parsed graph over that art, and the traces
follow the painted roads exactly, which confirms the coordinates are in the same 1166×768 space.

### 1.5 Destinations, boxes and the building map

The XML says a knot *is* a destination; it does not say what the destination looks like. That comes from
`1506_com.yoambulante.YoLevels_LevelsLinks.bin`:

```xml
<LEVEL index="0"><LINK knot="14" movie="yellow0" s_rot="0" skipadd="false"/></LEVEL>
```

`YoLevels` resolves `movie` as a **child instance by name inside the level SWF**, so the art file owns both
the picture and the node position; the XML is only the join key:

```actionscript
n = int(x.LINK[i].@knot);
knots[n].building = mc.getChildByName(String(x.LINK[i].@movie)) as MovieClip;
```

If no such child exists, a fallback is built in code: `movie == "biodiesel"` creates a `BioDieselGarage`
positioned at the knot with `rotation = s_rot`; anything else creates a `BuildingColor` whose frame is chosen
from the movie-name prefix:

| prefix | yel | blu | red | pur | sea | ora | gre | other |
|---|---|---|---|---|---|---|---|---|
| frame | 1 | 2 | 3 | 4 | 5 | 6 | 7 | `totalFrames` |

Only playable-colour buildings are registered for the "unclaimed" fade (`addToBuildings`), and biodiesel plus
`skipadd="true"` are excluded. `YoLevels.disableBuildings(totalCarsReady == totalColoredCars)` then hides
every registered building once each car has a complete route — that is the dimming you see when the level is
solved.

---

## 2. Cars

### 2.1 `type` = colour + 8 × vehicle class

```actionscript
this.type = param1;
this.color = this.type % 8;
this.isComputer = this.color == 7;
```

So `type` 0–7 = first model in 8 colours, 8–15 = second model, and so on. **Colour 7 (grey) is not
playable — it is the AI traffic car.**

| Class | type range | maxSpeed | minSpeed | minCurveSpeed | length | carCC | minCrashDistance | accel | Ctor line |
|---|---|---|---|---|---|---|---|---|---|
| A small car | 0–7 | 3 | 0.5 | 1 | 24 | 1 | 66 | 0.025 | `param1 <= 7` |
| B van | 8–15 | 2 | 0.25 | 0.75 | 26 | 3.6 | 72 | 0.015 | `param1 >= 8 && param1 <= 15` |
| C sports | 16–23 | 4 | 0.75 | 1.5 | 24 | 2.2 | 64 | 0.0333 | `param1 >= 16 && param1 <= 23` |
| D fast | 24–31 | 5 | 1 | 2 | 25 | 5.6 | 62 | 0.05 | `param1 >= 24 && param1 <= 31` |
| E large | 40–47 | 2.5 | 0.3333 | 1 | 27 | 2.8 | 62 | 0.02 | `param1 >= 40 && param1 <= 47` |
| F truck | 32–39 | 1.5 | 0.1 | 0.3 | 75 (+35 head) | 12 | 240 | 0.01 | `else` → `this.isTruck = true` |

`minCrashDistance` as written in the constructor is half the real value — every branch is followed by
`this.minCrashDistance *= 2;` — the table above already shows the doubled result.

Class E has no distinguishing name in the code and its sprite frames (41–48) are unnamed; treat it as
"large car, slow but frugal". Class F is the only multi-part vehicle: an extra axis `a1` at
`length + length2` carries a separate `TruckHead` movie clip, and a truck is long enough that the whole
body matters for collisions.

### 2.2 Colours

`Utils.getCarColor` returns these 24-bit values, indexed by `type % 8`:

| colour | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|---|
| hex | 0xFFCC00 | 0x0000FF | 0xFF0000 | 0xAA11EE | 0x33CCFF | 0xBF6000 | 0x11DD11 | 0x666666 |
| looks like | yellow | blue | red | purple | sky blue | brown/orange | green | grey |

(Exact constants: `16763904, 255, 16711680, 11145710, 3394815, 12541952, 1170705, 6710886`.) The building
colour prefix in `LevelsLinks` uses the same seven playable colours plus grey (§1.5).

### 2.3 Sprite frame and one level-specific hack

`this.mc.gotoAndStop(param1 + 1);` — frame = type + 1. Then:

```actionscript
if(YoMainMenu.selected_level == 40) {
   if(param3 == 1) { this.mc.gotoAndStop(49); }
   else if(param3 == 0 || param3 == 2) { this.mc.gotoAndStop(50); }
}
```

`param3` is the car's index within the level, so level 40 ("big bridge") hard-codes two specific cars to
frames 49/50. Reproduce this or those cars change model.

### 2.4 Spawn placement

```actionscript
this.d1 = this.getKnotById(uint(param1.car[this.k].@knot));
this.d2 = this.getKnotById(uint(param1.car[this.k].@link));
this.car.startPos = Number(param1.car[this.k].@pos);
this.car.b.x = this.d1.x + this.dx / this.len * _loc7_ * this.len;
```

`pos` is a 0–1 fraction along the edge `knot → link`; with `pos = 0.15` on a 172 px edge the rear axle sits
25.8 px from the `knot` end. `b` is the **rear** axle point; the front `a` is
`length` further along the same direction, and the sprite is rotated by
`Math.atan2(this.dy,this.dx) * Utils.RAD_TO_DEG`.

A player car records `from = d1` (spawn knot) and `start = d2` (the knot it must first reach) — `start` is
what a saved route has to pass through to be considered continuous (§6.7).

### 2.5 AI cars (`type % 8 == 7`)

```actionscript
if(this.car.isComputer) {
   this.car.start = this.d1;
   _loc5_ = String(param1.car[this.k].@path).split(",");
   if(_loc5_.length > 1) { this.d1 = this.getKnotById(uint(_loc5_[0])); this.d2 = this.getKnotById(uint(_loc5_[1])); _loc7_ = 0; }
}
```

* `path` is a **knot-id list** the AI follows forever; the route is built once by pushing every id through
  `path_maker.add`.
* `loops` (`pre_path_loops`) is how many times the AI repeats its path before it may finish.
* `seekAndShift(this.car.start, YoPathMaker.numSteps, this.car.startPos)` advances the AI forward along its
  route until it has covered the `pos` fraction of the first link, so AI cars start mid-road with the right
  phase.
* AI cars cannot consume stop hands (the trigger sits inside `if(!this.isComputer)`), never collect boxes and
  are excluded from the fuel budget, but they do obey the static `stops` rule (§1.3).

Car-type usage across all 75 levels (403 cars) for reference when re-authoring: types 0 and 7 dominate
(43 and 35 units), then type 15 (30), type 23 (19) and type 26 (20); the truck types 32–39 appear 25 times in
total.

---

## 3. Movement and simulation

### 3.1 The tick

`YoMap.onMoveCars` is the whole simulation, driven by an `ENTER_FRAME` handler. It early-outs on
`TrafficWonderApp.paused`, `dimmerShown`, `pauseCounter > 0` and any zoom/scroll in progress, then runs the
following **`selected_times_console` times per rendered frame** (1, 2, 4 or 500):

1. every traffic light `execute()`
2. `this.fuelUsed = 0`
3. every car `execute(hasFuel)`, in array order
4. for player cars: accumulate `_loc3_ += this.car.speed` and `this.fuelUsed += uint(...)`
5. out-of-fuel transition (sound, red glow, balloon)
6. pairwise collision scan
7. stop the whole run if crashed, or all player cars finished, or `!_loc4_ && _loc3_ == 0`

Because step 1–2 rerun inside the multiplier loop and `fuelUsed` is reset every sub-tick, `fuelUsed` is a
*current total* (each car's `pathProgress` is cumulative), not an increment. The 500× value is the "fast
forward" — it advances 500 sub-ticks in one frame, so timing-sensitive outcomes (a crash on frame N) are
identical, but anything gated on rendered frames (popups, `pauseCounter`) is not.

**`hasFuel` (`_loc4_`) is computed once per rendered frame, not per sub-tick** (YoMap.as l.2120):
`var _loc4_:Boolean = this.fuelMax > this.fuelUsed;` — before the multiplier loop, using the
previous tick's total. That one Boolean is passed to every car's `execute` for every sub-tick
of the frame, *except* that when the tank runs out mid-loop (l.2177) `_loc4_` is set to `false`
for the rest of that frame's sub-ticks. It is never set back to `true`; from the next tick on
the tank is dry. The caller truncates each car's fuel with `uint(...)` (l.2169), which is why
the running total is integral even though `getFuelConsummation` returns a rounded `Number`.

All motion is **fixed-step**. Do not convert to delta time: traffic-light limits and `pauseCounter` are
counted in frames, and `framesCounter / Utils.FRAME_RATE` is the level clock.

### 3.2 The speed machine

Priority order inside `YoCar.execute`, after any braking decision has been requested:

```actionscript
if(!param1 && !this.isComputer)              // param1 = "fuel remains"
{ this.speed *= 0.972; if(this.speed <= 0.05) { this.speed = 0; } }
else if(this.redLight != null)               // red light
{ if(this.redLight.lightON == 0) { this.speed *= 0.96; if(this.speed < 0.01) { this.speed = 0; } ... } }
else if(this.stopHandCounter > 0)            // stop hand taken
{ this.speed *= 0.96; if(this.speed < 0.01) { this.speed = 0; ++this.stopHandCounter; if(this.stopHandCounter >= 30) {...} } }
else if(this.dea != 0)                       // braking requested (curve / stop rule)
{ this.speed = Math.max(this.minCurveSpeed, this.speed - this.dea); }
else                                          // free acceleration
{ this.speed = Math.min(this.maxSpeed, this.speed + this.acc); }
```

Consequences worth copying exactly:

* **Running dry makes you coast, and ignores red lights, stop hands and braking.** With no fuel, a player
  car only decays at 2.8% per frame and never brakes for a light, a stop hand or a curve/stop rule (the
  whole `else if` chain is unreachable once `param1` is false). It also never accelerates again. AI cars
  pass `isComputer` and are never affected. `pathProgress` still advances while coasting, so fuel keeps
  accruing — only the display stops.
* **A stop hand holds the car for 30 frames** and is released on a counter, not on the clock.
* Braking is a *deceleration rate*, not a target: `pressBreak()` sets `this.dea = this.speed / 60` (`/110`
  for trucks, `/50` for 16–23, `/45` for 24–31) — i.e. proportional to the speed at the moment of the call,
  so once per knot it is roughly a 1.7% cut per frame and decays exponentially. `dea` stays non-zero and is
  subtracted every frame until the speed reaches `minCurveSpeed`, where it is cleared.
* A car never goes below `minCurveSpeed` while braking, then resumes accelerating. **`minSpeed` is dead
  data** — it is assigned per class in the constructor and never read anywhere in the 360 scripts. Drop it.

**Arrival** is checked before any of that:

```actionscript
if(this.totalSegments <= YoPathMaker.numSteps || this.a.segment == null)
{
   if(!this.finished && !this.isComputer)
   {
      if(this.ready) { this.mc.visible = false; ... if(this.goal.building != null) { this.goal.building.visible = false; } }
      dispatchEvent(new Event(ON_CAR_FINISH));
   }
   this.speed = 0;
   this.finished = true;
   ...
}
```

A car only counts as ready (`this.ready`) once its route reached its own colour's destination knot
(`setReady(true, knot)` in `YoMap.createSingleCar`), so a half-drawn route finishes the level with `ready =
false` and no destination revealed. Arrival hides the car and its building.

### 3.3 Geometry

A route is a singly-linked chain of `YoSegment`, each a point with `len` and normalised `dx`/`dy` to the next
point. Each XML knot expands into `numSteps = 10` intermediate points from a **cardinal spline** through the
previous, current, next and next-next knots:

```actionscript
this.dx = Utils.getCardinalSplinePoint(this.prevPoint.x,this.startPoint.x,this.endPoint.x,this.nextPoint.x,numStepsFact,this.j,this.car.isTruck ? 0.7 : 0.5);
```

So a 20-knot level is ~200 segments; `pathLength` is the summed length of all of them, and it is what fuel is
charged against.

Per-knot **curvature** is the angle between the incoming and outgoing straight segments, normalised by
`PART_PI = Math.PI * 0.7` and clamped:

```actionscript
this.dist = Math.max(-1,Math.min(1,Utils.angleDifference(this.dist,Math.atan2(this.dy,this.dx)) / Utils.PART_PI));
this.seg2.curve = this.dist;
```

Negative `curve` means a left turn (used for the left indicator), positive means right.

Motion along the chain — this is the entire physics integration:

```actionscript
this.dist = param1.distance + this.speed;
this.end = this.dist >= param1.segment.len;
while(this.end) {
   this.dist -= param1.segment.len;
   if(param1.segment.next == null) { ... param1.segment = null; return false; }
   param1.segment = param1.segment.next;
   ...per-knot triggers...
   this.end = this.dist >= param1.segment.len;
}
param1.distance = this.dist;
param1.x = param1.segment.x + param1.segment.dx * this.dist;
param1.y = param1.segment.y + param1.segment.dy * this.dist;
```

Each car carries three axes: `b` (rear), `a` (front, `b` plus `length`), and for trucks `a1` (head, `b` plus
`length + length2`). All three run the same routine at the same speed, so the body follows the road without
any rigid-body solver.

Triggers are attached to segments by `YoPathMaker.generateCarCurves`, keyed on the knot the segment *leaves*:
`trigger = 1` box, `2` stop hand, `3` biodiesel. A segment also caches its traffic light when
`tl.from == seg.from_knot && tl.stop_at == seg.to_knot`.

### 3.4 Junctions are not decided at runtime

There is no pathfinding, no junction choice and no lane logic. The player's drawn route becomes the segment
chain, and the car simply walks it. Two cars on the same knot go wherever their own chains say. This is why
"drawing the route" is the entire game: the simulation is deterministic playback.

### 3.5 Curve braking and indicators

```actionscript
// YoCar.execute, first thing after the finish check
if(this.axis.segment.curve != 0 && Math.abs(this.axis.segment.curve) > 0.3)
...
   if(this.speed > this.minCurveSpeed && Math.abs(this.axis.segment.curve) > 0.5)
```

Sharp knots (> 0.5) force a brake request. This is a speed/feel effect only — fuel depends on distance alone
(§4), so a twisty route costs the same fuel for the same path length. Indicators blink when the knot being
approached has more than two links: left when `curve < 0`, right otherwise.

### 3.6 Collisions

Broad phase, using a bitmask to avoid testing each pair twice:

```actionscript
if((!this.cars[this.i].isComputer || !this.cars[this.n].isComputer)
   && this.cars[this.i].crashLayer == this.cars[this.n].crashLayer
   && Point.distance(this.cars[this.i].b, this.cars[this.n].b)
      < Math.max(this.cars[this.i].minCrashDistance, this.cars[this.n].minCrashDistance))
```

then narrow phase `checkCollisionAgainstCar` → `checkLinesIntersections` over five hand-placed hit points per
body (`hits[0..4]`), plus a separate polygon for a truck's `head`. Two AI cars never collide with each other
(`!isComputer || !isComputer`), and cars on opposite bridge layers pass through.

On a hit: crash sound, `crashed = true`, both cars get a `Bang` sprite and are multiplied by
`new ColorTransform(0.75,0.75,0.75,1,...)` (a 25% darkening), the level's `crashes_count` increments, and the
loop breaks — `stopCars()` freezes everything for the post-mortem.

### 3.7 Traffic lights

A light is anchored to a directed edge, not a knot position:

```actionscript
_loc2_.from = this.getKnotById(uint(param1.traffic_light[this.k].@knot));
_loc2_.stop_at = this.getKnotById(uint(param1.traffic_light[this.k].@stop_at));
```

and only stops a car whose current segment caches that light while `lightON == 0`. The cycle is a plain frame
counter, three states, with yellow as the last second of green:

```actionscript
private const YELLOW_LIMIT:int = int(Utils.FRAME_RATE);
// execute():
lightON == 0 && counter <= 0  →  green, counter = green_limit
lightON == 2 && counter < YELLOW_LIMIT → yellow
lightON == 1 && counter <= 0  →  red, counter = red_limit
```

`lightON`: 0 red, 1 yellow, 2 green; sprite frame is `lightON + 1`. The countdown text is
`int(Math.floor(counter * 0.02) + 1)` seconds. `type` in the XML is 0 or 1 and is only the initial colour
(`lightON = param1 == 0 ? 0 : 2`).

Lights are present in 12 shipped levels — 35 (3), 36 (5), 37 (2), 38 (2), 43 (6), 44 (4), 45 (2), 46 (2),
48 (2), 70 (4), 73 (2), 74 (1) - 35 lights in total. Note that the normalised JSON in `assets/levels/`
has an empty `trafficLights` array for every level (the exporter missed them), and the top-level README says
no level ships a light; both are wrong. The raw `*_LevelXML_N.bin` files are authoritative.

---

## 4. Fuel

### 4.1 The formula

```actionscript
public function getFuelConsummation(param1:Boolean) : Number
{
   if(param1) { this.temp = Math.max(this.pathLength - (this.length + 0),0) * this.carCC; ... }
   else { this.temp = this.pathProgress * this.carCC; ... }
   ...
   return Math.round(this.temp + this.getStopHandPenalty());
}

private function getStopHandPenalty() : Number
{
   if(this.stopHandUsed > 0) { return 100 * this.stopHandUsed * this.carCC; }
   return 0;
}
```

In words, **per car**:

`fuel = round( pixelsTravelled × carCC + 100 × stopHandsTaken × carCC )`

* `carCC` is the per-class coefficient from §2.1 (1 to 12). A truck costs 12× a small car per pixel.
* The planning figure subtracts the car's own body length, because the nose starts `length` px along the
  route: `Math.max(this.pathLength - this.length, 0) * carCC`.
* The running figure uses `pathProgress`, which is incremented by `this.speed` every tick *before* movement,
  so it leads the actual position by one speed increment.
* A stop hand costs a flat **100 px-equivalent per hand** per car, scaled by `carCC`. It is charged once per
  hand consumed, and a hand is consumed by the first car that drives over it (`mc.visible = false`).
* Fuel is a pure function of distance. Speed, waiting and braking cost nothing; the *route length* is the
  cost. That is why a longer detour is strictly worse and why waiting at a light is free.
* The caller adds the per-car figure with `this.fuelUsed += uint(this.car.getFuelConsummation(false))`
  (YoMap.as l.2169) after resetting `this.fuelUsed = 0` at the top of each sub-tick (l.2130). So each
  tick's total is the sum over player cars of `floor(round(...))`, rebuilt from cumulative
  `pathProgress` every tick.

### 4.2 Budget and failure

`this.fuelMax = Math.min(param1, 1000000);` from `max_fuel` in the XML, defaulting to 10000 when the
attribute is 0. `fuelUsed` is reset to 0 at the start of every sub-tick and rebuilt as the current total.

**Exhaustion (YoMap.as l.2120, l.2177–2198):**

```actionscript
var _loc4_:Boolean = this.fuelMax > this.fuelUsed;   // once per rendered frame, before the tick loop
...
if(_loc4_ && this.fuelMax <= this.fuelUsed)
{
   _loc4_ = false;
   this.stopPlayLoop();                              // level music stops
   YoSoundManager.sounds[SND_OUT_OF_FUEL].play();
   console.mc.fuelglowred.visible = true;
   console.mc.fuelglowred.gotoAndPlay(1);            // red glow animation around the gauge
   // one-time tutorial balloon IN_ORDER_TO_SAVE_FUEL on levels 1–15 except 9 (profile flag
   // showOutfuelBalloon, then cleared)
}
this.gasCounter.text = _loc4_ ? uint(this.fuelMax - this.fuelUsed).toString() : "no fuel";
if(_loc4_) console.updateFuel(uint(this.fuelMax - this.fuelUsed));
else       console.updateFuel(0);
```

So:

* The gauge shows **fuel remaining** = `uint(fuelMax − fuelUsed)` — never fuel used, never a negative
  number. Once `fuelUsed >= fuelMax` the text is the literal **`"no fuel"`**, the bar goes to 0, the red
  glow plays and the level music stops. The sound and glow fire once (guarded by `_loc4_` being true).
* `_loc4_` is then passed into every car's `execute`, which is what makes the coast-down branch in §3.2
  happen: the same tick that empties the tank still ran the cars with `hasFuel = true`; from the next
  tick everything coasts (`×0.972`, 0 at ≤ 0.05) and ignores lights, hands and brakes. Fuel keeps being
  added while coasting; the display simply stays at `"no fuel"`.
* **The run ends** when `!_loc4_` **and** the sum of all player speeds (`_loc3_`) has reached 0, or a car
  crashes, or all player cars have finished (§3.1 step 7). There is **no congrats window** on a crash or
  out-of-fuel: `stopCars()` simply stops the run (`YoCongrats.show` is only called on a win,
  `showCongratsWindow`, l.1516).
* While planning, the display is the full tank (`resetCars`: `console.updateFuel(fuelMax)`,
  `gasCounter.text = fuelMax`; `setMaxFuel` l.1675–1677), and drawing a route shows the selected car's
  projected cost in `miniGasCounter` (§6.5).

### 4.3 Biodiesel

A type-17 garage sets `bioDieselRunning = (triggerOverallpath - length) * carCC` when a player car passes it,
i.e. it re-bases the meter so consumption after that point starts again from ~0. From then on:

```actionscript
if(this.bioDieselRunning > 0)
   return Math.round(this.bioDieselRunning + (this.temp - this.bioDieselRunning) * 0.1 + this.getStopHandPenalty());
```

That factor of 0.1 is the actual reward: everything travelled after the garage costs **10%** of normal. The
planning-side counterpart (`bioDiesel`, used while drawing) mirrors it so the estimate matches the run: the
port sets `PlanBioBase = (distance to the first garage knot − car length) × carCC` while the route is drawn
and applies the same 10% formula in `GetFuel(true)` (see §10 for the one simplification).
Collecting the garage also freezes the sim for `pauseCounter = 30` frames to show "upgraded".

---

## 5. Scoring, medals and records

### 5.1 Score

```actionscript
public function getTotalScore() : int
{ return this.fuel_saved + this.boxes_collected * YoLevels.BOXES_VALUE; }
```

`BOXES_VALUE = 10000`, so one box is worth the same as 10000 px of clean driving — comparable to a whole
small level's budget. Across the shipped set `max_fuel` runs from 1000 to 73000 (level 69) and
`min_medal_score` from 100 to 106300 (level 16). Fuel saved is what the reveal shows, and it is clamped at
zero when the run overspends:

```actionscript
// YoCongrats.show
this.current_grand_total = int(YoLevels.BOXES_VALUE * param3 + Math.max(0,param1 - param2));
```

with `param1 = fuelMax`, `param2 = fuelUsed`, `param3 = boxes`, `param4 = frames`, `param5 = stop hands
used`. Note the score is computed from the *budget minus spend*, not from a stored value, so you cannot
improve a score by spending less than zero.

### 5.2 Medal

One medal per level, no tiers:

```actionscript
this.mc.medal.visible = this.current_grand_total >= YoLevels.getHighScore(YoMainMenu.selected_level);

// YoLevels
public static function getHighScore(param1:uint) : Number { return int(levels_xmls[param1].@min_medal_score); }
```

Thresholds are authored in the XML: from `100` (level 0) up to `106300` (level 16). Because score is
fuel + boxes × 10000, a level with one box has a floor of 10000 — a threshold above that is a statement about
how many boxes you must collect and how cleanly you must drive.

### 5.3 What gets recorded

```actionscript
public function reportWinnings(param1:int, param2:uint, param3:int, param4:int) : uint
{
   var _loc6_:Boolean = this.finished == 0;
   if(this.getTotalScore() < param1 + param2 * YoLevels.BOXES_VALUE || _loc6_ && param1 == 0)
   { _loc5_ = _loc6_ ? 1 : 2; }
   if(_loc5_ != 0)
   { ... YoStorage.setValue("finished",1); ... "fuel_saved", param1 ... "sh_used", param4 ... "boxes_collected", param2 ... }
   return _loc5_;
}
```

Return value drives the congratulations screen: **1 = first completion, 2 = new personal record, 0 = worse
than the stored best** (in which case nothing is written). The stored best is a 4-tuple — `fuel_saved`,
`boxes_collected`, `sh_used`, plus `finished` — and the *only* comparison is total score, so a run with more
boxes but more fuel can beat a cleaner run.

`crashes_count` and `cleanup_count` are tracked separately and never affect the score.

### 5.4 Presentation details worth porting

* The total counts up rather than appearing: step is `Math.ceil(this.total / 160)` above 10000, `/120` above
  1000, `/80` above 100, `/40` otherwise, minimum 1 — i.e. always ~40–160 frames regardless of magnitude.
* The fuel gauge is not linear. `YoUIConsole.fuelPercentage` maps 0–10000 to 0–0.7 of the bar, 10000–20000 to
  0.7–0.9, and 20000–40000 to 0.9–1.0. A full tank therefore reads full at 40000 while smaller budgets sit in
  the bottom 70% of the bar. If you redo the UI, keep or deliberately drop this. (`updateFuel` calls
  `gasbar.scaleY = pct * 0.91` and `gasbar.gotoAndStop(min(10, floor(pct * 10)))`.)
* On a **win** only: `showCongratsWindow` waits ~1200 ms, removes still-visible (unused) stop hands,
  then `YoCongrats.show(fuelMax, fuelUsed, boxes, frames, handsUsed)` computes
  `current_grand_total = BOXES_VALUE*boxes + max(0, fuelMax − fuelUsed)`, reports winnings, counts the
  total up while moving the fuel bar (`updateFuel(int(total − current))`) and flashes `fuelglowred`.
  Crash / out-of-fuel runs show no congrats window.
* Difficulty words shown in the top-score window come from the server, not the XML (see §8).

---

## 6. Drawing the route

### 6.1 The interaction

Press on a car, sweep the pointer along the roads, release. There is no confirm step: the moment the pointer
gets within 64 px of that car's own destination knot, the route snaps, `crosshair.visible` goes false and
drawing ends by itself (`YoMap.onDefinePath` → `stopDefinePath`). A route that never reaches its destination
is left half-drawn, the car drives it anyway and finishes **not ready** (no destination revealed, no score
change).

### 6.2 Choosing the next knot

`YoPathMaker.getClosetsKnotToMouse` is the entire selection rule:

```actionscript
this.d2 = this.d1.links[this.k].target;
if(!(this.d2 == param3 || this.d2 == this.car.from && this.path.length <= 1))
{
   if(this.target_reached == null && int(this.d2.type - 2) == this.car.color && Point.distance(this.d2,param1) < MIN_FINGER_DISTANCE_2)
   { ... this.stick = true; break; }
   this.r3 = this.d1.links[this.k].length;
   this.p = Utils.closestpointonline(this.d1.x,this.d1.y,this.d2.x,this.d2.y,param1.x,param1.y);
   if(Point.distance(this.d1,this.p) <= this.r3 && Point.distance(this.d2,this.p) <= this.r3)
   { this.dx = Point.distance(this.p,param1); if(this.dx < this.len) { this.closest_dot = this.d2; this.closest = this.p; this.len = this.dx; } }
}
```

Read carefully, this is a *nearest-edge* test, not a nearest-knot test:

* Only edges leaving the current knot are considered, so the route is continuous by construction — you
  cannot jump a gap, and you cannot draw through a knot's neighbour's neighbour directly.
* The pointer is projected onto each candidate edge; the edge whose projection is closest to the pointer
  wins, and the **target knot of that edge** becomes the next path entry. `closest` keeps the projected
  point, which is what the drawn line and the live fuel estimate follow.
* `param3` (the knot you just came from) is excluded, which prevents instantly undoing everything.
* Reversing onto the car's own spawn knot (`car.from`) is blocked while the path has ≤ 1 knot.
* `MIN_FINGER_DISTANCE = 32`, `MIN_FINGER_DISTANCE_2 = 64`.

### 6.3 Undo is free

Because the path only ever advances to the edge target *nearest the pointer*, dragging back over the previous
knot pops the last entry:

```actionscript
if(this.prev == this.closest_dot) {
   ... (if the pointer is nearer the previous edge) ...
   this.current = this.prev;
   this.temp = this.path.splice(this.path.length - 1,1)[0];
   ...
   this.car.removeLastSegs(numSteps);
   this.generateCarCurves(2);
}
```

`generateCarCurves(2)` / `(2,1)` rebuilds only the last two knots' worth of spline points, so drawing stays
cheap and the road under the car is never rebuilt. `removeLastSegs` and the splice also undo the biodiesel
booking and the stop-hand "drawing car" claim attached to the removed knots.

### 6.4 Editing a saved route

Pressing on a car calls `path_maker.resetPath(car, car.start)` and, depending on state, pre-loads the
existing route. Because `path` is a linked list of live segments, the loader replays it:

```actionscript
_loc5_ = _loc2_.path;
while(_loc5_ != null) {
   if(_loc5_.to_knot != null && this.path_maker.getLastKnot() != _loc5_.to_knot) { this.path_maker.add(_loc5_.to_knot); }
   _loc5_ = _loc5_.next;
}
```

Truncation-then-redraw is the normal edit: `path_maker.seek(this.painter.lastTouched.current)` returns the
index of the knot under the pointer on the drawn line, and `path_maker.removeFrom(_loc2_ + 1)` cuts the route
there, so a new sweep replaces the tail.

### 6.5 The live fuel estimate

While drawing, the console shows the *projected* cost of the route so far:

```actionscript
this.updateMiniGasCounter(this.selected_car.getFuelConsummation(true),this.selected_car.bioDieselCounter > 0);
```

`getFuelConsummation(true)` uses `pathLength − length` times `carCC` (§4.1). This is a straight-line
distance of the spline, so it updates continuously and is exact for the route as drawn — the only mismatch
with the finished run is the one-speed-increment lead noted in §4.1.

### 6.6 Arrow rendering

The route is drawn as arrows, not a solid line. `YoArrowPainter.lineTo` walks the polyline 18 px at a time
(`this.i += 18;`), placing an arrow sprite each step, rotating it to the segment angle, and advancing a
20-frame cycle:

```actionscript
this.arr.gotoAndPlay(this.f);
this.f += 10;
if(this.f > 20) { this.f = 1; }
```

The head is a separate crosshair until the destination is reached. `ARROWS_MAX = 512` caps the sprite pool — a
visual cap only; there is no cap on path length.

### 6.7 Saving and replaying

Per car, under `profile/slot{slot}/level{level}/car{index}`:

| key | meaning |
|---|---|
| `path` | array of knot ids (`flushPathInto` writes `path[i].id`) |
| `drawing_x`, `drawing_y` | the last arrow-head position (`car.lastHeadPos`) |

Only persisted `if(_loc2_.length > 1)`, i.e. a route must have at least two knots. On load,
`YoMap.createSingleCar` replays the array through `path_maker.add` but **skips knots until it reaches
`car.start`**:

```actionscript
if(this.car.isComputer || _loc3_ == this.car.start) { _loc4_ = true; }
if(_loc4_) { this.path_maker.add(_loc3_); ... }
```

so a saved path is accepted only if it passes through the knot the car must reach first, and any leading
knots before it are discarded. A saved path whose ids exceed `this.knots.length` is truncated at that point —
that is the only compatibility check, and it is why re-authoring a level silently invalidates saves.

---

## 7. Progression, profiles and saves

### 7.1 Every level is open (in this build)

```actionscript
public static function isLevelAvailable(param1:int) : Boolean
{ return true; }
```

The gate that actually stops you is UI-only, in `YoMainMenu`:

```actionscript
_loc2_ = YoLevels.profiles[profile_slot].levels[_loc1_].finished != 0;   // previous available level cleared
this.mc.lock_mc.visible = !(selected_level == 0 || _loc2_ || UNLOCK_ALL_LEVELS);
```

and the level grid uses the same predicate: `(_loc5_ == 1 || _loc5_ <= _loc6_ || ... || UNLOCK_ALL_LEVELS)
&& YoLevels.isLevelAvailable(_loc5_ - 1)`. So the intended rule is **level N unlocks when level N−1 has been
completed**, level 0 is always open, 15 levels per page (`LEVELS_PER_PAGE = 15`), five pages. A port that
keeps `isLevelAvailable` returning `true` will have no progression at all — this is the most consequential
one-line behaviour difference to decide about.

### 7.2 Debug/cheat codes

Two hidden button sequences on the main menu, accumulated as `L`/`R`:

```actionscript
this.code_str += MovieClip(param1.currentTarget).name == "code0" ? "L" : "R";
if(this.code_str == "RLRLRRLLR") { ...; UNLOCK_ALL_LEVELS = true; this.code_str = ""; }
else if(this.code_str == "LLLLRRRRL") { ...; this.unmountState(MENU_STATE_DOWNLOAD_LEVELS); this.code_str = ""; }
```

`RLRLRRLLR` unlocks every level for the session; `LLLLRRRRL` opens the level-download screen (dead in a port).

### 7.3 Storage layout

`SharedObject.getLocal("_trafficwonder/" + name, "/", false)` — one shared object per slot, keys are
slash-separated paths, and `YoStorage.VARS` is a whitelist with per-key types (`INT`, `NUMBER`, `STRING50`,
`ARRAY`). Reading an undeclared key returns `undefined`, so an unknown key is silently dropped rather than
created.

```
config
profile/slot0..2
profile/slotN/level0..74
profile/slotN/levelM/car0..15
```

| scope | keys |
|---|---|
| `config` | `validate_levels`, `rem`, `show_routes`, `show_autoplay`, `master_volume`, `type1_volume`, `type2_volume`, `device_id`, `noa`, `times_playback` |
| `profile/slotN` | `synchronized`, `player_name` |
| `.../levelM` | `synchronized`, `finished`, `fuel_saved`, `boxes_collected`, `cleanup_count`, `crashes_count`, `sh_used`, `last_req`, `stophands` (array of knot ids) |
| `.../levelM/carI` | `path`, `drawing_x`, `drawing_y` |

Three profiles, named or `EMPTY_PROFILE`. `YoLevel.cleanUpLevelData` wipes the level record plus its 16 car
sub-records.

### 7.4 Stop hands are a shared, profile-wide budget

`INITAL_STOPHANDS_AVAILABLE = 18` for the **whole profile**, not per level. Usage is the sum of each level's
best `stophands_used`:

```actionscript
this.total_stophands_used += this.levels[this.loading_level].stophands_used;
...
TrafficWonderApp.instance.console.mc.hand_mc.amount.text
   = Math.max(0,YoLevels.INITAL_STOPHANDS_AVAILABLE - this.i);
```

Re-solving a level with fewer hands refunds them, highlighted in orange with a "you got a stop hand back"
balloon. Because the budget is global, a port that gives each level its own 18 hands changes the economy
completely.

A hand is placed on a knot (`type <= 1`, ≥ 2 links) by clicking, and belongs to whichever car's currently
drawn route passes closest to it (`YoStopHand.setDrawingCar`); the first car to reach it consumes it for 30
frames and `+1` on `stopHandUsed`.

**Placing / removing (YoMap.as):**

* `stopHandClick` (l.334) — the hand button. `balloon.close(true)`; if not already placing:
  `int(hand_mc.amount.text) <= 0` → `SND_CONFIRM_NO` and return; else `SND_STOPHAND_ON`, and if not
  animating: `closeDialogs()`, `clearHighlight()`, `clearTimers()`, `resetCars()`, `lastAction = ACTION_RESET`,
  `redrawAllCarsPath(null)`; then `showingStopHands = true`, `hand_mc.gotoAndStop(2)` and the stage
  `CLICK` listener `checkForStopHandPositioning` is attached (level 9 shows the PLACE_THE_STOPHAND balloon).
* `checkForStopHandPositioning` (l.370) — one click on the map while placing: `showingStopHands = false`,
  listener removed, `hand_mc.gotoAndStop(1)`; find the nearest knot within **100 px**
  (`Point.distance` to the click, among knots with `type <= 1 && totalLinks > 1 && stophand == null`); if
  none, `SND_CONFIRM_NO`; otherwise `resetCars()`, `redrawAllCarsPath(null)`, create the `YoStopHand` on that
  knot (`YoKnot.placeStopHand()` refuses `type > 1 || totalLinks < 2`, returns false if one is already there),
  `SND_STOPHAND_IN`, `saveStopHandsData()`, `refreshStopHandsConsole()`.
* `removeStopHand` (l.443) — clicking an existing hand while not placing: `resetCars()`,
  `redrawAllCarsPath(null)`, remove it from the knot, `SND_STOPHAND_OUT`, `saveStopHandsData()`,
  `refreshStopHandsConsole()` (the hand is refunded).
* `refreshStopHandsConsole` (l.847) — sets `hand_mc.amount.text = max(0, 18 − total_stophands_used)`;
  hands placed on the current level are counted against the budget, surplus from a better previous
  result is refunded with the "you got a stop hand back" highlight.
* `stopPlacingStopHands` (l.472) — `showingStopHands = false`, listener removed, `hand_mc.gotoAndStop(1)`;
  called from `resetCars`, `playClick` (GO) and the reset flow.
* Consuming a hand: `YoCar.moveAxis` on leaving the knot (`!isComputer`, and not a box knot) sets
  `stopHandCounter = 1`, hides the hand, `++stopHandUsed`, `ON_STOP_HAND` → `carStopHandCollected`
  (`SND_STOPHAND_PASS`); the 30-tick hold and the `100 × carCC` cost follow (§3.2, §4.1).

**Rewind vs reset vs GO/STOP (YoMap.as):**

* `playClick` (l.614) — GO. While animating and visible: first click → `SND_CLICK`, `play_arrow` frame 2,
  `paused = true`; next click → `SND_PLAY`, `play_arrow` frame 3, `paused = false`. Otherwise:
  `closeDialogs()`, `cleanUpAllCrashes()`, `stopPlacingStopHands()`, clear timers/highlight, `startCars()`
  (resets `fuelUsed = 0`, boxes/hands/lights, `car.begin()`), `lastAction = ACTION_PLAY`.
* `rewindClick` (l.655) — `SND_RESET`, `resetCars()` (planning loop, `reset = true`, `stopPlacingStopHands()`,
  `stopCars()`, `crashed = false`, fuel display back to `fuelMax`, `selected_car = null`, remove
  `miniGasCounter`, boxes/hands visible again, lights `begin()`), planning loop; **routes and placed hands
  are kept**, `fuelUsed = 0`, `lastAction = ACTION_RESET`.
* `resetClick` (l.667) — sums `getFuelConsummation(true)` over all non-AI cars; if that is 0 **and**
  `totalStopHands == 0`, only `SND_CLICK`; else `resetCars()` and a confirm dialog: *"Be aware, all
  progress on this level including score will be lost. Are you sure you still want to do this?"* On
  confirm → `resetAllCarsPaths` (l.698): clear every line, `resetCars()`, every player `removeAllSegs()` +
  `path = []`, destroy all stop hands, `totalStopHands = 0`, save, `increaseCleanUpCount()`, `resetToZero()`,
  `submitScore 0`, refresh console/best. `resetToZero` zeroes `fuel_saved`, `boxes_collected`,
  `sh_used`, keeps `finished`, `crashes_count`, `cleanup_count`.

### 7.5 Device identity / ad switch

`device_id` = `Utils.generate50code()` (40 chars from a 36-symbol alphabet: `0-9` plus `QAZWSXEDCRFVTGBYHNUJMIKOLP`)
+ `"_" + DEVICE_CODE`. `config/noa` disables ads only if it equals `MD5.hash(DEVICE_ID + "_noads")` — keep the
field, drop the mechanism.

---

## 8. Server features (all dead, all must be stubbed)

`TrafficWonderApp.SERVER = "http://www.trafficwonderapp.com"`, `VERSION = "1.5.14"`. Every call is a POST of
`URLVariables` to a path under `/scripts/`, and every response is form-urlencoded and parsed the same way:

```actionscript
server_response = new URLVariables(String(this.loader.data));
no_errors = server_response.e == "none";
if(no_errors) { switch(int(server_response.req)) { ... } }
```

so each reply carries `req` (echo of the request type) and `e` (`"none"` on success).

| path | purpose | sends | returns |
|---|---|---|---|
| `/scripts/startup/` | copy validation, ad switch, remote code | `did, version, screenResolutionX, screenResolutionY, manufacturer, os` | `action` (203 = hide banners), `dfile` (an SWF to load and call `.initialize(app)` on) |
| `/scripts/score/` | submit a level result | `did, secs, chs, cnu, slot, level, rid, score, paths, shs, version, nickname` | `slot, rank, rank_level, next_level_away, rank_diff, player_pos, rid` |
| `/scripts/profile/` | refresh rank | `did, slot, version` | same rank fields |
| `/scripts/leaderboard/` | top-20 | `did, version` | `lpos0..19`, `player0..2_level/_pos/_perc/_nickname`, `total_players` |
| `/scripts/leaderboard_records/` | per-player records | `did, index, version, sch` | up to 28 `pN_level` entries |
| `/scripts/player_profile/` | another player's card | `did, pid, version` | `country, nickname, boxes, medals, stops, score, player_pos, total_players, rank_level, crashes`, `lNn/lNs/lNm/lNb/lNsh/lNdf` |
| `/scripts/restore/` | cloud save up/download, device link | `did, code, nid` (`"link"` = activation) | the whole 3 × 75 save tree as `s{slot}_{level}_fuel\|boxes\|shs\|crhs\|clnus\|cars\|stops`, plus `s{slot}_nn` |
| `/scripts/getlevel/` | paid level unlock code | `did, code, version` | unlock |
| `/scripts/getlevelinfo/` | difficulty + top scores for a level | `did, level, version` | difficulty index and per-player rows |

`paths` is the comma-separated knot ids each car drove (`YoCar.path_knots_ids`), and `shs` the stop-hand
usage — i.e. the server is what makes routes comparable, which is exactly what a native port loses.

### What a port must do

1. **Level art.** `levels/level{N}.swf` is fetched from the server and cached under
   `File.applicationStorageDirectory` when it is not already there:
   `if(YoCommunication.valid) { level_loader_url.load(new URLRequest(SERVER + "/data/" + _loc3_)); } else { downloading = -2; }`.
   Bundle whatever exists (0–44) and accept that 45–74 have no `Level{n}_BG` art at all.
2. **Delete `dfile`.** The startup response can pull an arbitrary SWF and run it with `allowCodeImport = true`
   inside the game's security domain. There is no legitimate use for this in a native port.
3. **Force `valid = true`.** `YoCommunication.valid` gates the next-level button:

   ```actionscript
   if(this.jumpToNextLevel) {
      if(YoCommunication.valid) { ... startLevel(); }
      else { ...; TrafficWonderApp.instance.map.showMainMenu(); }
   }
   ```

   and a failed startup call sets `valid = false`. Offline, the original literally cannot advance past the
   congratulations screen. Keep the flag, hard-code it to true.
4. **Rank/leaderboards** become local: best score per level per profile already exists (`fuel_saved`,
   `boxes_collected`), so a local table is a straight replacement. `rank`, `rank_level`, `next_level_away`
   and the 20-slot ladder have no offline equivalent — either drop the screens or derive them locally.
5. **Restore** becomes an import/export of the same key tree (§7.3).
6. **Buy links**: `navigateToURL` to `trafficwonderapp.com/?device=...` in `YoMap.buyGame` and
   `YoMainMenu.buyGame`, plus a Twitter link — remove.

---

## 9. Gotchas that will bite a reimplementation

1. **Fixed 50 Hz, no delta time.** Speeds are px/frame, lights count in frames, `pauseCounter` is frames,
   the level clock is `int(framesCounter / Utils.FRAME_RATE)`. Convert once, at the boundary, if at all.
2. **Speed is tied to the canvas size.** All lengths (24–75 px, 100 px stop-hand penalty, 32/64 px snap
   radii, 18 px arrow spacing, 5 px junction dots) are in a 1166×768 authoring space. Rescaling the art
   means rescaling `maxSpeed`, `length`, `minCrashDistance` and `carCC` consistently, or the simulation
   changes character.
3. **`colored_path` does nothing.** It is read and passed as `param2`, then immediately destroyed:
   `createSingleCar` starts with `param2 = false;`. Do not implement it as "pre-solved levels"; levels 0, 1,
   14, 19, 22, 25, 35 and 68 have it false and are still drawn by the player.
4. **`isLevelAvailable` returns `true` unconditionally.** Progression exists only in the menu's lock flag
   (§7.1). Decide deliberately whether to restore real gating.
5. **Offline kills next-level** via `YoCommunication.valid` (§8).
6. **Collision shapes are not data.** Five hand-placed points per body plus a truck head polygon, defined
   inside the `Car`/`TruckHead` symbols. A port needs those authoring shapes; nothing in the XML hints at
   them. The broad phase constant `minCrashDistance` is doubled in the constructor — easy to miss.
7. **`fuelUsed` is reset every sub-tick** inside the multiplier loop, and `fuel` is a function of cumulative
   `pathProgress`, so the reset is correct. "Fixing" it double-counts.
8. **`pathProgress` leads the car by one speed increment**, because it is advanced before `moveAxis`. Fuel is
   therefore charged for one frame of travel that has not happened yet, and the live estimate subtracts the
   car's own `length`. Both effects are small but visible over a long route.
9. **A stop hand is consumed by the first car only**, holds that car for 30 frames, and costs
   `100 × carCC` px-equivalent. The profile-wide 18-hand budget is a *sum of per-level bests*, so improving
   a level refunds hands.
10. **`pauseCounter = 30` freezes the whole simulation** on box pickup and biodiesel upgrade. At 4× or 500×
    speed the freeze is still 30 *rendered* frames, not 30 sub-ticks.
11. **Destination art is not in the level XML.** `LevelsLinks.bin` maps `level → {knot, movie, s_rot, skipadd}`
    and the building's colour frame comes from the movie-name prefix (`yel→1, blu→2, red→3, pur→4, sea→5,
    ora→6, gre→7`), else `totalFrames`; `biodiesel` creates a `BioDieselGarage` using `s_rot`;
    `skipadd="true"` keeps it out of the blink list. `YoLevels.disableBuildings` hides unclaimed buildings
    once every playable car is ready.
12. **Level 40 overrides two car sprites** to frames 49/50 by car index (§2.3).
13. **Instruction balloons are hard-coded by level index** in `YoMap.finishCreateCars` (0, 3, 5, 6, 7, 8, 9,
    11, 12, 14, 19, 35) and `onDefinePath` (0, 1, 2), plus a rotating quote every 4th level from 17:
    `if((YoMainMenu.selected_level - 1) % 4 == 0)`. Port these as data, not logic.
14. **`LOW_PERFORMANCE` is visual only** — it caches cars as bitmaps and hides lights and indicators after 60
    consecutive seconds under 30 fps, but never changes physics. Safe to drop.
15. **The "8×" button is really 500×,** and 500 sub-ticks per frame will skip visible event boundaries; the
    original accepts that. Use a fixed-step accumulator if you want deterministic fast-forward.
16. **Trucks have three axes** (`b`, `a`, `a1`) and a separate `head` clip whose rotation is set at spawn and
    then follows `a`. A truck's collision polygon is not just a longer car.
17. **End of game** is `YoCongrats` → `map.showEndOfGameFree()` → `setTimeout(showEndOfGameFreeDialog, 500)`,
    which stops the cars and plays the `Ending` movie, then the credits: a `CreditsBitmapData` pushed through
    `YoScrolling`, which is **drag + inertia** (`this.bitmap.y += this.diff * 0.3; this.diff *= 0.97;`), not an
    auto-scroller. After level 74 there is nothing else.

### 9.1 Genuinely unclear

Stated as open rather than guessed:

* **Vehicle class E (types 40–47) has no name.** Its parameters are known and its behaviour is fully
  determined, but the sprite frames 41–48 carry no labels and no other file names them. Pick anything
  consistent with "2.5 max speed, 27 px, carCC 2.8".
* **Exact collision polygons.** The five hit points are placed inside the `Car`/`TruckHead` symbols; only
  their count and the intersection routine are visible in the decompiled code. Re-derive them from the
  exported shapes, or approximate with oriented boxes.
* **`YoStopHand` attribution ties.** The hand's owning car is chosen by shortest drawn approach distance with
  a strict `>` comparison, so the first writer wins an exact tie. Whether the original ever hits an exact tie
  in practice is unknown.
* **Art for levels 45–74 does not exist.** Those maps ship complete, but no `Level{n}_BG` class was compiled
  in and the server copy is gone. Any port either draws new art or reuses earlier levels' art.
* **`last_req` / `synchronized`** are bookkeeping for the dead score queue; their only local effect is that a
  pending request is retried on the next launch. Irrelevant once the network calls are removed.

---

## 10. Port notes: fuel, stop hands, pause, rewind, reset (verified against the AS3, 2026-12-17)

What `app\TrafficWonder\GameView.Play.cs` / `RenderHud.cs` / `RenderGame.cs` do, and where they
deliberately differ from the original:

| Original (AS3) | Port |
|---|---|
| `fuelUsed = 0` then `+= uint(car.getFuelConsummation(false))` each tick | `_fuelUsed = 0` then `+= Math.Floor(c.GetFuel(false))` in `OnTick` |
| `gasCounter` = `uint(fuelMax − fuelUsed)` or `"no fuel"` | `FuelRemaining`; gauge shows the integer, or `"no fuel"` with red border/glow when `!_fuelRemains` |
| `_loc4_ = fuelMax > fuelUsed` once per rendered frame; false after the tank empties, stays false | `_fuelRemains` set false once in `OnTick` when `_fuelMax <= _fuelUsed`; plays `_snd_out_of_fuel_`; reset only by rewind/reset/GO |
| `updateFuel` uses the absolute `fuelPercentage` curve (0–40000 → 0–100 %) | **Deviation:** bar fill is `remaining / fuelMax` so a small level's tank starts full; the number is the original's |
| `fuelglowred` animated sprite | **Deviation:** drawn pulsing red border around the gauge |
| `YoCongrats`: win only, `fuelSaved = max(0, fuelMax − fuelUsed)`, boxes × 10000, count-up | same `fuelSaved`/score in `FinishRun`; the port's own result card also shows for crash / out-of-fuel (**existing design, kept**) |
| `paused` toggled by GO/STOP; tick early-outs | `_paused`; `ToggleGo`; `■ STOP` / `▶ RESUME` / `▶ GO`; PAUSED badge (badge is a port addition) |
| Hand button → click within 100 px → place; click hand → remove; budget 18 profile-wide | `g_hand` (`TogglePlacementMode`) + `PlaceStopHandAt` (100 px, `CanHoldStopHand`), `RemoveStopHand`, `ToggleStopHandAt` (right-click, port convenience), blue rings + hint bar (port additions) |
| Reset confirm dialog, exact text; nothing drawn → click only | `RequestResetLevel` → `RenderConfirmDialog` (`confirm_yes` / `confirm_no`, modal), same text and sounds |
| Rewind keeps routes + hands; `fuelUsed = 0` | `RewindRun` → `ResetRunState(keepSelection: false)` |
| Reset wipes routes, hands, `fuel_saved`/`boxes`/`sh_used`; keeps `finished` | `ConfirmResetLevel` clears routes + `_levelHands`, saves, zeroes `FuelSaved`/`Boxes`/`ShUsed`/`BestScore`, keeps `Finished` |
| Planning: `setupBioDiesel` at the first garage on the route makes `getFuelConsummation(true)` = `round(bioDiesel + (temp − bioDiesel) × 0.1 + penalty)`; `updateBioDieselPos` / `bioDieselCounter` re-computes that base as the route grows | `CarRuntime.PlanBioBase` (set in `RebuildPlayerPlanned`: distance to the first garage knot × carCC, minus car length); `GetFuel(planning: true)` uses the same 10% formula when `PlanBioBase > 0` (**simplification:** the first garage is the base; a route spanning > 200 px past it with further garage knots is not re-based a second time) |
| `updateMiniGasCounter` colour: red when `allCarsFuel ≥ fuelMax`, green when the selected car has biodiesel, grey otherwise | fuel tag beside the selected car: red when `PlannedFuelTotal() ≥ _fuelMax`, green when `sel.PlanBioBase > 0`, grey otherwise |
| Balloons `IN_ORDER_TO_SAVE_FUEL` (levels 1–15 except 9, once per profile, when the tank runs dry) and `YOU_CAN_PRESS_REWIND` (levels 1–15, once per profile, on the first crash) | one-time `_flashMsg` banner + `ShowOutfuelBalloon` / `ShowRewindBalloon` save flags (**text is a short port paraphrase; the original art balloons are not drawn**) |

---

## 11. Port notes: sprites, collision, audio, settings, dialogs (2026-12-17 late)

| Original (AS3) | Port |
|---|---|
| `Car` frame = `type + 1` (`gotoAndStop(param1 + 1)`); `TruckHead` at the front axle for truck types; trailer from `Car` frames 33–40 | `DrawCar` draws `car\{frame}.png` at `(B.X, B.Y)` origin (35.5, 30.95) rotated by heading; trucks also draw `truck\{clamp(frame−32,1,8)}.png` at `(A.X, A.Y)` origin (22.5, 30.95); level #41 (index 40) keeps its special frames (index 1 → 49, 0/2 → 50) |
| `YoCar.updateHits` 5-point hit pentagons, `checkCollisionAgainstCar`, `checkLinesIntersections`, `Utils.checkLineIntersection`, `minCrashDistance` pre-check, same `CrashLayer`, AI–AI ignored | same in `Sim.cs` (`CarShape` pentagons + `Hit` transforms); still not the original's per-pixel bitmap test |
| `YoLevels.setLevel`: destination building = named clip inside `Level{n}_Top`; `BioDieselGarage` created when `movie == "biodiesel"` and no clip; `BuildingColor` frame 1–7 fallback for `yel/blu/red/pur/sea/ora/gre` | `_Top` exported flattened per level (`top\top{n}.png` + `top_art.json`, 45 levels) and drawn above layer-0 cars / below layer-1 cars; `garage\1.png` at `(x−53, y−47.5)`; `buildcol\{colour+1}.png` at `(x−60, y−30)` **only when the level has no `_Top`** (#46–75) |
| `BoxesAsset` frame = colour + 1, origin (17, 13) | `box\{colour+1}.png` at `(x−17, y−13)`; vector fallback if the PNG is missing |
| `YoTrafficLight`: `mc.gotoAndStop(lightON + 1)` and `secs.text = int(Math.floor(counter * 0.02) + 1)` | `light\{on+1}.png` (origin 20.25, 32) rotated by `Rotation`; a mask covers the baked "8" and the live `max(1, floor(_lightCounter*0.02)+1)` is drawn as text |
| `YoBalloon` captions by level: 0 PRESS_THE_YELLOW_CAR, 1 VEHICLES_WILL_SLOW_DOWN_ON_CURVES, 2 …_ON_JUNCTIONS, 3 AVOID_CRASHES, 5 turn-off-autoplay dialog when `show_autoplay`, 6 THE_LESS_FUEL_YOU_USE, 7 SOME_VEHICLES_MIGHT_GO_FASTER, 8 DEPENDING_ON_THEIR_ENGINE_SIZE, 9 STOPHAND_ALLOWS_YOU_TO_STOP, 11 BOXES_CAN_BE_ONLY_COLLECTED, 12 TRY_TURNING_THE_BLUE_CAR, 14 ALTERNATIVE_FUEL_GARAGE, 19 YOU_CAN_ONLY_CONTROL_COLORED_CARS, 35 TRAFFIC_LIGHTS_ARE | paraphrased captions in `LevelHint` shown as one banner balloon on the HUD strip while a route exists and not all cars are ready; level 6 with autoplay on also shows a hint; original art balloons not drawn |
| Quote panel: `selected_level >= 17 && (selected_level − 1) % 4 == 0` → `balloon.showQuote((selected_level − 17) / 4)`; index into `quotes.json` | `_quoteOpen` in `OpenLevel` with `_cat.Quotes[(n−17)/4]`; modal panel with `quote_close`; `_snd_balloon_` on open, `_snd_balloon_hide_` on close (Esc/Enter/Space/click); quotes.json is a plain JSON array |
| `show_autoplay` default 0; `valid_autoplay = show_autoplay && definePathCounter > 35` → `startCars`; level-6 `showTurnOffAutoplay()` dialog; `turnOffAutoplay` sets `show_autoplay = false` and saves | `SaveData.ShowAutoplay` default false; `_autoplayDialog = Index == 5 && ShowAutoplay`; `CheckAutoplay()` counts frames while all coloured cars are ready and calls `StartRun()` after 35; dialog `autoplay_keep` / `autoplay_off` (the latter persists `ShowAutoplay=false`); rewinding clears the counter so a stopped run does not restart itself |
| `show_routes` default 1 | `SaveData.ShowRoutes` gates `DrawRoutes` (and route arrowheads); switch in SETTINGS |
| `master_volume` 1, `type1_volume` 1 (effects), `type2_volume` 0.75 (music), all persisted | `Sound.MasterVolume` / `SfxVolume` / `MusicVolume` + `SaveData.MasterVolume` / `SfxVolume` / `MusicVolume`; SETTINGS sliders step 0..1 in 25% clicks (the original drags continuously) |
| `startCars`: `t = min(ready, 6)`; `SND_MUSIC3_CARS1 + t − 1` for level < 26 or ≥ 60, `SND_MUSIC2_CARS1 + t − 1` for < 46, else `SND_MUSIC1_CARS1 + t − 1`; `stopPlanningModeLoop` | `Sound.StartRunMusic(levelIndex, readyCount)`; `StartPlanningLoop` / `StopPlanningLoop` |
| `YoCongrats`: `SND_SCORE_PANEL` on show, `SND_BEST_RESULT` / `SND_START_COUNT_UP`, box cues while counting, `SND_MEDAL` on check, `SND_END_COUNT_UP` at the end; `SND_FINISH` on crash? (crash bumps only sound `_snd_crash_`; the result card uses `_snd_finish_` in the port) | `_resultSoundPhase` in `AdvanceGame` (`OnScoreCountEnd`, `UpdateResultSounds`); `FinishRun` win → `_snd_score_panel_`, crash → `_snd_finish_`; result buttons play `_snd_score_panel_hide_` |
| `YoChallengesMap`: finished card frames 2/3 (score below / at high score) and 4/5 (below / at high score, `stophands_used > 0`); available frame 6 | port grid draws the red corner badge on finished cards with `ShUsed > 0`, scenario the original's frame 3/5 marker; layout stays the port's 5×3 card grid |
| `YoMainMenu`: Twitter / Facebook icons and support button | `menu_twitter` / `menu_facebook` / `menu_support` hit rects; `OpenLink` opens `http://www.facebook.com/pages/Traffic-Wonder/330465386970870`, `http://twitter.com/#!/trafficwonder`, `mailto:support@trafficwonderapp.com` in the default handler |
| `YoRankWindow` / pyramid rank (server) | not reproduced (offline port) |

---

## Appendix — level index (all 75)

Counts are from the XML. `lights` is counted from the raw binaries because the JSON export loses them.
`dst` = destination knots (2–8), `box` = box knots (10–16), `brg` = bridge knots (18).

| # | name | cars | knots | dst | box | brg | lights | max_fuel | medal |
|---|---|---|---|---|---|---|---|---|---|
| 0 | Tutorial 1 - Conduct a car | 1 | 15 | 1 | 0 | 0 | 0 | 1000 | 100 |
| 1 | Tutorial 2 - Junctions and Speed | 1 | 11 | 1 | 0 | 0 | 0 | 1000 | 140 |
| 2 | Junctions | 2 | 19 | 2 | 0 | 0 | 0 | 1500 | 150 |
| 3 | First Crash | 2 | 17 | 2 | 0 | 0 | 0 | 1300 | 90 |
| 4 | understanding fuel | 2 | 28 | 2 | 0 | 0 | 0 | 1420 | 1 |
| 5 | mini puzzel | 3 | 30 | 3 | 0 | 0 | 0 | 2650 | 30 |
| 6 | first mini puzzle | 4 | 41 | 4 | 0 | 0 | 0 | 4200 | 800 |
| 7 | Van introduction | 2 | 25 | 2 | 0 | 0 | 0 | 4200 | 300 |
| 8 | fuel burning | 2 | 34 | 2 | 0 | 0 | 0 | 3700 | 30 |
| 9 | stop hands introduction | 3 | 53 | 3 | 0 | 2 | 0 | 7200 | 20 |
| 10 | last training | 4 | 43 | 4 | 0 | 0 | 0 | 15000 | 600 |
| 11 | First BOX | 4 | 33 | 4 | 1 | 0 | 0 | 8500 | 10150 |
| 12 | important curves | 4 | 35 | 4 | 2 | 0 | 0 | 8550 | 20000 |
| 13 | one but two | 3 | 26 | 3 | 2 | 0 | 0 | 4430 | 20550 |
| 14 | Tutorial 5 - Game mechanics | 4 | 31 | 4 | 0 | 0 | 0 | 3000 | 300 |
| 15 | mini puzzle with colored cars | 4 | 64 | 4 | 3 | 0 | 0 | 8400 | 30000 |
| 16 | boxes party | 5 | 73 | 5 | 10 | 0 | 0 | 41000 | 106300 |
| 17 | tricky boxes | 3 | 31 | 4 | 3 | 0 | 0 | 7500 | 34700 |
| 18 | First 6 cars same type | 6 | 48 | 6 | 0 | 0 | 0 | 6000 | 284 |
| 19 | Tutorial 4 - Mini puzzle | 6 | 44 | 2 | 0 | 0 | 0 | 3500 | 900 |
| 20 | oval | 6 | 54 | 4 | 5 | 0 | 0 | 14000 | 52200 |
| 21 | boxes pary | 4 | 35 | 4 | 5 | 0 | 0 | 8500 | 54000 |
| 22 | Genesis | 6 | 66 | 6 | 2 | 0 | 0 | 17500 | 20100 |
| 23 | arch of triumph, paris | 11 | 117 | 4 | 3 | 0 | 0 | 12000 | 30500 |
| 24 | Central London | 9 | 160 | 4 | 3 | 0 | 0 | 5200 | 30000 |
| 25 | Motorway | 11 | 106 | 4 | 6 | 0 | 0 | 6600 | 60000 |
| 26 | lookseasy | 4 | 48 | 4 | 4 | 0 | 0 | 20500 | 40000 |
| 27 | first tunnel | 7 | 95 | 4 | 1 | 2 | 0 | 17000 | 10800 |
| 28 | crazyness | 5 | 57 | 4 | 2 | 0 | 0 | 17000 | 20000 |
| 29 | the comb | 5 | 55 | 5 | 5 | 0 | 0 | 13000 | 50000 |
| 30 | behind the lorry | 6 | 86 | 5 | 3 | 0 | 0 | 20000 | 30000 |
| 31 | hmmmm2 | 6 | 32 | 5 | 4 | 0 | 0 | 10000 | 41000 |
| 32 | easier? | 6 | 62 | 6 | 2 | 0 | 0 | 8000 | 22000 |
| 33 | three towers | 7 | 59 | 2 | 2 | 0 | 0 | 6500 | 20000 |
| 34 | top level mistery | 9 | 103 | 4 | 4 | 3 | 0 | 8000 | 41000 |
| 35 | Intro to traffic lights | 6 | 68 | 3 | 2 | 0 | 3 | 12000 | 20800 |
| 36 | simple traffic lights | 4 | 65 | 2 | 3 | 0 | 5 | 7000 | 30000 |
| 37 | crazy purple | 7 | 78 | 4 | 3 | 0 | 2 | 11000 | 31000 |
| 38 | super cars | 8 | 91 | 4 | 4 | 0 | 2 | 38000 | 40200 |
| 39 | lorry intro | 2 | 55 | 2 | 2 | 0 | 0 | 30000 | 25000 |
| 40 | big bridge | 6 | 108 | 3 | 3 | 2 | 0 | 10000 | 31000 |
| 41 | car rain | 10 | 80 | 3 | 5 | 0 | 0 | 12000 | 50500 |
| 42 | spiral | 4 | 79 | 4 | 3 | 0 | 0 | 19000 | 41000 |
| 43 | all features and cars | 7 | 86 | 6 | 6 | 2 | 6 | 35000 | 64400 |
| 44 | super traffic lights | 4 | 54 | 4 | 3 | 0 | 4 | 10000 | 32200 |
| 45 | just | 6 | 87 | 3 | 3 | 0 | 2 | 14000 | 31200 |
| 46 | simple | 5 | 81 | 4 | 4 | 0 | 2 | 26500 | 20500 |
| 47 | confusioness | 4 | 102 | 15 | 8 | 0 | 0 | 6800 | 70400 |
| 48 | simple crazyness (done) | 6 | 78 | 2 | 4 | 0 | 2 | 14000 | 41200 |
| 49 | Tokyo | 6 | 33 | 6 | 3 | 0 | 0 | 15000 | 31300 |
| 50 | fruit ss | 6 | 68 | 6 | 6 | 0 | 0 | 41000 | 65200 |
| 51 | infinity | 10 | 70 | 1 | 3 | 0 | 0 | 3000 | 30300 |
| 52 | mirrow | 8 | 63 | 8 | 6 | 0 | 0 | 37500 | 60400 |
| 53 | must work | 6 | 40 | 6 | 6 | 0 | 0 | 14000 | 60500 |
| 54 | finally | 6 | 103 | 3 | 1 | 0 | 0 | 23000 | 10200 |
| 55 | snake | 5 | 78 | 3 | 2 | 0 | 0 | 5000 | 21000 |
| 56 | diamondss (done) | 6 | 26 | 4 | 2 | 0 | 0 | 16000 | 22500 |
| 57 | triangle (done) | 8 | 53 | 7 | 4 | 0 | 0 | 17000 | 41000 |
| 58 | chicken2 (done) | 10 | 50 | 5 | 4 | 0 | 0 | 27000 | 40200 |
| 59 | zoomzoom (done) | 7 | 41 | 3 | 2 | 0 | 0 | 21250 | 20000 |
| 60 | truck (done) | 6 | 74 | 4 | 2 | 0 | 0 | 27000 | 26200 |
| 61 | mega tunnels (done) | 4 | 62 | 4 | 4 | 0 | 0 | 13000 | 41200 |
| 62 | MINI_level(done) | 6 | 44 | 4 | 4 | 0 | 0 | 23000 | 40500 |
| 63 | crazy middle (done) | 4 | 49 | 4 | 8 | 0 | 0 | 14000 | 80000 |
| 64 | super difficult (done) | 5 | 68 | 5 | 5 | 0 | 0 | 25000 | 50800 |
| 65 | super crazy (done) | 8 | 132 | 3 | 4 | 0 | 0 | 20000 | 40500 |
| 66 | crazy middle (done) | 7 | 68 | 4 | 4 | 0 | 0 | 11500 | 40000 |
| 67 | crazy circle (done) | 5 | 43 | 1 | 7 | 0 | 0 | 3000 | 70000 |
| 68 | very difficult (done) | 7 | 38 | 7 | 0 | 0 | 0 | 5000 | 300 |
| 69 | looks simple (done) | 4 | 52 | 2 | 5 | 2 | 0 | 73000 | 41000 |
| 70 | confusing (done) | 5 | 81 | 3 | 3 | 0 | 4 | 12000 | 30400 |
| 71 | hard (done) | 3 | 91 | 3 | 0 | 2 | 0 | 25000 | 100 |
| 72 | crazy (done) | 5 | 38 | 2 | 6 | 0 | 0 | 8000 | 60400 |
| 73 | next to last one (done) | 5 | 55 | 3 | 6 | 2 | 2 | 16000 | 60500 |
| 74 | last one (done) | 5 | 102 | 4 | 5 | 2 | 1 | 26000 | 51000 |
