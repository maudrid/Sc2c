# Gemini audit 1: the game code (incomplete)

**Status:** incomplete, and only its Critical and High findings verified by the first check (`verification.md`); accuracy review 1 (2026-12-10) gives every finding a verdict, in its line. Gemini (antigravity-cli) was asked on 2026-12-08 for a full audit of the game code to be saved here; its run stopped part-way and wrote nothing to this folder. Its raw output was found in its session's scratch folder (`~/.gemini/antigravity-cli/brain/0486a86a-7373-4096-9f60-e877f75a89ab/scratch/audit_raw/*.json`, with its workflow script `run_audit.py` beside it) and converted here by Claude on 2026-12-09, with Gemini's text unedited. The code it read is the code at `8e5ee93`: its run started after that commit was pulled, and nothing under `src/` or `game/` has changed since.

**Not done by Gemini:** of its 14 slices, 11 finished. Missing are slice 11 (the comm scripts Supox to Zoq-Fot-Pik, among them the Syreen, Ur-Quan, Utwig and Talking Pet scripts), slice 13 (planetside, starbase and story) and slice 14 (content, data and the UQM helpers), and its planned cross-cutting phase and final report. Claude's audit (`docs/audits/claude-audit1/`) covers all of these areas.

**Accuracy review 1** ([its report](../accuracy-review1/README.md), 2026-12-10) re-traced all 118 findings (57 accurate, 39 partly, 5 inaccurate (03-03, 03-07, 04-07, 06-10, 09-06), 11 not defects and 6 UQM's own behaviour) and the 40 cross-module leads. Gemini's severities are inflated: of the 2 Criticals and 23 Highs only 01-03 (its unloadable-save part) and 09-01 hold as High, and none of the 43 Mediums holds as Medium. Each finding carries the review's verdict, severity and corrections in a line under its own severity, each lead a note after it, each saying where it went in the findings list ([`findings.md`](../findings.md)); `verification.md`'s five corrected verdicts carry the review's corrections too.

## Slices

| Slice | Files | Critical | High | Medium | Low | Info |
|---|---|---|---|---|---|---|
| [01 Godot client](01-godot-client.md) | 27 | 0 | 4 | 6 | 4 | 1 |
| [02 Presentation screens](02-presentation-screens.md) | 20 | 0 | 0 | 9 | 4 | 1 |
| [03 Presentation graphics, slides](03-presentation-graphics-slides.md) | 25 | 0 | 0 | 5 | 6 | 1 |
| [04 Session and net](04-session-and-net.md) | 17 | 0 | 2 | 6 | 4 | 0 |
| [05 World core and save](05-world-core-save.md) | 24 | 0 | 4 | 4 | 4 | 0 |
| [06 World encounters, battles, story](06-world-encounters-battles-story.md) | 21 | 0 | 4 | 3 | 3 | 1 |
| [07 Combat engine](07-combat-engine.md) | 18 | 0 | 2 | 4 | 5 | 0 |
| [08 Combat race ships](08-combat-race-ships.md) | 25 | 0 | 1 | 2 | 4 | 1 |
| [09 Comm engine, scripts Arilou to Ilwrath](09-comm-engine-and-scripts-1.md) | 19 | 0 | 2 | 2 | 3 | 0 |
| [10 Comm scripts Melnorme to Starbase](10-comm-scripts-2.md) | 10 | 0 | 2 | 0 | 3 | 0 |
| [12 Systems and hyperspace](12-systems-and-hyperspace.md) | 30 | 2 | 2 | 2 | 5 | 0 |
| **Total** | 236 | **2** | **23** | **43** | **45** | **5** |

## Verification of the Critical and High findings

All 25 were checked against the code by two Claude agents; each verdict's evidence is in [verification.md](verification.md). **10 hold, 10 partly hold, 5 don't.** Neither Critical holds as Critical, and no finding was rated above Medium unless Claude's audit already had it as High.

**New, not in Claude's audit, worth acting on (Medium):**

- **06-01**: a group can touch a ship in the very frame it enters orbit; UQM lets the encounter win, the port puts the ship in orbit and starts a meeting anyway. If it turns hostile, `StartBattle` throws (`GameWorld.Battles.cs:224-227`), uncaught on the host's frame: the host crashes. Rare.
- **06-02 / 09-02**: during the Earth opening's Ilwrath fight, starting an ordinary Ilwrath talk throws (`GameWorld.Meetings.cs:77-78`), uncaught, by two rare paths (the visit's starter reconnecting, the broadcaster, which never checks the talk's holder; accuracy review 1 found the third named here at first, a hyperspace spin finishing when the fight lifts the story pause, can't happen): the host's world can't step on.
- **10-01**: after the Chmmr's bomb, the Melnorme's rescue strip and ship worth read the shared module cost, 0 for landers and storage bays, though a guest's escort still buys and sells them at their starting prices: a stranded guest loses them for no credit.
- **12-01**: inherited from UQM's `NotifyOthers`, made worse by the port's save check: orbiting the Yehat homeworld again while the fleeing rebel groups are in the system sets their destination to a stale facing (0-15), which can be past the system's worlds; then a save during that talk (the autosave or quit-time save is enough) is refused on load (`HostSave.cs:814`), giving GDS-01's dead screen.

**New, Low:** 12-02 (an unchecked `short` conversion in `StarContact.Display`, reachable only from a hand-edited save), 12-03 (cosmetic, the hypnotised captain's Ur-Quan group), 05-01 (another player's portal in reach sends a ship back into QuasiSpace), 05-02 (a container's place when a guest's closing starts the hypnosis journey), 05-04's parts beyond WLD-02, 07-02 (half the Last Battle's sentinels skip their random retarget), 10-02 (a guest can hear and use up the host's "bomb installed" bulletin early), 01-04's new part (the "game is full" message can never be sent: ENet drops the extra connection first), and 04-02's extra unchecked snapshot values.

**Same defect as Claude's audit:** 01-01 (GDS-04), 01-02 (GDS-05; its OrbitView part doesn't hold), 01-03 (GDS-01, GDS-02, GDS-03), 01-04 (NET-01/GDS-07, NET-02), 04-02 (NET-05), 05-03 (WLD-01/NET-03), 05-04 (WLD-02, in part), 08-01 (CMB-02), 09-01 (COM-01).

**Don't hold:** 04-01 (the giving screen is covered by the ending screens' opaque layers and their keys are taken first), 06-03, 06-04 and 07-01 (latent: they need the host to leave its own battle, which only tests do; 06-04 and 07-01 are CMB-01; accuracy review 1 would put 07-01 as "holds, latent, Low", as `verification.md`'s note says), 12-04 (UQM's own behaviour, recorded in `differences.md` row 70).

| ID | Gemini | Gemini's title | Verdict | Proposed | Claude audit |
|---|---|---|---|---|---|
| [12-01](12-systems-and-hyperspace.md) | Critical | NotifyOthers corrupts DestLoc/OrbitPos on fleeing and already-intercepting groups, causing unloadable saves and host crashes | Partly holds | Medium | new |
| [12-02](12-systems-and-hyperspace.md) | Critical | Checked short conversion in StarContact.Display crashes the host with OverflowException when StarJustLeft is far away | Partly holds | Low | new |
| [01-01](01-godot-client.md) | High | Cross-thread Godot UI mutation during multi-package first-run downloads | Holds | Medium | GDS-04 |
| [01-02](01-godot-client.md) | High | SystemView and OrbitView cache stale planet/shield visuals across SystemStoryState changes | Partly holds | Medium | GDS-05 |
| [01-03](01-godot-client.md) | High | Missing --load overwrites default save; corrupt saves crash startup; non-atomic SaveGame throws on bare filenames | Holds | High (the unloadable-save part; the others Medium) | GDS-01 + GDS-02 + GDS-03 |
| [01-04](01-godot-client.md) | High | ENet maxClients = MaxPlayers - 1 blocks full-game refusals, version-mismatch notices, and fast reconnects | Partly holds | Medium (the slot-holding parts); Low (the new part) | NET-01/GDS-07, NET-02; the "Full never delivered" part is new |
| [04-01](04-session-and-net.md) | High | Giving screen (`Trade`) is not closed on Game Over or Victory, staying stuck over ending screens | Does not hold | — | new (not a defect) |
| [04-02](04-session-and-net.md) | High | Missing wire bounds checks in SnapshotCodec allow infinite-loop OOM and out-of-range crashes on malformed snapshots | Holds | Low | NET-05 (Gemini adds cases) |
| [05-01](05-world-core-save.md) | High | PortalDeaths resets ArilouSpaceSide when another player's portal is in reach, pulling ships back into QuasiSpace | Holds | Low | new |
| [05-02](05-world-core-save.md) | High | HostSave.ToJson round-trip through Load strips present guests' devices into containers and orders LeaveDevicesBehind before RunDayEvents | Partly holds | Low | new |
| [05-03](05-world-core-save.md) | High | Unbounded future-frame insertion in InputBuffer.Submit allows host memory exhaustion from a guest | Holds | Low | WLD-01 / NET-03 |
| [05-04](05-world-core-save.md) | High | HostSave.Load and ShipHold.Restore omit key validations, causing uncaught crashes or softlocks on malformed saves | Partly holds | Low | WLD-02 (clock, settings parts); rest new |
| [06-01](06-world-encounters-battles-story.md) | High | Stale flyer list in StepSystems and under-constrained CanMeet can crash StartBattle or corrupt meetings on transition frames | Partly holds | Medium | new |
| [06-02](06-world-encounters-battles-story.md) | High | Host crashes with InvalidOperationException if Ilwrath is met via starter reconnect, hyperspace spin completion, or broadcaster during IlwrathFight | Holds | Medium | new |
| [06-03](06-world-encounters-battles-story.md) | High | Co-op disconnect/reconnect during finale battles can produce permanently unloadable finale saves and trigger cavalry outside Sa-Matra's system | Does not hold | — (latent) | new (latent, like CMB-01) |
| [06-04](06-world-encounters-battles-story.md) | High | Host disconnecting while a fleet ship explodes or Pkunk reincarnates leaks a ghost ship in battle and allows saving dead fleet ships alive | Does not hold | — (latent; Low if kept, as CMB-01) | CMB-01 (Pkunk part); the dying-ship/FleetForSave part is a new latent note |
| [07-01](07-combat-engine.md) | High | LeaveArmada and Leave fail to remove or stop a reincarnating Pkunk, leaving a ghost ship in battle after disconnect | Does not hold | — (latent; Low if kept) | CMB-01 |
| [07-02](07-combat-engine.md) | High | PreProcess/LeaveNow Untarget clears sentinel.Target before SentinelPreprocess runs, bypassing random retargeting in co-op Last Battle | Partly holds | Low | new |
| [08-01](08-combat-race-ships.md) | High | OrzShip assumes ship.Successor is always its turret; crashes or corrupts neighbor elements if DisplayList is full or on AI frame 0 | Partly holds | Low | CMB-02 |
| [09-01](09-comm-engine-and-scripts-1.md) | High | Mid-talk disconnect or save on first Arilou homeworld visit permanently skips UMGAH_ZOMBIE_BLOBBIES (softlocking Talking Pet quest) | Holds | High | COM-01 |
| [09-02](09-comm-engine-and-scripts-1.md) | High | Unhandled host crash if opening visit starter leaves Earth Ilwrath fight and meets an Ilwrath while PROBE_ILWRATH_ENCOUNTER is 1 | Holds | Medium | new (the same defect as 06-02's path 1) |
| [10-01](10-comm-scripts-2.md) | High | Melnorme rescue strip and ship valuation price guest landers and storage bays at 0 RU after Chmmr bomb rebuild | Holds | Medium | new |
| [10-02](10-comm-scripts-2.md) | High | Guest commander talk while CHMMR_BOMB_STATE == 2 prematurely fires and consumes STARBASE_BULLETIN_19 | Holds | Low | new |
| [12-03](12-systems-and-hyperspace.md) | High | HyperEncounters.ProcessOne can vortex out or delete an encounter while a player is actively meeting it in co-op | Partly holds | Low | new |
| [12-04](12-systems-and-hyperspace.md) | High | SystemGroups.Depart fabricates an empty cached RandomGroups draw, suppressing BuildGroups for 7 days on re-entry | Does not hold | — | new (none; report 05 says GetGroupInfo/BuildGroups match UQM) |

## The Medium, Low and Info findings (not verified by the first check)

Gemini's text for each is in its slice's file. None of these was checked by the first check; accuracy review 1 gives each a verdict (its line under the finding's severity), so they needn't be treated as leads any more. Several match Claude-audit findings by title (for example the per-frame allocations, and 04-08, which is NET-04: the hello's id and name have no limits).

| ID | Gemini | Title |
|---|---|---|
| [01-05](01-godot-client.md) | Medium | Starbase rename LineEdit can softlock keyboard input and stays open across story talks and GameOver |
| [01-06](01-godot-client.md) | Medium | ReportView/SellingView KeyUp in _UnhandledInput can be swallowed by GUI; hidden ReportView keeps ticking |
| [01-07](01-godot-client.md) | Medium | Unhandled exceptions in CommView.Show, SystemView._Draw (ZoomRadius <= 0), and background surface tasks |
| [01-08](01-godot-client.md) | Medium | Hot-path Godot Image allocations are never disposed or reused across 13 views |
| [01-09](01-godot-client.md) | Medium | Lifecycle leaks and post-exit async hazards in UPnP, AddonRow/FirstRunScreen, and ContentPackage |
| [01-10](01-godot-client.md) | Medium | Redundant 60 Hz redraws, hidden OrbitView polling, and 24 Hz UI canvas churn |
| [02-01](02-presentation-screens.md) | Medium | BattleGalaxy.Move and WrapStarBlock corrupt star planes when \|Scroll\| exceeds UQM space size in scaled co-op arenas |
| [02-02](02-presentation-screens.md) | Medium | Unhandled DivideByZeroException in BattleGalaxy.Move/Moved on malformed smooth-zoom BattleCamera |
| [02-03](02-presentation-screens.md) | Medium | Infinite loop and OOM crash in CommText.LineWithinWidth and its callers when a single word >= maxWidth |
| [02-04](02-presentation-screens.md) | Medium | Unbounded mineral/bio gauge loops in LanderGauges.Draw allow OOM crash from malformed SurfaceSnapshot |
| [02-05](02-presentation-screens.md) | Medium | BattleStatus.Update skips DeltaStatistics when a ship reaches Gone/over, leaving stale crew and energy gauges after missed frames |
| [02-06](02-presentation-screens.md) | Medium | Pick screen stays painted over space window when Armada.Pick closes while b.Camera.Frame is unchanged |
| [02-07](02-presentation-screens.md) | Medium | RosterFollower/RosterDrawing leaves blank status message and stale flash when a guest's talk shrinks the host's fleet while Roster is open |
| [02-08](02-presentation-screens.md) | Medium | CommScreen._applied paging counter is not reset in Show and desynchronizes on Press-before-Follow or rejected co-op TalkPage |
| [02-09](02-presentation-screens.md) | Medium | CommScreen.Draw re-wraps subtitles and replies and recomputes TotalTicks via LINQ on every 60Hz render frame |
| [03-01](03-presentation-graphics-slides.md) | Medium | Duplicate floating edge-marker label for teammates orbiting or planetside in the same inner system view |
| [03-02](03-presentation-graphics-slides.md) | Medium | Signed modulo `%` in SetAbsFrameIndex wrappers crashes on negative frame indices |
| [03-03](03-presentation-graphics-slides.md) | Medium | ScreenFade never clears `_intro`, causing repeat FadeInScreen talks to snap from black without fading in |
| [03-04](03-presentation-graphics-slides.md) | Medium | Unbounded call logs, un-evicted slide ANI frame cache, and always-on golden SHA-256 hashing during live gameplay |
| [03-05](03-presentation-graphics-slides.md) | Medium | AlienWindow.Update drops color-fade redraws when called with `paused: true` |
| [04-03](04-session-and-net.md) | Medium | Reliable `RescueOffer` arriving before unreliable `WorldSnapshot` immediately closes the rescue screen |
| [04-04](04-session-and-net.md) | Medium | Late out-of-order snapshot in `SnapshotReceiver.Receive` clobbers newer base slot, causing a 24-frame delta blackout |
| [04-05](04-session-and-net.md) | Medium | `RescueScreen.Follow` leaves a blank, unresponsive target when another player revives the selected wreck while another wreck remains |
| [04-06](04-session-and-net.md) | Medium | Instant-victory `BattleWon` tally can be immediately cleared if a trailing `Activity.Talk` snapshot arrives after the reliable `Ended` notice |
| [04-07](04-session-and-net.md) | Medium | `_landingAsked` is not cleared when leaving orbit, risking a permanent orbit-menu lockup |
| [04-08](04-session-and-net.md) | Medium | Handshake decoding accepts empty/unbounded `PlayerId`/`Name` in `Hello` and unvalidated null/enum fields in `Welcome` |
| [05-05](05-world-core-save.md) | Medium | HostSave.CheckDevices checks device field uniqueness only per entity instead of game-wide |
| [05-06](05-world-core-save.md) | Medium | Guest opening Earth's starbase while CHMMR_BOMB_STATE == 2 burns 14 days without installing the bomb |
| [05-07](05-world-core-save.md) | Medium | MoveRosterCrew and DiscardCargo omit Meeting and BombShipHeld checks, allowing mutations during talks |
| [05-08](05-world-core-save.md) | Medium | UseDevice allows double-charging Portal Spawner fuel and mutates Ilwrath sphere tracking before lock check |
| [06-05](06-world-encounters-battles-story.md) | Medium | AfterMeetingBattles lacks GameOver guard and EndBattle still awards win/salvage when flagship dies alongside surviving guests |
| [06-06](06-world-encounters-battles-story.md) | Medium | Saving at closing lines of device talks or Fwiffo drops meeting flags and misclassifies them via TalkWorldOf fallback |
| [06-07](06-world-encounters-battles-story.md) | Medium | AfterTheFight checks GameOver but not GameLost, allowing the Alliance story talk to start while flagship is dying or Kohr-Ah won |
| [07-03](07-combat-engine.md) | Medium | Sa-Matra sentinel bounce angle and home-distance check omit AcrossSeam wrapping |
| [07-04](07-combat-engine.md) | Medium | LeaveNow fails to spawn the next standalone ship, leaks RaceDesc, and softlocks when DisplayList is full |
| [07-05](07-combat-engine.md) | Medium | Battle.Camera exposes out-of-range sentinel ZoomOut before frame 1 and BattleCamera divides by zero on ZoomOut == 0 |
| [07-06](07-combat-engine.md) | Medium | UninitShips pools Ur-Quan fighters and Orz marines into shared floating crew and distributes them to teammates |
| [08-02](08-combat-race-ships.md) | Medium | Shofixti Glory Device killing enemy Orz marines aboard a surviving co-op teammate leaves permanent ghost silhouette marks |
| [08-03](08-combat-race-ships.md) | Medium | ZoqFotPikShip.TongueCollision can underflow SpecialCounter byte on dual collisions, flooding DisplayList for ~10 seconds |
| [09-03](09-comm-engine-and-scripts-1.md) | Medium | TalkRules classifies docked guest's Starbase menu talk as a story talk while CHMMR_BOMB_STATE == 2 |
| [09-04](09-comm-engine-and-scripts-1.md) | Medium | Mid-talk disconnect or save while freeing Chmmr leaves CHMMR_EMERGING permanently set and skips ChmmrFree() |
| [12-05](12-systems-and-hyperspace.md) | Medium | Unbounded rejection-sampling loops in AddElement and NameCaptain can infinitely hang the host on malformed saves |
| [12-06](12-systems-and-hyperspace.md) | Medium | IpFlight.Restore lacks null/range/orbitability validation, risking NullReferenceException on load or client crash in OrbitMenu |
| [01-11](01-godot-client.md) | Low | AboutScreen renders behind FirstRunScreen and ContentErrorScreen when F1 is pressed |
| [01-12](01-godot-client.md) | Low | Options.Parse mishandles IPv6 addresses and lacks bounds/arity validation on CLI arguments |
| [01-13](01-godot-client.md) | Low | Fixed 1024x768 backdrop, GameOverView, and HypnosisLogView do not adapt when window is resized |
| [01-14](01-godot-client.md) | Low | Nullable compiler warnings, inconsistent RPC enum checks, unbounded _log, and throwaway RosterPanel allocation |
| [02-10](02-presentation-screens.md) | Low | Avoidable per-frame LINQ and collection allocations in the 24Hz battle frame hot path |
| [02-11](02-presentation-screens.md) | Low | EnemyStatus/MineStatus fail to re-initialize slot if a ship dies and respawns with the same (Ship, Captain) across missed frames |
| [02-12](02-presentation-screens.md) | Low | CommScreen.MakeChanges omits lower-bound (>= 0) check on ambient animation index |
| [02-13](02-presentation-screens.md) | Low | Unused local variable and redundant ShipOf lookups in BattleLooks.StatusShip |
| [03-06](03-presentation-graphics-slides.md) | Low | UqmCanvas.Clear uses `_cur.Clip` origin instead of `ClipRect` origin when `Context.Within` is set |
| [03-07](03-presentation-graphics-slides.md) | Low | UqmFont.NextChar fails to advance `pos` on invalid UTF-8 bytes `0xF8..0xFF` |
| [03-08](03-presentation-graphics-slides.md) | Low | ColorFades.Step risks integer overflow/negative blend weight and omits entry-length validation |
| [03-09](03-presentation-graphics-slides.md) | Low | Missing `zoomRadius <= 0` and star/planet index guards in EdgeMarkers and SystemSprites |
| [03-10](03-presentation-graphics-slides.md) | Low | Per-frame buffer and LINQ allocations in ScreenRaster, SlideScreen, PlanetSphere, and CreditsScreen |
| [03-11](03-presentation-graphics-slides.md) | Low | Potential divide-by-zero and FramesLeft underflow in AlienAnimation for degenerate NumFrames descriptors |
| [04-09](04-session-and-net.md) | Low | Wire codec edge cases: 10th-byte LEB128 overflow bits, unchecked `ulong` wrap in `ReadMarkers`, and unclamped `baseGroups` lookup in `WriteGroups` |
| [04-10](04-session-and-net.md) | Low | `PressMenu` and `StatusLines` route to Starbase instead of Comm during reliable-vs-unreliable commander talk transition |
| [04-11](04-session-and-net.md) | Low | Avoidable per-frame (24 Hz) allocations in snapshot broadcasting, battle encoding, and `StarEntryTracker.Observe` |
| [04-12](04-session-and-net.md) | Low | Unchecked `uint` overflow in `StartWithFuel` and orbit scans continuing after `GameOver` |
| [05-09](05-world-core-save.md) | Low | Story Replier handoff can select a wrecked ship and grant crew to a Destroyed ship |
| [05-10](05-world-core-save.md) | Low | Rename and RescuesFor omit pause guards enforced by sibling methods |
| [05-11](05-world-core-save.md) | Low | Per-frame heap allocations on the 24Hz simulation hot path |
| [05-12](05-world-core-save.md) | Low | Minor edge-case gaps in StarbaseVisit.Undo, Give, RemoveEscorts, FromLoadout, and unused PortalElement.Owner |
| [06-08](06-world-encounters-battles-story.md) | Low | StartCavalry and StartPepTalk do not guard against null TalkLibrary before creating a StoryPause with a script |
| [06-09](06-world-encounters-battles-story.md) | Low | SyncHyperspacePlayers gates InQuasiSpace check on p.Present, keeping hyperspace encounters at QuasiSpace coordinates on same-frame disconnect |
| [06-10](06-world-encounters-battles-story.md) | Low | AddEncounterNear lacks an EnemyFleet.MostShips upper bound check for system encounters |
| [07-07](07-combat-engine.md) | Low | RunningAway and Fighting misclassify the Sa-Matra because its ShipMass equals MaxShipMass * 10 |
| [07-08](07-combat-engine.md) | Low | Hot-path per-frame allocations from uncached instance delegate conversions and per-shot closures |
| [07-09](07-combat-engine.md) | Low | ShipWeapons throws NullReferenceException on SaMatraShip if TacticalIntelligence is called in LastBattle |
| [07-10](07-combat-engine.md) | Low | ModifySilhouette lacks guards against undersized or blank icon silhouettes in malformed content packages |
| [07-11](07-combat-engine.md) | Low | SilhouetteMarks._all grows unboundedly during battle despite game code only reading Shown |
| [08-04](08-combat-race-ships.md) | Low | SlylandroShip.LightningCollision can underflow WeaponCounter byte on dual hits, disabling weapon for ~10 seconds |
| [08-05](08-combat-race-ships.md) | Low | OrzShip.Aboard stores pooled Element reference without Starship identity (fragile ABA invariant) |
| [08-06](08-combat-race-ships.md) | Low | PkunkShip.InterceptPkunkDeath leaves dangling pooled Element reference in Pkunk.Phoenix |
| [08-07](08-combat-race-ships.md) | Low | Per-frame and per-projectile closure/array allocations in combat hot paths |
| [09-05](09-comm-engine-and-scripts-1.md) | Low | TalkView.AddLine ignores trackplayer no_page_break after MultiTrackQueued, inserting spurious subtitle page breaks |
| [09-06](09-comm-engine-and-scripts-1.md) | Low | Talk.SetSegue leaves _instantVictory and _defeated flags sticky when overwritten with Peace or Hostile |
| [09-07](09-comm-engine-and-scripts-1.md) | Low | Signed remainder in Talk color-map indexing and unclamped Fade/ColorMap values in TalkScreen.Encode |
| [10-03](10-comm-scripts-2.md) | Low | Melnorme DoBuy/NatureOfConversation do not recover cleanly from mid-talk co-op credit and fuel gifts |
| [10-04](10-comm-scripts-2.md) | Low | StarbaseScript.DiscussDevices lacks replier-handoff guard when answering ship has no undiscussed devices |
| [10-05](10-comm-scripts-2.md) | Low | Unchecked narrowing cast `(int)addedCredit` in MelnormeScript.DoSell can pass negative value to NPCNumber |
| [12-07](12-systems-and-hyperspace.md) | Low | EndMeeting checks d.Defined instead of d.Special for Sol's post-bomb ClearAfterBomb |
| [12-08](12-systems-and-hyperspace.md) | Low | Thread-safety race in SolarSystem.OrbitColor can return -1 when SystemCatalog is shared across threads |
| [12-09](12-systems-and-hyperspace.md) | Low | PageUp/PageDown unexpectedly closes Cargo display in ShipMenu.PressManifest |
| [12-10](12-systems-and-hyperspace.md) | Low | Second player touching the same system group on the same frame misses PassedThrough notification |
| [12-11](12-systems-and-hyperspace.md) | Low | Per-frame LINQ closure and wrapper allocations in 24 Hz / 30 Hz encounter and system group simulation loops |
| [01-15](01-godot-client.md) | Info | Oversized Main.cs god-class and duplicated raster-texture upload boilerplate across views |
| [02-14](02-presentation-screens.md) | Info | StarbaseScreens.ShowShipCrew relies implicitly on Space context font already being set to "tiny" |
| [03-12](03-presentation-graphics-slides.md) | Info | PlaybackClock and SmoothedMotion have no Reset for backward frame jumps across reconnect or save reload |
| [06-11](06-world-encounters-battles-story.md) | Info | Per-frame heap allocations in 24 Hz battle snapshot building and system group stepping |
| [08-08](08-combat-race-ships.md) | Info | IlwrathShip duplicates RaceShips.NewRaceDesc initialization and minor inaccurate comments in 3 ship files |
