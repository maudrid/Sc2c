# Gemini audit 1, slice 09-comm-engine-and-scripts-1

Converted from Gemini's raw output (`audit_raw/09-comm-engine-and-scripts-1.json`); the text is Gemini's, unedited and unverified. Files reviewed: 19.

## Summary

Audited all 19 files in slice 09-comm-engine-and-scripts-1 covering the Comm conversation engine (Talk, CommScript, DialogueLocks, TalkRules, TalkLibrary, TalkEvent, TalkPage, TalkScreen, TalkShip, TalkView, BioSale, MineralSale, OutTakes) and scripts Arilou..Ilwrath. The engine and scripts are exceptionally faithful to UQM 0.8.0 with strong wire validation, but the audit uncovered 2 High, 2 Medium, and 3 Low issues—most notably: (1) ArilouScript permanently failing to set UMGAH_ZOMBIE_BLOBBIES (softlocking the Talking Pet quest) if a player disconnects or the host saves mid-talk during the first QuasiSpace homeworld visit; (2) a host crash in co-op when TalkRules["ilwrath"] interacts with GameWorld.MayMeet/ConversationTalk if Visit.Starter leaves the opening Earth Ilwrath fight and meets an Ilwrath while PROBE_ILWRATH_ENCOUNTER is still 1; (3) TalkRules["starbas"] misclassifying a docked guest's ordinary starbase menu talk as a story talk while CHMMR_BOMB_STATE == 2; and (4) ChmmrScript leaving CHMMR_EMERGING stuck at 1 and skipping ChmmrFree on mid-talk disconnect/save.

## Strengths

- Remarkably faithful UQM 0.8.0 conversation engine in Talk.cs, including trackplayer chunk/callback emulation, 16-bit phrase-table wrapping, bit-overflow spillover into held device fields, and deterministic per-talk PRNG seeding verified against UQM golden recordings.
- Clean wire codec validation in TalkView.Decode, TalkScreen.Decode, BioSale.Decode, and MineralSale.Decode with explicit upper bounds on list counts, string lengths, enum values, animation indices, and trailing-byte checks.
- Well-structured co-op primitives: DialogueLocks with RACE_SHIP_FOR_COMM mapping (including Ur-Quan drone -> Ur-Quan lock), CommScript.SettlesWhenDropped/DroppedUnfinished hook (well used by DruugeScript for slavery accounting on mid-talk disconnect/save), and clean per-ship vs recorded-field device mediation in Talk.HeldDevice.
- All six audited scripts (Arilou, BlackUrquan, Chmmr, Commander, Druuge, Ilwrath) faithfully port UQM's branching, visit counters, out-takes, and special mechanics (including ChmmrScript.Rebuild's 'Beating Game Differently' module compression and CommanderScript's low-power colour-map/ambient/alt-song handling).

## Findings

### 09-01: Mid-talk disconnect or save on first Arilou homeworld visit permanently skips UMGAH_ZOMBIE_BLOBBIES (softlocking Talking Pet quest)

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate (= COM-01). Severity: High (keep). Corrections: The same overstatement as COM-01. It does name the attack-the-Arilou recovery, but calls it obscure rather than noting that it disproves "permanently". It doesn't notice the `GOT_PART_YET` branch (its own text names the condition `KNOW_ARILOU_WANT_WRECK` 0) or the angry branch. verification.md's "Holds, High, = COM-01" is right in substance but repeats "for good". Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F01 (fixed in `c3ccaf8`).
- **Category:** Save / Load
- **Where:** `src/Crateris.Core/Comm/Scripts/ArilouScript.cs`, lines 452, 475, 507-509, 522-544
- **Symbol:** `ArilouScript.Intro, ArilouScript.PostEncounter`

**Evidence:**

```text
In ArilouScript.Intro(), the first QuasiSpace homeworld visit immediately writes ARILOU_HOME_VISITS = 1 before offering replies (lines 452, 475, and 507-509 via Greeting()). The critical story transitions—UMGAH_ZOMBIE_BLOBBIES = 1, UMGAH_VISITS = 0, UMGAH_HOME_VISITS = 0, and ARILOU_MANNER = 3—only run in ArilouScript.PostEncounter() (lines 535-543), gated on `if (InQuasiSpace && GetGameState("ARILOU_HOME_VISITS") <= 1)`. However, ArilouScript does not override CommScript.SettlesWhenDropped or DroppedUnfinished. When a player disconnects mid-talk (GameWorld.AbandonMeeting -> Talk.DropUnfinished()) or the host saves mid-talk and later loads that save (HostSave.ToJson -> Talk.SettleDroppedIn()), PostEncounter() never runs while ARILOU_HOME_VISITS = 1 is already committed/saved. On the next homeworld visit (under normal ARILOU_MANNER == 0 and KNOW_ARILOU_WANT_WRECK == 0), Intro() runs Greeting(1, ...) (lines 507-509), incrementing ARILOU_HOME_VISITS to 2, so PostEncounter()'s `ARILOU_HOME_VISITS <= 1` check permanently evaluates to false.
```

**Impact:** ArilouScript.cs:537 is the only place in the entire game that sets UMGAH_ZOMBIE_BLOBBIES = 1. If a player disconnects or the host saves during the first Arilou homeworld conversation (before ending it), UMGAH_ZOMBIE_BLOBBIES is never set and ARILOU_MANNER never becomes 3. While the Umgah remain alive, PetsWorld.Start() keeps starting the infinite Umgah fleet talk instead of the Talking Pet's zombies, effectively blocking the Talking Pet main-quest item unless the player waits years for the Kohr-Ah to exterminate the Umgah or discovers the obscure workaround of attacking the friendly Arilou in hyperspace to reset ARILOU_HOME_VISITS = 0.

**Recommendation:** Override SettlesWhenDropped and DroppedUnfinished in ArilouScript (following the CommScript/DruugeScript pattern): track whether Intro() ran in QuasiSpace with ARILOU_HOME_VISITS <= 1, and in DroppedUnfinished(ITalkStory story) settle UMGAH_ZOMBIE_BLOBBIES = 1, UMGAH_VISITS = 0, UMGAH_HOME_VISITS = 0, and (if ARILOU_MANNER < 2) ARILOU_MANNER = 3.

### 09-02: Unhandled host crash if opening visit starter leaves Earth Ilwrath fight and meets an Ilwrath while PROBE_ILWRATH_ENCOUNTER is 1

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → Medium (verification.md right). Corrections: None material. It says it "crashes the host server"; per verification.md, an uncaught throw that stops the world stepping on. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F05 (fixed in `1c470a6`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Comm/TalkRules.cs`, `src/Crateris.Core/World/GameWorld.Meetings.cs`, lines TalkRules.cs:30; GameWorld.Meetings.cs:78-79, 160, 206-214
- **Symbol:** `TalkRules.IsStory, GameWorld.MayMeet, GameWorld.TalkHolder, GameWorld.ConversationTalk`

**Evidence:**

```text
TalkRules.cs:30 defines `["ilwrath"] = story => story.Get("PROBE_ILWRATH_ENCOUNTER") != 0`. During the Sol opening's Ilwrath battle (VisitStep.IlwrathFight), PROBE_ILWRATH_ENCOUNTER remains 1 until CommanderScript.ByeBye clears it after the battle, while StoryPaused is false so gameplay continues. If a teammate joins the Ilwrath battle and Visit.Starter disconnects (retreating via SettleStarter) and rejoins, Visit.Starter can fly freely while Visit.Step == VisitStep.IlwrathFight and PROBE_ILWRATH_ENCOUNTER == 1. If Visit.Starter then encounters an Ilwrath ship or orbits the Ilwrath homeworld, GameWorld.MayMeet() calls TalkHolder("ILWRATH_CONVERSATION") (GameWorld.Meetings.cs:206-214), which sees TalkRules.IsStory("ilwrath", story) == true and returns Visit.Starter.Id. Because `holder == player.Id`, MayMeet() returns true (line 160), starts the meeting, and calls ConversationTalk() (GameWorld.Meetings.cs:78-79), which immediately throws `InvalidOperationException("the ilwrath talk is story: a race met in space starts an ordinary talk")`.
```

**Impact:** Unhandled InvalidOperationException crashes the host server in co-op when the opening visit's starter leaves the Earth Ilwrath fight (while another player continues fighting) and encounters an Ilwrath ship/world before the fight finishes.

**Recommendation:** Do not allow MayMeet() to pass when a race's talk is blocked by TalkRules.IsStory() (even if the player is Visit.Starter)—only allow holder == player.Id for actual DialogueLocks holders, or distinguish whether the Ilwrath talk is the Sol opening vs a space/world encounter (TalkHolder should reject all players for ordinary meetings whenever TalkRules.IsStory(script, story) is true).

### 09-03: TalkRules classifies docked guest's Starbase menu talk as a story talk while CHMMR_BOMB_STATE == 2

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: "Setting WasStory/Story inconsistently" has no effect: those are read only for `GameWorld.Visit` (GameWorld.cs:221, :568, :1537), which a docked guest's visit never is (:1119-1121). Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F19 (fixed in `4c83cec`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Comm/TalkRules.cs`, `src/Crateris.Core/World/StarbaseVisit.cs`, lines TalkRules.cs:31-34, 120-123; StarbaseVisit.cs:279-280, 409-415
- **Symbol:** `TalkRules.IsStory, StarbaseVisit.TalkToCommander`

**Evidence:**

```text
TalkRules.cs:31-34 comments that the allied commander is story on arrival and "from the starbase's menu, ordinary", yet implements `["starbas"] = story => story.Get("MOONBASE_ON_SHIP") != 0 || story.Get("CHMMR_BOMB_STATE") == 2` with no menu/arrival distinction. When the host selects "proceed" at the Chmmr, CHMMR_BOMB_STATE immediately becomes 2 while the host's closing lines (TAKE_2_WEEKS) play and StoryPaused is still false. A guest who is already docked at the starbase menu (VisitStep.Menu) can click Talk to Commander (GameWorld.TalkToCommander -> StarbaseVisit.TalkToCommander -> StartTalk(VisitStep.MenuTalk, "starbas", ...)), which calls TalkRules.IsStory("starbas", _world.Story!) (StarbaseVisit.cs:280) and gets `true`. StarbaseVisit then marks TalkIsStory = true, WasStory = true, and records the talk in `_storyTalks`, even though GameWorld.Visit is null and no other player is shown the talk. Consequently, GameWorld.AfterVisitChanged (GameWorld.cs:1523) skips TellTalkEffects() because `v.IsStoryTalk(talk)` is true.
```

**Impact:** A docked guest's ordinary starbase menu conversation with the Commander during CHMMR_BOMB_STATE == 2 is misclassified as a story talk inside StarbaseVisit despite never being broadcast to other players, silently suppressing TellTalkEffects notices (e.g., Arilou fleet additions or bulletins) and setting WasStory/Story inconsistently on a non-opening visit.

**Recommendation:** Either pass VisitStep / context (or an `ordinary` flag) so StarbaseVisit.TalkToCommander() always starts VisitStep.MenuTalk with `story: false` (matching the comment on TalkRules.cs:32-33), or refuse TalkToCommander while CHMMR_BOMB_STATE == 2.

### 09-04: Mid-talk disconnect or save while freeing Chmmr leaves CHMMR_EMERGING permanently set and skips ChmmrFree()

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate (mechanism). Severity: Medium → Low. Corrections: The window is understated: a drop after the first reply (`CHMMR_EMERGING` already 0) also skips the logs branch. "`CHMMR_EMERGING` stuck" is harmless: it's read only at ChmmrScript.cs:464, behind `CHMMR_UNLEASHED`, and DeviceUses.cs:263 gates on `CHMMR_UNLEASHED`. What's lost is dialogue plus `AWARE_OF_SAMATRA`, which is also set by the Pet, the Ur-Quan and the Kohr-Ah (TalkingPetScript.cs:444, UrquanScript.cs:344, BlackUrquanScript.cs:288) and read only by dialogue (StarbaseScript.cs:428; chmmrc.c:338, :427). The bomb path and the alliance (`NotReady`'s `tech_help`) still work. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F16 (fixed in `c3ccaf8`).
- **Category:** Save / Load
- **Where:** `src/Crateris.Core/Comm/Scripts/ChmmrScript.cs`, lines 247, 450, 464-496
- **Symbol:** `ChmmrScript.Intro, ChmmrScript.ChmmrFree`

**Evidence:**

```text
When the Sun Device frees the Chmmr, GameWorld.Chmmr.cs:81 sets CHMMR_EMERGING = 1. In ChmmrScript.Intro() (lines 464-496), if the Chmmr were never visited while shielded (CHMMR_HOME_VISITS == 0), Intro() offers `i_am_captain0`/`i_am_savior`/`i_am_silly` and immediately executes `SetGameState("CHMMR_UNLEASHED", 1)` (line 493), while `SetGameState("CHMMR_EMERGING", 0)` is only executed later inside ChmmrFree() (line 247). ChmmrScript does not override SettlesWhenDropped / DroppedUnfinished. If the player disconnects or the host saves and reloads before answering that initial prompt, CHMMR_UNLEASHED is 1 while CHMMR_EMERGING stays 1. Subsequent visits take `else if (GetGameState("CHMMR_UNLEASHED") != 0)` (line 450), so ChmmrFree() is never reached again.
```

**Impact:** CHMMR_EMERGING remains permanently stuck at 1 in the story state and save file, and the player permanently misses the ChmmrFree() logs analysis (including setting AWARE_OF_SAMATRA = 1 if not already set). (Because CHMMR_UNLEASHED is checked before CHMMR_EMERGING in Intro(), the Chmmr bomb progression itself still works.)

**Recommendation:** Override SettlesWhenDropped (`GetGameState("CHMMR_EMERGING") != 0 && GetGameState("CHMMR_UNLEASHED") != 0`) and DroppedUnfinished in ChmmrScript to clear CHMMR_EMERGING to 0 when the talk is dropped or saved unfinished.

### 09-05: TalkView.AddLine ignores trackplayer no_page_break after MultiTrackQueued, inserting spurious subtitle page breaks

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: It says "any future ... sequence", but Melnorme sales hit it today: `SOLD_LIFE_DATA1`, then `NPCNumber`, then `SOLD_LIFE_DATA2` (MelnormeScript.cs:792-794), since the Melnorme also have number speech. It only shows with voice clips present: without them `NPCPhraseSplice`/`NPCNumber` queue no multi-track and the line has no clip, so it joins anyway. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F30 (fixed in `1694585`).
- **Category:** UQM / Design Fidelity
- **Where:** `src/Crateris.Core/Comm/TalkView.cs`, `src/Crateris.Core/Comm/TalkScreen.cs`, lines TalkView.cs:162-177; TalkScreen.cs:211-213
- **Symbol:** `TalkView.AddLine, TalkScreen.Of`

**Evidence:**

```text
In Talk.cs:316-320, 329-333, and 873-874, Talk accurately emulates UQM trackplayer.c's `no_page_break` flag: after MultiTrackQueued (from NPCPhraseSplice with a clip, or NPCNumber with NumberSpeech), the next LineQueued with a clip joins the existing track (`_trackCount` does not increment, and `_lineTracks` records the same track number). However, TalkView.AddLine (TalkView.cs:162-177) unconditionally starts a new element in `lines` on every `LineQueued { Clip: not null }` without checking whether it was joined to the previous track. CommScreen.Show() (CommScreen.cs:187) then splits each `lines` entry separately into subtitle pages. In SlylandroScript.cs:130-134 (`NPCPhrase("THIS_IS_PROBE_40"); SayCoord(dy); NPCPhraseSplice("THIS_IS_PROBE_41"); SayCoord(dx); NPCPhrase("THIS_IS_PROBE_42");`), THIS_IS_PROBE_42 is forced onto a separate subtitle page instead of continuing on the same page as in UQM.
```

**Impact:** Spurious subtitle page break in the middle of the Slylandro Probe's coordinate readout (and any future NPCPhraseSplice / NumberSpeech sequence followed by NPCPhrase), diverging from UQM 0.8.0's `no_page_break` subtitle paging.

**Recommendation:** Have TalkView.AddLine join a `LineQueued { Clip: not null }` onto `lines[^1]` when `talk.TrackOf(eventIndex)` equals the previous line's track (and keep TalkScreen.Of line 211 aligned with the same track-joining rule so ScreenChange line indices stay in sync with TalkView.Lines).

### 09-06: Talk.SetSegue leaves _instantVictory and _defeated flags sticky when overwritten with Peace or Hostile

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Inaccurate (not a defect). Severity: Low → none. Corrections: The claim that UQM's `setSegue` clears `INSTANT_VICTORY` on Peace or Hostile is false. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Comm/Talk.cs`, lines 665-694
- **Symbol:** `Talk.SetSegue, Talk.Segue`

**Evidence:**

```text
In Talk.cs:665-694, `Segue` computes `Get("BATTLE_SEGUE") == 0 ? (_defeated ? Segue.Defeat : Segue.Peace) : (_instantVictory ? Segue.Victory : Segue.Hostile)`. However, `SetSegue(Segue.Peace)` only sets `BATTLE_SEGUE = 0` without clearing `_defeated` or `_instantVictory`, and `SetSegue(Segue.Hostile)` only sets `BATTLE_SEGUE = 1` without clearing `_instantVictory` or `_defeated`. In UQM's commglue.c (`setSegue`), setting Peace or Hostile clears `INSTANT_VICTORY`.
```

**Impact:** Calling SetSegue(Segue.Victory) followed by SetSegue(Segue.Hostile) continues to report Segue.Victory, and SetSegue(Segue.Defeat) followed by SetSegue(Segue.Peace) continues to report Segue.Defeat. No existing UQM script currently overrides Victory or Defeat after setting them, so this is a latent API correctness bug.

**Recommendation:** Clear `_instantVictory = false; _defeated = false;` in the Peace and Hostile cases of Talk.SetSegue (and clear the opposite flag in Victory/Defeat).

### 09-07: Signed remainder in Talk color-map indexing and unclamped Fade/ColorMap values in TalkScreen.Encode

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low (latent). Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F67 (fixed in `5062d99`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/Comm/Talk.cs`, `src/Crateris.Core/Comm/TalkScreen.cs`, lines Talk.cs:201, 204-208; TalkScreen.cs:265, 280-281
- **Symbol:** `Talk.SetColorMap, Talk.XFormColorMap, TalkScreen.Encode`

**Evidence:**

```text
Talk.SetColorMap (Talk.cs:201) and Talk.XFormColorMap (Talk.cs:207) compute `index % _colorMapCount` using C# signed remainder instead of UQM's unsigned COUNT wrap (`(ushort)index % _colorMapCount`), allowing a negative index to produce a negative ColorMap / Fade value. Additionally, TalkScreen.Encode (TalkScreen.cs:265, 280-281) writes `ColorMap`, `c.Value`, and `c.Time` directly as `(ulong)` without clamping (unlike `intro.Time` at line 263 and `c.Line` at line 275), whereas TalkScreen.Decode (lines 301, 321-322) throws InvalidDataException if those values exceed MostColorMap (255) or MostTime (32767).
```

**Impact:** If a script or caller ever passes a negative colour map index or a fade time > 32767 (or negative), TalkScreen.Encode will produce a frame that every guest client's TalkScreen.Decode rejects with InvalidDataException. No current script passes out-of-range values.

**Recommendation:** Use unsigned COUNT wrapping `(ushort)index % _colorMapCount` in Talk.SetColorMap and Talk.XFormColorMap (matching EntryNumber on line 705), and clamp `ColorMap`, `Fade.Value`, and `Fade.Time` in TalkScreen.Encode to `[0, MostColorMap]` / `[0, MostTime]` just as `intro.Time` and `c.Line` are clamped.

## Cross-module leads

- Audit all other CommScript subclasses that override PostEncounter() (MelnormeScript, OrzScript, PkunkScript, SpathiHomeScript, SpathiScript, StarbaseScript, UmgahScript, UrquanScript) and any scripts that set irreversible progress flags in Intro() before clearing/completing them in a later reply or PostEncounter(). None except DruugeScript override CommScript.SettlesWhenDropped / DroppedUnfinished, so any script with Intro()-mutated counters gated in PostEncounter() is vulnerable to the same mid-talk disconnect / mid-talk save bug found in ArilouScript (09-01) and ChmmrScript (09-04). *(Accuracy review 1, L09-1: Partly accurate (the class exists; no new case among the eight; the override claim is wrong). Severity: Low (open sweep). In the findings list as F16 (fixed in `c3ccaf8`).)*
- Check GameWorld.Meetings.cs:78-79, 160, 206-214 (MayMeet / TalkHolder / ConversationTalk) in the World/Meetings slice: TalkHolder attributes a story-rule lock to (StoryShown ?? Visit)?.Starter.Id, and MayMeet allows holder == player.Id through, which crashes ConversationTalk with InvalidOperationException when Visit.Starter leaves the opening Ilwrath fight and meets an Ilwrath in space while PROBE_ILWRATH_ENCOUNTER is still 1 (see 09-02). *(Accuracy review 1, L09-2: Same as 09-02 / 06-02 path (1) (Accurate). Severity: Medium. In the findings list as F05 (fixed in `1c470a6`).)*
- Check StarbaseVisit.cs:279-280, 409-415 and GameWorld.cs:1244-1256, 1523 in the Starbase/World slice: VisitStep.MenuTalk calls TalkRules.IsStory("starbas", _world.Story!), which returns true while CHMMR_BOMB_STATE == 2 even for a docked guest's ordinary menu talk, suppressing TellTalkEffects notices (see 09-03). *(Accuracy review 1, L09-3: Same as 09-03 (Accurate). Severity: Low. In the findings list as F19 (fixed in `4c83cec`).)*
