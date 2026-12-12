# Gemini audit 1, slice 10-comm-scripts-2

Converted from Gemini's raw output (`audit_raw/10-comm-scripts-2.json`); the text is Gemini's, unedited and unverified. Files reviewed: 10.

## Summary

Audited all 10 comm scripts from Melnorme through Starbase (MelnormeScript, MyconScript, OrzScript, PkunkScript, ShofixtiScript, SlylandroHomeScript, SlylandroScript, SpathiHomeScript, SpathiScript, StarbaseScript). The 8 simpler race scripts (Mycon, Orz, Pkunk, Shofixti, Slylandro, SlylandroHome, Spathi, SpathiHome) are cleanly ported and faithful to UQM 0.8.0 with no bugs found. Five concrete issues were found in the two complex co-op-adapted scripts (MelnormeScript and StarbaseScript): two High-severity co-op bugs (Melnorme valuing/stripping guest landers and storage bays at 0 RU after CHMMR_BOMB_STATE >= 2, and a guest commander talk while CHMMR_BOMB_STATE == 2 prematurely firing and consuming STARBASE_BULLETIN_19) plus three Low-severity co-op/robustness edge cases.

## Strengths

- High UQM 0.8.0 script fidelity across all 10 scripts: phrase IDs, game-state field names/bit widths, stack ordering, color-map transforms, talking-anim toggles, and event scheduling match UQM's C scripts closely, with zero missing phrase IDs or gamestate typos across all 10 files.
- Well-isolated Melnorme RescueOnly path: touches zero shared story state and uses per-player rescue fields (`MELNORME_RESCUE_REFUSED`, `MELNORME_RESCUE_COUNT`), enabling safe concurrent rescue talks while another player holds the Melnorme dialogue lock.
- Thoughtful co-op adaptations throughout: `MelnormeScript.StripOffered` blocks concurrent mineral gifts while a strip is offered, `TakeStrip` applies deltas instead of restoring a snapshot so mid-talk gifts persist, `StarbaseScript.KeepBulletins`/`GivenBulletins` prevents lost/duplicated bulletins (and Arilou gift ships) on disconnect or mid-talk save, and `StarbaseScript.CheckTiming` fixes UQM's out-of-bounds read when `STARBASE_MONTH` is 0.
- Clean, self-contained implementations in MyconScript, OrzScript, PkunkScript, ShofixtiScript, SlylandroHomeScript, SlylandroScript, SpathiHomeScript, and SpathiScript with no leaked mutable state or deadlocks.

## Findings

### 10-01: Melnorme rescue strip and ship valuation price guest landers and storage bays at 0 RU after Chmmr bomb rebuild

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → Medium (verification.md right). Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F07 (fixed in `f77e8d9`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Comm/Scripts/MelnormeScript.cs`, lines 194-208, 294-343, 444-455
- **Symbol:** `MelnormeScript.ShipWorth, MelnormeScript.StripForRescue, MelnormeScript.ExitConversation`

**Evidence:**

```text
After ChmmrScript sets shared ModuleCost[PLANET_LANDER] = 0 and ModuleCost[STORAGE_BAY] = 0 (CHMMR_BOMB_STATE >= 2), guests' escorts still carry, buy, and sell landers and storage bays at their starting prices (Outfitting.CostFor in src/Crateris.Core/Starbase/Outfitting.cs:164-175; docs/differences.md row 87). However, MelnormeScript.ShipWorth() (lines 196, 206) and MelnormeScript.StripForRescue() (line 342) read T.ModuleCost(...) directly, which returns 0 for both modules. In StripForRescue(), lines 301-306 and 325-334 strip the guest's PlanetLander and spare StorageBay slots and record them in strip/moduleCount, while line 342 adds T.ModuleCost(which) == 0 to total, so those items provide zero credit toward worth and the loop continues stripping additional modules (or spins until numSearches wraps at 255). Likewise, ok_strip_me (line 446) uses ShipWorth() and values a guest's landers and storage bays at 0 RU.
```

**Impact:** Once CHMMR_BOMB_STATE >= 2, a stranded guest rescued by the Melnorme has their planet landers and spare storage bays stripped for 0 credit on top of full payment in other modules (over-stripping the ship), or gets NOT_WORTH_STRIPPING / CHARITY when landers and storage bays make up most of their ship's value.

**Recommendation:** Use a ship-aware module cost (matching Outfitting.CostFor: starting prices for PLANET_LANDER and STORAGE_BAY on non-host ships when CHMMR_BOMB_STATE >= 2) in ShipWorth() and StripForRescue(), while keeping HasTech() on shared T.ModuleCost(subtype).

### 10-02: Guest commander talk while CHMMR_BOMB_STATE == 2 prematurely fires and consumes STARBASE_BULLETIN_19

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → Low (verification.md right). Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F19 (fixed in `4c83cec`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Comm/Scripts/StarbaseScript.cs`, lines 116-121, 752-754, 911-919
- **Symbol:** `StarbaseScript.CheckBulletins, StarbaseScript.ByeBye, StarbaseScript.PostEncounter`

**Evidence:**

```text
StarbaseScript.PostEncounter() (lines 917-918) and SellMinerals() (line 878) explicitly gate CHMMR_BOMB_STATE == 2 handling on Sis.IsHost so a guest talking to the commander cannot install the bomb or see UNLIMITED RU. However, CheckBulletins() case 18 (lines 752-754) omits the Sis.IsHost check: `line = GetGameState("CHMMR_BOMB_STATE") == 2 ? "STARBASE_BULLETIN_19" : null;`. When the host triggers Chmmr's "proceed" (setting CHMMR_BOMB_STATE = 2), GameWorld.StepBomb() does not move the host or start the bomb visit until BombShipFree(host.Ship) is true (at least while the host reads the Chmmr's closing lines, or longer if another visit/lock holds). If a docked guest invokes TalkToCommander during that window, CheckBulletins(false) plays STARBASE_BULLETIN_19 prematurely to the guest and sets bit 18 in _curBulletinMask; when the guest exits (ByeBye, line 121) or disconnects (KeepBulletins, line 116), bit 18 is persisted in shared STARBASE_BULLETS0. When the host's actual 14-day bomb-installation visit then reaches StarbaseScript (VisitStep.StarbaseReady), bit 18 is already set and STARBASE_BULLETIN_19 is skipped.
```

**Impact:** A guest talking to the starbase commander while CHMMR_BOMB_STATE == 2 prematurely hears the "bomb installed" announcement before the flagship reaches Earth or undergoes the 14-day installation, and permanently consumes STARBASE_BULLETS0 bit 18 so the host's post-install story talk omits STARBASE_BULLETIN_19.

**Recommendation:** Guard CheckBulletins case 18 with Sis.IsHost (`GetGameState("CHMMR_BOMB_STATE") == 2 && Sis.IsHost`), matching PostEncounter() and SellMinerals().

### 10-03: Melnorme DoBuy/NatureOfConversation do not recover cleanly from mid-talk co-op credit and fuel gifts

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: It says "silently re-prompting": the re-prompt does say `HOW_MUCH_FUEL` again (:746). Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F18 (fixed in `1d90d14`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Comm/Scripts/MelnormeScript.cs`, lines 587-594, 607-650, 831, 907-908
- **Symbol:** `MelnormeScript.DoBuy, MelnormeScript.NatureOfConversation`

**Evidence:**

```text
Co-op players can gift Melnorme credits and fuel to a player who is currently inside a Melnorme conversation (GameWorld.Give; docs/differences.md rows 19 and 79). Two single-player assumptions in MelnormeScript break on live mid-talk gifts: (1) If a player clicks `buy` with 0 credits (line 587), `_askedToBuy` is set to true (line 590) and NatureOfConversation hides `buy` (lines 907-908: `if (!_askedToBuy) Response("buy", DoBuy);`). `_askedToBuy` is only cleared in DoSell (line 831), so if a teammate gifts credits mid-talk and the player has nothing to sell, `buy` stays hidden until they exit and re-hail. (2) If a teammate gifts enough fuel to fill the player's tanks (`Sis.Fuel == capacity`) while the player is on TryFuelAgain(), clicking `fill_me_up` computes `neededCredit = (short)((capacity - Sis.Fuel + FuelTankScale - 1) / FuelTankScale) = 0` (line 608), skipping lines 618-649 (including the `if (Sis.Fuel >= capacity) { BuyBuyBuy(capacity); return; }` exit) and silently re-prompting `HOW_MUCH_FUEL` at line 650.
```

**Impact:** Minor co-op UX glitches when receiving credit or fuel gifts mid-Melnorme conversation: gifted credits cannot be spent without re-hailing if `buy` was already clicked at 0 credits, and `fill_me_up` on newly-full tanks silently loops in TryFuelAgain() until `done_buying_fuel` is chosen.

**Recommendation:** In NatureOfConversation (line 907), offer `buy` when `!_askedToBuy || GetAvailableCredits() != 0`. In DoBuy, when `PlayerSaid(r, "fill_me_up")` and `Sis.Fuel >= capacity`, exit the fuel menu via `BuyBuyBuy(capacity)` (or emit `NO_ROOM_FOR_FUEL`).

### 10-04: StarbaseScript.DiscussDevices lacks replier-handoff guard when answering ship has no undiscussed devices

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F29 (fixed in `cdfd370`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Comm/Scripts/StarbaseScript.cs`, lines 585-626, 806-807, 852-853
- **Symbol:** `StarbaseScript.DiscussDevices, StarbaseScript.NormalStarbase`

**Evidence:**

```text
During the starbase opening (VisitStep.StarbaseReady, backed by AnswererTalkShip), if the current replier disconnects, replies pass to the next player's ship (docs/differences.md row 2). SellMinerals (lines 862-870) explicitly guards against this handoff (`if (Sis.Minerals.Sum() == 0) { NormalStarbase(r); return; }`), but DiscussDevices(true) (lines 585-626) does not. If Player A holds an undiscussed device picked up before bringing the Lunar Base to Earth, NormalStarbase offers `new_devices` (lines 852-853); if Player A disconnects and Player B (holding no undiscussed devices) selects `new_devices`, DiscussDevices(true) unconditionally queues `DEVICE_HEAD` (line 588) immediately followed by `DEVICE_TAIL` (line 613) with no devices in between.
```

**Impact:** On a replier handoff during the starbase opening where the original replier held an undiscussed device and the new replier does not, selecting `new_devices` plays an empty DEVICE_HEAD + DEVICE_TAIL exchange.

**Recommendation:** Guard `PlayerSaid(r, "new_devices")` (or the start of `DiscussDevices(true)`) by verifying at least one undiscussed device is aboard the current answering ship before emitting `DEVICE_HEAD` / `DEVICE_TAIL`, matching `SellMinerals`.

### 10-05: Unchecked narrowing cast `(int)addedCredit` in MelnormeScript.DoSell can pass negative value to NPCNumber

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: It cites Talk.cs:855; the indexing is at :856. Evidence: [its row](../accuracy-review1/06-comm.md). In the findings list as F60 (fixed in `da85d9e`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/Comm/Scripts/MelnormeScript.cs`, lines 788-797
- **Symbol:** `MelnormeScript.DoSell`

**Evidence:**

```text
In MelnormeScript.DoSell (lines 790-796), `bio` is read as `int`, `addedCredit` is widened to `(long)bio * BioCreditValue` (avoiding 32-bit overflow in DeltaCredit), and then line 796 performs an unchecked narrowing cast `T.NPCNumber((int)addedCredit);`. Because Crateris removes UQM's 16-bit cap on BioData (docs/differences.md row 22), any BioData > int.MaxValue / 2 (e.g. from a crafted/corrupted save file) wraps `(int)addedCredit` negative, causing `Talk.NumberTracks` (Talk.cs:855) to index `dig!.Words![number]` with a negative index and throw `IndexOutOfRangeException`.
```

**Impact:** Host exception (`IndexOutOfRangeException`) when selling bio data from a crafted/corrupted save with BioData > 1,073,741,823; not reachable in normal gameplay.

**Recommendation:** Clamp `addedCredit` to `int.MaxValue` before passing it to `T.NPCNumber` (and consider guarding negative values in `Talk.NumberTracks`).

## Cross-module leads

- src/Crateris.Core/Comm/TalkRules.cs:34 + src/Crateris.Core/World/StarbaseVisit.cs:409-415 + src/Crateris.Core/World/GameWorld.cs:1244-1256: TalkRules.IsStory("starbas", story) returns true whenever CHMMR_BOMB_STATE == 2, regardless of VisitStep or whether the host is talking. A docked guest starting VisitStep.MenuTalk while CHMMR_BOMB_STATE == 2 (before StepBomb launches the host's visit) turns a guest's ordinary MenuTalk into a game-pausing story talk. Check how GameWorld.Leave handles a disconnecting guest in a story-flagged MenuTalk (if replies pass to the host instead of abandoning, StarbaseScript.PostEncounter would also advance CHMMR_BOMB_STATE to 3 without the 14-day install). *(Accuracy review 1, L10-1: Partly accurate (the misclassification is 09-03; the pause and `Leave` claims don't hold). Severity: Low. In the findings list as F19 (fixed in `4c83cec`).)*
- src/Crateris.Core/Comm/Talk.cs:813-857: Talk.NumberTracks does not guard negative integers (indexes dig!.Words![number], throwing IndexOutOfRangeException on negative inputs such as overflowed casts from scripts). *(Accuracy review 1, L10-2: Same as 10-05 (Accurate). Severity: Low. In the findings list as F60 (fixed in `da85d9e`).)*
- src/Crateris.Core/Comm/Talk.cs:1389-1393 vs src/Crateris.Core/Starbase/Outfitting.cs:164-175: Talk.ModuleCost always reads shared StoryState.ModuleCost, whereas Outfitting.CostFor restores starting prices for PLANET_LANDER and STORAGE_BAY on non-flagship escorts when CHMMR_BOMB_STATE >= 2. Aligning these or providing a ship-aware module cost on ITalkShip/Talk would prevent scripts like MelnormeScript from diverging from Starbase outfitting prices. *(Accuracy review 1, L10-3: Same as 10-01 (Accurate). Severity: Medium. In the findings list as F07 (fixed in `f77e8d9`).)*
