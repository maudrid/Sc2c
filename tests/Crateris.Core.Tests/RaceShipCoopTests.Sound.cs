// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Content;

namespace Crateris.Core.Tests;

// Stage 6c item 3's cases the recordings don't reach: the frame's queue
// full, a laser's sound at its start in the world's units, the queue left
// open while two ships fly on (question 35, co-op only) and a pick then
// stopping every sound played before it, and the recorded sounds and ditties being the content's.
public partial class RaceShipCoopTests
{
    [ContentFact]
    public void AFramesQueueHoldsEightSoundsTheRestDropped()
    {
        // UQM's 8 (MAX_SOUNDS; the recordings fill it, and drop sounds
        // past it in crew-floating and yehat-ai): ten queued in a frame,
        // the first eight play, in order, at the element each was queued at.
        var (battle, spathi, _) = Lab("spathi", 30);
        var rd = spathi.RaceDesc!;
        var own = rd.Postprocess;
        rd.Postprocess = e =>
        {
            own?.Invoke(e);
            for (int i = 0; i < 10; ++i)
                battle.ProcessSound(new SoundRef(rd.Sounds!, i), e);
            rd.Postprocess = own;
        };
        battle.Step(_ => BattleInput.None);
        Assert.Equal(8, Battle.MaxSounds);
        Assert.Equal(Enumerable.Range(0, 8).Select(i => $"ship.spathi.sounds {i}"),
            battle.Sounds.Select(s => s.Sound.ToString()));
        Assert.All(battle.Sounds, s =>
        {
            Assert.Same(spathi.Ship, s.Element);
            Assert.Equal((spathi.Ship!.Current.X, spathi.Ship.Current.Y), (s.X, s.Y));
        });

        // And the next frame's queue starts empty.
        battle.Step(_ => BattleInput.None);
        Assert.Empty(battle.Sounds);
    }

    [ContentFact]
    public void ALasersSoundIsAtItsStart()
    {
        // CalcSoundPosition takes a line's first point: the Arilou's laser
        // is heard where it leaves the ship, not at its tip (the
        // recordings check the place UQM's view gives it; this, the
        // world's place a player's own view places it by).
        var (battle, arilou, _) = Lab("arilou", 6);
        var laser = new SoundRef("ship.arilou.sounds", 0);
        for (int frame = 0; frame < 10; ++frame)
        {
            battle.Step(ship => ship == arilou ? BattleInput.Weapon : BattleInput.None);
            if (battle.Sounds.FirstOrDefault(s => s.Sound == laser) is not { Element: { } e } s)
                continue;
            Assert.Equal(PrimType.Line, e.Prim);
            Assert.Equal((e.LineStartX, e.LineStartY), (s.X, s.Y));
            Assert.NotEqual((e.Current.X, e.Current.Y), (s.X, s.Y));
            var camera = battle.Camera;
            Assert.Equal((camera.Display(s.X, camera.OrgX) - 128, camera.Display(s.Y, camera.OrgY) - 120),
                ((int)s.PanX, (int)s.PanY));
            return;
        }
        Assert.Fail("the laser was never heard");
    }

    [ContentTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheQueueStaysOpenWhileTwoShipsFlyOn(bool coop)
    {
        // A dead ship waits out the winner's ditty (72 frames). With one
        // ship a side (UQM's rule, which question 35 keeps then) only the
        // winner flies meanwhile, and nothing queued plays: its gun is
        // silent. With two players and one of them dead, the other player
        // and the enemy fly on, and the gun is heard. The winner's ditty
        // is the battle's, the enemy's included (item 3). Once the dead
        // ship's side picks (new_ship), every sound playing stops, once,
        // the gun's too while the others fly on in co-op (differences.md row 123).
        var players = coop ? new[] { Player(), Player() } : new[] { Player() };
        var enemy = Race("spathi", 1);
        var battle = new Battle(Arena(), new[] { new[] { players[0] }, new[] { enemy } }, 77, maxElements: 300);
        if (coop)
            Assert.True(battle.Join(players[1]));
        WarpIn(battle);
        Clear(battle);
        int cx = battle.Size.Width / 2, cy = battle.Size.Height / 2;
        Put(battle, players[0].Ship!, cx, cy);
        Face(players[0], 0);   // north, away from the others
        Put(battle, enemy.Ship!, cx + 3000, cy);
        if (coop)
            Put(battle, players[1].Ship!, cx - 3000, cy);

        // The dead: with one a side the enemy (the player wins), else the
        // second player (the enemy wins).
        var dead = coop ? players[1].Ship! : enemy.Ship!;
        string winnersDitty = coop ? "ship.spathi.ditty" : "ship.flagship.ditty";
        if (!battle.DeltaCrew(dead, (short)-dead.CrewLevel))
            dead.LifeSpan = 0;   // as a ship killed dies (DeltaCrew's callers)
        var gun = new SoundRef("ship.flagship.sounds", 0);
        int dittyFrame = -1, heard = 0, heardBefore = 0, stopFrame = -1;
        for (int frame = 0; frame < 120 && battle.InBattle; ++frame)
        {
            players[0].RaceDesc!.EnergyLevel = players[0].RaceDesc!.MaxEnergy;
            battle.Step(ship => ship == players[0] ? BattleInput.Weapon : BattleInput.None);
            if (dittyFrame < 0)
                heardBefore += battle.Sounds.Count(s => s.Sound == gun);
            if (battle.SoundStops.Count > 0)
            {
                Assert.Equal(-1, stopFrame);
                // The pick's before the frame's queue plays; with one ship a
                // side it ends the battle, which stops them all after the
                // frame's sounds (once, if none played).
                var want = new List<int> { 0 };
                if (!battle.InBattle && battle.Sounds.Count > 0)
                    want.Add(battle.Sounds.Count);
                Assert.Equal(want, battle.SoundStops);
                Assert.Equal(coop, battle.InBattle);
                stopFrame = frame;
            }
            if (battle.Ditties.Count > 0)
            {
                Assert.Equal(-1, dittyFrame);
                Assert.Equal(new[] { winnersDitty }, battle.Ditties);
                dittyFrame = frame;
            }
            else if (dittyFrame >= 0 && frame < dittyFrame + 72)
            {
                // The dead ship waiting: no ship's sound but the gun's.
                Assert.All(battle.Sounds, s => Assert.Equal(gun, s.Sound));
                heard += battle.Sounds.Count;
            }
        }
        Assert.True(dittyFrame >= 0, "the winner's ditty played");
        Assert.True(stopFrame >= dittyFrame + 72, $"the pick stopped the sounds (frame {stopFrame}, the ditty's {dittyFrame})");
        Assert.True(heardBefore > 0, "the gun is heard as the dead ship blows up");
        if (coop)
            Assert.True(heard > 0, "the gun is heard while the dead ship waits");
        else
            Assert.Equal(0, heard);
    }

    [ContentFact]
    public void APickStopsTheSoundsPlayedBeforeItInItsFrame()
    {
        // The stop counts the frame's sounds played before it: a sound
        // played at once just before new_ship (as a ship's explosion ahead
        // of the dead ship in the list would be) stops with the others;
        // the frame's queue, played after, doesn't. Two players and the
        // enemy, the second player dead; the others fly on.
        var players = new[] { Player(), Player() };
        var enemy = Race("spathi", 1);
        var battle = new Battle(Arena(), new[] { new[] { players[0] }, new[] { enemy } }, 77, maxElements: 300);
        Assert.True(battle.Join(players[1]));
        WarpIn(battle);
        Clear(battle);
        int cx = battle.Size.Width / 2, cy = battle.Size.Height / 2;
        Put(battle, players[0].Ship!, cx, cy);
        Put(battle, enemy.Ship!, cx + 3000, cy);
        Put(battle, players[1].Ship!, cx - 3000, cy);
        var dead = players[1].Ship!;
        if (!battle.DeltaCrew(dead, (short)-dead.CrewLevel))
            dead.LifeSpan = 0;
        var boom = new SoundRef("sounds.battle", (int)BattleSoundEffect.ShipExplodes);
        var gun = new SoundRef("ship.flagship.sounds", 0);
        bool wrapped = false;
        for (int frame = 0; frame < 200; ++frame)
        {
            players[0].RaceDesc!.EnergyLevel = players[0].RaceDesc!.MaxEnergy;
            battle.Step(ship => ship == players[0] ? BattleInput.Weapon : BattleInput.None);
            if (battle.SoundStops.Count > 0)
            {
                Assert.True(wrapped);
                Assert.True(battle.InBattle);
                int n = Assert.Single(battle.SoundStops);
                Assert.Equal(1, battle.Sounds.Count(s => s.Sound == boom && s.Element == dead));
                Assert.Equal(battle.Sounds.ToList().FindIndex(s => s.Sound == boom && s.Element == dead) + 1, n);
                Assert.True(n >= 1);
                // The sound queued just after the pick plays after the stop, with the frame's queue.
                Assert.Equal(n, battle.SoundsPlayedAtOnce);
                Assert.Contains(battle.Sounds.Skip(n), s => s.Sound == gun && s.Element == players[0].Ship);
                return;
            }
            if (!wrapped && dead.DeathFunc is { } pick && pick.Method.Name == "NewShip")
            {
                dead.DeathFunc = e =>
                {
                    battle.PlaySound(boom, e);
                    pick(e);
                    battle.ProcessSound(gun, players[0].Ship);
                };
                wrapped = true;
            }
        }
        Assert.Fail("the second player's side never picked");
    }

    [ContentFact]
    public void ABattleEndedBetweenFramesStopsItsSounds()
    {
        // A side's last ship leaving between frames (a disconnect: Leave)
        // ends the battle there and then, which stops every sound at once,
        // after the last frame's (the recordings end theirs within a frame).
        var (battle, spathi, _) = Lab("spathi", 30);
        battle.Step(ship => ship == spathi ? BattleInput.Weapon : BattleInput.None);
        Assert.NotEmpty(battle.Sounds);
        Assert.Empty(battle.SoundStops);
        battle.Leave(spathi);
        Assert.False(battle.InBattle);
        Assert.Equal(new[] { battle.Sounds.Count }, battle.SoundStops);
    }

    [ContentFact]
    public void TheRecordedSoundsAndDittiesAreTheContents()
    {
        // Every sound UQM's battles played is of a bank the content has,
        // and within it but for the Melnorme's third and fourth, of a bank
        // of two (UQM takes the index round the bank's count, playing its
        // first and second: SoundRef); every ditty is a MUSICRES of the content.
        using var package = ContentPackage.Open(TestContent.Package);
        var banks = new Dictionary<string, int>();
        var wrapped = new SortedSet<string>();
        int sounds = 0, ditties = 0;
        foreach (string file in new[] { "battle", "battle-ships", "battle-ai", "battle-races-1", "battle-races-2",
                     "battle-races-3", "battle-samatra", "battle-melee" })
        {
            foreach (var b in Golden.Load(file).GetProperty("battles").EnumerateArray())
            {
                foreach (var s in b.GetProperty("sounds").EnumerateArray())
                {
                    string bank = s[1].GetString()!;
                    if (!banks.TryGetValue(bank, out int count))
                        banks[bank] = count = SoundData.SoundBank(package, bank)?.Count ?? 0;
                    int index = s[2].GetInt32();
                    Assert.True(count > 0, $"{bank}: no sounds");
                    if (index >= count)
                        wrapped.Add($"{bank} {index} of {count}");
                    Assert.InRange(index, 0, bank == "ship.melnorme.sounds" ? 3 : count - 1);
                    ++sounds;
                }
                foreach (var d in b.GetProperty("ditties").EnumerateArray())
                {
                    Assert.Equal("MUSICRES", package.Resource(d[1].GetString()!).Type);
                    ++ditties;
                }
            }
        }
        Assert.True(sounds > 10000 && ditties > 50, $"{sounds} sounds, {ditties} ditties");
        // Both recorded: the release in the Melnorme's battles, the level
        // in melnorme-charge (melnorme.c:193).
        Assert.Equal(new[] { "ship.melnorme.sounds 2 of 2", "ship.melnorme.sounds 3 of 2" }, wrapped);
    }
}
