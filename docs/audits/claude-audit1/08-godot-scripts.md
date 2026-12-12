# Godot scripts (game/scripts)

Scope: `game/scripts/*.cs`, all 24 files, 6,863 lines: Main.cs (1,819), SystemView.cs (754, including SisScreen and OrbitView), ContentScreens.cs (519: first-run screen, content error screen, about screen, add-on rows), Options.cs (407), CreditsView.cs (338), StarbaseScreenView.cs, CommView.cs, SellingView.cs, EndingView.cs, PlanetsideView.cs (including StampTextures), EncounterView.cs, BattleScreenView.cs, HyperspaceView.cs, GivingView.cs, ReportView.cs, DevicesView.cs, FlightMenuView.cs, GameOverView.cs, RescueView.cs, RosterPanel.cs, UqmText.cs, HypnosisLogView.cs, BoxNoticeView.cs, SpriteTextures.cs. I followed calls into Core and Presentation (HostSession, HostSave, PackageDownloads, ContentInstaller, PlanetSurfaces, SystemCatalog, SystemSprites) only as far as I needed to judge this code.

Summary: the layer is thin and mostly careful. The views keep game logic out of Godot, draw only when something changes, mark themselves Broken and fall back to the status lines when the content can't be drawn, and guard each network handler (Authority RPCs for the host's messages, the raw-packet welcome taken only from peer 1, a remote sender id on every guest RPC). The background work (planet surfaces through Task.Run, UPnP) hands its results back to the main thread correctly, with one exception: the first-run download's per-step callback (GDS-04). The weak spot is the file I/O around the host's save. A save that doesn't load is never caught, so after any save-version bump the game starts to a dead screen (GDS-01). A save that can't be written is never caught either, and quitting then hangs (GDS-02). Writes aren't atomic, and a mistyped `--load` silently overwrites the default save (GDS-03). One drawing cache ignores the story, so the Chmmr world's shield stays drawn after the Chmmr are freed (GDS-05). The rest is low-severity robustness and per-frame allocation.

## Findings

### GDS-01: A save that won't load (an older save version, a damaged file) leaves the host on a dead screen at every start
- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High. Corrections: none (calling every bad save an `InvalidDataException` is slightly broad; the main cases are). Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F03 (fixed in `7e22585`), F74 (fixed in `f5254c6`).
- **Category:** robustness
- **Confidence:** Confirmed
- **Where:** game/scripts/Main.cs:522-527 (StartHost: `HostSession.Load(File.ReadAllText(load), ...)` with no try/catch); called from Main.cs:336-337 and 371-372 (PrepareContent and the first-run screen's Installed handler, through StartGame, Main.cs:490-493); src/Crateris.Core/World/HostSave.cs:380-386 (every bad save is an `InvalidDataException`, any version other than 19 included)
- **What:** StartHost loads the default save, `user://host-save.json`, whenever it exists and no testing start or `--save` is given. `HostSave.FromJson` refuses a save of another version and any unreadable JSON by throwing `InvalidDataException`, which nothing in Main catches. The exception escapes StartGame, and so `_Ready` or the first-run screen's signal handler. Godot's .NET glue logs it and carries on. By then `_player` exists but `_host` was never set: no world steps, no port is opened, no status is set, and the window shows an empty hyperspace with no message. `File.ReadAllText` failing (IOException, UnauthorizedAccessException) does the same. Nothing writes the file again (the autosave needs `_host`), so every later start fails the same way until the user finds and deletes the file in Godot's user folder. The same pattern covers every other non-`ContentPackageException` failure at startup: `SystemCatalog.Load` and `ShipDescriptions.Load` at Main.cs:130-131, and the data-folder loaders inside UseContent at Main.cs:401-404, which catches only `ContentPackageException`.
- **Failure scenario:** Play a game, so host-save.json is written at version 19. Update to a build where `HostSave.Version` is 20 (the format changes freely: docs/differences.md row 13 says "any other is refused"). Start the game: a blank screen, nothing on it saying why. A truncated save (see GDS-02) does the same.
- **Suggested fix:** Catch `InvalidDataException` and I/O errors around the load in StartHost. Show the reason (a notice, or a screen like ContentErrorScreen offering a new game), and move the bad file aside (host-save.json.bad) so the next autosave doesn't overwrite it unseen. Wrap StartGame's other loaders the same way, so a startup fault always reaches the screen and a headless run exits with a code.

### GDS-02: A save write that fails is never caught: quitting hangs, a bare `--save` filename always fails, and writes aren't atomic
- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium. Corrections: Says the game-over Enter (Main.cs:1370-1371) and the credits' end (1641-1642) hang, and the failure scenario says "pressing Enter at the game over does nothing". Wrong: by then `World.GameOver` holds, which means `GameLost` or `Won` (GameWorld.Battles.cs:626-631, LastBattle.cs:151-158). `SaveJson` is then null (HostSession.cs:131-132), so SaveGame does no I/O and Finish reaches Quit. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F08 (fixed in `1fc2db4`).
- **Category:** robustness
- **Confidence:** Confirmed
- **Where:** game/scripts/Main.cs:891-898 (SaveGame), 1747-1752 (Finish), 1223-1228 (autosave), 538-541 (SaveRequested), 1078-1079, 1723-1724
- **What:** SaveGame calls `Directory.CreateDirectory(Path.GetDirectoryName(_savePath)!)` and `File.WriteAllText` without handling errors.
  1. For `--save game.json` (a bare filename), `GetDirectoryName` returns `""`, and `Directory.CreateDirectory("")` throws `ArgumentException`, so every save fails.
  2. Finish sets `_finished = true` and then calls SaveGame. If that throws, `Quit` is never reached, and later calls to Finish return at once. The game-over Enter (Main.cs:1370-1371), `--quit-after`, `--quit-after-join` and the end of the credits (Main.cs:1641-1642) then never end the program; a headless test run hangs.
  3. The host's starbase "Save game" raises SaveRequested from inside `_host.StarbaseKey` (Main.cs:1078-1079). The exception aborts that frame's `_PhysicsProcess` before `_host.Step`, any other starbase keys taken that frame are lost, and the "This game isn't saved." notice never shows.
  4. `File.WriteAllText` truncates the file before writing. A crash or power loss during the autosave, which runs every 60 s, or during a full disk, leaves a partial save, which then triggers GDS-01. `LoadOrCreatePlayerId` (Main.cs:504-513) has the same non-atomic write; an empty `player-id.txt` gives the player id `""`.
- **Failure scenario:** `godot --path game -- --save mygame.json --quit-after 200` never exits. With a host whose save folder is read-only, pressing Enter at the game over does nothing.
- **Suggested fix:** Use `Path.GetDirectoryName(Path.GetFullPath(_savePath))`. Write to `path + ".tmp"`, then `File.Move(tmp, path, overwrite: true)`. Catch `IOException`, `UnauthorizedAccessException` and `ArgumentException` in SaveGame: log, return false (the starbase notice already says "This game isn't saved."), and let Finish go on to Quit.

### GDS-03: `--load` naming a missing file silently starts a new game, which then overwrites the default save
- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F09 (fixed in `7e22585`).
- **Category:** correctness
- **Confidence:** Confirmed
- **Where:** game/scripts/Main.cs:521-536, 296
- **What:** `load = _options.LoadPath ?? ...`; then `if (load != null && File.Exists(load))` loads, and otherwise falls through to `HostSession.New`, logging only "New game". A plain `--load` isn't a testing start, so `_keepDefaultSave` is false and `_savePath` is the default `user://host-save.json`. The first autosave (60 s), the window's close or Finish then writes the fresh game over the player's real default save. docs/handoff.md:14 records that `--load` without `--save` saves to the default file, but not that a mistyped path wipes it.
- **Failure scenario:** `godot --path game -- --load ~/saves/campain.json` (a typo) starts a new game without a word. A minute later host-save.json holds that new game, and the campaign that was in it is gone.
- **Suggested fix:** If `--load` names a file that doesn't exist, refuse it: a bad command line (exit 2), or a notice with nothing saved, rather than starting a new game.

### GDS-04: The first-run download's step callback touches Godot nodes from a thread-pool thread
- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium (Low would also be defensible: one-time first-run path). Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F13 (fixed in `f01d9fb`).
- **Category:** concurrency
- **Confidence:** Confirmed (the thread path); the exact symptom is engine-dependent
- **Where:** game/scripts/ContentScreens.cs:188-190 (`step => { _status.Text = ...; _bar.Value = 0; }`); src/Crateris.Core/Content/PackageDownloads.cs:47-54
- **What:** `PackageDownloads.Run` awaits each download with `.ConfigureAwait(false)`, so from the second step on the loop, and its `starting?.Invoke(step)`, runs on a thread-pool thread. FirstRunScreen's callback sets `Label.Text` and `ProgressBar.Value` on nodes in the live scene tree, which Godot doesn't allow off the main thread. Depending on the engine's thread guards, this logs errors and drops the redraw, or races the main thread on the controls' state. The `Progress<InstallProgress>` reports and the `await` continuation in `Fetch` are fine: both go back through Godot's SynchronizationContext.
- **Failure scenario:** First run, tick the 3DO music add-on and press Download. The content downloads (step 1, main thread). Then the add-on step starts on a pool thread and sets the label and bar from there.
- **Suggested fix:** Marshal in the callback (`Callable.From(...).CallDeferred()`, or capture `SynchronizationContext.Current` and Post), or drop `ConfigureAwait(false)` in `PackageDownloads.Run`. It's UI-facing orchestration, and ContentInstaller's own awaits can stay as they are.

### GDS-05: The system view's stamp cache ignores the story: the Chmmr world keeps its shield after the Chmmr are freed (and Spathiwa never gains one)
- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F12 (fixed in `42fbdc6`).
- **Category:** correctness
- **Confidence:** Confirmed
- **Where:** game/scripts/SystemView.cs:186, 269-270, 294-295 (the cache `_views` keyed by `(Star, Planet, Zoom)`), against 252 (`system = _systems.ForStory(...)[star]`); src/Crateris.Presentation/SystemSprites.cs:119-121 (the inner view draws the shield frame for a shielded planet); src/Crateris.Core/Systems/SystemGenerator.cs:210-211, 231-232
- **What:** Since stage 3c item 11, the systems follow the story (`SystemCatalog.ForStory`): CHMMR_UNLEASHED drops the Chmmr world's shield, and SPATHI_SHIELDED_SELVES raises Spathiwa's. SystemView rebuilds `system` from the snapshot's story every draw, but the stamps it draws are cached per star, planet and zoom for the whole session. The first view of an inner system (or of an outer one at a zoom) is drawn that way from then on, whatever the story does. OrbitView and PlanetsideView rebuild per visit and are unaffected.
- **Failure scenario:** A player flies into Procyon's inner system around the shielded Chmmr world (the shield frame is cached), then frees the Chmmr. Back in that inner system, the world is still drawn as the shield, although the orbit screen and the host treat it as unshielded. Spathiwa seen before SPATHI_SHIELDED_SELVES stays unshielded in the inner view the same way. Every client that saw the view before the change is affected until it restarts.
- **Suggested fix:** Add the `SystemStoryState` (or the `SolarSystem`'s generator) to the `_views` key, or clear `_views` whenever `SystemStoryState.Of(snapshot.Story, ...)` changes.

### GDS-06: UPnP opens a permanent port mapping on the router and never removes it
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: "UDP 5000-something": the default port is 24642 (Protocol.cs:249). Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F36 (fixed in `f7c79a1`).
- **Category:** robustness
- **Confidence:** Confirmed
- **Where:** game/scripts/Main.cs:648-660 (`upnp.AddPortMapping(port, port, "Attack on Crateris", "UDP")`), 1747-1818 (Finish has no cleanup)
- **What:** `AddPortMapping`'s default duration of 0 is a permanent lease, according to Godot's documentation. Nothing calls `DeletePortMapping`, whether in Finish, on the window's close or on exit. Every hosted session, including test runs that don't pass `--no-upnp`, leaves UDP 5000-something forwarded to this machine until the router reboots. Also, if the task faults, `t.Result` throws inside the continuation, and the failure is dropped without any status.
- **Failure scenario:** Host once on a laptop at home. The router forwards the port to that address indefinitely, including after the game has closed and to whichever device later gets the address.
- **Suggested fix:** Keep the `Upnp` object and call `DeletePortMapping(port, "UDP")` on quit (Finish and NotificationWMCloseRequest), or request a finite lease (for example 3600 s) and renew it while hosting. Check `t.IsFaulted` in the continuation.

### GDS-07: A connection that never sends a valid hello keeps one of the three guest slots indefinitely
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low (NET-01 has it as Medium; Low is right for an invite-only game). Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F10 (fixed in `ae42faf`).
- **Category:** networking
- **Confidence:** Confirmed (the path); whether it's hit depends on misbehaving clients
- **Where:** game/scripts/Main.cs:556 (`CreateServer(port, MaxPlayers - 1)`), 685-693; src/Crateris.Core/Session/HostSession.cs:676-677, 691-692 (a malformed hello returns null: no welcome, no disconnect)
- **What:** Only a refused welcome schedules `DisconnectPeer`. A peer that connects and sends nothing, or sends a hello the host can't read (`Hello` returns null), is never answered or dropped. ENet keeps a responsive idle peer alive, so the peer occupies one of the `MaxPlayers - 1` ENet slots for as long as it stays connected, and that many such peers fill the game for everyone else.
- **Failure scenario:** A client build with a broken hello encoder, or anything that opens an ENet connection to the port and idles, holds a slot. Real friends get "can't connect" with no word from the host.
- **Suggested fix:** Record `PeerConnected` times on the host, and disconnect a peer that has no welcome after a few seconds. Also answer a malformed hello with a refusal and let the peer go.

### GDS-08: `--join` can't take an IPv6 address
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F37 (fixed in `6b3ae10`).
- **Category:** correctness
- **Confidence:** Confirmed
- **Where:** game/scripts/Options.cs:267-278
- **What:** `--join` splits at the last `:`. `--join ::1` becomes address `":"`, port 1. `--join [::1]:5000` keeps the brackets in the address, which ENet's resolver doesn't accept. `--join fe80::1` (no port) takes `1` as the port. There is no way to join an IPv6 host by literal address.
- **Failure scenario:** A friend on an IPv6-only connection gives `--join 2001:db8::5` and gets "Could not connect to 2001:db8::5 / port 5" or similar.
- **Suggested fix:** Accept `[addr]:port`, stripping the brackets, and treat an address with more than one `:` and no brackets as an address with no port.

### GDS-09: The game-over fade and the captain's log cover a fixed 1024 x 768, not the window
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F38 (fixed in `888c374`).
- **Category:** correctness
- **Confidence:** Confirmed
- **Where:** game/scripts/GameOverView.cs:74, 99-105; game/scripts/HypnosisLogView.cs:32, 50; game/project.godot:13-14 (no stretch mode, so the window can be resized larger than the base viewport)
- **What:** Both views paint black over `Size = (1024, 768)`. EndingView and CreditsView use `GetViewportRect()`, and the fade rectangles in Main use FullRect anchors. In a maximised or enlarged window, the clear colour shows to the right of and below the game over's "fade to black" and the hypnosis log's black screen (not the game: Main's own background is a fixed 1024×768 `ColorRect`, `Main.cs:132`).
- **Failure scenario:** Maximise the window on a 1920 x 1080 screen and lose the flagship. The fade darkens only the top-left 1024 x 768.
- **Suggested fix:** Use `GetViewportRect().Size` in `_Draw`, as EndingView does.

### GDS-10: An encounter screen that can't be drawn is retried, and logged, every physics frame
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F39 (fixed in `3bb81ea`).
- **Category:** robustness
- **Confidence:** Confirmed
- **Where:** game/scripts/EncounterView.cs:134-140; Main.cs:1572-1573
- **What:** On failure, ShowEncounter sets `_drawnMeeting = null` and returns false, so the next frame tries the whole drawing again and calls `GD.PrintErr` again. That's 24 errors a second for as long as the encounter screen stays up. BattleScreenView, DevicesView, GivingView and RescueView latch a `Broken` flag (or remember the failure) for the same case.
- **Failure scenario:** A meeting with a race whose icons are missing from the content, or a well sheet that doesn't resolve, floods the log for the whole encounter choice.
- **Suggested fix:** Remember the failed meeting (its id and well) and return false without retrying until the meeting changes.

### GDS-11: Per-frame allocations in a few always-on paths
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/01-godot.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** performance
- **Confidence:** Confirmed (allocations); Plausible (the credits' hitch)
- **Where:** game/scripts/GivingView.cs:97-106, DevicesView.cs:89-96, RescueView.cs:72-75 (a new UqmCanvas, a font dictionary, the whole draw list and a `SequenceEqual` every physics frame while open); CommView.cs:174-251 and CreditsView.cs:278, 288-316 (the layout at :290; every subtitle laid out again on every render frame, five times for traced text); Main.cs:991-996 (LINQ over every battle snapshot on guests, only for the report's statistics); CreditsView.cs:110 (all 15 out-takes' talks run synchronously in the frame the credits start)
- **What:** None of these is large on its own, but they run at frame rate for the whole time a screen is open. The out-takes' synchronous run may show as a hitch at the victory.
- **Failure scenario:** GC churn while the giving screen, the Devices list or a talk is up, and a visible stall as the credits begin.
- **Suggested fix:** Redraw the giving, Devices and rescue boxes only when their inputs change (the trade's shown state, the cursor, the notice). Cache the subtitle layouts per text and position. Compute the battle statistics only when `--report` is given. Run the out-takes off the main thread or spread them across frames (they only need to be ready before each one's turn).

## Notes

Checked and found sound:
- **Network handlers.** Each host message to a guest is an `RpcMode.Authority` RPC, and the raw-packet welcome is accepted only `from == 1` (Main.cs:675). With Godot's server relay, a guest can't forge either. Every guest RPC passes `Multiplayer.GetRemoteSenderId()` to HostSession, never a player id the guest supplies. Decoding failures are caught around each received payload.
- **Disconnects.** `PeerDisconnected` goes to `HostSession.GuestLeft`, which clears the peer's per-guest send state. A guest that loses the host after the game's end keeps its end screens (Main.cs:919-935). The host's refused-newcomer disconnect timer is harmless if the peer has already gone (Godot only logs an error).
- **Background work.** OrbitView and PlanetsideView build surfaces with `Task.Run` and pick up the result on the main thread through `IsCompleted` and `GetResult`. The shared objects they use are made for this: `PlanetSurfaces` is documented thread-safe and uses ConcurrentDictionary and LazyInitializer, `SystemCatalog.ForStory` locks, and `SolarSystem.Moons`' lazy cache is a benign, deterministic race. UPnP runs on a task and returns through `CallDeferred`, which is thread-safe.
- **Content install.** Writes go to a `.part` file, which is hash-checked and then moved into place, and deleted on any failure or cancel. Only the add-on and content destinations under Godot's user folder are written. Cancel and Quit cancel the token. The first-run Installed handler guards against running twice.
- **Command line.** Any parse failure (FormatException, a missing value, a missing `:` part, which gives an IndexOutOfRangeException) is caught in `_Ready` and exits with 2. The message for `--start-orbit 220` (no planet) is an unhelpful "Index was outside the bounds of the array". Host-only options given with `--join` are silently ignored. The port range isn't checked, but a bad port only gives "Could not open port ... Playing solo" or "Could not connect".
- **Godot lifecycle.** No node is freed while still referenced: FirstRunScreen and the naming LineEdit are nulled as they're queued for freeing. Signal lambdas are attached to nodes that live as long as Main, so not disconnecting them is fine.

Not checked:
- Behaviour in an exported build. `DataDirectory()` uses `res://../data`, which depends on how `res://` globalises in an export.
- Whether ENet fragments large unreliable battle snapshots well under packet loss.
- The real thread-guard behaviour of Godot 4.7 for GDS-04. I didn't run the game.
