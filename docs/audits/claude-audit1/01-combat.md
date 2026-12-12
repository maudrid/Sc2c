# Combat

Scope: `src/Crateris.Core/Combat/` at 8e5ee93, 43 files, 14,955 lines.

- **Framework:** `Battle.cs`, `Battle.Process.cs`, `Battle.Ship.cs`, `Battle.Collide.cs`, `Battle.Misc.cs`, `Battle.Weapon.cs`, `Battle.Transitions.cs`, `Battle.Armada.cs`, `Battle.Cyborg.cs`, `Element.cs`, `DisplayList.cs`, `Starship.cs`, `BattleCamera.cs`, `BattleContent.cs`, `ShipDescriptions.cs` and `RaceShips.cs` (about 5,500 lines).
- **Race and flagship ships:** 27 files (about 9,450 lines).

Every file was read. Each race file was compared function by function with its original in `../uqm-0.8.0/sc2/src/uqm/ships/*`. The framework was compared with `ship.c`, `process.c`, `collide.c`, `weapon.c`, `misc.c`, `tactrans.c`, `battle.c`, `init.c`, `status.c` and `cyborg.c`.

**Overall health: very good.** The port follows UQM almost line for line. The checks covered:
- constants, which match `data/ships.json` and the C `#define`s;
- integer widths and wraparound;
- the number and order of random draws, including the triple draw in `WRAP_X(DISPLAY_ALIGN_X(TFB_Random()))`;
- free-list order (last freed, first reused);
- `ship_weapons`' allocate-then-free order.

Every departure found is one that `docs/differences.md` records: rows 4–8, 48, 49, 52, 53 and 59–61, decision 6's dead-target rule, and the seam. With one ship a side the co-op hooks reduce to UQM's code paths.

The co-op battle state is handled carefully in the paths checked:
- `LeaveNow` and `CleanupDeadShip` strip every element a departing ship owns.
- `Untarget` runs on every death and leave.
- Ship code's closures capture only the battle and the constants, never a `Starship`.

The three findings below are all on rare co-op paths: the host disconnecting mid-rebirth, a full element list, and a leaving Orz. The verification pass found CMB-01 and CMB-03 latent: nothing in play calls `World.Leave` for the host (see their notes).

## Findings

### CMB-01: A host's fleet Pkunk that is being reborn when the host disconnects stays in the battle uncontrolled
- **Severity:** Low (latent; the auditor rated it Medium)
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low (latent). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F65 (fixed in `5f38e3e`).
- **Verification note (2026-12-08):** not reachable in play. `GameWorld.Leave` is called only from `HostSession.GuestLeft` (`HostSession.cs:1218`, `:1227`) with a guest peer's id; the host is never among the peers, and a peer claiming the host's id is refused (`GameWorld.cs:457-458`). So `DisconnectFromBattle` → `LeaveArmada` (`GameWorld.Battles.cs:704`, its only caller) runs for the host only in tests; in play the host leaving ends the process. The defect is in the API's behaviour, which `differences.md` row 4 describes for a host disconnect, and would surface if the host ever became a client of its own world.
- **Category:** correctness / networking
- **Confidence:** Confirmed (latent)
- **Where:**
  - `src/Crateris.Core/Combat/Battle.Armada.cs:206-209` (`LeaveArmada`)
  - `src/Crateris.Core/Combat/Battle.cs:510-511` (`Leave`'s crew check)
  - `src/Crateris.Core/Combat/PkunkShip.cs:217-246` (`ReincarnationDeath`, `InterceptPkunkDeath`)
  - `src/Crateris.Core/Combat/PkunkShip.cs:168-212` (`NewPkunk`)
  - caller: `src/Crateris.Core/World/GameWorld.Battles.cs:693-711`
- **What:**
  - `LeaveArmada` takes the flown ship out (`LeaveNow`) only if `RaceDesc.CrewLevel > 0`. Otherwise it treats the ship as dying ("its death stands").
  - A Pkunk whose phoenix caught its death has 0 crew for its whole 36-frame explosion, and its element is marked `MassPoints == MaxShipMass + 1`. But it isn't dying: `ReincarnationDeath` never calls `RecordShipDeath`, so it stays in `BattleCounter[0]` and in its armada's `Counted`.
  - When the explosion ends, `NewPkunk` gives it back full crew.
  - `Leave` has the same crew test. It can't be reached today, because only the host's armada can hold a Pkunk; guests fly the `SisShip`.
- **Failure scenario:**
  1. The host flies a fleet Pkunk (the Pkunk can be allied and join the fleet). It dies and the phoenix roll succeeds.
  2. During the explosion the host disconnects. Row 4 provides for this case, and `GameWorld.Leave` calls `DisconnectFromBattle` → `LeaveArmada`. The flown Pkunk is skipped.
  3. `SettleFleetShips` also skips it, because its `RaceDesc` isn't null. `LeaveBattle` marks the host Disconnected and writes the fleet back without it.
  4. A few frames later the Pkunk is reborn with full crew, still counted on side 0, with no player behind it. The world's input for a player who has left drives it, so it sits there.
  5. If the guests all die or leave, the battle doesn't end until the enemy has killed the ghost. Each rebirth rolls the phoenix again.
  6. When it finally dies or the battle ends, the host's fleet ship is settled or scrapped after the host has left, and its crew is never written back.
- **Suggested fix:** in `LeaveArmada` (and in `Leave`, for symmetry), treat a flown ship with 0 crew whose element has `MassPoints == MaxShipMass + 1` as leaving, not dying. Do it in one of two ways:
  - take it out at once as `LeaveNow` does (uncount it, strip its elements and the phoenix, free its description), counting its crew as 0 or as the reborn amount, whichever the owner wants;
  - or flag a pending leave that runs as soon as `NewPkunk` restores it.

  Add a fleet-battle test that disconnects the host while its Pkunk is mid-rebirth.

### CMB-02: The Orz finds its turret as "the element after the ship"; a full element list breaks this for the rest of the ship's life
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: Minor omission: besides `++`/`--TurnWait`, the AI's `TrackShip(turret, …)` (OrzShip.cs:237) also sets the following element's `Target`. The audit also doesn't mention the first AI frame, which 08-01 adds. Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F24 (fixed in `61ac7c0`).
- **Category:** robustness
- **Confidence:** Plausible
- **Where:**
  - `src/Crateris.Core/Combat/OrzShip.cs:132` (`InitializeTurretMissile`: `var turret = ship.Successor!;`)
  - `src/Crateris.Core/Combat/OrzShip.cs:203` (`Intelligence`)
  - `src/Crateris.Core/Combat/OrzShip.cs:644-716` (`TurretPostprocess`, which makes a new turret each frame and inserts it after the ship)
  - `src/Crateris.Core/Combat/OrzShip.cs:783-795` (the turret made at warp-in)
  - UQM: `orz.c` makes the same assumption (`GetSuccElement (ShipPtr)`).
- **What:**
  - The turret is a fresh one-frame element made in the old turret's postprocess. If `List.Alloc()` fails once, at warp-in or in any frame's `TurretPostprocess`, no turret exists from then on, and nothing ever makes one again.
  - After that, `ship.Successor` is whatever element follows the Orz in the list:
    - `InitializeTurretMissile` changes that element's `TurnWait` and `ThrustWait`, and aims the howitzer by its `ThrustWait`.
    - The AI's `++turret.TurnWait` / `--turret.TurnWait` pair touches it too.
    - If the Orz were the tail, the null-forgiving dereference would throw inside `Battle.Step`. Ships are inserted at the head, so that is unlikely.
- **Failure scenario:**
  1. Several players and fleet ships with many shots fill the list (the game's default is 300 elements, `GameSettings.BattleMaxElements`).
  2. On the frame the Orz warps in, or in any frame where the list is full, the turret allocation fails.
  3. From then on the Orz fires its howitzer along a facing taken from an unrelated element's `ThrustWait`.
  4. Special+left/right steering increments or decrements the wait counters of the element after it. That could be another ship's element, which UQM never had in that position, or an asteroid.

  This is inherited from UQM, where the 150-element list rarely fills in one-on-one battles. In co-op with more ships it is likelier.
- **Suggested fix:** keep a reference to the current turret, for example in a per-ship state object that the closures capture, updated when each new turret is inserted. Fall back to `ShipFacing` when there is none, and retry making the turret in a later frame when allocation failed.

### CMB-03: A fleet Orz that leaves the battle leaves its marines' marks on the enemy's captain's window
- **Severity:** Low (latent)
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low (latent). Evidence: [its row](../accuracy-review1/05-combat.md). In the findings list as F23 (fixed in `66b265c`).
- **Category:** correctness (display state sent to clients)
- **Confidence:** Confirmed (latent)
- **Where:**
  - `src/Crateris.Core/Combat/Battle.cs:524-537` (`LeaveNow` strips every element whose `Parent` is the ship)
  - `src/Crateris.Core/Combat/OrzShip.cs:286-323` (`IntruderPreprocess`'s erase when its own ship dies)
- **What:**
  - When an Orz dies normally, each marine aboard the enemy sees its own ship's death in `IntruderPreprocess`. It dies and adds the erase mark for its slot (`ModifySilhouette(..., erase: true)`), as UQM's `intruder_preprocess` does.
  - When the Orz leaves at once (`LeaveArmada` → `LeaveNow`, the host disconnecting while flying a fleet Orz), its marines are stripped without running that code.
  - The boarded enemy's `Starship.Silhouette.Shown` keeps their boarding and fight marks. The snapshot sends them, so every client draws marines in the enemy's captain's window that are no longer there, for the rest of that enemy ship's life.
  - Battle logic is unaffected: `CountMarines` counts elements, not marks.
- **Verification note (2026-12-08):** latent, like CMB-01: `LeaveNow` is reached from `LeaveArmada` (host only, not reached in play) and from `Leave`, which guests reach flying the SIS, never an Orz.
- **Failure scenario:** the host's Orz boards the enemy with two marines, and the host disconnects. The guests' status panels go on showing two marines aboard the enemy.
- **Suggested fix:** in `LeaveNow`, before stripping a departing element that is an Orz marine aboard another ship (`Tag is Aboard`), add the erase mark for its slot to the boarded ship's silhouette, as `IntruderPreprocess` does.

## Notes

**Framework checked against UQM and found sound:**
- `ship_preprocess`/`ship_postprocess`, `inertial_thrust`, `spawn_ship`, `DeltaEnergy`/`DeltaCrew`/`PostProcessStatus`.
- `PreProcess`/`PostProcess`, `PreProcessQueue` (camera, `sides_active`), `PostProcessQueue`, `ProcessCollisions`, `Untarget`.
- `collide`, `CalculateGravity`, `TimeSpaceMatterConflict`.
- `weapon_collision`, `TrackShip`, `AbandonShip`, `crew_preprocess`/`crew_collision`, `spawn_asteroid`, `do_damage`.
- `cleanup_dead_ship`, `new_ship`, `ship_death`, `flee_preprocess`, `DoRunAway`, `ProcessInput`, `UninitShips`.
- `tactical_intelligence`, `ship_weapons`, `ship_intelligence`, `Pursue`/`Entice`, `PlotIntercept`.
- The `ShipFlags` and `StatusFlags` bit values match `races.h`.

**Co-op state checked and found sound:**
- `Join`/`JoinArmada`/`Pick`/`Leave`/`LeaveArmada` refuse mid-frame and decided battles.
- Running-away ships are counted out once.
- `_winner` is cleared when the winner leaves.
- Floating crew is shared out per side at the end (row 53).
- The camera's followed element survives a ship leaving: element reuse can only alias the same element.
- Teammates never collide or target each other: `CollisionPossible`/`Teammates`, `TrackShip`'s side filter, and the AI's side check.
- A ship that disconnects loses its `PlayerShip` flag and every element it owns, and `Untarget` drops every lock on it. So Orz marines aboard it fly free (their `Tag` is cleared), and fighters, blades, tractor, confusion, limpets and the rest let go.
- An infinite enemy fleet's recycled ship gets a fresh `Load` (new closures) and a cleared target.

**Race ships:** apart from CMB-01 to CMB-03, the line-by-line comparison of all 27 race and flagship files found no unrecorded divergence in constants, conditions, branches or random draws. Draws that UQM doesn't make happen only in co-op paths that row 48 / decision 6 records: the extra `TrackShip` after `DropDeadTarget` in `UrquanShip.cs`, and `RetargetDeadTargetAtRandom` in `SaMatraShip.cs`.

**Dismissed after tracing:**
- `ChmmrShip.cs:321` (`e.Target!` in the point-defence helper) is unreachable, for the same reason as in UQM.
- `MelnormeShip.cs:147-149` with a full list loses the charge where UQM would crash. That is harmless.
- `Leave` throwing for a ship with 0 crew isn't reachable from the world today: `DisconnectFromBattle` only reaches it with `Exit == null`, and the world marks a crew-0 fighter `Destroyed` after every frame. The Pkunk case is CMB-01.

**Minor, not reported as findings:**
- `TacticalIntelligence` allocates a concerns array, an element copy (with a new `IntersectControl`) and a closure per AI ship per frame. `DisplayList.Elements` (used by `Untarget` on each death) allocates an iterator.
- `_fleets[0]` grows by one entry for every join, including rejoins, and is scanned with `Contains`. With few players this is negligible.

**Not checked:**
- The world's side of the battle API (`GameWorld.Battles.cs`, `FleetBattles.cs`), except where needed to judge CMB-01, and the snapshot and drawing of battle state. Both belong to other areas.
- Tests were not run, as the brief asked.
