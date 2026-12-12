# Gemini audit 1, slice 05-world-core-save

Converted from Gemini's raw output (`audit_raw/05-world-core-save.json`); the text is Gemini's, unedited and unverified. Files reviewed: 24.

## Summary

Audited all 24 files in slice 05-world-core-save (GameWorld core, player lifecycle, HostSave JSON persistence, GameClock, GameSettings, HostFleet, ShipHold/Modules, Trading, StarbaseVisit, StoryPause, Wrecks, Containers, Devices, QuasiSpace). The codebase is exceptionally well-structured and documented with strong UQM fidelity and thoughtful co-op rollback/pause mechanics. The audit uncovered 4 High, 4 Medium, and 4 Low concrete issues: a co-op QuasiSpace portal-death bug when two portals are within reach (05-01), a HostSave.ToJson copy-load side effect that turns present guests' devices into floating containers and runs LeaveDevicesBehind before overdue day events (05-02), an unbounded future-frame memory exhaustion bug in InputBuffer.Submit (05-03), multiple missing save validations in HostSave.Load/ShipHold.Restore that cause uncaught exceptions or softlocks on malformed saves (05-04), per-entity rather than game-wide device field uniqueness checking in HostSave.CheckDevices (05-05), a co-op bomb-installation double-skip bug when a guest opens the starbase with CHMMR_BOMB_STATE == 2 (05-06), missing Meeting/BombShipHeld guards in MoveRosterCrew and DiscardCargo (05-07), portal spawner double-charge and premature sphere-tracking mutation in UseDevice (05-08), plus minor pause-guard, wreck-replier, perf, and edge-case items (05-09 to 05-12).

## Strengths

- Exceptional UQM 0.8.0 fidelity documentation and explicit cross-references to docs/differences.md and UQM C source symbols throughout all 24 files.
- Thoughtful co-op state-machine design: clean rollback semantics for StarbaseVisit openings (including per-answerer TalkChanges deltas and TimeSkip undo), dialogue lock release on Leave, held replies/choices/closings across host and story pauses, and lander withdrawal on disconnect.
- Strong snapshot caching patterns in ShipHold, ShipModules, and StorySnapshot, plus strict UTF-8/UTF-16 rune handling in ShipNames.Fit and clean wire validation in Gift.Decode.
- Clear, deliberate handling of edge cases like away wrecks (capped by SnapshotCodec.MostShips), Talking Pet hypnosis journeys, Chmmr bomb ship transitions, and the Kohr-Ah victory takeover.

## Findings

### 05-01: PortalDeaths resets ArilouSpaceSide when another player's portal is in reach, pulling ships back into QuasiSpace

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → Low. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F20 (fixed in `7b947c6`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/World/GameWorld.QuasiSpace.cs`, lines 108-179
- **Symbol:** `GameWorld.PortalDeaths, GameWorld.PortalElementsFor, GameWorld.TouchPortals`

**Evidence:**

```text
In `GameWorld.PortalElementsFor` (lines 114-118), when a ship is sitting on a portal (`ArilouSpaceSide` is 1 or 2), every open portal within `StarContact.InReach` is emitted with `Death = true`. On the next frame, `GameWorld.PortalDeaths` (lines 140-149) iterates every element in `PortalElementsBefore` and resets `ship.ArilouSpaceSide = ship.ArilouSpaceSide <= 1 ? 0 : 3` whenever ANY single element has `e.Death && (!e.Collided || ARILOU_SPACE_COUNTER == 0)`. In co-op, when another player's spawner portal is open within half a screen of the active Arilou portal (or two spawner portals are within reach of each other), the ship sitting on portal A collides with portal A (`eA.Collided = true`) but not portal B (`eB.Collided = false`). On the following frame, `eB` triggers `PortalDeaths` and resets `ArilouSpaceSide` to 0 even though the ship is still on portal A; `TouchPortals` immediately runs in the same frame and calls `StartCrossing(..., IntoQuasiSpace, ...)`.
```

**Impact:** A player exiting QuasiSpace onto the Arilou portal (or loading/rejoining/undocking onto a portal) while another player's spawner portal is within reach is involuntarily sucked straight back into QuasiSpace on frame 2 instead of remaining safely on the portal until flying off it.

**Recommendation:** In `PortalDeaths`, only clear `ArilouSpaceSide` when `PortalElementsBefore` has at least one `Death` element and NONE of them satisfied `e.Collided && (e.Owner is not null || (Story?.Get("ARILOU_SPACE_COUNTER") ?? 0) != 0)` (or check whether any `Death` element collided under the UQM counter rule) rather than clearing per untouched element.

### 05-02: HostSave.ToJson round-trip through Load strips present guests' devices into containers and orders LeaveDevicesBehind before RunDayEvents

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: High → Low. Corrections: Point (3) is wrong: `AnyShipHolds` is read only by the Maidens draw and Procyon's Sun Device guard (SystemGroups.cs:322, 994; WorldTalks.cs:353), never by day events, and its doc excludes containers by design (GameWorld.cs:160-167). Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F26 (fixed in `0a5c23f`).
- **Category:** Save / Load
- **Where:** `src/Crateris.Core/World/HostSave.cs`, `src/Crateris.Core/World/GameWorld.cs`, lines HostSave.cs:235-269,638-647; GameWorld.cs:167-168
- **Symbol:** `HostSave.ToJson, HostSave.Load, GameWorld.AnyShipHolds`

**Evidence:**

```text
When any player is at a meeting's closing lines (`ends.Count > 0`) or in an unfinished talk that settles on drop (`unfinished.Count > 0`), `HostSave.ToJson` (lines 257-268) calls `copy = Load(json, world.Systems, world.Shapes)`, runs `copy.MakeClosingEnds(ends, log)` and `SettleDroppedIn`, and returns `Write(copy)`. However, `HostSave.Load` unconditionally executes `foreach (var p in world.Players) world.LeaveDevicesBehind(p);` (lines 638-639) followed by `world.RunDayEvents(loading: true);` (line 647). Consequently: (1) `Write(copy)` strips every present guest's held devices out of `players[*].hold.devices` and persists them as leavers' `containers` even though those guests never left; (2) if a guest in `ends` triggers `AfterPetsWorld -> StartJourney -> LeaveForJourney` during `MakeClosingEnds`, `Load` already dropped their container inside the Umgah system before `MakeClosingEnds` moved their ship out to hyperspace; (3) during normal `HostSave.Load`, running `LeaveDevicesBehind` (line 639) BEFORE `RunDayEvents(loading: true)` (line 647) means `GameWorld.AnyShipHolds` (`GameWorld.cs:167-168`, which checks ships only, not containers) returns `false` for all guest-held devices during overdue day events on load.
```

**Impact:** Saves made while any player is at closing lines or in a Druuge/Thraddash talk corrupt guest device ownership in the saved JSON (turning present players' carried devices into floating containers in space, potentially detached from a hypnotized ship's location), and overdue day events on load cannot see devices carried by guests.

**Recommendation:** Add an internal flag on `HostSave.Load` (e.g. `bool forSaveCopy = false`) to skip `LeaveDevicesBehind` and `RunDayEvents` when loading the scratch copy inside `ToJson`. In normal `HostSave.Load`, run `RunDayEvents(loading: true)` before `LeaveDevicesBehind(p)` (or have `AnyShipHolds` account for containers created on load if intended) so overdue events see every saved ship's devices.

### 05-03: Unbounded future-frame insertion in InputBuffer.Submit allows host memory exhaustion from a guest

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → Low. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F61 (fixed in `8f99118`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/World/InputBuffer.cs`, `src/Crateris.Core/World/GameWorld.cs`, lines InputBuffer.cs:22-30; GameWorld.cs:609-613
- **Symbol:** `InputBuffer.Submit, GameWorld.SubmitInput`

**Evidence:**

```text
`InputBuffer.Submit(long frame, ShipInput input)` (lines 26-30) inserts into `_pending[frame] = input` for any `frame > _droppedThrough` with no upper bound on `frame` and no maximum dictionary size. `GameWorld.SubmitInput` (lines 609-613) forwards directly to `_inputs[id].Submit(frame, input)` without checking `frame` relative to `Frame`, and `HostSession.GuestInput` (`HostSession.cs:798-805`) passes the untrusted client-supplied `frame` directly. Entries with far-future `frame` keys are never drained by `Take(Frame)`.
```

**Impact:** A buggy, desynced, or malicious guest client sending input messages with incrementing future frame numbers can grow `InputBuffer._pending` unboundedly on the host until out-of-memory crash.

**Recommendation:** Enforce a bounded future window in `GameWorld.SubmitInput` (e.g. reject frames beyond `Frame + Settings.InputDelayFrames + MaxAhead`, such as 120 frames) and cap `_pending.Count` in `InputBuffer.Submit`.

### 05-04: HostSave.Load and ShipHold.Restore omit key validations, causing uncaught crashes or softlocks on malformed saves

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → Low. Corrections: Point (1): with zero hosts the load throws at once, in `HostSession.Load`'s `world.Host.Id` (HostSession.cs:115), not "on the first Step()/Join()". Point (6) is understated: a guest saved as `Kind` Flagship that is destroyed ends the game (`FighterDestroyed`, which sets `FlagshipLost`, then `EndGame`: GameWorld.Battles.cs:611-612, 782-783), not merely "never a wreck". Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F60 (fixed in `da85d9e`).
- **Category:** Save / Load
- **Where:** `src/Crateris.Core/World/HostSave.cs`, `src/Crateris.Core/World/ShipHold.cs`, `src/Crateris.Core/World/ShipModules.cs`, lines HostSave.cs:403-411,451-569; ShipHold.cs:430-443; ShipModules.cs:74-75,187
- **Symbol:** `HostSave.Load, ShipHold.Restore, ShipModules.CrewCapacity`

**Evidence:**

```text
`HostSave.FromJson` / `Load` documents `"A bad save is an InvalidDataException"`, but multiple save fields are unvalidated or throw uncaught exceptions: (1) Zero hosts in `save.Players` loads successfully, then `world.Host` (`_players.Single(p => p.IsHost)`) crashes with `InvalidOperationException` on the first `Step()`/`Join()`; duplicate player IDs or multiple hosts throw uncaught `ArgumentException` from `world.AddPlayer` at line 561. (2) `save.Clock` (`Year`, `Month`, `Day`, `FramesIntoDay`, `FramesIntoRoll`) at lines 407-411 is never validated (unlike journey/system expiry dates), so `Month` outside `1..12` crashes `GameClock.DaysInMonth` with `IndexOutOfRangeException` and bad `Year`/`Day` crashes `DateTime` in `TimeSkip.DateWithout` with `ArgumentOutOfRangeException`. (3) `ps.Flight.Facing` at line 467 is cast unchecked (`(ushort)s.Facing`), crashing `shapes.HyperFlagship[ship.Facing]` with `ArgumentOutOfRangeException` if `>= 16`. (4) `ps.System.Velocity == null` crashes `Velocity.FromArray` with `NullReferenceException` via line 511. (5) `save.Settings` (`MaxPlayers <= 0`, non-finite/non-positive `SecondsPerGameDay` or `SecondsPerEncounterRoll`, `InputDelayFrames < 0`) and `save.Frame < 0` are not checked; `MaxPlayers <= 0` permanently blocks even the host from rejoining (`JoinResult.Full`). (6) `ps.Kind` is not checked with `Enum.IsDefined` or matched to `ps.IsHost` (a guest with `ShipKind.Flagship` can never become a `Wreck` if destroyed). (7) `ShipHold.Restore` (`ShipHold.cs:439`) calls `minerals.Sum()` which throws uncaught `OverflowException` on large ints (line 459 of `HostSave.cs` only catches `ArgumentException or InvalidDataException`), and `ShipModules` (`ShipModules.cs:74,187`) allows `KitCrew` near `int.MaxValue` to overflow `CrewCapacity`.
```

**Impact:** Corrupt, manually edited, or untrusted save JSON can bypass `InvalidDataException` handling, crash the host process with unhandled runtime exceptions on load or first tick, or load into an unplayable softlocked state.

**Recommendation:** Validate in `HostSave.Load`: exact count of 1 host with `Kind == ShipKind.Flagship` and guests with `Kind == ShipKind.Escort`; `Enum.IsDefined(ps.Kind)`; wrap `world.AddPlayer` in `InvalidDataException`; validate `Clock` date (`Year` 1..9999, `Month` 1..12, `Day` 1..`DaysInMonth`, non-negative `FramesIntoDay`/`FramesIntoRoll`); validate `s.Facing` in `0..15`; check `ps.System.Velocity is not null`; validate `Settings.MaxPlayers` (`1..SnapshotCodec.MostShips`), positive finite `SecondsPerGameDay`/`SecondsPerEncounterRoll`, `InputDelayFrames >= 0`, `save.Frame >= 0`; use `long` sum in `ShipHold.Restore` to avoid `OverflowException` and bound `KitCrew`.

### 05-05: HostSave.CheckDevices checks device field uniqueness only per entity instead of game-wide

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: "Checks uniqueness only per entity instead of game-wide": the per-ship and per-container field check is exactly what `CheckDevices`' own doc promises (HostSave.cs:670-675). Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F60 (fixed in `da85d9e`).
- **Category:** Save / Load
- **Where:** `src/Crateris.Core/World/HostSave.cs`, `src/Crateris.Core/World/GameWorld.Containers.cs`, lines HostSave.cs:677-714; GameWorld.Containers.cs:107-115,157-159
- **Symbol:** `HostSave.CheckDevices, GameWorld.FlyIntoContainers, GameWorld.TakeBackContainer`

**Evidence:**

```text
In `HostSave.CheckDevices` (lines 677-714), `var fields = new HashSet<string>();` is declared INSIDE the local `Check(IEnumerable<int> devices, string where)` helper (line 682) instead of alongside `var seen = new HashSet<int>();` (line 679). Because the four Ultron states (`ULTRON_0_DEVICE`..`ULTRON_3_DEVICE`) are distinct device IDs sharing the single field `"ULTRON_CONDITION"`, a save where two ships (or a ship and a container) hold different Ultron states passes `CheckDevices`. Then, when a player picks up the container (`FlyIntoContainers` line 158 or `TakeBackContainer` line 112), `player.Ship.Hold.AddDevice(d)` inserts the device without checking field uniqueness, leaving one ship holding two `"ULTRON_CONDITION"` devices. The next save written by `HostSave.ToJson` will be rejected by `CheckDevices` on reload (`"two devices of ULTRON_CONDITION"`). Additionally, `CheckDevices` validates `c.X`/`c.Y` bounds only when `c.Star is not null` (line 707), leaving hyperspace container coordinates unchecked.
```

**Impact:** A save containing two states of a multi-state device (Ultron) across different ships/containers loads without error and later produces a permanently unloadable save once the container is picked up.

**Recommendation:** Hoist `var fields = new HashSet<string>();` outside `Check` in `HostSave.CheckDevices` so field uniqueness is enforced game-wide (matching `HeldInGame`). Also validate hyperspace container coordinates (`0..MaxXLogical` / `0..MaxYLogical`) and guard `AddDevice` in container pickup against field collisions.

### 05-06: Guest opening Earth's starbase while CHMMR_BOMB_STATE == 2 burns 14 days without installing the bomb

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: none of substance. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F19 (fixed in `4c83cec`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/World/GameWorld.cs`, `src/Crateris.Core/World/StarbaseVisit.cs`, lines GameWorld.cs:1091-1097; StarbaseVisit.cs:346-347,372-385
- **Symbol:** `GameWorld.VisitStarbase, StarbaseVisit.AfterAlliance`

**Evidence:**

```text
In `GameWorld.VisitStarbase` (line 1095): `if (Story.Get("CHMMR_BOMB_STATE") == 2 && !player.IsHost && Story.Get("STARBASE_AVAILABLE") != 0) return;`. When the host rebuilds the flagship at the Chmmr without having opened Earth's starbase first (`STARBASE_AVAILABLE == 0`, `CHMMR_BOMB_STATE == 2`), `StepBomb` waits while the host reads the Chmmr's closing lines (`Host.Ship.Meeting != null`). If a guest touches Earth's starbase during that window, line 1095 does not block them because `STARBASE_AVAILABLE == 0`. Once the guest finishes the pre-alliance `Commander`/`Ilwrath`/`Alliance` sequence, `StarbaseVisit.AfterAlliance` (lines 372-385) sets `_bomb = story.Get("CHMMR_BOMB_STATE") == 2` without checking `Replier.IsHost` / `Starter.IsHost`, triggering a 14-day `TimePassing` skip and `StarbaseReady` talk answered by the guest. At the end of `StarbaseReady`, `StarbaseScript.PostEncounter` (`StarbaseScript.cs:917`) checks `if (GetGameState("CHMMR_BOMB_STATE") == 2 && Sis.IsHost)` — which is false for the guest — so `CHMMR_BOMB_STATE` stays `2`! As soon as the host is free, `StepBomb` then triggers a second 14-day visit at the now-available starbase.
```

**Impact:** In co-op, a guest opening the starbase while the host is finishing the Chmmr bomb rebuild burns 14 extra game days for everyone on a bomb-installation sequence that fails to install the bomb, followed immediately by a second 14-day installation sequence for the host (28 days total).

**Recommendation:** In `StarbaseVisit.AfterAlliance`, set `_bomb = story.Get("CHMMR_BOMB_STATE") == 2 && Starter.IsHost` (or block non-host starbase visits whenever `CHMMR_BOMB_STATE == 2` regardless of `STARBASE_AVAILABLE`).

### 05-07: MoveRosterCrew and DiscardCargo omit Meeting and BombShipHeld checks, allowing mutations during talks

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: The impact examples ("trading crew with the Druuge", "at the Last Battle encounter screen") can't happen: the client's menus close at Activity `Talk` (see WLD-03). Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F55 (fixed in `c2e8a19`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/World/GameWorld.Fleet.cs`, `src/Crateris.Core/World/GameWorld.cs`, lines GameWorld.Fleet.cs:70-80; GameWorld.cs:2127-2129
- **Symbol:** `GameWorld.MoveRosterCrew, GameWorld.DiscardCargo`

**Evidence:**

```text
`GameWorld.MoveRosterCrew` (`GameWorld.Fleet.cs:72-74`) checks `Ship: { Visit: null, Battle: null, Lander: null, Destroyed: false }`, and `GameWorld.DiscardCargo` (`GameWorld.cs:2128`) checks `Ship: { Visit: null, Battle: null, Destroyed: false }`. Both omit `Meeting: null` and `BombShipHeld(...)` (and `MoveRosterCrew` also omits `Entry: null`), directly contradicting their own XML documentation (`"not docked, in a battle, a talk, or with the lander down"` and `"or the ship is in a battle, a talk or a wreck"`). Compare with `GameWorld.UseDevice` (`GameWorld.Devices.cs:91-93`), which checks `ship.Meeting is not null` and `BombShipHeld(player)`.
```

**Impact:** The host can move crew between the flagship and escort fleet during an active alien meeting talk (e.g., while trading crew with the Druuge or at the Last Battle encounter screen) or while the Chmmr hold the bomb ship; any player can discard minerals mid-meeting talk or while held by the Chmmr.

**Recommendation:** Add `Meeting: null`, `Entry: null` (for `MoveRosterCrew`), and `!BombShipHeld(...)` to both `GameWorld.MoveRosterCrew` and `GameWorld.DiscardCargo`.

### 05-08: UseDevice allows double-charging Portal Spawner fuel and mutates Ilwrath sphere tracking before lock check

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: Medium → none. Corrections: "Twice in the same world frame": `UseDevice` runs at once on the RPC, and the honest client asks once and waits for the answer (`_deviceAsked`, PlayerSession.cs:185-190). Evidence: [its row](../accuracy-review1/04-world.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/World/GameWorld.Devices.cs`, `src/Crateris.Core/World/GameWorld.QuasiSpace.cs`, lines GameWorld.Devices.cs:90-136,187-197; GameWorld.QuasiSpace.cs:355-360
- **Symbol:** `GameWorld.UseDevice, GameWorld.MeetIlwrathByCaster, GameWorld.OpenPortal`

**Evidence:**

```text
In `GameWorld.UseDevice`: (1) Lines 91-94 do not check whether the ship already has an active spawner portal (`ship.Portal is { ClosingFrames: null }`), and `DeviceUses.Invoke` (`DeviceUses.cs:220-228`) does not check `PORTAL_COUNTER`. If a client submits `UseDevice(PORTAL_SPAWNER)` twice in the same world frame before the next `Step()` triggers `TouchPortals`, or invokes it repeatedly while parked on the Arilou portal (`ArilouSpaceSide == 1`), `OpenPortal` (`GameWorld.QuasiSpace.cs:355-360`) deducts 10 units of fuel each time and overwrites `ship.Portal`. (2) Line 119 passes `() => story.StartSphereTracking("ILWRATH_SHIP")` as an immediately mutating callback to `DeviceUses.Invoke` before `MeetIlwrathByCaster` (lines 191-197) checks `HasTalk(race)` and `DialogueLocks.TryTake(...)`, so when `UseDevice` returns `Failed` or `Talking` (documented as "nothing happens"), `Story` has already been mutated to track the Ilwrath sphere.
```

**Impact:** Repeated portal spawner activations in the same frame or on an open portal silently burn extra 10-unit chunks of fuel, and a failed/locked Ilwrath broadcaster invocation still mutates shared sphere-tracking story state.

**Recommendation:** Reject `PORTAL_SPAWNER_DEVICE` when `ship.Portal is { ClosingFrames: null }` (return `DeviceOutcome.NotNow` or `DeviceOutcome.Failed`). In `UseDevice`, pass `() => story.WouldTrackSphere("ILWRATH_SHIP")` into `DeviceUses.Invoke` and call `story.StartSphereTracking("ILWRATH_SHIP")` inside `MeetIlwrathByCaster` only after `HasTalk` and `DialogueLocks.TryTake` succeed.

### 05-09: Story Replier handoff can select a wrecked ship and grant crew to a Destroyed ship

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: Low → none. Corrections: "Host disconnects or is away": the host never leaves and is never away. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/World/GameWorld.cs`, `src/Crateris.Core/World/AnswererTalkShip.cs`, lines GameWorld.cs:558-576; AnswererTalkShip.cs:65-75
- **Symbol:** `GameWorld.Leave, AnswererTalkShip.Crew`

**Evidence:**

```text
In `GameWorld.Leave` (lines 563 and 568), when a story pause or story visit's `Replier` leaves, the replacement replier is chosen via `_players.FirstOrDefault(p => p.Present && p != player)` without excluding wrecked ships (`p.Ship.Destroyed`). If a wreck becomes `Replier` during a pre-alliance `StarbaseVisit`, `AnswererTalkShip.Crew` (`AnswererTalkShip.cs:65-75`) allows `CommanderScript` (`CommanderScript.cs:129-130, 138-139`) to add +4 crew to the wrecked ship (`SetCrew(4)`). While `TalkChanges.TakeBackFrom` (line 277) zeroes crew if the visit is undone, if the visit completes the ship remains `Destroyed == true` (`Wreck == true`) with `Crew > 0` until saved (where `Write` silently wipes crew to 0) or revived (where `Revive` overwrites crew).
```

**Impact:** In edge cases where no non-wreck player precedes a wrecked player in `_players` (e.g., host disconnects or is away), a wrecked ship can become the story talk answerer and violate the `Wreck => Crew == 0` invariant, losing crew granted by the commander.

**Recommendation:** Prefer non-wrecked, in-world players first when reassigning `Replier` (`_players.FirstOrDefault(p => p.InWorld && !p.Ship.Destroyed && p != player) ?? _players.FirstOrDefault(p => p.Present && p != player)`), and in `AnswererTalkShip.Crew` ignore positive crew assignments on a `Destroyed` ship.

### 05-10: Rename and RescuesFor omit pause guards enforced by sibling methods

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: Low → none. Corrections: "A docked client can emit starbase outfitting redraw ops during a story pause". Evidence: [its row](../accuracy-review1/04-world.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/World/GameWorld.cs`, `src/Crateris.Core/World/GameWorld.Wrecks.cs`, lines GameWorld.cs:2174-2189; GameWorld.Wrecks.cs:80-85
- **Symbol:** `GameWorld.Rename, GameWorld.RescuesFor`

**Evidence:**

```text
(1) `GameWorld.Rename` (`GameWorld.cs:2174-2189`) checks only `if (Held || Find(id) is not { } player)` and omits `StoryPaused` and `player.Present`, whereas sibling starbase methods `Outfit` (line 1276) and `StarbaseKey` (line 1297) both check `StoryPaused || Held` and `Present: true`. As a result, `Rename` can mutate `StarbaseMenu.Outfit` drawing ops during a story pause. (2) `GameWorld.RescuesFor` (`GameWorld.Wrecks.cs:80-85`) checks `GameOver || StoryPaused`, omitting `HostPaused`, whereas `GameWorld.Revive` (line 124) refuses with `RescueRefusal.HostPaused`.
```

**Impact:** Minor state/UI inconsistencies during pauses: a docked client can emit starbase outfitting redraw ops during a story pause, and callers querying `RescuesFor` during a host pause see rescues that `Revive` refuses.

**Recommendation:** Add `StoryPaused` (and `Present` if restricted to live players) to `GameWorld.Rename`, and add `HostPaused` to `GameWorld.RescuesFor`.

### 05-11: Per-frame heap allocations on the 24Hz simulation hot path

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low → Info. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Core/World/InputBuffer.cs`, `src/Crateris.Core/World/HostFleet.cs`, `src/Crateris.Core/World/GameWorld.cs`, `src/Crateris.Core/World/GameWorld.Wrecks.cs`, `src/Crateris.Core/World/GameWorld.Containers.cs`, lines InputBuffer.cs:33-44,52-58; HostFleet.cs:276; GameWorld.cs:306-324; GameWorld.Wrecks.cs:175; GameWorld.Containers.cs:142
- **Symbol:** `InputBuffer.Take, HostFleet.Snapshot, GameWorld.FollowSystemStory, GameWorld.FlyIntoWrecks, GameWorld.FlyIntoContainers`

**Evidence:**

```text
Several hot paths called every 24Hz world frame allocate unnecessarily: (1) `InputBuffer.Take` (line 37) and `DropThrough` (lines 54-55) call LINQ `_pending.First()`, boxing the `SortedDictionary` struct enumerator on every frame per player. (2) `HostFleet.Snapshot()` (`HostFleet.cs:276`) allocates a new `FleetShip[]` and `FleetSnapshot` every frame inside `GameWorld.Snapshot()` despite `HostFleet` already tracking `Version` (unlike `ShipHold.Snapshot()` and `ShipModules.Save()`, which cache theirs). (3) `GameWorld.FollowSystemStory` (`GameWorld.cs:306-324`): once `Story.SystemStory` changes (Spathi shield or Chmmr unleash), ships in unaffected systems retain `ip.System.Generator.Story != systems.Generator.Story`, so every frame allocates two LINQ `Select` iterators in `SequenceEqual`. (4) `GameWorld.FlyIntoWrecks` (`GameWorld.Wrecks.cs:175`) allocates `_players.Where(IsWreck).ToList()` every frame even when there are no wrecks, and `GameWorld.FlyIntoContainers` (`GameWorld.Containers.cs:142`) allocates `_containers.ToList()` per player per frame whenever any container exists.
```

**Impact:** Continuous minor GC allocation churn on the 24Hz host simulation loop.

**Recommendation:** Cache `FleetSnapshot` in `HostFleet` (invalidating wherever `++Version` occurs), peek `SortedDictionary` via struct `foreach`/`break` (or a `PriorityQueue`/ring buffer) in `InputBuffer`, short-circuit `FlyIntoWrecks` without allocating when no ship is a wreck, iterate `_containers` by reverse index in `FlyIntoContainers`, and cache the checked `SystemStory` on `IpFlight` (or skip systems whose `Star.Special` isn't affected by `SystemStoryState`).

### 05-12: Minor edge-case gaps in StarbaseVisit.Undo, Give, RemoveEscorts, FromLoadout, and unused PortalElement.Owner

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F54 (fixed in `dd39e15`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/World/StarbaseVisit.cs`, `src/Crateris.Core/World/GameWorld.cs`, `src/Crateris.Core/World/AnswererTalkShip.cs`, `src/Crateris.Core/World/PlayerTalkShip.cs`, `src/Crateris.Core/World/ShipModules.cs`, `src/Crateris.Core/World/Player.cs`, lines StarbaseVisit.cs:614-615; GameWorld.cs:2010-2015; AnswererTalkShip.cs:165; PlayerTalkShip.cs:114; ShipModules.cs:107-137; Player.cs:506
- **Symbol:** `StarbaseVisit.Undo, GameWorld.Give, AnswererTalkShip.RemoveEscorts, PlayerTalkShip.RemoveEscorts, ShipModules.FromLoadout, PortalElement.Owner`

**Evidence:**

```text
Several minor defensive gaps and dead code across world core files: (1) `StarbaseVisit.Undo` (`StarbaseVisit.cs:614-615`) restores `(Clock.Year, Clock.Month, Clock.Day)` via `DateWithout()` but does not restore `Clock.FramesIntoDay`, which `MoveClockDays` (`GameWorld.Clock.cs:108`) zeroed during the 14-day skip. (2) `GameWorld.Give` (`GameWorld.cs:2010-2015`) checks `uint` overflow for `ResourceUnits` and `Credits` (`TradeRefusal.TooMuch`) but not `int` overflow for `to.BioData + gift.BioData` (or in-process `gift.Minerals.Sum()`). (3) `AnswererTalkShip.RemoveEscorts` (line 165) and `PlayerTalkShip.RemoveEscorts` (line 114) return `count - _world.Fleet.RemoveSome(..., count)`, which returns negative `count` if `count < 0` because `RemoveSome` returns `0` for `count <= 0`. (4) `ShipModules.FromLoadout` (`ShipModules.cs:107-137`) silently accepts negative `Thrusters`, `Jets`, `FuelTanks`, or `HighEfficiencyTanks` because `Put` loops while `count > 0` and `ShipHold.Check` omits them. (5) `PortalElement.Owner` (`Player.cs:506`) is assigned but never read anywhere in the codebase.
```

**Impact:** Minor edge-case inaccuracies (up to 1 partial day lost on undone starbase skip; negative inputs accepted silently in internal helpers) and minor dead code.

**Recommendation:** Save and restore `FramesIntoDay` in `TimeSkip` / `StarbaseVisit.Undo`, guard `BioData` addition against `int` overflow in `GameWorld.Give`, return `0` for `count <= 0` in `RemoveEscorts`, reject negative thruster/jet/tank counts in `ShipHold.Check` or `ShipModules.FromLoadout`, and either use `PortalElement.Owner` in `PortalDeaths` (finding 05-01) or remove it.

## Cross-module leads

- src/Crateris.Core/Session/HostSession.cs:798-805 (GuestInput): forwards untrusted network `frame` directly into `GameWorld.SubmitInput` -> `InputBuffer.Submit` with no future-frame window check, directly enabling unbounded memory growth in `InputBuffer._pending`. *(Accuracy review 1, L05-1: Same as WLD-01 (Accurate). Severity: Low. In the findings list as F61 (fixed in `8f99118`).)*
- src/Crateris.Core/Uqm/Velocity.cs:56-66 (Velocity.FromArray): throws `NullReferenceException` when `v` is `null` instead of `InvalidDataException`, breaking `HostSave.Load`'s error contract via `IpFlight.Restore` (`src/Crateris.Core/Systems/IpFlight.cs:238`). *(Accuracy review 1, L05-2: Same as 05-04 / 12-06 (Accurate). Severity: Low. In the findings list as F60 (fixed in `da85d9e`).)*
- src/Crateris.Core/World/GameWorld.IlwrathFight.cs:97 (AfterTheFight): selects the fallback `replier` via `_players.FirstOrDefault(p => p.Present && p != starter)` without excluding wrecked ships (`!p.Ship.Destroyed`), mirroring `GameWorld.Leave` (finding 05-09). *(Accuracy review 1, L05-3: Same as 05-09 (Not a defect). Severity: —. In the findings list's *Dropped* section.)*
- src/Crateris.Core/Session/HostSession.cs: verify whether `GuestRename`, `GuestDiscardCargo`, and `MoveRosterCrew` handlers rely solely on `GameWorld` guards (which currently omit `Meeting: null` / `StoryPaused` / `BombShipHeld` per findings 05-07 and 05-10). *(Accuracy review 1, L05-4: Same as 05-07 / 05-10 / WLD-03 (Partly accurate). Severity: Low → Info. In the findings list as F55 (fixed in `c2e8a19`).)*
