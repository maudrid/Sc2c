# Handoff

Where the work stands, so the next session (on any computer) can pick it up. Keep it current: see the rule in `CLAUDE.md`. This is not a history; the plans' Progress sections and git hold that.

**Last updated:** 2026-12-08. Endgame item 9 (the intro) built (the owner's go-ahead of 2026-12-07, item 9 alone; its Progress row in `docs/plans/endgame.md`, its try-out in `docs/how-to-try/endgame.md`); review rounds 1 and 2 found seven things each, round 3 five, round 4 nine (among them the network test's limpets check failing by its guest's join timing), all fixed (the row's *Review round 1* to *Review round 4*); round 5 found two more, not fixed: the five rounds are spent, so it waits on the owner (*Decisions waiting*). Item 8's readings, item 9's and the network checks' question wait on the owner.

## Where things are

- **Branch:** `claude/ac2c-coop-engine-setup-wuj7hq` on `github.com/maudrid/Sc2c`. Everything is pushed.
- **Plan being built:** `docs/plans/endgame.md` (every question answered by the owner 2026-11-29), 11 items. Items 1 to 8 are built, reviewed and reported (each one's Progress row). **Item 9 (the intro)** is built (the owner's go-ahead of 2026-12-07), review rounds 1 to 4's fixes in (round 3's: `6ea9e44`, `987c288`, `854f99e` and `a1fa007`; round 4's: `2ccc85c` and `3581753`); round 5 found two things, left for the owner (*Decisions waiting*). Item 10 waits on its go-ahead. Protocol 47, save version 19.
- **The talks' recordings** are one file per script since item 1 (`tests/golden/talks-NAME.json`); `golden_uqm.py --only talks` writes them all (about 45 s) and they re-record byte for byte; `GOLDEN_TALKS=melnorm` (comma-separated) records only those scripts.
- **Debugging aid:** a UQM run of one recorded battle with every frame whole can be had with a small script on `tools/extract/golden_uqm.py`'s `BattleProgram` (build `battle`, `strings` and `images` with its `build`, then `run_race_battles` on the recorded input).
- **Last checks** (endgame item 9's review round 4, 2026-12-08, at `2ccc85c`): all 16 topics, 3,395 passed, 0 failed, 0 skipped, with the content set; the game build with the two long-standing warnings; `tools/test_network.py` twice: 93 of 94 checks both times, the one failing "host's flagship is where the save left it" (the Slylandro probe meeting the host after the load, `host2.log`, both times: *Open items*), the limpets check passing (6 and 5 marks, S joining at host frames 37 and 32) and Z's let-go check passing; the topic map not remade (no new file).
- **Headless runs:** always give the host a `--save` file in a scratch folder. `--load` without `--save` goes on saving to the default `host-save.json`, and `--start-fleet`, `--start-allied`, `--start-units` and the like without a `--start-*` place change the default game.

## Open items

- **Left for the endgame and later stages:** `docs/plans/stage-3c.md`'s "Left for the endgame" section gathers what stages 3b and 3c left open, sorted by the stage that owns each. Its endgame part is built by endgame items 1 to 9 but for the credits and the out-takes, endgame item 10: the scripts' `OUT_TAKES` branches are reached only by `TalkActivity.WonLastBattle`, which nothing sets yet. The rest is the star map's, the game menu's, the audio stage's and the visual-fidelity pass's.
- `tools/test_network.py`'s check "host's flagship is where the save left it" fails now and then: most often a Slylandro probe kept in the first session's save meeting the host after the load (`host2.log`: "host meets a group of 1 Slylandro ship"; when it reaches the host depends on the real-time joins), once (2026-12-07, `ca99b5d`) the reloaded flagship 88 units north of the save's place, which looks like coasting between the save and the quit. The owner (2026-12-04): leave it, act only if it fails again. It has failed again: at `ca99b5d` (once in two runs), at endgame item 9's review round 2 (2026-12-08, the probe, once in one run) and at its review round 4 (the probe, in both runs). Put to the owner (*Decisions waiting*).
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

Wait for the owner: whether to fix review round 5's two findings on endgame item 9 (*Decisions waiting*) and review again past the five rounds, or accept item 9 as it stands; then the go-ahead for item 10.

## Decisions waiting on the owner

- **Endgame item 9's review round 5** (on `2ccc85c` and `3581753`, the fifth and last round `CLAUDE.md` allows) found two things, not fixed: (1) `game/scripts/Main.cs` `Fail` (~1017): a create-client error (`--join` to a bad address, testing with `--quit-after`/`--report`) counts as a refused client still connected, because Godot's default offline peer reports connected, so the run quits 5 s after the error instead of 1 s (testing only; the 5 s cap holds); a fix is to set the wait only on the refusal (the Leave welcome); (2) `tools/test_network.py` (~541-547): the comment's join-frame ranges (about 30 to 37 at 0.5 s, 39 to 48 at 1 s) disagree with the commit message, this file and the endgame row (24 to 37; 36 to 52). Fix both and review again past five rounds, or accept item 9 as it stands?
- **Endgame item 8's readings** (its Progress row): (bf) the transition's blend is the port's arithmetic (UQM leaves it to its SDL/OpenGL backend); (bg) a transition's steps show at the client's 24 frames a second, about one in four of its 55; (bh) a headless client logs and reports each line put up; (bi) the words drawn pixel for pixel on the 320×240 screen and scaled with it, as (ba); (bj) a plain file named in `FONT` gives no font, where UQM 0.8.0 apparently crashes (a zip would give a font in UQM; no shipped script names either, and the content has no zip).
- **Endgame item 9's readings** (its Progress row; for the owner, once reported): (bk) the host's intro holds the world under the host's pause, the pause key refused meanwhile; (bl) no intro for a loaded game or a testing start, `--skip-intro` for testing; (bm) the guest's client says whether its first join plays the intro; (bn) a player watching their intro holds a seat but has no ship, snapshot or save, sent only the game's end; (bo) a loss during an intro takes over the screen as the victory does; (bp) the ship made when the intro ends, by where the host is then; (bq) each client's intro on its own clock and keys, as the ending's; (br) no flagship drawn in the intro; (bs) `Guests` counts watchers (`--quit-after-join`).
- **`tools/test_network.py`'s flaky check** (*Open items*): "host's flagship is where the save left it" failed again (the Slylandro probe, in both runs at item 9's review round 4): act on it now, or keep watching? (Round 3 added "the VUX's limpets went on the wire" here as a one-off; it had failed in 2 runs of 3, by its guest's join timing, and round 4 changed the test: *Open items*.)

## Left for later (the owner, 2026-11-13: visual fidelity is fixed later)

- **The flagship's spin back into hyperspace** (after a meeting, a crossing, or leaving a system: `hyper_transition`) isn't drawn: clients show the ship still at its facing while it spins in (the snapshot doesn't carry it), and their flight menu opens meanwhile, where UQM's has none (devices refused by the host; `differences.md` row 16). Carrying the spin in the snapshot would fix both (a protocol change).
- **The smooth zoom's scaling.** UQM's default smooth zoom scales stamps trilinearly (each frame blended with the next size's); the port scales by nearest pixels (sizes and places are UQM's, the pixels sharper). Porting the trilinear scaler (about 300 lines of `canvas.c`) waits for a visual-fidelity pass.
- **The alien's animations' pacing.** `AlienWindow.Update` (`src/Crateris.Presentation/AlienWindow.cs`) steps the communication screen's animations only once 21 ticks have passed, and always by 21, where UQM's `ProcessCommAnimations` passes the ticks that really went by (`commanim.c`): at a display rate that isn't a multiple of 40 every ambient animation runs slow, about a third at 60 Hz (the Talking Pet's strobe 2.2 s at 40 frames a second, about 2.9 s at 60 Hz). So since `340b727`; noted with 3b-2 item 10.
- **The minimap's place** (over the space window's bottom right corner) may move then too.

## Working agreements

- **One item per go-ahead.** "Start item N" (or "push and start item N without me") covers that one item. When it's done, report and wait; don't push further items or start the next one unasked.
- **UQM's behaviour by default.** The project's practice is to do as UQM 0.8.0 does unless co-op needs otherwise; the owner said so for leaving a system and for the ship's velocity through a meeting (2026-11-30: "match UQM", "fix it to match UQM"). `differences.md` records what's different from UQM (its rows and change history): co-op's rules and placeholders (many the owner's decisions), the bug and crash fixes, and the built items' readings, some still waiting on the owner (*Decisions waiting*).
- **Placeholders for playtesting (the owner, 2026-11-29):** the clock's 45 s a game day (`--seconds-per-day`), the hyperspace encounters rolled every 5 s of real time (`GameSettings.SecondsPerEncounterRoll`), not on the days, and the Talking Pet's journey 5 game days, not UQM's 15 (`differences.md` rows 1, 67, 94).
- **Backlog:** guests' alien hulls (`design.md`, "Backlog"), not to be built now.
- **Push freely.** The owner said (2026-11-12) to push whenever; commit and push as work goes.
- **Mind the usage budget.** Each item has cost a builder subagent, up to five review rounds and an independent review (mutation testing and probes), often an hour or more of agents. Keep rounds short when they're only finding wording, and say what's running.
- **Subagents get cut off.** Builders sometimes hand back mid-loop; their reviewer may still be running and leave a mutated file in the tree. Check `git status` and running agents before going on, and have the reviewer finish and restore rather than reverting its files yourself.

## Setting up on another computer

- **Commit identity:** this repo's commits are `Claude <noreply@anthropic.com>`, set in the repo's local git config. In a fresh clone run `git config user.name Claude` and `git config user.email noreply@anthropic.com` before committing. Don't change the global identity.
- **Commit trailer:** end commit messages with the `Co-Authored-By` line the session gives for its model (since 2026-11-24's model change: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`).
- **Toolchain:** .NET 8 SDK and Godot 4 mono. Set `GODOT` to the mono build for `tools/test_network.py`.
- **UQM content:** never committed. The game downloads it on first start into Godot's user folder (on Linux `~/.local/share/godot/app_userdata/Attack on Crateris/content/uqm-0.8.0-content.uqm`). Point `CRATERIS_CONTENT` at it for tests and headless runs (`docs/how-to-try/content-stage.md`).
- **UQM 0.8.0 source:** expected beside the repo at `../uqm-0.8.0/sc2`, for the golden recorders and data checks (a recording's `_source.commit` is null from the release tarball: record from a git checkout of `https://git.code.sf.net/p/sc2/uqm` at `199e3748cc41b688a65601e3b7b2a74bdb2c917c`, the same files, so it's kept) (`golden_uqm.py --uqm PATH --content PACKAGE --only NAME,...`; `--only battle-races` takes about two minutes).
- **Commands:**
  - tests: `python3 tools/run_tests.py` (`--changed` while working; `--map` to remake `tests/topic-map.json`)
  - build: `dotnet build game/Crateris.Game.csproj`
  - data checks: `UQM_SC2=$(realpath ../uqm-0.8.0/sc2) python3 tools/extract/test_data.py`
  - network: `python3 tools/test_network.py`
