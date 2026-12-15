// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/devices.c:
// SUN_EFFICIENCY_DEVICE, UseCaster; src/uqm/planets/generate/genchmmr.c:
// GenerateChmmr_generateOrbital; src/uqm/comm/chmmr/chmmrc.c: the
// "proceed" branch's move; src/uqm/starcon.c's main loop after it;
// src/uqm/starbase.c: VisitStarBase, DoTimePassage, InstallBombAtEarth;
// src/uqm/planets/generate/gensol.c: GenerateSol_reinitNpcs), Copyright
// Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM
// contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Story;

namespace Crateris.Core.World;

/// <summary>
/// The Chmmr (the stage 3c plan's item 11, its question 9): the ways to
/// them (a broadcaster's shielded talk in orbit of their world, the Sun
/// Device that frees them, their world once freed: <see cref="TalkWorlds"/>),
/// and the bomb ship. The Chmmr's "proceed" rebuilds the answering ship,
/// and only the host's flagship answers ready (their readiness reads the
/// host answering, <see cref="Comm.Talk.HostAnswering"/>); once the talk
/// has set CHMMR_BOMB_STATE 2 the host's flagship is taken to Earth's
/// starbase, whose visit passes the 14 days as everyone's story pause and
/// whose commander's talk installs the bomb (CHMMR_BOMB_STATE 3), or without
/// the starbase to Earth itself, the 14 days a story pause after which the
/// bomb is installed (InstallBombAtEarth). After the bomb, Sol's groups are
/// gone as the game comes back there (GenerateSol_reinitNpcs).
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>Earth's place in Sol (EARTH_INDEX: the third planet).</summary>
    internal const int EarthPlanet = 2;

    /// <summary>Earth's starbase among its moons (GenerateSol_generateMoons: the first).</summary>
    internal const int StarbaseMoon = 0;

    // ---- the devices at the Chmmr's world

    /// <summary>
    /// A device's talk with the Chmmr in orbit of their world before they're
    /// freed (stage 3c item 11): a broadcaster's shielded talk (UseCaster's
    /// fake load with GLOBAL_FLAGS_AND_DATA bit 7: a meeting with no group
    /// and no ships, the ship in orbit through it, as the Ilwrath's), or the
    /// Sun Device freeing them (CHMMR_EMERGING set, then RaceCommunication
    /// with their one ship, which comm.c empties after the talk with no
    /// battle: a meeting with no group and no ships, the ship out of orbit
    /// by their world, as UQM's comes back with the orbit not saved). Each
    /// under the Chmmr's lock, the system's groups put aside for it (PutGroupInfo
    /// GROUP_SAVE_IP, ReinitQueue) and none standing down. Used (the
    /// broadcaster's) or <see cref="DeviceOutcome.ChmmrFreed"/> once begun,
    /// its writes made; Talking (nothing written or begun, the user told
    /// who holds it) while another player talks to the Chmmr; Failed
    /// (nothing written or begun) without the content's talk.
    /// </summary>
    private DeviceOutcome MeetChmmrByDevice(Player player, Dictionary<string, int> writes, bool emerging)
    {
        var rules = Story!.Rules;
        int race = rules.RaceIndex("CHMMR_SHIP");
        var ship = player.Ship;
        if (!HasTalk(race) || ConversationOf(race) is not { } conversation || ship.SystemStar is not int star
            || ship.OrbitedWorld is not { } world)
            return DeviceOutcome.Failed;
        // Freed already (another player's Sun Device, before this ship's flight followed the story out of orbit:
        // GameWorld.FollowSystemStory): UQM's ship is never in that orbit once they're unleashed (their talk
        // starts instead), so they aren't freed again: a plain flash, nothing written (review round 1).
        if (emerging && Story.Get("CHMMR_UNLEASHED") != 0)
            return DeviceOutcome.Flash;
        if (!DialogueLocks!.TryTake(conversation, player.Id, out _))
        {
            TellWhoIsTalking(player, conversation, race);
            return DeviceOutcome.Talking;
        }
        foreach (var (field, value) in writes)
            if (field != "GLOBAL_FLAGS_AND_DATA")
                Story.Set(field, value);   // CHMMR_EMERGING
        if (SystemGroups is { } sg && sg.Systems.TryGetValue(star, out var d))
            sg.StartWorldMeeting(d, -1);
        if (emerging)
            ship.Ip!.ReturnFromOrbit();   // the orbit menu left with START_ENCOUNTER, its place not saved
        var m = new Meeting(player, race, rules.Races[race], Array.Empty<EnemyFleetShip>(), NextRound())
        {
            Id = ++_meetingIds,
            Star = star,
            World = (world.Planet, world.Moon),
            Conversation = conversation,
            CasterFlags = emerging ? 0 : writes["GLOBAL_FLAGS_AND_DATA"],
            SunDevice = emerging,
        };
        ship.Meeting = m;
        _newMeetings.Add(m);
        TellMeetingBegun(m);
        BeginTalk(m);
        return emerging ? DeviceOutcome.ChmmrFreed : DeviceOutcome.Used;
    }

    // ---- the bomb ship

    /// <summary>
    /// A Chmmr's talk is over (TalkOver) having set CHMMR_BOMB_STATE 2 on the
    /// host's ship (the only one their readiness lets proceed): the rebuilt
    /// ship keeps no more crew, fuel or minerals than it now holds. With the
    /// starbase chmmrc.c leaves it none past the reserve's fuel; without it
    /// a set-up of more than six modules loses its first ones to the bomb's
    /// ten, and what their crew pods, fuel tanks and storage bays held is
    /// left behind (UQM's keeps it, its gauges past full, which the port's
    /// ship and save don't take: reading (ch)). The minerals go commonest
    /// first.
    /// </summary>
    private void FitBombShip(Meeting m)
    {
        if (m.RaceId != "CHMMR_SHIP" || Story?.Get("CHMMR_BOMB_STATE") != 2 || !m.Player.IsHost)
            return;
        FitToHold(m.Player.Ship);
    }

    // A rebuilt ship's crew, fuel and minerals cut to what it holds, the commonest minerals first.
    private static void FitToHold(PlayerShip ship)
    {
        var hold = ship.Hold;
        if (hold.Crew > hold.CrewCapacity)
            hold.SetCrew(hold.CrewCapacity);
        if (ship.Flight.Fuel > ship.Flight.FuelCapacity)
            ship.Flight.Fuel = ship.Flight.FuelCapacity;
        int over = hold.Minerals.Sum() - hold.StorageCapacity;
        for (int i = 0; i < ShipHold.Categories && over > 0; ++i)
        {
            int cut = Math.Min(over, hold.Minerals[i]);
            hold.SetMineral(i, hold.Minerals[i] - cut);
            over -= cut;
        }
    }

    /// <summary>
    /// The bomb ship taken to Earth (chmmrc.c's "proceed", then starcon.c's
    /// loop: VisitStarBase, or InstallBombAtEarth with no starbase), each
    /// frame while CHMMR_BOMB_STATE is 2 (set by the Chmmr's talk, or by a
    /// save that was made before the bomb was installed), the game not
    /// paused for the story or lost. The first such frame the host's
    /// flagship is free (in the world, not a wreck, in no meeting, visit,
    /// battle or entry, its lander aboard) it's moved at once, as UQM's
    /// "proceed" moves it: by the starbase in Earth's inner system, or by
    /// Earth without the starbase; from then it's in the Chmmr's hands
    /// (<see cref="BombShipHeld"/>: no keys, no group meets it, no device,
    /// no gift to or from it)
    /// until its 14 days begin: with the starbase its visit, once no other
    /// opening goes on and nobody else talks to the commander (whose
    /// opening passes the 14 days, everyone's story pause, and has the
    /// commander install the bomb, starbas.c: CHMMR_BOMB_STATE 3); without
    /// it at once, a story pause with no talk, the bomb installed as it ends
    /// (<see cref="AfterBombInstalled"/>). A guest touching the starbase
    /// meanwhile docks at no opening (VisitStarbase). Review round 1: the
    /// ship was left to fly, meet and fight while its visit waited.
    /// </summary>
    private void StepBomb()
    {
        if (Story is not { } story || story.Get("CHMMR_BOMB_STATE") != 2)
        {
            _bombHeld = false;
            return;
        }
        if (GameOver || GameLost || StoryPaused || Systems is null
            || _players.FirstOrDefault(p => p.IsHost) is not { InWorld: true } host || !BombShipFree(host.Ship))
            return;
        bool starbase = story.Get("STARBASE_AVAILABLE") != 0;
        if (!_bombHeld)
        {
            MoveBombShip(host, starbase ? StarbaseMoon : null);
            _bombHeld = true;
            _bombNews.Add((Frame, starbase ? BombNews.AtStarbase : BombNews.AtEarth));
        }
        if (starbase)
        {
            if (TalkLibrary is null || Visit is not null
                || DialogueLocks?.Holder("COMMANDER_CONVERSATION") is { } holder && holder != host.Id)
                return;   // held by the starbase until it can begin
            VisitStarbase(host);
            if (host.Ship.Visit is not null)
                _bombHeld = false;
            return;
        }
        if (StartStoryPause(host, "the Chmmr install the bomb", StarbaseVisit.LostDays, then: _ => InstallBombAtEarth()) is not null)
            _bombHeld = false;
    }

    // The bomb ship moved and waiting for its 14 days (StepBomb): the Chmmr's, not its player's.
    private bool _bombHeld;

    /// <summary>
    /// Whether a player's ship is the bomb ship moved to Earth and waiting
    /// for its 14 days to begin (<see cref="StepBomb"/>): its player's keys
    /// are dropped, no group meets it, no device is used aboard (review
    /// round 1) and nothing is given to or from it (<see cref="Give"/>,
    /// review round 2), as UQM has no such time.
    /// </summary>
    internal bool BombShipHeld(Player player) =>
        _bombHeld && player.IsHost && Story?.Get("CHMMR_BOMB_STATE") == 2 && player.Ship.Visit is null;

    // A ship the Chmmr can take to Earth now.
    private static bool BombShipFree(PlayerShip ship) =>
        !ship.Destroyed && ship is { Meeting: null, Visit: null, Battle: null, Entry: null, Lander: null, Hold.LanderOut: null };

    // chmmrc.c's move: the ship in Sol (log_x, log_y), in Earth's inner system (ip_planet, ip_location), on the
    // starbase or on Earth (ShipStamp), out of orbit and at rest, as a ship back from orbit there is (so it doesn't
    // fall straight back in). Wherever it was: hyperspace, QuasiSpace, another system.
    private void MoveBombShip(Player player, int? moon)
    {
        var ship = player.Ship;
        int sol = Systems!.Map.Stars.Single(s => s.Special == "SOL_DEFINED").Number;
        EndSpin(player);
        ship.Entry = null;
        ship.InputHeldUntil = -1;
        _inputs[player.Id].Clear();
        if (ship.SystemStar != sol)
        {
            ship.Ip = null;
            EnterSystem(ship, Systems.Map.Stars[sol]);
        }
        if (ship.Ip!.Orbit is not null)
            LeaveOrbit(ship);
        ship.Ip.PlaceInOrbit(EarthPlanet, moon);
        ship.Ip.ReturnFromOrbit();
        ship.Ip.Stop();
        ship.Flight.Stop();
        // UQM's move is a reentry (ShipFacing 1), keeping the autopilot, but its ship comes from orbit, where it has
        // none; the port's comes from anywhere, and doesn't fly off from Earth on one (stage 6b item 1).
        ship.Flight.ClearAutopilot();
        ship.Discovery = null;
        SyncSystemPlayers();   // the system's draw made, the ship just come in
    }

    /// <summary>
    /// --start-bomb-ship (testing, the endgame plan's item 2): the host's
    /// flagship made the bomb ship at once, where it is, as the Chmmr's
    /// "proceed" rebuilds it without the starbase (chmmrc.c's 'Beating Game
    /// Differently' mode, whatever STARBASE_AVAILABLE says, so it keeps its
    /// crew to fight: ChmmrScript.Rebuild, the modules compressed to the
    /// back, the bomb's ten in front, a thruster in every drive slot and
    /// jets in every jet slot), its crew, fuel and minerals cut to what it
    /// then holds (FitBombShip's), its landers gone, 1,000,000 RU aboard
    /// and the Utwig bomb taken; with the Chmmr allied, their counters reset
    /// and the lander off sale (0); then the bomb installed as
    /// InstallBombAtEarth's end installs it (CHMMR_BOMB_STATE 3, Sol's
    /// groups gone), no days passing. Needs the story, and the host's ship
    /// free as the Chmmr's move needs it (no wreck, in no meeting, visit,
    /// battle or entry, its lander aboard): else an InvalidOperationException.
    /// </summary>
    public string MakeBombShip()
    {
        if (Story is not { } story)
            throw new InvalidOperationException("the bomb ship needs the content's story");
        var host = Host;
        var ship = host.Ship;
        if (!BombShipFree(ship))
            throw new InvalidOperationException("the host's ship is a wreck, or in a meeting, visit, battle or entry, or its lander is out");
        var m = ship.Modules;
        var drives = m.DriveSlots.ToArray();
        var jets = m.JetSlots.ToArray();
        var modules = m.ModuleSlots.ToArray();
        Comm.Scripts.ChmmrScript.Rebuild(drives, jets, modules, starbase: false);
        for (int i = 0; i < drives.Length; ++i)
            m.SetDrive(i, drives[i]);
        for (int i = 0; i < jets.Length; ++i)
            m.SetJet(i, jets[i]);
        for (int i = 0; i < modules.Length; ++i)
            m.SetModule(i, modules[i]);
        ship.Refit();
        FitToHold(ship);
        var hold = ship.Hold;
        hold.SetLanders(0);
        hold.ResourceUnits = 1_000_000;
        PlayerTalkShip.SetDeviceOf(this, host, "UTWIG_BOMB_ON_SHIP", 0);
        story.SetRaceAllied("CHMMR_SHIP", true);
        story.Set("CHMMR_HOME_VISITS", 0);
        story.Set("CHMMR_STACK", 0);
        story.SetModuleCost(ShipModules.Names[ShipModules.PlanetLander], 0);
        story.Set("CHMMR_BOMB_STATE", 3);
        AfterBombInstalled();
        return "The host's flagship is the bomb ship (the Chmmr's rebuild, the bomb installed)";
    }

    // InstallBombAtEarth's end, the 14 days passed: the bomb installed (CHMMR_BOMB_STATE 3).
    private void InstallBombAtEarth()
    {
        Story!.Set("CHMMR_BOMB_STATE", 3);
        AfterBombInstalled();
    }

    /// <summary>
    /// The bomb installed (CHMMR_BOMB_STATE 3: InstallBombAtEarth's end, or
    /// the starbase's commander's talk after the 14 days, starbas.c's
    /// post-encounter): as UQM's game comes back into Sol (a fake load:
    /// reinitNpcs), its groups are gone (GenerateSol_reinitNpcs); a group
    /// in a meeting goes as its meeting ends (SystemGroups.EndMeeting).
    /// </summary>
    internal void AfterBombInstalled()
    {
        _bombNews.Add((Frame, BombNews.Installed));
        if (SystemGroups is { } sg && Systems is not null
            && sg.Systems.TryGetValue(Systems.Map.Stars.Single(s => s.Special == "SOL_DEFINED").Number, out var d))
            sg.ClearAfterBomb(d);
    }

    /// <summary>What happened to the bomb ship, for the host's log.</summary>
    internal enum BombNews
    {
        /// <summary>The host's flagship taken to Earth's starbase, its visit begun.</summary>
        AtStarbase,

        /// <summary>The host's flagship taken to Earth (no starbase), the 14 days begun.</summary>
        AtEarth,

        /// <summary>The bomb installed (CHMMR_BOMB_STATE 3).</summary>
        Installed,
    }

    private readonly List<(long Frame, BombNews News)> _bombNews = new();

    /// <summary>The bomb ship's news since last asked (the host's log and tests).</summary>
    internal IReadOnlyList<(long Frame, BombNews News)> TakeBombNews()
    {
        var news = _bombNews.ToList();
        _bombNews.Clear();
        return news;
    }
}
