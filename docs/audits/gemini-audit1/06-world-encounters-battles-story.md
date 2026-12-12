# Gemini audit 1, slice 06-world-encounters-battles-story

Converted from Gemini's raw output (`audit_raw/06-world-encounters-battles-story.json`); the text is Gemini's, unedited and unverified. Files reviewed: 21.

## Summary

Audited all 21 files in slice 06-world-encounters-battles-story (battles, armada/fleet battles, encounters, system groups, meetings, world talks, Chmmr/Fwiffo/TalkingPet/IlwrathFight/LastBattle, snapshots, PlanetWorldState, HypnosisJourney, TalkSequence). Found 4 High, 3 Medium, 3 Low, and 1 Info issues — most notably: stale flyer handling in StepSystems + loose CanMeet that can crash StartBattle on orbit/starbase/system-exit frames; three co-op paths that crash ConversationTalk with InvalidOperationException when meeting Ilwrath during VisitStep.IlwrathFight; co-op disconnect/reconnect paths during the finale that create permanently unloadable saves in HostSave.LoadFinale; and host disconnect while a fleet ship explodes or a Pkunk Fury reincarnates leaving a ghost ship in battle and allowing dead fleet ships to be saved alive.

## Strengths

- Exceptionally faithful UQM 0.8.0 porting across TalkWorlds, Sa-Matra remnants/finale, Talking Pet hypnosis/journey, Fwiffo crew-loss sequencing, Chmmr bomb rebuild, Thraddash body count, and encounter/battle mechanics, with clear comments tracing exact C functions and co-op decisions.
- Strong defensive wire decoding in MeetingView.Decode (explicit caps, enum range validation, trailing-byte rejection) and clean value-equality implementations on BattleSnapshot, BattleShipStatus, BattleArmadaSnapshot, and EnemyFleet.
- Thoughtful co-op abstractions: per-ship HypnosisJourney with host-aboard escort undocking, Talking Pet SHIP_TO_COMPEL preservation across the last battle's pep talk pause, pause-held encounter choices and closing acknowledgements, and deterministic seeded RNG per talk/battle/system.
- Clean PlanetWorldState bounds validation and 32-node bitmask handling avoiding shift overflow.

## Findings

### 06-01: Stale flyer list in StepSystems and under-constrained CanMeet can crash StartBattle or corrupt meetings on transition frames

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: High → Medium. Corrections: Its third impact (more system frames during a story pause begun in the first) is negligible. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F04 (fixed in `50682cd`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/World/GameWorld.SystemGroups.cs`, `src/Crateris.Core/World/GameWorld.Battles.cs`, lines 49, 125-158; GameWorld.Battles.cs:224-227
- **Symbol:** `GameWorld.StepSystems, GameWorld.SystemGroups (CanMeet)`

**Evidence:**

```text
GameWorld.SystemGroups.cs:127-129 captures `flying` (players in OuterSystem/InnerSystem) before calling `StepSystem(p.Ship, _systemInput[p.Id])` at line 138. Inside `StepSystem` (GameWorld.cs:996-1025), a ship can leave the system to hyperspace (`Ip = null`, `SystemStar = null`), enter planet orbit (`Ip.Orbit != null`, `Activity.Orbit`), dock/start a `StarbaseVisit` (`Visit != null`, setting `StoryPaused = true`), start a `WorldTalk`, or start a `HypnosisJourney` (`PetsAlone`). Lines 143-155 then pass the stale `flying` list into `sg.Frame(...)` and call `MeetInSystem`. Meanwhile, `GameWorld.SystemGroups.cs:49` defines `_systemGroups.CanMeet` only as `Find(id) is { Ship.Meeting: null } p && MayMeetOrRescue(p, race)` — checking neither `p.InWorld`, `Visit == null`, `Battle == null`, `Orbit == null`, `SystemStar == d.Star`, nor `!StoryPaused`.
```

**Impact:** If a system group collides with a ship on the same frame it enters planet orbit or docks/visits Earth Starbase, `MeetInSystem` starts a meeting while the ship's `Activity` is `Orbit`, `Starbase`, or `Talk`; if the meeting becomes hostile, `StartBattle` (GameWorld.Battles.cs:224-227) throws an unhandled `InvalidOperationException`, crashing the host. If the ship left to hyperspace, `MeetInSystem` creates a system meeting (`m.Star = d.Star`) on a ship with `Ip == null`. If `VisitStarbase` triggers `StoryPaused = true` on iteration 0 of `systemFrames` (up to 2 per world frame), remaining players and iteration 1 still step during the story pause.

**Recommendation:** In `StepSystems`, stop stepping on `GameOver || StoryPaused`, filter `flyers` after `StepSystem` to players still `InWorld` with `p.Ship.SystemStar == d.Star && p.Ship.Activity is Activity.OuterSystem or Activity.InnerSystem`, and strengthen `_systemGroups.CanMeet` to require `p.InWorld && p.Ship is { Meeting: null, Visit: null, Battle: null, Destroyed: false } && p.Ship.Activity is Activity.OuterSystem or Activity.InnerSystem`.

### 06-02: Host crashes with InvalidOperationException if Ilwrath is met via starter reconnect, hyperspace spin completion, or broadcaster during IlwrathFight

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: High → Medium. Corrections: Path (2), the spin completion, can't happen, and the verification confirmed it wrongly. The pre-alliance opening refuses to start while another player holds `ILWRATH_CONVERSATION` (GameWorld.cs:1103-1106). A spinning player takes that lock at the touch (Meetings.cs:256). Touches happen in `StepHyperspace` (GameWorld.cs:941, 981), before `StepSystems`, where a dock begins the opening (:814). Once the opening has begun, its story pause stops every touch until the fight. `PROBE_ILWRATH_ENCOUNTER` is set only by the commander's talk (CommanderScript.cs:53-67). Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F05 (fixed in `1c470a6`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/World/GameWorld.Meetings.cs`, `src/Crateris.Core/World/GameWorld.WorldTalks.cs`, lines 78-79, 160, 206-214, 292-310; GameWorld.WorldTalks.cs:513
- **Symbol:** `GameWorld.TalkHolder, GameWorld.MayMeet, GameWorld.SpinIntoGroup, GameWorld.ConversationTalk, GameWorld.MeetAtWorld`

**Evidence:**

```text
`TalkRules.IsStory("ilwrath", story)` returns true whenever `PROBE_ILWRATH_ENCOUNTER != 0` (active throughout `VisitStep.IlwrathFight`, while `StoryPaused == false`). `ConversationTalk` (GameWorld.Meetings.cs:78-79) throws `InvalidOperationException` if `TalkRules.IsStory(script, Story!)` is true. Two paths in our slice bypass the story guard and crash the host: (1) `TalkHolder` (GameWorld.Meetings.cs:206-214) returns `(StoryShown ?? Visit)?.Starter.Id` when `IsStory` is true, and both `MayMeet` (`GameWorld.Meetings.cs:160`: `holder == player.Id`) and `MeetAtWorld` (`GameWorld.WorldTalks.cs:513`: `holder != player.Id`) treat the holder as allowed to start a meeting. If `Visit.Starter` disconnects from `IlwrathFight` while a teammate fights on, reconnects, and touches an Ilwrath group or orbits `ILWRATH_DEFINED` / `CHMMR_DEFINED` (with Sun Device), they pass the check and crash in `ConversationTalk`. (2) If any player enters `MeetingStep.Spin` against a hyperspace Ilwrath group just before another player triggers the Earth opening, once `StoryPaused` lifts at `VisitStep.IlwrathFight`, `SpinIntoGroup` (GameWorld.Meetings.cs:292-310) calls `BeginTalk(m)` -> `ConversationTalk` and crashes. (Cross-module: `GameWorld.Devices.cs:187-214` `MeetIlwrathByCaster` omits `TalkHolder` entirely.)
```

**Impact:** Unhandled `InvalidOperationException` crashes the host server in co-op during the Earth Starbase Ilwrath fight.

**Recommendation:** Never allow any player (including `Visit.Starter`) to start an ordinary meeting for a script whose `TalkRules.IsStory` is currently true — distinguish "held by story" from "held by player's own lock" in `MayMeet`, `MeetAtWorld`, and `MeetIlwrathByCaster` (and in `SpinIntoGroup`, check `TalkRules.IsStory` / abandon or defer the spin if the race's talk became story while spinning).

### 06-03: Co-op disconnect/reconnect during finale battles can produce permanently unloadable finale saves and trigger cavalry outside Sa-Matra's system

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: High → none (latent). Corrections: Every scenario needs the host out of the remnants or last battle, or "reconnecting", which play can't produce. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Save / Load
- **Where:** `src/Crateris.Core/World/GameWorld.LastBattle.cs`, `src/Crateris.Core/World/GameWorld.WorldTalks.cs`, lines 172-178, 199-235, 353-362; GameWorld.WorldTalks.cs:590-597
- **Symbol:** `GameWorld.LastBattleDue, GameWorld.StepLastBattle, GameWorld.AfterWorldTalk`

**Evidence:**

```text
In `GameWorld.WorldTalks.cs:590-597`, `AfterWorldTalk` calls `LastBattleDue(m)` whenever `!survivors`, without checking `m.LeftBattleEarly` or whether the host is still in flight in the Sa-Matra's system. Similarly, during `LastBattleStep.Battle` (`GameWorld.LastBattle.cs:230-233, 353-362`), if the host disconnects from the 6-remnants battle or the Last Battle while a guest keeps fighting, then reconnects and orbits a planet or leaves the Sa-Matra's system, `LastBattle` is active (`World.LastBattle?.Saved` is written to JSON by `HostSave.cs:356`), while the host's saved position is in orbit or outside the Sa-Matra's system. On load, `HostSave.LoadFinale` (`HostSave.cs:665-667`) throws `InvalidDataException("The save has a finale, but the host's flagship isn't in flight in the Sa-Matra's system.")`. Additionally, `StepLastBattle` (`GameWorld.LastBattle.cs:206-209`) starts `StartCavalry` whenever `host is { Present: true, InWorld: true }` without checking `HostFreeAtTheSaMatra(host)`, so the Yehat cavalry can fire while the host is in another system or hyperspace.
```

**Impact:** In co-op, saving after the host disconnected/reconnected from the 6-remnants or Sa-Matra battle and orbited a planet or left the system produces a save file that permanently fails to load (`InvalidDataException`). The Kohr-Ah genocide also remains frozen indefinitely while `LastBattle` waits in `ScreenDue`, and Yehat cavalry can trigger outside the Sa-Matra's system.

**Recommendation:** Either require `HostFreeAtTheSaMatra(host)` for `StartCavalry` and allow `HostSave.LoadFinale` to accept a host who left flight in the Sa-Matra's system (waiting in `CavalryDue`/`ScreenDue` until they return), or prevent the host from leaving/orbiting (or only arm `LastBattle` when the host is present in the battle/system).

### 06-04: Host disconnecting while a fleet ship explodes or Pkunk reincarnates leaks a ghost ship in battle and allows saving dead fleet ships alive

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: High → none (latent). Corrections: as 06-03. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F65 (fixed in `5f38e3e`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/World/GameWorld.Battles.cs`, `src/Crateris.Core/World/GameWorld.FleetBattles.cs`, lines 530-531, 693-713; GameWorld.FleetBattles.cs:199-213, 232-239
- **Symbol:** `GameWorld.DisconnectFromBattle, GameWorld.FleetForSave, GameWorld.SettleFleetShips, GameWorld.PlayerBattleInput`

**Evidence:**

```text
In `GameWorld.Battles.cs:697-708`, when the host disconnects while flying an armada fleet ship whose crew just reached 0 (`CrewLevel == 0`, exploding — or a Pkunk Fury reincarnating with `MassPoints == Battle.MaxShipMass + 1`), `wb.Battle.LeaveArmada(armada)` (`Battle.Armada.cs:206-209`) skips `LeaveNow(flying)` because `flying is { RaceDesc.CrewLevel: > 0 }` is false, leaving `flying` active in `wb.Battle` with `RaceDesc != null`. Immediately afterward, `DisconnectFromBattle` calls `SettleFleetShips(wb)` (which ignores `fs` because `fs.Starship.RaceDesc` is not null) and `LeaveBattle(wb, fighter, BattleExit.Disconnected, ...)`, which clears `host.Ship.Battle = null` and sets `fighter.Exit = BattleExit.Disconnected`. Meanwhile, `FleetForSave()` (`GameWorld.FleetBattles.cs:234-238`) only excludes a dying ship if `Host.Ship.Battle?.FighterOf(Host.Id)` is non-null.
```

**Impact:** Three concrete failures: (1) Saving right after host disconnect while a fleet ship explodes resurrects/duplicates the dead fleet ship because `FleetForSave()` sees `Host.Ship.Battle == null`. (2) If the host reconnects before the explosion finishes, the dead ship remains in `Fleet` (usable in shipyard or a new battle) and is later scrapped mid-use when the old battle's explosion ends. (3) If the dying fleet ship is a Pkunk Fury marked for reincarnation (`MassPoints == MaxShipMass + 1`), `NewPkunk` resurrects it with full crew and `BattleCounter[0] >= 1` inside `wb.Battle` after the host has already disconnected (`Ship.Battle == null`, `Exit == Disconnected`), leaving a live ghost Pkunk in `wb.Battle` that even receives `_battleInput[host.Id]` (`GameWorld.Battles.cs:530-531`) if the host enters another battle.

**Recommendation:** On host disconnect in `DisconnectFromBattle` / `Battle.LeaveArmada`: cancel any pending Pkunk reincarnation (treating a `CrewLevel == 0` ship as dead or leaving cleanly via `LeaveNow` if reincarnating) and immediately settle/scrap any `CrewLevel == 0` dying fleet ship from `Fleet` (or have `FleetForSave()` check all active `_battles`, and gate `PlayerBattleInput` on `fighter.Exit is null`).

### 06-05: AfterMeetingBattles lacks GameOver guard and EndBattle still awards win/salvage when flagship dies alongside surviving guests

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: "always in single-player when the flagship finishes exploding": wrong. In single play `survivors` is empty, so `won` is false (Battles.cs:806). Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F53 (fixed in `fb9304b`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/World/GameWorld.Meetings.cs`, `src/Crateris.Core/World/GameWorld.Battles.cs`, lines 780-796; GameWorld.Battles.cs:777-831
- **Symbol:** `GameWorld.AfterMeetingBattles, GameWorld.EndBattle`

**Evidence:**

```text
In `GameWorld.Battles.cs:777-831`, when the flagship dies in `EndBattle` (always in single-player when the flagship finishes exploding, or in co-op if a guest kills the last enemy on the same frame), line 783 calls `EndGame(fighter)` (`GameOver = true, Loss = GameLoss.FlagshipLost`), yet lines 805-831 still evaluate `won = survivors.Count > 0 && ...`, set `wb.Outcome = BattleOutcome.Won`, and award salvage/bounty to surviving guests. Then in `GameWorld.cs:818`, `AfterMeetingBattles()` (`GameWorld.Meetings.cs:780-796`) runs before `if (GameOver) return;` (line 821) and has no `if (GameOver) return;` check of its own (unlike `AfterTheFight` at `GameWorld.IlwrathFight.cs:89`). Thus after `GameOver` (either `FlagshipLost` or `WinTheGame`), `AfterMeetingBattles` still calls `EndMeeting(m, fought: true)` -> `CountThraddashDead`, `Encounters`/`SystemGroups` mutations, `TellMeetingEnded`, and `AfterWorldTalk` (which can invoke `MeetAtWorld` for `ZoqFotPikHome`/`PetsAlone` or place a ship in orbit).
```

**Impact:** Violates the `GameOver` stop invariant (and UQM's skipped `UninitEncounter` on flagship loss): surviving guests can be awarded battle-won salvage/notices on the frame the flagship dies, and meetings can still finalize, mutate world state, emit notices, or start follow-up world talks after `GameOver` or `WinTheGame`.

**Recommendation:** Guard `AfterMeetingBattles()` with `if (GameOver) return;` at entry, and in `EndBattle` skip `won = true` / salvage distribution once `GameOver` (flagship lost) has been triggered.

### 06-06: Saving at closing lines of device talks or Fwiffo drops meeting flags and misclassifies them via TalkWorldOf fallback

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: The velocity claim is not a defect: every loaded ship is stopped (`f.Stop()` at HostSave.cs:502, `ship.Ip.Stop()` at :513), so a zero velocity in the copy changes nothing. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F27 (fixed in `4ac0bfb`).
- **Category:** Save / Load
- **Where:** `src/Crateris.Core/World/GameWorld.Meetings.cs`, lines 580-582, 602-616, 654-671, 805, 980-1002
- **Symbol:** `GameWorld.ClosingEnd, GameWorld.ClosingEndsForSave, GameWorld.MakeClosingEnds`

**Evidence:**

```text
`ClosingEnd` (`GameWorld.Meetings.cs:580-582`) and `ClosingEndsForSave()` (`602-616`) do not preserve `PetDevice`, `CasterFlags`, `Fwiffo`, or `SunDevice`. In `MakeClosingEnds` (`654-671`), line 654 runs `var worldTalk = end.WorldTalk ?? TalkWorldOf(end.Star, end.World, end.Race);`. For device talks (`WorldTalk == null`) occurring in orbit of a `TalkWorld` — e.g. broadcaster talk with shielded Chmmr in orbit of `CHMMR_DEFINED` planet 1, Talking Pet device in orbit of Umgah ruins `TALKING_PET_DEFINED` planet 0, or broadcaster in orbit of extinct `ILWRATH_DEFINED` — `TalkWorldOf` matches a `TalkWorld` entry and misclassifies the meeting. For shielded Chmmr, it matches unleashed Chmmr (`PutAside = false`), skipping `sg.EndWorldMeeting` (`980`); for Talking Pet in orbit of Umgah ruins, it sets `PetsWorldAfter = true`, causing `AfterWorldTalk` -> `AfterPetsWorld` (which will even call `StartJourney` if the ship is hypnotized!). In addition, `KeepsVelocity(m)` (`805`) evaluates to `false` in `MakeClosingEnds`, so `ReturnToFlight` -> `StopForMeeting` zeroes velocity in the saved copy for `PetDevice`/`CasterFlags`/`Fwiffo`.
```

**Impact:** Saving while a player is at the closing lines of a device talk or Fwiffo's talk can misroute post-meeting handling (wrong `TalkWorld`, skipped `EndWorldMeeting`, unintended `AfterPetsWorld`) and silently zero ship velocity in the saved copy.

**Recommendation:** Carry `Fwiffo`, `CasterFlags`, `PetDevice`, and `SunDevice` on `ClosingEnd`, set them on the synthetic `Meeting` in `MakeClosingEnds`, and only fall back to `TalkWorldOf` when none of those device/Fwiffo flags are set (or when `end.WorldTalk` is explicitly omitted in tests).

### 06-07: AfterTheFight checks GameOver but not GameLost, allowing the Alliance story talk to start while flagship is dying or Kohr-Ah won

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: The Kohr-Ah case can't happen. While their end talk's pause is on, battles don't step (GameWorld.cs:710-739), and `StartTheEndIfDue` runs at the frame's end, after `AfterTheFight` (:820, 832). Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F28 (fixed in `b52eadc`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/World/GameWorld.IlwrathFight.cs`, lines 87-109
- **Symbol:** `GameWorld.AfterTheFight`

**Evidence:**

```text
`GameWorld.IlwrathFight.cs:89` checks `if (GameOver || Visit is not { Step: VisitStep.IlwrathFight, Fight: { Outcome: not null } fight } visit) return;` but does not check `GameLost` (`FlagshipLost || KohrAhVictorious`). If the Earth Ilwrath battle finishes with `fight.Enemy.CrewLevel == 0` while `FlagshipLost` is true (flagship exploding in another battle) or `KohrAhVictorious` is true (Kohr-Ah end talk active on `Pause` with `TakesOver == true`), line 102 calls `visit.AfterTheFight(replier)` and starts the Commander's Alliance story talk.
```

**Impact:** Violates the `GameLost` invariant (`GameWorld.Battles.cs:98`: "no visit or story pause starts") by starting a new StarbaseVisit story talk while the flagship is dying or while the Kohr-Ah victory end talk is taking over.

**Recommendation:** Change line 89 to `if (GameOver || GameLost || Visit is not ...)` so no Alliance talk starts once the game is already being lost.

### 06-08: StartCavalry and StartPepTalk do not guard against null TalkLibrary before creating a StoryPause with a script

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: Low → none. Corrections: "Loading a finale save or reaching the finale in a world without TalkLibrary" doesn't happen in play. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/World/GameWorld.LastBattle.cs`, lines 240-254, 306-328
- **Symbol:** `GameWorld.StartCavalry, GameWorld.StartPepTalk`

**Evidence:**

```text
`StartCavalry` (`GameWorld.LastBattle.cs:240-254`) and `StartPepTalk` (`306-328`) call `StartStoryPause(..., script: "rebel" / "talkpet", ...)` without checking `TalkLibrary is null`. `StoryPause`'s constructor (`StoryPause.cs:68-69`) throws `InvalidOperationException("a story pause's talk needs the talks' content")` when `script is not null && world.TalkLibrary is null`. By contrast, `StartLastBattle` (`344`) guards `BattleKit is null` and `StepBomb` (`GameWorld.Chmmr.cs:179`) guards `TalkLibrary is null`.
```

**Impact:** Loading a finale save or reaching the finale in a world without `TalkLibrary` throws an unhandled `InvalidOperationException` on `StepFrame`.

**Recommendation:** Check `if (TalkLibrary is null) return;` in `StartCavalry` and `StartPepTalk` (matching `StepBomb` and `StartLastBattle`).

### 06-09: SyncHyperspacePlayers gates InQuasiSpace check on p.Present, keeping hyperspace encounters at QuasiSpace coordinates on same-frame disconnect

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: Low → none. Corrections: "disconnects before EndOfFrame() runs". Evidence: [its row](../accuracy-review1/04-world.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/World/GameWorld.Encounters.cs`, lines 234-247
- **Symbol:** `GameWorld.SyncHyperspacePlayers`

**Evidence:**

```text
`GameWorld.Encounters.cs:241`: `if (Find(id) is not { } p || p.Present && p.Ship.InQuasiSpace) continue;`. Because `p.Ship.InQuasiSpace` is gated by `p.Present`, if a player crosses from hyperspace into QuasiSpace and disconnects before `EndOfFrame()` runs, `p.Present` is `false` while `p.Ship.InQuasiSpace` is `true`, so lines 243-246 execute using the ship's QuasiSpace coordinates `(Flight.UniverseX, Flight.UniverseY)` to keep overlapping hyperspace encounters in `e.KeptFor[id]`.
```

**Impact:** Minor state pollution: hyperspace encounters near QuasiSpace's coordinate range (~5000,5000) are erroneously marked `KeptFor` a player who crossed into QuasiSpace and disconnected on the same frame.

**Recommendation:** Change line 241 to `if (Find(id) is not { } p || p.Ship.InQuasiSpace) continue;` (since a ship in QuasiSpace never keeps hyperspace encounters whether present or away).

### 06-10: AddEncounterNear lacks an EnemyFleet.MostShips upper bound check for system encounters

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Inaccurate. Severity: Low → none. Corrections: "Using --start-encounter with > 14 ships in a system succeeds" is false. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/World/GameWorld.Meetings.cs`, lines 1071-1113
- **Symbol:** `GameWorld.AddEncounterNear`

**Evidence:**

```text
In `GameWorld.Meetings.cs:1067-1114` (`AddEncounterNear`, backing `--start-encounter`), the hyperspace branch checks `if (ships > HyperEncounter.MaxShips)` (line 1080), but the system branch (lines 1098-1113) has no upper bound check and adds `ships` entries to `GroupShips`. When that group is later fought, `StartBattle` (`GameWorld.Battles.cs:206`) throws `ArgumentException` for `fleet.Ships.Count > EnemyFleet.MostShips` (14).
```

**Impact:** Using `--start-encounter` with > 14 ships in a system succeeds on spawn and later crashes when the battle starts.

**Recommendation:** Validate `if (ships > EnemyFleet.MostShips)` in the system branch of `AddEncounterNear` with a clear `ArgumentOutOfRangeException`.

### 06-11: Per-frame heap allocations in 24 Hz battle snapshot building and system group stepping

- **Severity:** Info
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Info. Corrections: Nit: "up to 48 Hz" is the peak of 2 system frames in a world frame; the average is 30. Evidence: [its row](../accuracy-review1/04-world.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Core/World/GameWorld.Battles.cs`, `src/Crateris.Core/World/BattleSnapshot.cs`, `src/Crateris.Core/World/GameWorld.SystemGroups.cs`, lines 500, 576, 888-911; BattleSnapshot.cs:141, 187-196; GameWorld.SystemGroups.cs:88-90, 127-145
- **Symbol:** `GameWorld.BattleSnapshotOf, BattleSnapshot.SeenBy, GameWorld.StepSystems`

**Evidence:**

```text
In the 24 Hz simulation loop: `BattleSnapshotOf` (`GameWorld.Battles.cs:888-911`) allocates `present`, `followed`, `fighters`, `elements`, and a heap-allocated `sealed record BattleElementSnapshot` per drawn element every tick, and `BattleSnapshot.SeenBy` (`BattleSnapshot.cs:187-196`) allocates another filtered list per guest; `StepBattles`/`AfterBattleFrame` (`GameWorld.Battles.cs:500, 576`) allocate LINQ/ToList copies every tick; `SyncSystemPlayers` and `StepSystems` (`GameWorld.SystemGroups.cs:88-90, 127-145`) allocate an `InSystems()` dictionary, `flying`, `sg.Systems.Values.ToList()`, and per-system `flyers` lists on every system frame (up to 48 Hz).
```

**Impact:** Steady Gen0 allocation churn during active battles and system flight. Manageable at 1-4 players, but making `BattleElementSnapshot` a `readonly record struct` and avoiding avoidable `ToList()`/LINQ allocations in hot paths would reduce GC pressure.

**Recommendation:** Consider changing `BattleElementSnapshot` (and `SilhouetteMarkSnapshot`) to `readonly record struct` and replacing per-frame LINQ `.ToList()` calls in `StepBattles`, `AfterBattleFrame`, and `StepSystems` with direct loops or reused buffers if profiling shows GC pauses.

## Cross-module leads

- src/Crateris.Core/World/GameWorld.Devices.cs:187-214 (MeetIlwrathByCaster): Does not check TalkHolder(conversation) before DialogueLocks.TryTake, so any player using the Hyperwave Broadcaster on Ilwrath while VisitStep.IlwrathFight is active (PROBE_ILWRATH_ENCOUNTER != 0, StoryPaused == false) reaches ConversationTalk and crashes the host with InvalidOperationException. *(Accuracy review 1, L06-1: Same as 06-02 path (3) (Accurate). Severity: Medium. In the findings list as F05 (fixed in `1c470a6`).)*
- src/Crateris.Core/World/GameWorld.cs:813-832 (StepFrame): If StepSystems triggers a StarbaseVisit story pause (StoryPaused = true), the remainder of StepFrame (JoinBattles, FlyIntoWrecks, FlyIntoContainers, StepBattles, StepSurfaces, EndOfFrame) still executes on that frame; and AfterMeetingBattles() at line 818 runs before the if (GameOver) return; check at line 821. *(Accuracy review 1, L06-2: Partly accurate (the first part is not a defect; the second is the same as 06-05). Severity: Low. In the findings list as F53 (fixed in `fb9304b`).)*
- src/Crateris.Core/Combat/Battle.Armada.cs:189-210 (Battle.LeaveArmada): Skips LeaveNow(flying) whenever flying.RaceDesc.CrewLevel == 0, which leaves both exploding fleet ships and reincarnating Pkunk Furies (MassPoints == MaxShipMass + 1) alive/active inside the battle after the host's armada has disconnected. *(Accuracy review 1, L06-3: Same as CMB-01 / 07-01 / 06-04 (Accurate, latent). Severity: Low (latent). In the findings list as F65 (fixed in `5f38e3e`).)*
- src/Crateris.Core/World/HostSave.cs:654-669 (HostSave.LoadFinale): Strictly requires the host's flagship to be in flight (Orbit == null) inside the Sa-Matra's system whenever save.Finale is non-null, causing co-op saves written while the host moved/orbited during the finale to fail loading with InvalidDataException. *(Accuracy review 1, L06-4: Same as 06-03 (Not a defect). Severity: —. In the findings list's *Dropped* section.)*
