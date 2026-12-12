# Gemini audit 1, slice 03-presentation-graphics-slides

Converted from Gemini's raw output (`audit_raw/03-presentation-graphics-slides.json`); the text is Gemini's, unedited and unverified. Files reviewed: 25.

## Summary

Audited all 25 files in Crateris.Presentation covering raster/canvas/font/sprite rendering, planet spheres/surfaces, alien animations, screen/color fades, edge markers, smoothed motion, slides, credits, and out-takes. Overall code quality and UQM 0.8.0 fidelity are very high, with clean headless separation from Godot. The audit uncovered 5 Medium, 6 Low, and 1 Info findings: a co-op UI bug in EdgeMarkers.InSystem drawing duplicate floating labels for teammates orbiting/planetside in the same inner system view; signed-modulo `%` crashes on negative frame indices across sprite/canvas SetAbsFrameIndex wrappers (reachable from unvalidated snapshot facings); stale `_intro` state in ScreenFade breaking repeat FadeInScreen talks (e.g., second Talking Pet hypnosis); unbounded call logging, un-evicted ANI frame caching, and always-on golden SHA-256 hashing in Credits/SlideContent/SlidePresentation; dropped color-fade updates in AlienWindow.Update(paused: true); plus smaller correctness, robustness, and allocation issues in UqmCanvas.Clear, UqmFont.NextChar, ColorFades, EdgeMarkers/SystemSprites, ScreenRaster/SlideScreen/PlanetSphere, AlienAnimation, and PlaybackClock.

## Strengths

- Exceptional UQM 0.8.0 bit-for-bit fidelity in PlanetSphere (diffuse/AA/tilt/shield halo math verified mathematically safe against out-of-bounds indices), PlanetSurfaces, ScreenRaster (bilinear/nearest scaling, btable blending, Bresenham lines), SlidePresentation/SlideRotation, Credits, and UqmFont, backed by golden UQM recordings.
- Clean one-way assembly boundary (Crateris.Presentation depends only on Crateris.Core, zero Godot dependency), making the entire presentation layer headless-testable and deterministic.
- Thread-safe surface/sphere generation in PlanetSurfaces (ConcurrentDictionary + LazyInitializer, backed by ContentPackage's locked zip reads) and clean viewport-strip rendering for arbitrarily tall CreditsScreen frames.
- Thoughtful co-op presentation abstractions in EdgeMarkers (hyperspace, QuasiSpace portals/vortices, outer/inner system views), ScreenFade (story pauses + per-player Talking Pet journeys), and SmoothedMotion/PlaybackClock (bridging 24 Hz world frames and 30 Hz IP frames).

## Findings

### 03-01: Duplicate floating edge-marker label for teammates orbiting or planetside in the same inner system view

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: "Stale pre-orbit position" is imprecise: it's the ship's location as it entered orbit, beside the world. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F48 (fixed in `9c7cca8`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Presentation/EdgeMarkers.cs`, lines 181-184, 226-232
- **Symbol:** `EdgeMarkers.InSystem`

**Evidence:**

```text
In EdgeMarkers.InSystem (lines 181-184), ships in the same system get `drawnInView: s.Entry is null && s.Activity is Activity.OuterSystem or Activity.InnerSystem or Activity.Battle` and `drawnAtWorld: innerPlanet is null && s.Activity is Activity.Orbit or Activity.Planetside`. In `Here(...)` (lines 228-232), when the viewer is in the same planet's inner view (`planet == innerPlanet`), it returns `new(kind, name, at.X, at.Y, drawnInView)` using `s.IpX, s.IpY`. However, `SystemView._Draw` (game/scripts/SystemView.cs:262, 277-281) already renders world markers (`Markers(...)`) for every ship in `Activity.Orbit` or `Activity.Planetside` in both the outer view and the inner view. Because `drawnInView` excludes `Orbit` and `Planetside`, `EdgeMarkers.InSystem` sets `Drawn = false` for teammates orbiting or planetside in the viewer's inner view.
```

**Impact:** When a player flies inside a planet's inner system view while a co-op teammate is orbiting or landed on that planet or one of its moons, the teammate is drawn twice: once as the world orbit marker on the planet/moon and again as a floating edge-marker label at the ship's stale pre-orbit `IpX, IpY` position.

**Recommendation:** Include `Activity.Orbit or Activity.Planetside` in `drawnInView` when `innerPlanet is not null` (or check `s.OrbitPlanet == innerPlanet`), matching the outer view's `drawnAtWorld` suppression and `SystemView`'s inner-view orbit markers.

### 03-02: Signed modulo `%` in SetAbsFrameIndex wrappers crashes on negative frame indices

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: "Crashing the client renderer" is overstated: `BattleSprites`' `IndexOutOfRange` is caught by `BattleScreenView.cs:160`, and the others are logged by Godot. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/Sprites.cs`, `src/Crateris.Presentation/BattleSprites.cs`, `src/Crateris.Presentation/PlanetsideSprites.cs`, `src/Crateris.Presentation/UqmCanvas.cs`, lines Sprites.cs:126,131,286,294,302; BattleSprites.cs:56; PlanetsideSprites.cs:63; UqmCanvas.cs:193
- **Symbol:** `SpriteSheet.Frame / SpriteSheet.Render / SpaceSprites.Image / SpaceSprites.Hyper / SpaceSprites.Quasi / BattleSprites.Image / PlanetsideSprites.Image / UqmCanvas.Frame`

**Evidence:**

```text
All sprite-sheet and canvas frame lookups wrap frame indices with C#'s signed remainder operator `%`: `Sprites.cs:126` (`_frames[index % _frames.Count]`), `Sprites.cs:131`, `Sprites.cs:286` (`frame % count`), `Sprites.cs:294`, `Sprites.cs:302`, `BattleSprites.cs:56` (`images[frame % images.Length]`), `PlanetsideSprites.cs:63` (`frame % _counts[sheet]`), and `UqmCanvas.cs:193` (`index % _frameCount(sheet)`). Unlike UQM's unsigned `COUNT` in `SetAbsFrameIndex` (or `SlidePresentation.AniStamp:835` which uses `(ushort)index % p.AniFrames`, and `PlanetSphere.Offset:99`), C#'s `%` returns a negative value when `frame < 0`. Callers such as `HyperspaceView.cs:138` (`space.Space(quasi, true, ship.Facing)`) and `SystemView.cs:330` (`Sprites.Sprites.Image(SystemSheet.Flagship, s.IpFacing)`) pass `Facing`/`IpFacing` directly from network snapshots decoded without bounds checks in `SnapshotCodec.cs:462, 465`.
```

**Impact:** Any negative frame index (including a malformed/unvalidated negative `Facing` or `IpFacing` in a snapshot) throws `IndexOutOfRangeException` or `KeyNotFoundException`, crashing the client renderer.

**Recommendation:** Wrap frame indices with non-negative modulo `((frame % count) + count) % count` (or `(int)((uint)frame % (uint)count)` / `(ushort)frame % count` to match UQM's `COUNT` `SetAbsFrameIndex`), and validate `Facing`/`IpFacing` in `SnapshotCodec`.

### 03-03: ScreenFade never clears `_intro`, causing repeat FadeInScreen talks to snap from black without fading in

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Inaccurate. Severity: Medium → not a defect. Corrections: The scenario can't occur. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Correctness
- **Where:** `src/Crateris.Presentation/ScreenFade.cs`, lines 48, 79-99
- **Symbol:** `ScreenFade.Follow`

**Evidence:**

```text
`ScreenFade.Follow` (lines 79-89) deduplicates a talk's `CommIntroMode.FadeInScreen` fade-in using `_intro = talk.Script + "\u0001" + talk.LinesKey`, but `_intro` is never reset when the talk ends (`!talkShown`) or when a different talk/no talk is shown. `Main.cs:94` holds a single `ScreenFade` instance (`private readonly ScreenFade _fade = new();`) for the entire session. If the same `FadeInScreen` intro occurs a second time in the same session (for example, a player hypnotised by the Talking Pet a second time arriving at the Ur-Quan hypnosis talk, which has the same `Script` and `LinesKey`), `key != _intro` at line 83 is false, `journeyOver && !talkShown` at line 90 is false, and line 98 (`if (_to > 0) (_from, _to, _length) = (0, 0, 0);`) snaps the screen straight from black to full brightness.
```

**Impact:** Repeat occurrences of a `FadeInScreen` talk (such as a second Talking Pet hypnosis journey to the Ur-Quan) skip the 5-second fade-in from black and abruptly snap the screen to full brightness.

**Recommendation:** Clear `_intro = null` whenever `!talkShown` or `talk?.Screen?.Intro is not { Mode: CommIntroMode.FadeInScreen }`.

### 03-04: Unbounded call logs, un-evicted slide ANI frame cache, and always-on golden SHA-256 hashing during live gameplay

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: (2)'s size is wrong. victory2.ani's 239 frames are mostly small delta images (all 239 decoded RGBA ≈ 1.8 MB, from the content's PNG headers), not "~73 MB" of full-screen frames. The intro has 7 full 320×200 frames (about 1.8 MB), not "tens of megabytes". Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F57 (fixed in `285b3ba`).
- **Category:** Resource / Memory
- **Where:** `src/Crateris.Presentation/Credits.cs`, `src/Crateris.Presentation/SlideContent.cs`, `src/Crateris.Presentation/SlidePresentation.cs`, lines Credits.cs:239,287,461-463,494; SlideContent.cs:39,70-79; SlidePresentation.cs:148,884-885,906-907,915,1162-1168
- **Symbol:** `Credits.Calls / SlideContent.AniFrame / SlidePresentation.Calls / SlideRotation.RgbSha`

**Evidence:**

```text
Three presentation classes accumulate unbounded per-frame or per-slide objects during live playback rather than only in test harnesses: (1) `Credits.Calls` (`Credits.cs:239, 287, 461-463, 494`) appends `show` and `render` records (each allocating `object?[]` and `int[][]`) at up to 36 Hz while scrolling and at 1 Hz indefinitely after the credits finish scrolling while waiting for an exit key, even though `CreditsView.Follow` only checks `playmusic` and `over`. (2) `SlideContent._frames` (`SlideContent.cs:39, 70-79`) caches every decoded ANI frame's RGBA `SpriteImage` permanently across `CALL`ed sub-shows (e.g., 239+ full-screen RGBA frames in the ending's second show alone, ~73 MB) with no eviction when a sub-show ends. (3) `SlidePresentation.Calls` (`SlidePresentation.cs:148, 884-885, 906-907, 915`) keeps every `SlideCall`—including strong references to every rotated `SpriteImage` (`Picture = s.Image`)—for the entire presentation and computes SHA-256 over freshly allocated RGB copies (`SlideRotation.RgbSha`) on every rotation and SIS build even in live gameplay where hashes are unused.
```

**Impact:** High peak memory usage during the ending slide show and credits, unbounded memory growth if a player lingers on the finished credits screen, unnecessary SHA-256/RGB-copy work during slide rotations, and (paired with `EndingView.Stop` retaining `_player`) tens of megabytes of intro frames retained for the entire game session.

**Recommendation:** Make golden-test call recording (and `SlideRotation.RgbSha` hashing) opt-in via a constructor flag (off in live gameplay, on in golden tests), or trim consumed calls; evict `SlideContent._frames` when a `ShowPresentationFile` sub-show finishes (matching UQM's `DestroyDrawable`).

### 03-05: AlienWindow.Update drops color-fade redraws when called with `paused: true`

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Info. Corrections: none (Gemini itself notes it's latent). Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F71 (Info, no action).
- **Category:** Correctness
- **Where:** `src/Crateris.Presentation/AlienWindow.cs`, lines 95-118
- **Symbol:** `AlienWindow.Update`

**Evidence:**

```text
`AlienWindow.Update(long now, bool paused = false)` (lines 100-105) handles `paused == true` as: `if (_fades.Step(now)) _rendered.Clear(); return false;`. It neither redraws `Pixels` nor sets `_clear = true` when `_fades.Step(now)` returns `true`. Because `Pixels` stores baked RGBA (not palette-indexed pixels), color fades stepped while paused are invisible in `Pixels`, and if a fade finishes while `paused == true`, the subsequent unpaused `Update` sees `_fades.Step(now) == false` and `_clear == false` (`full == false`), leaving `Pixels` stuck in the stale pre-fade palette until an unrelated full redraw happens.
```

**Impact:** Any caller using `AlienWindow.Update(now, paused: true)` (for example while seeking subtitles) loses color-fade updates both during pause and permanently after unpausing if the fade completed while paused. (Latent today because `CommScreen` currently passes the default `paused: false`.)

**Recommendation:** When `paused` is true and `_fades.Step(now)` returns `true`, set `_clear = true` (or redraw the current frame into `Pixels` and return `true`, matching UQM's live palette update in `UpdateAnimations(TRUE)`).

### 03-06: UqmCanvas.Clear uses `_cur.Clip` origin instead of `ClipRect` origin when `Context.Within` is set

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low → Info. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F71 (Info, no action).
- **Category:** Correctness
- **Where:** `src/Crateris.Presentation/UqmCanvas.cs`, lines 188, 199-200, 210-214
- **Symbol:** `UqmCanvas.Clear`

**Evidence:**

```text
`UqmCanvas.Clear()` (lines 210-214) emits `new UqmDraw(UqmDrawKind.Clear, Ox, Oy, r.W, r.H, _cur.Bg, Clip: r)` where `r = ClipRect` (`_cur.Within ?? _cur.Clip ?? FullScreen`, line 188) while `Ox` and `Oy` are `_cur.Clip?.X ?? 0` and `_cur.Clip?.Y ?? 0` (lines 199-200). When `_cur.Within` is set to a sub-rectangle of `_cur.Clip` (as supported by `Context.Within`, lines 103-110), `Clear()` draws at `(Ox, Oy)` instead of `(r.X, r.Y)` with `(r.W, r.H)` clipped to `r`, leaving part or all of `Within` uncleared (and drawing nothing at all when `Within` does not overlap `(Ox, Oy, r.W, r.H)`).
```

**Impact:** Calling `UqmCanvas.Clear()` while `Context.Within` is active fails to clear the active clip rectangle as documented on `UqmDrawKind.Clear` (line 37). (Latent today because the only current user of `Within`, `BattleStatus.cs:257`, calls `FillRect`/`Stamp` rather than `Clear`.)

**Recommendation:** Change line 213 to `Drawn.Add(new UqmDraw(UqmDrawKind.Clear, r.X, r.Y, r.W, r.H, _cur.Bg, Clip: r));`.

### 03-07: UqmFont.NextChar fails to advance `pos` on invalid UTF-8 bytes `0xF8..0xFF`

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Inaccurate. Severity: Low → not a defect. Corrections: Wrong claim about UQM: `getCharFromString` (`unicode.c:43-130`) doesn't advance before dispatching; its `err:` path runs `resyncUTF8`, which skips only `10xxxxxx` bytes, so UQM also stays on `0xF8`-`0xFF`. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/UqmFont.cs`, lines 348-392
- **Symbol:** `UqmFont.NextChar`

**Evidence:**

```text
In `UqmFont.NextChar(ReadOnlySpan<byte> s, ref int pos)` (lines 348-392), invalid UTF-8 lead bytes in `0xF8..0xFF` enter the `else` branch at lines 361-365 and call `Resync(s, ref pos)` before `pos++` on line 366. `Resync` (lines 388-392) only advances while `(s[pos] & 0xc0) == 0x80` (continuation bytes `0x80..0xBF`), so for `0xF8..0xFF` (`(b & 0xc0) == 0xc0`) `Resync` does nothing and `pos` is never incremented. In UQM's `libs/strings/unicode.c` (`getCharFromString`), `ch = *ptr++` increments past the byte before the lead-byte dispatch, so `err:` always advances past invalid bytes.
```

**Impact:** Violates `NextChar`'s documented postcondition ("the position moved past it") and diverges from UQM's `getCharFromString`. Current internal callers terminate on return value `0` or a character-count bound, but any caller iterating `NextChar` until `pos >= s.Length` on malformed UTF-8 bytes `0xF8..0xFF` will infinite-loop.

**Recommendation:** Increment `pos++` before `Resync(s, ref pos)` in the `else` branch when `pos < s.Length` (or increment right after reading `b` when `pos < s.Length`, matching `unicode.c`).

### 03-08: ColorFades.Step risks integer overflow/negative blend weight and omits entry-length validation

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Low → Info. Corrections: The overflow and backwards-clock claims don't arise: the arithmetic is UQM's own (`cmap.c:514`, `int frac`), comm fades last seconds, and the clock is monotonic (`CommView.cs:87`). Fades start at a `now` never later than later steps. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F71 (Info, no action).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/ColorFades.cs`, lines 65-92, 97-125
- **Symbol:** `ColorFades.Start / ColorFades.Step`

**Evidence:**

```text
In `ColorFades.Step(long now)` (lines 105-119): (1) `int left = (int)(f.End - now)` truncates a `long` delta to `int`, and `int frac = (f.Ticks - left) * 0x10000 / f.Ticks` overflows 32-bit `int` if `f.Ticks - left >= 32768` (~39 s) or becomes negative if `now < f.End - f.Ticks` (clock moving backwards), causing `(byte)` wraparound in `Blend`; (2) `ColorFades.Start` (lines 65-92) reads `entry[0]` without checking `entry.Length >= 2 + 768` (unlike `ColorMaps.Set`), so a truncated entry throws an unhandled `IndexOutOfRangeException` inside `Start` or `Step` (line 116).
```

**Impact:** Clock jitter backwards or long fade durations (>39 s) produce wrapped/corrupt palette colors, and a short color-table entry crashes with `IndexOutOfRangeException` instead of `ContentPackageException`.

**Recommendation:** Compute `long left = f.End - now;`, clamp elapsed to `[0, f.Ticks]`, use `long` for `(elapsed * 0x10000L) / f.Ticks`, and validate `entry.Length >= 2 + 768` in `Start`.

### 03-09: Missing `zoomRadius <= 0` and star/planet index guards in EdgeMarkers and SystemSprites

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Low. Corrections: The `EdgeMarkers.InSystem` divide-by-zero claim is wrong: the caller guards it (`SystemView.cs:364`: `me.ZoomRadius > 0 \|\| me.InnerPlanet is not null`), and the cross-module lead's "passes me.ZoomRadius unguarded into EdgeMarkers.InSystem" is false. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/EdgeMarkers.cs`, `src/Crateris.Presentation/SystemSprites.cs`, lines EdgeMarkers.cs:134,146,174,230,235,239,248; SystemSprites.cs:172
- **Symbol:** `EdgeMarkers.InSystem / EdgeMarkers.InHyperspace / SystemSprites.Group`

**Evidence:**

```text
`EdgeMarkers.InSystem` (lines 174, 230) and `SystemSprites.Group` (line 172) pass `zoomRadius` directly into `IpGeometry.LocationToDisplay`, which divides by `scaleRadius` (`IpGeometry.cs:33-34`). Likewise `EdgeMarkers.InHyperspace` (lines 134, 146) and `EdgeMarkers.InSystem` (lines 235, 239, 248) index `map.Stars[...]` and `system.Planets[...]` directly with `SystemStar`/`InnerPlanet` values from `WorldSnapshot` without bounds checks, even though `SnapshotCodec.cs:464-465` does not validate `ZoomRadius`, `SystemStar`, or `InnerPlanet`.
```

**Impact:** A malformed network snapshot with `ZoomRadius == 0` or an out-of-range `SystemStar`/`InnerPlanet` throws `DivideByZeroException` or `IndexOutOfRangeException` in the client's draw loop.

**Recommendation:** Guard `radius <= 0` in `SystemSprites.Group` (returning `null`) and `EdgeMarkers.InSystem`, and validate `ZoomRadius`, `SystemStar`, and `InnerPlanet` bounds at snapshot decode time (`SnapshotCodec`).

### 03-10: Per-frame buffer and LINQ allocations in ScreenRaster, SlideScreen, PlanetSphere, and CreditsScreen

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: Minor: it says "three" allocations, then lists four. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Presentation/ScreenRaster.cs`, `src/Crateris.Presentation/SlideScreen.cs`, `src/Crateris.Presentation/PlanetSphere.cs`, `src/Crateris.Presentation/CreditsScreen.cs`, lines ScreenRaster.cs:213-245; SlideScreen.cs:74-94; PlanetSphere.cs:319-373; CreditsScreen.cs:63-65
- **Symbol:** `ScreenRaster.Glyphs / SlideScreen.Displayed / PlanetSphere.Render / CreditsScreen.Show`

**Evidence:**

```text
Three hot render-path allocations occur every draw/step: (1) `ScreenRaster.Glyphs` (`ScreenRaster.cs:213-230`) allocates `new byte[font.LeadingWidth * font.Leading * 3]` and fills it with `(color.R, color.G, color.B)` on every text draw even when `effect < 0` (solid color), where no backing buffer is needed at all. (2) `SlideScreen.Displayed` (`SlideScreen.cs:74-94`) allocates a 307 KB `(byte[])Shown.Clone()` on every transition step read (~24 Hz during TFI/TFO transitions, ~7.4 MB/s). (3) `PlanetSphere.Render` (`PlanetSphere.cs:321`) allocates a 22.5 KB `byte[Diameter * Diameter * 4]` on every rotation step (~17.5 Hz in orbit), and `CreditsScreen.Show` (`CreditsScreen.cs:63-65`) allocates a `HashSet<int>` and `List<int>` via LINQ on every scroll tick (up to 36 Hz).
```

**Impact:** Unnecessary GC pressure on render loops (especially 307 KB LOH-adjacent clones in `SlideScreen.Displayed` during slide text transitions and per-line backing allocations in `ScreenRaster.Glyphs`).

**Recommendation:** Fast-path `effect < 0` in `ScreenRaster.Glyphs` to pass `(color.R, color.G, color.B)` directly to `Blend` without allocating `backing`; reuse a preallocated `_displayed` buffer in `SlideScreen`, provide a buffer-reusing overload of `PlanetSphere.Render(int offset, byte[] destination)`, and avoid LINQ allocations in `CreditsScreen.Show`.

### 03-11: Potential divide-by-zero and FramesLeft underflow in AlienAnimation for degenerate NumFrames descriptors

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low → Info. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F71 (Info, no action).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Presentation/AlienAnimation.cs`, lines 123-131, 148, 172, 184, 276, 300-315
- **Symbol:** `AlienAnimation.FrameIndex / AlienAnimation.AmbientSequence / AlienAnimation.StartTalking / AlienAnimation.SelectTalking`

**Evidence:**

```text
In `AlienAnimation`: `AmbientSequence` (line 184) computes `_random.Next() % (uint)d.NumFrames` without checking `d.NumFrames > 0`; `StartTalking` (line 148) permits `_talkData.NumFrames == 1`, which causes `AdvanceTalking` (line 276) -> `FrameIndex(s, 1)` (line 172) to compute `_random.Next() % (uint)(1 - 1)` (`DivideByZeroException`); and `SelectTalking` (line 127) sets `TalkIntro` even if `_transitData.NumFrames == 0`, which would underflow `s.FramesLeft` to `-1` in `AdvanceTransit` (lines 300, 314).
```

**Impact:** Safe on shipped UQM 0.8.0 race data (where talk animations have 0 or >= 2 frames and Zoq-Fot-Pik has transition frames), but fragile against custom/malformed `CommAnimation` descriptors.

**Recommendation:** Guard `NumFrames > 0` (ambient/transition) and `NumFrames > 1` (talking `FrameIndex(s, 1)`) defensively.

### 03-12: PlaybackClock and SmoothedMotion have no Reset for backward frame jumps across reconnect or save reload

- **Severity:** Info
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Info. Evidence: [its row](../accuracy-review1/02-presentation.md). In the findings list as F71 (Info, no action).
- **Category:** Architecture / Maintainability
- **Where:** `src/Crateris.Presentation/SmoothedMotion.cs`, lines 50-64, 120-127
- **Symbol:** `PlaybackClock.Observe / SmoothedMotion.Add`

**Evidence:**

```text
`PlaybackClock.Observe(long frame)` (`SmoothedMotion.cs:120-127`) ignores any frame `<= _newest` and provides no `Reset()` method; `SmoothedMotion.Add` (line 57) likewise ignores `worldFrame <= _samples[^1].WorldFrame` within the same view. If a client ever reuses `SystemView`/`OrbitView` across an in-process save reload or reconnect to a session with a lower world frame counter (planned for the future game menu), `PlaybackClock` and `SmoothedMotion` will freeze at the old `_newest` until the new game's frame overtakes it.
```

**Impact:** No impact today because clients exit at game end and have no in-process reload/menu, but creates a subtle trap when a game menu or reconnect flow is added.

**Recommendation:** Add an explicit `Reset()` method to `PlaybackClock` and `SmoothedMotion` (or reset when `frame` jumps backwards by more than a tolerance).

## Cross-module leads

- src/Crateris.Core/Net/SnapshotCodec.cs (FromNumbers, lines 446-469): Facing, IpFacing, ZoomRadius, SystemStar, and InnerPlanet are decoded via ToInt/ToOptional with no range checks, allowing malformed snapshots to pass negative facings into SpaceSprites (KeyNotFoundException), ZoomRadius <= 0 into SystemSprites.Group / EdgeMarkers.InSystem (DivideByZeroException), or out-of-range star/planet indices into EdgeMarkers/SystemView (IndexOutOfRangeException). *(Accuracy review 1, L03-1: Same as 03-02 / 03-09, NET-05 family (Partly accurate). Severity: Low. In the findings list as F59 (fixed in `94fe4d2`).)*
- game/scripts/EndingView.cs (Stop, lines 138-142) and game/scripts/Main.cs (lines 87, 1200, 1808): when the intro finishes, _introView.Stop() nulls _screen but keeps _player (holding SlidePresentation.Calls, SlideContent._frames, and rotated SpriteImages) and _texture alive for the entire game session solely for Report() at quit. *(Accuracy review 1, L03-2: Same as 03-04 (2)/(3) (Partly accurate). Severity: Low. In the findings list as F57 (fixed in `285b3ba`).)*
- game/scripts/SystemView.cs (lines 311, 365): guards zoom > 0 for ships, battle markers, and containers (lines 326, 348, 357), but passes me.ZoomRadius unguarded into SystemSprites.Group (line 311) and EdgeMarkers.InSystem (line 365). *(Accuracy review 1, L03-3: Same as 03-09 (Partly accurate). Severity: Low. In the findings list as F59 (fixed in `94fe4d2`).)*
