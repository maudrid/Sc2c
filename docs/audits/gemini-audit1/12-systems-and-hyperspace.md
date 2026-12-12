# Gemini audit 1, slice 12-systems-and-hyperspace

Converted from Gemini's raw output (`audit_raw/12-systems-and-hyperspace.json`); the text is Gemini's, unedited and unverified. Files reviewed: 30.

## Summary

Audited all 30 files in slice 12-systems-and-hyperspace covering Hyperspace flight/fuel/contacts/encounters and Star System generation/orbits/IP flight/groups/landing/surface maps/menus. The UQM deterministic generation and flight physics ports are remarkably faithful and clean, but deep analysis uncovered two Critical bugs (save-corrupting/crashing DestLoc/OrbitPos corruption in SystemGroups.NotifyOthers and an OverflowException crash in StarContact.Display reachable in normal play via Portal Spawner), two High bugs (co-op deletion/vortex-out of active meeting encounters in HyperEncounters.ProcessOne and 7-day suppression of BuildGroups in SystemGroups.Depart), two Medium save-robustness issues (infinite-loop hangs in AddElement/NameCaptain and missing validation in IpFlight.Restore), and five Low issues across UQM fidelity, thread safety, menu input handling, co-op edge cases, and hot-path allocations.

## Strengths

- Exceptionally faithful bit-exact UQM 0.8.0 ports of deterministic generation algorithms (SysRandom, Orbits, PlanetAnalysis, PlanetReport, Surface, SurfaceMap, PlanetsideMap, SystemGenerator, SystemLayout, WorldImages), including deliberate preservation of UQM's 16-bit/32-bit wraparound and RNG call order.
- Clean, well-structured separation of core simulation logic (HyperFlight, IpFlight, OrbitMenu, ShipMenu, RosterMenu, PickShipMenu, LandingSite) from presentation and networking, with clear documentation referencing exact UQM source functions and documented co-op design decisions.
- Thoughtful co-op adaptations in SystemGroups (per-view reference player selection, multi-zoom collision rescaling via OnScreenOf/Rescale, per-race dialogue lock checks, and shared system draws with visitor tracking) and HyperEncounters (KeptFor tracking and per-player RNG streams).

## Findings

### 12-01: NotifyOthers corrupts DestLoc/OrbitPos on fleeing and already-intercepting groups, causing unloadable saves and host crashes

- **Severity:** Critical
- **Accuracy review 1 (2026-12-10):** Partly accurate; the verification is right. Severity: Critical → Medium. Corrections: Part 2 is UQM's own (harmless). The crash path is speculative. Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F06 (fixed in `e41a413`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Systems/SystemGroups.cs`, lines 1087-1124, 1387-1391, 1481-1554
- **Symbol:** `SystemGroups.NotifyOthers / FrameContext.Fly`

**Evidence:**

```text
In SystemGroups.NotifyOthers (lines 1094-1108):
1) On IpGroup.AllClear:
   if (g.DestLoc == IpGroup.InterceptPlayer) {
       g.DestLoc = g.OrbitPos;
       g.OrbitPos = (byte)UqmMath.NormalizeFacing((int)R(d, "NotifyOthers"));
   }
   A fleeing group (e.g. set by CheckYehatRebellion line 935, SaMatraReinit line 887, SendOffOwnGroup line 961, or EndMeeting line 836) has Task = Flee | IgnoreFlagship, DestLoc = 0 (same numeric value as IpGroup.InterceptPlayer), and OrbitPos holding a facing in 0..15 rather than a saved planet index. When NotifyOthers(..., AllClear) runs (e.g. a player orbits the Yehat homeworld in StartWorldMeeting or touches another Yehat group after CheckYehatRebellion), g.DestLoc is overwritten with g.OrbitPos (up to 15, exceeding system.Planets.Count <= 10).
2) On IpGroup.InterceptPlayer:
   g.OrbitPos = g.DestLoc;
   g.DestLoc = IpGroup.InterceptPlayer;
   Runs unconditionally even if g.DestLoc is already 0 (InterceptPlayer) — which occurs on DoMissions after a battle (line 667) or whenever a fleeing group re-spots a player every frame (line 1363). That clobbers the saved planet index in g.OrbitPos with 0, so a subsequent AllClear restores g.DestLoc = 0 while setting IgnoreFlagship.
```

**Impact:** 1) Permanent save corruption and host crash: saving while a fleeing group has DestLoc > Planets.Count writes an invalid destination that HostSave.RestoreSystemGroups (HostSave.cs:814) refuses with InvalidDataException, making the save unloadable. During continued flight, Fly (lines 1481-1554) sees groupLoc (0) != targetLoc (>0), so the fleeing group can never leave the system and if it transitions near the origin sets g.SysLoc = targetLoc (> Planets.Count), crashing the host on the next frame in Outer -> PlanetOuterLocation -> system.Planets[view - 1] with ArgumentOutOfRangeException.
2) Broken AI standing-down: groups whose OrbitPos was clobbered with 0 keep DestLoc == 0 after AllClear and continue steering at by.Flight.Location (Fly lines 1387-1391) even while IgnoreFlagship is set.

**Recommendation:** In NotifyOthers: (1) on AllClear, only restore g.DestLoc = g.OrbitPos when (g.Task & 3) != IpGroup.Flee (and if g.OrbitPos is out of 1..planets, clamp/skip); (2) on InterceptPlayer, only save g.OrbitPos = g.DestLoc when g.DestLoc != IpGroup.InterceptPlayer and (g.Task & 3) != IpGroup.Flee.

### 12-02: Checked short conversion in StarContact.Display crashes the host with OverflowException when StarJustLeft is far away

- **Severity:** Critical
- **Accuracy review 1 (2026-12-10):** Partly accurate; the verification is right. Severity: Critical → Low. Corrections: The Portal Spawner trigger doesn't work in play (the ship crosses its own fresh portal, which clears `StarJustLeft`). Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F60 (fixed in `da85d9e`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Hyperspace/StarContact.cs`, lines 82-92, 135-154
- **Symbol:** `StarContact.Check / StarContact.Touches / StarContact.Display`

**Evidence:**

```text
StarContact.Check (lines 82-92) tests ship.StarJustLeft with Touches(s, shapes.Stars(ship.Quasi)[s.HyperspaceFrame]) without first checking InReach(s, ux, uy). Touches computes:
  Display(Units.UniverseToLogX(s.X) + (Units.LogSpaceWidth >> 1) - (long)ship.LogX)
  Display(Units.UniverseToLogY(s.Y) + (Units.LogSpaceHeight >> 1) - (long)ship.LogY)
and StarContact.Display (line 154) uses checked((short)(logical >> Units.OneShift)).
Because MaxXLogical is 159,736 (>> 2 = 39,934) and MaxYLogical is 191,990 (>> 2 = 47,997), any star more than ~6,827 universe Y units or ~8,205 universe X units away overflows signed 16-bit short and throws OverflowException.
Normal gameplay trigger: leave Sol (1752, 1450) (sets StarJustLeft = Sol) -> activate Portal Spawner while still overlapping Sol -> GameWorld.cs:952 skips StarContact.Check while KeptFromStars(ship) is true -> fly north past Y = 8280 -> disconnect/reconnect (LeaveQuasiSpace clears ship.Portal, keeping StarJustLeft = Sol) or save/load -> next hyperspace frame calls StarContact.Check -> unhandled OverflowException.
StarContact.Touches (lines 135-151) has the same unchecked-distance / checked-short Display call.
```

**Impact:** Unhandled System.OverflowException crashes the host server in normal play (using the Portal Spawner after leaving a star and flying across the galaxy, then reconnecting or loading) and on any save file whose StarJustLeft is far from the ship.

**Recommendation:** In StarContact.Check, clear ship.StarJustLeft = null immediately if !InReach(s, ship.UniverseX, ship.UniverseY) before calling Touches (matching UQM's AddStars reach filter). In StarContact.Touches, also reject targets outside InReach (or outside short display range) before calling Display/DrawablesIntersect.

### 12-03: HyperEncounters.ProcessOne can vortex out or delete an encounter while a player is actively meeting it in co-op

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate; the verification is right. Severity: High → Low. Corrections: The suggested Radius "fix" is wrong: genpet.c:214 sets `radius = actual_strength`, as the port does (GameWorld.TalkingPet.cs:360). Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F25 (fixed in `03e0cf7`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Hyperspace/HyperEncounters.cs`, lines 349-368, 391-396
- **Symbol:** `HyperEncounters.ProcessOne`

**Evidence:**

```text
In HyperEncounters.ProcessOne (lines 349-368 and 391-396), an encounter that is currently being met by a player (e.MeetingPlayer is not null, el.Met is not null) is NOT exempted from either:
1) the sphere-exit check (lines 349-368): if ox >= reach || oy >= reach || ox^2 + oy^2 >= reach^2, it sets el.InVortex = true, e.TransitionState = -1, el.VortexOut = true and deletes the encounter ~18 frames later; or
2) the out-of-span removal check (lines 391-396): if no player currently in hyperspace has e in span and e.KeptFor has no entry in span, ProcessOne returns false and immediately removes e from List.
In co-op, when Player A's hypnosis journey ends and MeetHypnotized creates an active Ur-Quan meeting encounter (GameWorld.TalkingPet.cs:357-366: MeetingPlayer = player.Id, Radius = ActualStrength (~260 instead of ~2600), and Player A is not in KeptFor because they were not in hyperspace prior to the meeting), while Player B is flying in hyperspace, ProcessOne immediately deletes Player A's active meeting encounter (if Player B is out of span) or vortexes it out in ~18 frames (if Player B is in span, because Radius is too small).
```

**Impact:** In co-op, an encounter actively in a meeting with one player can be vortexed out or deleted from HyperEncounters.List while another player flies in hyperspace, breaking encounter visibility/passed-through notifications for other players and causing MetEncounter(m) to return null when the meeting ends.

**Recommendation:** In HyperEncounters.ProcessOne, keep encounters with e.MeetingPlayer is not null (or el.Met is not null) alive in place: skip the sphere-exit vortex-out check and do not remove them for being outside active hyperspace players' spans while a meeting is active (only update Drawn/NextX/NextY for viewers on screen). Also fix Radius in GameWorld.TalkingPet.cs:360.

### 12-04: SystemGroups.Depart fabricates an empty cached RandomGroups draw, suppressing BuildGroups for 7 days on re-entry

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** UQM's own behaviour; the verification is right. Severity: High → none. Corrections: The whole premise: the port mirrors UQM. Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Systems/SystemGroups.cs`, lines 251-262, 491-502
- **Symbol:** `SystemGroups.Depart / SystemGroups.ReadRandom`

**Evidence:**

```text
In SystemGroups.Depart (lines 251-262):
  Flush(d);
  d.Expires = today.Plus(7);
  d.RandomGroups ??= new();
When the last player leaves a system that never generated a random draw (d.RandomGroups is null) — e.g. BOMB_DEFINED before UTWIG_BOMB is taken (line 352), ZOQFOT_DEFINED during ZOQFOT_DISTRESS == 1 (line 347), ZOQ_SCOUT_DEFINED before MET_ZOQFOT == 1 (line 339), or SHOFIXTI_DEFINED before recruitment/KIA (line 320) — Depart fabricates an empty non-null d.RandomGroups = new() with a 7-day expiry.
If any player re-enters that system within 7 days after the story condition changes so InitNpcs falls through to DefaultInit with d.Defined == null (e.g. returning to ZOQFOT_DEFINED after saving the Zoq-Fot-Pik, returning to BOMB_DEFINED after taking the bomb, or returning to ZOQ_SCOUT_DEFINED after meeting the scout), ReadRandom (lines 491-502) sees d.RandomGroups != null and expires >= today, returns true with 0 groups, and skips BuildGroups entirely.
```

**Impact:** Suppresses all random system groups (including Zoq-Fot-Pik homeworld patrols after saving them from the Kohr-Ah, and post-bomb encounters at BOMB_DEFINED) for 7 game days after leaving the system.

**Recommendation:** In SystemGroups.Depart, do not fabricate an empty d.RandomGroups when d.RandomGroups is null (i.e. when the system used Defined groups or skipped BuildGroups). Only set d.Expires = today.Plus(7) when d.RandomGroups is already non-null.

### 12-05: Unbounded rejection-sampling loops in AddElement and NameCaptain can infinitely hang the host on malformed saves

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate (mechanism). Severity: Medium → Low. Corrections: None material. Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F60 (fixed in `da85d9e`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/Hyperspace/HyperEncounters.cs`, `src/Crateris.Core/Systems/SystemGroups.cs`, lines 461-470, 445-454, 770-775
- **Symbol:** `HyperEncounters.AddElement / SystemGroups.NameCaptain`

**Evidence:**

```text
Two unbounded rejection-sampling do-while loops can hang the server indefinitely on crafted/corrupt save files or edge-case inputs:
1) HyperEncounters.AddElement (HyperEncounters.cs:461-470): loops until a random point in [ux - SpanX, ux + SpanX] x [uy - SpanY, uy + SpanY] falls within e.Radius of (e.OriginX, e.OriginY). HostSave.RestoreEncounters (HostSave.cs:848) allows Ships: [] without checking that Roller is within Radius + Span of Origin, so loading such a save hangs forever on the first hyperspace frame.
2) SystemGroups.NameCaptain (SystemGroups.cs:445-454), called from StartMeeting (lines 770-775): loops until picking one of the 16 captain names (5..20) not in taken. HostSave.RestoreSystemGroups (HostSave.cs:768) allows up to 255 ships per GroupShips; a save with >=17 ships whose Captains cover all 16 values 5..20 hangs NameCaptain forever when StartMeeting runs.
```

**Impact:** A malformed or edited save file that passes HostSave validation causes a permanent infinite loop (100% CPU hang / DoS) on the host server.

**Recommendation:** Add loop termination guards/fallbacks (e.g. in AddElement, verify the roller's span box intersects the sphere or fall back to clamping/rejecting the encounter; in NameCaptain, check taken.Count >= NumCaptainsNames or check all 16 names aren't already taken) and tighten HostSave validation accordingly.

### 12-06: IpFlight.Restore lacks null/range/orbitability validation, risking NullReferenceException on load or client crash in OrbitMenu

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate (mechanism). Severity: Medium → Low. Corrections: "Crashing clients" is overstated: `new OrbitMenu` throws in the session's update (an exception each frame, logged), not a process crash. Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F60 (fixed in `da85d9e`).
- **Category:** Save / Load
- **Where:** `src/Crateris.Core/Systems/IpFlight.cs`, lines 219-259
- **Symbol:** `IpFlight.Restore`

**Evidence:**

```text
IpFlight.Restore (lines 219-259) validates Facing, ZoomRadius, InnerPlanet, OrbitPlanet, and OrbitMoon index bounds, but has three validation gaps on untrusted/corrupt save JSON:
1) Line 238 calls Velocity.FromArray(s.Velocity) without checking s.Velocity is not null, throwing NullReferenceException instead of InvalidDataException if "velocity": null is in the save.
2) Lines 239-245 cast LocationX/Y, ScreenX/Y, SunLocationX/Y, WaitIntersect, TurnCounter, ThrustCounter directly to short/ushort/byte with silent truncation instead of range checks.
3) Lines 230-233 and 255-256 only check (uint)om < system.Planets[op].NumPlanets and never check that the orbited world can actually be orbited (WorldTypes.HasPlanetData and EnterOrbit().Entered). A save with e.g. OrbitPlanet = 2, OrbitMoon = 0 in Sol (Earth's Starbase, HierarchyStarbase) or an unorbitable special world (Slylandro planet 3, Chmmr planet 1 when ChmmrUnleashed) restores into Orbit, and when the client opens OrbitMenu (PlayerSession.cs:2199 -> OrbitMenu.cs:92-93), new OrbitMenu throws ArgumentException and crashes the client.
```

**Impact:** Malformed or stale save files can throw NullReferenceException during load or restore a ship into an unorbitable world (like a starbase), crashing clients with ArgumentException upon connecting.

**Recommendation:** In IpFlight.Restore, require s.Velocity is not null, range-check the short/ushort/byte fields, and when s.OrbitPlanet is int op, require WorldTypes.HasPlanetData(world.DataIndex) and verify the world is orbitable (or refuse non-orbitable worlds with InvalidDataException).

### 12-07: EndMeeting checks d.Defined instead of d.Special for Sol's post-bomb ClearAfterBomb

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F15 (fixed in `b6b98db`).
- **Category:** UQM / Design Fidelity
- **Where:** `src/Crateris.Core/Systems/SystemGroups.cs`, lines 827-831
- **Symbol:** `SystemGroups.EndMeeting`

**Evidence:**

```text
SystemGroups.EndMeeting (lines 827-831):
  if (d.Defined == "SOL_DEFINED" && story?.Get("CHMMR_BOMB_STATE") == 3)
  {
      ClearAfterBomb(d);
      return;
  }
Once the Ur-Quan probe has delivered its message and left Sol, InitNpcs -> DefaultInit -> ReadDefined finds the probe dead and clears d.Defined = null (line 472) before running BuildGroups (which can spawn Slylandro probes in Sol). When CHMMR_BOMB_STATE == 3, EndMeeting checks d.Defined == "SOL_DEFINED" (which is now null) instead of d.Special == "SOL_DEFINED" (compare line 820: d.Special == SaMatra), so ClearAfterBomb is skipped.
```

**Impact:** After installing the Chmmr bomb (CHMMR_BOMB_STATE == 3), random groups in Sol (such as Slylandro probes) are not cleared at the end of a meeting as UQM's GenerateSol_reinitNpcs does.

**Recommendation:** Change line 827 from d.Defined == "SOL_DEFINED" to d.Special == "SOL_DEFINED".

### 12-08: Thread-safety race in SolarSystem.OrbitColor can return -1 when SystemCatalog is shared across threads

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: Low → none. Corrections: "SystemCatalog's lock supports concurrent access to a shared catalog": the lock guards only the family dictionary (SystemCatalog.cs:36,55,61). Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Systems/SystemGenerator.cs`, lines 68-74, 89-97
- **Symbol:** `SolarSystem.OrbitColor / SolarSystem.Moons`

**Evidence:**

```text
SystemCatalog explicitly uses lock (_family) (SystemCatalog.cs:36,55,61) to support concurrent multi-threaded access to a shared catalog family, but SolarSystem.OrbitColor (SystemGenerator.cs:89-97) does:
  _orbitColors ??= Enumerable.Repeat(-1, Planets.Count).ToArray();
  if (_orbitColors[planet] < 0)
      _orbitColors[planet] = PlanetAnalysis.TemperatureColorIndex(...);
  return _orbitColors[planet];
If two threads concurrently call OrbitColor on the first access, Thread 1 can allocate array A and write A[planet], Thread 2 overwrites _orbitColors with a freshly allocated -1-filled array B, and Thread 1 reads and returns _orbitColors[planet] == -1, which causes an ArgumentOutOfRangeException when used to index SystemLayout.OrbitColors. SolarSystem.Moons (lines 68-74) has a similar unsynchronized lazy array write.
```

**Impact:** Under concurrent access to a shared SystemCatalog, OrbitColor can return -1 and crash callers indexing SystemLayout.OrbitColors.

**Recommendation:** Capture _orbitColors (and _moons) in a local variable (or initialize eagerly / via Interlocked.CompareExchange) and return the computed value directly instead of re-reading the mutable field.

### 12-09: PageUp/PageDown unexpectedly closes Cargo display in ShipMenu.PressManifest

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F31 (fixed in `bb279f1`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Systems/ShipMenu.cs`, lines 162-181
- **Symbol:** `ShipMenu.PressManifest`

**Evidence:**

```text
In ShipMenu.PressManifest (lines 162-181), when CargoOpen is true:
  switch (key) {
      case MenuKey.Up: case MenuKey.Left: ...
      case MenuKey.Down: case MenuKey.Right: ...
      case MenuKey.Select: return MenuOutcome.DiscardCargo;
      default:
          CargoOpen = false;
          return MenuOutcome.Moved;
  }
Because default handles all remaining MenuKey values, pressing MenuKey.PageUp or MenuKey.PageDown closes the Cargo display instead of being ignored (MenuOutcome.None), unlike DevicesMenu, OrbitMenu, FlightMenu, RosterMenu, and PickShipMenu which only close on MenuKey.Cancel and ignore PageUp/PageDown where unsupported.
```

**Impact:** Pressing PageUp or PageDown in the Manifest Cargo display unexpectedly closes the screen.

**Recommendation:** Handle case MenuKey.Cancel: to close CargoOpen, and return MenuOutcome.None in default:.

### 12-10: Second player touching the same system group on the same frame misses PassedThrough notification

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Low → negligible. Corrections: "Silently passes through it without the notification": it's delayed one frame, not lost. Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F71 (Info, no action).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Systems/SystemGroups.cs`, lines 1707-1723, 1735-1800
- **Symbol:** `SystemGroups.FrameContext.FlagshipCollision / GroupCollision / TouchMeetings`

**Evidence:**

```text
In SystemGroups.FrameContext: when two flyers F0 and F1 touch the same group G on the exact same system frame, FlagshipCollision(F0, G) runs first and sets F0.Flags |= Collision | NonSolid, then GroupCollision(G, F0) takes the else branch (lines 1795-1799), clears F0's Collision, sets G.MetBy = F0 and Start(F0), without setting NonSolid on G. When ProcessCollisions subsequently checks F1 against G, both FlagshipCollision (line 1738) and GroupCollision (line 1782) return early on G.MetBy != F1 before calling _sg.MayMeet (which sets flyer.PassedThrough = g.Race). TouchMeetings (lines 1707-1723) only checks e.Group is { InMeeting: not null }, which is not assigned until StartMeeting runs after Frame returns.
```

**Impact:** If two co-op players touch the same system group on the exact same 30 Hz frame, the second player silently passes through it without receiving the "who is talking" PassedThrough notification on that frame.

**Recommendation:** In TouchMeetings (or when returning early on g.MetBy != flyer in FlagshipCollision/GroupCollision), treat g.MetBy is not null (when g.MetBy != flyer) the same as g.InMeeting is not null and set flyer.PassedThrough = g.Race.

### 12-11: Per-frame LINQ closure and wrapper allocations in 24 Hz / 30 Hz encounter and system group simulation loops

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low (negligible). Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Core/Systems/SystemGroups.cs`, `src/Crateris.Core/Hyperspace/HyperEncounters.cs`, lines 643-712, 1215-1242, 375-398
- **Symbol:** `SystemGroups.Frame / FrameContext.Reference / HyperEncounters.ProcessOne`

**Evidence:**

```text
In SystemGroups.Frame (30 Hz per active system, lines 643-712, 1215-1242): every tick allocates a new FrameContext, a new List<Elem>, new Elem wrappers for every flyer and group, new IntersectControl instances for flyers, and inside FrameContext.Reference(g) allocates a LINQ .Where(...) closure + iterator for every group on every frame (up to 32 groups x 30 Hz = 960+ closures/sec per system).
Similarly, HyperEncounters.ProcessOne (24 Hz, lines 375-398) invokes players.Any(p => OnScreen(...)), players.Any(p => InSpan(...)), and e.KeptFor.Values.Any(k => InSpan(...)), allocating delegate/closure/enumerator objects per encounter per frame.
```

**Impact:** Unnecessary Gen0 GC pressure during active hyperspace and interplanetary flight, especially in multi-player games with multiple active star systems and up to 32 system groups.

**Recommendation:** Replace LINQ .Where/.Any calls inside the 24 Hz / 30 Hz hot loops with plain foreach/for loops, and reuse scratch lists in SystemGroups.Frame where practical.

## Cross-module leads

- src/Crateris.Core/World/GameWorld.cs:952 (StepHyperspace): When KeptFromStars(ship) is true (the player's Portal Spawner portal is open), StarContact.Check is skipped entirely instead of still clearing StarJustLeft when the ship leaves the star's sprite. This keeps StarJustLeft stale while the ship flies across the galaxy and directly enables the StarContact.Display OverflowException crash (12-02) upon disconnect/reconnect or save/load. *(Accuracy review 1, L12-1: Inaccurate. Severity: —. In the findings list's *Dropped* section.)*
- src/Crateris.Core/World/GameWorld.TalkingPet.cs:360 (MeetHypnotized): Sets the hypnotised captain's Ur-Quan HyperEncounter Radius to (ushort)fleet.ActualStrength instead of (ushort)((fleet.ActualStrength * rules.SphereRadiusIncrement) >> 1), making its sphere radius ~10x too small and triggering the HyperEncounters.ProcessOne vortex-out/removal bug (12-03) in co-op. *(Accuracy review 1, L12-2: Inaccurate (it matches UQM). Severity: —. In the findings list's *Dropped* section.)*
- src/Crateris.Core/World/GameWorld.cs:318 (FollowSystemStory): Checks ip.System.Planets[orbit.Planet].DataIndex != now.Planets[orbit.Planet].DataIndex without checking orbit.Moon is null, unnecessarily ejecting a player orbiting Spathiwa's moon (planet 0, moon 0) when Spathiwa shields itself (SpathiShieldedSelves). *(Accuracy review 1, L12-3: Partly accurate (the mechanism is real; no present player can reach it). Severity: Info. In the findings list as F71 (Info, no action).)*
- src/Crateris.Core/World/HostSave.cs:490,768,848 (Load/RestoreSystemGroups/RestoreEncounters): Save validation allows (1) StarJustLeft pointing to a distant star (triggers 12-02 OverflowException), (2) GroupShips with up to 255 ships (triggers 12-05 infinite loop in SystemGroups.NameCaptain when >=17 ships cover all 16 captain names), and (3) HyperEncounter with empty Ships outside Origin/Radius (triggers 12-05 infinite loop in HyperEncounters.AddElement). *(Accuracy review 1, L12-4: Same as 12-02 / 12-05 (Accurate). Severity: Low. In the findings list as F60 (fixed in `da85d9e`).)*
