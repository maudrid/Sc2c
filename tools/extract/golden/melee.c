/*
 * Attack on Crateris: record UQM's Super Melee teams and their files, for
 * the C# port (docs/plans/stage-6.md, 6d item 1).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * UQM's melee.c and loadmele.c are included whole, for their statics, and
 * UQM's own Melee () runs: it makes the prebuilt teams (InitPreBuilt),
 * lists the team files (LoadTeamList), reads melee.cfg (LoadMeleeConfig)
 * or sets the default setup, takes input until the setup screen is left,
 * and writes melee.cfg (WriteMeleeConfig). The input is this program's:
 * DoInput prints what was read and does the steps given, with the calls
 * the setup screen's keys make. Linked with meleesetup.c, UQM's file
 * library (libs/uio, over a folder of ours as its configuration folder),
 * its directory lists (libs/resource/direct.c) and string tables
 * (libs/strings/strings.c), the ships' master list (master.c, sorted by
 * the names given) and every ship's own code, for its cost. Drawing,
 * sound and the rest do nothing (golden/melee_stubs.c). Built without
 * UQM's network melee, as the other recorders are.
 *
 * HFree frees nothing: MeleeTeam_deserialize frees the team it was given
 * when a file is too short, and FillFileView goes on using it (UQM's
 * bug), so what follows would be undefined.
 *
 * Built with MELEE_MENU it's the first part of golden/meleemenu.c, which
 * drives the setup screen by its keys (6d item 3): this DoInput, the steps
 * and main are left out.
 *
 * Usage: melee DIR STRINGS STEP...
 *   DIR      the configuration folder: "teams" in it, and melee.cfg if any.
 *   STRINGS  a file of names in hex, a line each: the game strings
 *            MELEE_STRING_BASE + 4 to + 8 (the first five prebuilt teams'),
 *            then the ships' (each race's third string), in SPECIES_ID's
 *            order (ARILOU_ID to MMRNMHRM_ID).
 *   STEP     load:SIDE:INDEX  Load's list's entry INDEX taken for a side
 *            file:SIDE:HEX    the same, the entry of the file of that name
 *            save:SIDE        Save (refused for a fleet worth nothing)
 *            name:SIDE:HEX    the team's name entered
 *            ship:SIDE:SLOT:SHIP   a ship put in a slot (255: taken out)
 *
 * Output: one JSON object. A team is [name in hex, [14 ships], value]; a
 * setup [PlayerControl[0], PlayerControl[1], team 0, team 1]. "ships":
 * the master list's [SpeciesID, ship_cost]; "prebuilt": the teams;
 * "opened": the setup as the screen opens; "list": the files' entries as
 * Load's list has them, [file name in hex, team]; "steps": after each
 * step [its result, the setup].
 */

#define MELEESETUP_INTERNAL
#include "supermelee/melee.c"
#include "supermelee/loadmele.c"

#include <sys/stat.h>
#include <stdio.h>
#include <stdlib.h>
#include "libs/strings/strintrn.h"

uio_DirHandle *configDir, *meleeDir;
BYTE PlayerControl[NUM_PLAYERS];
GLOBDATA GlobData;
STRING GameStrings;

void *HMalloc (size_t size) { return malloc (size); }
void *HCalloc (size_t size) { return calloc (1, size); }
void *HRealloc (void *p, size_t size) { return realloc (p, size); }
void HFree (void *p) { (void) p; }

/* ---- The names ---- */

#define NUM_SHIPS_NAMED (LAST_MELEE_ID - ARILOU_ID + 1)
static STRING_TABLE race_tables[NUM_SHIPS_NAMED];

static void
from_hex (char *to, const char *hex)
{
	int i, n = strlen (hex) / 2;
	for (i = 0; i < n; ++i)
	{
		unsigned c;
		sscanf (hex + 2 * i, "%2x", &c);
		to[i] = (char) c;
	}
	to[n] = '\0';
}

static char *
next_name (FILE *f)
{
	char line[1024];
	char *name;

	if (!fgets (line, sizeof line, f))
	{
		fprintf (stderr, "too few names\n");
		exit (1);
	}
	line[strcspn (line, "\n")] = '\0';
	name = malloc (strlen (line) / 2 + 1);
	from_hex (name, line);
	return name;
}

static void
read_names (const char *path)
{
	FILE *f = fopen (path, "r");
	STRING_TABLE table = AllocStringTable (GAMESTR_COUNT, 0);
	int i;

	for (i = 0; i < GAMESTR_COUNT; ++i)
		table->strings[i].data = "";
	for (i = 4; i < MELEE_STRING_COUNT; ++i)
		table->strings[MELEE_STRING_BASE + i].data = next_name (f);
	GameStrings = CaptureStringTable (table);
	for (i = 0; i < NUM_SHIPS_NAMED; ++i)
	{
		race_tables[i] = AllocStringTable (3, 0);
		race_tables[i]->strings[2].data = next_name (f);
	}
	fclose (f);
}

/* ---- The ships, as clock.c's program has them ---- */

extern RACE_DESC *init_androsynth (void), *init_arilou (void),
		*init_black_urquan (void), *init_chenjesu (void), *init_chmmr (void),
		*init_druuge (void), *init_human (void), *init_ilwrath (void),
		*init_melnorme (void), *init_mmrnmhrm (void), *init_mycon (void),
		*init_orz (void), *init_pkunk (void), *init_shofixti (void),
		*init_slylandro (void), *init_spathi (void), *init_supox (void),
		*init_syreen (void), *init_thraddash (void), *init_umgah (void),
		*init_urquan (void), *init_utwig (void), *init_vux (void),
		*init_yehat (void), *init_zoqfotpik (void);

RACE_DESC *
load_ship (SPECIES_ID SpeciesID, BOOLEAN LoadBattleData)
{
	static RACE_DESC *(*const init[NUM_SHIPS_NAMED]) (void) = {
		[ARILOU_ID - ARILOU_ID] = init_arilou,
		[CHMMR_ID - ARILOU_ID] = init_chmmr,
		[EARTHLING_ID - ARILOU_ID] = init_human,
		[ORZ_ID - ARILOU_ID] = init_orz,
		[PKUNK_ID - ARILOU_ID] = init_pkunk,
		[SHOFIXTI_ID - ARILOU_ID] = init_shofixti,
		[SPATHI_ID - ARILOU_ID] = init_spathi,
		[SUPOX_ID - ARILOU_ID] = init_supox,
		[THRADDASH_ID - ARILOU_ID] = init_thraddash,
		[UTWIG_ID - ARILOU_ID] = init_utwig,
		[VUX_ID - ARILOU_ID] = init_vux,
		[YEHAT_ID - ARILOU_ID] = init_yehat,
		[MELNORME_ID - ARILOU_ID] = init_melnorme,
		[DRUUGE_ID - ARILOU_ID] = init_druuge,
		[ILWRATH_ID - ARILOU_ID] = init_ilwrath,
		[MYCON_ID - ARILOU_ID] = init_mycon,
		[SLYLANDRO_ID - ARILOU_ID] = init_slylandro,
		[UMGAH_ID - ARILOU_ID] = init_umgah,
		[UR_QUAN_ID - ARILOU_ID] = init_urquan,
		[ZOQFOTPIK_ID - ARILOU_ID] = init_zoqfotpik,
		[SYREEN_ID - ARILOU_ID] = init_syreen,
		[KOHR_AH_ID - ARILOU_ID] = init_black_urquan,
		[ANDROSYNTH_ID - ARILOU_ID] = init_androsynth,
		[CHENJESU_ID - ARILOU_ID] = init_chenjesu,
		[MMRNMHRM_ID - ARILOU_ID] = init_mmrnmhrm,
	};
	RACE_DESC *RDPtr = malloc (sizeof (RACE_DESC));

	(void) LoadBattleData;
	*RDPtr = *init[SpeciesID - ARILOU_ID] ();
	RDPtr->ship_info.icons = NULL;
	RDPtr->ship_info.melee_icon = NULL;
	RDPtr->ship_info.race_strings = CaptureStringTable (race_tables[SpeciesID - ARILOU_ID]);
	return RDPtr;
}

void
free_ship (RACE_DESC *raceDescPtr, BOOLEAN FreeIconData, BOOLEAN FreeBattleData)
{
	(void) FreeIconData; (void) FreeBattleData;
	if (raceDescPtr->uninit_func != NULL)
		(*raceDescPtr->uninit_func) (raceDescPtr);
}

/* ---- What is recorded ---- */

static void
print_hex (const char *s)
{
	printf ("\"");
	for ( ; *s; ++s)
		printf ("%02x", (unsigned char) *s);
	printf ("\"");
}

static void
print_ships (const MeleeShip *ships)
{
	int i;
	for (i = 0; i < MELEE_FLEET_SIZE; ++i)
		printf ("%s%d", i ? "," : "[", (int) ships[i]);
	printf ("]");
}

static void
print_team (const MeleeTeam *team)
{
	printf ("[");
	print_hex (MeleeTeam_getTeamName (team));
	printf (",");
	print_ships (MeleeTeam_getFleet (team));
	printf (",%u]", (unsigned) MeleeTeam_getValue (team));
}

/* The value is the setup's own (fleetValue), kept as the fleet changes. */
static void
print_setup (const MELEE_STATE *pMS)
{
	int side;
	printf ("[%d,%d", PlayerControl[0], PlayerControl[1]);
	for (side = 0; side < NUM_SIDES; ++side)
	{
		printf (",[");
		print_hex (MeleeSetup_getTeamName (pMS->meleeSetup, side));
		printf (",");
		print_ships (MeleeSetup_getFleet (pMS->meleeSetup, side));
		printf (",%u]", (unsigned) MeleeSetup_getFleetValue (pMS->meleeSetup, side));
	}
	printf ("]");
}

/* options.c's prepareConfigDir and prepareMeleeDir, over a folder of ours. */
static int
open_config (const char *dir)
{
	static uio_AutoMount *autoMount[] = { NULL };
	uio_Repository *repository;

	uio_init ();
	repository = uio_openRepository (0);
	if (!uio_mountDir (repository, "/", uio_FSTYPE_STDIO, NULL, NULL, dir,
			autoMount, uio_MOUNT_TOP, NULL))
		return 0;
	configDir = uio_openDir (repository, "/", 0);
	meleeDir = uio_openDirRelative (configDir, "teams", 0);
	return configDir && meleeDir;
}

#ifndef MELEE_MENU

/* A team of Load's list, 0 if it has no such entry. Asked for twice: when
 * GetFleetByIndex skips files that aren't teams, it takes them off the list
 * but goes on counting them, so the entry after them near the list's end is
 * said not to be there until it's asked for again (UQM's bug: the page
 * drawn first is short, and whole once drawn again). */
static MeleeTeam *
list_entry (MELEE_STATE *pMS, int index)
{
	MeleeTeam *team = MeleeTeam_new ();
	return GetFleetByIndex (pMS, index, team) || GetFleetByIndex (pMS, index, team) ? team : NULL;
}

static const char *
entry_file (MELEE_STATE *pMS, int index)
{
	return GetDirEntryAddress (SetAbsDirEntryTableIndex (pMS->load.dirEntries,
			pMS->load.entryIndices[index - pMS->load.preBuiltCount]));
}

static char **steps;
static int num_steps;

static int
do_step (MELEE_STATE *pMS, const char *step)
{
	int side, a, b, at;

	if (sscanf (step, "load:%d:%d", &side, &a) == 2)
	{	/* DoLoadTeam's select */
		MeleeTeam *team = list_entry (pMS, a);
		return team ? Melee_LocalChange_team (pMS, side, team) : -1;
	}
	at = 0;
	if (sscanf (step, "file:%d:%n", &side, &at) >= 1 && at)
	{
		char file[NAME_MAX];
		MeleeTeam *team;
		from_hex (file, step + at);
		for (a = pMS->load.preBuiltCount; (team = list_entry (pMS, a)) != NULL; ++a)
			if (!strcmp (entry_file (pMS, a), file))
				return Melee_LocalChange_team (pMS, side, team);
		return -1;
	}
	if (sscanf (step, "save:%d", &side) == 1)
	{	/* MeleeOptionSelect's SAVE_TOP and SAVE_BOT */
		pMS->side = side;
		if (MeleeSetup_getFleetValue (pMS->meleeSetup, pMS->side) == 0)
			return -1;
		return DoSaveTeam (pMS);
	}
	if (sscanf (step, "ship:%d:%d:%d", &side, &a, &b) == 3)
		return Melee_LocalChange_ship (pMS, side, a, b);
	at = 0;
	if (sscanf (step, "name:%d:%n", &side, &at) >= 1 && at)
	{	/* DoEdit's text entry, done: at most MAX_TEAM_CHARS bytes */
		char buf[MAX_TEAM_CHARS + 1];
		if (strlen (step + at) / 2 > MAX_TEAM_CHARS)
			return -1;
		from_hex (buf, step + at);
		return Melee_LocalChange_teamName (pMS, side, buf);
	}
	fprintf (stderr, "no step %s\n", step);
	exit (1);
}

void
DoInput (void *pInputState, BOOLEAN resetInput)
{
	MELEE_STATE *pMS = pInputState;
	int i;

	(void) resetInput;
	printf ("{\"ships\":[");
	for (i = 0; i < NUM_MELEE_SHIPS; ++i)
	{
		MASTER_SHIP_INFO *info = LockMasterShip (&master_q, GetStarShipFromIndex (&master_q, i));
		printf ("%s[%d,%u]", i ? "," : "", (int) info->SpeciesID, (unsigned) GetShipCostFromIndex (i));
	}
	printf ("],\"prebuilt\":[");
	for (i = 0; i < pMS->load.preBuiltCount; ++i)
	{
		if (i)
			printf (",");
		print_team (pMS->load.preBuiltList[i]);
	}
	printf ("],\"opened\":");
	print_setup (pMS);
	printf (",\"list\":[");
	for (i = 0; ; ++i)
	{
		MeleeTeam *team = list_entry (pMS, pMS->load.preBuiltCount + i);
		if (!team)
			break;
		printf ("%s[", i ? "," : "");
		print_hex (entry_file (pMS, pMS->load.preBuiltCount + i));
		printf (",");
		print_team (team);
		printf ("]");
	}
	printf ("],\"steps\":[");
	for (i = 0; i < num_steps; ++i)
	{
		printf ("%s[%d,", i ? "," : "", do_step (pMS, steps[i]));
		print_setup (pMS);
		printf ("]");
	}
	printf ("]}\n");
}

int
main (int argc, char *argv[])
{
	if (argc < 3)
		return 1;
	read_names (argv[2]);
	steps = argv + 3;
	num_steps = argc - 3;
	if (!open_config (argv[1]))
		return 1;

	LoadMasterShipList (NULL);
	Melee ();
	return 0;
}

#endif  /* MELEE_MENU */
