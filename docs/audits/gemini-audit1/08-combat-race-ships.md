# Gemini audit 1, slice 08-combat-race-ships

Converted from Gemini's raw output (`audit_raw/08-combat-race-ships.json`); the text is Gemini's, unedited and unverified. Files reviewed: 25.

## Summary

Audited all 25 race ship combat implementation files (AndrosynthShip.cs through ZoqFotPikShip.cs) against the Crateris Battle engine and UQM 0.8.0 source. Overall fidelity and co-op adaptation quality are very high—seam wrapping, friendly-fire suppression, and multi-player targeting are carefully handled across almost all ships. The audit identified 1 High correctness/co-op crash/corruption risk in OrzShip (unconditional `ship.Successor!` turret assumption when DisplayList is full or on AI frame 0), 2 Medium issues (Shofixti Glory Device killing enemy Orz marines aboard a surviving co-op teammate without erasing their silhouette marks; Zoq-Fot-Pik tongue `SpecialCounter` byte underflow on dual same-frame collisions flooding DisplayList for ~10s), 4 Low findings (Slylandro `WeaponCounter` byte underflow on dual hits; fragile pooled-element references in OrzShip.Aboard and PkunkShip.Phoenix; minor per-frame closure/array allocations), 1 Info maintainability note, and 3 verified cross-module leads in Battle*.cs.

## Strengths

- Remarkably faithful, disciplined 1:1 port of all 24 UQM 0.8.0 race ships (including Tanaka's damaged Shofixti scout), preserving fixed-point UqmMath semantics, random-draw order, element flags, and AI quirks accurately.
- Thoughtful co-op adaptations throughout: Battle.Teammates friendly-fire protection in point defense (Human, Chmmr), Glory Device (Shofixti), and muzzle/turret flash detection (Chmmr, Orz); DropDeadTarget retargeting for kept targets (Chmmr, Kohr-Ah, Ur-Quan, Orz); per-ship confusion tracking (Melnorme); nearest-opponent targeting and own-ship homing for Orz marines; and seam-aware deltas (SeamDeltaX/Y) for larger co-op arenas across all custom AIs and specials.
- Clean per-battle state isolation (Battle.ShipState<Insults> for Pkunk, per-Load closures/records for Androsynth/Mmrnmhrm/Umgah/Shofixti/Pkunk) with no cross-battle mutable static state.

## Findings

### 08-01: OrzShip assumes ship.Successor is always its turret; crashes or corrupts neighbor elements if DisplayList is full or on AI frame 0

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate. Same defect as CMB-02. Severity: High → Low. Corrections: The "AI frame 0" path is UQM's own (orz.c:249 with cyborg.c:1027's guard) and harmless. The null-successor NRE "in an asteroid-free arena" can't happen: the planet is put at the tail in every battle but the last (Battle.cs:685-688), and the AI never flies in the last battle. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F24 (fixed in `61ac7c0`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Combat/OrzShip.cs`, lines 132-143, 203-207, 233-249, 644-716, 783-795
- **Symbol:** `OrzShip.InitializeTurretMissile / OrzShip.Intelligence / OrzShip.TurretPostprocess / OrzShip.Preprocess`

**Evidence:**

```text
Both OrzShip.InitializeTurretMissile (line 132: `var turret = ship.Successor!;`) and OrzShip.Intelligence (line 203: `var turret = ship.Successor!;`) unconditionally assume `ship.Successor` is the Orz's turret element. Two paths violate this: (1) In Preprocess (lines 783-795) and TurretPostprocess (lines 644-716), `battle.List.Alloc()` can return `null` when DisplayList reaches capacity (`BattleMaxElements`, realistic in 4-player co-op battles with marines/fighters/shots). When allocation fails in TurretPostprocess, the old turret expires and is removed without replacement—permanently losing the turret—and the next weapon fire or AI tick dereferences `ship.Successor!`, either throwing NullReferenceException (if at list tail) or mutating TurnWait/ThrustWait/Target on whatever unrelated element follows the Orz (e.g., a teammate ship, enemy ship, or asteroid). (2) On an AI Orz's first frame after SpawnShip (Prim == Stamp, CrewLevel > 0), Battle.Step calls ProcessInput -> TacticalIntelligence -> OrzShip.Intelligence before RedrawQueue -> OrzShip.Preprocess has created the turret, so Intelligence accesses the non-turret `ship.Successor!` (calling TrackShip on an asteroid/ship and setting its Target, or crashing with NullReferenceException if `ship.Successor` is null in an asteroid-free arena).
```

**Impact:** Host crash (NullReferenceException) or silent state corruption of unrelated ships, asteroids, or shots (corrupting ThrustWait/BlastOffset/NextTurn, TurnWait, or Target) and permanent loss of the Orz turret when the display list fills in co-op or on AI frame 0.

**Recommendation:** Validate that `ship.Successor` is actually this Orz's turret (or store a turret reference / check `turret != null && ReferenceEquals(turret.Current.FrameArray, rd.Special) && turret.Parent == starShip`), safely fall back to `starShip.ShipFacing` (skipping turret mutation/TrackShip) when absent, and allow Preprocess to recreate a missing turret if a prior TurretPostprocess allocation failed.

### 08-02: Shofixti Glory Device killing enemy Orz marines aboard a surviving co-op teammate leaves permanent ghost silhouette marks

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: "Permanent" is slightly overstated: the marks go when the ship's window is drawn afresh (Battle.Ship.cs:124), or when a later marine in the same slot erases that rectangle. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F23 (fixed in `66b265c`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Combat/ShofixtiShip.cs`, `src/Crateris.Core/Combat/OrzShip.cs`, lines ShofixtiShip.cs:193-226; OrzShip.cs:286-346, 596-615
- **Symbol:** `ShofixtiShip.SelfDestructKillObjects / OrzShip.IntruderPreprocess / OrzShip.MarineCollision`

**Evidence:**

```text
When an Orz marine boards a ship (OrzShip.cs:603-614), it draws a mark onto the target ship's captain's window via `battle.ModifySilhouette(e1, e0.Next.Frame, x, y)` and leaves `e0.DeathFunc = null`, relying exclusively on `IntruderPreprocess` (lines 319-323, 334) to erase the mark when the marine dies or disembarks. In co-op, when a Shofixti triggers its Glory Device near a surviving teammate who has enemy Orz marines aboard, `ShofixtiShip.SelfDestructKillObjects` (lines 193-226) spares the teammate's ship (`Battle.Teammates(o, e)`) but kills the enemy marine (`OrzShip.IsMarineAboard(o)` is true, setting `o.HitPoints = 0; o.LifeSpan = 0;`). On the next frame, `Battle.PreProcess` (`Battle.Process.cs:178-187`) sees `LifeSpan == 0`, sets `ElementFlags.Disappearing`, calls `DeathFunc` (null), and skips `IntruderPreprocess`, so `ModifySilhouette(..., erase: true)` is never called. (Single-player UQM masked this because the Shofixti itself died.)
```

**Impact:** Enemy Orz marines killed by a teammate Shofixti's Glory Device leave permanent ghost marine icons painted on the surviving teammate's captain's window for the remainder of the battle.

**Recommendation:** Assign a DeathFunc to boarded Orz marines (cleared when they disembark or already erased in IntruderPreprocess) that erases the silhouette mark from `((Aboard)e.Tag).Ship` if the boarded ship is still in the battle.

### 08-03: ZoqFotPikShip.TongueCollision can underflow SpecialCounter byte on dual collisions, flooding DisplayList for ~10 seconds

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** UQM's own behaviour (the mechanism is described accurately). Severity: Medium → Low. Corrections: none of substance (the text says the bug is inherited). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F69 (decided by the owner (2026-12-12)).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Combat/ZoqFotPikShip.cs`, lines 120-129, 134-172, 229-239
- **Symbol:** `ZoqFotPikShip.TongueCollision / ZoqFotPikShip.Postprocess`

**Evidence:**

```text
In ZoqFotPikShip.Postprocess (lines 235-238), each frame while `starShip.SpecialCounter != 0` spawns a new tongue element with `TurnWait = starShip.SpecialCounter`, while existing tongue elements' `TonguePostprocess` spawn children with `TurnWait - 1`. From frame 2 onward, multiple solid tongue elements exist simultaneously with `TurnWait == starShip.SpecialCounter`. In `TongueCollision` (line 126): `starShip.SpecialCounter = (byte)(starShip.SpecialCounter - e0.TurnWait);`. When two tongue segments collide in the same frame—easily triggered in co-op by two player ships or a player ship plus a teammate's shots/fighters—the first reduces `SpecialCounter` to 0 and the second underflows the byte to ~251. Because `Postprocess` spawns a new tongue chain every frame while `SpecialCounter != 0`, active tongue elements accumulate up to ~250 simultaneously over ~10 seconds. (Inherited from UQM 0.8.0 `zoqfot.c:205`, amplified by co-op multi-ship/multi-shot density.)
```

**Impact:** Byte underflow in SpecialCounter floods the DisplayList with up to ~250 tongue elements per frame for ~10 seconds, potentially exhausting BattleMaxElements (300) and preventing all players/enemies from firing weapons, spawning blasts, or joining the battle.

**Recommendation:** Clamp the subtraction to zero (`starShip.SpecialCounter = starShip.SpecialCounter > e0.TurnWait ? (byte)(starShip.SpecialCounter - e0.TurnWait) : (byte)0;`) and document the bugfix in `docs/differences.md` if acceptable to diverge from UQM's underflow bug.

### 08-04: SlylandroShip.LightningCollision can underflow WeaponCounter byte on dual hits, disabling weapon for ~10 seconds

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** UQM's own behaviour. Severity: Low. Corrections: none (acknowledged as inherited). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F69 (decided by the owner (2026-12-12)).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Combat/SlylandroShip.cs`, lines 83-93, 242-251
- **Symbol:** `SlylandroShip.LightningCollision`

**Evidence:**

```text
SlylandroShip.Postprocess (lines 245-250) spawns a new lightning chain every frame while `0 < starShip.WeaponCounter < k.WeaponWait` (17), producing multiple concurrent bolts with `TurnWait` up to `WeaponWait >> 1` (8). In `LightningCollision` (lines 87-89): `starShip.WeaponCounter = (byte)(starShip.WeaponCounter - e0.TurnWait);`. If two active bolts hit targets in the same frame (more frequent in 2-4 player co-op battles), the second subtraction underflows `WeaponCounter` to ~248-255. While `Postprocess` checks `< k.WeaponWait` so it does not spam bolts, the Slylandro probe cannot fire again for ~248 frames (~10.3 seconds). (Inherited from UQM 0.8.0 `slylandr.c:149`.)
```

**Impact:** A Slylandro probe fighting multiple co-op players can be locked out of firing its weapon for ~10 seconds when two simultaneous bolts strike targets.

**Recommendation:** Clamp `starShip.WeaponCounter` to 0 instead of allowing byte underflow (and note the fix in `docs/differences.md` if diverging from UQM's bug).

### 08-05: OrzShip.Aboard stores pooled Element reference without Starship identity (fragile ABA invariant)

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Partly accurate (maintainability note; no defect today). Severity: Low → Info. Corrections: Describes the protecting invariant wrongly. `CleanupDeadShip` doesn't free a dead ship's element "one frame later": `NewShip` → `GetNextStarShip(last)` reuses it for the side's next ship (Battle.Transitions.cs:85-110, Battle.cs:770-771). Marines are protected because they leave as soon as the boarded ship's crew is 0 (OrzShip.cs:318-322). Only `LeaveNow`'s case is the one-frame `Disappearing` delay, and it clears `PlayerShip`. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F71 (Info, no action).
- **Category:** Architecture / Maintainability
- **Where:** `src/Crateris.Core/Combat/OrzShip.cs`, lines 85-86, 302-306, 610
- **Symbol:** `OrzShip.Aboard / OrzShip.IntruderPreprocess`

**Evidence:**

```text
OrzShip tracks boarded ships via `private sealed record Aboard(Element Ship);` (line 86) and checks `bool aboard = ship.InList && (ship.StateFlags & ElementFlags.PlayerShip) != 0 && ship.PlayerNr != e.PlayerNr;` in `IntruderPreprocess` (line 305). Because `DisplayList` recycles `Element` instances LIFO (`DisplayList._free`), comparing only the pooled `Element` reference without checking `ship.Parent` against the boarded `Starship` is vulnerable to ABA slot reuse. Today `LeaveNow` and `CleanupDeadShip` mark ship elements `Disappearing` one frame before freeing them so `IntruderPreprocess` runs first, making this a fragile implicit invariant.
```

**Impact:** Any future change that removes/recycles a ship element synchronously (e.g., on disconnect or warp-out) would cause boarded Orz marines to silently teleport onto a newly spawned player ship reusing that DisplayList slot.

**Recommendation:** Change the tag to `Aboard(Element Ship, Starship Owner)` and require `ship.Parent == owner` in `IntruderPreprocess`.

### 08-06: PkunkShip.InterceptPkunkDeath leaves dangling pooled Element reference in Pkunk.Phoenix

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** UQM's own behaviour (harmless). Severity: Low → Info. Corrections: "Calling Intelligence under Standard rating before rebirth" can't happen. `Intelligence` runs only with crew > 0 (Battle.Cyborg.cs:115-116), and the world never uses `CyborgRating.Standard`: `ComputerIntelligence` defaults to Awesome (Battle.Cyborg.cs:78). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Architecture / Maintainability
- **Where:** `src/Crateris.Core/Combat/PkunkShip.cs`, lines 85, 147-152, 227-246
- **Symbol:** `PkunkShip.InterceptPkunkDeath / PkunkShip.Intelligence`

**Evidence:**

```text
When a Pkunk's crew reaches 0, `InterceptPkunkDeath` (lines 227-246) allows the `phoenix` element to expire and be freed by `PostProcessQueue`, but never clears `p.Phoenix = null`. Today `Intelligence` (lines 147-152, which calls `battle.List.Remove(p.Phoenix); battle.List.Free(p.Phoenix);`) is guarded externally by `CrewLevel == 0` in `TacticalIntelligence`, and rebirth overwrites `p.Phoenix` in `Preprocess`. Leaving a stale reference to a freed pooled `Element` is an avoidable lifetime hazard.
```

**Impact:** Dangling reference to a recycled DisplayList element; no crash today, but calling Intelligence under Standard rating before rebirth would corrupt DisplayList or throw InvalidOperationException.

**Recommendation:** Clear `p.Phoenix = null;` in `InterceptPkunkDeath` after the `CrewLevel != 0` early return.

### 08-07: Per-frame and per-projectile closure/array allocations in combat hot paths

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Core/Combat/MelnormeShip.cs`, `src/Crateris.Core/Combat/ChmmrShip.cs`, `src/Crateris.Core/Combat/OrzShip.cs`, `src/Crateris.Core/Combat/KohrAhShip.cs`, `src/Crateris.Core/Combat/SlylandroShip.cs`, `src/Crateris.Core/Combat/ZoqFotPikShip.cs`, lines MelnormeShip.cs:176, 225-226, 273, 345, 378, 406, 425; ChmmrShip.cs:162, 391; OrzShip.cs:165; SlylandroShip.cs:112-113; ZoqFotPikShip.cs:146-147
- **Symbol:** `MelnormeShip.Intelligence / MelnormeShip.ConfusePreprocess / ChmmrShip.SatellitePostprocess / OrzShip.CountMarines`

**Evidence:**

```text
Multiple ships allocate fresh closure delegates and small arrays on per-frame or per-shot paths instead of caching delegates in `Load()`: (1) `MelnormeShip.Intelligence` (lines 378, 406, 425) allocates 2-3 `Func<Element, IReadOnlyList<Element?>>` closures every 24 Hz AI frame to temporarily swap `rd.InitWeapon`; (2) `MelnormeShip.ConfusePreprocess` (line 273) allocates an `ElementProcess` closure every frame for 400 frames per confused ship; (3) `ChmmrShip.SatellitePostprocess` (line 391) allocates a closure for every satellite point-defense tick; (4) `OrzShip.CountMarines` (line 165) heap-allocates `new bool[f.MaxMarines]` on every marine-launch AI check and boarding; (5) `SlylandroShip.InitializeLightning`, `ZoqFotPikShip.SpawnTongue`, `KohrAhShip`, etc. re-allocate callback closures per bolt/segment.
```

**Impact:** Unnecessary Gen0 GC churn during 24 Hz combat, especially in 4-player battles with active AI and multi-projectile ships.

**Recommendation:** Cache per-ship callback delegates once inside `Load()` (storing them on the ship's `Defines` instance or locals), and replace `new bool[f.MaxMarines]` in `OrzShip.CountMarines` with `stackalloc bool[f.MaxMarines]` or an `int` bitmask.

### 08-08: IlwrathShip duplicates RaceShips.NewRaceDesc initialization and minor inaccurate comments in 3 ship files

- **Severity:** Info
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Info. Corrections: none of substance. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F70 (Info, no action).
- **Category:** Architecture / Maintainability
- **Where:** `src/Crateris.Core/Combat/IlwrathShip.cs`, `src/Crateris.Core/Combat/MelnormeShip.cs`, `src/Crateris.Core/Combat/ArilouShip.cs`, `src/Crateris.Core/Combat/YehatShip.cs`, lines IlwrathShip.cs:57-98; MelnormeShip.cs:286; ArilouShip.cs:65; YehatShip.cs:22, 155
- **Symbol:** `IlwrathShip.Load / MelnormeShip.ConfusionCollision / ArilouShip.InitializeAutoaimLaser / YehatShip.Postprocess`

**Evidence:**

```text
`IlwrathShip.cs` (lines 59-60, 74-81, 93-94) manually checks `description.Id` and constructs `new RaceDesc { ... }` instead of calling `RaceShips.Check` and `RaceShips.NewRaceDesc` like all 24 other race ship classes. Additionally, three doc/inline comments slightly misdescribe behavior: `MelnormeShip.cs:286` says "The shot is gone whatever it hit" (it only disappears on `PlayerShip`, matching UQM), `ArilouShip.cs:65` says "a laser a facing nearer" (it aims directly at the target facing, 360-degree auto-aim), and `YehatShip.cs:22,155` says "paying energy each frame" (with `SPECIAL_WAIT = 2`, it pays once on activation).
```

**Impact:** If new fields are added to `RaceShips.NewRaceDesc`, `IlwrathShip.Load` could silently drift out of sync; minor comment inaccuracies can mislead maintainers.

**Recommendation:** Refactor `IlwrathShip` to use `RaceShips.Check` and `RaceShips.NewRaceDesc`, and align the comments with actual code behavior.

## Cross-module leads

- Battle.Transitions.cs (FleePreprocess, line 383) & Battle.Weapon.cs (DropDeadTarget / TrackedAlive, line 350): A retreating co-op player sets MassPoints = MaxShipMass * 10 (flashing red) and then e.CrewLevel = 0, e.Prim = PrimType.None (warping out for 16 frames) without clearing RaceDesc.CrewLevel or calling Untarget(e). Because TrackedAlive checks RaceDesc.CrewLevel != 0 and TrackShip skips ObjectCloaked on an already-locked Target, enemy ships/shots with kept targets (Chmmr tractor beam, Ur-Quan fighters, Kohr-Ah blades, Orz marine launches) remain locked onto the fleeing/warping-out player instead of retargeting surviving co-op teammates (with Chmmr wasting tractor energy each frame because GravityMass(target.MassPoints + 1) blocks the pull). *(Accuracy review 1, L08-1: Not a defect (review 05's note). Severity: —. In the findings list's *Dropped* section.)*
- Battle.cs (LeaveNow, lines 524-537): When an Orz player disconnects mid-battle via Battle.Leave, LeaveNow strips Parent/PreprocessFunc/DeathFunc from all of the ship's elements—including boarded Orz marines—without erasing their marks from the boarded ship's captain's window (Battle.ModifySilhouette(..., erase: true)). *(Accuracy review 1, L08-2: Same as CMB-03 (Accurate, latent). Severity: Low (latent). In the findings list as F23 (fixed in `66b265c`).)*
- Battle.cs (Fighting/Leave, lines 482-483, 510) & BattleHost/GameWorld: While a Pkunk with a phoenix is exploding prior to reincarnation (RaceDesc.CrewLevel == 0, MassPoints == MaxShipMass + 1), Battle.Fighting returns false and Battle.Leave refuses it; verify how mid-battle host disconnect or save handles a reincarnating Pkunk fleet ship. *(Accuracy review 1, L08-3: Partly accurate (the disconnect part is the same as CMB-01, latent; the save part is new, Low). Severity: Low. In the findings list as F17 (fixed in `3d2d6e8`), F65 (fixed in `5f38e3e`).)*
