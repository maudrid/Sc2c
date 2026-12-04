/*
 * Attack on Crateris: record UQM's own system groups, frame by frame
 * (docs/plans/stage-3b.md, item 4).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * Built by tools/extract/golden_uqm.py against the UQM 0.8.0 source. It
 * includes solarsys.c, ipdisp.c, grpinfo.c and state.c (the group files
 * in memory), and is linked with process.c (RedrawQueue's elements and
 * collisions over the content's masks), build.c, globdata.c, clock.c,
 * gameev.c, the generators and every ship's code, as the hyperspace
 * program is. A new game is made as starcon.c makes one
 * (LoadMasterShipList, InitGameStructures, InitGameClock,
 * AddInitialGameEvents, InitGroupInfo), so the fleets and the group
 * files are UQM's own.
 *
 * Each scenario visits systems in turn. A visit: TFB_Random seeded from
 * the visit's seed, then InitSolarSys's steps for a ship arriving from
 * hyperspace (LoadSolarSys, CheckZoomLevel, ValidateOrbits, the
 * generator's initNpcs, ResetSolarSys: InitDisplayList, DoMissions,
 * CheckIntersect), then IP_frame's frames (GameClockTick,
 * ProcessShipControls, CheckShipLocation, the view's change without its
 * drawing, RedrawQueue) with a test pilot's keys. A meeting
 * (START_ENCOUNTER) is followed as UQM's game comes back from a talk
 * without a battle: UninitSolarSys's GetGroupInfo (BattleGroupRef,
 * EncounterGroup), starcon.c's loop zeroing the flagship's velocity
 * (before the encounter and after it), BuildBattle's ESCAPE_COUNTER, then
 * InitSolarSys coming back (CheckZoomLevel, ValidateOrbits,
 * ValidateInnerOrbits, the generator's reinitNpcs, ResetSolarSys). Leaving the system runs
 * endInterPlanetary's uninitNpcs; the date then moves on by the next
 * visit's days (the clock's fields only, no events).
 * random.c is included: TFB_Random notes where each number is drawn (the
 * caller's address; golden_uqm.py names the function).
 *
 * Usage: groups SHEETS MASKS (the sheets: 0 graphics.flagship,
 * 1 graphics.planets, 2 graphics.orbitbackground, 3 graphics.stars).
 *
 * Input on stdin, one scenario per line:
 *   name thrusters jets year month day nstates (state value)...
 *   nfleets (race strength x y)... drone_dead nvisits
 *   (star seed days ngoals (kind arg frames)... nmeetings
 *    (status seed ncrews (crew)...)...)...
 * states by number: 0 PROBE_MESSAGE_DELIVERED, 1 SLYLANDRO_MULTIPLIER,
 * 2 UTWIG_SUPOX_MISSION, 3 STARBASE_AVAILABLE, 4 KOHR_AH_FRENZY,
 * 5 URQUAN_MESSED_UP. drone_dead: the drone's
 * own group made (URQUAN_PROBE_GRPOFFS0) with no ships, as if it had gone.
 * Goals: 0 a planet (arg; done on entering its inner system), 1 the
 * nearest group drawn (done on meeting it), 2 wait (no keys), 3 out of
 * the system (done on leaving it), 4 away from the nearest group drawn,
 * 5 the middle of the screen (an inner system's planet: done in orbit),
 * 6 the Talking Pet used (done at once, its frames unused: arg 1 its talk
 * compels the Ur-Quan, URQUAN_MESSED_UP, as compel_urquan's way out),
 * 7 a point on the screen (arg x * 1000 + y; done within 4 pixels of it),
 * 8 a moon of the inner system's planet (arg its index; done in orbit);
 * each for at most its frames.
 *
 * The Talking Pet used (endgame item 1): a frame recorded as it's used
 * (no IP_frame: the Devices menu's), then devices.c's TALKING_PET_DEVICE
 * in a system (EncounterGroup 0; with groups, SHIP_TO_COMPEL and the
 * groups put aside: PutGroupInfo (GROUPS_RANDOM, GROUP_SAVE_IP),
 * ReinitQueue; at the Sa-Matra READY_TO_CONFUSE_URQUAN), its talk's
 * writes (talkpet.c: SHIP_TO_COMPEL 0, URQUAN_MESSED_UP by arg), and the
 * game coming back from it as from a meeting but with no group read,
 * ESCAPE_COUNTER as it was (comm.c's fake load keeps it) and the
 * flagship's velocity kept (starcon.c's loop doesn't zero it under
 * CHECK_LOAD).
 *
 * A visit's meetings, in turn (stage 3b-1 item 5; a meeting past them
 * is a talk without a battle): status 0 a talk without a battle, 1 a
 * battle: then the group's ships (npc_built_ship_q, as GetGroupInfo read
 * them) as the battle left them (UpdateShipFragCrew: each crew given, -1
 * leaving a ship's as it is, 0 one destroyed; ships past those given as
 * they are), UninitEncounter (EncounterRace the first ship's race, the
 * destroyed ships gone), and TFB_Random seeded from seed (Battle's), as
 * the game comes back from it.
 *
 * Entering orbit (CheckShipLocation's enterOrbital) is followed as the
 * systems program's flights follow it: back to flight at once, as
 * EnterPlanetOrbit comes back (the orbit itself left out). At the
 * Sa-Matra's moon (endgame item 2) gensam.c's generateOrbital runs
 * first: the groups put aside, its talk (InitCommunication's stand-in:
 * BuildBattle's EncounterRace and ESCAPE_COUNTER, then the visit's next
 * meeting's end, as a meeting's), the groups back, and no reinitNpcs.
 *
 * Output: one JSON object per scenario, "visits": each [star, frames];
 * a frame recorded after RedrawQueue:
 *   [keys, facing, ip_location x, y, ShipStamp x, y, zoom radius,
 *    inner planet or -1, event (0, 1 met, 2 left the system, 3 orbit,
 *    4 the Talking Pet used), [draws], seed, [element order: group_id...],
 *    [groups]]
 * a group [group_id, race_id, sys_loc, task, dest_loc, orbit_pos,
 *   group_counter, in_system, loc x, y, element]
 * an element null or [state_flags, life_span, thrust_wait, TravelAngle,
 *   vector w, h, fract w, h, error w, h, incr w, h, current x, y,
 *   next x, y (display units, the space's offset taken out), primitive]
 * and the met frame's group_id met and its ships as GetGroupInfo read
 * them for the encounter, [[crew_level, captains_name_index]...].
 */

#include "uqm/planets/solarsys.c"
#include "uqm/ipdisp.c"
#include "uqm/grpinfo.c"
#include "uqm/state.c"
#include "uqm/master.h"
#include "uqm/gameev.h"
#include "libs/graphics/drawable.h"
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

extern void AddInitialGameEvents (void);
extern STAR_DESC starmap_array[];
extern const PlanetFrame planet_array[];

int ScreenWidth = 320, ScreenHeight = 240;
static SOLARSYS_STATE SolarSysState;   /* ExploreSolarSys' */
int optMeleeScale;
BOOLEAN optStereoSFX;
int optWhichMenu;
QUEUE race_q[NUM_PLAYERS];
QUEUE disp_q;
BYTE PlayerControl[NUM_PLAYERS];
CONTROL_TEMPLATE PlayerControls[NUM_TEMPLATES];
CONTROLLER_INPUT_STATE CurrentInputState, PulsedInputState;
static char status_context[64], space_context[64], screen_context[64], off_context[64];
CONTEXT StatusContext = (CONTEXT) status_context;
CONTEXT SpaceContext = (CONTEXT) space_context;
CONTEXT ScreenContext = (CONTEXT) screen_context;
CONTEXT OffScreenContext = (CONTEXT) off_context;
FRAME Screen;
FONT StarConFont, TinyFont, MicroFont;
unsigned char _GraphicsStatusFlags = 1 << 2;
ACTIVITY LastActivity, NextActivity;
FRAME FlagStatFrame, MiscDataFrame, FontGradFrame, StatusFrame;
STRING GameStrings;
SOUND GameSounds;
MUSIC_REF SpaceMusic;
POINT SpaceOrg;                 /* hyper.c's: the battle space's origin */
BYTE battle_counter[NUM_SIDES];   /* battle.c's: no sides in a system */

STRING SetAbsStringTableIndex (STRING t, COUNT i) { (void) i; return t; }
STRINGPTR GetStringAddress (STRING s) { (void) s; return (STRINGPTR) ""; }

void *HMalloc (size_t size) { return malloc (size); }
void *HCalloc (size_t size) { return calloc (1, size); }
void HFree (void *p) { free (p); }
Mutex CreateMutex_Core (const char *name, DWORD syncClass) { (void) name; (void) syncClass; return (Mutex) 1; }
void LockMutex (Mutex m) { (void) m; }
void UnlockMutex (Mutex m) { (void) m; }
void DestroyMutex (Mutex m) { (void) m; }

SoundPosition
CalcSoundPosition (ELEMENT *ElementPtr)
{
	SoundPosition pos;
	(void) ElementPtr;
	memset (&pos, 0, sizeof pos);
	return pos;
}

/* ---- Sheets: real DRAWABLE_DESCs and FRAME_DESCs, indexed by pixmap.c ---- */

#define MAX_SHEETS 8
#define MAX_FRAMES 128
static DRAWABLE_DESC sheet_drawables[MAX_SHEETS];
static FRAME_DESC sheet_frames[MAX_SHEETS][MAX_FRAMES];
static char sheet_names[MAX_SHEETS][96];
static int num_sheets;

typedef struct { int w, h; unsigned char *bits; } Mask;
static Mask sheet_masks[MAX_SHEETS][MAX_FRAMES];

void *
LoadGraphicInstance (RESOURCE res)
{
	(void) res;
	return NULL;
}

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

#define MAX_DRAWS 8192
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

/* ---- The ships (the master list's, as the hyperspace program has them) ---- */

extern RACE_DESC *init_androsynth (void), *init_arilou (void),
		*init_black_urquan (void), *init_chenjesu (void), *init_chmmr (void),
		*init_druuge (void), *init_human (void), *init_ilwrath (void),
		*init_melnorme (void), *init_mmrnmhrm (void), *init_mycon (void),
		*init_orz (void), *init_pkunk (void), *init_shofixti (void),
		*init_slylandro (void), *init_spathi (void), *init_supox (void),
		*init_syreen (void), *init_thraddash (void), *init_umgah (void),
		*init_urquan (void), *init_utwig (void), *init_vux (void),
		*init_yehat (void), *init_zoqfotpik (void), *init_probe (void),
		*init_sis (void);

RACE_DESC *
load_ship (SPECIES_ID SpeciesID, BOOLEAN LoadBattleData)
{
	RACE_DESC *(*init) (void) = NULL;
	RACE_DESC *RDPtr;

	(void) LoadBattleData;
	switch (SpeciesID)
	{
		case ARILOU_ID: init = init_arilou; break;
		case CHMMR_ID: init = init_chmmr; break;
		case EARTHLING_ID: init = init_human; break;
		case ORZ_ID: init = init_orz; break;
		case PKUNK_ID: init = init_pkunk; break;
		case SHOFIXTI_ID: init = init_shofixti; break;
		case SPATHI_ID: init = init_spathi; break;
		case SUPOX_ID: init = init_supox; break;
		case THRADDASH_ID: init = init_thraddash; break;
		case UTWIG_ID: init = init_utwig; break;
		case VUX_ID: init = init_vux; break;
		case YEHAT_ID: init = init_yehat; break;
		case MELNORME_ID: init = init_melnorme; break;
		case DRUUGE_ID: init = init_druuge; break;
		case ILWRATH_ID: init = init_ilwrath; break;
		case MYCON_ID: init = init_mycon; break;
		case SLYLANDRO_ID: init = init_slylandro; break;
		case UMGAH_ID: init = init_umgah; break;
		case UR_QUAN_ID: init = init_urquan; break;
		case ZOQFOTPIK_ID: init = init_zoqfotpik; break;
		case SYREEN_ID: init = init_syreen; break;
		case KOHR_AH_ID: init = init_black_urquan; break;
		case ANDROSYNTH_ID: init = init_androsynth; break;
		case CHENJESU_ID: init = init_chenjesu; break;
		case MMRNMHRM_ID: init = init_mmrnmhrm; break;
		case UR_QUAN_PROBE_ID: init = init_probe; break;
		case SIS_SHIP_ID: init = init_sis; break;
		default:
			fprintf (stderr, "load_ship: no ship %d here\n", (int) SpeciesID);
			exit (1);
	}
	RDPtr = malloc (sizeof (RACE_DESC));
	*RDPtr = *init ();
	RDPtr->ship_info.icons = NULL;
	RDPtr->ship_info.melee_icon = NULL;
	RDPtr->ship_info.race_strings = NULL;
	return RDPtr;
}

void
free_ship (RACE_DESC *RaceDescPtr, BOOLEAN FreeIconData,
		BOOLEAN FreeBattleData)
{
	(void) FreeIconData; (void) FreeBattleData;
	free (RaceDescPtr);
}

/* ---- The pilot ---- */

enum { GOAL_PLANET, GOAL_GROUP, GOAL_WAIT, GOAL_EXIT, GOAL_AWAY, GOAL_CENTER, GOAL_PET, GOAL_POINT, GOAL_MOON };
enum { INPUT_LEFT = 1, INPUT_RIGHT = 2, INPUT_THRUST = 4 };
enum { EV_NONE, EV_MET, EV_LEFT, EV_ORBIT, EV_PET };

#define LOC_OFFX ((COORD)(LOG_SPACE_WIDTH >> 1) - (LOG_SPACE_WIDTH >> (MAX_REDUCTION + 1)))
#define LOC_OFFY ((COORD)(LOG_SPACE_HEIGHT >> 1) - (LOG_SPACE_HEIGHT >> (MAX_REDUCTION + 1)))

static void
set_input (int input)
{
	CurrentInputState.key[PlayerControls[0]][KEY_UP] = (input & INPUT_THRUST) != 0;
	CurrentInputState.key[PlayerControls[0]][KEY_LEFT] = (input & INPUT_LEFT) != 0;
	CurrentInputState.key[PlayerControls[0]][KEY_RIGHT] = (input & INPUT_RIGHT) != 0;
}

/* The element of a group (by its StarShip pointer) in the display list. */
static ELEMENT *
group_element (IP_GROUP *g, HELEMENT *ph)
{
	HELEMENT h, hn;
	for (h = GetHeadElement (); h; h = hn)
	{
		ELEMENT *e;
		void *who;
		LockElement (h, &e);
		hn = GetSuccElement (e);
		GetElementStarShip (e, &who);
		if (who == g)
		{
			if (ph)
				*ph = h;
			return e;
		}
	}
	return NULL;
}

/* The nearest group drawn in the flagship's view, on the screen. */
static int
nearest_group (POINT *pt)
{
	HIPGROUP h, hn;
	long best = -1;
	for (h = GetHeadLink (&GLOBAL (ip_group_q)); h; h = hn)
	{
		IP_GROUP *g = LockIpGroup (&GLOBAL (ip_group_q), h);
		ELEMENT *e;
		hn = _GetSuccLink (g);
		e = group_element (g, NULL);
		if (e && GetPrimType (&DisplayArray[e->PrimIndex]) == STAMP_PRIM)
		{
			POINT p;
			long dx, dy, d;
			p.x = (e->next.location.x - LOC_OFFX) >> 2;
			p.y = (e->next.location.y - LOC_OFFY) >> 2;
			dx = p.x - GLOBAL (ShipStamp.origin.x);
			dy = p.y - GLOBAL (ShipStamp.origin.y);
			d = dx * dx + dy * dy;
			if (best < 0 || d < best)
			{
				best = d;
				*pt = p;
			}
		}
	}
	return best >= 0;
}

static int
steer (POINT target, int away)
{
	POINT ship = GLOBAL (ShipStamp.origin);
	COUNT facing = GetFrameIndex (GLOBAL (ShipStamp.frame)), want;
	int diff;
	if (away)
	{
		target.x = ship.x - (target.x - ship.x);
		target.y = ship.y - (target.y - ship.y);
	}
	want = NORMALIZE_FACING (ANGLE_TO_FACING (ARCTAN (target.x - ship.x,
			target.y - ship.y)));
	diff = (int) NORMALIZE_FACING (want - facing);
	if (diff == 0)
		return INPUT_THRUST;
	if (diff <= 8)
		return INPUT_RIGHT | (diff <= 1 ? INPUT_THRUST : 0);
	return INPUT_LEFT | (diff >= 15 ? INPUT_THRUST : 0);
}

static int
pilot (int kind, int arg)
{
	POINT target;
	switch (kind)
	{
		case GOAL_PLANET:
			if (playerInInnerSystem ())
			{	/* out first */
				target.x = GLOBAL (ShipStamp.origin.x) * 3 - SIS_SCREEN_WIDTH;
				target.y = GLOBAL (ShipStamp.origin.y) * 3 - SIS_SCREEN_HEIGHT;
				return steer (target, 0);
			}
			return steer (pSolarSysState->PlanetDesc[arg].image.origin, 0);
		case GOAL_GROUP:
			if (!nearest_group (&target))
				return 0;
			return steer (target, 0);
		case GOAL_AWAY:
			if (!nearest_group (&target))
				return 0;
			return steer (target, 1);
		case GOAL_CENTER:
			target.x = SIS_SCREEN_WIDTH >> 1;
			target.y = SIS_SCREEN_HEIGHT >> 1;
			return steer (target, 0);
		case GOAL_POINT:
			target.x = arg / 1000;
			target.y = arg % 1000;
			return steer (target, 0);
		case GOAL_MOON:
			if (!playerInInnerSystem ())
				return 0;
			return steer (pSolarSysState->MoonDesc[arg].image.origin, 0);
		case GOAL_EXIT:
			target.x = GLOBAL (ShipStamp.origin.x)
					+ (GLOBAL (ShipStamp.origin.x) - (SIS_SCREEN_WIDTH >> 1)) * 8;
			target.y = GLOBAL (ShipStamp.origin.y)
					+ (GLOBAL (ShipStamp.origin.y) - (SIS_SCREEN_HEIGHT >> 1)) * 8 - 1;
			return steer (target, 0);
		default:
			return 0;
	}
}

/* ---- Recording ---- */

static int first_frame;

static void
record (int keys, int event)
{
	HIPGROUP h, hn;
	HELEMENT he, hen;
	int i, any = 0;

	printf ("%s\n  [%d, %d, %d, %d, %d, %d, %d, %d, %d, [", first_frame ? "" : ",",
			keys, GetFrameIndex (GLOBAL (ShipStamp.frame)),
			GLOBAL (ip_location.x), GLOBAL (ip_location.y),
			GLOBAL (ShipStamp.origin.x), GLOBAL (ShipStamp.origin.y),
			pSolarSysState->SunDesc[0].radius,
			playerInInnerSystem () ? (int) planetIndex (pSolarSysState,
			pSolarSysState->pOrbitalDesc) : -1, event);
	first_frame = 0;
	if (num_draws > MAX_DRAWS)
	{
		fprintf (stderr, "too many draws in a frame\n");
		exit (1);
	}
	for (i = 0; i < num_draws; ++i)
		printf ("%s%lu", i ? ", " : "", (unsigned long) draws[i]);
	num_draws = 0;
	printf ("], %lu, [", (unsigned long) seed);
	for (he = GetHeadElement (); he; he = hen)
	{
		ELEMENT *e;
		IP_GROUP *g;
		LockElement (he, &e);
		hen = GetSuccElement (e);
		GetElementStarShip (e, &g);
		if (g)
			printf ("%s%d", any++ ? ", " : "", g->group_id);
	}
	printf ("], [");
	any = 0;
	for (h = GetHeadLink (&GLOBAL (ip_group_q)); h; h = hn)
	{
		IP_GROUP *g = LockIpGroup (&GLOBAL (ip_group_q), h);
		ELEMENT *e;
		hn = _GetSuccLink (g);
		printf ("%s[%d, %d, %d, %d, %d, %d, %u, %d, %d, %d, ", any++ ? ", " : "",
				g->group_id, g->race_id, g->sys_loc, g->task, g->dest_loc,
				g->orbit_pos, g->group_counter, g->in_system, g->loc.x, g->loc.y);
		e = group_element (g, NULL);
		if (!e)
			printf ("null]");
		else
			printf ("[%u, %u, %u, %u, %d, %d, %d, %d, %d, %d, %d, %d, "
					"%d, %d, %d, %d, %d]]",
					e->state_flags, e->life_span, e->thrust_wait,
					e->velocity.TravelAngle,
					e->velocity.vector.width, e->velocity.vector.height,
					e->velocity.fract.width, e->velocity.fract.height,
					e->velocity.error.width, e->velocity.error.height,
					e->velocity.incr.width, e->velocity.incr.height,
					(e->current.location.x - LOC_OFFX) >> 2,
					(e->current.location.y - LOC_OFFY) >> 2,
					(e->next.location.x - LOC_OFFX) >> 2,
					(e->next.location.y - LOC_OFFY) >> 2,
					GetPrimType (&DisplayArray[e->PrimIndex]));
	}
	printf ("]");
	if (event == EV_MET)
		printf (", %d", EncounterGroup);   /* closed by come_back, with the ships read */
	else
		printf ("]");
}

/* IP_frame without the drawing: the view's change is ValidateOrbits and
 * ValidateInnerOrbits (DrawInnerSystem's, DrawOuterSystem's), and
 * ScaleSystem's XFormIPLoc. */
static void
ip_frame (void)
{
	BOOLEAN locChange;
	SIZE newRadius;

	GameClockTick ();
	ProcessShipControls ();
	locChange = CheckShipLocation (&newRadius);
	if (locChange)
	{
		if (playerInInnerSystem ())
			ValidateInnerOrbits ();
		else if (pSolarSysState->SunDesc[0].radius == newRadius)
			ValidateOrbits ();
		else
		{
			pSolarSysState->SunDesc[0].radius = newRadius;
			XFormIPLoc (&GLOBAL (ip_location), &GLOBAL (ShipStamp.origin), TRUE);
			ValidateOrbits ();
		}
	}
	RedrawQueue (FALSE);
}

/* InitSolarSys for a ship arriving from hyperspace, its drawing left out. */
static void
enter_system (int star, DWORD s)
{
	memset (&SolarSysState, 0, sizeof SolarSysState);
	pSolarSysState = &SolarSysState;
	CurStarDescPtr = &star_array[star];
	SolarSysState.genFuncs = getGenerateFunctions (CurStarDescPtr->Index);
	GLOBAL (ShipFacing) = 0;
	GLOBAL (ip_planet) = 0;
	GLOBAL (in_orbit) = 0;
	GLOBAL (autopilot.x) = ~0;
	GLOBAL (autopilot.y) = ~0;
	memset (&GLOBAL (velocity), 0, sizeof (GLOBAL (velocity)));
	GLOBAL (CurrentActivity) = IN_INTERPLANETARY;
	GLOBAL (ShipStamp.origin.x) = SIS_SCREEN_WIDTH >> 1;
	GLOBAL (ShipStamp.origin.y) = SIS_SCREEN_HEIGHT - 2;
	GLOBAL (ip_location) = displayToLocation (GLOBAL (ShipStamp.origin),
			MAX_ZOOM_RADIUS);
	LoadSolarSys ();
	CheckZoomLevel ();
	ValidateOrbits ();
	TFB_SeedRandom (s);
	num_draws = 0;
	EncounterRace = -1;
	EncounterGroup = 0;
	GLOBAL (BattleGroupRef) = 0;
	ReinitQueue (&GLOBAL (ip_group_q));
	ReinitQueue (&GLOBAL (npc_built_ship_q));
	(*pSolarSysState->genFuncs->initNpcs) (pSolarSysState);
	ResetSolarSys ();
}

/* A visit's meetings' ends (see the input above). */
#define MAX_MEETINGS 8
static int meet_status[MAX_MEETINGS], meet_crews[MAX_MEETINGS][MAX_SHIPS_PER_SIDE],
		meet_ncrews[MAX_MEETINGS], num_meetings, meeting_no;
static unsigned long meet_seed[MAX_MEETINGS];

/* After a meeting: a talk without a battle, or a battle as the visit's
 * meeting says. */
static void reenter_system (void);
static void end_meeting (void);

static void
come_back (void)
{
	HSHIPFRAG hs, hsn;
	int any = 0;

	/* UninitSolarSys */
	FreeSolarSys ();
	if (EncounterGroup)
		GetGroupInfo (GLOBAL (BattleGroupRef), EncounterGroup);
	/* the met frame's ships as read */
	printf (", [");
	for (hs = GetHeadLink (&GLOBAL (npc_built_ship_q)); hs; hs = hsn)
	{
		SHIP_FRAGMENT *FragPtr = LockShipFrag (&GLOBAL (npc_built_ship_q), hs);
		hsn = _GetSuccLink (FragPtr);
		printf ("%s[%d, %d]", any++ ? ", " : "", FragPtr->crew_level,
				FragPtr->captains_name_index);
		UnlockShipFrag (&GLOBAL (npc_built_ship_q), hs);
	}
	printf ("]]");
	/* starcon.c's loop before RaceCommunication and after it (no CHECK_LOAD
	 * in a meeting with a group): the flagship's velocity zeroed */
	ZeroVelocityComponents (&GLOBAL (velocity));
	/* RaceCommunication's BuildBattle */
	SET_GAME_STATE (ESCAPE_COUNTER, 110);
	end_meeting ();
	reenter_system ();
}

/* The visit's next meeting ends: a battle (status 1) as the battle left
 * the ships, UninitEncounter's EncounterRace (the first ship's race) and
 * the destroyed gone, then Battle's TFB_Random; otherwise a talk. */
static void
end_meeting (void)
{
	if (meeting_no < num_meetings && meet_status[meeting_no])
	{
		int m = meeting_no, k = 0;
		HSHIPFRAG h, hn;
		/* the battle's end: UpdateShipFragCrew, then UninitEncounter */
		for (h = GetHeadLink (&GLOBAL (npc_built_ship_q)); h; h = hn, ++k)
		{
			SHIP_FRAGMENT *FragPtr = LockShipFrag (&GLOBAL (npc_built_ship_q), h);
			hn = _GetSuccLink (FragPtr);
			if (k == 0)
				EncounterRace = FragPtr->race_id;
			if (k < meet_ncrews[m] && meet_crews[m][k] >= 0)
				FragPtr->crew_level = meet_crews[m][k];
			if (FragPtr->crew_level == 0)
			{
				UnlockShipFrag (&GLOBAL (npc_built_ship_q), h);
				RemoveQueue (&GLOBAL (npc_built_ship_q), h);
				FreeShipFrag (&GLOBAL (npc_built_ship_q), h);
				continue;
			}
			UnlockShipFrag (&GLOBAL (npc_built_ship_q), h);
		}
		/* Battle seeds TFB_Random */
		TFB_SeedRandom (meet_seed[m]);
		num_draws = 0;
	}
	++meeting_no;
}

/* comm.c's InitCommunication, as gensam.c's touch of the Sa-Matra calls
 * it (the Ur-Quan's talk, endgame item 2; the Yehat rebels' after the
 * six are destroyed isn't recorded): BuildBattle (NPC_PLAYER_NUM)
 * (EncounterRace -1, ESCAPE_COUNTER), GLOBAL_FLAGS_AND_DATA cleared, and
 * the visit's next meeting's end (a battle's UninitEncounter). */
COUNT
InitCommunication (CONVERSATION which_comm)
{
	(void) which_comm;
	EncounterRace = -1;
	SET_GAME_STATE (ESCAPE_COUNTER, 110);
	SET_GAME_STATE (GLOBAL_FLAGS_AND_DATA, 0);
	end_meeting ();
	return 0;
}

/* ExploreSolarSys again after a meeting or a talk: a new SOLARSYS_STATE,
 * InitSolarSys coming back (reinitNpcs), ResetSolarSys. */
static void
reenter_system (void)
{
	GLOBAL (CurrentActivity) &= ~START_ENCOUNTER;
	memset (&SolarSysState, 0, sizeof SolarSysState);
	SolarSysState.genFuncs = getGenerateFunctions (CurStarDescPtr->Index);
	LoadSolarSys ();
	CheckZoomLevel ();
	ValidateOrbits ();
	if (playerInInnerSystem ())
		ValidateInnerOrbits ();
	(*pSolarSysState->genFuncs->reinitNpcs) (pSolarSysState);
	ResetSolarSys ();
}

/* The Talking Pet used in the system (devices.c's TALKING_PET_DEVICE, out
 * of a planet's orbit), its talk's writes (talkpet.c's Intro and
 * ExitConversation: compel_urquan's way out sets URQUAN_MESSED_UP), and
 * the game coming back from it (comm.c's fake load: ESCAPE_COUNTER kept). */
static void
use_pet (int compel)
{
	GLOBAL (CurrentActivity) |= START_ENCOUNTER;
	SET_GAME_STATE (GLOBAL_FLAGS_AND_DATA, 0);
	EncounterGroup = 0;
	if (GetHeadLink (&GLOBAL (ip_group_q)))
	{
		SET_GAME_STATE (SHIP_TO_COMPEL, 1);

		PutGroupInfo (GROUPS_RANDOM, GROUP_SAVE_IP);
		ReinitQueue (&GLOBAL (ip_group_q));
	}
	if (CurStarDescPtr->Index == SAMATRA_DEFINED)
		SET_GAME_STATE (READY_TO_CONFUSE_URQUAN, 1);
	/* UninitSolarSys */
	FreeSolarSys ();
	/* the Pet's talk */
	SET_GAME_STATE (SHIP_TO_COMPEL, 0);
	SET_GAME_STATE (READY_TO_CONFUSE_URQUAN, 0);
	if (compel)
		SET_GAME_STATE (URQUAN_MESSED_UP, 1);
	SET_GAME_STATE (GLOBAL_FLAGS_AND_DATA, 0);
	reenter_system ();
}

/* What EnterPlanetOrbit does around the orbit itself, to come back to
 * the flight (the orbit, its menus and generateOrbital left out), as the
 * systems program's flights do; but the Sa-Matra's generateOrbital run
 * (gensam.c: the touch of the Sa-Matra, the groups put aside and its talk,
 * InitCommunication's stand-in, then the groups back), with no reinitNpcs
 * after it. */
static void
return_from_orbit (void)
{
	if (worldIsMoon (pSolarSysState, pSolarSysState->pOrbitalDesc))
		GLOBAL (ShipStamp.origin) = pSolarSysState->pOrbitalDesc->image.origin;
	else
	{
		GLOBAL (ShipStamp.origin.x) = SIS_SCREEN_WIDTH >> 1;
		GLOBAL (ShipStamp.origin.y) = SIS_SCREEN_HEIGHT >> 1;
	}
	FreeSolarSys ();
	if (CurStarDescPtr->Index == SAMATRA_DEFINED
			&& matchWorld (pSolarSysState, pSolarSysState->pOrbitalDesc, 4, 0))
		(*pSolarSysState->genFuncs->generateOrbital) (pSolarSysState,
				pSolarSysState->pOrbitalDesc);
	LoadSolarSys ();
	CheckZoomLevel ();
	ValidateOrbits ();
	ValidateInnerOrbits ();
	ResetSolarSys ();
	pSolarSysState->InOrbit = FALSE;
}

static void
leave_system (void)
{
	FreeSolarSys ();
	GLOBAL (CurrentActivity) &= ~END_INTERPLANETARY;
	(*pSolarSysState->genFuncs->uninitNpcs) (pSolarSysState);
	SET_GAME_STATE (USED_BROADCASTER, 0);
}

/* clock.c's DaysInMonth (static there). */
static int
days_in_month (int month, int year)
{
	static const int days[] = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
	if (month == 2 && (year & 3) == 0 && (year % 100 != 0 || year % 400 == 0))
		return 29;
	return days[month - 1];
}

static void
add_days (int days)
{
	while (days-- > 0)
	{
		if (++GLOBAL (GameClock.day_index) > days_in_month (
				GLOBAL (GameClock.month_index), GLOBAL (GameClock.year_index)))
		{
			GLOBAL (GameClock.day_index) = 1;
			if (++GLOBAL (GameClock.month_index) > 12)
			{
				GLOBAL (GameClock.month_index) = 1;
				++GLOBAL (GameClock.year_index);
			}
		}
	}
}

/* ---- A scenario ---- */

static int
bad_input (const char *name, const char *what)
{
	fprintf (stderr, "%s: bad %s\n", name, what);
	return 1;
}

#define MAX_GOALS 64

int
main (int argc, char *argv[])
{
	char name[64];
	int thrusters, jets, year, month, day, n, i;

	if (argc < 3)
	{
		fprintf (stderr, "usage: groups SHEETS MASKS\n");
		return 1;
	}
	load_sheets (argv[1], argv[2]);
	InitQueue (&disp_q, MAX_DISPLAY_ELEMENTS, sizeof (ELEMENT));
	star_array = starmap_array;
	PlanData = planet_array;
	LoadMasterShipList (NULL);
	SISIPFrame = &sheet_frames[0][0];
	OrbitalFrame = &sheet_frames[1][0];
	SpaceJunkFrame = &sheet_frames[2][0];
	stars_in_space = &sheet_frames[3][0];
	SunFrame = &sheet_frames[4][0];
	SysGenRNG = RandomContext_New ();
	while (scanf ("%63s %d %d %d %d %d", name, &thrusters, &jets, &year,
			&month, &day) == 6)
	{
		int nvisits, v, drone_dead;

		memset (&GlobData, 0, sizeof GlobData);
		GLOBAL (DisplayArray) = DisplayArray;
		InitGameStructures ();
		InitGameClock ();
		AddInitialGameEvents ();
		InitGroupInfo (TRUE);
		GLOBAL (GameClock.year_index) = year;
		GLOBAL (GameClock.month_index) = month;
		GLOBAL (GameClock.day_index) = day;
		GLOBAL (GameClock.day_in_ticks) = 30000;
		GLOBAL (GameClock.tick_count) = 30000;
		for (i = 0; i < NUM_DRIVE_SLOTS; ++i)
			GLOBAL_SIS (DriveSlots[i]) = i < thrusters ? FUSION_THRUSTER
					: EMPTY_SLOT + 0;
		for (i = 0; i < NUM_JET_SLOTS; ++i)
			GLOBAL_SIS (JetSlots[i]) = i < jets ? TURNING_JETS
					: EMPTY_SLOT + 1;
		if (scanf ("%d", &n) != 1 || n < 0)
			return bad_input (name, "the states' count");
		for (i = 0; i < n; ++i)
		{
			int st, val;
			if (scanf ("%d %d", &st, &val) != 2)
				return bad_input (name, "a state");
			switch (st)
			{
				case 0: SET_GAME_STATE (PROBE_MESSAGE_DELIVERED, val); break;
				case 1: SET_GAME_STATE (SLYLANDRO_MULTIPLIER, val); break;
				case 2: SET_GAME_STATE (UTWIG_SUPOX_MISSION, val); break;
				case 3: SET_GAME_STATE (STARBASE_AVAILABLE, val); break;
				case 4: SET_GAME_STATE (KOHR_AH_FRENZY, val); break;
				case 5: SET_GAME_STATE (URQUAN_MESSED_UP, val); break;
				default: return bad_input (name, "a state's number");
			}
		}
		if (scanf ("%d", &n) != 1 || n < 0)
			return bad_input (name, "the fleets' count");
		for (i = 0; i < n; ++i)
		{
			int race, strength, fx, fy;
			HFLEETINFO hf;
			FLEET_INFO *fp;
			if (scanf ("%d %d %d %d", &race, &strength, &fx, &fy) != 4)
				return bad_input (name, "a fleet");
			hf = GetStarShipFromIndex (&GLOBAL (avail_race_q), race);
			fp = LockFleetInfo (&GLOBAL (avail_race_q), hf);
			fp->actual_strength = strength;
			fp->loc.x = fx;
			fp->loc.y = fy;
			UnlockFleetInfo (&GLOBAL (avail_race_q), hf);
		}
		if (scanf ("%d %d", &drone_dead, &nvisits) != 2)
			return bad_input (name, "the visits' count");
		if (drone_dead)
		{
			DWORD offs = PutGroupInfo (GROUPS_ADD_NEW, 1);
			SET_GAME_STATE_32 (URQUAN_PROBE_GRPOFFS0, offs);
		}
		printf ("{\"name\": \"%s\", \"visits\": [", name);
		for (v = 0; v < nvisits; ++v)
		{
			int star, days, ngoals, g, frame, goal_frames = 0;
			unsigned long s;
			int kinds[MAX_GOALS], args[MAX_GOALS], limits[MAX_GOALS];
			if (scanf ("%d %lu %d %d", &star, &s, &days, &ngoals) != 4
					|| ngoals < 0 || ngoals > MAX_GOALS)
				return bad_input (name, "a visit");
			for (g = 0; g < ngoals; ++g)
				if (scanf ("%d %d %d", &kinds[g], &args[g], &limits[g]) != 3)
					return bad_input (name, "a goal");
			if (scanf ("%d", &num_meetings) != 1 || num_meetings < 0
					|| num_meetings > MAX_MEETINGS)
				return bad_input (name, "the meetings' count");
			for (g = 0; g < num_meetings; ++g)
			{
				int k;
				if (scanf ("%d %lu %d", &meet_status[g], &meet_seed[g],
						&meet_ncrews[g]) != 3 || meet_ncrews[g] < 0
						|| meet_ncrews[g] > MAX_SHIPS_PER_SIDE)
					return bad_input (name, "a meeting");
				for (k = 0; k < meet_ncrews[g]; ++k)
					if (scanf ("%d", &meet_crews[g][k]) != 1)
						return bad_input (name, "a meeting's crew");
			}
			meeting_no = 0;
			add_days (days);
			printf ("%s\n [%d, [", v ? "," : "", star);
			first_frame = 1;
			enter_system (star, s);
			for (g = 0, frame = 0; g < ngoals && frame < 20000; ++frame)
			{
				int keys, event = EV_NONE;
				if (kinds[g] == GOAL_PET)
				{	/* from the Devices menu: no IP_frame */
					record (0, EV_PET);
					use_pet (args[g]);
					++g, goal_frames = 0;
					continue;
				}
				keys = pilot (kinds[g], args[g]);
				set_input (keys);
				ip_frame ();
				if (GLOBAL (CurrentActivity) & START_ENCOUNTER)
					event = EV_MET;
				else if (GLOBAL (CurrentActivity) & END_INTERPLANETARY)
					event = EV_LEFT;
				else if (pSolarSysState->InOrbit)
					event = EV_ORBIT;
				record (keys, event);
				if (event == EV_ORBIT)
					return_from_orbit ();
				++goal_frames;
				if (event == EV_LEFT)
					break;
				if (event == EV_MET)
					come_back ();
				if ((kinds[g] == GOAL_PLANET && playerInInnerSystem ())
						|| (kinds[g] == GOAL_GROUP && event == EV_MET)
						|| ((kinds[g] == GOAL_CENTER || kinds[g] == GOAL_MOON) && event == EV_ORBIT)
						|| (kinds[g] == GOAL_POINT
						&& abs (GLOBAL (ShipStamp.origin.x) - args[g] / 1000) <= 4
						&& abs (GLOBAL (ShipStamp.origin.y) - args[g] % 1000) <= 4)
						|| goal_frames >= limits[g])
					++g, goal_frames = 0;
			}
			if (GLOBAL (CurrentActivity) & END_INTERPLANETARY)
				leave_system ();
			else
			{	/* the visit's goals are done: out of the system at once */
				GLOBAL (CurrentActivity) |= END_INTERPLANETARY;
				leave_system ();
			}
			printf ("]]");
		}
		printf ("\n]}\n");
		fflush (stdout);
	}
	return 0;
}
