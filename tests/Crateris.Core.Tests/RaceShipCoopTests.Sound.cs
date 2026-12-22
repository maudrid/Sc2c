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
// full, the queue left open while two ships fly on (question 35, co-op
// only), and the recorded sounds and ditties being the content's.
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
        // is the battle's, the enemy's included (item 3).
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
        int dittyFrame = -1, heard = 0, heardBefore = 0;
        for (int frame = 0; frame < 120 && battle.InBattle; ++frame)
        {
            players[0].RaceDesc!.EnergyLevel = players[0].RaceDesc!.MaxEnergy;
            battle.Step(ship => ship == players[0] ? BattleInput.Weapon : BattleInput.None);
            if (dittyFrame < 0)
                heardBefore += battle.Sounds.Count(s => s.Sound == gun);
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
        Assert.True(heardBefore > 0, "the gun is heard as the dead ship blows up");
        if (coop)
            Assert.True(heard > 0, "the gun is heard while the dead ship waits");
        else
            Assert.Equal(0, heard);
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
                     "battle-races-3", "battle-samatra" })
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
        Assert.Equal(new[] { "ship.melnorme.sounds 3 of 2" }, wrapped);
    }
}
