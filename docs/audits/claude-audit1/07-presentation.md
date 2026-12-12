# Presentation (src/Crateris.Presentation)

## Scope

This audit covers `src/Crateris.Presentation/`: 44 `.cs` files, 14,036 lines, not counting `obj/`. Every file was read. Callers in `game/scripts/` were followed where a finding depended on how often or how a class is called; that meant `CommView`, `CreditsView`, `EndingView`, `HyperspaceView`, `DevicesView` and the `Main.cs` comm path. UQM 0.8.0 (`../uqm-0.8.0/sc2/src/uqm`) was compared for:

- `commanim.c` (ProcessCommAnimations and its helpers)
- `comm.c` (SplitSubPages, the summary, DoResponsePhrase)
- `zoqfotc.c` (the speaker switch)
- `credits.c` (DoCreditsInput, ProcessCreditsFrame)
- `sis.c` / `shipyard.c` / `outfit.c` drawing (DrawBluePrint, DrawFlagshipStats, GetFTankCapacity)
- `encount.c` (the UninitEncounter tally)
- `galaxy.c` (MoveGalaxy, WrapStarBlock)
- the colour-fade step (XFormPLUT)

Health summary: the area is in good shape. Much of the screen logic follows UQM's code paths line for line. The biggest pieces (Credits, SlidePresentation, MineralSelling, DiscoveryReport, the starbase screens, the battle galaxy, PlanetSphere) are checked against recordings of UQM in `tests/golden`, and that holds them to the original call for call. I found no correctness bugs and no divergence from UQM beyond what `docs/differences.md` and `docs/handoff.md` already record. Screens are rebuilt fresh when reopened, or reset by key comparison, so there was no stale state. The findings are all Low:

- per-frame allocation in the comm screen, the alien window's step and the edge markers
- one record list that grows without bound while the credits wait for a key

## Findings

### PRS-01: The comm screen rebuilds its keys, layout and byte strings every frame

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: Minor: `Show` runs every physics frame (24 Hz), not every rendered frame; `Draw` is per rendered frame. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** performance
- **Confidence:** Confirmed
- **Where:**
  - `src/Crateris.Presentation/CommScreen.cs:166`, `:173` (Show)
  - `src/Crateris.Presentation/CommScreen.cs:525-566` (Draw)
  - `src/Crateris.Presentation/CommScreen.cs:595-601` (TextOf)
  - callers: `game/scripts/Main.cs:1554` and `game/scripts/CommView.cs:178-190`, `:239-252`
- **What:** `Main` calls `CommView.Show`, and so `CommScreen.Show`, on every frame the comm screen is visible. Each call builds two key strings with `string.Join` over all the talk's lines and replies, then compares them with the last keys. A story talk's lines can run to several kilobytes. `CommView._Process` also calls `QueueRedraw` every frame, so `CommScreen.Draw` runs every frame too. Draw does the following each time:
  - re-wraps the subtitle page (`CommText.Subtitle`) or the replies (`CommText.Replies`) into new lists
  - allocates a `byte[]` array for the page
  - lays out every glyph through `UqmFont.Layout`. A traced subtitle is laid out 5 times (four trace passes and the text).
  - for the bullet, the "more" marker and the feedback, `TextOf` runs `Encoding.UTF8.GetBytes` again on each draw
- **Failure scenario:** none in function. At 60 Hz this is a steady stream of short-lived allocations, a few KB to tens of KB a frame depending on talk length, on a screen that changes only on a page turn or a cursor move. That adds GC pressure during long story talks.
- **Suggested fix:**
  - Have `CommView.Show` skip the call when the snapshot's talk is unchanged. Alternatively, compare `round` together with reference equality (or counts) of `lines`/`replies` before building the joined keys.
  - Cache the `Drawing` that `Draw(cursor)` returns, keyed on (`_shownPage`, `_summaryPage`, `_talking`, `cursor`, `_top`).
  - Make the bullet's and middle dots' bytes static.

### PRS-02: The alien window's animation step allocates lists on every tick; AmbientFlags allocates on every access

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** performance
- **Confidence:** Confirmed
- **Where:**
  - `src/Crateris.Presentation/AlienAnimation.cs:414`, `:423` (Step)
  - `src/Crateris.Presentation/AlienAnimation.cs:104` (AmbientFlags)
  - AmbientFlags callers: `CommScreen.SetAmbient`/`StartAmbient`, `CommSpeakers` (ZoqFotPik `Select`), and the `CommScreen` constructor
- **What:** `Step` runs about 40 times a second while a comm screen is open. Each run allocates `new List<AlienColorFade>()` and `new List<int>()` for the fades and frames to draw, even when nothing changed, which is most steps. `AmbientFlags` is a property that runs `_ambient.Select(...).ToList()` on every read.
- **Failure scenario:** none in function. These are small, steady allocations for the whole length of every conversation.
- **Suggested fix:** reuse two member lists, cleared at the start of `Step`, or return early with shared empty results when no sequence changed. Expose the flags as an indexer (`AmbientFlag(i)`), or keep a cached array that `SetAmbientFlags` updates.

### PRS-03: Credits.Calls grows without bound while the run-through credits wait for a key

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F57 (fixed in `285b3ba`).
- **Category:** robustness
- **Confidence:** Confirmed
- **Where:** `src/Crateris.Presentation/Credits.cs:239`, `:287`, `:374-404` (the input loop), `:461`, `:494` (the per-pass "render" and "show" records)
- **What:** `Credits` records every call it makes into `Calls`. These are UQM's drawing calls, kept for the golden comparison and for `CreditsView` to follow. Played after the ending with the out-takes, `closeWhenDone` is false. So once the credits have run through, the loop in `:374-404` keeps going until the player presses a key. Each `ProcessCreditsFrame` pass appends a "show" record and a "render" record. The "render" record carries a fresh `int[][]` of the frames on screen. At rate 0 that is one pass a second. If the player scrolls with Up/Down, it is up to `FrameRate` (36) passes a second. `CreditsView` reads the list with a cursor (`_logged`) and never trims it. `SlidePresentation.Calls` has the same pattern, but a slide show ends by itself, so it is bounded.
- **Failure scenario:** the end screen is left up for hours (players often leave a finished game running). The list keeps growing, by about 2 records a second idle and up to about 70 a second while scrolling. Memory use slowly rises, and nothing is lost in function.
- **Suggested fix:** let the client run in a mode that doesn't keep records, or trims them. One way is a `Record` flag that the golden tests set. Another is for `CreditsView` to take the records with a `Drain()` that clears them.

### PRS-04: The hyperspace edge markers are rebuilt every frame with LINQ and string formatting

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** performance
- **Confidence:** Confirmed
- **Where:**
  - `src/Crateris.Presentation/EdgeMarkers.cs:91-159` (InHyperspace)
  - `src/Crateris.Presentation/EdgeMarkers.cs:170-254` (InSystem)
  - caller: `game/scripts/HyperspaceView.cs:171-172`
- **What:** `HyperspaceView._Draw` calls `EdgeMarkers.InHyperspace` on every redraw. Each call does the following:
  - builds a new target list
  - calls `Portals.Open`
  - formats an interpolated label string per ship and container, each with `Distance(...).ToString("0.0", ...)`
  - in QuasiSpace, for every target not in the viewer's space, re-projects all the QuasiSpace exits into a new `List` (`map.QuasiExits.Select(...).ToList()`, line 147) and picks the nearest with `MinBy`

  `InSystem` does the same for the system views, calling `Portals.Open` again for each QuasiSpace target (line 214).
- **Failure scenario:** none in function. With a handful of players the cost is small, but it is paid every frame, and it scales with players × exits in QuasiSpace.
- **Suggested fix:** hoist the `ways` list (and `Portals.Open` in `InSystem`) out of the per-target local functions, since they depend only on the map and `arilouCounter`. Cache the labels per (target, rounded distance), or rebuild the markers only when a new snapshot arrives.

## Notes

### Checked and sound

- **AlienAnimation / AlienWindow:** match `commanim.c` (ProcessCommAnimations, the talk/transition/ambient sequencing, blocking masks, the colour-map step before the frame step, new fades started after). `ColorFades` matches the XFormPLUT step and its slot reuse. The fixed 21-tick step is handoff.md's known pacing item and is not reported.
- **CommScreen:**
  - `Press`/`Follow` paging between players: `_applied` resets when the lines key changes.
  - `Back`/`Forward` (out-takes), and the summary's paging.
  - The empty-lines case is safe, because `CommText.Summary` always yields at least one page.
  - The story talk's Left/Right behaviour is differences.md row 77.
- **CommText:** `SplitPages` matches SplitSubPages.
- **CommSpeakers:** matches `zoqfotc.c` (SelectAlienZOQ/PIK, ZFPTalkSegue, the baseline and colours).
- **Credits / CreditsScreen / OutTakePlayer:** DoCreditsInput and ProcessCreditsFrame follow `credits.c`, and both are golden-tested. Out-take event times stay at or below the clock, so `ColorFades` never divides by zero.
- **SlidePresentation / SlideScreen / SlideContent:** golden-tested. `EndingView` makes a new `SlideScreen` and player for each show, so no index carries over between shows. `SlideScreen.Faded` clones arrays, but only the tests use it.
- **StarbaseScreens:** DrawBluePrint, GetFTankCapacity, DrawFlagshipStats (the energy formula and the `%-7.7s` field) and the weapon descriptions match UQM. In UQM the blueprint's fuel start point uses an uninitialised corner; the port uses the last crew point. That has no visible effect.
- **StarbasePicture:** the doors and the pending queue are sound. `Ask` with `_asked` null compares null and so is false, which is correct.
- **MineralSelling / DiscoveryReport / GivingScreen:** golden-tested. The text index bounds hold. A word over 40 cells would loop in the wrap, but UQM does the same and no content word is that long.
- **EncounterScreen:** the BattleWon tally matches UninitEncounter.
- **BattleScreen / BattleStatus:** `Fresh` resets the shown flags, so a reopened status panel redraws everything.
- **FleetScreens:** the flash column arithmetic agrees between Draw and Select.
- **PlanetsideScreen:** `TextColors[t.Frames >> 1]` is in range, since text is only in the snapshot while drawn and Frames ≤ 31.
- **DevicesDisplay:** `list[cursor]` can't see an empty list, because `ShipMenu.RefreshDevices` closes the menu (`Devices = null`) when the list empties and `DevicesView.Show` returns when `DeviceList` is null.
- **BattleSpace (BattleGalaxy):** matches `galaxy.c`'s MoveGalaxy, including the plane loop's VIEW_CHANGE/CmpMovePoints condition and WrapStarBlock.
- **PlanetSphere:** matches `planets/` sphere rendering (GenerateSphereMask, CreateSphereTiltMap, create_aa_points, the light map), and it is bit-checked by tests.
- **PlanetSurfaces:** its table cache is a `ConcurrentDictionary` and Earth is set up through `LazyInitializer`, so building it off the main thread is safe.
- **UqmFont:** Layout and TextRect follow font_DrawText/TextRect/_text_blt, including MAX_DELTAS and the trailing-spacing subtraction. getCharFromString's handling of malformed UTF-8 matches.
- **ScreenRaster:** the clipping, the nearest and bilinear rescales and the Bresenham line are sound. The line's off-clip difference is documented in the code.
- **UqmCanvas, Sprites / BattleSprites / PlanetsideSprites / SystemSprites:** all frames are pre-rendered at load, and lookups wrap by frame count as SetAbsFrameIndex does.
- **ScreenFade, AnyButton, TakenKeys, SmoothedMotion, OrbitScreenText, DeviceFlashes, RescueDrawing, Portals, HyperScreen, CaptainsLogScreen, EdgeMarkers.Place:** sound.
- **HyperScreen's `checked` casts:** they are only reached for objects `StarContact.InReach` of the viewer, so they cannot overflow in practice.

### Not checked or not reported

- I did not profile the frame time. The performance findings come from reading the call frequency, not from measurements.
- Some views rebuild a `UqmCanvas`, and a fonts dictionary, every frame and compare with `SequenceEqual` before repainting; `DevicesView.Show` is one. That is the same pattern as PRS-01, but it lives in `game/scripts`, outside this area.
- `BattleStatus`/`BattleScreen` drawing uses LINQ per frame. That is inherent to building the draw list, and not reported separately.
- `EncounterScreen.ShipIcons` reads `meeting.Ships[0]` for an infinite group (line 105). I didn't trace whether an infinite group with no ships can reach it; Core's meetings appear always to carry a ship.
- The co-op and network paths are handled by the session and world layers. This area only renders snapshots, and I found no concurrency in it beyond `PlanetSurfaces`, which is covered above.
