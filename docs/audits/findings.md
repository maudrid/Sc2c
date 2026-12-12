# Audit findings: one list to address

Merged from [Claude audit 1](claude-audit1/README.md), [Gemini audit 1](gemini-audit1/README.md) and [accuracy review 1](accuracy-review1/README.md), which re-checked every finding of both audits against the code at `8e5ee93`. Each item is one defect, or a family of small defects of one kind whose text names each part: findings that are the same defect in both audits are merged, and the severity and wording are the accuracy review's, not the original audit's. The source IDs lead to the details (the audits' reports for the full finding and suggested fix, the review's area tables for the corrections). Every finding and lead of both audits appears here once, either as an item or under *Dropped* (a finding or lead split by parts is labelled with the part). **L*ss*-*n*** is the *n*-th cross-module lead of Gemini's slice *ss*, in the order of [accuracy-review1/08-leads.md](accuracy-review1/08-leads.md).

**Reach** says who can make it happen: **Play** in normal play (one player or several); **Co-op** only with several players; **Mod** only a modified client from an invited guest; **Host** only a hostile or broken host (the client trusts the host); **Save** only a hand-edited or corrupt save; **Content** only a damaged content package; **Test** only a testing option; **Latent** nothing in the game reaches it today. **rare** means it needs an unlikely timing or setup.

**Status:** F01, F02 and F16 fixed (`c3ccaf8`), F03 and F09 (`7e22585`), F04 (`50682cd`), F05 (`1c470a6`), F06 (`e41a413`), F07 (`f77e8d9`), F08 (`1fc2db4`), F10 (`ae42faf`), F11 (`ae42faf`), F12 (`42fbdc6`), F13 (`f01d9fb`), F14 (`b6b98db`), F15 (`b6b98db`), F17 (`3d2d6e8`), F18 (`1d90d14`), F19 (`4c83cec`), F20 (`7b947c6`), F21 (`19d01a9`), F22 (`2a9c360`), F23 (`66b265c`), F24 (`61ac7c0`), F25 (`03e0cf7`), F26 (`0a5c23f`), F27 (`4ac0bfb`), F28 (`b52eadc`), F29 (`cdfd370`), F30 (`1694585`), F31 (`bb279f1`), F32 (`309cc91`), F33 (`58c5f54`), F34 (`9c42f7d`), F35 (`e020f32`), F36 (`f7c79a1`), F37 (`6b3ae10`), F38 (`888c374`), F39 (`3bb81ea`), F40 (`29a2d9a`), F41 (`f3333ed`), F42 (`5a28a94`), F43 (`abe8a19`), F44 (`cb2cd9b`), F45 (`80daa01`), F46 (`7cd66f6`), F47 (`3ebcb7a`), F48 (`9c7cca8`), F49 (`36994b3`), F50 (`8f7bcaf`), F51 (`0e5c5e0`), F52 (`cb021e8`), F53 (`fb9304b`), F54 (`dd39e15`), F55 (`c2e8a19`), F56 (`a771cc3`), F57 (`285b3ba`), F58 (`5e323a2`), F72 (`e714ebc`), F73 (`d6dd76e`), F74 (`f5254c6`), F59 (`94fe4d2`), F60 (`da85d9e`), F61 (`8f99118`), F62 (`c1bc877`), F63 (`8711ab1`), F64 (`fa8e544`), F65 (`5f38e3e`), F66 (`1658718`), F67 (`5062d99`); F68 and F69 decided by the owner (2026-12-12: both kept as they are), F70 and F71 Info. F72 to F74 were added after the merge (F72 and F73 by the sweep F16 asked for, F74 by F03's review), out of severity order to keep the numbers. Mark an item done here (with its commit) as it's fixed.

## High

| # | Finding | Sources | Reach |
|---|---|---|---|
| F01 | **Fixed** (`c3ccaf8`): A first friendly Arilou homeworld talk left before the Arilou ask for the wreck's part or after they give the portal spawner (a guest disconnecting, or a save mid-talk: by hand, the 60 s autosave or on quitting, then loaded) never runs its post-encounter: the Umgah never become the Talking Pet's zombies and the Arilou aren't friends. A drop between those two replies or in the angry branch heals on the next visit, and attacking a hyperspace Arilou group recovers the rest; the fix should settle dropped talks generally | COM-01, 09-01 | Play |
| F02 | **Fixed** (`c3ccaf8`): A Syreen talk left between "horrible truth" and the shuttle reply (same triggers) makes the shuttle unobtainable: no vault, ambush, Mycon trick or Syreen alliance | COM-02 | Play |
| F03 | **Fixed** (`7e22585`): A host save that won't load (an older save version, a damaged file, or F06's state) leaves a dead screen at every start until the file is deleted; every save-version bump does this | GDS-01, 01-03 (part) | Play |

## Medium

| # | Finding | Sources | Reach |
|---|---|---|---|
| F04 | **Fixed** (`50682cd`, `21c4c03`): A group touching a ship in the very frame it enters orbit starts a meeting for a ship in orbit (UQM lets the encounter win); if it turns hostile, `StartBattle` throws uncaught and the host crashes | 06-01 | Play, rare |
| F05 | **Fixed** (`1c470a6`): During the Earth opening's Ilwrath fight, an ordinary Ilwrath talk throws uncaught and the host's world stops: the visit's starter rejoining and meeting an Ilwrath, or anyone using the broadcaster (a third path, a hyperspace spin finishing, can't happen) | 06-02, 09-02, L06-1, L09-2 | Co-op, rare |
| F06 | **Fixed** (`e41a413`): Orbiting the Yehat homeworld again while the fleeing royalist groups are in the system sets their destination to a stale facing (UQM's `NotifyOthers`); a save during that talk (the autosave is enough) is refused on load, giving F03 | 12-01 | Play, rare |
| F07 | **Fixed** (`f77e8d9`): After the Chmmr's bomb, the Melnorme's rescue strip and ship worth price a guest's landers and storage bays at 0 (the shared module cost), though the guest's escort still buys and sells them: a stranded guest loses them for nothing | 10-01, L10-3 | Co-op, rare |
| F08 | **Fixed** (`1fc2db4`): A failed save write isn't caught: a bare `--save name.json` always fails and hangs `--quit-after`/`--quit-after-join`, a starbase save aborts, and writes aren't atomic (temporary file and rename). The game-over and credits quits don't hang (nothing is saved then) | GDS-02, 01-03 (part) | Play |
| F09 | **Fixed** (`7e22585`): `--load` naming a missing file silently starts a new game, whose autosave overwrites the default save | GDS-03, 01-03 (part) | Play |
| F10 | **Fixed** (`ae42faf`): A connection that never completes a valid hello (silent, malformed, an older client) holds one of the three guest slots for good (the reviewers split Medium/Low) | NET-01, GDS-07, 01-04 (part) | Play |
| F11 | **Fixed** (`ae42faf`): A guest whose connection dies without a clean disconnect stays in the game repeating its last input until ENet times out; a quick rejoin meanwhile is refused | NET-02, 01-04 (part) | Play |
| F12 | **Fixed** (`42fbdc6`): The system view's stamp cache ignores the story: the Chmmr world keeps its shield after the Chmmr are freed, Spathiwa never gains one (the orbit view is fine) | GDS-05, 01-02 | Play |
| F13 | **Fixed** (`f01d9fb`): The first-run download's step callback sets Godot nodes from a pool thread (Download with an add-on ticked, or "Use a file" with both add-ons); one-time path, could be Low | GDS-04, 01-01, L01-1 | Play |

## Low: reachable in play

| # | Finding | Sources | Reach |
|---|---|---|---|
| F14 | **Fixed** (`b6b98db`): RU from nothing: dismiss a fleet ship's last crew member (full ship cost refunded), give the RU away, rehire for the crew price; each cycle makes the ship's cost less the crew price (2,997 RU for a Chmmr). The review rates it Low as a deliberate cheat between friends (`design.md`'s "money without end"); Claude's audit had Medium | SYS-01 | Co-op |
| F15 | **Fixed** (`b6b98db`): Sol's groups aren't cleared after the bomb: `EndMeeting` tests `d.Defined` (null once the probe is dead) where UQM clears by the star's generator; test `d.Special` | 12-07 | Play |
| F16 | **Fixed** (`c3ccaf8`): A Chmmr-freeing talk dropped mid-way leaves `CHMMR_EMERGING` set and skips `ChmmrFree`'s reply-driven writes (dialogue only; F01's class). The other 24 scripts were swept for this class with the fix: F72 and F73 are what it found, the rest clean | 09-04, L09-1 | Play |
| F17 | **Fixed** (`3d2d6e8`): A host fleet Pkunk about to be reborn is left out of a save written in the one-frame gap before `InterceptPkunkDeath` marks it (`FleetForSave`); only a load from that save loses it | L08-3 (its save part; new) | Play, rare |
| F18 | **Fixed** (`1d90d14`): The Melnorme's "buy" and "sell" stay hidden after credits given or a rainbow world found mid-talk | COM-03, 10-03 | Co-op |
| F19 | **Fixed** (`4c83cec`): A guest's commander talk while the bomb waits (`CHMMR_BOMB_STATE` 2): the guest hears and uses up the host's "bomb installed" bulletin; a guest opening the starbase burns 14 days without the bomb; the talk is classed as a story talk (only skips notices) | 10-02, 05-06, 09-03, L09-3, L10-1 | Co-op |
| F20 | **Fixed** (`7b947c6`): Another player's portal in reach sends a ship sitting on a portal back into QuasiSpace | 05-01 | Co-op, rare |
| F21 | **Fixed** (`19d01a9`): When a ship dies in the Last Battle, about half the sentinels chasing it skip the random retarget `differences.md` row 48 asks for | 07-02 | Play |
| F22 | **Fixed** (`2a9c360`): The Sa-Matra's sentinel bounce angle and home distances aren't seam-aware in the 1.5× arena, the one place row 49's conversions miss (UQM uses the same raw deltas): record in row 49 or convert | 07-03 | Play, rare |
| F23 | **Fixed** (`66b265c`): Orz marines' marks are left in the enemy captain's window: when a Shofixti's Glory Device kills them aboard a surviving teammate (and, latent, when a fleet Orz leaves) | 08-02, CMB-03, L08-2 | Co-op |
| F24 | **Fixed** (`61ac7c0`): The Orz finds its turret as "the element after the ship"; when a turret can't be allocated it acts on whatever follows (inherited from UQM, likelier with co-op's fuller lists) | CMB-02, 08-01 | Play, rare |
| F25 | **Fixed** (`03e0cf7`): The hypnotised captain's Ur-Quan group can be dropped or vortexed early for other players (cosmetic; Gemini's suggested radius fix would depart from UQM: see *Dropped*) | 12-03 | Co-op |
| F26 | **Fixed** (`0a5c23f`): A guest's devices left in a container at the Umgah world, not where the journey ship waits, when the guest's closing starts the hypnosis journey in the save's copy (cosmetic: the owner gets them back on rejoin) | 05-02 | Co-op, rare |
| F27 | **Fixed** (`4ac0bfb`): A save at the closing lines of a device talk or Fwiffo's drops the meeting's flags, and `TalkWorldOf` picks the wrong table entry for the save's copy | 06-06 | Play, rare |
| F28 | **Fixed** (`b52eadc`): The Ilwrath fight's alliance talk can start while the host's flagship is exploding in another battle (shows briefly before the game over) | 06-07 | Co-op, rare |
| F29 | **Fixed** (`cdfd370`): After a guest's starbase replier hand-off, `DiscussDevices` can queue the device head and tail with nothing between (`SellMinerals` guards the same case) | 10-04 | Co-op |
| F30 | **Fixed** (`1694585`): The talk's subtitles get a page break after `MultiTrackQueued` that UQM's `no_page_break` avoids (Melnorme sales; shows only with voice clips) | 09-05 | Play |
| F31 | **Fixed** (`bb279f1`): PageUp/PageDown close the cargo display; UQM's only closes on cancel | 12-09 | Play |
| F32 | **Fixed** (`309cc91`): The starbase rename line (F2/F3) can open during a story talk and isn't ended when the screen changes | 01-05 | Play |
| F33 | **Fixed** (`58c5f54`): The report view's key-up can be swallowed by a mouse-focused About button (focus-out recovers) | 01-06 | Play |
| F34 | **Fixed** (`9c42f7d`): The About screen turns visible behind the first-run, content-error and save-error screens, then shows over the game | 01-11 | Play |
| F35 | **Fixed** (`e020f32`): A would-be fifth player gets "Could not reach host" after a timeout, never "The game is full": ENet refuses the connection first | 01-04 (part) | Play |
| F36 | **Fixed** (`f7c79a1`): UPnP opens a permanent port mapping and never removes it | GDS-06, 01-09 (1) | Play |
| F37 | **Fixed** (`6b3ae10`): `--join` can't take an IPv6 address; the options have no port range or argument-count checks | GDS-08, 01-12 | Play |
| F38 | **Fixed** (`888c374`): The game-over fade and the captain's log cover a fixed 1024×768, not a resized window | GDS-09, 01-13 | Play |
| F39 | **Fixed** (`3bb81ea`): An encounter screen that can't be drawn is retried and logged every physics frame | GDS-10 | Play |
| F40 | **Fixed** (`29a2d9a`): A content package that can't be read (permissions, I/O) escapes as a raw exception: blank window, a headless run never quits | STY-01 | Play |
| F41 | **Fixed** (`f3333ed`): Content downloads have no size cap; a bad mirror can fill the disk before the hash check | STY-04 | Play |
| F42 | **Fixed** (`5a28a94`): The battle's star planes are misplaced after a scroll of a whole plane in one frame (both ships entering at once in a 2-3× arena) | 02-01 | Play, rare |
| F43 | **Fixed** (`abe8a19`): The battle status's crew and energy gauges stay stale when every snapshot through a ship's explosion is lost (`BattleStatus.Update` returns before `DeltaStatistics`) | 02-05 | Play, rare |
| F44 | **Fixed** (`cb2cd9b`): The battle screen's `fresh` check misses a ship of the same race and captain arriving after lost snapshots: a new ship loses its marks, a reborn Pkunk's old marks stay drawn (its new ones show) | 02-11 | Play, rare |
| F45 | **Fixed** (`80daa01`): The pick screen stays painted for a snapshot after the pick closes | 02-06 | Play |
| F46 | **Fixed** (`7cd66f6`): The roster shows a blank status line when a guest's talk shrinks the host's fleet while it's open | 02-07 | Co-op |
| F47 | **Fixed** (`3ebcb7a`): The comm screen's page counter drifts after a page refused during a replier hand-off | 02-08 | Co-op, rare |
| F48 | **Fixed** (`9c7cca8`): An orbiting or landed teammate gets a duplicate edge-marker label in the inner system view | 03-01 | Co-op |
| F49 | **Fixed** (`36994b3`): The rescue screen keeps a blank target when another player revives the selected wreck while another remains | 04-05 | Co-op, rare |
| F50 | **Fixed** (`8f7bcaf`): A rescue offer can close its screen if every snapshot since the rescuer reached the wreck's place was lost | 04-03 | Play, rare |
| F51 | **Fixed** (`0e5c5e0`): The instant victory's battle-won tally can be cleared by an older Talk snapshot reordered past the Ended notice | 04-06 | Play, rare |
| F52 | **Fixed** (`cb021e8`): Keys can be routed to the starbase instead of the comm screen if the one snapshot of the commander talk's switch is lost (the host drops them) | 04-10 | Play, rare |
| F53 | **Fixed** (`fb9304b`): Endgame bookkeeping after a game over: `EndBattle` still pays the win and salvage, `AfterMeetingBattles` runs before the game-over return (no effect: nothing is saved after) | 06-05, L06-2 (its second part) | Play |
| F54 | **Fixed** (`dd39e15`): Small edge cases: undoing a starbase visit restores the date but not the day's fraction; `Give`, `RemoveEscorts` and `FromLoadout` gaps play can't reach; `PortalElement.Owner` is never read | 05-12 | Play (the rest latent) |
| F55 | **Fixed** (`c2e8a19`): Guards that don't match their docs: `MoveRosterCrew` and `DiscardCargo` don't refuse a meeting. The client closes the menus once a meeting's screen is up, so the windows are the sub-second spin (the flight menu, with the Manifest and the Roster, still open), a frame of input race, and a guest's discard sent just before a meeting landing in its first frames. No effect in play found: a crew move or discard mid-meeting changes nothing a talk reads | WLD-03, 05-07, L05-4 | Play |
| F56 | **Fixed** (`a771cc3`): Docs that don't match the code: `TalkingPetScript`'s class doc; `CheckRaceGrowth`'s comments | COM-05, STY-03 | Play |
| F57 | **Fixed** (`285b3ba`): Memory kept longer than needed: `Credits.Calls` grows while the run-through credits wait, and `SilhouetteMarks._all` during a battle; the slide and ending caches are held after the intro (small: about 1.8 MB, not Gemini's 73 MB) | PRS-03, 03-04, 07-11, L03-2 | Play |
| F58 | **Done** (`5e323a2`: the per-update `Image`s disposed; the other allocations left until profiling asks for them): Per-frame allocations: the comm screen's keys, layout and strings (PRS-01 = 02-09), the alien window's lists, the hyperspace edge markers, the giving, Devices and rescue screens, subtitles, battle statistics, undisposed `Image`s per texture update, snapshot building and encoding, combat closures, encounter and group loops; redundant redraws. Pool only if profiling says so | PRS-01, PRS-02, PRS-04, GDS-11, 01-08, 01-10, 02-09, 02-10, 03-10, 04-11, 05-11, 06-11, 07-08, 08-07, 12-11, L02-5 | Play |
| F72 | **Fixed** (`e714ebc`): A first Talking Pet talk at the Umgah's world dropped before one of `CompelPlayer`'s endings keeps the Intro's `TALKING_PET_HOME_VISITS` 1 without `KNOW_UMGAH_ZOMBIES` (TalkingPetScript.cs:516, :283): the next visit hypnotises at once and the field is never set by the Pet (dialogue only; the Umgah's own talk can still set it). Settle by taking the visit back (`TALKING_PET_HOME_VISITS` 0) | F16's sweep (new) | Play |
| F73 | **Fixed** (`d6dd76e`): A pre-zombie Umgah talk dropped skips `post_umgah_enc`'s `MET_NORMAL_UMGAH` (UmgahScript.cs:471-475): if every such talk was dropped, the zombie-era talks take their "never met" branches (cosmetic: both reach the same outcomes). Settle it in `DroppedUnfinished` beside `UMGAH_HOSTILE`, widening `SettlesWhenDropped` (now only `_rewarded`) to match | F16's sweep (new) | Play |
| F74 | **Fixed** (`f5254c6`): The other startup loads of the game's own data folder aren't caught: `SystemCatalog.Load` and `ShipDescriptions.Load` in `_Ready`, `UseContent`'s data-folder loaders (which catch only `ContentPackageException`), and `NewGameData.Load` and `DialogueLocks.Load` as the host's game starts; a fault there (a broken install) leaves a dead screen as F03 did, rather than a screen or an exit code (the rest of GDS-01's suggested fix; F40 is the same class) | GDS-01 (its other part; F03's review) | Play, rare (a broken install) |

## Low: hardening against bad input

| # | Finding | Sources | Reach |
|---|---|---|---|
| F59 | **Fixed** (`94fe4d2`): Unchecked snapshot values from the host can hang the client (`StarEntry.Animate`'s facing; `CommText` on a word wider than the line, also reachable from changed content; the lander gauges' counts) or throw (battle camera zoom 0, negative facings, star, planet and ship indices, zoom radius 0, hold minerals and counts, module costs, the comm screen's `Fade` index, the welcome's unchecked fields, `CommView.Show`'s script name, wire codec edge cases). Exceptions are logged and the client carries on broken | NET-05, 04-02, 02-02, 02-03, 02-04, 03-02, 03-09, 07-05, 01-07, 04-09, 04-08 (its welcome part), L01-3, L01-4, L02-1, L02-2, L03-1, L03-3, L04-3, L07-1, review 02's `Fade` note | Host |
| F60 | **Fixed** (`da85d9e`): Load validation gaps: the clock (month 13 crashes at the next day), four number settings, no host or two hosts, duplicate ids, a guest saved as the flagship's kind (its destruction ends the game), hyperspace facing, null velocity, mineral sums, a huge bio-data sum reaching the Melnorme's sale as a negative number (`NumberTracks` throws), fuel price 0 (divide by zero; the 255 limit matches UQM), device uniqueness game-wide, a far `StarJustLeft` (`checked((short))` overflow), unbounded sampling loops, `IpFlight.Restore`'s ranges | WLD-02, 05-04, 05-05, 10-05, STY-02, 12-02, 12-05, 12-06, L05-2, L10-2, L12-4 | Save |
| F61 | **Fixed** (`8f99118`): Guest input frames have no window: far-future frames grow the host's input buffer for as long as the guest stays (freed on leave) | WLD-01, NET-03, 05-03, L04-1, L05-1 | Mod |
| F62 | **Fixed** (`c1bc877`): The hello's player id and name have no limits (an empty id accepted, as an empty `player-id.txt` gives); gifts refuse ids over 64 characters. 04-08's welcome part is in F59 | NET-04, 04-08 (its hello part) | Mod; Play (the empty file) |
| F63 | **Fixed** (`8711ab1`, and the review fixes after F67: fuel given in whole units only): Fractional fuel rounded and truncated at the starbase makes fuel from 1/100-unit gifts (the giving screen sends whole units) | SYS-02 | Mod |
| F64 | **Fixed** (`fa8e544`; `--seconds-per-day` NaN and Infinity were already refused): Testing options: `--seconds-per-day NaN` or `Infinity` makes every save throw (F08's path); `--start-fuel`'s unchecked multiply; orbit scans tick under the game-over screen | review 01's note, 04-12 | Test; Play (the scans, no visible effect) |

## Latent (nothing in the game reaches these today)

| # | Finding | Sources | Reach |
|---|---|---|---|
| F65 | **Fixed** (`5f38e3e`; its tests completed in the review fixes after it): A host's fleet Pkunk mid-rebirth (or a fleet ship exploding) when the host leaves stays in the battle uncontrolled (only if the host ever becomes a client of its own world) | CMB-01, 07-01, 06-04, L06-3, L07-2, L07-3, L08-3 (its disconnect part) | Latent |
| F66 | **Fixed** (`1658718`, and the review fixes after it: a count of waiting ships a side, a leftover one dropped without ending the battle): `LeaveNow` doesn't spawn the next standalone ship when the display list is full (only if a side with a waiting ship outside an armada calls `Leave`) | 07-04 | Latent |
| F67 | **Fixed** (`5062d99`, and the review fixes after it: the index cut to UQM's 16-bit COUNT): Talk colour-map indexes use a signed remainder, and the talk screen encodes the colour map and fade unclamped (every script passes a literal non-negative index today) | 09-07 | Latent |

## For the owner (design, or a departure from UQM)

| # | Question | Sources |
|---|---|---|
| F68 | **Decided** (2026-12-12: kept shared, the owner's answer; `differences.md` row 94 says so): The Ur-Quan's memory of the hypnosis is shared, so a second hypnotised captain is greeted as a repeat victim. The review rates it Info: the owner's rule that story flags are shared already covers it; make it per player only if you want an exception | COM-04 |
| F69 | **Decided** (2026-12-12: UQM's behaviour kept for both, the owner's answer): The Zoq-Fot-Pik's tongue counter (and the Slylandro's weapon counter) underflow on two hits in one frame, as in UQM, a little likelier in co-op: keep UQM's behaviour or fix it as a recorded departure? | 08-03, 08-04 |

## Info (no action needed unless the code is touched)

| # | Note | Sources |
|---|---|---|
| F70 | Code tidiness: nullable warnings, `RosterPanel` throwaway, the `DeviceUsed` enum check and the always-appended `_log`, `AddonRow`'s undisposed cancellation source, `Main.cs` size and duplicated upload code, unused local and repeated lookups in `BattleLooks`, the font set implicitly in `ShowShipCrew`, `IlwrathShip`'s duplicated init, comments | 01-14, 01-15, 02-13, 02-14, 08-08, 01-09 (2) |
| F71 | Defensive checks for values that can't be bad today: ambient animation index `>= 0`, color-fade redraws while paused, `UqmCanvas.Clear`'s clip origin, fade arithmetic and entry lengths, degenerate animation frames, clocks without reset, `RunningAway` classing the Sa-Matra, `Orz.Aboard`'s reference without the ship's identity, the second player's `PassedThrough` one frame late, `FollowSystemStory`'s moon check, `CommView.Show`'s early return | 02-12, 03-05, 03-06, 03-08, 03-11, 03-12, 07-07, 08-05, 12-10, L02-3, L02-4, L12-3 |

## Dropped (checked, nothing to fix)

- **Inaccurate:** 03-03 (each meeting's talk has a new key), 03-07 (matches UQM), 04-07 (no trigger), 06-10 (`StartEncounter` already caps ships), 09-06 (matches UQM); leads: L01-5, the guest handlers (each checks its arguments); L12-1, a stale `StarJustLeft` (the crossing clears it); L12-2, the hypnosis radius (matches UQM's genpet.c).
- **Not a defect:** 04-01 (the giving screen is covered and its keys taken), 04-04 (UnreliableOrdered drops late snapshots), 05-08 (copies UQM), 05-09, 05-10, 06-08, 06-09 (unreachable: the guard is elsewhere or only tests call it), 06-03 (latent, and saves made in play load), 07-06 (`differences.md` row 53), 12-08 and L01-2 (main thread only), 01-09 (3) (the content package kept open is used for the session), L08-1 (a fleeing player kept as a target, row 48), L04-2 (= 04-01), L05-3 (= 05-09), L06-4 (= 06-03), L06-2's first part (the frame's rest after a story pause).
- **UQM's own behaviour:** 12-04 (recorded in row 70); 07-09 (the Sa-Matra's immediate weapon without a function, unreachable), 07-10 (`ModifySilhouette`'s uncapped loop on bad content), 08-06 (the phoenix's stale reference, overwritten on every warp-in). 08-03 and 08-04 are F69 above (decided: UQM's behaviour kept).
