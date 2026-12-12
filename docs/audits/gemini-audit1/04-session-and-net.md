# Gemini audit 1, slice 04-session-and-net

Converted from Gemini's raw output (`audit_raw/04-session-and-net.json`); the text is Gemini's, unedited and unverified. Files reviewed: 17.

## Summary

Audited all 17 files in the session and networking slice (`Crateris.Core.csproj`, `Net/*`, `Session/*`). The wire protocol and session layer are well-structured and already defend against many co-op and network edge cases, but the audit uncovered 12 concrete issues: 2 High (an uncloseable giving screen stuck over Game Over / Victory screens, and missing `SnapshotCodec` bounds checks that allow a malformed snapshot to trigger an infinite-loop OOM in `StarEntry.Animate` or out-of-range crashes in `PlayerSession`), 6 Medium (reliable-vs-unreliable races killing `RescueOffer` and instant-victory `BattleWon` tallies, out-of-order snapshots clobbering `SnapshotReceiver`'s acknowledged base slot for a 24-frame blackout, `RescueScreen` failing to fall back when another player revives the selected wreck, `_landingAsked` not clearing when leaving orbit, and missing handshake validation in `Hello`/`ReadWelcome`), and 4 Low (LEB128/marker/group codec edge cases, starbase-to-comm key routing window, per-frame hot-path allocations, and minor overflow/GameOver scan edge cases).

## Strengths

- Clean, headless separation of HostSession and PlayerSession from Godot enables deterministic protocol and co-op state testing without engine dependencies.
- Delta snapshot architecture (SnapshotSender/SnapshotReceiver + WireWriter/WireReader with LEB128/zigzag encoding and record reuse for unchanged ships/landers/elements) is compact, handles packet loss cleanly without retransmit stalls, and shares encoded buffers across guests on the same base.
- Protocol versioning is unusually disciplined: Protocol 47 moves the handshake to version-prefixed raw packets so version mismatches are reported reliably even when RPC signatures change, and protocol evolution is thoroughly documented.
- Most decoders (BattleCodec, SurfaceCodec, SnapshotCodec.Story, SnapshotCodec.Containers, SnapshotCodec.Groups, BattleNotice) already enforce explicit count caps, enum validation, overflow-checked delta addition (`Add`), trailing-byte rejection (`AtEnd`), and duplicate-ID detection.
- Co-op edge cases like hypnosis journeys (`JourneyShown`), talk-less story time skips (`_talkUnderSkip`), intro watchers receiving end-of-game notices, and queued away-player battle notices (`_awayNotices`) are thoughtfully designed.

## Findings

### 04-01: Giving screen (`Trade`) is not closed on Game Over or Victory, staying stuck over ending screens

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: High → none. Corrections: The claim "remains stuck visibly over the ending slides and credits" is wrong. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Session/PlayerSession.cs`, lines 1111-1147, 1183-1188, 1321-1331
- **Symbol:** `PlayerSession.ShowBattleNotice / PlayerSession.FollowTalk / PlayerSession.ToggleTrade`

**Evidence:**

```text
In `PlayerSession.ShowBattleNotice` (lines 1321-1331), `BattleNoticeKind.GameOver` and `BattleNoticeKind.Victory` set `GameOver = true` and call `FollowRescue()` (which closes `Rescue` when `GameOver` is true), but never close `Trade`. `FollowTalk()` (lines 1183-1188) only checks `StoryPaused || TalkShown || Me?.Wrecked == true`, omitting `GameOver`. Additionally, `ToggleTrade()` (lines 1111-1147) does not guard against `GameOver` or `IntroPlaying`, so scripted `give` steps (`NextInput`, line 543) or direct calls can open `Trade` during `GameOver` or `Intro`. Verified in `game/scripts/Main.cs:1661` and `1357-1374`: `_givingView.Visible = !Headless && _givingView.Show(player)` keeps drawing the giving UI while `PlayerScreen.GameOver` intercepts all keys (`T`, `Esc`, etc.).
```

**Impact:** If any player has the giving screen open when the game ends (flagship lost/surrendered, Utwig bomb, Kohr-Ah victory, or Sa-Matra destroyed), the giving UI remains stuck visibly over the Game Over / Victory ending slides and credits screens and cannot be closed with the keyboard.

**Recommendation:** Call `CloseTrade()` in `ShowBattleNotice` on `GameOver`/`Victory` (or include `GameOver || IntroPlaying` in `FollowTalk()` and call `FollowTalk()` from `ShowBattleNotice`), and return early (or refuse with `TradeRefusal.GameOver`) in `ToggleTrade()` when `GameOver || IntroPlaying`.

### 04-02: Missing wire bounds checks in SnapshotCodec allow infinite-loop OOM and out-of-range crashes on malformed snapshots

- **Severity:** High
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: High → Low. Corrections: "crashes": see NET-05; most likely logged by Godot, not a process crash. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/Net/SnapshotCodec.cs`, `src/Crateris.Core/Net/SnapshotCodec.Story.cs`, `src/Crateris.Core/Session/StarEntryTracker.cs`, `src/Crateris.Core/Session/PlayerSession.cs`, lines SnapshotCodec.cs:458-468, 500-508, 537-562; SnapshotCodec.Story.cs:131; StarEntryTracker.cs:61-66; PlayerSession.cs:1534, 2073, 2120, 2143, 2199
- **Symbol:** `SnapshotCodec.ReadEntryState / SnapshotCodec.ReadHold / SnapshotCodec.ReadStory / StarEntryTracker.Observe`

**Evidence:**

```text
1. `SnapshotCodec.ReadEntryState` (`SnapshotCodec.cs:500-508`) accepts arbitrary `int` values for `Facing`, `Star`, and `Steps`. `StarEntryTracker.Observe` (`StarEntryTracker.cs:64-65`) passes `e.Facing` directly to `StarEntry.Animate`: for any `Facing >= _frameCount`, `StarEntry.cs:113-118` skips `frame < Facings` and increments past `_frameCount` without ever hitting `++frame == frameCount`, entering an infinite loop that allocates `Step` structs until OOM; an out-of-range `e.Star` with `EntryKind.Star` throws `ArgumentOutOfRangeException` in `e.Target(_map)`.
2. `SnapshotCodec.ReadHold` (`SnapshotCodec.cs:542-546`) allows `minerals` lengths `0..64` (including `< ShipHold.Categories` (8)) and negative `Crew`/`Landers`/`StorageCapacity`/`BioData`/`Minerals[i]`. `TradeScreen.cs:158,182` and `PlayerSession.cs:1534,1599` index `Minerals[0..7]` directly (`IndexOutOfRangeException`), and negative counts cause `Math.Clamp(..., 0, negative)` in `TradeScreen.cs:93` to throw `ArgumentException`.
3. `SnapshotCodec.ReadStory` (`SnapshotCodec.Story.cs:131`) allows `modules.Length` down to `0`, whereas `PlayerSession.StarbaseLines` (`PlayerSession.cs:2073-2075`) indexes `st.ModuleCost[state]` directly.
4. Unlike `PlayerSession.ShowMeeting` (`PlayerSession.cs:871-875`), which validates star/planet/moon indices against `_systems`, `PlayerSession.Observe` does not validate `ShipSnapshot.SystemStar`, `OrbitPlanet`, or `ContainerSnapshot.Star` before indexing `_systems.Map.Stars[star]` (`PlayerSession.cs:2120, 2143`) and `SystemsNow[star]` (`PlayerSession.cs:2199`).
```

**Impact:** A single malformed or malicious snapshot packet bypasses `SnapshotCodec`'s `InvalidDataException` validation boundary and causes either an infinite-loop OOM hang in `StarEntry.Animate` or unhandled `IndexOutOfRangeException`/`ArgumentOutOfRangeException` crashes in `PlayerSession`.

**Recommendation:** Validate `Entry.Facing` (`0 <= Facing < UqmMath.Facings`), `Entry.Star >= 0`, `Entry.Steps >= 0` in `ReadEntryState`; require `minerals.Length == ShipHold.Categories` and non-negative hold counts in `ReadHold`; validate `ShipSnapshot.Facing`/`IpFacing` in `FromNumbers`; validate `ModuleCost` length or bounds-check in `StarbaseLines`; and validate star/planet/moon indices in `PlayerSession.Observe` (or reject invalid indices with `InvalidDataException`, matching `ShowMeeting`).

### 04-03: Reliable `RescueOffer` arriving before unreliable `WorldSnapshot` immediately closes the rescue screen

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: The premise is backwards. The offer frame's snapshot (ship stopped at the wreck) goes out before the notice in the same flush. The snapshots showing the new system or the new wreck went out frames earlier. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F50 (fixed in `8f7bcaf`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Session/PlayerSession.cs`, lines 1307-1313, 1331, 1372-1379
- **Symbol:** `PlayerSession.ShowBattleNotice / PlayerSession.FollowRescue`

**Evidence:**

```text
In `PlayerSession.ShowBattleNotice` (lines 1307-1313), receiving a reliable `BattleNoticeKind.RescueOffer` sets `Rescue = new RescueScreen(notice.Other)`, fires `RescueOpened`, and then immediately calls `FollowRescue()` on line 1331. `FollowRescue()` (lines 1372-1379) closes `Rescue` whenever `Me is not { Activity: Hyperspace | OuterSystem | InnerSystem }` or `RescueScreen.WrecksHere(Snapshot, PlayerId).Count == 0` using the client's last received *unreliable* `WorldSnapshot`. Because `GameWorld.FlyIntoWrecks` (`GameWorld.Wrecks.cs:201-205`) consumes `_seenOutOfWreck` and stops the ship on the wreck when emitting the offer, if the reliable `RescueOffer` RPC arrives before the unreliable snapshot reflecting the ship's new system/inner-system or the newly created wreck, `FollowRescue()` immediately calls `CloseRescue()`.
```

**Impact:** In co-op over a real network, flying into a wreck shortly after entering a system/inner-system or right after a battle creates a wreck can silently close the rescue screen before it is ever displayed, forcing the rescuer to fly away out of reach and back in to re-trigger the offer.

**Recommendation:** Do not call `FollowRescue()` immediately on `BattleNoticeKind.RescueOffer` (only close on `GameOver`/`Victory`/`Revived`, or wait until the snapshot first reflects the wreck/place before allowing `WrecksHere == 0` to auto-close `Rescue`).

### 04-04: Late out-of-order snapshot in `SnapshotReceiver.Receive` clobbers newer base slot, causing a 24-frame delta blackout

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Not a defect. Severity: Medium → none (hardening only). Corrections: "a delayed full snapshot … arrives late … decodes cleanly and overwrites": the packet never arrives. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Net/SnapshotStream.cs`, lines 142-154
- **Symbol:** `SnapshotReceiver.Receive`

**Evidence:**

```text
`SnapshotReceiver.Receive` (`SnapshotStream.cs:142-149`) unconditionally executes `_kept[snapshot.Frame % Keep] = snapshot;` (line 147) without checking whether `_kept[slot]` already holds a newer snapshot. If an out-of-order/delayed packet (such as a delayed full snapshot from `frame - 32*k`) arrives late over unreliable UDP, it decodes cleanly and overwrites the newer snapshot at `frame % 32`. `PlayerSession.Observe` (`PlayerSession.cs:426`) ignores the stale snapshot, so the guest keeps acknowledging `frame`, while `SnapshotSender.BaseFor` keeps encoding deltas against `frame` for up to `History` (24) frames — every one of which returns `null` (`SnapshotsWithoutBase++`) because `_kept[frame % 32]` was clobbered.
```

**Impact:** A single delayed older snapshot packet (e.g., an initial or recovery full snapshot arriving ~1.3s late) causes a 1-second (24-frame) snapshot blackout on that guest until the overwritten base ages out of the host's history ring buffer.

**Recommendation:** Guard the ring-buffer write in `SnapshotReceiver.Receive` with `if (_kept[slot] is not { } existing || snapshot.Frame > existing.Frame) _kept[slot] = snapshot;` (or also reject snapshots older than the newest frame already received before decoding/storing).

### 04-05: `RescueScreen.Follow` leaves a blank, unresponsive target when another player revives the selected wreck while another wreck remains

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium → Low. Corrections: "unresponsive" is overstated. Up/Down to the wreck row (`Row` starts on the crew row), then Left/Right, picks the remaining wreck (i<0 → index 0); Esc closes. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F49 (fixed in `36994b3`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Session/RescueScreen.cs`, lines 59-69, 95-98
- **Symbol:** `RescueScreen.Follow`

**Evidence:**

```text
In `RescueScreen.Follow` (`RescueScreen.cs:59-69`), line 62 resolves `var wreck = wrecks.FirstOrDefault(w => w.Id == Wreck);` and never updates `Wreck` to another wreck in `wrecks` when `wreck` is null (unlike `TradeScreen.Follow` at `TradeScreen.cs:125-126`). Meanwhile `PlayerSession.FollowRescue()` (`PlayerSession.cs:1377`) keeps `Rescue` open as long as `WrecksHere(Snapshot, PlayerId).Count > 0`. If two wrecks lie in the same place and another co-op player revives the wreck currently selected in `RescueScreen.Wreck`, `Follow` returns `Wreck: null`, empty `WreckName`/`CaptainName`, `Room: 0`, `Most: 0`, and pressing Select (`RescueScreen.cs:95`) does nothing until the player manually cycles `WreckRow`.
```

**Impact:** When multiple wrecks are present (e.g. two escorts destroyed in the same battle) and another player revives the currently targeted wreck, the remaining rescuer's rescue screen displays blank fields and ignores Enter instead of switching to the remaining wreck.

**Recommendation:** If `wreck is null && wrecks.Count > 0` in `RescueScreen.Follow`, fall back to `wreck = wrecks[0]; Wreck = wreck.Id;` (mirroring `TradeScreen.Follow`).

### 04-06: Instant-victory `BattleWon` tally can be immediately cleared if a trailing `Activity.Talk` snapshot arrives after the reliable `Ended` notice

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: "if the reliable Ended notice arrives ahead of the post-meeting snapshot": that snapshot goes out first in the same flush. What's needed is an older, pre-Done snapshot (Activity.Talk) arriving after the notice, i.e. UDP datagrams reordered across frames. Line refs are one off (the flag is set at 436, cleared at 438). Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F51 (fixed in `0e5c5e0`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Session/PlayerSession.cs`, lines 433-439, 1317-1320
- **Symbol:** `PlayerSession.Observe / PlayerSession.ShowBattleNotice`

**Evidence:**

```text
In `PlayerSession.ShowBattleNotice` (lines 1317-1320), receiving `BattleNoticeKind.Ended` with `Outcome == BattleOutcome.Won, Destroyed > 0` sets `Tally = notice; _tallyOut = false;`. In `PlayerSession.Observe` (lines 433-439), `if (Me?.Activity is not Activity.Battle) _tallyOut = true;` is immediately followed by `if (_tallyOut && Me?.Activity is Activity.Talk or Activity.Starbase or Activity.Battle) Tally = null;`. For an instant victory in a meeting (e.g. Slylandro probe destruct code, `HostSession.cs:1391-1396`), the player's activity before the victory was `Activity.Talk`, not `Activity.Battle`. If the reliable `Ended` notice arrives ahead of the post-meeting snapshot and an in-flight snapshot still reporting `Activity.Talk` is observed, line 435 sets `_tallyOut = true` and line 437 immediately clears `Tally = null` on the very same call.
```

**Impact:** A guest can silently miss the BattleWon tally screen after a meeting instant victory (Slylandro probe destruct code) when the reliable `BattleNotice` outruns the unreliable `WorldSnapshot`.

**Recommendation:** Only set `_tallyOut = true` once `Me?.Activity is not (Activity.Battle or Activity.Talk)` (or track the pre-tally activity: `Battle` for `notice.Battle != 0`, `Talk` for `notice.Battle == 0`), and only clear `Tally` on a subsequent transition back into `Talk`/`Starbase`/`Battle`.

### 04-07: `_landingAsked` is not cleared when leaving orbit, risking a permanent orbit-menu lockup

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Inaccurate. Severity: Medium → none. Corrections: The trigger ("packet loss during a brief landing or an external teleport") doesn't work. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list's *Dropped* section (nothing to fix).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Session/PlayerSession.cs`, lines 106, 476, 498, 1510, 1550, 2189-2213
- **Symbol:** `PlayerSession.UpdateOrbitMenu`

**Evidence:**

```text
`PlayerSession._landingAsked` (line 106) blocks all `OrbitMenu` input at line 1510 (`if (OrbitMenu == null || Me?.Activity == Activity.Planetside || _landingAsked) return;`). It is set to `true` at line 1550 when dispatching a lander, and is only cleared in `NoteLander()` (line 476, when `MyLander` is observed in a snapshot) or `LandingRefused()` (line 498). Unlike `_deviceAsked`, which `UpdateOrbitMenu()` explicitly resets to `false` when entering a new orbit or leaving orbit (lines 2205 and 2211), `_landingAsked` is never reset in `UpdateOrbitMenu()`.
```

**Impact:** If a ship leaves orbit or switches worlds after requesting a landing without observing a snapshot with `MyLander != null` or receiving `LandingRefused` (e.g. packet loss during a brief landing or an external teleport/state change), `_landingAsked` stays `true` permanently and locks out the orbit menu (including Navigate) on every subsequent planet visit.

**Recommendation:** Reset `_landingAsked = false;` (and clear `_landingSite = null;`) in `UpdateOrbitMenu()` whenever `OrbitMenu` is recreated for a new world or set to `null`, matching `_deviceAsked`.

### 04-08: Handshake decoding accepts empty/unbounded `PlayerId`/`Name` in `Hello` and unvalidated null/enum fields in `Welcome`

- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Medium → Low. Corrections: The "sentinel" breakages don't happen. `TalkView.Replier == ""` appears only in the client-only out-take view, which has no replies (TalkView.cs:238). `BattleNotice.Other == ""` only changes text that doesn't use Other (PlayerSession.cs:1333, BattleNotice.cs:187-189). "rebroadcast in every snapshot" is wrong: the name goes out only in full snapshots and when it changes (SnapshotCodec.cs:144, 165). Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F59 (fixed in `94fe4d2`), F62 (fixed in `c1bc877`).
- **Category:** Robustness / Security
- **Where:** `src/Crateris.Core/Session/HostSession.cs`, `src/Crateris.Core/Net/Protocol.cs`, lines HostSession.cs:691-693, 723-756; Protocol.cs:314-327
- **Symbol:** `HostSession.Hello / Protocol.ReadWelcome`

**Evidence:**

```text
1. `HostSession.Hello(long peer, byte[] packet)` (`HostSession.cs:691`) only checks `TryReadHello(packet) is not { PlayerId: not null, Name: not null }`. Empty `PlayerId` (`""`) is accepted and collides with empty-string sentinels such as default `TalkView.Replier == ""` (`PlayerSession.cs:672`) and default `BattleNotice.Other == ""` (`PlayerSession.cs:1333`). Neither `PlayerId` nor `Name` has a maximum length (unlike `Gift.MaxId = 64`), so an oversized name in `Hello` is persisted in `GameWorld`, logged, and rebroadcast in every snapshot to all clients.
2. `Protocol.ReadWelcome` (`Protocol.cs:314-327`) returns `DecodeHandshake<Welcome>` directly without validating non-null `PlayerId`/`Message`, `Enum.IsDefined(welcome.Result)`, or `InputDelayFrames >= 0`. Under `System.Text.Json`, a matching-version packet with `{}` deserializes as `Welcome(JoinResult.Joined, null, 0, null)` because `JoinResult.Joined == 0`.
```

**Impact:** Malformed handshake packets can introduce empty-ID players (breaking sentinel comparisons), amplify memory/bandwidth via arbitrarily large player names, or produce `Welcome` records with null non-nullable fields and undefined enum values.

**Recommendation:** Reject empty/whitespace or over-length `PlayerId` and `Name` (e.g., `1..64` chars, trimmed) in `HostSession.Hello`, and validate `PlayerId is not null`, `Message is not null`, `Enum.IsDefined(w.Result)`, and `w.InputDelayFrames >= 0` in `Protocol.ReadWelcome` (throwing `InvalidDataException` on failure).

### 04-09: Wire codec edge cases: 10th-byte LEB128 overflow bits, unchecked `ulong` wrap in `ReadMarkers`, and unclamped `baseGroups` lookup in `WriteGroups`

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low (Info). Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Net/Wire.cs`, `src/Crateris.Core/Net/BattleCodec.cs`, `src/Crateris.Core/Net/SnapshotCodec.Groups.cs`, lines Wire.cs:99-110; BattleCodec.cs:84; SnapshotCodec.Groups.cs:71-78, 114-115
- **Symbol:** `WireReader.UInt / SnapshotCodec.ReadMarkers / SnapshotCodec.WriteGroups`

**Evidence:**

```text
1. `WireReader.UInt()` (`Wire.cs:99-110`): when `shift == 63` (the 10th byte), only 1 bit remains in `ulong`, so `(ulong)(b & 0x7F) << 63` silently discards bits 1..6 for `b` in `0x02..0x7F` instead of throwing `InvalidDataException`.
2. `SnapshotCodec.ReadMarkers()` (`BattleCodec.cs:84`): `ToInt((long)r.UInt())` performs an unchecked `ulong`-to-`long` cast before `ToInt`, allowing `ulong` values in `[0xFFFFFFFF80000000, 0xFFFFFFFFFFFFFFFF]` to wrap to negative `int` battle IDs instead of throwing (contrast `ReadBattle` line 327 and `ReadContainers` line 57).
3. `SnapshotCodec.WriteGroups()` (`SnapshotCodec.Groups.cs:71-78`): clamps output to `Math.Min(groups.Count, MostGroups)`, but passes the unclamped `baseGroups` to `FindGroup(baseGroups, g.Id, g.Star)`. If `baseGroups.Count > MostGroups`, a group beyond index 255 in `baseGroups` that enters the first 256 of `groups` is encoded with `GroupFromBase`, which `ReadGroups` (`SnapshotCodec.Groups.cs:115`) rejects with `InvalidDataException` because the client only received the first `MostGroups`.
```

**Impact:** Wire decoders silently accept non-canonical >64-bit varints and wrapped negative marker IDs on malformed payloads, and `WriteGroups`/`ReadGroups` can desync if a snapshot ever contains more than `MostGroups` (256) visible groups.

**Recommendation:** In `WireReader.UInt`, reject `shift == 63 && b > 1`; in `ReadMarkers`, validate `r.UInt() <= int.MaxValue` (matching `Small`/`Count`); in `WriteGroups`, limit `FindGroup` to the first `Math.Min(baseGroups.Count, MostGroups)` entries.

### 04-10: `PressMenu` and `StatusLines` route to Starbase instead of Comm during reliable-vs-unreliable commander talk transition

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Partly accurate. Severity: Low → Low/Info. Corrections: "during the transient window where the reliable commander TalkView arrives ahead of the unreliable WorldSnapshot": normally there's no window. The key RPC changes the visit before the step, and that step's snapshot (Talk) goes out before the TalkView. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F52 (fixed in `cb021e8`).
- **Category:** Co-op / Multiplayer
- **Where:** `src/Crateris.Core/Session/PlayerSession.cs`, lines 646-648, 1490-1502, 1823, 1926-1949
- **Symbol:** `PlayerSession.PressMenu / PlayerSession.StatusLines`

**Evidence:**

```text
`PlayerSession.TalkShown` (line 648) intentionally accepts `Me?.Activity is Activity.Talk or Activity.Starbase` so `Screen` (line 1823) switches to `PlayerScreen.Comm` as soon as the reliable `TalkView` arrives when a docked player selects "Talk to the commander". However, `PressMenu` (lines 1490-1494) checks `if (Me?.Activity == Activity.Starbase && !StoryPaused)` *before* `Activity.Talk` (line 1495), so keys pressed before the unreliable snapshot updates `Activity` to `Talk` are enqueued into `_starbaseKeys` instead of `PressTalk`. Likewise, `StatusLines` (line 1926) checks `Me?.Activity == Activity.Talk || StoryPaused` instead of `TalkShown`, falling through to `StarbaseLines` while on the Comm screen.
```

**Impact:** During the transient window where the reliable commander `TalkView` arrives ahead of the unreliable `WorldSnapshot`, menu keys are misrouted to the starbase (and dropped by the host) and the status panel briefly displays starbase menu instructions on the Comm screen.

**Recommendation:** Check `if (TalkShown)` (or `if (Me?.Activity == Activity.Starbase && !StoryPaused && !TalkShown)`) in `PressMenu` and use `TalkShown` in `StatusLines` so input routing and status lines stay consistent with `Screen`.

### 04-11: Avoidable per-frame (24 Hz) allocations in snapshot broadcasting, battle encoding, and `StarEntryTracker.Observe`

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low (negligible). Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F58 (done in `5e323a2`).
- **Category:** Performance
- **Where:** `src/Crateris.Core/Net/SnapshotStream.cs`, `src/Crateris.Core/Net/BattleCodec.cs`, `src/Crateris.Core/Session/StarEntryTracker.cs`, lines SnapshotStream.cs:74-81; BattleCodec.cs:272-298; StarEntryTracker.cs:51-82
- **Symbol:** `SnapshotSender.For / SnapshotCodec.WriteBattle / StarEntryTracker.Observe`

**Evidence:**

```text
1. `SnapshotSender.For` (`SnapshotStream.cs:77`) calls `SnapshotCodec.SeesGroups(latest, viewer)` and `SeesGroups(baseSnapshot, viewer)`, each invoking `GroupSnapshot.SeenBy` (which allocates a `List<GroupSnapshot>` whenever groups are visible), and `SnapshotCodec.Encode` (`SnapshotCodec.cs:87-88`) calls `GroupSnapshot.SeenBy` for both snapshots again — up to 4 list allocations per guest per 24 Hz frame.
2. `SnapshotCodec.WriteBattle` (`BattleCodec.cs:272-298`) allocates a new `Dictionary<string, int>`, LINQ iterators (`Take().Select().Prepend()`), and `sent = b.Elements.Where(...).Take(...).ToList()` every frame for every guest in battle.
3. `StarEntryTracker.Observe` (`StarEntryTracker.cs:53-54, 80`) allocates `new List<Entering>()`, `new HashSet<StarEntryState>()`, and `_animations.Keys.Where(...).ToList()` on every 24 Hz snapshot even when no ship is entering a star.
```

**Impact:** Unnecessary GC churn on the 24 Hz simulation/network hot path for both host (scaling with guest count in battles/hyperspace) and every client.

**Recommendation:** Add an allocation-free `GroupSnapshot.HasSeenBy` (or pass precomputed lists into `Encode`), reuse/avoid LINQ and temporary lists in `WriteBattle`, and fast-path `StarEntryTracker.Observe` when no ship has an active `Entry` and `_animations.Count == 0`.

### 04-12: Unchecked `uint` overflow in `StartWithFuel` and orbit scans continuing after `GameOver`

- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low (Info). Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F64 (fixed in `fa8e544`).
- **Category:** Correctness
- **Where:** `src/Crateris.Core/Session/HostSession.cs`, `src/Crateris.Core/Session/PlayerSession.cs`, lines HostSession.cs:214-219; PlayerSession.cs:1721-1730
- **Symbol:** `HostSession.StartWithFuel / PlayerSession.Advance`

**Evidence:**

```text
1. `HostSession.StartWithFuel(uint units)` (`HostSession.cs:217`) computes `units * Hyperspace.Fuel.Scale` in unchecked 32-bit `uint` arithmetic before `Math.Min(..., flight.FuelCapacity)`; values `> uint.MaxValue / 100` (42,949,672) overflow and wrap to a smaller fuel amount instead of clamping to capacity.
2. `PlayerSession.Advance` (`PlayerSession.cs:1726`) guards `OrbitMenu.Advance` with `if (OrbitMenu == null || StoryPaused || HostPaused) return;` but does not check `GameOver`, so if the game ends while a player is scanning in orbit, the scan continues advancing and logging `Scan done` while the Game Over / Victory screen is up.
```

**Impact:** Minor edge cases: `--start-fuel` with huge values wraps instead of clamping, and orbit scans keep ticking in the background after `GameOver`.

**Recommendation:** Use `(uint)Math.Min((ulong)units * Hyperspace.Fuel.Scale, flight.FuelCapacity)` in `HostSession.StartWithFuel`, and add `|| GameOver` to the early return in `PlayerSession.Advance`.

## Cross-module leads

- GameWorld.SubmitInput / InputBuffer.Submit (called from HostSession.GuestInput at HostSession.cs:802): HostSession passes the guest's `frame` argument directly to World.SubmitInput without range checks; verify InputBuffer bounds future/past frame keys so a misbehaving guest cannot grow memory unboundedly. *(Accuracy review 1, L04-1: Same as NET-03 / WLD-01 / 05-03 (Accurate). Severity: Low. In the findings list as F61 (fixed in `8f99118`).)*
- game/scripts/Main.cs:1661: `_givingView.Visible = !Headless && _givingView.Show(player)` renders the giving screen without checking `screen != PlayerScreen.GameOver` or `PlayerScreen.Intro`, compounding finding 04-01 when PlayerSession.Trade remains open at game end. *(Accuracy review 1, L04-2: Same as 04-01 (Not a defect). Severity: —. In the findings list's *Dropped* section.)*
- src/Crateris.Core/Hyperspace/StarEntry.cs:104-124: `StarEntry.Animate` loops infinitely and allocates unboundedly if called with `facing >= frameCount`; hardening Animate alongside SnapshotCodec.ReadEntryState (finding 04-02) provides defense in depth. *(Accuracy review 1, L04-3: Same as NET-05 (Accurate). Severity: Low. In the findings list as F59 (fixed in `94fe4d2`).)*
