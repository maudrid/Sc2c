# Sessions and network protocol

Scope: `src/Crateris.Core/Session` (7 files, 4,628 lines: `HostSession.cs` 1,689, `PlayerSession.cs` 2,214, `BattleNotice.cs` 200, `TradeScreen.cs` 201, `InputScript.cs` 139, `RescueScreen.cs` 101, `StarEntryTracker.cs` 84) and `src/Crateris.Core/Net` (9 files, 2,407 lines: `SnapshotCodec.cs` 654, `Protocol.cs` 389, `BattleCodec.cs` 367, `SurfaceCodec.cs` 325, `SnapshotCodec.Story.cs` 172, `SnapshotStream.cs` 155, `SnapshotCodec.Groups.cs` 144, `Wire.cs` 130, `SnapshotCodec.Containers.cs` 71). I read `game/scripts/Main.cs` only to see how messages reach the sessions. Where a guest's message is handed to `GameWorld`, I followed the call far enough to see what it checks.

Summary: the trust boundary is in good shape. Every message from a guest is mapped from the Godot sender's peer to that peer's player (`_peers`). No message lets a guest name the player it acts for: a gift's `From` is overwritten, and the rescuer is the peer's player. The host's fleet has no guest message at all. Enum-valued arguments are range-checked (`Enum.IsDefined`, the page range), and the rest are checked in `GameWorld` (categories, devices, crew, landing sites, reply rounds). Messages that arrive in the wrong state are ignored or refused by those same checks. The binary decoders are careful: lists are bounded, sums are overflow-checked, a delta's base is checked, and nothing may be left over. The handshake reads the version before the body, as protocol 47 intends. Nothing in this area runs on another thread.

The weak points are on the connection's edges:
- peers that never finish a handshake are never dropped;
- a guest whose connection silently dies stays "present" until ENet times it out, repeating its last input, and can't rejoin meanwhile;
- some values from guests have no limit (input frames; the hello's id and name).

On the client, the snapshot decoder lets through a few values that are later used as indices or loop bounds. All findings are Medium or Low.

## Findings

### NET-01: Connections that never complete a hello hold a player slot forever
- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F10 (fixed in `ae42faf`).
- **Category:** networking
- **Confidence:** Confirmed
- **Where:** `src/Crateris.Core/Session/HostSession.cs:674-694`, `game/scripts/Main.cs:556`, `game/scripts/Main.cs:685-693`; `src/Crateris.Core/Net/Protocol.cs:247` (the doc line "Clients before 47 still get no answer from a 47 host")
- **What:** The ENet server is opened with `MaxPlayers - 1` client slots (3 by default). A peer is let go only when its hello is answered with a refusal (`HostHello`'s 0.5 s timer). `HostSession.Hello(long, byte[])` returns null, so nothing is sent and nothing disconnects, for:
  - a packet shorter than 4 bytes;
  - a body that won't parse;
  - a hello with a null id or name.

  A peer that connects and never sends a raw hello isn't let go either: nothing tracks connections that haven't joined. Protocol 47 says a pre-47 client gets no answer at all. Its hello is an RPC, which the host doesn't handle, so it stays connected and waiting.
- **Failure scenario:** A friend with an older build (or any client that connects and stalls) tries to join a 4-player game. Their peer holds one of the three ENet slots until they close their game. If the game already has two guests, the next real guest's connection is refused at the ENet level ("Could not reach ..."), with nothing on the host to say why. Three such peers lock everyone out.
- **Suggested fix:** Record each peer at `PeerConnected`, and disconnect any peer not `InGame` a few seconds after connecting. Also disconnect on a malformed hello, not just on a refusal.

### NET-02: A guest whose connection dies stays in the game, repeating its last input, and can't rejoin until ENet times out
- **Severity:** Medium
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Medium. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F11 (fixed in `ae42faf`).
- **Category:** networking
- **Confidence:** Plausible (the code paths are confirmed; the length of the window depends on ENet's peer timeout, by default about 5 to 30 s)
- **Where:** `src/Crateris.Core/World/InputBuffer.cs:33-44` (`Take` repeats `_last` when no input comes), `src/Crateris.Core/World/GameWorld.cs:455-459` (`Join` refuses a player who is still `Present`), `src/Crateris.Core/Session/HostSession.cs:1212-1230` (`GuestLeft` runs only on `PeerDisconnected`)
- **What:** When a guest's game crashes, or its network drops without a clean disconnect, the host only learns of it when ENet times the peer out. Until then:
  1. The player stays `Present`. The world takes its ship's input from its buffer every frame, and with no new input the buffer repeats the last one for as long as the outage lasts. That repeat is meant to cover a lost packet, not a dead peer.
  2. If the player restarts and joins again, `World.Join` returns `AlreadyPresent` ("That player is already connected."). The host then disconnects the new connection, and the client stops on that message.
- **Failure scenario:**
  - A guest thrusting through hyperspace, or holding Fire in a battle, crashes. For the timeout window their ship keeps thrusting or firing. It can fly into a group or a star, or keep fighting, instead of stopping and leaving the battle as a disconnect does (differences.md rows 4 and 16).
  - The guest restarts at once and is told they're already connected. They must wait out the timeout and try again.
- **Suggested fix:**
  - Stop repeating input after a short run of frames with none (say half a second), as if the keys were let go.
  - Treat a peer with no input for a few seconds as left (`GuestLeft`).
  - When a hello's player is present on another peer that has gone silent, drop that old peer and admit the new one, rather than refusing.

### NET-03: Guest input frames are unbounded, so a client can grow the host's input buffer without limit
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F61 (fixed in `8f99118`).
- **Category:** robustness
- **Confidence:** Confirmed
- **Where:** `src/Crateris.Core/Session/HostSession.cs:798-805`, `src/Crateris.Core/World/GameWorld.cs:609-613`, `src/Crateris.Core/World/InputBuffer.cs:26-30`
- **What:** `GuestInput` hands the guest's `frame` straight to `InputBuffer.Submit`. That stores any frame later than `_droppedThrough` in a `SortedDictionary`. Inputs stamped far in the future are never taken (`Take` stops at the current frame), and nothing caps how many are kept. A guest can also schedule inputs for any later frame.
- **Failure scenario:** A buggy or hostile client sends `SendInput` with a different future frame each time (it's an unreliable RPC, so it can be sent at any rate). The host's memory grows for as long as it does. Every `Take` also starts by reading the dictionary's first entry, so each call costs `First()` on a growing tree.
- **Suggested fix:** Refuse input stamped more than a little ahead of `World.Frame`, for example `Frame + InputDelayFrames + History`, or cap the pending count.

### NET-04: The hello's player id and name have no limits, while gifts refuse ids over 64 characters
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F62 (fixed in `c1bc877`).
- **Category:** correctness
- **Confidence:** Confirmed
- **Where:** `src/Crateris.Core/Session/HostSession.cs:691-693` (only null is refused), `src/Crateris.Core/World/Trading.cs:158` and `:181` (`Gift.MaxId = 64`), `src/Crateris.Core/Session/HostSession.cs:1000-1013`, `game/scripts/Main.cs:887`
- **What:** `HostSession.Hello` accepts any non-null id and name. A gift on the wire refuses ids longer than 64 characters (`Gift.Decode`). The client always puts its own id in `From`, so:
  - every gift from a guest with a longer id fails to decode on the host and is refused as `TradeRefusal.Nothing`;
  - every gift notice the host sends to or about that player fails to decode on clients ("Bad gift from the host").

  Some smaller gaps follow from the same lack of a check:
  - an empty id is taken. A lander report "found by" such a player reaches the others as `""`, which `Main.ShowReport` turns into null, so the report is shown as the receiver's own.
  - the name is never fitted. It goes into every full snapshot (`ShipSnapshot.Name`, not checked by the decoder, unlike `ShipName` and `CaptainName`) and into the save.
- **Failure scenario:** A player joins with `--id` set to a long string, or with a hand-edited `player-id.txt`. Gifts to and from them are always refused as "nothing to give", with no hint why.
- **Suggested fix:** Refuse, in `Hello`, an id that's empty or longer than `Gift.MaxId` (or has control characters). Cap the name's length, or fit it with `ShipNames.Fit`, where it's stored.

### NET-05: Values from the host's snapshots that the decoder doesn't check can hang or throw on the client
- **Severity:** Low
- **Accuracy review 1 (2026-12-10):** Accurate. Severity: Low. Corrections: none of substance. "throw in Main": the exception escapes `ReceiveSnapshot`'s catch (Main.cs:999), but Godot's C# glue most likely logs it rather than ending the program. The client is left broken (Observe aborts mid-way; `Where` throws every HUD frame), not closed. Evidence: [its row](../accuracy-review1/03-net.md). In the findings list as F59 (fixed in `94fe4d2`).
- **Category:** robustness
- **Confidence:** Confirmed (the host is trusted and sends good values; this is a corrupt or hostile host only)
- **Where:**
  - the entry's facing: `src/Crateris.Core/Net/SnapshotCodec.cs:500-508` (checked only by `ToInt`), `src/Crateris.Core/Session/StarEntryTracker.cs:65`, `src/Crateris.Core/Hyperspace/StarEntry.cs:104-123`
  - the entry's star: `src/Crateris.Core/World/Player.cs:424-426`
  - the ship's star and world: `src/Crateris.Core/Session/PlayerSession.cs:2143` and `:2192-2199`
- **What:** `SnapshotReceiver.Receive` says bad data is refused with `InvalidDataException`, and `Main.ReceiveSnapshot` catches only that. But some values get through the decoder:
  - **A star entry's `Facing`.** `StarEntry.Animate` stops only when `++frame == frameCount`. A facing at or above the sheet's frame count never meets that, so the loop never ends and its list grows until the client runs out of memory.
  - **A star entry's `Star`, and a ship's `SystemStar`, `OrbitPlanet` and `OrbitMoon`.** These index the star map in `Target`, `PlayerSession.Where` and `UpdateOrbitMenu`, and are never checked, so a bad one throws `ArgumentOutOfRangeException` outside that catch. Meeting views are checked against the star map (`PlayerSession.ShowMeeting`); snapshots aren't.
- **Failure scenario:** A snapshot whose entry facing is 40, for a ship entering a star, freezes the guest's game.
- **Suggested fix:** In `ReadEntryState`, refuse a facing outside 0 to 15 and a star outside the map (or check in `StarEntryTracker` before animating). Check a ship's star and world against the map once per snapshot, as `ShowMeeting` does.

## Notes

Checked and found sound:
- **Peer mapping.** Every guest RPC handler in `HostSession` looks up the sender's peer in `_peers`; a peer watching the intro or never admitted gets nothing done, and `UseDevice` answers it `NotNow`. A repeated hello on an admitted connection is answered `AlreadyPresent` without disconnecting it, whatever its version. `JoinAfterIntro` and `Join` together keep one id from being seated twice, watchers included.
- **What guests can name.** `GuestGive` sets `From` to the peer's player and `GuestRevive` sets the rescuer the same way. A guest's starbase keys can't save the host's game (`canSave: player.IsHost` in `GameWorld.StarbaseKey`). Guests have no message that acts on the host's fleet. Renames are fitted (`GameWorld.Rename`).
- **Leave and rejoin cleanup.** `GuestLeft` forgets the peer's snapshot state and the per-player sent views (talk, meeting, journey, starbase), so a rejoining client starts from a full snapshot and fresh views. A guest gone mid-intro is dropped from the world's watchers. `_toJoinBattle` drops players who are gone at the next step. Battle notices for absent players wait in `_awayNotices` and are told on return. One small leak: those of players who never return are never dropped.
- **Snapshot stream.** Acknowledgements are bounded to frames actually sent. Bases are verified by frame on both sides, the receiver keeps more frames (32) than the host's history (24), and the game over's frozen snapshot is renumbered so guests take it. The message cache's key covers every part of the encoding that depends on the viewer: the surface, the battle and the groups.
- **Delta encodings.** For ships, surfaces, groups, the story and battles, I walked the delta encodings on both sides. What the host measures each delta from matches what the client keeps for each part, including parts not sent and kept from the base.
- **Decoders.**
  - `WireReader`: strings are bounds-checked, numbers longer than 10 bytes are refused.
  - The snapshot codecs: lists are capped, `Add` is overflow-checked, enums and flags are checked, ids are unique, and nothing may be left over.
  - `BattleNotice`, `MeetingView` and `Gift.Decode` are equally strict.
  - The hello's JSON: errors are caught; a null id or name is refused.
  - One small gap: the 10th byte of a `UInt` silently drops bits past 64 instead of refusing them. It's harmless.
- **Concurrency.** No code in `Session` or `Net` is reached from another thread. Godot delivers RPCs and peer signals on the main thread before `_Process`. `Main.OpenPortWithUpnp`, the one background task that reaches the sessions, returns through `CallDeferred`. (Main has other background work outside this area: the download's callbacks, GDS-04, and surface builds on `Task.Run`.)
- **Protocol docs.** The version history and the class docs match the code: 47's handshake as raw packets, `NoView`, and the welcome's handling in `Protocol.OnWelcome`.

Not checked:
- `GameWorld`'s own checks behind each guest message (reply rounds, paging, starbase keys, revival reach) beyond their first lines. They belong to the world auditor.
- Godot's ENet defaults (the peer timeout behind NET-02, the packet-size limits) were not measured.
- Nothing was built or run.
