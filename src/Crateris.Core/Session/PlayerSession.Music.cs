// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Globalization;
using Crateris.Core.Audio;
using Crateris.Core.Starbase;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>What the player's screen is for the music (stage 6c item 5).</summary>
public sealed partial class PlayerSession
{
    /// <summary>
    /// The player's screen as the music sees it (<see cref="MusicDirector.Show"/>;
    /// the stage 6 plan's rules 14 and 15: their own screen, from what the
    /// client knows): the hyperspace's or QuasiSpace's, a system's (by its
    /// star), orbit's and the surface's (by the world, its type), the
    /// starbase's menu, outfitting or shipyard, a talk shown (its song and
    /// script; <paramref name="speaking"/> whether its lines play, the
    /// presentation's to say; whether they're over as its view says (or it
    /// has none the screen makes pages of: then it never plays them); whether it's at
    /// its closing lines), a
    /// meeting's encounter screen (the red alert due at its choice), the
    /// battle the player is in; the intro's and the ending's slides (the
    /// credits once the ending's client has gone on to them,
    /// <paramref name="credits"/>); silence on the battle-won screen, the
    /// captain's log (UQM's screen stays black: ZapToUrquanEncounter plays
    /// nothing) and the game lost. <paramref name="saveScreen"/>: the
    /// host's save screen is up over it.
    /// </summary>
    public MusicScene MusicScene(bool speaking = false, bool saveScreen = false, bool credits = false)
    {
        var scene = SceneOf(Screen, speaking, credits);
        return saveScreen ? scene with { SaveScreen = true } : scene;
    }

    /// <summary>
    /// Whether the client holds its encounter screen for the red alert
    /// (stage 6c item 6, rule 18: <see cref="MusicDirector.HoldsEncounter"/>,
    /// as encount.c's InitEncounter waits for the sting before it draws the
    /// screen or takes a choice): the screen's keys are not taken
    /// meanwhile. The client sets it each frame; the host doesn't wait.
    /// </summary>
    public bool EncounterHeld { get; set; }

    private MusicScene SceneOf(PlayerScreen screen, bool speaking, bool credits)
    {
        var me = Me;
        switch (screen)
        {
            case PlayerScreen.GameOver:
                return Won ? new MusicScene(credits ? MusicPlace.Credits : MusicPlace.Slides) : Audio.MusicScene.Silence;
            case PlayerScreen.Intro:
                return new MusicScene(MusicPlace.Slides);
            case PlayerScreen.Comm when ShownTalk is { } talk:
                return new MusicScene(MusicPlace.Comm, $"{talk.Script}\u0001{Meeting?.Id}", Song: talk.Song,
                    Speaking: speaking, Closing: AtClosingLines || talk.Step == VisitStep.StoryClosing, LinesOver: LinesOverIn(talk));
            case PlayerScreen.Encounter when Meeting is { } meeting:
                return new MusicScene(MusicPlace.Encounter, meeting.Id.ToString(CultureInfo.InvariantCulture),
                    Alert: meeting.Step == MeetingStep.Encounter);
            case PlayerScreen.Battle when Battle is { } battle:
                return new MusicScene(MusicPlace.Battle, MusicDirector.BattleKey(battle.Id));
            case PlayerScreen.Hyperspace when me is not null:
                return new MusicScene(me.InQuasiSpace ? MusicPlace.QuasiSpace : MusicPlace.Hyperspace);
            case PlayerScreen.Starbase when Starbase is { } starbase:
                return new MusicScene(starbase.Screen switch
                {
                    StarbaseScreen.Outfit => MusicPlace.Outfit,
                    StarbaseScreen.Shipyard => MusicPlace.Shipyard,
                    _ => MusicPlace.Starbase,
                });
            case PlayerScreen.Orbit or PlayerScreen.Planetside
                    when me is { SystemStar: int star, OrbitPlanet: int planet } && OrbitWorldType(star, planet, me.OrbitMoon) is int type:
                return new MusicScene(MusicPlace.Orbit, $"{star}:{planet}:{me.OrbitMoon}", PlanetType: type);
            case PlayerScreen.System when me?.SystemStar is int star:
                return new MusicScene(MusicPlace.System, star.ToString(CultureInfo.InvariantCulture));
            default:
                return Audio.MusicScene.Silence;
        }
    }

    // Whether the talk's lines are over as its view says (or it has none the screen makes pages of): the communication screen's following of
    // the paging so far (CommScreen.Page: the lines play as it's shown, a skip or the summary ends them, a page
    // back or the last again plays them), so a screen first shown with them over never plays them.
    internal static bool LinesOverIn(Comm.TalkView talk)
    {
        if (!talk.Lines.Any(HasPages))
            return true;   // nothing the screen plays: no pages to go back to either
        bool playing = true;
        foreach (var page in talk.PagingSoFar)
            playing = page switch
            {
                Comm.TalkPage.Skip or Comm.TalkPage.Summary => false,
                Comm.TalkPage.Back or Comm.TalkPage.Last => true,
                _ => playing,
            };
        return !playing;
    }

    // Whether the communication screen makes pages of a line (CommText.SplitPages: none for an empty line or one that
    // starts with a NUL, whose loop stops there; a page, perhaps blank, for anything else).
    internal static bool HasPages(string line) => line.Length > 0 && line[0] != '\0';

    // The orbited world's type (its data_index, the shield bit and all) as the story has the system, or null if
    // there's no such world.
    private int? OrbitWorldType(int star, int planet, int? moon)
    {
        var systems = SystemsNow;
        if (!systems.HasWorld(star, planet, moon))
            return null;
        var system = systems[star];
        return moon is int m ? system.Moons(planet)[m].DataIndex : system.Planets[planet].DataIndex;
    }
}
