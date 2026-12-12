# Accuracy review 1 of Claude audit 1 and Gemini audit 1

**Date:** 2026-12-10 · **Code checked:** HEAD, whose `src/` and `game/` are identical to the audited commit `8e5ee93` · **Audits:** [Claude audit 1](../claude-audit1/README.md) (37 findings), [Gemini audit 1](../gemini-audit1/README.md) (118 findings).

## How it was done

The owner asked for both audits to be reviewed for accuracy. Seven Claude agents, one per code area, re-traced every finding of both audits in the code (and in UQM 0.8.0's C where a finding claims a departure or an inheritance) without trusting either audit or the earlier verifications. They checked four things for each finding: the mechanism, whether its failure scenario can happen in play (and who can reach it), its file:line references, and its severity. Among the findings re-traced were Gemini's 93 Medium, Low and Info findings, which nobody had checked before, and the 25 verdicts in [`gemini-audit1/verification.md`](../gemini-audit1/verification.md). Round 1 of this review's own review found Gemini's "Cross-module leads" (40 bullets ending its slice files) unchecked; an eighth agent then gave each a verdict ([08-leads.md](08-leads.md), below). No code was changed and nothing was run. Each area's table, with one row per finding and its evidence, is in its own file:

| # | Area | Report | Claude | Gemini | Findings |
|---|---|---|---|---|---|
| 1 | Godot client | [01-godot.md](01-godot.md) | GDS-01..11 | 01-01..01-15 | 26 |
| 2 | Presentation | [02-presentation.md](02-presentation.md) | PRS-01..04 | 02-01..02-14, 03-01..03-12 | 30 |
| 3 | Sessions and wire | [03-net.md](03-net.md) | NET-01..05 | 04-01..04-12 | 17 |
| 4 | World | [04-world.md](04-world.md) | WLD-01..03 | 05-01..05-12, 06-01..06-11 | 26 |
| 5 | Combat | [05-combat.md](05-combat.md) | CMB-01..03 | 07-01..07-11, 08-01..08-08 | 22 |
| 6 | Talks | [06-comm.md](06-comm.md) | COM-01..05 | 09-01..09-07, 10-01..10-05 | 17 |
| 7 | Systems, story, content | [07-systems.md](07-systems.md) | SYS-01, 02, STY-01..04 | 12-01..12-11 | 17 |
| | **Total** | | **37** | **118** | **155** |
| 8 | Gemini's cross-module leads | [08-leads.md](08-leads.md) | | 40 leads | 40 |

Verdicts: **Accurate** (the mechanism and scenario hold as written), **Partly accurate** (the mechanism is real, but part of the scenario, the reach or the size is wrong), **Inaccurate** (it doesn't happen), **Not a defect** (deliberate and recorded, by design, or reachable only from tests), **UQM's own behaviour** (ported faithfully from UQM 0.8.0).

## Results

| Audit | Accurate | Partly accurate | Inaccurate | Not a defect | UQM's own | Total |
|---|---|---|---|---|---|---|
| Claude audit 1 | 31 | 6 | 0 | 0 | 0 | 37 |
| Gemini audit 1 | 57 | 39 | 5 | 11 | 6 | 118 |

**Claude audit 1 is accurate.** Every one of its findings has a real mechanism, and its severities stand except for the few noted below. The six partly accurate findings overstate one part of their scenario:

- **COM-01** (High, kept): "for good" is overstated. A first Arilou homeworld talk dropped after the portal reply, or during the angry branch, sets itself right on the next visit, and attacking a hyperspace Arilou group resets the visits so the next homeworld talk sets the zombies. The loss is real for a friendly first visit dropped before the portal reply, until that unlikely attack. Its `:475` reference is the angry branch, which heals itself.
- **GDS-02**: the quit hangs at the game-over Enter and at the credits' end can't happen. With `World.GameOver` set, `HostSession.SaveJson()` returns null (HostSession.cs:131-132), so `SaveGame` writes nothing and `Finish` reaches `Quit`. The bare `--save name.json` hang with `--quit-after`, the starbase-save abort and the non-atomic writes hold.
- **WLD-03** (Low → Info): the guard doesn't match its doc, but the real client closes the flight and orbit menus once a meeting's screen is up (PlayerSession.cs:1627-1635, 2189-2212). Only the sub-second spin into a group leaves the Roster open.
- **COM-04** (Low → Info): the shared Ur-Quan fields fall under the general rule that story flags are shared. Its scenario also needs the zombies back before a second captain can be hypnotised, which it doesn't say.
- **SYS-02**: the giving screen sends fuel only in whole units (TradeScreen.cs:107, `differences.md` row 79), so the loops need a modified client.
- **STY-02**: UQM's `FuelCost` is a BYTE, not a COUNT (`globdata.h:925`, `load.c:314`), so the restore's 255 limit matches UQM. The real gap is a price of 0. `SetFuelCost`'s 65,535 limit is the one out of line (it has no callers), and restoring through it, as the finding suggests, would widen the range past UQM's.

Smaller slips in Claude's text: GDS-06 says "UDP 5000-something", but the default port is 24642 (Protocol.cs:249). COM-03 cites `:909` as a `DisablePhrase`; the only one is at `:849`. COM-04's line references are a few lines off. PRS-01's "every frame" is every physics frame (24 Hz). The note in Claude's report 05 that `StarContact.Display`'s cast can't overflow is contradicted by 12-02 (a hand-edited save reaches it).

Severity notes on Claude's findings, besides WLD-03 and COM-04 above: SYS-01 could be Low rather than Medium, as a deliberate cheat between co-operating players, like the "money without end" case `design.md` accepts. GDS-04 could be Low (a one-time first-run path). NET-01 and its twin GDS-07 are rated Medium and Low; the reviewers disagree too (the sessions reviewer keeps Medium, the Godot reviewer prefers Low for an invite-only game).

**Gemini audit 1 is inflated, and its unverified findings are weak.** Its mechanisms are usually real, but its severities are not:

- Of its 2 Criticals and 23 Highs, only 01-03 (the unloadable-save part) and 09-01 hold as High, and both are Claude's (GDS-01, COM-01). Five new ones hold as Medium (12-01, 06-01, 06-02, 09-02 the same defect as 06-02's path 1, and 10-01), as the earlier verification found, plus 01-01, 01-02 and 01-04, which are Claude's GDS and NET findings. None of its 43 Mediums holds as Medium: each is Low, Info or nothing.
- Its "crashes the client" claims are mostly overstated. Godot's C# bridge logs an exception thrown from `_Process`, `_Draw`, `_PhysicsProcess` or an RPC and carries on. The real client hangs are endless loops: 02-03, 02-04, and NET-05's `StarEntry.Animate`.
- Many of its scenarios need a hostile host, a hand-edited save or corrupt content (for example 02-02, 02-04, 03-02, 03-09, 05-04, 05-05, 12-05, 12-06).

The five that are wrong:

- **03-03**: `LinesKey` includes the game-wide `Round`, so a later hypnosis talk always has a new key and fades in.
- **03-07**: UQM's `getCharFromString` doesn't advance on bytes `0xF8`-`0xFF` either, and `UTF8.GetBytes` never produces them.
- **04-07**: both landing messages are reliable and the lander is made at once, so the flag clears. No trigger works.
- **06-10**: `HostSession.StartEncounter` already refuses more than 7 ships (HostSession.cs:618-620).
- **09-06**: UQM's `setSegue` doesn't clear the instant victory either (commglue.c:316-336); the port matches it.

The eleven not defects:

- **04-01**: the earlier verification is right.
- **04-04**: UnreliableOrdered drops a late older snapshot before it reaches the receiver.
- **05-08**: both parts copy UQM (devices.c:444-455, 258-259).
- **05-09, 05-10, 06-08, 06-09**: reachable only from tests, or the guard is elsewhere.
- **06-03, 06-04**: latent host-disconnect paths.
- **07-06**: `differences.md` row 53.
- **12-08**: `OrbitColor` runs only on the main thread.

The six that are UQM's own behaviour: 07-09, 07-10, 08-03, 08-04, 08-06 and 12-04. Fixing 08-03 (the Zoq-Fot-Pik tongue counter's underflow, a little likelier in co-op) would be a departure for the owner to decide.

Three findings say the opposite of the message ordering. 04-03, 04-06 and 04-10 rest on a reliable notice arriving ahead of the frame's snapshot. Main sends the snapshot (UnreliableOrdered) before that frame's reliable notices in the same flush (Main.cs:984, 1095-1135), so each race needs a lost snapshot or packets reordered across frames: Low at most.

Gemini's 40 cross-module leads: 28 restate a numbered finding of either audit and take its verdict. Of the other 12, 1 is accurate (Info), 7 partly accurate, 3 inaccurate (01's guest-handler validation, every handler checks its arguments; 12's stale `StarJustLeft` and 12's hypnosis-group radius, whose suggested fix would depart from UQM's genpet.c:214) and 1 not a defect (08's fleeing player kept as a target, `differences.md` row 48). The one new defect is below.

## Corrections to `gemini-audit1/verification.md`

Of its 25 verdicts, the reviewers agree with 24 in substance; 06-02's is partly wrong. The corrections, the rest of them smaller:

- **06-02**: path (2), the hyperspace spin finishing when the fight lifts the story pause, can't happen. The opening refuses to start while another player holds the Ilwrath lock (GameWorld.cs:1103-1106), and a spinning player takes that lock at the touch (GameWorld.Meetings.cs:256). Touches are handled in `StepHyperspace` before `StepSystems` starts an opening (GameWorld.cs:941, 981 vs 814). Paths (1) and (3) hold, so 06-02 stays a Medium host crash. The README's summary of 06-02/09-02, "by three rare paths", should say two.
- **07-01**: "Does not hold" would be better as "holds, latent, the same defect as CMB-01, Low", which is how Claude's audit rates the same defect. The world reviewer, on the other hand, keeps 06-04 (the same Pkunk defect) as not a defect, because it's latent. Either way it can't be reached in play.
- **07-02**: its evidence gives the sentinel's recoil wait as 3. It is 12 (SaMatraShip.cs:86), and a ram that kills its target doesn't recoil at all. The verdict (Low) stands.
- **01-02** (wording): it calls `_menu.Shielded` "live", but it's fixed when the menu enters orbit (OrbitMenu.cs:120). The conclusion stands: a story change takes the ship out of orbit, and the next visit makes a new menu.
- **09-01**: right, but it repeats COM-01's "for good" (above).

## Newly confirmed or new

Four of these are Gemini findings that nobody had checked (07-03, 08-02, 09-04 and 12-07 are listed in Gemini's README as unverified one-liners), now confirmed; three are new (the NaN save, the `Fade` index, and the Pkunk save gap, which grew out of a Gemini lead):

- **12-07** (Gemini's, unverified until now; Low, a real fidelity bug in normal play): `EndMeeting` tests `d.Defined == "SOL_DEFINED"` (SystemGroups.cs:827) to clear Sol's groups after the bomb. But `DefaultInit` nulls `d.Defined` once the probe group is dead (:472), which is the normal state long before the bomb. UQM's `GenerateSol_reinitNpcs` (gensol.c:89-103) clears by the star's generator. So groups met in Sol after the bomb aren't cleared. It should test `d.Special`.
- **09-04** (Gemini's, unverified until now; Low): COM-01's class in the Chmmr talk. A talk freeing the Chmmr, dropped mid-way, leaves `CHMMR_EMERGING` set and skips `ChmmrFree`'s reply-driven writes (ChmmrScript.cs:247, 251-277; the script has no post-encounter). Only dialogue is lost (the "why have you freed us" exposition, and `AWARE_OF_SAMATRA`, which three other scripts also set). Claude's audit listed the Chmmr script as clean. The leads' reviewer checked the eight `PostEncounter` overrides Gemini's slice 09 lead names and found no further case; nobody has swept all 27 scripts' writes made before a talk's end.
- **A possible new Low** (testing only, not run): `--seconds-per-day NaN` or `Infinity` would make every save throw, because System.Text.Json refuses non-finite doubles by default. That reaches GDS-02's uncaught throw.
- **07-03's gap** (Low): the Sa-Matra's sentinel bounce angle and home distances use raw differences (SaMatraShip.cs:444-445, 489), the one place in the race code that `differences.md` row 49's list of seam-aware conversions doesn't cover. UQM uses the same raw differences, but the port's arena is 1.5× with a seam. Record it in row 49 or convert it.
- **`CommScreen.MakeChanges`' `Fade` index** (Low, a hostile host only, one more case of NET-05): `TalkScreen.Decode` bounds it only to `MostColorMap`, not to the race's colour table, before `_colors[map]` (CommScreen.cs:332, AlienWindow.cs:87).
- **A host fleet Pkunk left out of a save** (Low, from slice 08's third lead): `FleetForSave` (GameWorld.FleetBattles.cs:232-238) knows a Pkunk being reborn by `MassPoints == MaxShipMass + 1`, which `InterceptPkunkDeath` sets only in the `PreProcess` after the frame that emptied its crew (Battle.Process.cs:178-183, 219; PkunkShip.cs:226-245). A save in that one-frame gap (the 60 s autosave or the quit-time save) leaves out a Pkunk that will be reborn; play goes on right, and only a load from that save loses the ship.
- **08-02** is a sibling of CMB-03: the same missing erase of a marine's mark, with another trigger (a Shofixti's Glory Device). One fix could cover both.

Other findings rated Accurate and worth keeping at Low: 05-01, 05-06, 10-02, 12-09 and 01-12's parts. Each area's table has the rest.

## What this changes

- The owner's list of real defects stays as Claude's audit has it, plus Gemini's five new Mediums, four defects (06-01, 06-02/09-02 with two paths, 10-01, 12-01) and the Lows above (12-07, 09-04 among them).
- Gemini's unverified Mediums and Lows needn't be treated as leads any more: each now has a verdict in its area's table.
- Folded into both audits' files (the owner's go-ahead, 2026-12-12): a line under each finding with its verdict, severity, corrections and the findings list's number; a note after each of Gemini's leads; the corrections above in the two READMEs, `verification.md` and Claude's report 05.
