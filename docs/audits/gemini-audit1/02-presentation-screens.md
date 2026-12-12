# Gemini audit 1, slice 02-presentation-screens

Converted from Gemini's raw output (`audit_raw/02-presentation-screens.json`); the text is Gemini's, unedited and unverified. Files reviewed: 20.

## Summary

Audited all 20 Crateris.Presentation screen/UI controller files (~7,085 lines) and cross-checked callers in game/scripts/ and codecs/sim in Crateris.Core. The codebase is generally very clean and faithful to UQM 0.8.0, with no Critical bugs found. The audit identified 9 Medium findings (co-op scaled-arena star-plane corruption in BattleGalaxy, network-triggerable DivideByZeroException in BattleGalaxy on malformed smooth zoom, infinite-loop/OOM in CommText.LineWithinWidth on words >= maxWidth, network-triggerable OOM in LanderGauges.Draw on unbounded mineral/bio counts, stale crew/energy gauges in BattleStatus.Update after missed death frames, stale pick-screen overlay in BattleScreen.Frame when Pick closes on a held battle frame, blank/stale RosterFollower status when a guest talk shrinks the host fleet, CommScreen paging counter _applied desync on Press-before-Follow or rejected pages, and 60Hz full text re-wrapping in CommScreen.Draw), plus 4 Low and 1 Info findings, and 5 cross-module leads in Core codecs and Godot views.

## Strengths

- Remarkably faithful, pixel- and timing-accurate ports of UQM 0.8.0's complex UI systems (StarbaseScreens, BattleStatus, BattleGalaxy, DiscoveryReport, MineralSelling, DevicesDisplay, EncounterScreen, CommText/CommScreen) with careful preservation of UQM's coordinate spaces, font effects, clip contexts, and palette transitions.
- Clean separation of pure C# presentation logic in Crateris.Presentation from Godot rendering in game/scripts/, making screens deterministic and directly verifiable against UQM golden recordings.
- Thoughtful co-op adaptations (BattleView per-player camera framing, GivingScreen overflow-safe column layout and notice wrapping, CaptainsLogScreen Unicode/glyph fallback, TakenKeys/AnyButton input isolation across modal screens, StarbasePicture door-animation queueing and redraw throttling).
- Strong defensive handling of Unicode/grapheme clusters in GivingScreen.Cut/Broken, DevicesDisplay.Lines, CaptainsLogScreen.Drawable, and DiscoveryReport.CodePoints, as well as careful invariant-culture numeric formatting in OrbitScreenText and GivingScreen.

## Findings

### 02-01: BattleGalaxy.Move and WrapStarBlock corrupt star planes when |Scroll| exceeds UQM space size in scaled co-op arenas

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: Overstates how often it happens. On ordinary frames the per-frame scroll is the midpoint's movement, which is small. "At default 1.5× for non-followed players" needs both cameras' scrolls large in the same frame. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F42 (fixed in `5a28a94`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Presentation/BattleSpace.cs`, `src/Crateris.Presentation/BattleScreen.cs`, lines BattleSpace.cs:139-151,175-246; BattleScreen.cs:104-130
- **Symbol:** `BattleGalaxy.Move, BattleGalaxy.WrapStarBlock, BattleView.Follow`

**Evidence:**

```text
In `Battle.Process.cs:302-317` (`CalcView`) and `BattleView.Follow` (`BattleScreen.cs:104-111`), per-frame camera scroll `(dx, dy)` is only clamped to `OrgJumpX`/`OrgJumpY` when `shipsAlive == 1`. With 2 ships (or on respawn), `host.ScrollY` ranges up to ±(h/2) and a non-followed player's `sy` up to ±(h/2). At the default co-op `BattleArenaScale = 1.5` (12288×11520), `cam.ScrollY = (short)(host.ScrollY + sy)` (`BattleScreen.cs:129`) reaches ±11520 > plane 0's `LogSpaceHeight` (7680) and `ScrollX` reaches ±12288 > `LogSpaceWidth` (8192); at `BattleArenaScale >= 2` (up to 3×: 24576×23040), even the host's own `b.Camera` exceeds 8192×7680. In `BattleGalaxy.WrapStarBlock` (`BattleSpace.cs:183-193, 218-228`), `short offsY = (short)((LogSpaceHeight << plane) - dy)` becomes negative when `|dy| > LogSpaceHeight << plane`, causing every star to match `_y[P(i)] < dy` (or `>= offsY`), shifting every star out of `[0, 7680)` (negative or `>= 7680`) and returning early via `if (i == first/last) return` without updating `_min[plane]`. Likewise, `BattleGalaxy.Move` (`BattleSpace.cs:151`) wraps `_x[p]` by `wrapAround` only once, leaving `_x[p]` outside `[0, 8192)` when `|dx| >= 8192`.
```

**Impact:** Corrupts plane-0 star coordinates and breaks `WrapStarBlock`'s sorted-by-`y` invariant in scaled co-op battle arenas (at default 1.5× scale for non-followed co-op players, and at 2×–3× scale for all players including the host), causing stars to disappear or wrap erratically until a missed frame triggers `Place()`.

**Recommendation:** Reduce `dx` and `dy` modulo each plane's size (`LogSpaceWidth << plane` / `LogSpaceHeight << plane`) before calling `WrapStarBlock` (or fall back to `Place(cam)` whenever `|cam.ScrollX| >= LogSpaceWidth || |cam.ScrollY| >= LogSpaceHeight`), and wrap `_x[p]` with `Mod(_x[p], wrapAround)` instead of a single add/subtract.

### 02-02: Unhandled DivideByZeroException in BattleGalaxy.Move/Moved on malformed smooth-zoom BattleCamera

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: "Crashing the client process immediately" is overstated: the exception isn't in `BattleScreenView`'s catch, but Godot logs it per frame; the battle view's frame and the rest of `ShowViews` are skipped. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/BattleSpace.cs`, lines 144,159-160,163,170
- **Symbol:** `BattleGalaxy.Move, BattleGalaxy.Moved`

**Evidence:**

```text
`BattleGalaxy.Move` computes `int red = (ushort)(cam.Step ? reduction + BattleCamera.OneShift : reduction << BattleCamera.OneShift);` (`BattleSpace.cs:144`) and advances `red = (ushort)(cam.Step ? red + 1 : red << 1);` (`BattleSpace.cs:163`) per plane, then divides by `red` in `((_x[p] - dx) << BattleCamera.ZoomShift) / red` (lines 159–160) and `Moved` (line 170). Verified in `src/Crateris.Core/Net/BattleCodec.cs:243`: `ReadCamera` only validates `zoom < 0 || (step && zoom > 2)`, so `step == false` with `zoom == 0` passes decoding (`red == 0` on plane 0), and `zoom == 16384`, `8192`, or `4096` overflows `(ushort)` to `red == 0` on planes 0, 1, or 2 respectively. Verified in `game/scripts/BattleScreenView.cs:160`: `DivideByZeroException` is not caught.
```

**Impact:** A malformed or malicious battle snapshot over the network triggers an unhandled `DivideByZeroException`, crashing the client process immediately.

**Recommendation:** Clamp smooth-zoom `reduction` (or guard `red <= 0`) and avoid 16-bit `(ushort)` wrap on `red` in `BattleGalaxy.Move` / `Moved`; also tighten `BattleCodec.ReadCamera` to enforce `zoom >= 1 << BattleCamera.ZoomShift && zoom <= BattleCamera.MaxZoomOut` when `!step`.

### 02-03: Infinite loop and OOM crash in CommText.LineWithinWidth and its callers when a single word >= maxWidth

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: Inherited from UQM (`comm.c:308`: "ASSUMPTION: there are no words in the text wider than maxWidth"), which Gemini doesn't say. Its ushort example is muddled: after a failed line `charCount` is the previous line's count, not 7. A first-line overlong word in the `valign 0` paths ends at once (`maxChars` becomes 0). Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/CommText.cs`, lines 121-160,173-198,225-237,268-280,297-307,328-364
- **Symbol:** `CommText.LineWithinWidth, CommText.Subtitle, CommText.Summary, CommText.Replies, CommText.FeedbackPhrase, CommText.ReplyEnd`

**Evidence:**

```text
In `CommText.LineWithinWidth` (lines 147–152), if the very first word on a line (`wordStart == start`) has `width >= maxWidth`, it restores `charCount = oldCount`, sets `next = wordStart` (`== start`, zero progress), and returns `false`. All callers then hang or OOM: (1) `Subtitle` with `valign is 1 or 2` (lines 177–182, used by `starbas`/`comandr` width 143, `zoqfot` width 119, `yehat`/`rebel` width 149, `druuge`, `ilwrath`, `utwig`) loops `do { ++lines; eol = LineWithinWidth(...); s = next; } while (!eol);` forever; (2) `Summary` (lines 328–364) repeats `start = next` across `SummaryRows`, sets `leftOver = (sub, start)`, and loops forever allocating pages until `OutOfMemoryException`; (3) `Replies`, `FeedbackPhrase`, `ReplyEnd`, and `Subtitle` (`valign == 0`) update `maxChars = (ushort)(maxChars - charCount); if (maxChars != 0) --maxChars;`, so an overlong word on line 2+ (after an earlier line set `charCount = c`) either emits thousands of overlapping lines or enters a true infinite loop via `ushort` wraparound whenever `maxChars` never hits `c` or `c + 1` (e.g., line 1 = 5 chars, line 2 = 7 chars -> `maxChars = 65521`, step 8, stays `≡ 1 (mod 8)` forever).
```

**Impact:** Any malformed/untrusted `TalkView` containing a single word wider than `maxWidth` (as narrow as 112px for VUX or 119px for Zoq-Fot-Pik), or any non-English/custom content string with a long compound word, permanently hangs or OOM-crashes every client viewing the talk.

**Recommendation:** In `LineWithinWidth`, when `width >= maxWidth` and `wordStart == start` (the first word alone overflows `maxWidth`), force forward progress by accepting the overflowing word (setting `next = ptr` and returning `eol`) or breaking it at the largest character prefix that fits (at least 1 character).

### 02-04: Unbounded mineral/bio gauge loops in LanderGauges.Draw allow OOM crash from malformed SurfaceSnapshot

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: "Allocate up to 2 billion" is right in kind; the real effect is a hang, then OOM. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/PlanetsideScreen.cs`, lines 401-404
- **Symbol:** `LanderGauges.Draw`

**Evidence:**

```text
`LanderGauges.Draw` (`PlanetsideScreen.cs:401-404`) loops `for (int c = 0, n = cargo ? lander.MineralMass >> 1 : lander.MineralMass; c < n; ++c) Stamp(...)` and `for (int c = 0; c < lander.BioData; ++c) Stamp(...)` with no upper clamp. Verified in `src/Crateris.Core/Net/SurfaceCodec.cs:286-291`: `LanderFromNumbers` validates `Facing`, `Damage`, `CrewTaken`, `Crew`, and `TextFrames`, but does NOT validate `v[LMinerals]` or `v[LBio]`, passing arbitrary values up to `int.MaxValue` directly into `LanderSnapshot`.
```

**Impact:** A malformed `SurfaceSnapshot` with huge `LMinerals` or `LBio` passes wire decoding and causes `LanderGauges.Draw` to allocate up to 2 billion `SurfaceDraw` structs, hanging and OOM-crashing the client.

**Recommendation:** Clamp both loops in `LanderGauges.Draw` to `ShipHold.MaxScrounged` (50, the maximum visible height of the gauge bars), and validate `v[LMinerals]` (`0..ShipHold.MaxScrounged * 2`) and `v[LBio]` (`0..ShipHold.MaxScrounged`) in `SurfaceCodec.LanderFromNumbers`.

### 02-05: BattleStatus.Update skips DeltaStatistics when a ship reaches Gone/over, leaving stale crew and energy gauges after missed frames

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F43 (fixed in `abe8a19`).
- **Category:** Correctness
- **Where:** `src/Crateris.Presentation/BattleStatus.cs`, lines 186-199,209
- **Symbol:** `BattleStatus.Update`

**Evidence:**

```text
In `BattleStatus.Update` (`BattleStatus.cs:186-199`), when `state.Gone || over || (slot.Flashing && state.LifeSpan > slot.LastLife)` is true, the method catches up on missed explosion flash steps via `FlashTo(slot, y, 0)`, sets `slot.Done = true`, and returns at line 198 — skipping `DeltaStatistics(slot, y, state.Crew - slot.Crew, state.Energy - slot.Energy)` at line 209. Although lines 183–190 explicitly handle missed snapshots across the entire explosion ("all of them if none was seen"), if snapshots were missed between the ship being alive (`slot.Crew > 0`) and `over`/`Gone` (`state.Crew == 0`), the crew/energy gauges and crew count are never updated to 0.
```

**Impact:** After packet loss or frame skips spanning a ship's death, the dead ship's status slot displays a fully exploded black captain's window alongside stale non-zero crew pips, a stale non-zero crew count (for flagships/player-captain ships), and stale energy pips.

**Recommendation:** Before `FlashTo` / setting `slot.Done = true`, call `DeltaStatistics(slot, y, state.Crew - slot.Crew, state.Energy - slot.Energy)` (and `DrawMarks(slot, y, state.Marks)`) so the final crew and energy states are drawn before the slot stops updating.

### 02-06: Pick screen stays painted over space window when Armada.Pick closes while b.Camera.Frame is unchanged

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: "Indefinitely while paused" is wrong: `PickShipKey` refuses keys while `StoryPaused \|\| HostPaused` (`GameWorld.FleetBattles.cs:75`). Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F45 (fixed in `80daa01`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Presentation/BattleScreen.cs`, lines 249-256,293-310
- **Symbol:** `BattleScreen.Frame, BattleScreen.PickScreen`

**Evidence:**

```text
In `BattleScreen.Frame` (`BattleScreen.cs:249-256`), when `!Fresh && b.Camera.Frame == _frame` and `Armada` changed, `Frame` calls `PickScreen(b, viewer)` and returns an empty `new List<UqmDraw>()`. When the host confirms a ship pick in a held battle (`GameWorld.PickShipKey`, `GameWorld.FleetBattles.cs:73-84`), `fighter.Pick` becomes `null` immediately while `b.Camera.Frame` does not increment until the next 24Hz battle tick (or remains frozen if the host pauses or a story pause begins before that tick). `PickScreen` (`BattleScreen.cs:297-301`) sets `PickFlash = null` and returns without emitting any draw calls; `BattleScreenView` paints the empty lists onto `_raster`, leaving the pick screen bitmap painted over the space window.
```

**Impact:** The pick screen remains frozen over the space window (with no highlight flash) after confirming a pick until `b.Camera.Frame` advances (1–2 render frames normally, or indefinitely while paused/story-paused).

**Recommendation:** When `b.Camera.Frame == _frame` and `_armadaDrawn?.Pick is not null && b.FighterOf(viewer)?.Armada?.Pick is null`, fall through to redraw the space window (clear, stars, elements, minimap) instead of returning an empty `List<UqmDraw>()`.

### 02-07: RosterFollower/RosterDrawing leaves blank status message and stale flash when a guest's talk shrinks the host's fleet while Roster is open

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: none (the gap is acknowledged in `ShipMenu.cs:88-92`'s comment; this is its drawing side). Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F46 (fixed in `7cd66f6`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Presentation/FleetScreens.cs`, lines 223-258,428-457
- **Symbol:** `RosterFollower.Update, RosterDrawing.Open, RosterDrawing.Select, RosterDrawing.CrewMessage`

**Evidence:**

```text
In co-op, a guest's conversation can remove ships from the host's fleet while the host's Roster is open (`ShipMenu.cs:88-93, 148-156` only reopens/closes `RosterMenu` on the host's next key press). Before that key press, `RosterFollower.Update` (`FleetScreens.cs:436-452`) detects `!SameShips(fleet)`, redraws the status area via `Gauges(Undefined, Undefined, 0)` (line 445, which deliberately omits `StatusMessage`), and calls `_drawing.Open(menu)` (line 446). If `menu.Selected` / `menu.Point` now refers to a removed ship index (or `fleet.Ships.Count == 0`), `RosterDrawing.Select` (`FleetScreens.cs:236`) sets `_litIcons = null` and `CrewMessage` (`FleetScreens.cs:225`) returns early because `ShipAt(_lit)` is null — leaving `StatusMessageRect` blank, flashing no ship, and if `menu.ModifyingCrew` was true, `ModeOn()` (`FleetScreens.cs:257`) still sets `Flash = StatusMessageRect` over the blank box.
```

**Impact:** When a guest's talk removes the fleet ship under the host's Roster cursor (or removes all fleet ships), the host's Roster status panel renders a blank status message box with no lit ship (or flashes a blank box) until the host presses a key.

**Recommendation:** In `RosterFollower.Update`, treat `fleet.Ships.Count == 0` as closed (or clear `_menu`), and when `ShipAt(menu.Point)` is null, clamp to the first valid ship (or draw a non-blank status message and avoid setting `Flash`) until `ShipMenu` reopens `RosterMenu`.

### 02-08: CommScreen._applied paging counter is not reset in Show and desynchronizes on Press-before-Follow or rejected co-op TalkPage

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: The "Press after Show, before Follow" case doesn't arise: `CommView.Show` calls `_screen.Follow` right after `_screen.Show` in the same call (`CommView.cs:124-133`). The only exception is the count-down's early return, when the selling view has the keys. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F47 (fixed in `3ebcb7a`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Presentation/CommScreen.cs`, lines 173-191,356-367,482-501
- **Symbol:** `CommScreen.Show, CommScreen.Press, CommScreen.Follow`

**Evidence:**

```text
`CommScreen.Show` (`CommScreen.cs:173-191`) replaces the active lines (`_key`, `_pages`, `_summary`) without resetting `_applied` or `_followKey`. If `Press(key, out _)` (`CommScreen.cs:356-364`) is invoked after `Show` and before `Follow(newLinesKey, ...)` (`CommScreen.cs:495-501`), `_applied++` increments against the old `_followKey`; the next `Follow` sees `linesKey != _followKey`, resets `_applied = 0`, and re-applies the host's echo of the player's own `TalkPage` (e.g., double `Replay` or double `SummaryTurn`). Additionally, `Press` unconditionally increments `_applied` (line 362) even if the host rejects `PageTalk` (e.g., replier changed during a disconnect/rejoin race); subsequent `TalkPage` entries from the new replier for the same lines are then skipped by `for (; _applied < paging.Count; ++_applied)`.
```

**Impact:** Can cause duplicate local paging (double replay or skipping two summary pages) if `Press` precedes `Follow` on new lines, or skipped watcher paging updates after a co-op replier handoff race.

**Recommendation:** Reset paging tracking in `Show` when lines change, and track locally applied unconfirmed pages in a `Queue<TalkPage>` matched against host `paging` entries in `Follow` (or only apply unconfirmed entries when matching) rather than relying on a bare integer count `_applied`.

### 02-09: CommScreen.Draw re-wraps subtitles and replies and recomputes TotalTicks via LINQ on every 60Hz render frame

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: Duplicate of PRS-01; "60 Hz" means the render rate. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Presentation/CommScreen.cs`, `src/Crateris.Presentation/CommText.cs`, lines CommScreen.cs:220,504-513,525-566
- **Symbol:** `CommScreen.Draw, CommScreen.SliderOffset, CommScreen.TotalTicks`

**Evidence:**

```text
`CommView._Process` (`game/scripts/CommView.cs:189`) calls `QueueRedraw()` every 60Hz frame, invoking `CommScreen.Draw(_cursor)` and `CommScreen.SliderOffset` 60 times/second. `CommScreen.Draw` (`CommScreen.cs:525-566`) unconditionally re-executes `CommText.Subtitle` (which wraps the entire page word-by-word via `UqmFont.TextRect`, twice when `valign is 1 or 2`), `CommText.Replies` (re-wrapping every reply), or `CommText.FeedbackPhrase`, allocating fresh `List<CommTextDraw>` and arrays every frame even when nothing changed. `CommScreen.TotalTicks` (`CommScreen.cs:220`) also runs LINQ `_pages.Sum(p => p.Ticks)` on every `SliderOffset` call (`CommScreen.cs:508`).
```

**Impact:** Avoidable per-frame CPU overhead and GC allocations at 60Hz throughout every conversation.

**Recommendation:** Cache `_totalTicks` in `CommScreen.Show` when `_pages` is built, and cache `CommScreen.Draw`'s `Drawing` result until `_key`, `_repliesKey`, `_shownPage`, `_talking`, `_summary`/`_summaryPage`, `TextPlace`, `cursor`, or `_top` changes.

### 02-10: Avoidable per-frame LINQ and collection allocations in the 24Hz battle frame hot path

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Presentation/BattleScreen.cs`, `src/Crateris.Presentation/BattleSpace.cs`, lines BattleScreen.cs:83,274-277; BattleSpace.cs:113-114,249,275-277
- **Symbol:** `BattleScreen.Frame, BattleView.Follow, BattleGalaxy.Prims, BattleSpace.SizeOf`

**Evidence:**

```text
In the 24Hz battle render path: `BattleGalaxy.Prims` (`BattleSpace.cs:249`) uses `Enumerable.Range(0, NumStars).Reverse().Select(Prim)`, allocating a 180-element array inside `Reverse()` plus iterator objects every frame; `BattleScreen.Frame` (`BattleScreen.cs:274-277`) chains `.Concat(...Select(...)).Select(...)` into an unsized `new List<UqmDraw>` (resizing multiple times for 180 stars + up to 300 elements); `BattleSpace.SizeOf` (`BattleSpace.cs:275-277`) allocates two strings per element per frame when zoomed out; `BattleView.Follow` (`BattleScreen.cs:83`) allocates `new List<(int X, int Y)>()` every frame for at most 2 ships; `BattleGalaxy.Move` (`BattleSpace.cs:113-114`) allocates two 2-element arrays on zoom changes.
```

**Impact:** Unnecessary per-frame heap allocations and GC pressure at 24Hz during co-op battles with up to 300 elements.

**Recommendation:** Pre-size `drawn`, loop `for (int i = NumStars - 1; i >= 0; --i)` directly instead of `Enumerable.Range().Reverse()`, replace `ships` list with 2 local coordinates + count, and cache or avoid substring allocations in `BattleSpace.SizeOf`.

### 02-11: EnemyStatus/MineStatus fail to re-initialize slot if a ship dies and respawns with the same (Ship, Captain) across missed frames

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Low. Corrections: The Pkunk half is wrong. A reborn Pkunk keeps its `Starship` (`PkunkShip.NewPkunk`), and mark ordinals are per `Starship` and never reset (`Starship.cs:250-289`), so its new marks aren't dropped; only its old marks stay drawn. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F44 (fixed in `cb2cd9b`).
- **Category:** Correctness
- **Where:** `src/Crateris.Presentation/BattleScreen.cs`, lines 330-336,355-360
- **Symbol:** `BattleScreen.EnemyStatus, BattleScreen.MineStatus`

**Evidence:**

```text
`BattleScreen.EnemyStatus` (`BattleScreen.cs:334-335`) computes `bool fresh = !_enemyShown || _enemyShownAs != (b.Enemy.Ship, b.Enemy.Captain) || _enemyCrewSeen == 0 && b.Enemy.Crew > 0 && !b.Enemy.Gone;` (and identically in `MineStatus`, lines 358–359). Although the comment on lines 332–333 claims to handle "a Pkunk reborn... whether its status stopped or frames missed through its death and rebirth left it running", if snapshots are missed across both the death (`Crew == 0`/`Gone`) and rebirth, `_enemyCrewSeen` stays `> 0` and `(Ship, Captain)` is unchanged, so `fresh` is `false`. `BattleStatus.Update` then continues using the stale `Slot` whose `LastMark` ordinal may be higher than the reborn ship's new silhouette marks (starting at ordinal 0), causing `BattleStatus.FirstNew` to drop new marks and leaving old marks un-erased.
```

**Impact:** If ~1.5s+ of snapshots are missed spanning a Pkunk's death and rebirth (or two consecutive enemy ships rolling the same captain), the status slot is not re-initialized and new silhouette marks (Orz marines, VUX limpets) can be silently dropped.

**Recommendation:** Also treat a slot as fresh when `Marks` contains an ordinal lower than the slot's `LastMark`, or carry a per-spawn counter in `BattleShipStatus`.

### 02-12: CommScreen.MakeChanges omits lower-bound (>= 0) check on ambient animation index

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low → Info. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F71 (Info, no action).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/CommScreen.cs`, lines 336-341
- **Symbol:** `CommScreen.MakeChanges`

**Evidence:**

```text
In `CommScreen.MakeChanges` (`CommScreen.cs:336, 339`), the guards `when c.Value < _ambientOff.Length` omit `c.Value >= 0`. While `TalkScreen.Decode` prevents negative values over the network, any in-process caller constructing a `ScreenChange` with negative `Value` triggers an `IndexOutOfRangeException` in `SetAmbient` / `StartAmbient`.
```

**Impact:** Minor defensive bounds-check gap for in-process callers (not remotely triggerable due to `TalkScreen.Decode` validation).

**Recommendation:** Change both guards to `when c.Value >= 0 && c.Value < _ambientOff.Length` (and mirror in `TalkScreen.AfterChanges`).

### 02-13: Unused local variable and redundant ShipOf lookups in BattleLooks.StatusShip

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low → Info. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F70 (Info, no action).
- **Category:** Architecture / Maintainability
- **Where:** `src/Crateris.Presentation/FleetScreens.cs`, lines 496-505
- **Symbol:** `BattleLooks.StatusShip`

**Evidence:**

```text
In `BattleLooks.StatusShip` (`FleetScreens.cs:500`), `var ship = ShipOf(player);` is computed and never used, while lines 503–504 call `ShipName(player!)` and `CaptainName(player!)`, each of which performs another linear `FirstOrDefault` search in `ShipOf(player)`.
```

**Impact:** Minor dead code and redundant snapshot lookups whenever a player's ship status panel initializes.

**Recommendation:** Remove the unused `ship` local or pass it directly to `ShipNames.Ship` / `ShipNames.Captain`.

### 02-14: StarbaseScreens.ShowShipCrew relies implicitly on Space context font already being set to "tiny"

- **Severity:** Info
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Info. Corrections: none (but it mirrors UQM, which also relies on the context's font set by `DoShipyard`). Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F70 (Info, no action).
- **Category:** Architecture / Maintainability
- **Where:** `src/Crateris.Presentation/StarbaseScreens.cs`, lines 355-369,586
- **Symbol:** `StarbaseScreens.ShowShipCrew`

**Evidence:**

```text
`StarbaseScreens.ShowShipCrew` (`StarbaseScreens.cs:355-369`) draws text via `_c.Text(x, y, TextAlign.Center, text)` without setting `_c.SetFont("tiny")`. It relies implicitly on `OpenShipyard()` (`StarbaseScreens.cs:586`) having previously left `_c.Space.Font == "tiny"` and on no other shipyard operation clobbering `_c.Space.Font`. If `Apply(ShipCrew)` or `DoorsFrame` is invoked before `OpenShipyard()` (or after any future operation changing `_c.Space.Font`), `_c.Text` records `Font: ""`, causing `ScreenRaster` to throw `KeyNotFoundException`.
```

**Impact:** Fragile implicit font-state coupling across `StarbaseScreens` methods.

**Recommendation:** Set (and optionally restore) `_c.SetFont("tiny")` explicitly inside `ShowShipCrew`.

## Cross-module leads

- src/Crateris.Core/Net/BattleCodec.cs (ReadCamera, line 243): only checks `zoom < 0 || (step && zoom > 2)`, allowing `step == false` with `zoom == 0` or `(ushort)`-overflowing values (4096, 8192, 16384), which trigger an unhandled `DivideByZeroException` in `BattleGalaxy.Move` (and `game/scripts/BattleScreenView.cs:160` does not catch `DivideByZeroException`). Also audit `BattleCamera.Display` for `ZoomOut == 0`. *(Accuracy review 1, L02-1: Same as 02-02 (Accurate). Severity: Low. In the findings list as F59 (fixed in `94fe4d2`).)*
- src/Crateris.Core/Net/SurfaceCodec.cs (LanderFromNumbers, lines 286-291): does not validate bounds on `v[LMinerals]` or `v[LBio]`, allowing values up to `int.MaxValue` that cause unbounded loop / OOM in `LanderGauges.Draw` (`PlanetsideScreen.cs:401-404`). *(Accuracy review 1, L02-2: Same as 02-04 (Accurate). Severity: Low. In the findings list as F59 (fixed in `94fe4d2`).)*
- src/Crateris.Core/Comm/TalkScreen.cs (AfterChanges, lines 248-249): checks `c.Value < ambient.Length` without checking `c.Value >= 0` (same defensive gap as `CommScreen.MakeChanges`). *(Accuracy review 1, L02-3: Accurate (defensive only; the same pattern as 02-12). Severity: Info. In the findings list as F71 (Info, no action).)*
- game/scripts/CommView.cs (Show, lines 119-126): when `linesFrom < 0` during `MineralSelling`, `Show` returns early before updating `_watching`, `_talk`, `_round`, `_lines`, `_linesKey`, or calling `_screen.Follow(...)`. Also `CommView._Process` (line 189) calls `QueueRedraw()` unconditionally every 60Hz frame, amplifying `CommScreen.Draw` per-frame wrapping cost. *(Accuracy review 1, L02-4: Partly accurate (the early return is not a defect; the redraw is the same as PRS-01 / 02-09). Severity: Low. In the findings list as F71 (Info, no action).)*
- game/scripts/StarbaseScreenView.cs (UseContent, lines 76-87): does not clear `_loaded` or `_frames` caches when `UseContent` is called again (unlike `DevicesView.cs:51-52`). Also multiple Godot view scripts (`BattleScreenView`, `CommView`, `ReportView`, `SellingView`, `StarbaseScreenView`, `RosterPanel`) allocate a new `Godot.Image` on every texture update without disposing it. *(Accuracy review 1, L02-5: Partly accurate (the cache part is latent; the Image part is the same as 01-08). Severity: Low. In the findings list as F58 (done in `5e323a2`).)*
