# Handoff

Where the work stands, so the next session (on any computer) can pick it up. Keep it current: see the rule in `CLAUDE.md`. This is not a history; the plans' Progress sections and git hold that.

**Last updated:** 2026-12-19. 6b item 3 (the star map's model) is done and reported: reviewed in three rounds (round 1's four findings and round 2's two fixed; round 3 found nothing). Item 4 waits on the owner's word. 6b item 2 (the autopilot on the wire) is done and reported: reviewed in four rounds (none found a code bug; the fourth found nothing). The owner answered every decision that was waiting (2026-12-19): 6a item 8's (fb) kept; the endgame's readings (bf) to (bz) all kept; the findings list's, accuracy review 1's, endgame item 11's and the stage-6 plan's (`f4d0657`) unreviewed last fixes accepted as they stand; endgame item 9's two round-5 findings to be fixed and reviewed once; the flaky network check to be fixed now; then 6b item 2 (the autopilot on the wire). 6a is done (items 1-9); 6b item 1 is done and reported.

## Where things are

- **Branch:** `claude/ac2c-coop-engine-setup-wuj7hq` on `github.com/maudrid/Sc2c`. Everything is pushed.
- **Plan being built:** `docs/plans/stage-6.md` (below). The endgame's plan, `docs/plans/endgame.md`, 11 items, is finished: all built and reviewed (each one's Progress row; item 9's row stops at its review round 4, its round 5's findings are in the plan's Decided bullet) and reported to the owner (items 1 to 8, 10 and 11 by their commits, rows 10 and 11 too; item 9 with its round 5 question, `9c9532d`, inferred from item 10's go-ahead following it); item 9's fifth-round findings fixed (`5ba0cb9`, the owner's word, 2026-12-19); item 11 accepted as it stands. Protocol 53 (since stage 6b item 2), save version 21 (since stage 6b item 1). **Stage 6 (`docs/plans/stage-6.md`)** is being built item by item: 6a done (items 1-9); 6b item 1 done; 6b item 2 done; 6b item 3 done.
- **The talks' recordings** are one file per script since item 1 (`tests/golden/talks-NAME.json`); `golden_uqm.py --only talks` writes them all (about 45 s) and they re-record byte for byte; `GOLDEN_TALKS=melnorm` (comma-separated) records only those scripts.
- **Debugging aid:** a UQM run of one recorded battle with every frame whole can be had with a small script on `tools/extract/golden_uqm.py`'s `BattleProgram` (build `battle`, `strings` and `images` with its `build`, then `run_race_battles` on the recorded input).
- **Last checks** (2026-12-19): 6b item 3's review round 3 (on `d88ae77`): `StarMapScreenTests`, `TextEntryTests` and the save screen's, 117 passed, nothing found. Round 2's fixes: `run_tests.py --changed` (every topic), 3,831 passed, 0 failed, 0 skipped; `tests/golden/starmap.json` re-recorded from the UQM checkout (51 scenarios, the 50 before byte for byte the same); the new scenario mutation-checked (caught). Round 1's fixes: `run_tests.py --changed` (every topic), 3,830 passed, 0 failed, 0 skipped; `tests/golden/starmap.json` re-recorded from the UQM checkout (50 scenarios, the 45 before unchanged); each new test mutation-checked (caught). 6b item 3 as built: every topic, 3,823 passed, 0 failed, 0 skipped; `tools/test_network.py`, all 152 checks (twice); `StarMapScreenTests` 48 passed. Before: after 6b item 2's review round 2 nits (`df422f6`): `tools/test_network.py`, all 152 checks (J at 4320:4281); `AutopilotOrderTests` 11 passed after round 1's. 6b item 2 as built: every topic, 3,770 passed, 0 failed, 0 skipped; `tools/test_network.py`, all 152 checks (its three new autopilot checks among them). Before: `tools/test_network.py`, all 150 checks, at `b940072`; every topic, 3,756 passed, at `5ba0cb9`.
- **Headless runs:** always give the host a `--save` file or a `--saves` folder in a scratch folder. `--load` without `--save` saves to the loaded game's autosave in the saves folder (`user://saves/auto-<id>.json` unless `--saves DIR`) (a `--load` file that's missing or won't load quits with code 5, saving nothing), and `--start-fleet`, `--start-allied`, `--start-units` and the like without a `--start-*` place change the game the host loads (the newest autosave in the saves folder, `user://saves` or `--saves DIR`, or a new game if it has none, autosaved there).

## Open items

- **The audits' findings**, all fixed but the owner's questions F68 and F69 (answered: kept) and the Info items F70 and F71: `docs/audits/findings.md` (F01-F74, each with its source IDs; each fixed item with its commit). Its sources: Claude audit 1 (`docs/audits/claude-audit1/`), Gemini audit 1 (`docs/audits/gemini-audit1/`) and accuracy review 1 (`docs/audits/accuracy-review1/README.md`). The review's verdicts are folded into both audits' files (the owner's go-ahead, 2026-12-12): a line under each finding, a note after each Gemini lead.
- **Left for the later stages:** `docs/plans/endgame.md`'s "Left for the later stages" gathers what the endgame leaves, by the stage that owns it (the audio stage, the visual-fidelity pass, the star map and radar; the game menu and the main menu, built since in stage 6a), with what waits on the owner and what wasn't run by hand. It takes over from `docs/plans/stage-3c.md`'s "Left for the endgame", whose endgame part the endgame built (items 1 to 10) and whose other parts it carries.
- **`tools/test_network.py`'s limpets check** ("the VUX's limpets went on the wire") failed in 2 of 3 runs at endgame item 9's review rounds 3 and 4 (no limpet on any ship). Not item 9's doing: the real-time battle's course turns on the host's frame at guest S's join, the VUX limpeting the host's flagship (4 to 6 marks) whenever S joined by frame 44 and lasering it to death without one from frame 45, at `bfa9c4b` (before item 9) and at item 9's code alike; S, started a second after the host, joined at about frame 36 to 52 at both, at 45 or later in about two runs in five. Since review round 4 S starts half a second after the host (frames 24 to 37 in the runs tried, all with limpets) and the check says S's join frame (the endgame row's *Review round 4* has the counts). Watch it. Seen in the same scratch runs: S's connection through the lossy relay dropping mid-battle ("The host closed the game." on S, "guest-s left" on the host before S quit) in 3 of about 33 runs at item 9's code, 2 of them with two runs at once, none in about 45 at `bfa9c4b`; cause not found, and not seen in the network test's own runs: watch for it too.
- **Notices to everyone (the owner, 2026-11-21, question 6):** every player is told every notice (3b-1 item 9's Progress row, `differences.md` row 76). Watch in playtesting whether it's too much; if so, add a "near" rule (`GameWorld.IsNear` already says who's near).
- **Stage 3b-1's points still open**, by its items (each item's Progress row in `docs/plans/stage-3b.md`):
  - Item 12: `docs/how-to-try/stage-3b-1.md`'s meetings with a friend and the spheres' groups come from the tests and the plan's rules, not run by hand with two players (the network test covers joining).
  - Item 11: the encounter screen's menu and message line and the battle-won screen's status area are the status lines' (the port draws the space window only); the host's fleet ships aren't drawn in the battle-won screen's pick frame; the encounters' radar blips aren't drawn (the port has no hyperspace radar: the star map's stage).
  - Item 9: the notices go in words over the battle notices' message (a message of their own when a client does more with them).
  - Item 2: the fleets' `crew_level`, `max_crew` and `max_energy` are the race's ship's, not kept per fleet; the fleets aren't sent to clients until there's a starmap.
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

**Next: 6b item 4** (the spheres' walk as the map opens), on the owner's word only. 6b item 3 (the star map's model) is done (`4d60422`, `aded39b`; fixes `e7261f9`, `d88ae77`), reviewed in three rounds (the third found nothing) and reported; its Progress row has what was built, the recorder's 51 scenarios, readings (gd)-(gm) and the rounds; differences row B4 what stays different. The recording comes from the UQM checkout (`golden_uqm.py --uqm <checkout>/sc2 --content ... --only starmap`, about 20 s). 6b item 2 (the autopilot on the wire) is done (`f0f7471`, `5f2c39e`, protocol 53), reviewed in four rounds (fixes `18b371e`, `df422f6`, `96bcc7e`; the fourth found nothing) and reported; its Progress row has the rounds and readings (fv)-(gc), and item 7's text now carries round 1's note on a Closed refused under a pause.

6a is complete (items 1-9, each reviewed until a round found nothing, and reported; their Progress rows have the rounds and readings). 6b item 1 (the autopilot on the host) is done (`8409bfc`, `e7e2979`, save version 21), reviewed in four rounds and reported. The endgame plan's eleven items are built and reported. Stage 6 (`docs/plans/stage-6.md`: the menus, the star map and radar, audio, Super Melee) is named in `docs/design.md`'s build order; the visual-fidelity pass stays after it (don't start a plan unasked).

## Decisions waiting on the owner

None (the owner answered them all, 2026-12-19: *Last updated*).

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
