/*
 * Attack on Crateris: record UQM's own battle engine, frame by frame
 * (docs/plans/stage-4.md, item 2).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * Built by tools/extract/golden_uqm.py against the UQM 0.8.0 source. It
 * includes battle.c and runs its Battle as an encounter does (IN_ENCOUNTER):
 * TFB_SeedRandom from the clock (here, the scenario's seed), InitShips
 * (init.c: InitSpace, InitDisplayList, InitGalaxy's stars, five
 * asteroids, the planet), the ships picked and spawned (ship.c), then
 * DoBattle's frames: ProcessInput, RedrawQueue (process.c: PreProcessQueue,
 * ProcessCollisions, PostProcessQueue, CalcView), until the battle ends or
 * the scenario's frames run out. Linked with UQM's real process.c,
 * collide.c, gravity.c, misc.c, weapon.c, ship.c, tactrans.c, init.c,
 * status.c and shipstat.c (crew and energy as DeltaCrew and DeltaEnergy
 * keep them; their drawing is stubbed), displist.c, velocity.c, trans.c,
 * pixmap.c (frame indexing), intersec.c and boxint.c (DrawablesIntersect),
 * and the AI's intel.c and cyborg.c (item 4's traces). galaxy.c and random.c are included here: MoveGalaxy is wrapped to read
 * the camera's scroll (CalcView passes it on), TFB_Random to note where
 * each number is drawn (the caller's address; golden_uqm.py names the
 * function from the program's symbols). sounds.c is linked too, with
 * positional sound on (optStereoSFX, so RemoveElement lets go of a
 * removed element's queued sounds); what it plays is recorded here
 * (PlaySoundEffect), and the victory ditties (PlayMusic), the rest of
 * sound and music stubbed. The status panel's and the screen's drawing
 * are stubbed (battle_stubs.c); the clock is the seed.
 *
 * A ship is a test ship (load_ship): a RACE_DESC with UQM's stock
 * ship_preprocess and ship_postprocess (no preprocess_func or
 * postprocess_func of their own) and plain weapons made with weapon.c's
 * initialize_missile and initialize_laser, flying the flagship's or the
 * Ilwrath's sheets (item 2's traces); or one of the game's own ships
 * (item 3's): the flagship, UQM's sis_ship.c (init_sis building it from
 * GLOBAL_SIS's slots and crew, as in an encounter), or the Ilwrath,
 * ilwrath.c (init_ilwrath), with the sheets their RACE_DESCs name; or
 * (stage 4b's) any race ship, its own ships/RACE/RACE.c (init_spathi and
 * the rest), with the sheets its RACE_DESC names as load_ship loads them
 * (load_animation's sizes; its icons and captain's window where the
 * sheets file has them). Each side is flown by scripted keys or by UQM's
 * own AI (item 4's).
 *
 * Usage: battle SHEETS MASKS [SOUNDS]. SHEETS lists the sheets, a line each:
 * "number resource frames"; MASKS is a folder of NUMBER.INDEX.mask files
 * (golden_uqm.py's write_masks) for the sheets collisions test (the big
 * size). Sheets without masks are only counted (the medium and small
 * sizes the zoom draws: their frames count in SetAbsFrameIndex). SOUNDS
 * is the Pkunk's sounds' count (GetSoundCount: pkunk_postprocess draws
 * insults until one differs from the last), needed only for a Pkunk.
 *
 * Input on stdin, one battle per line:
 *   name seed scale runaway planet0 planet1 planet2
 *   ship0 ship1 fleet0 fleet1  nsteps (frames keys0 keys1)...
 *   nevents (frame side target crew)...  control0 control1 earth recruited
 *   mask0 unless0 mask1 unless1 last
 * seed is TFB_SeedRandom's; scale 0 the step zoom (TFB_SCALE_STEP), 1 the
 * smooth (TFB_SCALE_TRILINEAR, UQM's default); runaway 1 sets
 * STARBASE_AVAILABLE, so side 0 can retreat (BATTLE_ESCAPE); planet0..2
 * the planet's sheets (planet[], load_gravity_well's). A ship is its
 * kind, then what that kind takes: 0 a test ship,
 *   hull0 hull1 hull2 weap0 weap1 weap2 crew max_crew energy max_energy
 *   ship_flags max_thrust thrust_increment energy_regeneration
 *   weapon_energy_cost special_energy_cost energy_wait turn_wait
 *   thrust_wait weapon_wait special_wait ship_mass
 *   weapons life speed hits damage offset track_wait laser_range
 *   weapon_range maneuverability sounds ditty
 * its sheets (ship_data.ship and .weapon), its SHIP_INFO and
 * CHARACTERISTIC_STUFF, and its weapons (init_weapon_func): 1 a missile
 * ahead (initialize_missile from its weapon sheet, at the ship's facing),
 * 2 a homing missile ahead (the same, turning towards its target with
 * TrackShip every track_wait + 1 frames), 4 a laser ahead (initialize_laser,
 * laser_range pixels), 8 six missiles round the ship (instead of the
 * others); life, speed, hits, damage and offset are the missiles'
 * MISSILE_BLOCK's (offset also the laser's pixoffs); weapon_range and
 * maneuverability are its cyborg_control's (WeaponRange,
 * ManeuverabilityIndex), with UQM's stock ship_intelligence as its
 * intelligence_func, for the AI to fly it; sounds and ditty its
 * ship_sounds_rsc and victory_ditty_rsc (the ship's whose sheets it
 * flies); 1 the flagship (side
 * 0 only), "crew bomb drive0..10 jet0..7 module0..15": GLOBAL_SIS's
 * CrewEnlisted and slots (sis.h's module numbers), and CHMMR_BOMB_STATE;
 * 2 the Ilwrath, "crew": its STARSHIP's crew_level (its RACE_DESC's 22
 * held to that, as an encounter's ship); 3 a race ship, "id crew": its
 * folder's name (data/ships.json's id: spathi, blackurq, ...) and its
 * STARSHIP's crew_level, as the Ilwrath's. Keys hold for the
 * step's frames, as BATTLE_INPUT_STATE: 1 left, 2 right, 4 thrust,
 * 8 weapon, 16 special, 32 escape; after the steps the battle ends.
 * fleet0 and fleet1 are how many of its ship each side has: when
 * one dies, the next takes over its element (GetNextStarShip). An event at
 * a frame calls AbandonShip (misc.c) on side's ship in the battle towards
 * target's, for crew, before that frame; the program refuses one from or
 * towards a ship without crew (dead, warped out or emptied; see DoInput).
 * control0 and control1 say who flies each side: 0 the keys, or UQM's AI
 * (intel.c's computer_intelligence, cyborg.c's tactical_intelligence and
 * the ship's own intelligence_func: ilwrath_intelligence, sis_intelligence)
 * at a rating, 1 STANDARD_RATING, 2 GOOD_RATING, 3 AWESOME_RATING, the
 * story's enemy (restart.c: COMPUTER_CONTROL | AWESOME_RATING; side 0 as
 * the Cyborg option makes it, CYBORG_CONTROL); a side the AI flies ignores
 * its keys. earth 1 sets PROBE_ILWRATH_ENCOUNTER, as the Earth fight has it
 * (with IN_ENCOUNTER, the Ilwrath's AI doesn't cloak); recruited 1 sets
 * SHOFIXTI_RECRUITED (without it, an encounter's Shofixti is Tanaka's
 * damaged scout, init_shofixti). mask and unless take keys away from a
 * side's input (the keys' or the AI's) each frame: mask's, unless one of
 * unless's is pressed too (0 0 for none): golden_uqm.py's check that a
 * key has an effect runs the battle without it. last 1 is the last battle
 * (endgame item 3): IN_LAST_BATTLE rather than IN_ENCOUNTER, side 1 a race
 * ship "lastbat" (lastbat.c's init_samatra) alone, with no captain's name
 * (captains_name_index 0, as build.c leaves the Sa-Matra's).
 *
 * Output: one JSON object per battle: its stars (InitGalaxy's
 * log_star_array, [x, y] each), and its frames: the first after the
 * ships are spawned, then one a frame after DoBattle:
 *   [seed, scroll_x, scroll_y, zoom_out, view_state, SpaceOrg x, y, ships,
 *    elements, draws, inputs, sounds, ditties]
 * seed TFB_Random's; scroll the camera's this frame (CalcView's dx, dy);
 * ships each side's ships in its queue, each [crew_level, energy_level,
 * ShipFacing, energy_counter, weapon_counter, special_counter,
 * cur_status_flags, has an element (hShip)], or null without a RACE_DESC
 * (not yet picked, or freed); elements
 * the display list from its head, each [state_flags, life_span,
 * crew_level, mass_points, turn_wait, thrust_wait, the velocity's
 * TravelAngle, vector, fract, error and incr (width then height), current x,
 * y, next x, y] as the netplay checksum (checksum.c) takes it, then
 * [sheet, frame index] of current.image.frame, playerNr, the primitive's
 * type and whether its colour is black, the slot (its handle) and
 * hTarget's slot (0 none), and the primitive's colour (prim_color: RGB15,
 * -1 never set); draws each TFB_Random's caller, as an address; inputs
 * each side's BATTLE_INPUT_STATE this frame as its frameInput returned it
 * (the keys, or the AI's), -1 for a side whose frameInput wasn't called
 * (no ship with an element; the first frame's are -1); sounds each sound
 * played this frame, in order, [bank, index] or, placed at an element,
 * [bank, index, slot, current x, y] as PlaySound was called (bank the
 * SNDRES resource, index as the code asked: see SetAbsStringTableIndex);
 * ditties each victory ditty started, its MUSICRES resource.
 * "ended" says whether the battle ended (IN_BATTLE cleared);
 * "crew_enlisted" is GLOBAL_SIS (CrewEnlisted) after it: uninit_sis writes
 * crew_level - 1 there when free_ship frees the flagship's description
 * (new_ship if it died, UninitShips at the battle's end if not), 65535
 * for none left; "bomb_carrier" is BOMB_CARRIER (init_sis sets it);
 * "crew_floating" the crew floating in space as the battle stopped
 * (CountCrewElements), and "freed" each side's STARSHIPs' crew_level, in
 * its queue's order, after Battle's UninitShips gave the floating crew to
 * the ships left and recorded each ship's crew (a ship never picked keeps
 * the crew it came with).
 *
 * The melee build (-DRECORD_MELEE, stage 6d item 2) records a Super Melee
 * battle instead (SUPER_MELEE): UQM's own StartMelee (melee.c) builds both
 * fleets (pickmele.c's FillPickMeleeFrame, build.c), draws the planet's
 * type (cons_res.c's load_gravity_well) and runs Battle, its ships picked
 * by pickmele.c (from ship.c's GetInitialStarShips and pickship.c's
 * GetEncounterStarShip) through UQM's own handlers: selectShipHuman, whose
 * keys come from the picks given, or selectShipComputer (battle_melee.c,
 * which sets the default build's player order, the top side first). SHEETS
 * then has every race ship's sheets and every planet type's. Its input,
 * a battle a line:
 *   name seed scale  control0 control1  fleet0 (14 ships) fleet1 (14)
 *   npicks0 (ntries try...)... npicks1 (ntries try...)...
 *   nsteps (frames keys0 keys1)...
 * Side 0 is player 0, the bottom's (the melee setup's team 1), side 1 the
 * top's (team 0). A ship is its number in meleeship.h's order, 255 an empty
 * slot. control as above, but the computer's for either side
 * (COMPUTER_CONTROL at the rating). A pick of a side flown by keys is what
 * its player tries in turn, each a slot (0 to 13) or -1, the "?" of a
 * random ship, until UQM takes one (an empty or crossed out slot is
 * refused); without picks left, "?".
 * Output: as above, without crew_enlisted, bomb_carrier and freed (a melee
 * keeps no crew), with "planet", the type's number; "fleets", each
 * side's STARSHIPs as FillPickMeleeFrame made them, [index, SpeciesID,
 * ship_cost, captains_name_index]; "picks", each [the frame it's made in (0:
 * before the first), [each side's randomIndex], [each side's fleet's value
 * then], the clock's ticks it took, [each side picking, [side, its tries,
 * the taken ship's index]]]; and "over", each side as MeleeGameOver shows
 * it, [the value left, [the indices of the ships not crossed out]].
 */

#include "uqm/battle.c"
#ifdef RECORD_DRAW
FRAME StatusFrame;   /* setup.c's, the draw build's own (battle_stubs.c's otherwise) */
#endif
#define MoveGalaxy uqm_MoveGalaxy
#include "uqm/galaxy.c"
#undef MoveGalaxy
#include "libs/graphics/drawable.h"
#include "libs/graphics/tfb_draw.h"
#include "uqm/build.h"
#include "uqm/colors.h"
#include "uqm/encount.h"
#include "uqm/pickship.h"
#include "uqm/status.h"
#include "uqm/weapon.h"
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define TFB_Random uqm_TFB_Random
#include "libs/math/random.c"
#undef TFB_Random
#undef A
#undef M
#undef Q
#undef R

int ScreenWidth = 320, ScreenHeight = 240;
int optMeleeScale;
BOOLEAN optStereoSFX;
int optWhichMenu;
QUEUE race_q[NUM_PLAYERS];
QUEUE disp_q;
BYTE PlayerControl[NUM_PLAYERS];
InputContext *PlayerInput[NUM_PLAYERS];
static char status_context[64], space_context[64], screen_context[64];
CONTEXT StatusContext = (CONTEXT) status_context;
CONTEXT SpaceContext = (CONTEXT) space_context;
CONTEXT ScreenContext = (CONTEXT) screen_context;
FRAME Screen;
FONT StarConFont, TinyFont, MicroFont;
#ifdef RECORD_MELEE
extern   /* cons_res.c's, linked in the melee build */
#endif
FRAME planet[NUM_VIEWS];
unsigned char _GraphicsStatusFlags = 1 << 2;   /* ContextActive () */

void *HMalloc (size_t size) { return malloc (size); }
void *HCalloc (size_t size) { return calloc (1, size); }
void HFree (void *p) { free (p); }

/* ---- Sound (stage 6c item 3): UQM's sounds.c, its library's calls
 * recorded ----
 *
 * sounds.c is linked as it is (ProcessSound's queue of 8 a frame, closed
 * by a dead ship's ~0; FlushSounds at RedrawQueue's end;
 * RemoveSoundsForObject, which RemoveElement calls with positional sound
 * on, as fight sets it). What it hands the sound library is recorded:
 * each PlaySoundEffect (a sound played, from FlushSounds or at once: a
 * ship's explosion, the Glory Device) with the element it's placed at
 * and the place CalcSoundPosition gave it, each PlayMusic of a victory
 * ditty, and each StopSound (new_ship's at a pick; Battle's and
 * UninitShips' as the battle ends, after its last frame, end_stops).
 * Nothing plays, so no channel is
 * ever busy (ChannelPlaying) and readyForBattleEnd never waits
 * (PLRPlaying, battle_stubs.c).
 *
 * A sound bank is a string table in UQM (SOUND is a STRING,
 * SetAbsSoundIndex is SetAbsStringTableIndex): here each bank a battle
 * names (GAME_SOUNDS' "sounds.battle", each ship's ship_sounds_rsc) is
 * BANK_SIZE bytes of sound_refs, a SOUND a pointer into it, so a sound is
 * recorded as UQM names it, its bank's resource and its index. UQM takes
 * the index round the bank's count; the recording keeps it as asked
 * (the tests check each is within its bank as the content has it, but
 * for the Melnorme's 2 and 3 of its two). A ditty (MUSIC_REF) is a
 * pointer into ditty_refs the same way. */
#define MAX_BANKS 64
#define BANK_SIZE 256
static char sound_refs[MAX_BANKS * BANK_SIZE];
static const char *bank_names[MAX_BANKS];
static int num_banks;
static char ditty_refs[MAX_BANKS];
static const char *ditty_names[MAX_BANKS];
static int num_ditties;

static int
name_index (const char **names, int *count, const char *rsc)
{
	int i;
	for (i = 0; i < *count; ++i)
		if (strcmp (names[i], rsc) == 0)
			return i;
	if (*count == MAX_BANKS)
	{
		fprintf (stderr, "more than %d sound banks or ditties\n", MAX_BANKS);
		exit (1);
	}
	names[*count] = rsc;
	return (*count)++;
}

/* LoadSound and CaptureSound: the bank's first sound (null for none). */
static SOUND
sound_bank (RESOURCE rsc)
{
	return rsc ? (SOUND) &sound_refs[name_index (bank_names, &num_banks, rsc) * BANK_SIZE] : 0;
}

/* LoadMusic: the ditty (null for none). */
static MUSIC_REF
ditty_ref (RESOURCE rsc)
{
	return rsc ? (MUSIC_REF) &ditty_refs[name_index (ditty_names, &num_ditties, rsc)] : 0;
}

/* Whether s is a sound of a bank, and which. */
static int
sound_of (STRING s, int *bank, int *index)
{
	const char *p = (const char *) s;
	if (p < sound_refs || p >= sound_refs + sizeof sound_refs)
		return 0;
	*bank = (int) ((p - sound_refs) / BANK_SIZE);
	*index = (int) ((p - sound_refs) % BANK_SIZE);
	return 1;
}

/* A sound bank's sound by its index; any other table's string as the
 * stand-in had it: null, or in the draw build "string N" (its
 * GetStringAddress). */
STRING
SetAbsStringTableIndex (STRING table, COUNT index)
{
	int bank, i;
	if (sound_of (table, &bank, &i))
	{
		if (index >= BANK_SIZE)
		{
			fprintf (stderr, "sound %u of %s: past the program's %d a bank\n",
					index, bank_names[bank], BANK_SIZE);
			exit (1);
		}
		return (STRING) &sound_refs[bank * BANK_SIZE + index];
	}
#ifdef RECORD_DRAW
	/* A race string: "string N" for the table's index N (the names'
	 * tables aren't loaded). */
	return (STRING) (uintptr_t) (index + 1);
#else
	(void) table;
	return 0;
#endif
}

/* This frame's sounds played, ditties and StopSound calls, as record
 * writes them. */
#define MAX_FRAME_SOUNDS 64
static struct
{
	int bank, index, slot, x, y;
} frame_sounds[MAX_FRAME_SOUNDS];
static int num_frame_sounds;
static int frame_ditties[MAX_FRAME_SOUNDS], num_frame_ditties;
static int frame_stops[MAX_FRAME_SOUNDS], num_frame_stops;
/* The battle's end (its last frame's DoBattle returning FALSE): the
 * StopSounds after it (Battle's own, battle.c:503, and UninitShips'), each
 * with the number of sounds the last frame played; and that number. A
 * battle the program stops before it ends has none recorded. */
static int battle_over, last_frame_sounds;
static int end_stops[MAX_FRAME_SOUNDS], num_end_stops;

static int slot_of (HELEMENT h);

/* sfx.c's PlaySoundEffect: the sound and the element it's placed at: its
 * slot and the place PlaySound was given (CalcSoundPosition's: the
 * point of the element's display primitive, a line's start, less half
 * the space window, in display pixels at the frame's zoom); none for a
 * sound not placed (NotPositional, or its element removed before the
 * flush). */
void
PlaySoundEffect (SOUND S, COUNT Channel, SoundPosition Pos, void *PositionalObject, BYTE Priority)
{
	int bank, index;
	(void) Channel; (void) Priority;
#ifdef RECORD_MELEE
	if (S == 0)
		return;   /* a pick's menu sound (PlayMenuSound), whose bank isn't loaded */
#endif
	if (!sound_of (S, &bank, &index))
	{
		fprintf (stderr, "a sound played that isn't a bank's\n");
		exit (1);
	}
	if (num_frame_sounds == MAX_FRAME_SOUNDS)
	{
		fprintf (stderr, "too many sounds in a frame\n");
		exit (1);
	}
	frame_sounds[num_frame_sounds].bank = bank;
	frame_sounds[num_frame_sounds].index = index;
	if (PositionalObject)
	{
		ELEMENT *e = PositionalObject;
		frame_sounds[num_frame_sounds].slot = slot_of ((HELEMENT) e);
		frame_sounds[num_frame_sounds].x = Pos.x;
		frame_sounds[num_frame_sounds].y = Pos.y;
	}
	else
		frame_sounds[num_frame_sounds].slot = 0;
	++num_frame_sounds;
}

/* sound.c's StopSound (new_ship's at a pick; Battle's and UninitShips'
 * at the battle's end): noted with the number of this frame's sounds
 * played before it, or after the battle's end with the last frame's. */
void
StopSound (void)
{
	if (num_frame_stops == MAX_FRAME_SOUNDS || num_end_stops == MAX_FRAME_SOUNDS)
	{
		fprintf (stderr, "too many StopSounds in a frame\n");
		exit (1);
	}
	if (battle_over)
		end_stops[num_end_stops++] = last_frame_sounds;
	else
		frame_stops[num_frame_stops++] = num_frame_sounds;
}

/* settings.c's PlayMusic: a victory ditty noted (the battle's music,
 * BattleSong's, is never loaded here: LoadMusicInstance gives none). */
void
PlayMusic (MUSIC_REF MusicRef, BOOLEAN Continuous, BYTE Priority)
{
	const char *p = (const char *) MusicRef;
	(void) Continuous; (void) Priority;
	if (p < ditty_refs || p >= ditty_refs + sizeof ditty_refs)
		return;
	if (num_frame_ditties == MAX_FRAME_SOUNDS)
	{
		fprintf (stderr, "too many ditties in a frame\n");
		exit (1);
	}
	frame_ditties[num_frame_ditties++] = (int) (p - ditty_refs);
}

/* No channel ever plays (nothing does here); each keeps its element, as
 * RemoveSoundsForObject and UpdateSoundPositions ask. */
static void *channel_objects[NUM_SFX_CHANNELS];
BOOLEAN ChannelPlaying (COUNT Channel) { (void) Channel; return FALSE; }
void *GetPositionalObject (COUNT channel) { return channel_objects[channel]; }
void SetPositionalObject (COUNT channel, void *positional_object) { channel_objects[channel] = positional_object; }
void UpdateSoundPosition (COUNT channel, SoundPosition pos) { (void) channel; (void) pos; }

/* ---- Sheets: real DRAWABLE_DESCs and FRAME_DESCs, indexed by pixmap.c ---- */

#define MAX_SHEETS 512
#define MAX_FRAMES 64
static DRAWABLE_DESC sheet_drawables[MAX_SHEETS];
static FRAME_DESC sheet_frames[MAX_SHEETS][MAX_FRAMES];
static char sheet_names[MAX_SHEETS][96];
static int num_sheets;

typedef struct { int w, h; unsigned char *bits; } Mask;
static Mask sheet_masks[MAX_SHEETS][MAX_FRAMES];

static int
frame_sheet (FRAME f)
{
	return f ? (int) (f->parent - sheet_drawables) : -1;
}

/* A sheet's number by its resource, or -1 if it isn't loaded. */
static int
sheet_find (const char *name)
{
	int s;
	for (s = 0; s < num_sheets; ++s)
		if (strcmp (sheet_names[s], name) == 0)
			return s;
	return -1;
}

static int
sheet_named (const char *name)
{
	int s = sheet_find (name);
	if (s < 0)
	{
		fprintf (stderr, "no sheet %s\n", name);
		exit (1);
	}
	return s;
}

void *
LoadGraphicInstance (RESOURCE res)
{	/* LoadGraphic's */
	return &sheet_drawables[sheet_named (res)];
}

/* drawable.c's, without its drawing. */
BOOLEAN
GetFrameRect (FRAME FramePtr, RECT *pRect)
{
	if (FramePtr)
	{
		pRect->corner.x = -FramePtr->HotSpot.x;
		pRect->corner.y = -FramePtr->HotSpot.y;
		pRect->extent = GetFrameBounds (FramePtr);
		return (TRUE);
	}
	return (FALSE);
}

HOT_SPOT
GetFrameHot (FRAME FramePtr)
{
	return FramePtr->HotSpot;
}

/* TFB_DrawImage_Intersect over the masks: TFB_DrawCanvas_Intersect's loop. */
BOOLEAN
TFB_DrawImage_Intersect (TFB_Image *img1, POINT img1org,
		TFB_Image *img2, POINT img2org, const RECT *interRect)
{
	Mask *m1 = (Mask *) img1, *m2 = (Mask *) img2;
	int x, y;
	if (m1 == NULL || m2 == NULL)
	{
		fprintf (stderr, "a frame without a mask was tested\n");
		exit (1);
	}
	img1org.x = interRect->corner.x - img1org.x;
	img1org.y = interRect->corner.y - img1org.y;
	img2org.x = interRect->corner.x - img2org.x;
	img2org.y = interRect->corner.y - img2org.y;
	for (y = 0; y < interRect->extent.height; ++y)
		for (x = 0; x < interRect->extent.width; ++x)
		{
			int b1 = m1->bits[(y + img1org.y) * m1->w + x + img1org.x];
			int b2 = m2->bits[(y + img2org.y) * m2->w + x + img2org.x];
			if (b1 && b2)
				return TRUE;
		}
	return FALSE;
}

/* The sheets file, then each sheet's masks, if it has them. */
static void
load_sheets (const char *list, const char *dir)
{
	FILE *f = fopen (list, "r");
	int s, n;
	char name[96];
	if (!f)
	{
		fprintf (stderr, "no %s\n", list);
		exit (1);
	}
	while (fscanf (f, "%d %95s %d", &s, name, &n) == 3)
	{
		int i;
		if (s < 0 || s >= MAX_SHEETS || n < 1 || n > MAX_FRAMES)
		{
			fprintf (stderr, "bad sheet %d %s %d\n", s, name, n);
			exit (1);
		}
		strcpy (sheet_names[s], name);
		sheet_drawables[s].MaxIndex = n - 1;
		sheet_drawables[s].Frame = sheet_frames[s];
		for (i = 0; i < n; ++i)
		{
			FRAME_DESC *fd = &sheet_frames[s][i];
			char path[1024];
			FILE *m;
			int w, h, hx, hy, k;
			fd->Index = i;
			fd->parent = &sheet_drawables[s];
			snprintf (path, sizeof path, "%s/%d.%d.mask", dir, s, i);
			m = fopen (path, "r");
			if (!m)
				continue;
			if (fscanf (m, "%d %d %d %d", &w, &h, &hx, &hy) != 4)
			{
				fprintf (stderr, "bad mask %s\n", path);
				exit (1);
			}
			sheet_masks[s][i].w = w;
			sheet_masks[s][i].h = h;
			sheet_masks[s][i].bits = malloc ((size_t) w * h);
			for (k = 0; k < w * h; ++k)
			{
				int c;
				do
					c = fgetc (m);
				while (c == '\n' || c == ' ');
				if (c < '0' || c > '1')
				{
					fprintf (stderr, "bad mask %s\n", path);
					exit (1);
				}
				sheet_masks[s][i].bits[k] = (unsigned char) (c - '0');
			}
			fclose (m);
			fd->HotSpot.x = hx;
			fd->HotSpot.y = hy;
			fd->Bounds.width = w;
			fd->Bounds.height = h;
			fd->image = (TFB_Image *) &sheet_masks[s][i];
		}
		if (s >= num_sheets)
			num_sheets = s + 1;
	}
	fclose (f);
}

/* ---- The random numbers: where each is drawn ---- */

#define MAX_DRAWS 4096
static void *draws[MAX_DRAWS];
static int num_draws;

DWORD
TFB_Random (void)
{
	if (num_draws < MAX_DRAWS)
		draws[num_draws] = __builtin_return_address (0);
	++num_draws;
	return uqm_TFB_Random ();
}

/* ---- The camera: CalcView's scroll, as it passes it to MoveGalaxy ---- */

static SIZE frame_scroll_x, frame_scroll_y;
static int frame_view;

void
MoveGalaxy (VIEW_STATE view_state, SIZE dx, SIZE dy)
{
	frame_scroll_x = dx;
	frame_scroll_y = dy;
	frame_view = view_state;
	uqm_MoveGalaxy (view_state, dx, dy);
}

#ifdef RECORD_DRAW
/* ---- The drawing, recorded (the draw build, -DRECORD_DRAW: stage 4a
 * item 12) ----
 *
 * What UQM draws each frame: the status panel's calls in StatusContext
 * (DrawStamp, DrawFilledStamp, DrawFilledRectangle, DrawRectangle,
 * font_DrawText, as status.c and shipstat.c make them, in its own
 * coordinates) and the space's primitives as DrawBatch draws the display
 * list (each in the order drawn, at the display coordinates
 * PostProcessQueue and MoveGalaxy gave it), with the graphic scale it's
 * drawn at. Fonts are named (starcon, tiny), the ships' race strings read
 * as "string N" (the table's index), the flagship's names as below. */

#include <stdarg.h>
#include <stdint.h>

static int prim_color (PRIMITIVE *p);

typedef struct { char *s; size_t n, cap; int items; } Buf;
static Buf frame_status, frame_space, drawn;
static CONTEXT cur_context;
static Color cur_fg;
static FONT cur_font;
static int cur_scale;
static char starcon_font[1], tiny_font[1], micro_font[1];

static void
buf_printf (Buf *b, const char *fmt, ...)
{
	va_list ap;
	int len;
	va_start (ap, fmt);
	len = vsnprintf (NULL, 0, fmt, ap);
	va_end (ap);
	if (b->n + len + 1 > b->cap)
	{
		b->cap = (b->n + len + 1) * 2;
		b->s = realloc (b->s, b->cap);
	}
	va_start (ap, fmt);
	vsnprintf (b->s + b->n, len + 1, fmt, ap);
	va_end (ap);
	b->n += len;
}

static void
buf_item (Buf *b)
{
	buf_printf (b, "%s", b->items++ ? ", " : "");
}

static void
buf_clear (Buf *b)
{
	b->n = 0;
	b->items = 0;
	if (b->s)
		b->s[0] = '\0';
}

static const char *
font_name (FONT f)
{
	return f == StarConFont ? "starcon" : f == TinyFont ? "tiny" : f == MicroFont ? "micro" : "";
}

static void
put_frame (Buf *b, FRAME f)
{
	buf_printf (b, "%d, %d", frame_sheet (f), f ? (int) GetFrameIndex (f) : -1);
}

static void
put_color (Buf *b, Color c)
{
	buf_printf (b, "%d, %d, %d", c.r, c.g, c.b);
}

static void
put_text (Buf *b, const UNICODE *str, COUNT count)
{
	COUNT i;
	buf_printf (b, "\"");
	for (i = 0; str && str[i] && i < count; ++i)
		buf_printf (b, (str[i] == '"' || str[i] == '\\') ? "\\%c" : "%c", str[i]);
	buf_printf (b, "\"");
}

static int status_drawing (void) { return cur_context == StatusContext; }

/* The status panel's clip rectangle (stage 4b item 10): InitShipStatus
 * with a rectangle (ModifySilhouette's MODIFY_SWAP) draws the panel afresh
 * clipped to it, its top rounded down to even and its height one more
 * then. Kept in the panel's own coordinates (its origin offset so the
 * drawing stays put, SetContextOrigin, which needs nothing here); a call
 * drawn clipped ends with the rectangle, [x, y, w, h]. */
static int status_clipped;
static RECT status_clip;

BOOLEAN
GetContextClipRect (RECT *r)
{
	if (cur_context == StatusContext && status_clipped)
		*r = status_clip;
	else
	{
		r->corner.x = r->corner.y = 0;
		r->extent.width = STATUS_WIDTH;
		r->extent.height = STATUS_HEIGHT;
	}
	return TRUE;
}

BOOLEAN
SetContextClipRect (RECT *r)
{
	if (cur_context != StatusContext)
		return TRUE;
	status_clipped = r && (r->corner.x != 0 || r->corner.y != 0 || r->extent.width != STATUS_WIDTH
			|| r->extent.height != STATUS_HEIGHT);
	if (status_clipped)
		status_clip = *r;
	return TRUE;
}

static void
put_clip (Buf *b)
{
	if (status_clipped)
		buf_printf (b, ", [%d, %d, %d, %d]", status_clip.corner.x, status_clip.corner.y,
				status_clip.extent.width, status_clip.extent.height);
}

CONTEXT SetContext (CONTEXT c) { CONTEXT old = cur_context; cur_context = c; return old; }
Color SetContextForeGroundColor (Color c) { Color old = cur_fg; cur_fg = c; return old; }
FONT SetContextFont (FONT f) { FONT old = cur_font; cur_font = f; return old; }
int SetGraphicScale (int scale) { int old = cur_scale; cur_scale = scale; return old; }

void
DrawStamp (STAMP *st)
{
	if (!status_drawing ())
		return;
	buf_item (&frame_status);
	buf_printf (&frame_status, "[\"s\", ");
	put_frame (&frame_status, st->frame);
	buf_printf (&frame_status, ", %d, %d", st->origin.x, st->origin.y);
	put_clip (&frame_status);
	buf_printf (&frame_status, "]");
}

void
DrawFilledStamp (STAMP *st)
{
	if (!status_drawing ())
		return;
	buf_item (&frame_status);
	buf_printf (&frame_status, "[\"f\", ");
	put_frame (&frame_status, st->frame);
	buf_printf (&frame_status, ", %d, %d, ", st->origin.x, st->origin.y);
	put_color (&frame_status, cur_fg);
	put_clip (&frame_status);
	buf_printf (&frame_status, "]");
}

static void
rect_call (const char *kind, RECT *r)
{
	if (!status_drawing ())
		return;
	buf_item (&frame_status);
	buf_printf (&frame_status, "[\"%s\", %d, %d, %d, %d, ", kind, r->corner.x, r->corner.y,
			r->extent.width, r->extent.height);
	put_color (&frame_status, cur_fg);
	put_clip (&frame_status);
	buf_printf (&frame_status, "]");
}

void DrawFilledRectangle (RECT *r) { rect_call ("r", r); }
void DrawRectangle (RECT *r) { rect_call ("o", r); }

void
font_DrawText (TEXT *t)
{
	if (!status_drawing ())
		return;
	buf_item (&frame_status);
	buf_printf (&frame_status, "[\"t\", \"%s\", %d, %d, %d, ", font_name (cur_font), t->baseline.x,
			t->baseline.y, (int) t->align);
	put_text (&frame_status, t->pStr, t->CharCount);
	buf_printf (&frame_status, ", ");
	put_color (&frame_status, cur_fg);
	put_clip (&frame_status);
	buf_printf (&frame_status, "]");
}

COUNT GetStringLength (STRING s) { (void) s; return (COUNT) ~0; }
STRINGPTR
GetStringAddress (STRING s)
{
	static char buf[32];
	snprintf (buf, sizeof buf, "string %d", (int) (uintptr_t) s - 1);
	return buf;
}

void
DrawBatch (PRIMITIVE *base, PRIM_LINKS links, BATCH_FLAGS flags)
{
	COUNT i;
	PRIMITIVE *p;
	(void) flags;
	for (i = GetPredLink (links); i != END_OF_LIST; i = GetSuccLink (GetPrimLinks (p)))
	{
		GRAPHICS_PRIM type;
		p = &base[i];
		type = GetPrimType (p);
		if (type >= NUM_PRIMS)
			continue;
		buf_item (&frame_space);
		if (type == LINE_PRIM)
			buf_printf (&frame_space, "[%d, %d, %d, %d, %d, -1, -1, %d]", type,
					p->Object.Line.first.x, p->Object.Line.first.y,
					p->Object.Line.second.x, p->Object.Line.second.y, prim_color (p));
		else if (type == STAMP_PRIM || type == STAMPFILL_PRIM)
		{
			buf_printf (&frame_space, "[%d, %d, %d, 0, 0, ", type,
					p->Object.Stamp.origin.x, p->Object.Stamp.origin.y);
			put_frame (&frame_space, p->Object.Stamp.frame);
			buf_printf (&frame_space, ", %d]", prim_color (p));
		}
		else
			buf_printf (&frame_space, "[%d, %d, %d, 0, 0, -1, -1, %d]", type,
					p->Object.Point.x, p->Object.Point.y, prim_color (p));
	}
	buf_item (&frame_space);
	buf_printf (&frame_space, "%d", cur_scale);   /* the scale, last */
}

/* A frame's drawing onto the battle's: [status calls], [space prims, scale]. */
static void
record_drawn (void)
{
	buf_item (&drawn);
	buf_printf (&drawn, "\n  [[%s], [%s]]", frame_status.s ? frame_status.s : "",
			frame_space.s ? frame_space.s : "");
	buf_clear (&frame_status);
	buf_clear (&frame_space);
}
#endif

/* ---- The test ships ---- */

enum { W_MISSILE = 1, W_HOMING = 2, W_LASER = 4, W_SPRAY = 8 };

typedef struct
{
	int sheets[2][NUM_VIEWS];   /* hull, weapon */
	RACE_DESC desc;
	int weapons, life, speed, hits, damage, offset, track_wait, laser_range;
} TEST_SHIP;

static TEST_SHIP test_ships[NUM_SIDES];

/* A homing missile: every track_wait + 1 frames it turns a facing
 * towards its target (TrackShip), as the Earthling's nuke does. */
static void
homing_preprocess (ELEMENT *ElementPtr)
{
	TEST_SHIP *t = &test_ships[ElementPtr->playerNr];
	if (ElementPtr->turn_wait > 0)
		--ElementPtr->turn_wait;
	else
	{
		COUNT facing;

		facing = NORMALIZE_FACING (ANGLE_TO_FACING (
				GetVelocityTravelAngle (&ElementPtr->velocity)));
		if (TrackShip (ElementPtr, &facing) > 0)
		{
			ElementPtr->next.image.frame =
					SetAbsFrameIndex (ElementPtr->current.image.frame,
					facing);
			ElementPtr->state_flags |= CHANGING;
			SetVelocityVector (&ElementPtr->velocity, t->speed, facing);
		}
		ElementPtr->turn_wait = (BYTE) t->track_wait;
	}
}

static HELEMENT
test_missile (ELEMENT *ShipPtr, STARSHIP *StarShipPtr, TEST_SHIP *t,
		COUNT face, BOOLEAN homing)
{
	MISSILE_BLOCK MissileBlock;
	HELEMENT h;

	MissileBlock.cx = ShipPtr->next.location.x;
	MissileBlock.cy = ShipPtr->next.location.y;
	MissileBlock.farray = StarShipPtr->RaceDescPtr->ship_data.weapon;
	MissileBlock.face = MissileBlock.index = NORMALIZE_FACING (face);
	MissileBlock.sender = ShipPtr->playerNr;
	MissileBlock.flags = IGNORE_SIMILAR;
	MissileBlock.pixoffs = t->offset;
	MissileBlock.speed = t->speed;
	MissileBlock.hit_points = t->hits;
	MissileBlock.damage = t->damage;
	MissileBlock.life = t->life;
	MissileBlock.preprocess_func = homing ? homing_preprocess : NULL;
	MissileBlock.blast_offs = 0;
	h = initialize_missile (&MissileBlock);
	if (h && homing)
	{
		ELEMENT *e;
		LockElement (h, &e);
		e->turn_wait = (BYTE) t->track_wait;
		UnlockElement (h);
	}
	return h;
}

static COUNT
test_weapons (ELEMENT *ShipPtr, HELEMENT Weapon[])
{
	STARSHIP *StarShipPtr;
	TEST_SHIP *t;
	COUNT n = 0;

	GetElementStarShip (ShipPtr, &StarShipPtr);
	t = &test_ships[StarShipPtr->playerNr];
	if (t->weapons & W_SPRAY)
	{
		COUNT i;
		for (i = 0; i < 6; ++i)
			Weapon[n++] = test_missile (ShipPtr, StarShipPtr, t,
					StarShipPtr->ShipFacing + (i * 8) / 3, FALSE);
		return n;
	}
	if (t->weapons & W_MISSILE)
		Weapon[n++] = test_missile (ShipPtr, StarShipPtr, t,
				StarShipPtr->ShipFacing, FALSE);
	if (t->weapons & W_HOMING)
		Weapon[n++] = test_missile (ShipPtr, StarShipPtr, t,
				StarShipPtr->ShipFacing, TRUE);
	if (t->weapons & W_LASER)
	{
		LASER_BLOCK LaserBlock;
		COUNT angle = FACING_TO_ANGLE (StarShipPtr->ShipFacing);

		LaserBlock.cx = ShipPtr->next.location.x;
		LaserBlock.cy = ShipPtr->next.location.y;
		LaserBlock.face = StarShipPtr->ShipFacing;
		LaserBlock.ex = COSINE (angle, DISPLAY_TO_WORLD (t->laser_range));
		LaserBlock.ey = SINE (angle, DISPLAY_TO_WORLD (t->laser_range));
		LaserBlock.sender = ShipPtr->playerNr;
		LaserBlock.flags = IGNORE_SIMILAR;
		LaserBlock.pixoffs = t->offset;
		LaserBlock.color = BUILD_COLOR (MAKE_RGB15 (0x1F, 0x1F, 0x1F), 0x0F);
		Weapon[n++] = initialize_laser (&LaserBlock);
	}
	return n;
}

/* ---- The ships of the game: sis_ship.c's flagship, ilwrath.c's and
 * the other race ships' (stage 4b) ---- */

enum { K_TEST = 0, K_SIS = 1, K_ILWRATH = 2, K_RACE = 3 };
static int ship_kind[NUM_SIDES];
static int ship_crew[NUM_SIDES];   /* the STARSHIP's crew_level (the Ilwrath's, a race ship's) */
static int ship_race[NUM_SIDES];   /* a race ship's, in races[] */

/* The flagship's GLOBAL_SIS, which init_sis reads, and CHMMR_BOMB_STATE. */
static int sis_crew, sis_bomb;
static BYTE sis_drives[NUM_DRIVE_SLOTS], sis_jets[NUM_JET_SLOTS],
		sis_modules[NUM_MODULE_SLOTS];

/* SHOFIXTI_RECRUITED: without it, init_shofixti gives an encounter's
 * Shofixti Tanaka's (or Katana's) damaged scout. */
static int shofixti_recruited;

extern RACE_DESC *init_sis (void);
extern RACE_DESC *init_ilwrath (void);
extern RACE_DESC *init_androsynth (void);
extern RACE_DESC *init_arilou (void);
extern RACE_DESC *init_black_urquan (void);
extern RACE_DESC *init_chenjesu (void);
extern RACE_DESC *init_chmmr (void);
extern RACE_DESC *init_druuge (void);
extern RACE_DESC *init_human (void);
extern RACE_DESC *init_melnorme (void);
extern RACE_DESC *init_mmrnmhrm (void);
extern RACE_DESC *init_mycon (void);
extern RACE_DESC *init_orz (void);
extern RACE_DESC *init_pkunk (void);
extern RACE_DESC *init_shofixti (void);
extern RACE_DESC *init_slylandro (void);
extern RACE_DESC *init_spathi (void);
extern RACE_DESC *init_supox (void);
extern RACE_DESC *init_syreen (void);
extern RACE_DESC *init_thraddash (void);
extern RACE_DESC *init_umgah (void);
extern RACE_DESC *init_urquan (void);
extern RACE_DESC *init_utwig (void);
extern RACE_DESC *init_vux (void);
extern RACE_DESC *init_yehat (void);
extern RACE_DESC *init_zoqfotpik (void);
extern RACE_DESC *init_samatra (void);

/* The race ships by their folder's name (data/ships.json's id). */
static const struct
{
	const char *id;
	RACE_DESC *(*init) (void);
	SPECIES_ID species;   /* for the melee build, which asks by it */
} races[] = {
	{ "androsyn", init_androsynth, ANDROSYNTH_ID },
	{ "arilou", init_arilou, ARILOU_ID },
	{ "blackurq", init_black_urquan, KOHR_AH_ID },
	{ "chenjesu", init_chenjesu, CHENJESU_ID },
	{ "chmmr", init_chmmr, CHMMR_ID },
	{ "druuge", init_druuge, DRUUGE_ID },
	{ "human", init_human, EARTHLING_ID },
	{ "ilwrath", init_ilwrath, ILWRATH_ID },
	{ "melnorme", init_melnorme, MELNORME_ID },
	{ "mmrnmhrm", init_mmrnmhrm, MMRNMHRM_ID },
	{ "mycon", init_mycon, MYCON_ID },
	{ "orz", init_orz, ORZ_ID },
	{ "pkunk", init_pkunk, PKUNK_ID },
	{ "shofixti", init_shofixti, SHOFIXTI_ID },
	{ "slylandr", init_slylandro, SLYLANDRO_ID },
	{ "spathi", init_spathi, SPATHI_ID },
	{ "supox", init_supox, SUPOX_ID },
	{ "syreen", init_syreen, SYREEN_ID },
	{ "thradd", init_thraddash, THRADDASH_ID },
	{ "umgah", init_umgah, UMGAH_ID },
	{ "urquan", init_urquan, UR_QUAN_ID },
	{ "utwig", init_utwig, UTWIG_ID },
	{ "vux", init_vux, VUX_ID },
	{ "yehat", init_yehat, YEHAT_ID },
	{ "zoqfot", init_zoqfotpik, ZOQFOTPIK_ID },
	/* The Sa-Matra (endgame item 3), only in the last battle ("last"). */
	{ "lastbat", init_samatra, SA_MATRA_ID },
};
#define NUM_RACES ((int) (sizeof races / sizeof races[0]))

/* The Pkunk's sounds' count (GetSoundCount, a sound bank being a string
 * table): pkunk_postprocess draws a random insult until it differs from
 * the last, so the count decides how many numbers it draws. From the
 * command line (golden_uqm.py counts the content's); 0, none given. */
static int ship_sound_count;

COUNT
GetStringTableCount (STRING String)
{
	(void) String;
	if (ship_sound_count == 0)
	{
		fprintf (stderr, "a sound bank was counted, but no count was given\n");
		exit (1);
	}
	return (COUNT) ship_sound_count;
}

/* load_animation's frames for a RACE_DESC's sheets, by their resources. */
static void
bind_frames (FRAME *frames, RESOURCE *rsc)
{
	int j;
	for (j = 0; j < NUM_VIEWS; ++j)
		frames[j] = rsc[j] ? &sheet_frames[sheet_named (rsc[j])][0] : NULL;
}

/* init.c's load_animation: the big size, then each other size its own or,
 * without one, the size before's (the Umgah's and the VUX's shots); none
 * without a big size (load_ship loads a weapon or special only if it
 * has one). */
static void
bind_animation (FRAME *frames, RESOURCE *rsc)
{
	int j;
	if (!rsc[0])
		return;
	frames[0] = &sheet_frames[sheet_named (rsc[0])][0];
	for (j = 1; j < NUM_VIEWS; ++j)
		frames[j] = rsc[j] ? &sheet_frames[sheet_named (rsc[j])][0]
				: frames[j - 1];
}

/* A sheet load_ship loads by itself (the icons, the captain's window), if
 * the program has it. */
static FRAME
bind_sheet (RESOURCE rsc)
{
	int s = rsc ? sheet_find (rsc) : -1;
	return s < 0 ? NULL : &sheet_frames[s][0];
}

/* build.c's load_ship: the side's ship, a fresh copy of its RACE_DESC (a
 * test ship's, or init_sis's, init_ilwrath's or a race ship's init's with
 * its sheets). */
RACE_DESC *
load_ship (SPECIES_ID SpeciesID, BOOLEAN LoadBattleData)
{
	int side = SpeciesID == SIS_SHIP_ID ? 0 : 1;
	int race = ship_race[side];
	RACE_DESC *rd = malloc (sizeof *rd);
	(void) LoadBattleData;
#ifdef RECORD_MELEE
	/* A fleet of any ships: the one asked for. */
	for (race = 0; races[race].species != SpeciesID; )
		if (++race == NUM_RACES)
		{
			fprintf (stderr, "no ship of species %d\n", (int) SpeciesID);
			exit (1);
		}
	side = 1;
	ship_kind[side] = K_RACE;
#endif
	if (ship_kind[side] == K_TEST)
		*rd = test_ships[side].desc;
	else if (ship_kind[side] == K_RACE)
	{
		*rd = *races[race].init ();
		bind_animation (rd->ship_data.ship, rd->ship_data.ship_rsc);
		bind_animation (rd->ship_data.weapon, rd->ship_data.weapon_rsc);
		bind_animation (rd->ship_data.special, rd->ship_data.special_rsc);
		/* The status panel's icons, which ModifySilhouette tests the VUX's
		 * limpets against (frame 1), and the captain's window. */
		rd->ship_info.icons = bind_sheet (rd->ship_info.icons_rsc);
		rd->ship_data.captain_control.background =
				bind_sheet (rd->ship_data.captain_control.captain_rsc);
	}
	else
	{
		*rd = ship_kind[side] == K_SIS ? *init_sis () : *init_ilwrath ();
		bind_frames (rd->ship_data.ship, rd->ship_data.ship_rsc);
		bind_frames (rd->ship_data.weapon, rd->ship_data.weapon_rsc);
#ifdef RECORD_DRAW
		/* load_ship's battle data too: the status panel's icons and
		 * captain's window. */
		rd->ship_info.icons = rd->ship_info.icons_rsc
				? &sheet_frames[sheet_named (rd->ship_info.icons_rsc)][0] : NULL;
		rd->ship_data.captain_control.background = rd->ship_data.captain_control.captain_rsc
				? &sheet_frames[sheet_named (rd->ship_data.captain_control.captain_rsc)][0] : NULL;
#else
		/* The icons where the program has them (the race ships' battles),
		 * for the VUX's limpets on the flagship (ModifySilhouette). */
		rd->ship_info.icons = bind_sheet (rd->ship_info.icons_rsc);
#endif
	}
	/* load_ship's battle data: the ship's sounds and victory ditty (a test
	 * ship's are those of the ship whose sheets it flies, from its input). */
	rd->ship_data.ship_sounds = sound_bank (rd->ship_data.ship_sounds_rsc);
	rd->ship_data.victory_ditty = ditty_ref (rd->ship_data.victory_ditty_rsc);
	return rd;
}

/* loadship.c's free_ship: the ship's uninit_func (uninit_sis writes the
 * crew left less the captain to GLOBAL_SIS (CrewEnlisted)), then the
 * RACE_DESC freed. */
void
free_ship (RACE_DESC *RaceDescPtr, BOOLEAN FreeIconData, BOOLEAN FreeBattleData)
{
	(void) FreeIconData; (void) FreeBattleData;
	if (RaceDescPtr->uninit_func != NULL)
		(*RaceDescPtr->uninit_func) (RaceDescPtr);
	free (RaceDescPtr);
}

#ifndef RECORD_MELEE   /* pickship.c's own in the melee build */
/* pickship.c's GetEncounterStarShip: here the side's first ship still able
 * to fight, in its queue's order. UQM's player picks from a menu, and the
 * computer takes the ship after the last; the port's choice is item 6's. */
HSTARSHIP
GetEncounterStarShip (STARSHIP *LastStarShipPtr, COUNT which_side)
{
	HSTARSHIP h, next;
	(void) LastStarShipPtr;
	for (h = GetHeadLink (&race_q[which_side]); h; h = next)
	{
		STARSHIP *s = LockStarShip (&race_q[which_side], h);
		next = _GetSuccLink (s);
		if (s->SpeciesID != NO_ID)
			return h;
	}
	return 0;
}
#endif

BOOLEAN FleetIsInfinite (COUNT playerNr) { (void) playerNr; return FALSE; }
void UpdateShipFragCrew (STARSHIP *s) { (void) s; }

/* ---- Input ---- */

#define MAX_STEPS 4096
static int step_frames[MAX_STEPS], step_keys[MAX_STEPS][NUM_SIDES], num_steps;
static int frame_no;   /* the frame being run, from 0 */

static BATTLE_INPUT_STATE
scripted_keys (InputContext *context, STARSHIP *StarShipPtr)
{
	int i, at = 0;
	(void) StarShipPtr;
	for (i = 0; i < num_steps; ++i)
	{
		if (frame_no < at + step_frames[i])
			return (BATTLE_INPUT_STATE) step_keys[i][context->playerNr];
		at += step_frames[i];
	}
	return 0;
}

/* Who flies each side: 0 the keys, else the AI at a rating (1 standard,
 * 2 good, 3 awesome); and PROBE_ILWRATH_ENCOUNTER. */
static int side_control[NUM_SIDES], earth;
/* IN_LAST_BATTLE rather than IN_ENCOUNTER (endgame item 3): side 1 the
 * Sa-Matra, with no captain's name. */
static int last_battle;
static int side_mask[NUM_SIDES], side_unless[NUM_SIDES];
static int frame_input[NUM_SIDES];   /* this frame's, -1 none */

/* A side's frameInput: the keys, or intel.c's computer_intelligence (the
 * computer's handlers' frameInput, battlecontrols.c), noting what it
 * returned. */
static BATTLE_INPUT_STATE
side_input (InputContext *context, STARSHIP *StarShipPtr)
{
	BATTLE_INPUT_STATE s;
	if (side_control[context->playerNr])
		s = computer_intelligence ((ComputerInputContext *) context,
				StarShipPtr);
	else
		s = scripted_keys (context, StarShipPtr);
	/* The input taken away (golden_uqm.py's check that a key has an
	 * effect: the battle without it): mask's keys, unless any of
	 * unless's are pressed with them. */
	if (!(s & side_unless[context->playerNr]))
		s &= ~side_mask[context->playerNr];
	frame_input[context->playerNr] = s;
	return s;
}

static BattleInputHandlers side_handlers = {
	(BattleFrameInputFunction) side_input, NULL, NULL, NULL,
};
static InputContext inputs[NUM_PLAYERS];

/* ---- Recording ---- */

#define MAX_EVENTS 64
static int event_frame[MAX_EVENTS], event_side[MAX_EVENTS],
		event_target[MAX_EVENTS], event_crew[MAX_EVENTS], num_events;
static int total_frames;

static int
slot_of (HELEMENT h)
{
	return h ? (int) (((BYTE *) h - disp_q.pq_tab) / sizeof (ELEMENT)) + 1 : 0;
}

/* The primitive's colour as MAKE_RGB15 took it (5 bits each of red,
 * green and blue), or -1 for one never set (a zeroed primitive's alpha 0,
 * which isn't BLACK_COLOR's). */
static int
prim_color (PRIMITIVE *p)
{
	Color c = GetPrimColor (p);
	if (c.a == 0)
		return -1;
	return ((c.r >> 3) << 10) | ((c.g >> 3) << 5) | (c.b >> 3);
}

static void
record (int start)
{
	HELEMENT h, next;
	int i, first;
	printf ("%s\n  [%lu, %d, %d, %d, %d, %d, %d, [", start ? "" : ",",
			(unsigned long) seed, frame_scroll_x, frame_scroll_y,
			(int) zoom_out, frame_view, SpaceOrg.x, SpaceOrg.y);
	for (i = 0; i < NUM_SIDES; ++i)
	{
		HSTARSHIP hs, hnext;
		int any = 0;
		printf ("%s[", i ? ", " : "");
		for (hs = GetHeadLink (&race_q[i]); hs; hs = hnext)
		{
			STARSHIP *s = LockStarShip (&race_q[i], hs);
			hnext = _GetSuccLink (s);
			printf ("%s", any++ ? ", " : "");
			if (s->RaceDescPtr == NULL)
				printf ("null");
			else
				printf ("[%u, %u, %u, %u, %u, %u, %u, %d]",
						s->RaceDescPtr->ship_info.crew_level,
						s->RaceDescPtr->ship_info.energy_level, s->ShipFacing,
						s->energy_counter, s->weapon_counter, s->special_counter,
						s->cur_status_flags, s->hShip != 0);
		}
		printf ("]");
	}
	printf ("], [");
	first = 1;
	for (h = GetHeadElement (); h; h = next)
	{
		ELEMENT *e;
		PRIMITIVE *p;
		LockElement (h, &e);
		p = &DisplayArray[e->PrimIndex];
		printf ("%s[%u, %u, %u, %u, %u, %u, %u, %d, %d, %d, %d, %d, %d, %d, %d, "
				"%d, %d, %d, %d, %d, %d, %d, %d, %d, %d, %d, %d]", first ? "" : ", ",
				e->state_flags, e->life_span, e->crew_level, e->mass_points,
				e->turn_wait, e->thrust_wait, e->velocity.TravelAngle,
				e->velocity.vector.width, e->velocity.vector.height,
				e->velocity.fract.width, e->velocity.fract.height,
				e->velocity.error.width, e->velocity.error.height,
				e->velocity.incr.width, e->velocity.incr.height,
				e->current.location.x, e->current.location.y,
				e->next.location.x, e->next.location.y,
				frame_sheet (e->current.image.frame),
				GetFrameIndex (e->current.image.frame), e->playerNr,
				GetPrimType (p),
				(GetPrimType (p) == STAMPFILL_PRIM
				&& sameColor (GetPrimColor (p), BLACK_COLOR)),
				slot_of (h), slot_of (e->hTarget), prim_color (p));
		first = 0;
		next = GetSuccElement (e);
		UnlockElement (h);
	}
	printf ("], [");
	if (num_draws > MAX_DRAWS)
	{
		fprintf (stderr, "too many draws in a frame\n");
		exit (1);
	}
	for (i = 0; i < num_draws; ++i)
		printf ("%s%lu", i ? ", " : "", (unsigned long) draws[i]);
	printf ("], [%d, %d], [", frame_input[0], frame_input[1]);
	frame_input[0] = frame_input[1] = -1;
	for (i = 0; i < num_frame_sounds; ++i)
	{
		printf ("%s[\"%s\", %d", i ? ", " : "",
				bank_names[frame_sounds[i].bank], frame_sounds[i].index);
		if (frame_sounds[i].slot)
			printf (", %d, %d, %d", frame_sounds[i].slot, frame_sounds[i].x,
					frame_sounds[i].y);
		printf ("]");
	}
	printf ("], [");
	for (i = 0; i < num_frame_ditties; ++i)
		printf ("%s\"%s\"", i ? ", " : "", ditty_names[frame_ditties[i]]);
	printf ("], [");
	for (i = 0; i < num_frame_stops; ++i)
		printf ("%s%d", i ? ", " : "", frame_stops[i]);
	printf ("]]");
	last_frame_sounds = num_frame_sounds;
	num_frame_sounds = num_frame_ditties = num_frame_stops = 0;
#ifdef RECORD_DRAW
	record_drawn ();
#endif
	num_draws = 0;
	frame_scroll_x = frame_scroll_y = 0;
	frame_view = -1;
}

static STARSHIP *
side_ship (int side)
{	/* the side's ship in the battle */
	HSTARSHIP h, next;
	for (h = GetHeadLink (&race_q[side]); h; h = next)
	{
		STARSHIP *s = LockStarShip (&race_q[side], h);
		next = _GetSuccLink (s);
		if (s->hShip)
			return s;
	}
	fprintf (stderr, "side %d has no ship for an event\n", side);
	exit (1);
}

#ifdef RECORD_MELEE
static int melee_started;   /* whether its first frame is recorded */
#endif

/* battle.c's one DoInput: DoBattle until it stops or the steps run out. */
static int ended;

/* The crew floating in space as the battle stops (CountCrewElements), which
 * UninitShips then hands out. */
static int crew_floating;

static void
count_crew_floating (void)
{
	HELEMENT h, next;
	crew_floating = 0;
	for (h = GetHeadElement (); h; h = next)
	{
		ELEMENT *e;
		LockElement (h, &e);
		next = GetSuccElement (e);
		if (e->state_flags & CREW_OBJECT)
			++crew_floating;
		UnlockElement (h);
	}
}

void
DoInput (void *pInputState, BOOLEAN resetInput)
{
	BATTLE_STATE *bs = pInputState;
	int i;
	(void) resetInput;
	/* InitGalaxy's stars, before MoveGalaxy moves them. */
	printf ("[");
	for (i = 0; i < NUM_STARS; ++i)
		printf ("%s[%d, %d]", i ? ", " : "", log_star_array[i].x,
				log_star_array[i].y);
	printf ("], \"frames\": [");
	/* No sound is the first frame's: the last battle's end (UninitShips'
	 * StopSound) and the setup's aren't. */
	num_frame_sounds = num_frame_ditties = num_frame_stops = 0;
	battle_over = num_end_stops = 0;
#ifdef RECORD_MELEE
	melee_started = 1;
#endif
	record (1);
	for (frame_no = 0; frame_no < total_frames; ++frame_no)
	{
		int k, more;
		for (k = 0; k < num_events; ++k)
			if (event_frame[k] == frame_no)
			{
				ELEMENT *ship, *target;
				STARSHIP *s = side_ship (event_side[k]);
				STARSHIP *ts = side_ship (event_target[k]);
				LockElement (s->hShip, &ship);
				LockElement (ts->hShip, &target);
				/* UQM's one caller, the Syreen's song, takes crew from a
				 * ship with crew towards the Syreen singing, leaving one
				 * at least. Refused: an event from a ship without crew
				 * (AbandonShip would make crew from nothing, DeltaCrew
				 * stopping at 0), or towards one (dead, warped out, or
				 * emptied: AbandonShip reuses StarShipPtr, so every crew
				 * after the first belongs to the target's STARSHIP; once
				 * the target's cleanup_dead_ship has passed, new_ship
				 * frees its RACE_DESC and crew_preprocess can read it,
				 * which has crashed).
				 * An event emptying a ship isn't refused (item 2's
				 * crew-floating does, and records; the ship stays in the
				 * battle without crew, as nothing in UQM leaves one);
				 * golden_uqm.py's clamp_events keeps random events from
				 * all three. */
				if (ship->crew_level == 0 || target->crew_level == 0)
				{
					fprintf (stderr, "frame %d: AbandonShip from or towards "
							"a ship without crew\n", frame_no);
					exit (1);
				}
				AbandonShip (ship, target, event_crew[k]);
			}
		more = (*bs->InputFunc) (bs);
		record (0);
		if (!more)
		{
			battle_over = 1;
			ended = !(GLOBAL (CurrentActivity) & IN_BATTLE);
			count_crew_floating ();
			return;
		}
	}
	count_crew_floating ();
}

/* ---- A battle ---- */

static DWORD battle_seed;
#ifndef RECORD_MELEE   /* the melee build's clock runs as a pick sleeps (battle_melee.c) */
TimeCount GetTimeCounter (void) { return battle_seed; }
#endif

static int
read_ship (int side)
{
	TEST_SHIP *t = &test_ships[side];
	RACE_DESC *rd = &t->desc;
	CHARACTERISTIC_STUFF *c = &rd->characteristics;
	int v[29], i, j;
	if (scanf ("%d", &ship_kind[side]) != 1
			|| ship_kind[side] < K_TEST || ship_kind[side] > K_RACE)
		return 0;
	if (ship_kind[side] == K_RACE)
	{
		char id[32];
		if (scanf ("%31s %d", id, &ship_crew[side]) != 2)
			return 0;
		for (ship_race[side] = 0; ship_race[side] < NUM_RACES; ++ship_race[side])
			if (strcmp (races[ship_race[side]].id, id) == 0)
				return 1;
		return 0;
	}
	if (ship_kind[side] == K_SIS)
	{
		int slot;
		if (side != 0 || scanf ("%d %d", &sis_crew, &sis_bomb) != 2)
			return 0;
		for (i = 0; i < NUM_DRIVE_SLOTS + NUM_JET_SLOTS + NUM_MODULE_SLOTS; ++i)
		{
			if (scanf ("%d", &slot) != 1)
				return 0;
			if (i < NUM_DRIVE_SLOTS)
				sis_drives[i] = (BYTE) slot;
			else if (i < NUM_DRIVE_SLOTS + NUM_JET_SLOTS)
				sis_jets[i - NUM_DRIVE_SLOTS] = (BYTE) slot;
			else
				sis_modules[i - NUM_DRIVE_SLOTS - NUM_JET_SLOTS] = (BYTE) slot;
		}
		ship_crew[side] = 0;   /* the flagship's crew is GLOBAL_SIS's */
		return 1;
	}
	if (ship_kind[side] == K_ILWRATH)
		return scanf ("%d", &ship_crew[side]) == 1;
	for (i = 0; i < 29; ++i)
		if (scanf ("%d", &v[i]) != 1)
			return 0;
	memset (t, 0, sizeof *t);
	for (i = 0; i < 2; ++i)
		for (j = 0; j < NUM_VIEWS; ++j)
		{
			t->sheets[i][j] = v[i * NUM_VIEWS + j];
			(i ? rd->ship_data.weapon : rd->ship_data.ship)[j] =
					&sheet_frames[v[i * NUM_VIEWS + j]][0];
		}
	rd->ship_info.crew_level = v[6];
	rd->ship_info.max_crew = v[7];
	rd->ship_info.energy_level = v[8];
	rd->ship_info.max_energy = v[9];
	rd->ship_info.ship_flags = v[10];
	c->max_thrust = v[11];
	c->thrust_increment = v[12];
	c->energy_regeneration = v[13];
	c->weapon_energy_cost = v[14];
	c->special_energy_cost = v[15];
	c->energy_wait = v[16];
	c->turn_wait = v[17];
	c->thrust_wait = v[18];
	c->weapon_wait = v[19];
	c->special_wait = v[20];
	c->ship_mass = v[21];
	t->weapons = v[22];
	t->life = v[23];
	t->speed = v[24];
	t->hits = v[25];
	t->damage = v[26];
	t->offset = v[27];
	t->track_wait = v[28];
	if (scanf ("%d", &t->laser_range) != 1)
		return 0;
	{	/* its cyborg_control, so the AI can fly it with the stock
		 * ship_intelligence (item 4's traces of the AI's paths only other
		 * ships take); ManeuverabilityIndex 0 is InitCyborg's to work out */
		int range, maneuverability;
		if (scanf ("%d %d", &range, &maneuverability) != 2)
			return 0;
		rd->cyborg_control.WeaponRange = range;
		rd->cyborg_control.ManeuverabilityIndex = maneuverability;
		rd->cyborg_control.intelligence_func = ship_intelligence;
	}
	{	/* its sounds and victory ditty (6c item 3): the resources of the
		 * ship whose sheets it flies (data/ships.json's) */
		static char rsc[NUM_SIDES][2][64];
		if (scanf ("%63s %63s", rsc[side][0], rsc[side][1]) != 2)
			return 0;
		rd->ship_data.ship_sounds_rsc = rsc[side][0];
		rd->ship_data.victory_ditty_rsc = rsc[side][1];
	}
	rd->init_weapon_func = test_weapons;
	ship_crew[side] = rd->ship_info.crew_level;
	return 1;
}

static int fleet_size[NUM_SIDES];

static void
fight (const char *name, int scale, int runaway)
{
	int i, k;

	memset (&GlobData, 0, sizeof GlobData);
	GLOBAL (DisplayArray) = DisplayArray;
	GLOBAL (CurrentActivity) = last_battle ? IN_LAST_BATTLE : IN_ENCOUNTER;
	SET_GAME_STATE (STARBASE_AVAILABLE, runaway);
	SET_GAME_STATE (CHMMR_BOMB_STATE, sis_bomb);
	SET_GAME_STATE (PROBE_ILWRATH_ENCOUNTER, earth);
	SET_GAME_STATE (SHOFIXTI_RECRUITED, shofixti_recruited);
	GLOBAL_SIS (CrewEnlisted) = sis_crew;
	memcpy (GLOBAL_SIS (DriveSlots), sis_drives, sizeof sis_drives);
	memcpy (GLOBAL_SIS (JetSlots), sis_jets, sizeof sis_jets);
	memcpy (GLOBAL_SIS (ModuleSlots), sis_modules, sizeof sis_modules);
	optMeleeScale = scale ? TFB_SCALE_TRILINEAR : TFB_SCALE_STEP;
	/* Positional sound on (UQM's default is off): RemoveElement then
	 * lets go of a removed element's queued sounds (process.c,
	 * RemoveSoundsForObject), which the recording shows. Nothing else in
	 * a battle reads it but UpdateSoundPositions, which plays nothing. */
	optStereoSFX = TRUE;
	/* EncounterBattle's GameSounds, loaded for the battle. */
	GameSounds = sound_bank ("sounds.battle");
	InitStatusOffsets ();
	/* Each battle as if the game had just started: no winner from the
	 * last (tactrans.c keeps it), the view's corner where it starts. */
	ResetWinnerStarShip ();
	SpaceOrg.x = SpaceOrg.y = 0;
	/* and the primitives as a new game's: zeroed, no colour set (each
	 * element keeps its slot's last colour, within a battle). */
	memset (DisplayArray, 0, sizeof DisplayArray);
	for (i = 0; i < NUM_SIDES; ++i)
	{
		HSTARSHIP h;
		STARSHIP *s;
		InitQueue (&race_q[i], MAX_SHIPS_PER_SIDE, sizeof (STARSHIP));
		for (k = 0; k < fleet_size[i]; ++k)
		{	/* Build's, as many of the side's test ship as asked */
			h = AllocLink (&race_q[i]);
			s = LockStarShip (&race_q[i], h);
			memset (s, 0, sizeof *s);
			s->SpeciesID = i == 0 ? SIS_SHIP_ID : ILWRATH_ID;
			s->playerNr = i;
			/* build.c names no captain of the Sa-Matra's */
			s->captains_name_index = i == 0 || last_battle ? 0 : 5;
			s->crew_level = ship_crew[i];
			s->max_crew = ship_kind[i] == K_TEST
					? test_ships[i].desc.ship_info.max_crew : 0;
			PutQueue (&race_q[i], h);
		}
		inputs[i].handlers = &side_handlers;
		inputs[i].playerNr = i;
		PlayerInput[i] = &inputs[i];
		if (!side_control[i])
			PlayerControl[i] = HUMAN_CONTROL;
		else
			PlayerControl[i] = (i == 0 ? CYBORG_CONTROL : COMPUTER_CONTROL)
					| (STANDARD_RATING << (side_control[i] - 1));
		frame_input[i] = -1;
	}
	ended = 0;
	crew_floating = 0;
	num_draws = 0;
	frame_scroll_x = frame_scroll_y = 0;
	frame_view = -1;
#ifdef RECORD_DRAW
	/* The fonts by name, the status panel's frames, the flagship's names. */
	StarConFont = (FONT) starcon_font;
	TinyFont = (FONT) tiny_font;
	MicroFont = (FONT) micro_font;
	StatusFrame = &sheet_frames[sheet_named ("graphics.status")][0];
	optWhichMenu = OPT_PC;   /* UQM's default menus (uqm.c), the port's (the starbase's screens too) */
	strcpy (GLOBAL_SIS (ShipName), "Vindicator");
	strcpy (GLOBAL_SIS (CommanderName), "Zelnick");
	buf_clear (&drawn);
	buf_clear (&frame_status);
	buf_clear (&frame_space);
	cur_context = NULL;
	status_clipped = 0;
#endif
	printf ("{\"name\": \"%s\", \"stars\": ", name);
	Battle (NULL);
	printf ("\n], \"ended\": %s, \"crew_enlisted\": %u, \"bomb_carrier\": %d"
			", \"crew_floating\": %d, \"end_stops\": [",
			ended ? "true" : "false", GLOBAL_SIS (CrewEnlisted),
			GET_GAME_STATE (BOMB_CARRIER), crew_floating);
	for (i = 0; i < num_end_stops; ++i)
		printf ("%s%d", i ? ", " : "", end_stops[i]);
	printf ("], \"freed\": [");
	battle_over = 0;
	for (i = 0; i < NUM_SIDES; ++i)
	{
		HSTARSHIP h, next;
		int any = 0;
		printf ("%s[", i ? ", " : "");
		for (h = GetHeadLink (&race_q[i]); h; h = next)
		{
			STARSHIP *s = LockStarShip (&race_q[i], h);
			next = _GetSuccLink (s);
			printf ("%s%u", any++ ? ", " : "", s->crew_level);
		}
		printf ("]");
	}
#ifdef RECORD_DRAW
	printf ("], \"drawn\": [%s\n  ]}\n", drawn.s ? drawn.s : "");
#else
	printf ("]}\n");
#endif
	for (i = 0; i < NUM_SIDES; ++i)
		UninitQueue (&race_q[i]);
	fflush (stdout);
}

static int
bad_input (const char *name, const char *what)
{
	fprintf (stderr, "%s: bad %s\n", name, what);
	return 1;
}

#ifdef RECORD_MELEE
/* ---- A Super Melee battle ---- */

#include "battle_melee.h"

static BattleInputHandlers human_handlers = {
	(BattleFrameInputFunction) side_input, (SelectShipFunction) selectShipHuman, NULL, NULL,
};
static BattleInputHandlers computer_handlers = {
	(BattleFrameInputFunction) side_input, (SelectShipFunction) selectShipComputer, NULL, NULL,
};

int
melee_frame (void)
{	/* the frame the pick is made in: 0 before the first */
	return melee_started ? frame_no + 1 : 0;
}

static void
melee_fight (const char *name, int scale, int fleets[NUM_SIDES][MELEE_FLEET_SIZE])
{
	int i;

	memset (&GlobData, 0, sizeof GlobData);
	GLOBAL (DisplayArray) = DisplayArray;
	GLOBAL (CurrentActivity) = SUPER_MELEE;
	optMeleeScale = scale ? TFB_SCALE_TRILINEAR : TFB_SCALE_STEP;
	optStereoSFX = TRUE;   /* as fight has it */
	GameSounds = sound_bank ("sounds.battle");
	InitStatusOffsets ();
	ResetWinnerStarShip ();   /* Battle's own with the network melee built in */
	SpaceOrg.x = SpaceOrg.y = 0;
	memset (DisplayArray, 0, sizeof DisplayArray);
	for (i = 0; i < NUM_SIDES; ++i)
	{
		InitQueue (&race_q[i], MAX_SHIPS_PER_SIDE, sizeof (STARSHIP));   /* setup.c's */
		inputs[i].handlers = side_control[i] ? &computer_handlers : &human_handlers;
		inputs[i].playerNr = i;
		PlayerInput[i] = &inputs[i];
		PlayerControl[i] = side_control[i]
				? COMPUTER_CONTROL | (STANDARD_RATING << (side_control[i] - 1))
				: HUMAN_CONTROL | STANDARD_RATING;
		frame_input[i] = -1;
	}
	ended = 0;
	crew_floating = 0;
	num_draws = 0;
	frame_scroll_x = frame_scroll_y = 0;
	frame_view = -1;
	printf ("{\"name\": \"%s\", \"stars\": ", name);
	/* The seed UQM takes from the clock (SeedRandomNumbers, as the main
	   menu is left), then StartMelee. */
	TFB_SeedRandom (battle_seed);
	melee_start (fleets);
	printf ("\n], \"ended\": %s, \"crew_floating\": %d, \"end_stops\": [",
			ended ? "true" : "false", crew_floating);
	for (i = 0; i < num_end_stops; ++i)
		printf ("%s%d", i ? ", " : "", end_stops[i]);
	battle_over = 0;
	printf ("], ");
	melee_report ();
	printf ("}\n");
	for (i = 0; i < NUM_SIDES; ++i)
		UninitQueue (&race_q[i]);
	fflush (stdout);
}

/* The melee build's battles, a line each; load_sheets done. */
static int
melee_battles (void)
{
	char name[64];
	unsigned long s;
	int scale, n, i, k;

	melee_init ();
	while (scanf ("%63s %lu %d %d %d", name, &s, &scale, &side_control[0],
			&side_control[1]) == 5)
	{
		int fleets[NUM_SIDES][MELEE_FLEET_SIZE];

		for (i = 0; i < NUM_SIDES; ++i)
		{
			if (side_control[i] < 0 || side_control[i] > 3)
				return bad_input (name, "a side's control");
			for (k = 0; k < MELEE_FLEET_SIZE; ++k)
				if (scanf ("%d", &fleets[i][k]) != 1
						|| (fleets[i][k] != MELEE_NONE && (fleets[i][k] < 0
						|| fleets[i][k] >= NUM_MELEE_SHIPS)))
					return bad_input (name, "a fleet");
		}
		if (!melee_read_picks ())
			return bad_input (name, "the picks");
		if (scanf ("%d", &n) != 1 || n < 0 || n > MAX_STEPS)
			return bad_input (name, "the steps' count (at most MAX_STEPS)");
		num_steps = n;
		total_frames = 0;
		for (i = 0; i < n; ++i)
		{
			if (scanf ("%d %d %d", &step_frames[i], &step_keys[i][0],
					&step_keys[i][1]) != 3)
				return bad_input (name, "a step");
			total_frames += step_frames[i];
		}
		battle_seed = s;
		melee_started = 0;
		melee_fight (name, scale, fleets);
	}
	return 0;
}
#endif

int
main (int argc, char *argv[])
{
	char name[64];
	unsigned long s;
	int scale, runaway, p[NUM_VIEWS], n, i;

	if (argc < 3)
	{
		fprintf (stderr, "usage: battle SHEETS MASKS [SOUNDS]\n");
		return 1;
	}
	load_sheets (argv[1], argv[2]);
	if (argc > 3)
		ship_sound_count = atoi (argv[3]);
	InitQueue (&disp_q, MAX_DISPLAY_ELEMENTS, sizeof (ELEMENT));
#ifdef RECORD_MELEE
	return melee_battles ();
#endif
	while (scanf ("%63s %lu %d %d %d %d %d", name, &s, &scale, &runaway,
			&p[0], &p[1], &p[2]) == 7)
	{
		for (i = 0; i < NUM_VIEWS; ++i)
			planet[i] = &sheet_frames[p[i]][0];
		sis_crew = sis_bomb = 0;
		if (!read_ship (0) || !read_ship (1))
			return bad_input (name, "a ship");
		if (scanf ("%d %d", &fleet_size[0], &fleet_size[1]) != 2
				|| fleet_size[0] < 1 || fleet_size[0] > MAX_SHIPS_PER_SIDE
				|| fleet_size[1] < 1 || fleet_size[1] > MAX_SHIPS_PER_SIDE)
			return bad_input (name, "fleet sizes");
		if (scanf ("%d", &n) != 1 || n < 0 || n > MAX_STEPS)
			return bad_input (name, "the steps' count (at most MAX_STEPS)");
		num_steps = n;
		total_frames = 0;
		for (i = 0; i < n; ++i)
		{
			if (scanf ("%d %d %d", &step_frames[i], &step_keys[i][0],
					&step_keys[i][1]) != 3)
				return bad_input (name, "a step");
			total_frames += step_frames[i];
		}
		if (scanf ("%d", &n) != 1 || n < 0 || n > MAX_EVENTS)
			return bad_input (name, "the events' count (at most MAX_EVENTS)");
		num_events = n;
		for (i = 0; i < n; ++i)
			if (scanf ("%d %d %d %d", &event_frame[i], &event_side[i],
					&event_target[i], &event_crew[i]) != 4)
				return bad_input (name, "an event");
		if (scanf ("%d %d %d %d", &side_control[0], &side_control[1], &earth,
				&shofixti_recruited) != 4
				|| side_control[0] < 0 || side_control[0] > 3
				|| side_control[1] < 0 || side_control[1] > 3
				|| earth < 0 || earth > 1
				|| shofixti_recruited < 0 || shofixti_recruited > 1)
			return bad_input (name, "the sides' control and the story's flags");
		if (scanf ("%d %d %d %d", &side_mask[0], &side_unless[0],
				&side_mask[1], &side_unless[1]) != 4)
			return bad_input (name, "the sides' masks");
		if (scanf ("%d", &last_battle) != 1 || last_battle < 0 || last_battle > 1
				|| (last_battle && (ship_kind[1] != K_RACE
				|| strcmp (races[ship_race[1]].id, "lastbat") != 0
				|| fleet_size[1] != 1)))
			return bad_input (name, "the last battle's flag (1 with the Sa-Matra alone on side 1)");
		battle_seed = s;
		fight (name, scale, runaway);
	}
	return 0;
}
