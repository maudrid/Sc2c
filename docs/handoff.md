# Handoff

Where the work stands, so the next session (on any computer) can pick it up. Keep it current: see the rule in `CLAUDE.md`. This is not a history; the plans' Progress sections and git hold that.

**Last updated:** 2026-12-23. Stage 6 is finished: 6d item 10 (docs), its last, is done and reviewed. No decision waits on the owner.

## Where things are

- **Branch:** `claude/ac2c-coop-engine-setup-wuj7hq` on `github.com/maudrid/Sc2c`. Everything is pushed.
- **Plan being finished:** `docs/plans/stage-6.md` (below). The endgame's plan, `docs/plans/endgame.md`, 11 items, is finished: all built and reviewed (each one's Progress row; item 9's row stops at its review round 4, its round 5's findings are in the plan's Decided bullet) and reported to the owner (items 1 to 8, 10 and 11 by their commits, rows 10 and 11 too; item 9 with its round 5 question, `9c9532d`, inferred from item 10's go-ahead following it); item 9's fifth-round findings fixed (`5ba0cb9`, the owner's word, 2026-12-19); item 11 accepted as it stands. Protocol 58 (since stage 6d item 9) and save version 22 (since stage 6b item 4). **Stage 6 (`docs/plans/stage-6.md`)** is all built: 6a, 6b and 6c (items 1-9 each) and 6d items 1-9 done, reviewed and reported; 6d item 10 (the docs) built, in review. Its Progress rows have the rounds.
- **The talks' recordings** are one file per script since item 1 (`tests/golden/talks-NAME.json`); `golden_uqm.py --only talks` writes them all (about 45 s) and they re-record byte for byte; `GOLDEN_TALKS=melnorm` (comma-separated) records only those scripts.
- **Debugging aid:** a UQM run of one recorded battle with every frame whole can be had with a small script on `tools/extract/golden_uqm.py`'s `BattleProgram` (build `battle`, `strings` and `images` with its `build`, then `run_race_battles` on the recorded input).
- **Last checks** (2026-12-23): 6d item 10, at `b02aade8` (only docs since): `run_tests.py` (every topic, all three content variables) 4,759 passed, 0 failed, 0 skipped; the whole network test 202 checks passed; the Godot build exit 0.
- **Sound in runs:** headless runs play nothing (the logging backend; the report's `audio` says what would play); a windowed run under Xvfb takes `--audio-driver Dummy` so nothing sounds on the laptop.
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
  - Item 2: the fleets' `crew_level`, `max_crew` and `max_energy` are the race's ship's, not kept per fleet.
- **The sound hasn't been listened to:** every check is by logs, tests against UQM's code and the Dummy driver; `docs/how-to-try/audio.md` lists what the owner's ears should judge first.
- **Super Melee hasn't been played by people:** two at one keyboard, or friends over a real network (it was driven by scripts and by simulated keys under Xvfb). With four computers, two players at each and very long names, the line of names can wrap over the setup screen's title.
- **A damaged add-on of exactly the official size** can't be downloaded again from F1, which goes by the size and says it's here (`ContentScreens.cs`, `AddonRow.Refresh`); Setup says it couldn't be opened. Until it's fixed the player deletes the file by hand.
- The escorts' caps are placeholders to be set by playtesting (`design.md`'s open item).

Smaller items left for later stages are notes under the items that own them in the plans (`stage-3.md` for 3b and 3c; `stage-4b.md`'s notes for 3b; the Melnorme's trading for escorts is in `stage-3b.md`'s 3b-2 row).

## Owner's rules (2026-11-12)

- **A talk is the answerer's ship's.** The group as a whole starts the story; whoever answers speaks for it with their own ship (names, hold, crew, fuel), and when the replies pass on, the talk goes on with the new answerer's ship. An opening taken back takes back what the talks changed on each ship; a save during it is without them.
- **Only battle salvage is split**, between the players in the battle when it's won (online: a disconnect leaves the battle). The starbase's 2,500 RU go to the answerer; players can give units to each other.
- **A guest's talk gives to the host's fleet (2026-11-15).** A guest who talks to the commander can bring the Arilou's ships (and any talk's ships) into the host's fleet; only the fleet's worth counts as 0 for a guest.
- **No messages for the host's fleet (2026-11-15).** Stage 4b's item 9 built none for the pick, the shipyard's fleet actions or the roster: the host's game acts on its own world and guests have no fleet. The owner agreed; needed only if guests may act on the host's fleet or the host's game becomes a client of its own world.
- **No ranks.** Guests as "Commander" was considered and dropped: UQM's lines and voices say "Captain".

## Next step

**Next:** nothing is under way. The owner's go-ahead of 2026-12-21 ended with stage 6: start nothing after it unasked. What the plans leave is the visual-fidelity pass (no plan yet); the owner's playtesting comes with whatever it finds.

## Decisions waiting on the owner

None.

## Left for later (the owner, 2026-11-13: visual fidelity is fixed later)

- **The flagship's spin back into hyperspace** (after a meeting, a crossing, or leaving a system: `hyper_transition`) isn't drawn: clients show the ship still at its facing while it spins in (the snapshot doesn't carry it), and their flight menu opens meanwhile, where UQM's has none (devices refused by the host; `differences.md` row 16). Carrying the spin in the snapshot would fix both (a protocol change).
- **The smooth zoom's scaling.** UQM's default smooth zoom scales stamps trilinearly (each frame blended with the next size's); the port scales by nearest pixels (sizes and places are UQM's, the pixels sharper). Porting the trilinear scaler (about 300 lines of `canvas.c`) waits for a visual-fidelity pass.
- **The alien's animations' pacing.** `AlienWindow.Update` (`src/Crateris.Presentation/AlienWindow.cs`) steps the communication screen's animations only once 21 ticks have passed, and always by 21, where UQM's `ProcessCommAnimations` passes the ticks that really went by (`commanim.c`): at a display rate that isn't a multiple of 40 every ambient animation runs slow, about a third at 60 Hz (the Talking Pet's strobe 2.2 s at 40 frames a second, about 2.9 s at 60 Hz). So since `340b727`; noted with 3b-2 item 10.
- **The minimap's place** (over the space window's bottom right corner) may move then too.

## Working agreements

- **Tests during review rounds (the owner, 2026-12-13):** targeted tests only (the topics or classes a fix touches; the network test only if the fix changes its flow); the full set (every topic and the network test) once a large item is complete (`CLAUDE.md`).
- **Avoid the network test where possible (the owner, 2026-12-22: it takes a long time):** `tools/test_network.py` isn't run in review rounds, nor by builders and reviewers unless told to. A change to a flow it covers is checked by running that one scenario (`--only NAME`). The whole test runs at most once an item, after the last round's fixes, and only for an item that changes the wire, the sessions' flow or the test itself; other items wait for the next such run, at the latest the end of 6c and of 6d. This narrows the full set above and in `CLAUDE.md`.
- **Stage 6's go-ahead (the owner, 2026-12-21):** "start with stage 6c and complete all of stage 6": build 6c's and 6d's items in order (6c 1-9, then 6d 1-10), each reviewed until a round finds nothing (the full set after an M or larger item) and reported, without waiting between them. The grant ends with stage 6; the visual-fidelity pass or any other plan isn't started unasked. (It replaces 2026-12-12's "stop before doing the super melee" and the one-item go-aheads of 6b.)
- **One item per go-ahead** outside such a grant: "Start item N" covers that one item. When it's done, report and wait.
- **UQM's behaviour by default.** The project's practice is to do as UQM 0.8.0 does unless co-op needs otherwise; the owner said so for leaving a system and for the ship's velocity through a meeting (2026-11-30: "match UQM", "fix it to match UQM"). `differences.md` records what's different from UQM (its rows and change history): co-op's rules and placeholders (many the owner's decisions), the bug and crash fixes, and the built items' readings, some still waiting on the owner (*Decisions waiting*).
- **Placeholders for playtesting (the owner, 2026-11-29):** the clock's 45 s a game day (`--seconds-per-day`), the hyperspace encounters rolled every 5 s of real time (`GameSettings.SecondsPerEncounterRoll`), not on the days, and the Talking Pet's journey 5 game days, not UQM's 15 (`differences.md` rows 1, 67, 94).
- **Backlog:** guests' alien hulls (`design.md`, "Backlog"), not to be built now.
- **Push freely.** The owner said (2026-11-12) to push whenever; commit and push as work goes.
- **Mind the usage budget.** Each item has cost a builder subagent, up to five review rounds and an independent review (mutation testing and probes), often an hour or more of agents. Keep rounds short when they're only finding wording, and say what's running.
- **Bisecting the findings' fixes:** F40's commit `29a2d9a` carries F41's test, which uses F41's `expectedSize` parameter, so its tests don't build on their own (`src/` does); skip it in a bisect.
- **Timing flakes:** `HyperEncounterTests.ANewGroupItsRollerCantPlaceGoes` (10 s of real time) timed out once with another project's tests loading the machine (2026-12-22) and passed on the rerun. `SnapshotCodecTests`' encoding-time check (`EncodingDoesntAllocateAndBothWaysTakeMicroseconds`) failed once (17.9 µs against its 15) and passed on the rerun; rerun before chasing it.
- **Loop guards are mutation-tested in a cage.** A test run with a loop guard taken out (and the random's tracing on) ate all memory and took the machine down (2026-12-12). Run such a mutation only in a scratch clone, as `(export DOTNET_GCHeapHardLimit=0x40000000; timeout -k 5 120 dotnet test ...)`, and tell reviewers the same.
- **Restore a hand mutation with a fresh timestamp.** A file put back with `mv` or `cp -p` from a backup keeps the backup's time, older than the build of its mutation, so the next build keeps the mutated assembly (seen 2026-12-19: a test failed in `--changed` until the files were touched); `git checkout` and a plain `cp` write a fresh one. `touch` the restored files before the next run.
- **The shared machine's lock:** heavy runs (`run_tests.py`, `dotnet test`, `test_network.py`, the Godot build, the recorders) go one at a time under `flock -o /tmp/claude-heavy-tests.lock ...`. Use `-o`: without it the build servers `dotnet` starts (`VBCSCompiler`, MSBuild's reused nodes) inherit the lock and hold it after the run ends, so every other run waits for good (seen 2026-12-21; `MSBUILDDISABLENODEREUSE=1` and `--disable-build-servers` keep them from lingering).
- **Subagents get cut off.** Builders sometimes hand back mid-loop; their reviewer may still be running and leave a mutated file in the tree. Check `git status` and running agents before going on, and have the reviewer finish and restore rather than reverting its files yourself.

## Setting up on another computer

- **Commit identity:** this repo's commits are `Claude <noreply@anthropic.com>`, set in the repo's local git config. In a fresh clone run `git config user.name Claude` and `git config user.email noreply@anthropic.com` before committing. Don't change the global identity.
- **Commit trailer:** end commit messages with the `Co-Authored-By` line the session gives for its model.
- **Toolchain:** .NET 8 SDK and Godot 4 mono. Set `GODOT` to the mono build for `tools/test_network.py`.
- **UQM content:** never committed. The game downloads it on first start into Godot's user folder (on Linux `~/.local/share/godot/app_userdata/Attack on Crateris/content/uqm-0.8.0-content.uqm`). Point `CRATERIS_CONTENT` at it for tests and headless runs (`docs/how-to-try/content-stage.md`). The official 3DO add-ons (since stage 6c item 1), also never committed: `uqm-0.8.0-voice.uqm` and `uqm-0.8.0-3domusic.uqm` (from `OfficialPackages`' SourceForge addresses, or the game's first-run and about screens, into the same folder; check each one's size and SHA-256 against `OfficialPackages`); point `CRATERIS_VOICE` and `CRATERIS_MUSIC` at them (a file or its folder) for their tests, which are skipped without them; `run_tests.py --map` needs all three set.
- **UQM 0.8.0 source:** expected beside the repo at `../uqm-0.8.0/sc2`, for the golden recorders and data checks (a recording's `_source.commit` is null from the release tarball: record from a git checkout of `https://git.code.sf.net/p/sc2/uqm` at `199e3748cc41b688a65601e3b7b2a74bdb2c917c`, the same files, so it's kept: clone it into a scratch folder, check out that commit and pass its `sc2` folder as `--uqm`) (`golden_uqm.py --uqm PATH --content PACKAGE --only NAME,...`; `--only battle-races` takes about two minutes).
- **Commands:**
  - tests: `python3 tools/run_tests.py` (`--changed` while working; `--map` to remake `tests/topic-map.json`)
  - build: `dotnet build game/Crateris.Game.csproj`
  - data checks: `UQM_SC2=$(realpath ../uqm-0.8.0/sc2) python3 tools/extract/test_data.py`
  - network: `python3 tools/test_network.py` (about a minute and a half, its scenarios side by side; `--list` names them, `--only NAME[,NAME]` runs some alone, `--jobs N` sets how many Godot processes run at once)
