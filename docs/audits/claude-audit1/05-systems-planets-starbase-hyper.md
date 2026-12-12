# Systems, planets, starbase and hyperspace

Scope (commit 8e5ee93), every file read:

- `src/Crateris.Core/Systems`: 23 files, 6,958 lines (system groups, IP flight, generators, orbit and scan menus, surface and topography, roster, pick-ship).
- `src/Crateris.Core/Planetside`: 4 files, 1,757 lines (shared surface, lander, elements, hazards).
- `src/Crateris.Core/Starbase`: 5 files, 1,966 lines (outfitting rules, outfit and shipyard menus, starbase menu and its drawing and wire formats).
- `src/Crateris.Core/Hyperspace`: 7 files, 1,485 lines (hyperspace flight, fuel, drive, encounters, star contact, star entry).

I compared these against UQM 0.8.0's `outfit.c`, `shipyard.c` (`DMS_*`, `CrewTransaction`), `hyper.c` (`MoveSIS`, `check_hyperspace_encounter`, `AddEncounterElement`, `ProcessEncounter`), `grpinfo.c` (`BuildGroups`, `GetGroupInfo` GROUP_INIT_IP), `ipdisp.c` (`NotifyOthers`), `planets/lander.c` (`CheckObjectCollision`, `DeltaLanderCrew`, `pickupBioNode`), `planets/roster.c`, `planets/solarsys.c` (`CheckShipLocation`, inner-system enter and leave), `planets/surface.c`, `planets/orbits.c`, `planets/calc.c`, `gameev.c` and the generators (`gensol.c`, `gendefault.c`, `genmyc.c`).

**Summary.** The area is in good shape. The ports follow UQM closely, often line for line, and they keep UQM's random-number order and integer widths. The places where co-op needs something different are thought through: one taker per node, other landers' bolts ignored, the shared crew price, guests refused the host's fleet, a fleet ship left with no crew scrapped every frame, and a save that leaves such a ship out. Out-of-range inputs from clients and saves are bounded in the decoders, and the starbase only acts on keys the host interprets, never on raw actions from the wire. I found no crash or desync path. The two findings are economy holes. In both, a UQM quirk that a single player can't use becomes a source of money or fuel once a second player can give RU or fuel at the right moment.

## Findings

### SYS-01: Buying back a crewless fleet ship costs only the crew price if the host gives RU away first
- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low (arguable). Corrections: None. The refs are right: `Outfitting.cs:453/473/511`, `GameWorld.cs:1953`, `PlayerSession.cs:1111`, `GameWorld.Fleet.cs:49-55`. Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F14 (fixed in `b6b98db`).
- **Category:** correctness (economy, co-op)
- **Confidence:** Confirmed
- **Where:** `src/Crateris.Core/Starbase/Outfitting.cs:453-464` (`HireFleetCrew`), `:473-483` (`DismissFleetCrew`), `:511-517` (`DeltaResourceUnits`). The gift path is `src/Crateris.Core/World/GameWorld.cs:1953-2030` (`Give`, with no starbase or shipyard restriction) and `src/Crateris.Core/Session/PlayerSession.cs:1111-1146` (`ToggleTrade` opens over the shipyard). The crewless ship survives because of `src/Crateris.Core/World/GameWorld.Fleet.cs:48-55` (`ScrapUnmannedFleetShips` spares the slot being edited).
- **What:** This follows UQM's `DMS_HireEscortShipCrew`. Hiring crew for a fleet ship with no crew checks the wallet only against `CrewCost` but charges the race's ship cost, and the charge is capped at the wallet (`DeltaSISGauges`), so a short wallet just goes to 0. Dismissing the last crew member refunds the full ship cost and leaves the ship in its slot with 0 crew until crew editing ends. In UQM the player can't spend RU between those two keys, so the cap is harmless. In Crateris the host can open the giving screen while the shipyard is in crew mode and give RU to a guest. Nothing refuses a gift from a docked player.
- **Failure scenario:** The host is docked with a fleet ship of race cost C (Chmmr 3000, Arilou 1600) and 1 crew. In the shipyard's crew mode, Down refunds C (`DismissFleetCrew`). The host opens the giving screen and gives everything except `CrewCost` RU to a guest. Back in the shipyard, still in crew mode on the same slot, Up passes the `ResourceUnits >= CrewCost` check and charges C, which is capped at the wallet. The host gets the ship back for about 3 RU and the guest keeps about C. Each cycle creates about C − CrewCost RU, and it can be repeated without limit. `docs/design.md` accepts one "money without end" case (selling a new escort's kit). This one isn't recorded in `design.md` or `differences.md`.
- **Suggested fix:** In `HireFleetCrew`, when `ship.Crew == 0`, require `Ship.ResourceUnits >= race.Cost` instead of `CrewCost`, and record the departure from UQM in `differences.md`. Another option is to refuse gifts from a host whose shipyard is editing a crewless ship (`Visit.Menu.Yard.EditingSlot` whose ship has 0 crew).

### SYS-02: Rounding and truncating fractional fuel at the starbase creates fuel from small fuel gifts
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Low → Low. Corrections: "`Gift.Fuel` can be any amount in 1/100 units" is true on the wire, but the audit doesn't say that the giving screen gives only whole units: `TradeScreen.cs:107` multiplies by `Fuel.Scale`, and `differences.md` row 79 says "whole units from the giving screen, any amount in hundredths by the wire". Evidence: [its row](../accuracy-review1/07-systems.md). In the findings list as F63 (fixed in `8711ab1`).
- **Category:** correctness (economy, co-op)
- **Confidence:** Confirmed
- **Where:** `src/Crateris.Core/Starbase/Outfitting.cs:223-228` (`Open`: rounds to the nearest whole unit), `:235-255` (`FuelChange`: `cost = incr / scale * FuelCost`, truncated), `src/Crateris.Core/Starbase/OutfitMenu.cs:180-187` (every opening rounds). Gifts come from `src/Crateris.Core/World/GameWorld.cs:1953-2030`, where `Gift.Fuel` can be any amount in 1/100 units and goes to a docked player in Sol (`CloseBy`, same system). `src/Crateris.Core/Starbase/StarbaseMenu.cs:496-505` shows that a gift reaching an open outfitting screen is expected.
- **What:** UQM rounds `FuelOnBoard` when outfitting opens and charges for whole units (`DoOutfit`, `ChangeFuelQuantity`). With one player, fuel only becomes fractional through hyperspace flight, so the effect is at most half a unit once. In Crateris another player can give fuel in hundredths at any time, including while the receiver is docked or in outfitting.
- **Failure scenario:**
  - (a) Player A, flying in Sol, gives docked player B 50 points (0.5 unit). B leaves outfitting and opens it again. `Open` rounds x.50 up to x+1, so B gains 0.5 unit and the total grows by 0.5 unit each cycle.
  - (b) A gives B 1 point when B is exactly 1 unit below tank capacity. B presses Up: `incr` is clamped to 99 points and `cost = 99/100 * FuelCost = 0`, so B gets 0.99 unit free for A's 0.01.

  Either way the fuel can be sold back at `FuelCost` per unit, so it converts to RU. The amounts are small, but the cycles are unbounded.
- **Suggested fix:** In `FuelChange`, re-round the fuel to whole units before clamping, as `Open` does. Alternatively, charge by the change in whole units: `ceil((fuel+incr)/scale) - ceil(fuel/scale)` when buying, and floor when selling. Another option is to accept only whole-unit fuel gifts to a docked player.

## Notes

Checked and found sound:

- **Outfitting rules.** Buy and sell prices, the checks before selling a crew pod, fuel tank or storage bay (UQM's, plus the escort kit's crew), bomb slots, escort module limits and caps, the Chmmr's lander and storage-bay price rule for escorts, and fuel-change bounds all match UQM. Wallets clamp at 0 like `DeltaSISGauges`.
- **Shared crew price.** `CrewTransaction` and the threshold refund move money between players but create none: buys and refunds across the threshold cancel out. UQM's freeze of the counter once the Shofixti are allied can't trap the price, because `SHOFIXTI_RETURN_EVENT` resets the counter to 0 (`gameev.c:121-127`).
- **Per-player isolation.** Guests never get the host's fleet: `GameWorld.OutfittingFor` passes no fleet for a guest, and `ShipyardMenu` refuses select on a hangar slot. Starbase actions only come from keys the host interprets. No `OutfitAction` arrives from the wire.
- **Shipyard state changed by others.** When another player's talk adds or takes a hangar ship, `ShipyardMenu.SlotChanged` and `StarbaseMenu.Noticed` handle it. A shrinking build list (an alliance ended) can't index out of range, and the view's decoder accepts a null race.
- **Shared surface.** Only one lander can take a node in a frame (`TakenBy`). Another lander's bolts are ignored. A withdrawn lander's cargo goes back once (`LanderTrips` guard). A lander that dies drops its cargo, as in UQM. Partial pickups and the shields' random draw match UQM's `pickupMineralNode`, `pickupBioNode` and `DeltaLanderCrew`.
- **Hyperspace.** Flight (`MoveSIS`'s fuel ticks, inertial thrust), encounter rolls (per-player "only one", the Melnorme and Slylandro chances) and `ProcessEncounter`'s steering, sphere exit, screen and span checks match UQM. The fuel counters are reset on load, as in UQM's `LoadHyperspace`. `BROADCASTER_RESPONSE` is shared, but nothing in UQM's comm code reads it.
- **System groups.** `BuildGroups`, `GetGroupInfo` (GROUP_INIT_IP), `NotifyOthers`, the Yehat rebellion check, Shofixti loss marking and the drone check at Sol match UQM. *(Accuracy review 1: this misses Gemini's 12-07, Sol's groups not cleared after the bomb; fixed with the findings list's F15.)* No system has 0 planets (`FillOrbits` loops until at least 1), so the `% Planets.Count` in `NewTask` and `Fly` can't divide by zero. `BuildGroups`' `bestPercent >> 1` is at least 1, because the distance-based chance is at least 11 and the infinite-radius chance becomes 4.
- **Wire decoders.** `StarbaseView`, `StarbaseShip` and `StarbaseDrawing` bound every field. The checked `short` cast in `StarContact.Display` only sees one frame's movement, so it can't overflow. *(Accuracy review 1: contradicted by Gemini's 12-02: a hand-edited save reaches it with a far `StarJustLeft`; fixed with the findings list's F60.)*

Not checked in depth:

- Line-by-line fidelity of the topography (`SurfaceMap`, `PlanetsideMap.Scale4x`), the planet analysis and the special generators' layouts. These are covered by the golden recordings; I only spot-checked them against `calc.c`, `surface.c` and `orbits.c`.
- `GameWorld`'s glue code (meetings, portals, encounter touches across players). That belongs to another auditor; I followed it only as far as the two findings above needed.
