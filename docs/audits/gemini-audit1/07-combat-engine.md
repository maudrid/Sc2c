# Gemini audit 1, slice 07-combat-engine

Converted from Gemini's raw output (`audit_raw/07-combat-engine.json`); the text is Gemini's, unedited and unverified. Files reviewed: 18.

## Summary

Audited all 18 files in the 07-combat-engine slice (Battle core, Armada, Collide, Cyborg AI, Misc, Process, Ship, Transitions, Weapon, BattleCamera, BattleContent, DisplayList, Element, RaceShips, SaMatraShip, ShipDescriptions, SisShip, Starship). The core UQM 0.8.0 combat port is very clean and faithful; the main issues found are co-op and scaled-arena edge cases: (1) LeaveArmada/Leave failing to stop or uncount a reincarnating Pkunk on disconnect (High), (2) PreProcess/LeaveNow Untarget clearing sentinel.Target before SentinelPreprocess runs, bypassing the owner-specified random sentinel retargeting rule in co-op Last Battle (High), (3) SaMatraShip sentinel bounce angles and home-distance checks missing AcrossSeam wrapping (Medium), (4) LeaveNow softlocking and leaking RaceDesc when DisplayList is full with a waiting standalone ship (Medium), (5) pre-frame-1 Battle.Camera sentinel ZoomOut values and BattleCamera divide-by-zero on ZoomOut == 0 (Medium), and (6) UninitShips pooling ship-owned Ur-Quan fighters / Orz marines into shared co-op crew (Medium), plus five low-severity correctness, robustness, memory, and hot-path allocation findings.

## Strengths

- Remarkably faithful UQM 0.8.0 fixed-point simulation (16-bit COORDs, exact WrapRandom 3-draw macro emulation, exact Velocity error stepping, Collision/ProcessCollisions time-subdivision, and full Cyborg AI parity) that matches UQM traces frame-for-frame at 1x scale while cleanly extending to co-op and scaled arenas.
- Well-engineered `AcrossSeam` collision and interception math in `Battle.Process.cs` and `Battle.Cyborg.cs` (`PlotIntercept` promoting seam-shifted world coordinates to `int` to avoid 16-bit COORD overflow above 2.67x arena scale, and `Intersect` shifting `c1` temporarily in display units and restoring contact points to each element's frame).
- Thoughtful co-op extensions (`Teammates` friendly-fire exclusion, `Armada` fleet-ship pick lifecycle, `FollowedElement` stable camera selection, and `SilhouetteMarks` mask-based covered-mark pruning with monotonic ordinals for lossless network sync).
- Strong defensive validation at `Battle`, `ArenaSize`, `Armada`, `SisLoadout`, and `BattleShapes` construction boundaries, with clear documentation of invariants and UQM source mappings throughout.

## Findings

### 07-01: LeaveArmada and Leave fail to remove or stop a reincarnating Pkunk, leaving a ghost ship in battle after disconnect

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate (mechanism right; the impact assumes a host disconnect that can't happen in play). Same defect as CMB-01. Severity: High → Low (latent). Corrections: Presents a host disconnect as reachable. "Battle.Leave also throws on a reincarnating Pkunk" is true of the API but unreachable: a Pkunk can only be an armada ship, and `Leave` refuses armada ships before its crew test (Battle.cs:508-511). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F65 (fixed in `5f38e3e`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Combat/Battle.Armada.cs`, `src/Crateris.Core/Combat/Battle.cs`, lines Battle.Armada.cs:189-210; Battle.cs:500-513
- **Symbol:** `Battle.LeaveArmada, Battle.Leave`

**Evidence:**

```text
Battle.Armada.cs:197-209 checks `if (flying is { RaceDesc.CrewLevel: > 0 }) LeaveNow(flying);` and skips `flying` whenever `RaceDesc.CrewLevel == 0`. Battle.cs:510 similarly rejects `ship.RaceDesc is not { CrewLevel: > 0 }` with InvalidOperationException. However, a Pkunk with a phoenix (PkunkShip.cs:217-246) has `RaceDesc.CrewLevel == 0` in two windows while still counted in `BattleCounter[0]` and `armada.Counted`: (1) after `DoDamage` drops its crew to 0 and before next frame's `PreProcess` runs `InterceptPkunkDeath` on its phoenix element at `List.Head`, and (2) throughout its 36-frame reincarnation explosion (`MassPoints == MaxShipMass + 1`, `DeathFunc == NewPkunk`, `RecordShipDeath` never called; compare `FindAliveStarShip` at Battle.Transitions.cs:194 which explicitly treats `CrewLevel == 0 && MassPoints == MaxShipMass + 1` as alive). In both windows, `LeaveArmada` neither calls `LeaveNow(flying)` nor uncounts `flying` nor removes its phoenix/reincarnation callback.
```

**Impact:** If the host disconnects while flying a Pkunk fleet ship during its death frame or 36-frame reincarnation explosion, `LeaveArmada` leaves the Pkunk counted in `BattleCounter[0]` and `armada.Counted`, and 36 frames later `NewPkunk` reincarnates the disconnected host's ship with full crew and energy. The battle either fails to end (if the host was alone) or continues with an uncontrolled ghost ship belonging to a disconnected player, desyncing world/battle ownership. Standalone `Battle.Leave` also throws on a reincarnating Pkunk.

**Recommendation:** Treat a reincarnating ship (`e.MassPoints == MaxShipMass + 1`) and a ship with an active phoenix about to reincarnate as still alive in `LeaveArmada` and `Leave` (calling `LeaveNow` on it, which destroys its phoenix element, uncounts it, and removes its ship element), or explicitly cancel pending reincarnation and uncount it so a disconnected player's ship can never reincarnate after leaving.

### 07-02: PreProcess/LeaveNow Untarget clears sentinel.Target before SentinelPreprocess runs, bypassing random retargeting in co-op Last Battle

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: High → Low. Corrections: "Nearly all deaths" and "only a sentinel positioned after the killer element…" are wrong. Sentinels are `Put` at the tail (SaMatraShip.cs:576), so every sentinel whose `TurnWait` is 0 in the frame of the fatal damage sees `TargetDead` and draws at random: about half, since they act every other frame with `TRACK_WAIT` 1 (lastbat.c:66). Retreats and disconnects aren't covered by the rule (row 48: "crew is gone"). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F21 (fixed in `19d01a9`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Combat/Battle.Process.cs`, `src/Crateris.Core/Combat/Battle.cs`, `src/Crateris.Core/Combat/Battle.Weapon.cs`, `src/Crateris.Core/Combat/SaMatraShip.cs`, lines Battle.Process.cs:178-181, 827-832; Battle.cs:523; Battle.Weapon.cs:326-343; SaMatraShip.cs:428-433
- **Symbol:** `Battle.PreProcess, Battle.Untarget, Battle.RetargetDeadTargetAtRandom, SaMatraShip.SentinelPreprocess`

**Evidence:**

```text
Player ships are inserted at `List.Head` (`Battle.Ship.cs:245`), whereas Sa-Matra sentinels are appended at `List.Tail` (`SaMatraShip.cs:576`). When a targeted player ship's crew hits 0 (`DoDamage` sets `LifeSpan = 0`), on the next frame `PreProcessQueue` walks from `List.Head` and runs `PreProcess(playerShip)` (`Battle.Process.cs:178-181`) before `PreProcess(sentinel)`, calling `Untarget(e)` and setting `sentinel.Target = null` (`Battle.Process.cs:827-832`). Likewise `LeaveNow` (`Battle.cs:523`) calls `Untarget(element)` on disconnect, and a retreating ship's warp-out hits `LifeSpan == 0` and triggers `Untarget(e)` before `SentinelPreprocess`. When `SentinelPreprocess` (`SaMatraShip.cs:428-433`) then calls `battle.RetargetDeadTargetAtRandom(e, "sentinel_preprocess")`, `TargetDead(e)` (`Battle.Weapon.cs:341-342`) sees `e.Target == null` and returns false, so execution falls through to `if (e.Target == null) battle.TrackShip(e, ref f);` which deterministically targets the nearest player ship.
```

**Impact:** Directly violates the documented co-op Last Battle design rule (docs/differences.md rows 48 and 100: a sentinel whose target loses its crew turns to a surviving player ship chosen at random). In nearly all deaths, retreats, and disconnects of a targeted player, `Untarget` clears `sentinel.Target` first and sentinels instead always lock onto the nearest surviving player via `TrackShip`. Only a sentinel positioned after the killer element in `List` whose `TurnWait` happens to be 0 on the exact fatal-damage frame ever triggers `RetargetDeadTargetAtRandom`.

**Recommendation:** Either record/handle random retargeting for sentinels inside `Untarget` (or via a flag/sentinel callback when their target is cleared on death/leave, while preserving 1-player UQM behavior of zero RNG draws when <= 1 other live opposing ship exists), or have `SentinelPreprocess` retain/distinguish "lost a previous target" from "newly spawned sentinel" so it calls random selection rather than `TrackShip`'s nearest-ship scan when its prior target died/left.

### 07-03: Sa-Matra sentinel bounce angle and home-distance check omit AcrossSeam wrapping

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: Impact overstated. The bounce only goes wrong for two sentinels touching across the seam (rare). The home-or-chase check only changes which way an AI sentinel heads. The text doesn't say that UQM uses the same raw deltas (lastbat.c:527-538, 614). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F22 (fixed in `2a9c360`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Combat/SaMatraShip.cs`, lines SaMatraShip.cs:444-446, 489
- **Symbol:** `SaMatraShip.SentinelPreprocess, SaMatraShip.SentinelCollision`

**Evidence:**

```text
In `SaMatraShip.SentinelCollision` (SaMatraShip.cs:489), the bounce angle between two colliding sentinels is computed as `UqmMath.ArcTan((short)(at0.X - at1.X), (short)(at0.Y - at1.Y))` without `battle.SeamDisplayDeltaX`/`SeamDisplayDeltaY`, even though `Battle.Intersect` (Battle.Process.cs:114-123) restores `c1` to its own coordinate frame after testing contact across the seam (compare `UrquanShip.cs:214` which uses `battle.SeamDisplayDeltaX/Y`). In `SaMatraShip.SentinelPreprocess` (SaMatraShip.cs:444-446), the distance-to-home comparison computes raw unwrapped `home.Current.X - e.Current.X` and `home.Current.X - enemy.Current.X` without `battle.SeamDeltaX`/`SeamDeltaY`, immediately above lines 451-452 which do call `WrapDeltaX`/`WrapDeltaY`.
```

**Impact:** In the game's default 1.5x arena (and up to 3x, where `AcrossSeam == true`), two sentinels colliding across the seam compute an inverted bounce vector (off by ±3,072..6,144 display pixels) and bounce toward each other instead of apart. Additionally, when the camera scrolls the Sa-Matra near an arena edge in co-op, sentinels and players just across the seam from the Sa-Matra have huge unwrapped distances, causing sentinels to misjudge whether to return home or pursue their target.

**Recommendation:** Use `battle.SeamDisplayDeltaX(at0.X - at1.X)` and `battle.SeamDisplayDeltaY(at0.Y - at1.Y)` in `SentinelCollision`, and `battle.SeamDeltaX`/`battle.SeamDeltaY` for `dx0, dy0, dx1, dy1` in `SentinelPreprocess`. This leaves 1x UQM traces bit-for-bit identical (`AcrossSeam == false`) while fixing 1.5x–3x arenas.

### 07-04: LeaveNow fails to spawn the next standalone ship, leaks RaceDesc, and softlocks when DisplayList is full

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate (real in the `Battle` API, unreachable in the game). Severity: Medium → Low (latent). Corrections: The text doesn't say the scenario needs a side with a waiting ship that isn't an armada's and a ship of that side calling `Leave`. The game never has that: side 0 starts with one fighter or the armada (GameWorld.Battles.cs:281-285), guests `Join` and spawn at once (Battle.cs:460-466), and `Leave` is only called for side-0 SisShips. The load-before-`Alloc` order is UQM's own (ship.c:385-419). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F66 (fixed in `1658718`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Combat/Battle.cs`, `src/Crateris.Core/Combat/Battle.Ship.cs`, lines Battle.cs:516-552, 767-777; Battle.Ship.cs:226-249
- **Symbol:** `Battle.LeaveNow, Battle.SpawnShip`

**Evidence:**

```text
`Battle.LeaveNow` (Battle.cs:524-537, 548-551) marks the leaving ship's element as `ElementFlags.Disappearing` without removing or freeing it from `List` (slots are only freed during the next frame's `PostProcessQueue`), and then calls `GetNextStarShip(null, ship.PlayerNr)` with `last: null`. In `Battle.Ship.cs:228-249` (`SpawnShip`), `next.Code.Load(this, next)` is called and assigned to `next.RaceDesc = rd` BEFORE `List.Alloc()` is attempted. When `List.Full` is true, `List.Alloc()` returns `null` and `SpawnShip` returns `false` while leaving `next.RaceDesc` non-null (never uninited) and `next.Ship` null. Back in `LeaveNow`, `BattleCounter[ship.PlayerNr]` is still >= 1 (counting `next`), so `InBattle` remains `true`.
```

**Impact:** When `Battle.Leave` is called on a side with another waiting standalone ship while all `DisplayList` slots are occupied, the next ship silently fails to spawn, its `RaceDesc` is leaked (never freed via `Uninit`), and if no other ship of that side is on the field the battle softlocks permanently with `BattleCounter > 0` and zero active ships on that side (contradicting `Leave`'s documented contract).

**Recommendation:** In `LeaveNow`, either pass `ship` (reusing `element`) to `GetNextStarShip` as `NewShip` does, or remove and free `element` before calling `GetNextStarShip(null, ship.PlayerNr)` so a slot is guaranteed available. In `SpawnShip`, also ensure `List.Alloc()` succeeds before mutating `starShip.RaceDesc` (or roll back `starShip.RaceDesc` / invoke `Uninit` on allocation failure).

### 07-05: Battle.Camera exposes out-of-range sentinel ZoomOut before frame 1 and BattleCamera divides by zero on ZoomOut == 0

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: "Happens in live play" holds only for the smooth zoom. No game path selects `BattleZoom.Step`: the constructor defaults to `Smooth` (Battle.cs:256), and the world passes no zoom (GameWorld.Battles.cs:282-285). So the step-zoom `Size` 3 and the "Bad zoom" throw can't happen. The divide-by-zero needs a malformed host snapshot, the NET-05 class. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/Combat/Battle.Process.cs`, `src/Crateris.Core/Combat/BattleCamera.cs`, lines Battle.Process.cs:148-161, 357-358; BattleCamera.cs:32-41
- **Symbol:** `Battle.InitDisplayList, Battle.Camera, BattleCamera.Display, BattleCamera.Scale, BattleCamera.Size`

**Evidence:**

```text
`Battle.InitDisplayList` (Battle.Process.cs:150-159) initializes `ZoomOut = MaxVisReduction + 1` (3) for `BattleZoom.Step` and `ZoomOut = MaxZoomOut + (1 << ZoomShift)` (1280) for `BattleZoom.Smooth`, with `ViewState = -1` and `SpaceOrgX = SpaceOrgY = 0`, until frame 1's `CalcView` runs. `Battle.Camera` (Battle.Process.cs:357-358) exposes these sentinel values directly—which happens in live play whenever a host with an `Armada` starts a battle and pauses on the pick screen at frame 0. For `BattleZoom.Step`, `ZoomOut == 3` makes `BattleCamera.Size` return 3 (out of bounds for 3-size `Views`) and causes `BattleCodec.ReadCamera` to throw `InvalidDataException("Bad zoom.")`. Furthermore, `BattleCamera.Display` (BattleCamera.cs:35) and `BattleCamera.Scale` (BattleCamera.cs:41) divide by `Reduction` (`ZoomOut << 2`) and `ZoomOut` with no guard when `Step == false && ZoomOut == 0` (the value of `default(BattleCamera)`, which is `BattleSnapshot`'s default and is permitted by `BattleCodec.ReadCamera`).
```

**Impact:** A battle with `BattleZoom.Step` and an `Armada` on the pick screen produces an invalid camera (`ZoomOut = 3`, `Size = 3`) that fails wire decoding and out-of-bounds sprite indexing; in `BattleZoom.Smooth` on frame 0, `ZoomOut = 1280` exceeds `MaxZoomOut` (1024) and yields a distorted scale (204/256) and uncentered origin `(0, 0)`. Any `BattleCamera` with `Step == false && ZoomOut <= 0` (including `default(BattleCamera)` or a malformed wire packet) crashes with `DivideByZeroException`.

**Recommendation:** Clamp `Battle.Camera`'s exposed `ZoomOut` to `_optMaxZoomOut` (with centered `SpaceOrg`) when `Frames == 0`, without altering internal `ZoomOut` used by UQM's first-frame `PreProcessQueue` transition; and guard `BattleCamera.Display`/`Scale`/`Size` (or validate `ZoomOut`) against `ZoomOut <= 0` when `!Step`.

### 07-06: UninitShips pools Ur-Quan fighters and Orz marines into shared floating crew and distributes them to teammates

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Not a defect (recorded). Severity: Medium → none. Corrections: The text doesn't say that `differences.md` row 53 records exactly this sharing, naming "the Orz's marines flying free" as floating crew. UQM's `CountCrewElements` likewise counts every `CREW_OBJECT`, fighters included (init.c:246-266, 284-312). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Combat/Battle.cs`, lines Battle.cs:576-612
- **Symbol:** `Battle.UninitShips`

**Evidence:**

```text
`Battle.UninitShips` (Battle.cs:576, 590-612) counts every element with `(e.StateFlags & ElementFlags.CrewObject) != 0` into a single `crewRetrieved` total and distributes it round-robin across all surviving ships on each side. However, `ElementFlags.CrewObject` is set not only on neutral floating crew (`Battle.Misc.cs:241`, `PreprocessFunc == CrewPreprocess`), but also on ship-owned launched Ur-Quan fighters (`UrquanShip.cs:281`) and Orz marines (`OrzShip.cs:735`), which were deducted from their `Parent` ship's crew.
```

**Impact:** In co-op battles where the host flies an Ur-Quan Dreadnought or Orz Nemesis fleet ship alongside damaged guest escorts, winning while fighters or marines are still out causes `UninitShips` to take the host fleet ship's own launched fighters/marines and hand half (or more with 3–4 players) of them to guest escorts as crew, permanently costing the fleet ship its own returning crew.

**Recommendation:** Return parent-owned non-`CrewPreprocess` `CrewObject` elements (Ur-Quan fighters, Orz marines) to their `e.Parent` ship first (up to `MaxCrew`) before pooling remaining neutral floating crew (`CrewPreprocess`) for round-robin co-op sharing. With one ship per side this remains identical to UQM.

### 07-07: RunningAway and Fighting misclassify the Sa-Matra because its ShipMass equals MaxShipMass * 10

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low → Info. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F71 (Info, no action).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Combat/Battle.cs`, lines Battle.cs:475-483
- **Symbol:** `Battle.RunningAway, Battle.Fighting`

**Evidence:**

```text
`Battle.RunningAway` (Battle.cs:475-476) returns `ship.RaceDesc is { CrewLevel: > 0 } && ship.Ship is { } e && e.MassPoints == MaxShipMass * 10`, and `Battle.Fighting` (Battle.cs:482-483) checks `e.MassPoints != MaxShipMass * 10`. In `data/ships.json:759`, the Sa-Matra (`lastbat`) has `ship_mass = 100 == MaxShipMass * 10`. Thus `battle.RunningAway(saMatra)` returns `true` and `battle.Fighting(saMatra)` returns `false` throughout the last battle.
```

**Impact:** Public state query methods return the opposite of truth for the Sa-Matra. Currently `GameWorld` only calls `RunningAway` on side 0 player fighters, so it does not affect gameplay today, but any caller inspecting side 1 ships gets incorrect results.

**Recommendation:** Exclude the Sa-Matra (e.g., check `!IsSaMatra(e)` or `ship.PlayerNr == 0` for `RunningAway`, since only side 0 can flee in `DoRunAway`).

### 07-08: Hot-path per-frame allocations from uncached instance delegate conversions and per-shot closures

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Core/Combat/Battle.Cyborg.cs`, `src/Crateris.Core/Combat/Battle.Process.cs`, `src/Crateris.Core/Combat/SisShip.cs`, lines Battle.Cyborg.cs:239, 288, 814; Battle.Process.cs:594; SisShip.cs:512, 524
- **Symbol:** `Battle.TacticalIntelligence, Battle.LeavesThisFrame, SisShip.InitializeBlasters`

**Evidence:**

```text
`Battle.Cyborg.cs:239, 288, 814` evaluate `(ElementProcess)CrewPreprocess` inside `TacticalIntelligence`'s per-element loop (iterating up to 150 elements at 24 Hz), and `Battle.Process.cs:594` evaluates `(ElementProcess)CleanupDeadShip` in `LeavesThisFrame`. Because `CrewPreprocess` and `CleanupDeadShip` are instance methods on `Battle`, C# allocates a new delegate object on the heap on every evaluation. Additionally, `SisShip.InitializeBlasters` (SisShip.cs:512, 524) allocates a new `Element?[]` and a new collision closure `(e0, at0, e1, at1) => BlasterCollision(...)` for every blaster projectile on every volley (unlike `SaMatraShip.Kit`, which caches delegates once per `Load`).
```

**Impact:** Generates steady per-frame Gen0 allocations during combat (especially with AI enemies and multiple players firing rapid SisShip blasters). Not a bottleneck at 24 Hz today, but easily avoided.

**Recommendation:** Cache `ElementProcess` fields for `CrewPreprocess`, `CleanupDeadShip`, and `NewShip` on `Battle` (reducing comparisons to reference equality with zero allocation), and cache the `BlasterCollision` delegate once per `SisShip.Load`.

### 07-09: ShipWeapons throws NullReferenceException on SaMatraShip if TacticalIntelligence is called in LastBattle

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** UQM's own behaviour (unreachable). Severity: Low → Info. Corrections: The text doesn't say UQM is identical: samatra_desc has `IMMEDIATE_WEAPON` and a NULL `init_weapon_func` (lastbat.c:149), and cyborg.c:362 calls it unchecked. The scenario's "Cyborg mode on a player ship" doesn't exist in the game: side 0 always uses `PlayerBattleInput` (GameWorld.Battles.cs:518). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/Combat/Battle.Cyborg.cs`, `src/Crateris.Core/Combat/SaMatraShip.cs`, lines Battle.Cyborg.cs:217, 633; SaMatraShip.cs:165
- **Symbol:** `Battle.ShipWeapons, Battle.TacticalIntelligence, SaMatraShip.Load`

**Evidence:**

```text
`data/ships.json:735` gives `lastbat` (`SaMatraShip`) `ShipFlags.ImmediateWeapon`, and `SaMatraShip.Load` (SaMatraShip.cs:165) sets `rd.Intelligence` while leaving `rd.InitWeapon == null`. `Battle.ShipWeapons` (Battle.Cyborg.cs:633) invokes `ship.Parent!.RaceDesc!.InitWeapon!(ship)` without a null check, and `TacticalIntelligence` (Battle.Cyborg.cs:217) calls `ShipWeapons(e, ship, 0)` on any enemy ship with `ShipFlags.ImmediateWeapon`. While `ComputerIntelligence` short-circuits in `LastBattle` (Battle.Cyborg.cs:80-81), calling the public `TacticalIntelligence` or `ShipWeapons` in a last battle throws `NullReferenceException`.
```

**Impact:** Unreachable in normal play via `ComputerIntelligence`, but causes an unhandled `NullReferenceException` if `TacticalIntelligence` or `ShipWeapons` is ever invoked for either side in the last battle (e.g., Cyborg mode on a player ship against the Sa-Matra).

**Recommendation:** Guard `if (ship.Parent!.RaceDesc!.InitWeapon is not { } initWeapon) return false;` at the top of `Battle.ShipWeapons`.

### 07-10: ModifySilhouette lacks guards against undersized or blank icon silhouettes in malformed content packages

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** UQM's own behaviour (robustness against malformed content). Severity: Low → Info. Corrections: The text doesn't say UQM's `ModifySilhouette` is the same uncapped loop (weapon.c:277-284). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/Combat/Battle.Weapon.cs`, `src/Crateris.Core/Combat/BattleContent.cs`, lines Battle.Weapon.cs:193-205; BattleContent.cs:107-124
- **Symbol:** `Battle.ModifySilhouette, BattleShapes.Load`

**Evidence:**

```text
`Battle.ModifySilhouette` (Battle.Weapon.cs:193-205) computes `(ushort)Random.Next(...) % (silhouette.Width - mark.Width)` and loops `while (Intersection.DrawablesIntersect(markIntersect, shipIntersect, MaxTimeValue) == 0)` with no iteration cap and no validation in `BattleShapes.Load` (BattleContent.cs:107-124) that ship icon sheets have >= 2 frames, are larger than the VUX limpet mark, or contain at least one solid pixel.
```

**Impact:** Safe with stock UQM 0.8.0 content, but a corrupt or custom content package with an empty, 1-frame, or undersized ship icon silhouette can crash the host with `DivideByZeroException` or hang the simulation thread in an infinite loop when a VUX limpet attaches.

**Recommendation:** Validate in `BattleShapes.Load` that ship `icons` sheets have >= 2 frames with at least one opaque pixel (and guard `silhouette.Width <= mark.Width || silhouette.Height <= mark.Height` in `ModifySilhouette`).

### 07-11: SilhouetteMarks._all grows unboundedly during battle despite game code only reading Shown

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low → Info. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F57 (fixed in `285b3ba`).
- **Category:** Resource / Memory
- **Where:** `src/Crateris.Core/Combat/Starship.cs`, lines Starship.cs:248-282
- **Symbol:** `SilhouetteMarks.Add`

**Evidence:**

```text
`SilhouetteMarks` (Starship.cs:248-282) maintains both `_all` (unbounded, never pruned) and `_shown` (pruned when covered by later marks or erases). In game code (`GameWorld.Battles.cs:863-866`), only `Shown` and `ShownOrdinals` are read; `_all` retains every historical mark (e.g., repeated Orz marine fight/rest frames) for the duration of the ship's life in battle.
```

**Impact:** Unnecessary unbounded list growth on long battles with Orz marines or VUX limpets; minor memory overhead since it clears on ship rebirth/battle end.

**Recommendation:** Consider dropping `_all` if only needed by tests (or making recording of full history opt-in, like `BattleRandom.Places`), keeping only `_shown` and `_shownOrdinals` in normal gameplay.

## Cross-module leads

- src/Crateris.Core/Net/BattleCodec.cs:243 (ReadCamera): checks `if (zoom < 0 || (step && zoom > 2))`, which permits `step == false && zoom == 0` (triggering DivideByZeroException in BattleCamera.Display and BattleCamera.Scale on crafted/malformed network packets) and rejects `step == true && zoom == 3` (which Battle.Camera emits before frame 1 when BattleZoom.Step is used with an armada on the pick screen). *(Accuracy review 1, L07-1: Same as 02-02 / 07-05 (Partly accurate). Severity: Low. In the findings list as F59 (fixed in `94fe4d2`).)*
- src/Crateris.Core/World/GameWorld.Battles.cs:697-708 (DisconnectFromBattle): calls Battle.LeaveArmada(armada) and then settles the host out of the battle via LeaveBattle. When the host disconnects while flying a Pkunk fleet ship that is dying/exploding to reincarnate (finding 07-01), LeaveArmada leaves the Pkunk alive and counted in BattleCounter[0], so the battle continues with an uncontrolled ghost ship after the host has exited. *(Accuracy review 1, L07-2: Same as CMB-01 / 07-01 (Accurate, latent). Severity: Low (latent). In the findings list as F65 (fixed in `5f38e3e`).)*
- src/Crateris.Core/Combat/PkunkShip.cs:227-246 (InterceptPkunkDeath, ReincarnationDeath): sets ship.MassPoints = MaxShipMass + 1 and swaps DeathFunc to ReincarnationDeath/NewPkunk without calling RecordShipDeath. Any fix for 07-01 in Battle.LeaveArmada / Battle.Leave must coordinate with PkunkShip so both a pending phoenix (before InterceptPkunkDeath runs) and an in-progress reincarnation explosion are properly cancelled/removed on disconnect. *(Accuracy review 1, L07-3: Same as CMB-01 / 07-01 (Accurate as a note on the fix; latent). Severity: Low (latent). In the findings list as F65 (fixed in `5f38e3e`).)*
