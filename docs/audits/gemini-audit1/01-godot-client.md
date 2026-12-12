# Gemini audit 1, slice 01-godot-client

Converted from Gemini's raw output (`audit_raw/01-godot-client.json`); the text is Gemini's, unedited and unverified. Files reviewed: 27.

## Summary

Audited all 27 files in the 01-godot-client slice (project/scene config, CLI options, content installer UI, Main shell, and all Godot rendering views). The client shell has strong separation from core simulation and generally good graceful-degradation patterns, but has 4 High-severity bugs — a cross-thread Godot UI mutation during multi-package first-run downloads, stale SystemView/OrbitView caching that ignores SystemStoryState changes (Procyon II / Spathiwa shields), save/load hazards (missing `--load` silently overwriting the default save, unhandled startup crash on corrupt/old saves, non-atomic writes, and `ArgumentException` on bare `--save` filenames), and an ENet `MaxPlayers - 1` transport cap blocking full-game refusals and quick reconnects — plus 6 Medium issues covering Starbase rename input softlocks, swallowed `KeyUp` events for reports/countdowns, missing error/zero-zoom guards in `CommView`/`SystemView`, hot-path undisposed `Image` allocations across 13 views, async/disposal hazards in UPnP and add-on downloads, and redundant 60 Hz redraws/polling.

## Strengths

- Clean architectural separation between pure C# simulation/presentation (`Crateris.Core`, `Crateris.Presentation`) and the thin Godot 4 rendering/input/network shell, enabling headless CLI runs and automated network/golden tests.
- Thoughtful raw-packet handshake (`Protocol.EncodeHandshake` / `ReadWelcome`) bypassing Godot's RPC-signature numbering so protocol version mismatches are reported cleanly instead of failing silently.
- Most presentation views (`BattleScreenView`, `EncounterView`, `StarbaseScreenView`, `DevicesView`, `GivingView`, `RescueView`, `ReportView`, `SellingView`, `EndingView`, `CreditsView`) catch content/rendering exceptions and degrade gracefully to status lines or fallback screens.
- Deterministic nearest-neighbor pixel scaling and careful UQM layout/flash fidelity (`SisScreen`, `UqmText`, `SpriteTextures`, `StampTextures`), plus `PlaybackClock`/`SmoothedMotion` interpolation for jitter-free system flight.
- Explicit key-ownership handoff via `TakenKeys` prevents held keys across screen transitions (e.g. closing trade/about/pick screens) from accidentally triggering actions on underlying screens.

## Findings

### 01-01: Cross-thread Godot UI mutation during multi-package first-run downloads

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → Medium. Corrections: Impact "visual corruption, or crashes" is speculative: Godot's thread guards most likely log and drop the redraw. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F13 (fixed in `f01d9fb`).
- **Category:** Correctness
- **Where:** `game/scripts/ContentScreens.cs`, lines 188-190
- **Symbol:** `FirstRunScreen.Fetch`

**Evidence:**

```text
In FirstRunScreen.Fetch (game/scripts/ContentScreens.cs:188-190), PackageDownloads.Run is passed `step => { _status.Text = step.Required ? busy : $"Downloading the {step.Package.Title} ({step.Package.SizeText})..."; _bar.Value = 0; }`. Verified in src/Crateris.Core/Content/PackageDownloads.cs:47-55: after step 0 awaits `ContentInstaller.Download(...).ConfigureAwait(false)`, execution resumes on a ThreadPool worker thread, which then invokes `starting?.Invoke(step)` synchronously for step 1+ (any ticked 3DO add-on). Unlike `progress` (which uses `new Progress<InstallProgress>` capturing GodotSynchronizationContext), `starting` directly mutates Godot Control properties (`_status.Text`, `_bar.Value`) off the main thread.
```

**Impact:** Whenever a player ticks one or both optional 3DO add-ons on the first-run screen and clicks Download (or clicks Use a file with both add-ons ticked), starting the second download step mutates Godot SceneTree UI nodes from a background thread, causing Godot thread-safety errors, visual corruption, or crashes.

**Recommendation:** Marshal the `starting` callback to Godot's main thread (e.g. wrap it via `IProgress<DownloadStep>` / `new Progress<DownloadStep>(...)` or `Callable.From(...).CallDeferred()`).

### 01-02: SystemView and OrbitView cache stale planet/shield visuals across SystemStoryState changes

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: High → Medium. Corrections: The OrbitView part is wrong. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F12 (fixed in `42fbdc6`).
- **Category:** UQM / Design Fidelity
- **Where:** `game/scripts/SystemView.cs`, lines 186, 252, 269-270, 294-295, 465-483
- **Symbol:** `SystemView._views, SystemView._Draw, OrbitView.Show`

**Evidence:**

```text
SystemView._Draw (game/scripts/SystemView.cs:252) correctly fetches the story-updated SolarSystem via `_systems.ForStory(SystemStoryState.Of(_snapshot!.Story, _systems.StoryRules?.Table))[star]`, but caches rendered system stamps in `_views` keyed only by `(int Star, int Planet, int Zoom)` (line 186, lines 269-270, lines 294-295), omitting `SystemStoryState`. Verified in SystemGenerator.cs (lines 206-213, 228-234) and SystemSprites.cs (lines 114-122) that `CHMMR_UNLEASHED` and `SPATHI_SHIELDED_SELVES` change whether Procyon II and Spathiwa draw as `ShieldFrame` or planet sprites. Similarly, OrbitView.Show (lines 465-483) only refreshes `_world`, `_surface`, and `_sphere` when `menu != _menu`, ignoring `SystemStoryState` changes occurring while a player is already in orbit.
```

**Impact:** Visiting Procyon II before unleashing the Chmmr permanently caches its red slave-shield stamp in `SystemView._views`; after using the Sun Device, Procyon II continues rendering as shielded for the rest of the session. Likewise, visiting Spathiwa before the Spathi raise their shield permanently caches the unshielded sprite so the shield never appears afterward. In co-op, a player orbiting either world when a teammate triggers the story flag also keeps a stale planet sphere and surface tint.

**Recommendation:** Include `SystemStoryState` in `SystemView._views`'s dictionary key (or clear `_views` whenever `SystemStoryState` changes), and track the last `SystemStoryState` in `OrbitView.Show` so orbiting worlds rebuild `_world`/`_surface`/`_sphere` if the story state changes.

### 01-03: Missing --load overwrites default save; corrupt saves crash startup; non-atomic SaveGame throws on bare filenames

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → High (unloadable save) / Medium (the rest). Corrections: none of substance (it doesn't claim the game-over hang). Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F03 (fixed in `7e22585`), F08 (fixed in `1fc2db4`), F09 (fixed in `7e22585`).
- **Category:** Save / Load
- **Where:** `game/scripts/Main.cs`, lines 521-536, 891-898, 1747-1818
- **Symbol:** `Main.StartHost, Main.SaveGame, Main.Finish`

**Evidence:**

```text
Three concrete save/load hazards in game/scripts/Main.cs: (1) StartHost (lines 521-536): `string? load = _options.LoadPath ?? ...; if (load != null && File.Exists(load))` silently falls through to creating a brand new game if an explicit `--load FILE` does not exist, while `_keepDefaultSave` stays `false` and `_savePath` stays `user://host-save.json`; on the next autosave or exit, `SaveGame()` overwrites the user's real default save. (2) StartHost (line 525): `HostSession.Load(File.ReadAllText(load), ...)` has no `try/catch`; a corrupt or older-version `host-save.json` throws unhandled out of `_Ready()` after `_running = true` (line 128), leaving Godot running with `_host == null` and a broken blank screen instead of an error screen or clean exit. (3) SaveGame (lines 891-898): `Directory.CreateDirectory(Path.GetDirectoryName(_savePath)!)` throws `ArgumentException` when `--save` is a bare filename like `--save test.json` because `Path.GetDirectoryName("test.json")` returns `""`; `File.WriteAllText(_savePath, json)` also truncates in place non-atomically (a crash/power loss mid-write corrupts the only save), and if `SaveGame()` throws inside `Finish()` (line 1752), `_finished` is already `true` so `Quit(code)` is never reached.
```

**Impact:** A typo in `--load` silently destroys the player's default save file; a corrupt or outdated save file crashes startup into a broken state; passing a bare filename to `--save` throws on every save and hangs `Finish()`; a crash during autosave can corrupt the save file.

**Recommendation:** Fail loudly with an error if `--load` names a missing file (never fall back to a new game overwriting the default save); wrap `HostSession.Load` and save I/O in error handling that surfaces a clear message; use `Path.GetFullPath(_savePath)` before `Path.GetDirectoryName`; write saves atomically via temp file + `File.Move(..., overwrite: true)` (as ContentInstaller does); ensure `Finish()` still calls `Quit(code)` in a `finally` block.

### 01-04: ENet maxClients = MaxPlayers - 1 blocks full-game refusals, version-mismatch notices, and fast reconnects

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: High → Medium (the slot-holding parts) / Low (the new part). Corrections: Overstates the reconnect part as an ENet-only problem: with a slot free, a quick rejoin is refused by HostSession instead (NET-02). The 0.5 s hold on a refused newcomer is negligible. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F10 (fixed in `ae42faf`), F11 (fixed in `ae42faf`), F35 (fixed in `e020f32`).
- **Category:** Co-op / Multiplayer
- **Where:** `game/scripts/Main.cs`, lines 555-556, 685-693
- **Symbol:** `Main.StartHost, Main.HostHello`

**Evidence:**

```text
In Main.StartHost (game/scripts/Main.cs:555-556), `peer.CreateServer(_options.Port, _host.World.Settings.MaxPlayers - 1)` caps ENet transport peers at 3 (`MaxPlayers` = 4). In HostHello (lines 685-693), refused newcomers are also kept connected for 0.5 seconds before `DisconnectPeer` runs, and unauthenticated ENet peers that never send a Hello packet have no handshake timeout.
```

**Impact:** In a 4-player game (host + 3 guests), a 5th player connecting cannot reach `HostHello` to receive `JoinResult.Full` ("The game is full") or a version-mismatch welcome — ENet silently rejects them until client timeout. Worse, if a guest crashes or drops Wi-Fi (leaving a half-open ENet peer for several seconds), they cannot reconnect until ENet times out their old slot; and a refused newcomer in the 0.5s disconnect timer or an idle peer occupies a slot needed by a real player.

**Recommendation:** Pass extra transport peer slots to `CreateServer` (e.g. `MaxPlayers * 2` or `MaxPlayers + 4`) while letting `HostSession.Hello` enforce `MaxPlayers`, and add a short handshake timeout to disconnect ENet peers that never complete `Hello`.

### 01-05: Starbase rename LineEdit can softlock keyboard input and stays open across story talks and GameOver

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: "opening/closing F1 About" softlocks the keys: wrong. AboutScreen never takes focus (no GrabFocus in ContentScreens.cs), F1 isn't used by the LineEdit and reaches `_UnhandledInput`, and Esc over the about screen is handled in the line's own GuiInput (Main.cs:1455-1458). "Clicking outside" depends on whether Godot releases focus on a click on a non-focusable control: not verified, and a click back on the line recovers it anyway. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F32 (fixed in `309cc91`).
- **Category:** Co-op / Multiplayer
- **Where:** `game/scripts/Main.cs`, lines 1049, 1216, 1339, 1390-1395, 1427-1476, 1508-1687
- **Symbol:** `Main._UnhandledInput, Main.StartNaming, Main.EndNaming, Main.ShowViews`

**Evidence:**

```text
In Main._UnhandledInput (game/scripts/Main.cs:1390-1395), `F2`/`F3` opens `_naming` (`LineEdit`) whenever `_player.Starbase is { Screen: StarbaseScreen.Outfit } && _player.Trade is null` — without checking `_player.Screen == PlayerScreen.Starbase` (during an interrupting story talk, `Screen` is `Comm` while `Starbase` remains `Outfit`). Furthermore, `ShowViews` (lines 1508-1687) never calls `EndNaming()` when leaving `PlayerScreen.Starbase` (e.g. teammate triggers a story talk, Kohr-Ah victory, or endgame victory), while line 1339 returns early on `_naming is not null`. Finally, `Escape` only calls `EndNaming()` inside `_naming.GuiInput` (lines 1448-1463): if focus leaves `_naming` (clicking anywhere outside the `LineEdit` or opening/closing `F1` About), `_naming.GuiInput` stops firing while line 1339 still blocks all `_UnhandledInput` keys. Also `ReadKeys` (line 1049) and `_Process` `HeldArrows` (line 1216) do not check `_naming is not null`.
```

**Impact:** A player typing a ship/captain name can have all keyboard input softlocked simply by clicking outside the text box (or opening/closing F1 About). In co-op, a story talk or GameOver/Ending triggered while a player is renaming leaves the LineEdit floating on screen and blocks Comm/Ending/GameOver keys. Pressing F2/F3 during a story talk over Outfitting also spawns the LineEdit on top of CommView.

**Recommendation:** Guard F2/F3 with `_player.Screen == PlayerScreen.Starbase && !_player.HostPaused && !_player.StoryPaused && !k.Echo`; automatically call `EndNaming()` in `ShowViews` whenever `_naming is not null` and `_player.Screen != PlayerScreen.Starbase || _player.Starbase is not { Screen: StarbaseScreen.Outfit }`; handle `Escape` to cancel `_naming` even if focus left the `LineEdit` (or cancel on `FocusExited` when `!_about.Visible`); and check `_naming is not null` in `ReadKeys`/`_Process`.

### 01-06: ReportView/SellingView KeyUp in _UnhandledInput can be swallowed by GUI; hidden ReportView keeps ticking

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: "Hidden lander reports also continue advancing unseen": only within the current page. DiscoveryReport waits for a key at each page end (DiscoveryReport.cs:193-209), and key-downs reach it only while it's visible (`ReportHasKeys`, Main.cs:1265, 1317). Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F33 (fixed in `58c5f54`).
- **Category:** Correctness
- **Where:** `game/scripts/Main.cs`, `game/scripts/ReportView.cs`, lines Main.cs:1273-1305; ReportView.cs:122-125
- **Symbol:** `Main._Input, Main._UnhandledInput, ReportView._Process`

**Evidence:**

```text
In game/scripts/Main.cs:1277-1282, `_Input` explicitly releases `_taken` on key-up with the comment "a key coming up is let go here, before a button can keep it". However, `_reportView.KeyUp` and `_sellingView.KeyUp` are invoked in `_UnhandledInput` (lines 1298-1305) instead of `_Input`. If a player presses a key while a report or mineral countdown is active and then opens `F1` About (where a focused GUI Control/Button can consume key-up events), `_UnhandledInput` never sees the key-up, leaving `DiscoveryReport`/`MineralSelling` waiting for that key to come up. Additionally, `ReportView._Process` (game/scripts/ReportView.cs:122-125) does not check `if (!Visible) return;`, so a report hidden by an interrupting story talk or encounter keeps running and uploading textures off-screen, and if the ship moves to Hyperspace while `_reportView` was active (`_reportOnSystem` or otherwise), `_report` stays non-null (`Ready == false`) until returning to Orbit/Planetside.
```

**Impact:** Opening F1 About while a key is held during a lander report or mineral countdown can lose the key-up event, leaving the report/countdown stuck in `Active` state and stealing input until the same key is pressed/released again or the window loses focus. Hidden lander reports also continue advancing unseen during interrupting talks/battles.

**Recommendation:** Move `_reportView.KeyUp` and `_sellingView.KeyUp` into `_Input` (alongside `_taken.Up`), and guard `ReportView._Process` with `if (!Visible) return;` (or pause/reset `_report` cleanly when hidden on non-report screens).

### 01-07: Unhandled exceptions in CommView.Show, SystemView._Draw (ZoomRadius <= 0), and background surface tasks

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: The "Security" framing and "aborting `ShowViews` and `UpdateHud`" every frame are overstated: each throw happens once. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Robustness / Security
- **Where:** `game/scripts/CommView.cs`, `game/scripts/SystemView.cs`, `game/scripts/PlanetsideView.cs`, lines CommView.cs:105-118; SystemView.cs:289-312, 487; PlanetsideView.cs:163
- **Symbol:** `CommView.Show, SystemView._Draw, OrbitView.Show, PlanetsideView.Show`

**Evidence:**

```text
Several client rendering paths lack defensive guards present in sibling views: (1) `CommView.Show` (game/scripts/CommView.cs:105-118) calls `_scripts[talk.Script]`, `new AlienWindow(...)`, and `Font(race.Font)` without `try/catch` (unlike BattleScreenView, EncounterView, StarbaseScreenView, DevicesView, GivingView, RescueView, ReportView, SellingView, EndingView, CreditsView), while `TalkView.Decode` does not validate `Script`; an unknown script or content error throws unhandled inside `_PhysicsProcess`, aborting `ShowViews` and `UpdateHud`. (2) `SystemView._Draw` (game/scripts/SystemView.cs:289-312) divides by `zoom` (`me.ZoomRadius`) at line 303 (`IpGeometry.MaxZoomRadius / zoom`) and passes it to `SystemLayout.OuterOrbit` (line 291), `SystemSprites.Outer` (line 295), and `SystemSprites.Group` (line 311) without checking `zoom <= 0`, despite lines 326, 348, 357, 364 explicitly guarding `me.ZoomRadius > 0`. (3) `OrbitView.Show` (game/scripts/SystemView.cs:487) and `PlanetsideView.Show` (game/scripts/PlanetsideView.cs:163) call `built.GetAwaiter().GetResult()` with no `try/catch`, letting any background surface-generation error crash `_Process`/`_PhysicsProcess`.
```

**Impact:** A malformed `TalkView` or snapshot with `ZoomRadius <= 0` from a peer/host, or a surface-generation fault, throws unhandled exceptions on the Godot frame loop instead of degrading gracefully like the rest of the client views.

**Recommendation:** Wrap `CommView.Show`'s script/asset initialization in `try/catch` (logging and leaving `_screen = null`), guard `if (zoom <= 0) return;` in `SystemView._Draw`'s outer-system branch before dividing or building stamps, and catch/log task faults from `_building` in `OrbitView.Show` and `PlanetsideView.Show`.

### 01-08: Hot-path Godot Image allocations are never disposed or reused across 13 views

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: The impact ("periodic GC/main-thread unref stalls") is speculative, not measured. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Resource / Memory
- **Where:** `game/scripts/BattleScreenView.cs`, `game/scripts/CommView.cs`, `game/scripts/StarbaseScreenView.cs`, `game/scripts/CreditsView.cs`, `game/scripts/EndingView.cs`, `game/scripts/SystemView.cs`, `game/scripts/ReportView.cs`, `game/scripts/SellingView.cs`, `game/scripts/RosterPanel.cs`, `game/scripts/EncounterView.cs`, `game/scripts/DevicesView.cs`, `game/scripts/GivingView.cs`, `game/scripts/RescueView.cs`, lines BattleScreenView.cs:152; CommView.cs:183; StarbaseScreenView.cs:230; CreditsView.cs:241,249; EndingView.cs:214; SystemView.cs:724; ReportView.cs:149; SellingView.cs:184; RosterPanel.cs:77; EncounterView.cs:218; DevicesView.cs:100; GivingView.cs:110; RescueView.cs:79
- **Symbol:** `BattleScreenView.Show, CommView._Process, StarbaseScreenView._Process, CreditsView.Follow, EndingView._Draw, OrbitView.DrawSphere`

**Evidence:**

```text
Thirteen views allocate a fresh Godot `Image` (`IDisposable` `RefCounted` native wrapper copying up to 307 KB of RGBA pixels per call) via `Image.CreateFromData(...)` on every update and never dispose or reuse it: `BattleScreenView.cs:152` (24 Hz in battle), `CommView.cs:183` (up to ~40 Hz during alien animations), `StarbaseScreenView.cs:230`, `CreditsView.cs:241,249` (24 Hz scrolling credits/out-takes), `EndingView.cs:214`, `SystemView.cs:724` (`OrbitView.DrawSphere`), `ReportView.cs:149`, `SellingView.cs:184`, `RosterPanel.cs:77`, `EncounterView.cs:218`, `DevicesView.cs:100`, `GivingView.cs:110`, and `RescueView.cs:79`.
```

**Impact:** In active battles (~7.3 MB/s of transient native `Image` buffers at 24 Hz), alien conversations, scrolling credits, and mineral countdowns, undisposed `Image` instances accumulate native memory and Godot C# finalizer queue pressure until GC runs, causing periodic GC/main-thread unref stalls.

**Recommendation:** Wrap temporary `Image.CreateFromData(...)` instances in `using` — or better, retain one reusable `Image` field per view and update it in place with `_image.SetData(w, h, false, Image.Format.Rgba8, rgba)` before `_texture.Update(_image)` (and dispose on `_ExitTree`).

### 01-09: Lifecycle leaks and post-exit async hazards in UPnP, AddonRow/FirstRunScreen, and ContentPackage

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: (3) is not a defect: the views read the content lazily for the whole session (e.g. CommView.cs:91-92 `UqmFont.Load(_content!, id)`), so it must stay open, and only the content-error path leaves one handle unused until exit. (2) "touch disposed UI nodes" happens only at app teardown, and FirstRunScreen.Busy does dispose its CTS (ContentScreens.cs:268). Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F36 (fixed in `f7c79a1`), F70 (Info, no action).
- **Category:** Resource / Memory
- **Where:** `game/scripts/Main.cs`, `game/scripts/ContentScreens.cs`, lines Main.cs:325, 359, 648-660; ContentScreens.cs:97, 179-197, 360, 401-447
- **Symbol:** `Main.OpenPortWithUpnp, Main.PrepareContent, AddonRow.Busy, FirstRunScreen.Fetch`

**Evidence:**

```text
(1) `Main.OpenPortWithUpnp` (game/scripts/Main.cs:648-660) runs `upnp.Discover(2000, ...)` on a background thread and attaches `.ContinueWith(t => CallDeferred(MethodName.SetStatus, $"Hosting on port {port}. {t.Result}"))` without checking `t.IsCompletedSuccessfully` or whether `Main` is still valid (`IsInstanceValid(this)` / `_running`); if the task faults or the app exits within 2 seconds, `t.Result` / `CallDeferred` throws unobserved exceptions or `ObjectDisposedException` (and mapped UPnP ports are never deleted on exit). (2) `AddonRow.Busy` (game/scripts/ContentScreens.cs:441) overwrites `_cancel = new CancellationTokenSource()` without disposing the prior instance, and neither `AddonRow` nor `FirstRunScreen` cancels/disposes `_cancel` in `_ExitTree()`, allowing in-flight `async void` downloads/copies to continue after node teardown and touch disposed UI nodes. (3) `Main.PrepareContent` (game/scripts/Main.cs:325, 359) opens `ContentPackage` (`IDisposable` wrapping an open `ZipArchive` / `FileStream`) and never stores or disposes it on `UseContent` failure or game exit.
```

**Impact:** Short host runs or exits during UPnP discovery risk `ObjectDisposedException` or unobserved task faults; retrying/closing downloads leaks `CancellationTokenSource` handles and can crash `async void` continuations on disposed nodes; `ContentPackage`'s open file/zip handle is never deterministically closed.

**Recommendation:** Check `t.IsCompletedSuccessfully` and `GodotObject.IsInstanceValid(this)` in `OpenPortWithUpnp`'s continuation (and consider removing the UPnP mapping on clean exit); dispose `_cancel` before replacing it in `AddonRow.Busy`, cancel/dispose `_cancel` in `_ExitTree()` for both `FirstRunScreen` and `AddonRow`, and guard post-await UI updates with `IsInstanceValid(this)`; store `ContentPackage` on `Main` and dispose it on failure and exit.

### 01-10: Redundant 60 Hz redraws, hidden OrbitView polling, and 24 Hz UI canvas churn

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: Sub-point (3) is essentially moot: `_texture` is never cleared, so `_texture is not null` fails only before the first-ever draw in a session (EncounterView.cs:113, 219-220). Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `game/scripts/Main.cs`, `game/scripts/CommView.cs`, `game/scripts/EncounterView.cs`, `game/scripts/StarbaseScreenView.cs`, `game/scripts/DevicesView.cs`, `game/scripts/GivingView.cs`, `game/scripts/RescueView.cs`, lines Main.cs:1218-1219; CommView.cs:174-190, 204-252; EncounterView.cs:113; StarbaseScreenView.cs:237; DevicesView.cs:89-96; GivingView.cs:99-106; RescueView.cs:72-75
- **Symbol:** `Main._Process, CommView._Process, EncounterView.ShowEncounter, StarbaseScreenView._Process, DevicesView.Show, GivingView.Show, RescueView.Show`

**Evidence:**

```text
Several views perform avoidable per-frame CPU/GC work when idle or hidden: (1) `Main._Process` (game/scripts/Main.cs:1218-1219) calls `_orbitView.Show(...)` every render frame (60+ Hz) unconditionally — even when `_orbitView.Visible` is `false` (throughout hyperspace, system, battle, comm, starbase, ending, and headless runs), repeatedly invoking `_systems.ForStory(SystemStoryState.Of(...))`, `Roster.Update(...)`, and `QueueRedraw()`. (2) `CommView._Process` (game/scripts/CommView.cs:174-190) calls `QueueRedraw()` unconditionally at 60 Hz even when `_holding` is true or `_screen.Update(Now)` returned `false`, and `CommView._Draw` (lines 204-252) calls `font.Layout(...)` 5 times per traced subtitle line on every draw. (3) `EncounterView.ShowEncounter` (game/scripts/EncounterView.cs:113) checks `_texture is not null` for its cache hit, but `_texture` is only created in `_Draw()` (line 220), so multiple physics ticks before the first draw re-render the entire encounter screen. (4) `StarbaseScreenView._Process` (game/scripts/StarbaseScreenView.cs:237) calls `QueueRedraw()` unconditionally at 60 Hz even when `!_changed && _flash is null`. (5) `DevicesView.Show` (lines 89-96), `GivingView.Show` (lines 99-106), and `RescueView.Show` (lines 72-75) allocate a new `UqmCanvas`, `Dictionary<string, int>`, and full `List<UqmDraw>` every physics frame (24 Hz) just to check `SequenceEqual` against `_drawn`.
```

**Impact:** Unnecessary 60 Hz redraws, redundant text layout passes, and 24 Hz canvas/dictionary churn raise idle CPU usage and GC allocation rates during conversations, menus, and general flight.

**Recommendation:** Guard `_orbitView.Show(...)` in `Main._Process` with `if (_player != null && (_orbitView.Visible || _player.OrbitMenu != null))` (and skip on `Headless`); in `CommView._Process` only call `QueueRedraw()` when the window/cursor/text state changed (and cache traced glyph layouts); check `_raster is not null` in `EncounterView.ShowEncounter`; guard `StarbaseScreenView._Process`'s `QueueRedraw()` with `if (updated || _flash is not null)`; reuse the font-leading dictionary and skip redrawing `DevicesView`/`GivingView`/`RescueView` unless the input model changed.

### 01-11: AboutScreen renders behind FirstRunScreen and ContentErrorScreen when F1 is pressed

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F34 (fixed in `9c42f7d`).
- **Category:** Correctness
- **Where:** `game/scripts/Main.cs`, lines 289-292, 374, 452, 1331-1338
- **Symbol:** `Main.PrepareContent, Main.UseContent, Main._UnhandledInput`

**Evidence:**

```text
In Main._Ready (game/scripts/Main.cs:289-292), `_about` is added to `_screens` first (`_screens.AddChild(_about)`). Later in `PrepareContent` (line 374) and `UseContent` (line 452), `_firstRun` and `_contentError` are added to `_screens` AFTER `_about`. Because both `FirstRunScreen` and `ContentErrorScreen` are opaque full-rect `PanelContainer`s, they draw on top of `_about`. Meanwhile `Main._UnhandledInput` (lines 1331-1337) explicitly allows `F1` when `_player is null`, toggling `_about.Visible = true` invisibly behind `_firstRun` (despite `FirstRunScreen`'s own copy mentioning `F1`).
```

**Impact:** Pressing F1 (or starting with `--show-about`) on the first-run or content-error screen opens the About screen behind the opaque panel so the user sees nothing, and after first-run install completes, the About screen unexpectedly appears over the newly started game.

**Recommendation:** Either move `_about` to the front when shown (`_screens.MoveChild(_about, -1)`) or disallow opening `_about` while `_firstRun != null || _contentError != null`.

### 01-12: Options.Parse mishandles IPv6 addresses and lacks bounds/arity validation on CLI arguments

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: (4) "throwing raw IndexOutOfRangeException": it's caught in `_Ready` (Main.cs:117-126), exiting 2 with an unhelpful message, as Claude's notes say. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F37 (fixed in `6b3ae10`).
- **Category:** Robustness / Security
- **Where:** `game/scripts/Options.cs`, lines 267-279, 297-299, 353-380
- **Symbol:** `Options.Parse`

**Evidence:**

```text
In game/scripts/Options.cs: (1) `--join` (lines 267-278) splits on `target.LastIndexOf(':')`, which breaks IPv6 literals (`--join ::1` parses as `Address = ":"`, `Port = 1`; `--join [::1]:7777` leaves brackets around `[::1]` instead of stripping them). (2) `--port` (line 279) and `--join` port do not validate `1..65535`. (3) `--seconds-per-day` (line 298) accepts `<= 0`, `NaN`, or `Infinity`. (4) `--start-orbit`, `--start-site`, `--start-at`, and `--start-quasispace` (lines 353-380) index `parts[1]` without checking `parts.Length < 2`, throwing raw `IndexOutOfRangeException` on malformed arguments.
```

**Impact:** IPv6 `--join` targets fail to connect; malformed numeric/colon CLI options produce confusing exceptions or invalid runtime settings instead of clear validation errors.

**Recommendation:** Parse `[host]:port` / IPv6 addresses properly (e.g. handling bracketed IPv6 and `IPAddress.TryParse`), validate port range `1..65535`, require finite positive `--seconds-per-day`, and check `parts.Length` before indexing in colon-split options.

### 01-13: Fixed 1024x768 backdrop, GameOverView, and HypnosisLogView do not adapt when window is resized

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F38 (fixed in `888c374`).
- **Category:** Correctness
- **Where:** `game/project.godot`, `game/scripts/Main.cs`, `game/scripts/GameOverView.cs`, `game/scripts/HypnosisLogView.cs`, lines project.godot:11-15; Main.cs:132, 258, 263; GameOverView.cs:74; HypnosisLogView.cs:32
- **Symbol:** `Main._Ready, GameOverView._Draw, HypnosisLogView._Draw`

**Evidence:**

```text
game/project.godot (lines 11-15) configures `viewport_width=1024`, `viewport_height=768` with no stretch mode and resizable window enabled by default. While `EndingView._Draw` (line 204), `CreditsView._Draw` (line 264), `_fadeRect`, `_flashRect`, `_paused`, and `_about` adapt to viewport size, `Main._Ready` hardcodes the root backdrop `ColorRect` to `Size = new Vector2(1024, 768)` (line 132) and never updates `GameOverView.Size` (default `1024x768`, GameOverView.cs:74) or `HypnosisLogView.Size` (default `1024x768`, HypnosisLogView.cs:32).
```

**Impact:** Maximizing or resizing the game window leaves grey clear-color margins outside 1024x768 and causes GameOverView's fade/overlay and HypnosisLogView's black screen to cover only the top-left 1024x768 quadrant.

**Recommendation:** Either configure `[display] window/stretch/mode="canvas_items"` (or `"viewport"`) + aspect `"keep"` in `project.godot`, or read `GetViewportRect().Size` dynamically in `GameOverView._Draw` and `HypnosisLogView._Draw` (matching `EndingView` and `CreditsView`) and anchor the backdrop `ColorRect` to FullRect.

### 01-14: Nullable compiler warnings, inconsistent RPC enum checks, unbounded _log, and throwaway RosterPanel allocation

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low → Info. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F70 (Info, no action).
- **Category:** Architecture / Maintainability
- **Where:** `game/scripts/Main.cs`, `game/scripts/RosterPanel.cs`, lines Main.cs:49, 436-439, 725, 741, 801, 830, 1433, 1445, 1736; RosterPanel.cs:47-48
- **Symbol:** `Main.StartNaming, Main.Log, Main.LandingRefused, RosterPanel..ctor`

**Evidence:**

```text
(1) In `Main.StartNaming` (game/scripts/Main.cs:1433, 1445), nullable field `_player` (`PlayerSession?`) is dereferenced without null-forgiving/check (`_player.Me`, `_player.Rename(...)`), producing the two long-standing CS8602 compiler warnings noted in `docs/handoff.md`. (2) `Main.DeviceUsed` (line 741) validates `Enum.IsDefined((DeviceOutcome)outcome)`, whereas `LandingRefused` (line 725), `GiftRefused` (line 801), and `RescueRefused` (line 830) cast arbitrary `int` RPC arguments directly to enums without checking. (3) `Main._log` (line 49, 1736) appends every logged event indefinitely for the entire session even when `--report` is null and `_log` is never read. (4) `RosterPanel`'s constructor (game/scripts/RosterPanel.cs:47-48) calls `_newArea()` solely to read `first.Strings`, immediately discarding a newly allocated `UqmCanvas`, 307 KB `ScreenRaster`, and `StarbaseScreens` (twice on startup in `Main.cs:436-439`).
```

**Impact:** Keeps build output noisy with compiler warnings, leaves minor enum-validation inconsistency across RPCs, grows `_log` unboundedly in long-running sessions, and wastes startup allocations.

**Recommendation:** Guard `_player` in `StartNaming` (eliminating CS8602), validate enum ranges consistently in `LandingRefused`/`GiftRefused`/`RescueRefused`, only append to `_log` when `_options.ReportPath != null`, and pass `GameStrings` directly to `RosterPanel` instead of allocating a throwaway status area.

### 01-15: Oversized Main.cs god-class and duplicated raster-texture upload boilerplate across views

- **Severity:** Info
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Info. Corrections: "UQM tick clock (`Time.GetTicksMsec() * 840 / 1000`) duplicated across 10+ view classes" is overstated: it's in 8 files (CommView, EncounterView, FlightMenuView, Main, ReportView, SellingView, StarbaseScreenView, SystemView). The 12 classes listed fit the raster-upload pattern, not the clock. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F70 (Info, no action).
- **Category:** Architecture / Maintainability
- **Where:** `game/scripts/Main.cs`, `game/scripts/BattleScreenView.cs`, `game/scripts/CommView.cs`, `game/scripts/CreditsView.cs`, `game/scripts/DevicesView.cs`, `game/scripts/EncounterView.cs`, `game/scripts/EndingView.cs`, `game/scripts/GivingView.cs`, `game/scripts/ReportView.cs`, `game/scripts/RescueView.cs`, `game/scripts/RosterPanel.cs`, `game/scripts/SellingView.cs`, `game/scripts/StarbaseScreenView.cs`, lines Main.cs:40-1819
- **Symbol:** `Main`

**Evidence:**

```text
game/scripts/Main.cs (1,819 lines) concentrates CLI startup, content bootstrap, save/load I/O, UPnP networking, 25+ ENet RPC handlers, keyboard/GUI input arbitration (`_down`, `_taken`, `_about`, `_naming`, `_reportView`, `_sellingView`), 18 view orchestrators (`ShowViews` is 180 lines), and JSON test reporting into a single `Node2D`. In addition, the `ScreenRaster -> Image.CreateFromData -> ImageTexture.Update` pattern and UQM tick clock (`Time.GetTicksMsec() * 840 / 1000`) are duplicated across 10+ view classes (`BattleScreenView`, `CommView`, `CreditsView`, `DevicesView`, `EncounterView`, `EndingView`, `GivingView`, `ReportView`, `RescueView`, `RosterPanel`, `SellingView`, `StarbaseScreenView`).
```

**Impact:** High coupling in `Main.cs` makes modal input precedence and view lifecycle invariants fragile (as seen in the `_naming`, `_about`, and `KeyUp` findings), and duplicating raster-to-texture upload logic replicated the undisposed `Image` issue across 13 call sites.

**Recommendation:** Extract a small shared `RasterTexture` helper (encapsulating reusable `Image` + `ImageTexture` upload and disposal) and split `Main.cs` responsibilities into focused components (network/RPC bridge, input router, save manager, and view coordinator).

## Cross-module leads

- src/Crateris.Core/Content/PackageDownloads.cs:51-54 — PackageDownloads.Run awaits ContentInstaller.Download(...).ConfigureAwait(false) before looping to the next step and invoking starting?.Invoke(step) on a ThreadPool thread, causing cross-thread Godot UI mutations in FirstRunScreen.Fetch when any optional add-on is ticked. *(Accuracy review 1, L01-1: Same as GDS-04 / 01-01 (Accurate). Severity: Medium (Low defensible). In the findings list as F13 (fixed in `f01d9fb`).)*
- src/Crateris.Core/Systems/SystemGenerator.cs:68-76 — SolarSystem.Moons(int planet) lazily allocates _moons and _moons[planet] without synchronization, while OrbitView and PlanetsideView call PlanetSurfaces.Orbited/For on background Task.Run threads. *(Accuracy review 1, L01-2: Same as 12-08's `Moons` part (Not a defect). Severity: —. In the findings list's *Dropped* section.)*
- src/Crateris.Core/Comm/TalkView.cs:291 — TalkView.Decode accepts arbitrary script strings without validating against known conversation scripts, allowing malformed network payloads to trigger unhandled KeyNotFoundException in CommView.Show. *(Accuracy review 1, L01-3: Same as 01-07 (1) (Partly accurate). Severity: Low. In the findings list as F59 (fixed in `94fe4d2`).)*
- src/Crateris.Core/Net/SnapshotCodec.cs:465 — SnapshotCodec decodes ZoomRadius without checking > 0 for outer-system ships, which can cause DivideByZeroException in SystemView._Draw. *(Accuracy review 1, L01-4: Same as 01-07 (2) / 03-09, NET-05 family (Partly accurate). Severity: Low. In the findings list as F59 (fixed in `94fe4d2`).)*
- src/Crateris.Core/Session/HostSession.cs — Audit guest RPC handlers invoked by Main.cs (GuestStarbaseKey, GuestRename, GuestDiscard, GuestRevive, GuestPageTalk, GuestEncounterChoice) for validation of arbitrary/out-of-range integer or string arguments from untrusted peers. *(Accuracy review 1, L01-5: Inaccurate (nothing found). Severity: —. In the findings list's *Dropped* section.)*
