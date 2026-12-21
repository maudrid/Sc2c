# Handoff

Where the work stands, so the next session (on any computer) can pick it up. Keep it current: see the rule in `CLAUDE.md`. This is not a history; the plans' Progress sections and git hold that.

**Last updated:** 2026-12-21. 6b item 8 (the radar) is built, on the owner's go-ahead for item 8 alone (`a4362ea` and the commit after it); review round 1's four findings are fixed (the encounters kept through a star's entry spin, two stale docs, the portals' span tested) and round 2 is next. Its Progress row in `docs/plans/stage-6.md` has what was built, readings (ih)-(ij), the recording, the hand mutations and the checks. One decision waits on the owner (the port's menu keys, below). Item 7 (the map in the game) is done and reported.

## Where things are

- **Branch:** `claude/ac2c-coop-engine-setup-wuj7hq` on `github.com/maudrid/Sc2c`. Everything is pushed.
- **Plan being built:** `docs/plans/stage-6.md` (below). The endgame's plan, `docs/plans/endgame.md`, 11 items, is finished: all built and reviewed (each one's Progress row; item 9's row stops at its review round 4, its round 5's findings are in the plan's Decided bullet) and reported to the owner (items 1 to 8, 10 and 11 by their commits, rows 10 and 11 too; item 9 with its round 5 question, `9c9532d`, inferred from item 10's go-ahead following it); item 9's fifth-round findings fixed (`5ba0cb9`, the owner's word, 2026-12-19); item 11 accepted as it stands. Protocol 54 and save version 22 (since stage 6b item 4). **Stage 6 (`docs/plans/stage-6.md`)** is being built item by item: 6a done (items 1-9); 6b item 1 done; 6b item 2 done; 6b item 3 done; 6b item 4 done (five review rounds), reported; 6b item 5 done (five review rounds), reported; 6b item 6 done (three review rounds), reported; 6b item 7 done (five review rounds), reported.
- **The talks' recordings** are one file per script since item 1 (`tests/golden/talks-NAME.json`); `golden_uqm.py --only talks` writes them all (about 45 s) and they re-record byte for byte; `GOLDEN_TALKS=melnorm` (comma-separated) records only those scripts.
- **Debugging aid:** a UQM run of one recorded battle with every frame whole can be had with a small script on `tools/extract/golden_uqm.py`'s `BattleProgram` (build `battle`, `strings` and `images` with its `build`, then `run_race_battles` on the recorded input).
- **Last checks** (2026-12-21): 6b item 8's review round 1 fixes (`2d1fa15`): `run_tests.py --changed` (every topic) 4,003 passed, 0 failed; `tools/test_network.py` all 155 checks on the first run; the Godot build exit 0; three hand mutations, each caught. Item 8 as built: every topic (`run_tests.py`, with the content) 4,001 passed, 0 failed, 0 skipped; `tools/test_network.py`, all 155 checks on the first run (S joined at host frame 28, the limpets on the wire); the Godot build exit 0; eight hand mutations, each caught (`RadarTests` and `StarMapInGameTests`, 45 tests). The recordings `hyperspace-encounters.json` and `quasispace.json` re-record byte for byte with `radar-draw.json` (`golden_uqm.py --only radar-draw,hyperspace-encounters,quasispace`, about 20 s).
- **Headless runs:** always give the host a `--save` file or a `--saves` folder in a scratch folder. `--load` without `--save` saves to the loaded game's autosave in the saves folder (`user://saves/auto-<id>.json` unless `--saves DIR`) (a `--load` file that's missing or won't load quits with code 5, saving nothing), and `--start-fleet`, `--start-allied`, `--start-units` and the like without a `--start-*` place change the game the host loads (the newest autosave in the saves folder, `user://saves` or `--saves DIR`, or a new game if it has none, autosaved there).

## Open items

- **The audits' findings**, all fixed but the owner's questions F68 and F69 (answered: kept) and the Info items F70 and F71: `docs/audits/findings.md` (F01-F74, each with its source IDs; each fixed item with its commit). Its sources: Claude audit 1 (`docs/audits/claude-audit1/`), Gemini audit 1 (`docs/audits/gemini-audit1/`) and accuracy review 1 (`docs/audits/accuracy-review1/README.md`). The review's verdicts are folded into both audits' files (the owner's go-ahead, 2026-12-12): a line under each finding, a note after each Gemini lead.
- **Left for the later stages:** `docs/plans/endgame.md`'s "Left for the later stages" gathers what the endgame leaves, by the stage that owns it (the audio stage, the visual-fidelity pass, the star map and radar; the game menu and the main menu, built since in stage 6a, and the star map and radar in 6b), with what waits on the owner and what wasn't run by hand. It takes over from `docs/plans/stage-3c.md`'s "Left for the endgame", whose endgame part the endgame built (items 1 to 10) and whose other parts it carries.
- **`tools/test_network.py`'s limpets check** ("the VUX's limpets went on the wire") failed in 2 of 3 runs at endgame item 9's review rounds 3 and 4 (no limpet on any ship). Not item 9's doing: the real-time battle's course turns on the host's frame at guest S's join, the VUX limpeting the host's flagship (4 to 6 marks) whenever S joined by frame 44 and lasering it to death without one from frame 45, at `bfa9c4b` (before item 9) and at item 9's code alike; S, started a second after the host, joined at about frame 36 to 52 at both, at 45 or later in about two runs in five. Since review round 4 S starts half a second after the host (frames 24 to 37 in the runs tried, all with limpets) and the check says S's join frame (the endgame row's *Review round 4* has the counts). Watch it: it failed once more at 6b item 5's full run (2026-12-20) with S joining at frame 30, so an early join doesn't always bring limpets; the rerun passed (S at 32). Seen in the same scratch runs: S's connection through the lossy relay dropping mid-battle ("The host closed the game." on S, "guest-s left" on the host before S quit) in 3 of about 33 runs at item 9's code, 2 of them with two runs at once, none in about 45 at `bfa9c4b`; cause not found, and not seen in the network test's own runs: watch for it too.
- **Notices to everyone (the owner, 2026-11-21, question 6):** every player is told every notice (3b-1 item 9's Progress row, `differences.md` row 76). Watch in playtesting whether it's too much; if so, add a "near" rule (`GameWorld.IsNear` already says who's near).
- **Stage 3b-1's points still open**, by its items (each item's Progress row in `docs/plans/stage-3b.md`):
  - Item 12: `docs/how-to-try/stage-3b-1.md`'s meetings with a friend and the spheres' groups come from the tests and the plan's rules, not run by hand with two players (the network test covers joining).
  - Item 11: the encounter screen's menu and message line and the battle-won screen's status area are the status lines' (the port draws the space window only); the host's fleet ships aren't drawn in the battle-won screen's pick frame.
  - Item 9: the notices go in words over the battle notices' message (a message of their own when a client does more with them).
  - Item 2: the fleets' `crew_level`, `max_crew` and `max_energy` are the race's ship's, not kept per fleet; the fleets aren't sent to clients until there's a starmap (since 6b item 4 each tracked race's actual strength and centre is in the snapshot, `StorySnapshot.ActualSpheres`, all the map needs).
- **The port's menu keys (raised at 6b item 7's review round 1):** `Main.MenuKeyOf` (and the endings' `EndingKey`) make Space a Select and Backspace a Cancel for the port's menus, where UQM's `menu.key` has Space as Cancel (with Right Shift, Escape and Keypad-0) and Backspace as the text's own key; so since stage 2, not in `differences.md`. The star map uses `menu.key`'s bindings (`MenuKeyBindings.Of`). Whether to bring the menus to `menu.key` (or record the difference) is the owner's to say.
- The escorts' caps are placeholders to be set by playtesting (`design.md`'s open item).

Smaller items left for later stages are notes under the items that own them in the plans (`stage-3.md` for 3b and 3c; `stage-4b.md`'s notes for 3b; the Melnorme's trading for escorts is in `stage-3b.md`'s 3b-2 row).

## Owner's rules (2026-11-12)

- **A talk is the answerer's ship's.** The group as a whole starts the story; whoever answers speaks for it with their own ship (names, hold, crew, fuel), and when the replies pass on, the talk goes on with the new answerer's ship. An opening taken back takes back what the talks changed on each ship; a save during it is without them.
- **Only battle salvage is split**, between the players in the battle when it's won (online: a disconnect leaves the battle). The starbase's 2,500 RU go to the answerer; players can give units to each other.
- **A guest's talk gives to the host's fleet (2026-11-15).** A guest who talks to the commander can bring the Arilou's ships (and any talk's ships) into the host's fleet; only the fleet's worth counts as 0 for a guest.
- **No messages for the host's fleet (2026-11-15).** Stage 4b's item 9 built none for the pick, the shipyard's fleet actions or the roster: the host's game acts on its own world and guests have no fleet. The owner agreed; needed only if guests may act on the host's fleet or the host's game becomes a client of its own world.
- **No ranks.** Guests as "Commander" was considered and dropped: UQM's lines and voices say "Captain".

## Next step

The owner's order (2026-12-19): the fixes, then 6b item 2, then 6b item 3.

Done (2026-12-19): endgame item 9's round-5 findings (`5ba0cb9`, reviewed once: nothing held up) and the flaky reload check (`b940072`, `abdddcb`, `b3e32fb`: the reload loads the save without its encounters; a bad `--join` address checked to end within 48 frames of saying so), reviewed in three rounds, the third finding nothing.

**Next: 6b item 8's review round 2** (on round 1's fixes), then more rounds until one finds nothing, then report it; item 9 (the docs) on the owner's word only; and the owner's answer on the port's menu keys (*Decisions waiting*). Items 6 and 7 are done and reported.

6a is complete (items 1-9, each reviewed until a round found nothing, and reported; their Progress rows have the rounds and readings). 6b item 1 (the autopilot on the host) is done (`8409bfc`, `e7e2979`, save version 21), reviewed in four rounds and reported. The endgame plan's eleven items are built and reported. Stage 6 (`docs/plans/stage-6.md`: the menus, the star map and radar, audio, Super Melee) is named in `docs/design.md`'s build order; the visual-fidelity pass stays after it (don't start a plan unasked).

## Decisions waiting on the owner

- **The port's menu keys:** Space as Select and Backspace as Cancel in the port's menus, where `menu.key` has Space as Cancel (*Open items*, raised at 6b item 7's review round 1): bring them to `menu.key`, or record the difference?

## Left for later (the owner, 2026-11-13: visual fidelity is fixed later)

- **The flagship's spin back into hyperspace** (after a meeting, a crossing, or leaving a system: `hyper_transition`) isn't drawn: clients show the ship still at its facing while it spins in (the snapshot doesn't carry it), and their flight menu opens meanwhile, where UQM's has none (devices refused by the host; `differences.md` row 16). Carrying the spin in the snapshot would fix both (a protocol change).
- **The smooth zoom's scaling.** UQM's default smooth zoom scales stamps trilinearly (each frame blended with the next size's); the port scales by nearest pixels (sizes and places are UQM's, the pixels sharper). Porting the trilinear scaler (about 300 lines of `canvas.c`) waits for a visual-fidelity pass.
- **The alien's animations' pacing.** `AlienWindow.Update` (`src/Crateris.Presentation/AlienWindow.cs`) steps the communication screen's animations only once 21 ticks have passed, and always by 21, where UQM's `ProcessCommAnimations` passes the ticks that really went by (`commanim.c`): at a display rate that isn't a multiple of 40 every ambient animation runs slow, about a third at 60 Hz (the Talking Pet's strobe 2.2 s at 40 frames a second, about 2.9 s at 60 Hz). So since `340b727`; noted with 3b-2 item 10.
- **The minimap's place** (over the space window's bottom right corner) may move then too.

## Working agreements

- **Tests during review rounds (the owner, 2026-12-13):** targeted tests only (the topics or classes a fix touches; the network test only if the fix changes its flow); the full set (every topic and the network test) once a large item is complete (`CLAUDE.md`).
- **Stage 6's standing go-ahead (the owner, 2026-12-12):** "stop before doing the super melee": build 6a, 6b and 6c's items in order, each reviewed and reported, without waiting between them; stop before 6d and ask.
- **One item per go-ahead.** "Start item N" (or "push and start item N without me") covers that one item. When it's done, report and wait; don't push further items or start the next one unasked.
- **UQM's behaviour by default.** The project's practice is to do as UQM 0.8.0 does unless co-op needs otherwise; the owner said so for leaving a system and for the ship's velocity through a meeting (2026-11-30: "match UQM", "fix it to match UQM"). `differences.md` records what's different from UQM (its rows and change history): co-op's rules and placeholders (many the owner's decisions), the bug and crash fixes, and the built items' readings, some still waiting on the owner (*Decisions waiting*).
- **Placeholders for playtesting (the owner, 2026-11-29):** the clock's 45 s a game day (`--seconds-per-day`), the hyperspace encounters rolled every 5 s of real time (`GameSettings.SecondsPerEncounterRoll`), not on the days, and the Talking Pet's journey 5 game days, not UQM's 15 (`differences.md` rows 1, 67, 94).
- **Backlog:** guests' alien hulls (`design.md`, "Backlog"), not to be built now.
- **Push freely.** The owner said (2026-11-12) to push whenever; commit and push as work goes.
- **Mind the usage budget.** Each item has cost a builder subagent, up to five review rounds and an independent review (mutation testing and probes), often an hour or more of agents. Keep rounds short when they're only finding wording, and say what's running.
- **Bisecting the findings' fixes:** F40's commit `29a2d9a` carries F41's test, which uses F41's `expectedSize` parameter, so its tests don't build on their own (`src/` does); skip it in a bisect.
- **A timing flake:** `SnapshotCodecTests`' encoding-time check (`EncodingDoesntAllocateAndBothWaysTakeMicroseconds`) failed once (17.9 µs against its 15) and passed on the rerun; rerun before chasing it.
- **Loop guards are mutation-tested in a cage.** A test run with a loop guard taken out (and the random's tracing on) ate all memory and took the machine down (2026-12-12). Run such a mutation only in a scratch clone, as `(export DOTNET_GCHeapHardLimit=0x40000000; timeout -k 5 120 dotnet test ...)`, and tell reviewers the same.
- **Restore a hand mutation with a fresh timestamp.** A file put back with `mv` or `cp -p` from a backup keeps the backup's time, older than the build of its mutation, so the next build keeps the mutated assembly (seen 2026-12-19: a test failed in `--changed` until the files were touched); `git checkout` and a plain `cp` write a fresh one. `touch` the restored files before the next run.
- **The shared machine's lock:** heavy runs (`run_tests.py`, `dotnet test`, `test_network.py`, the Godot build, the recorders) go one at a time under `flock -o /tmp/claude-heavy-tests.lock ...`. Use `-o`: without it the build servers `dotnet` starts (`VBCSCompiler`, MSBuild's reused nodes) inherit the lock and hold it after the run ends, so every other run waits for good (seen 2026-12-21; `MSBUILDDISABLENODEREUSE=1` and `--disable-build-servers` keep them from lingering).
- **Subagents get cut off.** Builders sometimes hand back mid-loop; their reviewer may still be running and leave a mutated file in the tree. Check `git status` and running agents before going on, and have the reviewer finish and restore rather than reverting its files yourself.

## Setting up on another computer

- **Commit identity:** this repo's commits are `Claude <noreply@anthropic.com>`, set in the repo's local git config. In a fresh clone run `git config user.name Claude` and `git config user.email noreply@anthropic.com` before committing. Don't change the global identity.
- **Commit trailer:** end commit messages with the `Co-Authored-By` line the session gives for its model (since 2026-11-24's model change: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`).
- **Toolchain:** .NET 8 SDK and Godot 4 mono. Set `GODOT` to the mono build for `tools/test_network.py`.
- **UQM content:** never committed. The game downloads it on first start into Godot's user folder (on Linux `~/.local/share/godot/app_userdata/Attack on Crateris/content/uqm-0.8.0-content.uqm`). Point `CRATERIS_CONTENT` at it for tests and headless runs (`docs/how-to-try/content-stage.md`).
- **UQM 0.8.0 source:** expected beside the repo at `../uqm-0.8.0/sc2`, for the golden recorders and data checks (a recording's `_source.commit` is null from the release tarball: record from a git checkout of `https://git.code.sf.net/p/sc2/uqm` at `199e3748cc41b688a65601e3b7b2a74bdb2c917c`, the same files, so it's kept: clone it into a scratch folder, check out that commit and pass its `sc2` folder as `--uqm`) (`golden_uqm.py --uqm PATH --content PACKAGE --only NAME,...`; `--only battle-races` takes about two minutes).
- **Commands:**
  - tests: `python3 tools/run_tests.py` (`--changed` while working; `--map` to remake `tests/topic-map.json`)
  - build: `dotnet build game/Crateris.Game.csproj`
  - data checks: `UQM_SC2=$(realpath ../uqm-0.8.0/sc2) python3 tools/extract/test_data.py`
  - network: `python3 tools/test_network.py`
