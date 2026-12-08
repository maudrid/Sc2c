# Claude audit 1: the game code

**Date:** 2026-12-08 · **Commit audited:** `8e5ee93` (branch `claude/ac2c-coop-engine-setup-wuj7hq`) · **Scope:** the game code, not the tests and not `tools/`.

## How it was done

The code was split into eight areas, about 97,000 lines in 284 files. One auditor agent read every file in each area, and several used helper agents to compare the ported code with UQM 0.8.0's C source branch by branch (`../uqm-0.8.0/sc2`). They looked first for correctness bugs and unrecorded departures from UQM, then co-op, networking and threading problems, robustness, per-frame performance, and docs that no longer match the code. Anything `docs/differences.md` or `docs/handoff.md` already records as deliberate or known was left out unless the code doesn't do what those files say. No code was changed and no tests were run; each finding was traced through the code by its auditor, and a second agent then checked the findings against the code (see *Verification* below).

| # | Area | Report | Files | Lines | H | M | L |
|---|---|---|---|---|---|---|---|
| 1 | Combat (`Core/Combat`) | [01-combat.md](01-combat.md) | 43 | 14,955 | 0 | 1 | 2 |
| 2 | Talks (`Core/Comm`) | [02-comm.md](02-comm.md) | 40 | 19,256 | 2 | 0 | 3 |
| 3 | World (`Core/World`) | [03-world.md](03-world.md) | 45 | 15,506 | 0 | 1 | 2 |
| 4 | Sessions and wire (`Core/Session`, `Core/Net`) | [04-session-net.md](04-session-net.md) | 16 | 7,035 | 0 | 2 | 3 |
| 5 | Systems, planetside, starbase, hyperspace | [05-systems-planets-starbase-hyper.md](05-systems-planets-starbase-hyper.md) | 39 | 12,166 | 0 | 1 | 1 |
| 6 | Story, content, data, UQM helpers | [06-story-content-data.md](06-story-content-data.md) | 33 | 6,980 | 0 | 0 | 4 |
| 7 | Presentation (`Crateris.Presentation`) | [07-presentation.md](07-presentation.md) | 44 | 14,036 | 0 | 0 | 4 |
| 8 | Godot scripts (`game/scripts`) | [08-godot-scripts.md](08-godot-scripts.md) | 24 | 6,863 | 1 | 4 | 6 |
| | **Total** | | 284 | 96,797 | **3** | **9** | **25** |

37 findings, two pairs of them the same defect found from both sides (WLD-01 = NET-03, NET-01 = GDS-07), so 35 distinct. No Critical.

## Overall

The code is in good shape. The ported game logic is faithful: the combat framework and all 27 ships, the 21 race scripts besides the two below, the story events (`gameev.c`), outfitting and shipyard prices, hyperspace and the generators were compared with UQM and showed no unrecorded departure. The trust boundary holds: every guest message is bound to the sending connection's own player, guests have no message that touches the host's fleet, the decoders refuse bad data, and nothing in the sessions runs off the main thread. Save and load cover the world and player state.

The defects cluster where UQM has no counterpart:

1. **Talks left mid-way** (a guest disconnecting, a save made mid-talk and loaded) can lose story outcomes for good: COM-01, COM-02.
2. **Gifts between players** open economy loops that UQM's single wallet can't have: SYS-01, SYS-02, COM-03.
3. **The edges of a connection**: clients that never finish the hello, drop without a clean disconnect, or send far-future input frames: NET-01, NET-02, WLD-01.
4. **Saves on disk**: an unloadable save, a failed write or a missing `--load` file is not handled: GDS-01, GDS-02, GDS-03.

## Findings by severity

### High

| ID | Title | Conf. |
|---|---|---|
| [COM-01](02-comm.md) | A first Arilou homeworld talk left before its end never runs its post-encounter: the Umgah never become the Talking Pet's zombies and the Arilou are never friends for good | Confirmed |
| [COM-02](02-comm.md) | A Syreen talk left between "horrible truth" and the shuttle reply makes the shuttle unobtainable: no vault, ambush, Mycon trick or Syreen alliance | Confirmed |
| [GDS-01](08-godot-scripts.md) | A host save that won't load (an older save version, a damaged file) leaves the game on a dead screen at every start until the file is deleted; with no save compatibility, every save-version bump does this | Confirmed |

### Medium

| ID | Title | Conf. |
|---|---|---|
| [SYS-01](05-systems-planets-starbase-hyper.md) | RU from nothing: dismiss a fleet ship's last crew member (full ship cost refunded), give the RU away, hire the crew back for a few RU (UQM's `DMS_HireEscortShipCrew` check, harmless there without gifts) | Confirmed |
| [CMB-01](01-combat.md) | A host's fleet Pkunk mid-rebirth when the host disconnects stays in the battle, reborn with no controller; the battle can't end until the enemy kills it | Confirmed |
| [NET-01](04-session-net.md) / [GDS-07](08-godot-scripts.md) | A connection that never completes a valid hello (silent, malformed, a pre-47 client) holds one of the three guest slots forever | Confirmed |
| [NET-02](04-session-net.md) | A guest whose connection dies without a clean disconnect stays in the game repeating its last input until ENet times out; a quick rejoin meanwhile is refused | Plausible (timeout length not measured) |
| [WLD-01](03-world.md) / [NET-03](04-session-net.md) | A guest can grow the host's input buffer without bound by sending inputs for far-future frames (the two auditors rated it Medium and Low) | Confirmed |
| [GDS-02](08-godot-scripts.md) | A failed save write is never caught: quitting then hangs (game-over Enter, `--quit-after`), a bare `--save name.json` always fails, and writes aren't atomic | Confirmed |
| [GDS-03](08-godot-scripts.md) | `--load` naming a missing file silently starts a new game, whose autosave overwrites the default save | Confirmed |
| [GDS-04](08-godot-scripts.md) | The first-run download's step callback sets Godot nodes from a thread-pool thread (from the second download on) | Confirmed (symptom engine-dependent) |
| [GDS-05](08-godot-scripts.md) | The system view's stamp cache ignores the story: the Chmmr world keeps its shield after the Chmmr are freed, Spathiwa never gains one | Confirmed |

### Low

| ID | Title | Conf. |
|---|---|---|
| [COM-03](02-comm.md) | The Melnorme's "buy" and "sell" replies stay hidden after credits given or a rainbow world found mid-talk | Confirmed / Plausible |
| [COM-04](02-comm.md) | The Ur-Quan's memory of the hypnosis is shared, so a second hypnotised captain is greeted as a repeat victim (unrecorded; a call for the owner) | Plausible |
| [COM-05](02-comm.md) | `TalkingPetScript`'s class doc contradicts the code | Confirmed |
| [SYS-02](05-systems-planets-starbase-hyper.md) | Rounding and truncating fractional fuel at the starbase creates fuel from 1/100-unit fuel gifts | Confirmed |
| [CMB-02](01-combat.md) | The Orz finds its turret as "the element after the ship"; once a turret can't be allocated, it acts on whatever element follows (inherited from UQM, likelier with co-op's fuller lists) | Plausible |
| [CMB-03](01-combat.md) | A fleet Orz that leaves the battle leaves its marines' marks drawn in the enemy's captain's window | Confirmed |
| [WLD-02](03-world.md) | Load doesn't range-check the clock or some number settings; a save with month 13 crashes the host at the next day's rollover | Confirmed |
| [WLD-03](03-world.md) | `MoveRosterCrew` doesn't refuse a host in a meeting, though its doc says it's refused in a talk | Plausible |
| [STY-02](06-story-content-data.md) | The story's restore accepts a fuel price of 0 (divide-by-zero in `Outfitting.cs:241`) and refuses prices over 255, which `SetFuelCost` allows | Confirmed |
| [NET-04](04-session-net.md) | The hello's player id and name have no limits (an empty id accepted), while gifts refuse ids over 64 characters | Confirmed |
| [NET-05](04-session-net.md) | Unchecked snapshot values from a corrupt or hostile host can hang a client (`StarEntry.Animate`) or throw in `Main` | Confirmed |
| [STY-01](06-story-content-data.md) | A content package that can't be read (permissions, I/O) escapes as a raw exception: blank window, a headless run never quits | Confirmed |
| [STY-04](06-story-content-data.md) | Content downloads have no size cap; a bad mirror can fill the disk before the hash check | Confirmed |
| [GDS-06](08-godot-scripts.md) | UPnP opens a permanent port mapping on the router and never removes it | Confirmed |
| [GDS-08](08-godot-scripts.md) | `--join` can't take an IPv6 address | Confirmed |
| [GDS-09](08-godot-scripts.md) | The game-over fade and the captain's log cover a fixed 1024×768, not a resized window | Confirmed |
| [GDS-10](08-godot-scripts.md) | An encounter screen that can't be drawn is retried and logged every physics frame | Confirmed |
| [GDS-11](08-godot-scripts.md) | Per-frame allocations in the giving, Devices and rescue screens, talk subtitles and the guest's battle statistics; out-takes built synchronously at the credits' start | Confirmed / Plausible |
| [PRS-01](07-presentation.md) | The comm screen rebuilds its keys, text layout and byte strings every frame | Confirmed |
| [PRS-02](07-presentation.md) | The alien window's animation step allocates two lists per step; `AmbientFlags` allocates on every read | Confirmed |
| [PRS-03](07-presentation.md) | `Credits.Calls` grows without bound while the run-through credits wait for a key | Confirmed |
| [PRS-04](07-presentation.md) | The hyperspace edge markers are rebuilt every frame with LINQ and string formatting | Confirmed |
| [STY-03](06-story-content-data.md) | `CheckRaceGrowth`'s comments say a fleet's arrival has no location gate; the code applies the gates (as `differences.md` row 88 intends) | Confirmed |

## Suggested order

1. **COM-01, COM-02**: story-breaking. Settle a dropped talk's outcome (or make the decisive step atomic with the reply that triggers it), and test the disconnect and mid-talk save paths for every talk with such a step, not only these two.
2. **GDS-01, GDS-02, GDS-03**: show a message and offer a new game on an unloadable save, catch write failures, write saves atomically (temporary file and rename), refuse a missing `--load` file.
3. **SYS-01, SYS-02** (and COM-03): decide whether gifts should be allowed while docked or mid-talk, or close each loop where it starts.
4. **NET-01, NET-02, WLD-01**: a hello timeout, a shorter peer timeout or replacing a stale connection on rejoin, a window on accepted input frames.
5. **CMB-01, GDS-04, GDS-05**, then the Lows as they come up.

COM-04 (the Ur-Quan's shared memory) is a design question for the owner, not a defect to fix as such.

## Verification

See the end of this section once the verification pass has run.
