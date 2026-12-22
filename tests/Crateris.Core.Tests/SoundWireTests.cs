// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Planetside;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;
using Xunit.Abstractions;
using static Crateris.Core.Tests.WorldBattleTests;

namespace Crateris.Core.Tests;

/// <summary>
/// The battle's sounds on the wire (stage 6c item 4): each frame's sounds,
/// stops and ditties in the battle's snapshot, the last few frames' repeated
/// and heard once each by their frames' numbers (<see cref="HeardSounds"/>),
/// a lost frame's coming with the next; the view filter; the elements'
/// numbers, which the sounds name; a client's views of its last frames by
/// frame number, which place a sound played at once by the frame before
/// its own (<see cref="BattleView.SoundPlace"/>); the battle's end as a stop
/// of its own; the codec's sizes and refusals.
/// </summary>
[Trait("Topic", "combat")]
public class SoundWireTests
{
    private readonly ITestOutputHelper _out;
    public SoundWireTests(ITestOutputHelper output) => _out = output;

    // A camera the codec takes (a zoom within the smooth zoom's range).
    private static readonly BattleCamera Cam = new(2, 0, 0, 256, 0, 0, false);

    private static readonly SoundRef Shot = new("ship.human.sounds", 0), Boom = new(SoundRef.BattleBank, 1),
        Crew = new(SoundRef.BattleBank, 0), Zap = new("ship.ilwrath.sounds", 1);

    // A battle's frame as the cues heard of it give it back: its sounds, how many were played at once, where its stops
    // came among its sounds, its ditties.
    private static List<(long Frame, string Sounds, int AtOnce, string Stops, string Ditties)> Frames(IEnumerable<SoundCue> cues) =>
        cues.Where(c => c.Kind is SoundCueKind.Sound or SoundCueKind.Stop or SoundCueKind.Ditty).GroupBy(c => c.Frame)
            .Select(g =>
            {
                var list = g.ToList();
                var stops = new List<int>();
                int sounds = 0;
                foreach (var c in list)
                    if (c.Kind == SoundCueKind.Sound)
                        ++sounds;
                    else if (c.Kind == SoundCueKind.Stop)
                        stops.Add(sounds);
                // The sounds played at once come first.
                var atOnce = list.Where(c => c.Kind == SoundCueKind.Sound).TakeWhile(c => c.AtOnce).Count();
                Assert.Equal(atOnce, list.Count(c => c.AtOnce));
                return (g.Key, string.Join("; ", list.Where(c => c.Kind == SoundCueKind.Sound).Select(c => c.Sound)), atOnce,
                    string.Join(",", stops), string.Join(",", list.Where(c => c.Kind == SoundCueKind.Ditty).Select(c => c.Ditty)));
            }).ToList();

    private static List<(long Frame, string Sounds, int AtOnce, string Stops, string Ditties)> Frames(IEnumerable<BattleSoundFrame> frames) =>
        frames.Select(f => ((long)f.Frame, string.Join("; ", f.Sounds), f.AtOnce, string.Join(",", f.Stops), string.Join(",", f.Ditties)))
            .ToList();

    private static BattleSnapshot Decoded(WireWriter w, WorldSnapshot snapshot, string viewer)
    {
        SnapshotCodec.Encode(w, snapshot, null, viewer);
        return Assert.Single(SnapshotCodec.Decode(w.Written).Battles!);
    }

    [Fact]
    public void EachFramesSoundsReachAGuestOnceThoughSnapshotsAreLost()
    {
        // The host and g1 fire on the Ilwrath (kept from firing back, and from dying) for 1,200 frames, turning where
        // they are (drifting apart, the planet's pull and all); a third of g1's snapshots are lost.
        var world = NewWorld(2);
        var wb = Started(world);
        var enemy = wb.Enemy.RaceDesc!;
        var played = new List<BattleSoundFrame>();
        var sent = new SortedDictionary<int, BattleSoundFrame>();   // each frame as g1 was first sent it
        var heard = new HeardSounds();
        var w = new WireWriter();
        var hostShip = Fighter(wb, "host").Starship.Ship!;
        int hostNumber = hostShip.Serial, lost = 0, atTheirElements = 0, first = wb.Battle.Frames + 1;
        var numbers = new HashSet<int>();
        HashSet<int> alive = new(), gone = new();
        int total = 0, most = 0, extra = 0, mostExtra = 0;
        // Besides their shots' and hits' sounds, g1's ship queues one every other frame and plays one at once (as a
        // ship's explosion is) every fifth, in its preprocess.
        var g1 = Fighter(wb, "g1").Starship.RaceDesc!;
        var (pre, post) = (g1.Preprocess, g1.Postprocess);
        int turn = 0;
        g1.Preprocess = e =>
        {
            pre?.Invoke(e);
            if (++turn % 5 == 0)
                wb.Battle.PlaySound(Boom, e);
        };
        g1.Postprocess = e =>
        {
            post?.Invoke(e);
            if (turn % 2 == 0)
                wb.Battle.ProcessSound(Zap, e);
        };
        for (int i = 0; i < 1200; ++i)
        {
            enemy.CrewLevel = enemy.MaxCrew;
            RunDisarmed(world, wb, 1, _ => ShipInput.Fire | ShipInput.Left);
            Assert.Null(wb.Outcome);
            if (BattleSoundFrame.Of(wb.Battle) is { } frame)
                played.Add(frame);
            var snapshot = world.Snapshot();
            // The world's battle carries its last frames' sounds: those of the last RepeatFrames world frames.
            var whole = snapshot.Battles!.Single();
            Assert.Equal(played.Where(f => f.Frame > wb.Battle.Frames - BattleSoundFrame.RepeatFrames),
                whole.SoundFrames.Where(f => f.Frame >= first));
            // An element's number is its own while it lives and never another's: one gone isn't seen again.
            var now = whole.Elements.Select(e => e.Id).ToHashSet();
            Assert.Empty(now.Intersect(gone));
            gone.UnionWith(alive.Except(now));
            alive = now;
            // The host is sent its own ship, its number the same all along.
            var own = Decoded(w, snapshot, "host");
            Assert.Same(hostShip, Fighter(wb, "host").Starship.Ship);
            var mine = Assert.Single(own.Elements, e => e.Id == hostNumber);
            Assert.Equal((hostShip.Current.X, hostShip.Current.Y), (mine.X, mine.Y));
            if (i % 3 == 1)
            {
                ++lost;
                continue;
            }
            var battle = Decoded(w, snapshot, "g1");
            Assert.Equal(whole.SoundsSeenBy("g1"), battle.SoundFrames);   // those in its view
            // What the sounds and the elements' numbers cost: against the snapshot without them (protocol 54's but
            // for a byte an element and the two of no banks and no frames).
            int bytes = w.Length;
            SnapshotCodec.Encode(w, snapshot with { Battles = new[] { whole with
            {
                Sounds = null, Elements = whole.Elements.Select(e => e with { Id = 0 }).ToList(),
            } } }, null, "g1");
            int before = w.Length - battle.Elements.Count - 2;
            (total, most, extra, mostExtra) = (total + bytes, Math.Max(most, bytes), extra + bytes - before, Math.Max(mostExtra, bytes - before));
            foreach (var f in battle.SoundFrames)
                sent.TryAdd(f.Frame, f);
            heard.Observe(battle, "g1");
            // Each element its own number.
            Assert.Equal(battle.Elements.Count, battle.Elements.Select(e => e.Id).Distinct().Count());
            Assert.DoesNotContain(battle.Elements, e => e.Id == 0);
            numbers.UnionWith(battle.Elements.Select(e => e.Id));
            // A sound flushed this frame at an element drawn this frame names it, at the place it's drawn (a line's start).
            foreach (var f in battle.SoundFrames.Where(f => f.Frame == battle.Camera.Frame))
                foreach (var s in f.Sounds.Skip(f.AtOnce).Where(s => s.Placed))
                    if (battle.Elements.FirstOrDefault(e => e.Id == s.Element) is { } at)
                    {
                        Assert.Equal((at.X, at.Y), (s.X, s.Y));
                        ++atTheirElements;
                    }
        }
        var cues = heard.Take();
        // Every frame's heard once, in order, as first sent (a lost snapshot's with the next); none missed but those
        // wholly out of g1's view.
        Assert.Equal(Frames(sent.Values.Where(f => f.Frame >= first)), Frames(cues.Where(c => c.Frame >= first)));
        int missed = played.Count(f => !sent.ContainsKey(f.Frame));
        Assert.True(played.Count > 600 && missed < played.Count / 4, $"{played.Count} frames with sounds, {missed} out of g1's view");
        Assert.True(cues.Count(c => c.AtOnce) > 100, $"{cues.Count(c => c.AtOnce)} played at once");
        Assert.True(heard.LateFrames > 20, $"{heard.LateFrames} frames heard late");
        Assert.Contains(cues, c => c.Sound.Sound.Bank == SoundRef.BattleBank);   // the damage done
        Assert.True(atTheirElements > 50, $"{atTheirElements} sounds at their elements");
        Assert.True(numbers.Count > 100 && gone.Count > 100, $"{numbers.Count} elements' numbers, {gone.Count} gone");
        Assert.Empty(heard.Take());
        int sentCount = 1200 - lost;
        _out.WriteLine($"{played.Count} frames with sounds ({missed} out of g1's view), {cues.Count} cues; {lost} snapshots lost, " +
                       $"{heard.LateFrames} frames heard late; {atTheirElements} sounds at their elements; g1's snapshots " +
                       $"{total / sentCount} bytes on average, {most} at most, of which the sounds and the elements' numbers " +
                       $"{extra / sentCount} on average, {mostExtra} at most");
        // Within the network's budget: a battle's snapshot under 1,500 bytes, its sounds a small part of it.
        Assert.True(most < 1500 && extra / sentCount < 120 && mostExtra < 300,
            $"{most} bytes at most; the sounds and numbers {extra / sentCount} on average, {mostExtra} at most");
    }

    // A battle by "me" (whose ship the battle's camera follows) of the given frame, its camera and sounds.
    private static BattleSnapshot At(int frame, BattleCamera camera, params BattleSoundFrame[] sounds) =>
        new(1, 8192, 7680, new BattleShipStatus("ilwrath", 22, 22, 16, 16), 5000, 4000,
            new[] { new BattleFighterSnapshot("me", new BattleShipStatus("sis_ship", 20, 20, 10, 10), 4000, 4000, true) },
            new[] { new BattleElementSnapshot(PrimType.Stamp, 4000, 4000, 0, 0, "ship.sis_ship.big", 0, 0, 3) },
            camera with { Frame = frame }, 0, sounds);

    // CalcSoundPosition's place for a world place, at a camera.
    private static (int X, int Y) Pan(BattleCamera c, int x, int y) =>
        (c.Display(x, c.OrgX) - (Uqm.Units.SpaceWidth >> 1), c.Display(y, c.OrgY) - (Uqm.Units.SpaceHeight >> 1));

    [Fact]
    public void ALostFramesSoundsComeWithTheNextAndASoundPlayedAtOncePlacesByTheFrameBefore()
    {
        // Frames 10 to 12, each from another camera; the client draws 10 and 12, frame 11's snapshot lost.
        var cam10 = new BattleCamera(2, 0, 0, 256, 2000, 1500, false);
        var cam11 = new BattleCamera(2, 0, 0, 512, 1000, 1000, false);
        var cam12 = new BattleCamera(2, 0, 0, 1024, 0, 0, false);
        var a = new BattleSoundFrame(10, new[] { new BattleSoundSnapshot(Shot, 4, 2100, 1600) }, 0, Array.Empty<int>(), Array.Empty<string>());
        var d = new BattleSoundFrame(11, new[] { new BattleSoundSnapshot(Zap, 5, 3000, 2500) }, 0, Array.Empty<int>(), Array.Empty<string>());
        var e = new BattleSoundFrame(12, new[]
        {
            new BattleSoundSnapshot(Boom, 6, 2600, 2000),   // played at once: the frame before's coordinates
            new BattleSoundSnapshot(Shot, 7, 4100, 4000),   // flushed
            new BattleSoundSnapshot(Crew, 0, 0, 0),         // from the centre
        }, 1, Array.Empty<int>(), Array.Empty<string>());
        var w = new WireWriter();
        WorldSnapshot World(long frame, BattleSnapshot b) => new(frame, 2155, 1, 1, Array.Empty<ShipSnapshot>(), Battles: new[] { b });
        var snapshots = new[]
        {
            Decoded(w, World(10, At(10, cam10, a)), "me"),
            Decoded(w, World(11, At(11, cam11, a, d)), "me"),
            Decoded(w, World(12, At(12, cam12, a, d, e)), "me"),
        };
        Assert.Equal(new[] { a, d, e }, snapshots[2].SoundFrames);

        var view = new BattleView();
        var heard = new HeardSounds();
        foreach (var b in new[] { snapshots[0], snapshots[2] })
        {
            view.Follow(b, "me");
            heard.Observe(b, "me");
        }
        var cues = heard.Take();
        Assert.Equal(new long[] { 10, 11, 12, 12, 12 }, cues.Select(c => c.Frame));
        Assert.Equal(new[] { false, false, true, false, false }, cues.Select(c => c.AtOnce));
        (int X, int Y)? Place(SoundCue c) => view.SoundPlace(c.Sound, (int)c.Frame, c.AtOnce, 8192, 7680);
        // Frame 10's by its own view; frame 11's, never drawn, by the nearest earlier (10's); frame 12's played at
        // once by the frame before's (11's, never drawn: 10's), its flushed one by its own; the centre's nowhere.
        Assert.Equal(Pan(cam10, 2100, 1600), Place(cues[0]));
        Assert.Equal(Pan(cam10, 3000, 2500), Place(cues[1]));
        Assert.Equal(Pan(cam10, 2600, 2000), Place(cues[2]));
        Assert.Equal(Pan(cam12, 4100, 4000), Place(cues[3]));
        Assert.Null(Place(cues[4]));
        // A client that drew frame 11 places frame 12's sound played at once by it.
        var all = new BattleView();
        foreach (var b in snapshots)
            all.Follow(b, "me");
        Assert.Equal(Pan(cam11, 2600, 2000), all.SoundPlace(e.Sounds[0], 12, true, 8192, 7680));
        Assert.Equal(Pan(cam11, 3000, 2500), all.SoundPlace(d.Sounds[0], 11, false, 8192, 7680));
        // Before the first frame drawn: the earliest view kept; none before any.
        Assert.Equal(Pan(cam10, 2100, 1600), all.SoundPlace(a.Sounds[0], 3, false, 8192, 7680));
        Assert.Null(new BattleView().SoundPlace(a.Sounds[0], 10, false, 8192, 7680));
        // The same snapshots again (repeats, or one reordered behind): nothing heard twice.
        foreach (var b in snapshots)
            heard.Observe(b, "me");
        Assert.Empty(heard.Take());
    }

    [Fact]
    public void APlayersOwnCameraPlacesASoundByItsOffset()
    {
        // A player whose ship the battle's camera doesn't follow sees it from their own: the sound's place moved by the
        // camera's offset from the battle's, as the elements are (BattleView.InFrame).
        var cam = new BattleCamera(2, 0, 0, 256, 0, 0, false);
        var s = new BattleSoundFrame(2, new[] { new BattleSoundSnapshot(Shot, 3, 4000, 4000) }, 0, Array.Empty<int>(), Array.Empty<string>());
        var b1 = At(1, cam) with { Fighters = new[] { new BattleFighterSnapshot("me", new BattleShipStatus("sis_ship", 20, 20, 10, 10), 1000, 1000) } };
        var b2 = At(2, cam, s) with { Fighters = b1.Fighters };
        var view = new BattleView();
        view.Follow(b1, "me");
        view.Follow(b2, "me");
        Assert.True(view.Own);
        Assert.True((view.OffsetX, view.OffsetY) != (0, 0));
        var element = view.InFrame(new BattleElementSnapshot(PrimType.Stamp, 4000, 4000, 0, 0, "", 0, 0), 8192, 7680);
        Assert.Equal(Pan(view.Camera, element.X, element.Y), view.SoundPlace(s.Sounds[0], 2, false, 8192, 7680));
    }

    // SnapshotCodecTests' battle: a and b far apart in an arena three times UQM's, with a frame's sounds: one played at
    // once by b, one from the centre, one by a, one by b; stopped after the first and after the third; a ditty.
    private static BattleSnapshot FarApart(params BattleSoundFrame[] frames)
    {
        var status = new BattleShipStatus("sis_ship", 30, 50, 10, 42);
        return new BattleSnapshot(3, 3 * 8192, 3 * 7680, new BattleShipStatus("ilwrath", 22, 22, 16, 16), 1000, 100,
            new[] { new BattleFighterSnapshot("a", status, 100, 100, true), new BattleFighterSnapshot("b", status, 12000, 11000) },
            Array.Empty<BattleElementSnapshot>(), new BattleCamera(2, 0, 0, 640, 0, 0, false, 345), 0, frames);
    }

    [Fact]
    public void APlayerIsSentTheSoundsInTheirViewWithTheStopsAndDitties()
    {
        var sounds = new[]
        {
            new BattleSoundSnapshot(Boom, 1, 12000, 11000), new BattleSoundSnapshot(Crew, 0, 0, 0),
            new BattleSoundSnapshot(Shot, 2, 150, 150), new BattleSoundSnapshot(Zap, 3, 12100, 11000),
        };
        var frame = new BattleSoundFrame(345, sounds, 1, new[] { 1, 3 }, new[] { "ship.ilwrath.ditty" });
        // Frame 344 has only b's sound: a isn't sent it at all.
        var farOnly = new BattleSoundFrame(344, new[] { sounds[3] }, 0, Array.Empty<int>(), Array.Empty<string>());
        var battle = FarApart(farOnly, frame);
        var s = new WorldSnapshot(10, 2155, 1, 1, Array.Empty<ShipSnapshot>(), Battles: new[] { battle });
        var w = new WireWriter();
        var a = Decoded(w, s, "a");
        Assert.Equal(new[] { new BattleSoundFrame(345, new[] { sounds[1], sounds[2] }, 0, new[] { 0, 2 }, frame.Ditties) },
            a.SoundFrames);
        var b = Decoded(w, s, "b");
        Assert.Equal(new[] { farOnly, new BattleSoundFrame(345, new[] { sounds[0], sounds[1], sounds[3] }, 1, new[] { 1, 2 }, frame.Ditties) },
            b.SoundFrames);
        // The host's own (its world's battle, every sound) is heard by the same rule.
        var heard = new HeardSounds();
        heard.Observe(battle, "a");
        Assert.Equal(Frames(a.SoundFrames), Frames(heard.Take()));
        // Two stops with nothing kept between them are one (b's 2, 3 for a frame stopped after its last two sounds).
        var twice = new BattleSoundFrame(345, sounds, 0, new[] { 3, 4 }, Array.Empty<string>());
        Assert.Equal(new[] { 2 }, twice.Seen(x => x.X < 1000)!.Stops);
        Assert.Same(twice, twice.Seen(_ => true));
    }

    [Fact]
    public void APlayerAloneInABattleHearsEverySoundAcrossTheArenaAndPlayersTogetherTheirViews()
    {
        // Review round 1: a battle with one player in it plays every sound wherever it is, as UQM's does; the arena
        // at its default scale (1.5 each way) is wider than the view filter's reach round a ship. Here the player
        // at (100, 100) and the enemy across the arena, firing at (6,200, 5,800).
        var arena = ArenaSize.Scaled(new GameSettings().BattleArenaScale);
        Assert.True(6200 - 100 > BattleSnapshot.ViewWidth && 5800 - 100 > BattleSnapshot.ViewHeight
            && 6200 - 100 <= arena.Width / 2 && 5800 - 100 <= arena.Height / 2, $"the arena {arena.Width} by {arena.Height}");
        var status = new BattleShipStatus("sis_ship", 30, 50, 10, 42);
        var far = new BattleSoundSnapshot(Zap, 9, 6200, 5800);
        var near = new BattleSoundSnapshot(Shot, 2, 150, 150);
        var f40 = new BattleSoundFrame(40, new[] { far, near }, 0, Array.Empty<int>(), Array.Empty<string>());
        var f41 = new BattleSoundFrame(41, new[] { far, near }, 1, new[] { 1 }, Array.Empty<string>());
        BattleSnapshot Battle(int frame, IReadOnlyList<BattleFighterSnapshot> fighters, params BattleSoundFrame[] frames) =>
            new(3, arena.Width, arena.Height, new BattleShipStatus("ilwrath", 22, 22, 16, 16), 6200, 5800, fighters,
                Array.Empty<BattleElementSnapshot>(), Cam with { Frame = frame }, 0, frames);
        var alone = new[] { new BattleFighterSnapshot("a", status, 100, 100, true) };
        var together = new[] { alone[0], new BattleFighterSnapshot("b", status, 6000, 5600) };
        var w = new WireWriter();
        WorldSnapshot World(BattleSnapshot b) => new(b.Camera.Frame, 2155, 1, 1, Array.Empty<ShipSnapshot>(), Battles: new[] { b });
        // Alone: sent every sound, and the host's own cues (its world's battle) are every one too.
        var solo = Battle(40, alone, f40);
        Assert.Equal(new[] { f40 }, Decoded(w, World(solo), "a").SoundFrames);
        var heard = new HeardSounds();
        heard.Observe(solo, "a");
        Assert.Equal(new[] { far, near }, heard.Take().Select(c => c.Sound));
        // b comes in: from this snapshot on, each is sent the sounds in their view, the frames still repeated too.
        var both = Battle(41, together, f40, f41);
        Assert.Equal(new[] { f40 with { Sounds = new[] { near } }, f41 with { Sounds = new[] { near }, AtOnce = 0, Stops = new[] { 0 } } },
            Decoded(w, World(both), "a").SoundFrames);
        Assert.Equal(new[] { f40 with { Sounds = new[] { far } }, f41 with { Sounds = new[] { far }, Stops = new[] { 1 } } },
            Decoded(w, World(both), "b").SoundFrames);
        heard.Observe(both, "a");
        Assert.Equal(new[] { SoundCueKind.Stop, SoundCueKind.Sound }, heard.Take().Select(c => c.Kind));   // frame 41's, without the far one
        // b gone again (left, or the battle over for them): a alone hears every sound again.
        heard.Observe(Battle(42, alone, f41 with { Frame = 42 }), "a");
        Assert.Equal(new[] { far, near }, heard.Take().Where(c => c.Kind == SoundCueKind.Sound).Select(c => c.Sound));
    }

    [Fact]
    public void ABattleViewKeepsItsOwnBattlesViewsAndOneForAFrameHeld()
    {
        var cam10 = new BattleCamera(2, 0, 0, 256, 2000, 1500, false);
        var cam11 = new BattleCamera(2, 0, 0, 512, 1000, 1000, false);
        var cam12 = new BattleCamera(2, 0, 0, 1024, 0, 0, false);
        var shot = new BattleSoundSnapshot(Shot, 4, 2100, 1600);
        // A battle held at frame 12 (a pick waiting) for more snapshots than the views kept: frame 11's view stays,
        // for a sound played at once in frame 12; the held frame's view is its latest.
        var view = new BattleView();
        view.Follow(At(10, cam10), "me");
        view.Follow(At(11, cam11), "me");
        for (int i = 0; i < 2 * BattleView.KeptViews; ++i)
            view.Follow(At(12, i % 2 == 0 ? cam10 : cam12), "me");
        Assert.Equal(Pan(cam11, 2100, 1600), view.SoundPlace(shot, 12, true, 8192, 7680));
        Assert.Equal(Pan(cam12, 2100, 1600), view.SoundPlace(shot, 12, false, 8192, 7680));
        // Another battle (its frames past the last one's, as a joiner's first snapshot might be): none of the old
        // battle's views place its sounds; one before its first frame drawn is placed by its earliest.
        view.Follow(At(20, cam11) with { Id = 2 }, "me");
        Assert.Equal(Pan(cam11, 2100, 1600), view.SoundPlace(shot, 15, false, 8192, 7680));
    }

    [Fact]
    public void TheCuesWaitingAreCappedAndAnElementsCopyKeepsItsNumber()
    {
        // Nothing takes the cues in a run without sound: past MostWaiting the oldest go.
        var many = Enumerable.Range(0, 256).Select(k => new BattleSoundSnapshot(new SoundRef(SoundRef.BattleBank, k), 0, 0, 0)).ToArray();
        var frames = Enumerable.Range(6, 5).Select(f => new BattleSoundFrame(f, many, 0, Array.Empty<int>(), Array.Empty<string>())).ToArray();
        Assert.True(frames.Length * many.Length > HeardSounds.MostWaiting);
        var heard = new HeardSounds();
        heard.Observe(At(10, Cam, frames), "me");
        var cues = heard.Take();
        Assert.Equal(HeardSounds.MostWaiting, cues.Count);
        Assert.Equal((10L, 255), (cues[^1].Frame, cues[^1].Sound.Sound.Index));
        Assert.Equal(10 - HeardSounds.MostWaiting / many.Length + 1, cues[0].Frame);
        // An element's copy (a ship's state kept, Element.Copy) is the same element: its number goes with it.
        var list = new DisplayList();
        var e = list.Alloc()!;
        Assert.Equal(e.Serial, e.Copy().Serial);
        Assert.NotEqual(e.Serial, list.Alloc()!.Serial);
    }

    [Fact]
    public void StopsComeAmongTheirFramesSoundsAndTheBattlesEndIsAStopOfItsOwn()
    {
        var sounds = new[] { new BattleSoundSnapshot(Shot, 2, 10, 10), new BattleSoundSnapshot(Zap, 0, 0, 0), new BattleSoundSnapshot(Crew, 0, 0, 0) };
        var frame = new BattleSoundFrame(7, sounds, 1, new[] { 0, 2 }, new[] { "ship.human.ditty" });
        var b = At(7, default, frame);
        var heard = new HeardSounds();
        heard.Observe(b, "me");
        Assert.Equal(new[] { "battle 1 frame 7: stop", $"battle 1 frame 7: {Shot} at element 2 (10, 10) at once", $"battle 1 frame 7: {Zap}",
                "battle 1 frame 7: stop", $"battle 1 frame 7: {Crew}", "battle 1 frame 7: ditty ship.human.ditty" },
            heard.Take().Select(c => c.ToString()));
        // The battle gone from the player's snapshot: over, once.
        heard.Observe((BattleSnapshot?)null, "me");
        heard.Observe((BattleSnapshot?)null, "me");
        Assert.Equal(new[] { SoundCueKind.BattleOver }, heard.Take().Select(c => c.Kind));
        // Another battle in its place: the first over, the next's frames heard from its first (its own numbers).
        heard.Observe(b, "me");
        heard.Observe(b with { Id = 2, Sounds = new[] { frame with { Frame = 3 } } }, "me");
        var cues = heard.Take();
        Assert.Equal((SoundCueKind.BattleOver, 1), (cues[6].Kind, cues[6].Battle));
        Assert.Equal(new[] { 2 }, cues.Skip(7).Select(c => c.Battle).Distinct());
        Assert.Equal(6, cues.Count(c => c.Battle == 2));
    }

    [Fact]
    public void TheGameOverIsTheEndOfThePlayersBattle()
    {
        // The host's game over notice (a co-op game over leaves the battle in the snapshot, stopped).
        var session = new PlayerSession(WorldBattleTests.Systems.Value, null, "me", 16);
        var b = At(5, default, new BattleSoundFrame(5, new[] { new BattleSoundSnapshot(Shot, 0, 0, 0) }, 0, Array.Empty<int>(), Array.Empty<string>()));
        var me = new ShipSnapshot("me", "Me", false, ShipKind.Escort, 0, 0, 0, 0, 0, 0, 0, 0, 0, false, false, Activity.Battle);
        session.Observe(new WorldSnapshot(1, 2155, 1, 1, new[] { me }, Battles: new[] { b }));
        Assert.Equal(new[] { SoundCueKind.Sound }, session.Heard.Take().Select(c => c.Kind));
        session.ShowBattleNotice(new BattleNotice(BattleNoticeKind.GameOver, Text: BattleNotice.GameOverText(GameLoss.FlagshipLost)));
        Assert.Equal(new[] { SoundCueKind.BattleOver }, session.Heard.Take().Select(c => c.Kind));
        // The battle still in a later snapshot isn't heard again.
        session.Observe(new WorldSnapshot(2, 2155, 1, 1, new[] { me }, Battles: new[] { b with { Camera = b.Camera with { Frame = 6 } } }));
        Assert.Empty(session.Heard.Take());
    }

    [Fact]
    public void ALoadInTheSessionOrTheGamesEndIsTheEndOfThePlayersBattle()
    {
        // Review round 1: the host loading another game mid-battle (a fresh session, PlayerSession.ForLoadedGame),
        // or the game ending to the main menu (Main's EndGame: PlayerSession.HearTheGameEnd).
        var session = new PlayerSession(WorldBattleTests.Systems.Value, null, "me", 16);
        var b = At(5, default, new BattleSoundFrame(5, new[] { new BattleSoundSnapshot(Shot, 0, 0, 0) }, 0, Array.Empty<int>(), Array.Empty<string>()));
        var me = new ShipSnapshot("me", "Me", false, ShipKind.Escort, 0, 0, 0, 0, 0, 0, 0, 0, 0, false, false, Activity.Battle);
        session.Observe(new WorldSnapshot(1, 2155, 1, 1, new[] { me }, Battles: new[] { b }));
        var loaded = session.ForLoadedGame(1);
        // The old battle's sound not yet taken, then its end: in the new session's cues.
        Assert.Equal(new[] { SoundCueKind.Sound, SoundCueKind.BattleOver }, loaded.Heard.Take().Select(c => c.Kind));
        // The loaded game's battle (the same number, its own frames from its first) is heard afresh.
        loaded.Observe(new WorldSnapshot(1, 2155, 1, 1, new[] { me }, Battles: new[] { b }));
        Assert.Equal(new[] { SoundCueKind.Sound }, loaded.Heard.Take().Select(c => c.Kind));
        // The game ending: its battle's end, once.
        loaded.HearTheGameEnd();
        loaded.HearTheGameEnd();
        Assert.Equal(new[] { SoundCueKind.BattleOver }, loaded.Heard.Take().Select(c => c.Kind));
    }

    [Fact]
    public void ALoadInTheSessionHearsTheLoadedGamesLanderAfresh()
    {
        // Review round 2: the player landed in the old game (a sound at frame 100) and in the loaded one, whose
        // frames start again (a sound at frame 50): the loaded game's heard, though its frame is below the old one's.
        var luna = new WorldId(82, 2, 1);
        var me = new ShipSnapshot("me", "Me", false, ShipKind.Escort, 0, 0, 0, 0, 0, 0, 0, 0, 0, false, false,
            Activity.Planetside, luna.Star, null, 0, 0, 0, 0, 0, 0, luna.Planet, luna.Moon);
        var lander = new LanderSnapshot("me", 1, 2, 3, 0, LanderPhase.Ground, 5, LanderFlash.None, true, 6, 0, 0, 0, null, 12);
        WorldSnapshot Landed(long frame, LanderSound sound) => new(frame, 2155, 1, 1, new[] { me }, null, new[]
        {
            new SurfaceSnapshot(luna.Star, luna.Planet, luna.Moon, new[] { lander }, Array.Empty<SurfaceElementSnapshot>(),
                Sounds: new[] { new LanderSoundSnapshot(frame, "me", sound) }),
        });
        var session = new PlayerSession(WorldBattleTests.Systems.Value, null, "me", 16);
        session.Observe(Landed(100, LanderSound.Pickup));
        Assert.Equal("lander frame 100: Pickup", Assert.Single(session.Heard.Take()).ToString());
        var loaded = session.ForLoadedGame(1);
        Assert.Empty(loaded.Heard.Take());   // no battle to end
        loaded.Observe(Landed(50, LanderSound.Full));
        Assert.Equal("lander frame 50: Full", Assert.Single(loaded.Heard.Take()).ToString());
    }

    [Fact]
    public void TheReportsTallyTakesABattlesEndAsTheOrdersStart()
    {
        // Review round 2: a loaded game's battle is numbered 1 again, its frames from the first: after the old one's
        // end its cues aren't out of order. One out of order in the same battle is.
        SoundCue At(int frame, bool atOnce = false) =>
            new(SoundCueKind.Sound, 1, frame, new BattleSoundSnapshot(Shot, frame, 0, 0), atOnce);
        var tally = new SoundCueTally();
        tally.Count(new[] { At(100), At(101, true), new SoundCue(SoundCueKind.Stop, 1, 101), new SoundCue(SoundCueKind.BattleOver, 1, 101) });
        tally.Count(new[] { At(5), new SoundCue(SoundCueKind.Ditty, 1, 6, Ditty: "ship.vux.ditty") });
        Assert.Equal(0, tally.OutOfOrder);
        tally.Count(new[] { At(4) });
        Assert.Equal(1, tally.OutOfOrder);
        Assert.Equal(new Dictionary<string, int> { ["flushed"] = 3, ["at_once"] = 1, ["placed"] = 4, ["Stop"] = 1, ["BattleOver"] = 1, ["Ditty"] = 1 },
            tally.Cues);
        Assert.Equal(new[] { Shot.Bank }, tally.Banks);
        // A game ended: every count none, the order afresh.
        tally.Reset();
        Assert.Equal((0, 0, 0), (tally.Cues.Count, tally.Banks.Count, tally.OutOfOrder));
        tally.Count(new[] { At(3) });
        Assert.Equal(0, tally.OutOfOrder);
    }

    [Fact]
    public void TheFlagshipsDeathIsHeardWithTheEnemysDittyAndEveryStop()
    {
        // WreckTests' game over (the flagship's death with g1 and g2 fighting on, g1 queueing a sound every frame),
        // as g1 hears it through the codec: the Ilwrath's ditty once, as the flagship's explosion ends; in the last
        // frame the pick's stop, the frame's sounds, and the game over's stop; then the game over itself.
        var world = NewWorld(3);
        var wb = Started(world);
        Kill(wb.Battle, Fighter(wb, "host").Starship);
        var g1 = Fighter(wb, "g1").Starship.RaceDesc!;
        var own = g1.Postprocess;
        var hum = new SoundRef("ship.flagship.sounds", 0);
        g1.Postprocess = e =>
        {
            own?.Invoke(e);
            wb.Battle.ProcessSound(hum, e);
        };
        var heard = new HeardSounds();
        var w = new WireWriter();
        for (int i = 0; i < 300 && !world.GameOver; ++i)
        {
            Run(world, 1);
            heard.Observe(Decoded(w, world.Snapshot(), "g1"), "g1");
        }
        Assert.True(world.GameOver);
        heard.Observe((BattleSnapshot?)null, "g1");   // as the game over's notice has it (PlayerSession)
        var cues = heard.Take();
        var ditty = Assert.Single(cues, c => c.Kind == SoundCueKind.Ditty);
        Assert.Equal(wb.Enemy.RaceDesc!.VictoryDitty, ditty.Ditty);
        int last = wb.Battle.Frames;
        Assert.Equal(last - 73, ditty.Frame);   // the pick waits UQM's 72 frames after it, the game over the frame after
        var end = cues.SkipWhile(c => c.Frame < last).ToList();
        Assert.Equal(SoundCueKind.Stop, end[0].Kind);
        Assert.Contains(end, c => c.Kind == SoundCueKind.Sound && c.Sound.Sound == hum);
        Assert.Equal(new[] { SoundCueKind.Stop, SoundCueKind.BattleOver }, end.TakeLast(2).Select(c => c.Kind));
    }

    [Fact]
    public void SoundsRoundTripAndBadOnesAreRefused()
    {
        var r = new Random(4);
        var banks = new[] { SoundRef.BattleBank, "ship.human.sounds", "ship.vux.sounds" };
        BattleSoundFrame AnyFrame(int frame)
        {
            var sounds = Enumerable.Range(0, r.Next(10)).Select(_ => r.Next(3) == 0
                ? new BattleSoundSnapshot(new SoundRef(banks[r.Next(3)], r.Next(6)), 0, 0, 0)
                : new BattleSoundSnapshot(new SoundRef(banks[r.Next(3)], r.Next(6)), r.Next(1, 100000), (short)r.Next(8192), (short)r.Next(7680)))
                .ToArray();
            var stops = Enumerable.Range(0, r.Next(3)).Select(_ => r.Next(sounds.Length + 1)).Order().Distinct().ToArray();
            return new BattleSoundFrame(frame, sounds, r.Next(sounds.Length + 1), stops,
                Enumerable.Range(0, r.Next(2)).Select(_ => "ship.vux.ditty").ToArray());
        }
        var w = new WireWriter();
        for (int i = 0; i < 200; ++i)
        {
            int now = r.Next(10, 100000);
            var frames = Enumerable.Range(0, r.Next(5)).Select(k => now - 3 + k).Where(f => f <= now).Select(AnyFrame).ToArray();
            var b = At(now, Cam, frames) with
            {
                Elements = Enumerable.Range(0, r.Next(20))
                    .Select(k => new BattleElementSnapshot(PrimType.Stamp, 4000, 4000, 0, 0, "s", 0, 0, r.Next(1, 100000))).ToArray(),
            };
            var got = Decoded(w, new WorldSnapshot(1, 2155, 1, 1, Array.Empty<ShipSnapshot>(), Battles: new[] { b }), "me");
            Assert.Equal(b, got);
        }

        // The battle part ends with its sounds, and nothing follows it but the ships' count: a message made by hand.
        var bare = At(50, Cam);
        SnapshotCodec.Encode(w, new WorldSnapshot(1, 2155, 1, 1, Array.Empty<ShipSnapshot>(), Battles: new[] { bare }), null, "me");
        var head = w.Written[..^3].ToArray();   // the banks' count, the frames' count and the ships' count after it
        Assert.Equal(new byte[] { 0, 0, 0 }, w.Written[^3..].ToArray());
        byte[] With(Action<WireWriter> sounds)
        {
            var t = new WireWriter();
            sounds(t);
            t.UInt(0);   // no ships
            return head.Concat(t.Written.ToArray()).ToArray();
        }
        void Frame(WireWriter t, ulong back, int sounds, ulong atOnce, ulong[] stops, ulong bank = 0)
        {
            t.UInt(back);
            t.UInt((ulong)sounds);
            for (int k = 0; k < sounds; ++k)
            {
                t.UInt(bank);
                t.UInt(1);
                t.UInt(0);
            }
            t.UInt(atOnce);
            t.UInt((ulong)stops.Length);
            foreach (ulong s in stops)
                t.UInt(s);
            t.UInt(0);
        }
        void Good(Action<WireWriter> sounds) => Assert.NotNull(SnapshotCodec.Decode(With(sounds)).Battles);
        void Bad(Action<WireWriter> sounds) => Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(With(sounds)));
        void OneBank(WireWriter t)
        {
            t.UInt(1);
            t.String(SoundRef.BattleBank);
        }
        Good(t => { OneBank(t); t.UInt(2); Frame(t, 1, 2, 2, new ulong[] { 0, 2 }); Frame(t, 0, 1, 0, new ulong[] { 1 }); });
        Bad(t => { OneBank(t); t.UInt(1); Frame(t, 51, 1, 0, Array.Empty<ulong>()); });             // before the battle's first frame
        Bad(t => { OneBank(t); t.UInt(2); Frame(t, 0, 1, 0, Array.Empty<ulong>()); Frame(t, 1, 1, 0, Array.Empty<ulong>()); });   // out of order
        Bad(t => { OneBank(t); t.UInt(2); Frame(t, 1, 1, 0, Array.Empty<ulong>()); Frame(t, 1, 1, 0, Array.Empty<ulong>()); });   // twice
        Bad(t => { OneBank(t); t.UInt(1); Frame(t, 0, 2, 3, Array.Empty<ulong>()); });             // more at once than sounds
        Bad(t => { OneBank(t); t.UInt(1); Frame(t, 0, 2, 0, new ulong[] { 3 }); });                // a stop past the sounds
        Bad(t => { OneBank(t); t.UInt(1); Frame(t, 0, 2, 0, new ulong[] { 2, 1 }); });             // past them from the last
        Bad(t => { OneBank(t); t.UInt(1); Frame(t, 0, 1, 0, Array.Empty<ulong>(), bank: 1); });    // no such bank
        Bad(t => { t.UInt(1); t.String(""); t.UInt(0); });                                          // a bank without a name
        Bad(t => { OneBank(t); t.UInt((ulong)SnapshotCodec.MostSoundFrames + 1); });
        // Each count past its bound, though what it counts is all there and good (review round 1).
        const int most = SnapshotCodec.MostFrameSounds;
        void Banks(WireWriter t, int count)
        {
            t.UInt((ulong)count);
            for (int k = 0; k < count; ++k)
                t.String($"bank{k}");
        }
        Good(t => { Banks(t, SnapshotCodec.MostSoundBanks); t.UInt(0); });
        Bad(t => { Banks(t, SnapshotCodec.MostSoundBanks + 1); t.UInt(0); });
        Good(t => { OneBank(t); t.UInt(1); Frame(t, 0, most, 0, Array.Empty<ulong>()); });
        Bad(t => { OneBank(t); t.UInt(1); Frame(t, 0, most + 1, 0, Array.Empty<ulong>()); });
        Good(t => { OneBank(t); t.UInt(1); Frame(t, 0, 0, 0, new ulong[most]); });
        Bad(t => { OneBank(t); t.UInt(1); Frame(t, 0, 0, 0, new ulong[most + 1]); });
        void Ditties(WireWriter t, params string[] ditties)
        {
            OneBank(t);
            t.UInt(1);
            t.UInt(0);   // this frame
            t.UInt(0);   // no sounds
            t.UInt(0);   // none at once
            t.UInt(0);   // no stops
            t.UInt((ulong)ditties.Length);
            foreach (var d in ditties)
                t.String(d);
        }
        Good(t => Ditties(t, Enumerable.Repeat("ship.vux.ditty", most).ToArray()));
        Bad(t => Ditties(t, Enumerable.Repeat("ship.vux.ditty", most + 1).ToArray()));
        Bad(t => Ditties(t, ""));   // a ditty without a name
        void Index(WireWriter t, ulong index)
        {
            OneBank(t);
            t.UInt(1);
            t.UInt(0);
            t.UInt(1);
            t.UInt(0);       // the bank
            t.UInt(index);
            t.UInt(0);       // from the centre
            t.UInt(0);
            t.UInt(0);
            t.UInt(0);
        }
        Good(t => Index(t, ushort.MaxValue));
        Bad(t => Index(t, ushort.MaxValue + 1));
        // An element's number below 0.
        var negative = At(50, Cam) with { Elements = new[] { new BattleElementSnapshot(PrimType.Stamp, 1, 1, 0, 0, "s", 0, 0, -1) } };
        SnapshotCodec.Encode(w, new WorldSnapshot(1, 2155, 1, 1, Array.Empty<ShipSnapshot>(), Battles: new[] { negative }), null, "me");
        Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(w.Written));
    }
}
