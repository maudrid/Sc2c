# Comm (the talk engine and the race scripts)

Scope: `src/Crateris.Core/Comm`, 40 files, 19,256 lines:
- **The engine, 13 files, about 3,350 lines:** `Talk.cs`, `CommScript.cs`, `TalkRules.cs`, `DialogueLocks.cs`, `TalkLibrary.cs`, `TalkShip.cs`, `TalkEvent.cs`, `TalkPage.cs`, `TalkView.cs`, `TalkScreen.cs`, `OutTakes.cs`, `BioSale.cs` and `MineralSale.cs`.
- **The 27 race scripts in `Comm/Scripts`, about 15,900 lines.** Each was compared branch by branch with its UQM 0.8.0 original in `src/uqm/comm/<race>/*.c`.

Where the co-op rules are carried out in World code, I followed the calls into it only as far as needed: the dialogue locks on disconnect (`GameWorld.Leave`), a talk dropped mid-way (`AbandonMeeting`, `HostSave`), and the opening taken back (`StarbaseVisit.Undo`).

The area is in very good health.
- **The engine** is a careful port of `comm.c`, `commglue.c` and the track player's callback timing. That includes the phrase-index wrap, `shared_phrase_buf` being read when the replies are shown, `DeltaSISGauges`' clamps (checked against `sis.c`), `InitCommunication`'s attack path, and the field-overflow behaviour.
- **The wire decoding** of views, screens and sales bounds every count and value.
- **The race scripts** are verified by golden recordings made from UQM's own code, which walk many paths each (`tools/extract/golden_uqm.py`'s `*_starts`). Branch by branch, conditions, state writes, phrase disables, counter wraps and field widths all matched UQM wherever compared.

The real defects are all in what UQM can't have: a talk left before its end. A guest leaves the game mid-talk, or the host saves mid-talk; a meeting isn't saved, but what the talk already wrote to the shared story is.
- Only four scripts settle a dropped talk (`DroppedUnfinished`: the Druuge, the Thraddash, the Umgah and the Talking Pet).
- Two more scripts leave the story stuck for good when dropped at the wrong moment: the Arilou at home and the Syreen.

There is also a small class of one-way flags that assume credits or goods only come through the talk itself.

## Findings

### COM-01: A first Arilou homeworld talk left before its end loses the Umgah zombies and the Arilou's lasting friendship for good
- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: High (keep; borderline Medium given the rare trigger and the recovery). Corrections: "For good" / "the post branch never fires again" is overstated: (1) after the portal reply (`KNOW_ARILOU_WANT_WRECK` 1, no spawner) the next homeworld visit takes the `NO_PORTAL_VISITS` greeting, leaves `ARILOU_HOME_VISITS` at 1, and its end sets the zombies; (2) `:475` is the angry branch, which sets the field to 1 on every visit, so a drop there heals; (3) attacking a hyperspace Arilou group (hostile at init while `ARILOU_MANNER` isn't 3) resets `ARILOU_HOME_VISITS` to 0 (`PostEncounter` :526-532), and the next homeworld talk sets the zombies and manner 3. The refs are right. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F01 (fixed in `c3ccaf8`).
- **Category:** correctness
- **Confidence:** Confirmed
- **Where:**
  - `src/Crateris.Core/Comm/Scripts/ArilouScript.cs:452` and `:475`: Intro sets `ARILOU_HOME_VISITS` to 1 at once, and `:457` sets `MET_ARILOU`.
  - `:505-509`: later visits count `ARILOU_HOME_VISITS` up.
  - `:522-544`: `PostEncounter`'s homeworld branch, which runs only while `ARILOU_HOME_VISITS <= 1`.
  - The script has no `SettlesWhenDropped` / `DroppedUnfinished`.
  - UQM: `arilouc.c:663`, `:701`, `:815-826`.
- **What:** UQM's `post_arilou_enc` makes the Umgah the Talking Pet's zombies again (`UMGAH_ZOMBIE_BLOBBIES` 1, their visits reset) and makes the Arilou friends for good (`ARILOU_MANNER` 3). It does this after the first homeworld talk (or the angry one), keyed on `ARILOU_HOME_VISITS <= 1`. The port writes the Intro's `MET_ARILOU` / `ARILOU_HOME_VISITS` to the shared story at once, but runs `PostEncounter` only at the talk's end (`Talk.cs:557`, `:650`). A talk dropped mid-way skips it:
  - `GameWorld.AbandonMeeting` calls `DropUnfinished` only for scripts that settle.
  - `HostSave` settles only those same talks.
  - The Arilou talk is ordinary (`TalkRules.cs`), so it isn't handed to another player.

  UQM's abort loses the Intro's writes too, so its first visit simply comes again. The port keeps them and loses the post-encounter.
- **Failure scenario:** A guest in QuasiSpace meets the Arilou at home for the first time, then disconnects before the talk ends. Or the host saves mid-talk and that save is loaded later. No deliberate save is needed: the host's 60 s autosave (`game/scripts/Main.cs:1223-1228`) and the save on closing the window (`Main.cs:1723-1724`) store the mid-talk state too, so a host who quits mid-talk and reloads hits it (verification pass, 2026-12-08).
  - The story keeps `ARILOU_HOME_VISITS` = 1 with no zombies.
  - Every later homeworld talk counts the visits to 2 or more, so the post branch never fires again.
  - `UMGAH_ZOMBIE_BLOBBIES` is never set, so the Talking Pet's world never gets its zombies: the Pet's talk comes only once the Umgah are gone (`PetsWorld`).
  - The Arilou never become friends for good: hyperspace Arilou go on opening hostile (`ArilouScript.Init`).
- **Suggested fix:** Have the Intro note in a script field that this talk is at home (`ARILOU_SPACE_SIDE` is the talk's own, and `StoryOnly` can't read it). Then:
  - Override `SettlesWhenDropped` as "at home && `ARILOU_HOME_VISITS` <= 1".
  - In `DroppedUnfinished(story)`, apply the homeworld branch: the zombies, `UMGAH_VISITS` and `UMGAH_HOME_VISITS` set to 0, and `ARILOU_MANNER` 3 unless it's 2 or more. Leave out the hostile branch, since a dropped talk has no fight.
  - Record it in `differences.md` beside rows 86 and 87.

### COM-02: A Syreen talk left between the "horrible truth" and the shuttle makes the shuttle, and the Syreen's whole story, unobtainable
- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High. Corrections: None (the greeting says `FOUND_VAULT_YET_1/2` only on the first two visits, then nothing; immaterial). Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F02 (fixed in `c3ccaf8`).
- **Category:** correctness
- **Confidence:** Confirmed
- **Where:**
  - `src/Crateris.Core/Comm/Scripts/SyreenScript.cs:368-377` (`look_at_egg_sacks`: `SYREEN_KNOW_ABOUT_MYCON` = 1, then `SyreenShuttle`).
  - `:207-272` (`SyreenShuttle`: the way out is offered only after `where_is_it` or `been_there`, which give `SYREEN_SHUTTLE` and `SYREEN_SHUTTLE_ON_SHIP`).
  - `:577-607` (the next visit's Intro: with `SYREEN_KNOW_ABOUT_MYCON` set and the vault still locked, it goes to `SyreenVault`, which offers only a hint and goodbye).
  - UQM: `syreenc.c:554-563`, `:443-449`, `:807-820` (its `MUST_ACT` branch for a missing shuttle is `#ifdef NEVER`).
- **What:** In UQM this stretch of the talk can't be left without taking the shuttle, and an abort loses `SYREEN_KNOW_ABOUT_MYCON` too. The shuttle is given nowhere else: in the port the only writes are these two in `SyreenScript`. The port puts `SYREEN_KNOW_ABOUT_MYCON` in the shared story at once, and the script has no drop settlement.
- **Failure scenario:** A guest shows the Syreen an egg case and hears `HORRIBLE_TRUTH`. They disconnect, or the host saves and that save is loaded later, before the guest answers `where_is_it` or `been_there`. (No deliberate save is needed: the host's 60 s autosave, `game/scripts/Main.cs:1223-1228`, and the save on closing the window, `Main.cs:1723-1724`, store the mid-talk state too, so the host quitting mid-talk and reloading is enough; verification pass, 2026-12-08.) From then on:
  - Every Syreen talk greets with `FOUND_VAULT_YET` and offers no shuttle.
  - The vault never opens (`StoryWorlds.cs:458`, `:548` need `SYREEN_SHUTTLE_ON_SHIP`).
  - The ambush, the Mycon trick and the Syreen alliance are lost for good.
- **Suggested fix:** Either of these:
  - (a) Track in a script field "revealed, no shuttle given yet". Settle while it holds by setting `SYREEN_KNOW_ABOUT_MYCON` back to 0. Egg cases aren't used up, so the reveal can come again.
  - (b) Add a port-only Intro branch that goes to `SyreenShuttle` when `SYREEN_KNOW_ABOUT_MYCON` is set and `SYREEN_SHUTTLE` isn't (UQM's own disabled `MUST_ACT` idea), recorded in `differences.md`.

  Also check the other scripts for this class as a rule: any write to the shared story followed by replies that must be answered before an end that completes it.

### COM-03: The Melnorme's "buy" and "sell" latches ignore credits given and rainbow worlds found mid-talk
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: `:909` is `if (PhraseEnabled("sell"))`, not a `DisablePhrase` (the only `DisablePhrase("sell")` is :849). Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F18 (fixed in `1d90d14`).
- **Category:** correctness
- **Confidence:** Confirmed ("buy"), Plausible ("sell")
- **Where:**
  - `src/Crateris.Core/Comm/Scripts/MelnormeScript.cs:587-593` (`_askedToBuy = true` with no credits).
  - `:907-908` ("buy" offered only while `!_askedToBuy`).
  - `:831` (the only reset in the talk, in `DoSell`).
  - `:849` and `:909` (`DisablePhrase("sell")` once nothing is left to sell).
  - UQM: `melnorm.c:986-991`, `:1261`, `:1279`, `:1365-1367`.
- **What:** UQM's `AskedToBuy` is cleared only by selling, which was the only way its one player could get credits. In the port, credits can be given to a player in a talk, and the talk reads them live: `differences.md` row 19 says "a gift mid-talk counts". But once the player has asked to buy with none, "buy" never comes back in that talk. In the same way, "sell" stays blanked after a rainbow world (shared, row 81) is found by another player mid-talk.
- **Failure scenario:**
  1. Player A meets the Melnorme with fuel but no credits or bio data.
  2. A picks "buy" and hears `NEED_CREDIT`.
  3. Player B gives A 200 credits.
  4. A's menu offers no "buy" until A says goodbye and meets the Melnorme again.
- **Suggested fix:** In `NatureOfConversation`, clear `_askedToBuy` when `GetAvailableCredits() != 0`. Optionally offer "sell" again when `NewRainbows() != 0 || Sis.BioData != 0`. Neither case can arise in UQM's single-player flow, so the recordings stay valid.

### COM-04: The Ur-Quan's memory of the hypnosis is shared, so a second hypnotised captain is greeted as a repeat victim (unrecorded)
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Low → Info. Corrections: The fields really are shared. But it's hardly "unrecorded": the general rule "story flags are shared" (owner, 2026-11-12, rows 10/36/87) covers it. The scenario leaves out its precondition: B can be compelled only once the zombies come back (row 94), which needs a homeworld talk with `ARILOU_HOME_VISITS` <= 1 again (practically the Arilou being enemies for good, manner 2). UQM has `SUBSEQUENT_URQUAN_WAKE_UP` for exactly a second hypnosis, so it fits the race's memory. Refs are slightly off: the reads are at :169/:222 and the writes at :86/:93/:100/:144. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F68 (decided by the owner (2026-12-12)).
- **Category:** docs
- **Confidence:** Plausible
- **Where:**
  - `src/Crateris.Core/Comm/Scripts/UrquanScript.cs:168` (`UrquanHypno` reads `URQUAN_HYPNO_VISITS`).
  - `:226` (`MENTIONED_PET_COMPULSION`).
  - The writes, `:81-98`.
  - UQM: `urquanc.c:271`, `:324`.
- **What:** `PLAYER_HYPNOTIZED` is each ship's own (`differences.md` rows 36 and 94), and row 94 lets a second player be compelled once the Pet is taken. But `URQUAN_HYPNO_VISITS` and `MENTIONED_PET_COMPULSION` are shared story, and no row says so.
- **Failure scenario:**
  1. Player A is hypnotised and wakes before the Ur-Quan (`URQUAN_HYPNO_VISITS` becomes 1).
  2. Later, player B is compelled at the Pet's world.
  3. B gets `SUBSEQUENT_URQUAN_WAKE_UP`, the lines for a captain brought there a second time, and never the first-time questions.
  4. "compulsion" isn't offered if A already mentioned it.

  Nothing breaks; the dialogue just doesn't fit B.
- **Suggested fix:** The owner's call. Either record in row 94 that the Ur-Quan's memory of the hypnosis is the group's (as other races' memories are, row 87), or make both fields per ship like `PLAYER_HYPNOTIZED`.

### COM-05: The Talking Pet's class doc contradicts the code
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F56 (fixed in `a771cc3`).
- **Category:** docs
- **Confidence:** Confirmed
- **Where:** `src/Crateris.Core/Comm/Scripts/TalkingPetScript.cs:18-19` and `:49-51`, against `:552-561` and `src/Crateris.Core/World/GameWorld.LastBattle.cs` (`StartPepTalk`).
- **What:**
  - It says "the last battle's halves wait for the endgame", but the pep talk is run in `IN_LAST_BATTLE` since endgame item 5.
  - It says "a talk dropped unfinished leaves nothing to settle", but the same class overrides `SettlesWhenDropped` / `DroppedUnfinished` to clear `SHIP_TO_COMPEL`.
- **Failure scenario:** None at run time. A reader could take the drop handling for dead code and remove it.
- **Suggested fix:**
  - Drop the clause about the last battle waiting.
  - Say a dropped talk clears `SHIP_TO_COMPEL`, as every way out does, and that its own `PLAYER_HYPNOTIZED` isn't written back (row 94).

## Notes

- **Engine checked and sound:**
  - **The talk's flow:**
    - The talk's start, hail and attack match `InitCommunication`, as do `EndIfSilent`'s post-encounter and uninit.
    - The track player's callback timing and `TalkingFinished` match.
    - `Choose`'s index is validated; both callers also check the round, and a dropped talk refuses replies.
  - **Phrases and replies:**
    - The phrase-number wrap (`(ushort)(index - 1) % count`) and the alliance-name index match `commglue.c`'s 0-based `SetAbsStringTableIndex`.
    - `shared_phrase_buf` is read at display time, as UQM's pointer is.
    - `MaxReplies` is guarded.
  - **Story state:**
    - Device fields are routed before the not-shared check, in both `Get` and `Set`.
    - The overflow write's handling of held devices is correct.
    - `SettleDroppedIn` works on a saved copy only.
  - **Wire decoding:** `TalkView.Decode`, `TalkScreen.Decode`, `BioSale.Decode` and `MineralSale.Decode` bound every count and enum. A mineral category is at most 8,000, inside its `ushort` bound.
  - **Performance:** a view rebuild walks the talk's events, but talks are short and the work happens per reply, so it isn't a hot spot.
- **Co-op rules:**
  - **Dialogue locks:** they are keyed by `RACE_SHIP_FOR_COMM` (checked against `races.h`), with the drone under the Ur-Quan. `GameWorld.Leave` releases every lock of a leaving player (`ReleaseAll`), and a meeting's lock is released at its end (`ReleaseMeetingLock`).
  - **The answerer's ship:** a story talk's ship is the replier's as replies pass on (`AnswererTalkShip`). An ordinary meeting's talk is its one player's.
  - **Fixed at the talk's start:** `HostAnswering` and `BombShipAtSaMatra` are set once, which is right because the Chmmr's and the Pet's talks are never story and so never passed on.
  - **Taking back an opening:** fields written are restored from the talk's `StateSet` events, events run at once from `RanAtOnce`, ship changes per player from `AnswererTalkShip`, and ships given to the host's fleet one by one. `StarbaseScript.PostEncounter`'s bomb install is the host's alone.
- **Scripts with no defect found:**
  - Commander, Starbase, Melnorme apart from COM-03, Spathi, Spathi at home, Pkunk, Druuge, Shofixti, Ur-Quan apart from COM-04, Kohr-Ah, Utwig, Supox, Orz, Chmmr, Zoq-Fot-Pik, Slylandro, Slylandro at home, Thraddash, Umgah, Talking Pet apart from COM-05, VUX, Yehat, Yehat rebels, Mycon and Ilwrath.
  - The trade arithmetic matches UQM: the Melnorme's fuel, tech, bio and rainbow prices and the strip; the Druuge's crew, fuel, Maulers and the crew-price rise with its byte wrap; the starbase's mineral sale and bulletins.
  - The settlements for a dropped Druuge, Thraddash, Umgah or Pet talk work both on a leave and on a save.
- **Other drop paths checked:**
  - Fwiffo's `FOUND_PLUTO_SPATHI` 1→2 is in `PostEncounter`; a dropped Fwiffo talk is brought again by the world (`FwiffoPlayerLeft`, row 91).
  - The starbase's bomb install (`CHMMR_BOMB_STATE` 2→3) comes again after a save (row 87).
  - The Umgah's `MET_NORMAL_UMGAH` is harmless to lose.
  - Hostile-ending angers in the other scripts' `PostEncounter` don't apply to a dropped talk, which has no fight.
- **Seen but not reported** (the trigger is far-fetched): in the Druuge's `Buy` (`DruugeScript.cs:180-192`), "buy Rosy Sphere" offered while `ROSY_SPHERE` is 0 still takes 100 crew if, before it's chosen, another ship has taken the sphere from the Druuge's ruins. The device write is then refused (`SetTalkDeviceOf`). This needs the Druuge destroyed by the Kohr-Ah during that talk and another player landing in the meantime.
- **Not checked:** the dialogue text against the content package (the recordings cover it), and the World-side internals the scripts call (`Fleet.Room`/`Add`, the hypnosis journey, `PetsWorld`, `StoryWorlds`) beyond the reads needed above.
