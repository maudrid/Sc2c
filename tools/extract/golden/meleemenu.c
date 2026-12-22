/*
 * Attack on Crateris: record UQM's Super Melee setup screen driven by keys
 * (its menu, the fleets' grid, the ship pick, the team name typed, Load's
 * list and Save), for the C# port (docs/plans/stage-6.md, 6d item 3).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * golden/melee.c is included whole but for its input and main (built with
 * MELEE_MENU): with it UQM's melee.c and loadmele.c, the ships, the
 * strings and a folder of ours as UQM's configuration folder. Then UQM's
 * supermelee/buildpick.c. Linked as melee is (golden/melee_stubs.c for
 * what draws, less what's here), and with UQM's real gameinp.c (the keys'
 * repeat, the menu sounds' pair, FlushInput), getchar.c (DoTextEntry),
 * libs/strings/unicode.c and util.c (WaitForAnyButton). UQM's own Melee ()
 * runs from its start to its end, built without its network melee, so the
 * menu has no "Net..." entries.
 *
 * This program's own: the clock and the keys (as golden/starmap.c has
 * them), the sounds (recorded), the joystick alphabet and the font's
 * widths (invented: a letter 6 pixels, 'W' 12, 'i' 5), Battle (recorded; it
 * leaves no menu sounds, as battle.c:265 sets them, and flushes the keys,
 * as the port does after a battle, whose keys go another way), "Saving . . ."
 * (recorded) and SaveProblem (its WaitForAnyButton, without its box).
 *
 * The clock only moves as the steps say, UQM's sleeps moving it not at
 * all: DoInput (the linker's --wrap of UQM's) takes a step for each turn
 * of its loop, and so does each AnyButtonPress (wrapped) of SaveProblem's
 * wait.
 *
 * Usage: meleemenu DIR STRINGS < STEPS
 *   DIR and STRINGS as golden/melee.c's. STEPS, a line each: "turn T
 *   EVENTS" a turn at time T (ticks), "abort T EVENTS" one with CHECK_ABORT
 *   set; EVENTS space-separated: +MASK a key goes down, -MASK one comes up,
 *   =MASK one pressed and let go, MASK the menu keys it's bound to (bit i
 *   KEY_MENU_UP + i); c:HEX a character typed (UniChar, hex).
 *
 * Output: a JSON line as the first step is asked for, then one after each
 * step (as the next is asked for, or as the screen closes): {"state":
 * "menu", "edit", "name", "pick", "load", "problem", "confirm" or
 * "closed"; "option": MeleeOption (0 to 7 the menu's entries, CONTROLS_TOP
 * to QUIT_BOT, 8 EDIT_MELEE, 9 BUILD_PICK); "at": [side, row, col]; "ship":
 * currentShip (255 none); "panel": what the ship's panel shows: null (as
 * the screen is drawn), "slot" ("Empty Slot"), "name" ("Team Name") or a
 * ship; "load": [top, cur]; "controls": PlayerControl; "teams": each
 * [name in hex, [14 ships], value]; "entry": [text in hex, CursorPos,
 * JoystickMode] while the name is typed, else null; "sounds": the menu
 * sounds since the step was taken; "events": "saving" ("Saving . . ." put
 * up) and "battle" (the battle started, and over)}.
 */

#include "melee.c"
#include "supermelee/buildpick.c"

#include "controls.h"
#include "istrtab.h"   /* JOYSTICK_ALPHA_STRTAB */
#include "util.h"
#include "libs/inplib.h"
#include "libs/unicode.h"

#define START_BIT 0x10000   /* vcontrol.h's VCONTROL_STARTBIT */
#define COUNT_MASK 0x0FFFF
#define KBDBUFSIZE (1 << 8)
#define MAX_STEPS 16384

volatile int GameActive = 1, QuitPosted;
SOUND MenuSounds;
CONTEXT OffScreenContext;

/* ------------------------------------------------------------ the clock */

static TimeCount now;

TimeCount GetTimeCounter (void) { return now; }
void SleepThread (TimePeriod d) { (void) d; }
void SleepThreadUntil (TimeCount t) { (void) t; }
void TaskSwitch (void) {}

/* ------------------------------------------------------------ the input layer, as golden/starmap.c's */

static UniChar kbdbuf[KBDBUFSIZE];
static int kbdhead, kbdtail;

static void
key_down (int mask)
{
	int i;
	for (i = 0; KEY_MENU_UP + i <= KEY_MENU_NEXT; ++i)
		if (mask & (1 << i))
			ImmediateInputState.menu[KEY_MENU_UP + i] =
					(ImmediateInputState.menu[KEY_MENU_UP + i] + 1) | START_BIT;
}

static void
key_up (int mask)
{
	int i;
	for (i = 0; KEY_MENU_UP + i <= KEY_MENU_NEXT; ++i)
	{
		int v = ImmediateInputState.menu[KEY_MENU_UP + i] & COUNT_MASK;
		if ((mask & (1 << i)) && v > 0)
			ImmediateInputState.menu[KEY_MENU_UP + i] = (v - 1)
					| (ImmediateInputState.menu[KEY_MENU_UP + i] & START_BIT);
	}
}

static void
type_char (UniChar c)
{
	int newtail = (kbdtail + 1) & (KBDBUFSIZE - 1);
	if (newtail != kbdhead)
	{
		kbdbuf[kbdtail] = c;
		kbdtail = newtail;
	}
}

void
TFB_ResetControls (void)
{
	memset ((void *) &ImmediateInputState, 0, sizeof ImmediateInputState);
	kbdhead = kbdtail = 0;
}

void
BeginInputFrame (void)
{
	int i;
	for (i = 0; i < NUM_MENU_KEYS; ++i)
		ImmediateInputState.menu[i] &= COUNT_MASK;
}

void EnterCharacterMode (void) { TFB_ResetControls (); }
void ExitCharacterMode (void) { TFB_ResetControls (); }

UniChar
GetNextCharacter (void)
{
	UniChar c;
	if (kbdhead == kbdtail)
		return 0;
	c = kbdbuf[kbdhead];
	kbdhead = (kbdhead + 1) & (KBDBUFSIZE - 1);
	return c;
}

UniChar GetLastCharacter (void) { return 0; }

/* ------------------------------------------------------------ what's recorded as it happens */

static char sounds[4096], events[256], panel[16] = "null";
static TEXTENTRY_STATE *entry;   /* the team name's, while it's typed */
static int in_problem;

static void
add (char *list, size_t size, const char *word)
{
	size_t n = strlen (list);
	snprintf (list + n, size - n, "%s\"%s\"", n ? ", " : "", word);
}

void
PlayMenuSound (MENU_SOUND_EFFECT S)
{
	static const char *names[] = { "move", "success", "failure", "invoked" };
	add (sounds, sizeof sounds, names[S]);
}

bool SetPlayerInputAll (void) { return true; }   /* or StartMelee starts no battle */

BOOLEAN
Battle (BattleFrameCallback *callback)
{
	(void) callback;
	add (events, sizeof events, "battle");
	SetMenuSounds (MENU_SOUND_NONE, MENU_SOUND_NONE);
	FlushInput ();
	return TRUE;
}

void
ConfirmSaveLoad (STAMP *MsgStamp)
{
	MsgStamp->frame = 0;
	add (events, sizeof events, "saving");
}

void
SaveProblem (void)
{
	in_problem = 1;
	WaitForAnyButton (TRUE, WAIT_INFINITE, FALSE);
	in_problem = 0;
}

/* InitMelee's: the screen drawn afresh, the panel as its picture has it. */
void ClearDrawable (void) { strcpy (panel, "null"); }

void
InitShipStatus (SHIP_INFO *SIPtr, STARSHIP *StarShipPtr, RECT *pClipRect)
{
	int i;
	(void) StarShipPtr;
	(void) pClipRect;
	for (i = 0; i < NUM_MELEE_SHIPS; ++i)
	{
		HMASTERSHIP h = GetStarShipFromIndex (&master_q, i);
		if (&LockMasterShip (&master_q, h)->ShipInfo == SIPtr)
			sprintf (panel, "%d", i);
	}
}

void ClearShipStatus (COORD y) { (void) y; }

/* DrawMeleeShipStrings' first words, "Empty" or "Team" (main's strings). */
void
font_DrawText (TEXT *t)
{
	if (!strcmp (t->pStr, "{Empty}"))
		strcpy (panel, "\"slot\"");
	else if (!strcmp (t->pStr, "{Team}"))
		strcpy (panel, "\"name\"");
}

/* ------------------------------------------------------------ buildpick.c's drawing, and util.c's seeding: nothing */

DRAWABLE CreateDrawable (CREATE_FLAGS f, SIZE w, SIZE h, COUNT n) { (void) f; (void) w; (void) h; (void) n; return 0; }
DWORD TFB_SeedRandom (DWORD seed) { return seed; }
HOT_SPOT MAKE_HOT_SPOT (COORD x, COORD y) { HOT_SPOT h = { x, y }; return h; }
HOT_SPOT SetFrameHot (FRAME f, HOT_SPOT h) { (void) f; return h; }
void DrawFilledStamp (STAMP *s) { (void) s; }
void BoxUnion (RECT *a, RECT *b, RECT *u) { (void) b; *u = *a; }
void DoShipSpin (COUNT index, MUSIC_REF hMusic) { (void) index; (void) hMusic; }

/* ------------------------------------------------------------ the text entry's font and joystick alphabet */

/* font.c's TextRect's width and deltas over the invented font: every
 * character 6 pixels wide, 'W' 12 and 'i' 5, its spacing in it (the last's isn't
 * counted). */
BOOLEAN
TextRect (TEXT *lpText, RECT *pRect, BYTE *pdelta)
{
	const unsigned char *s = (const unsigned char *) lpText->pStr;
	UniChar c;
	int width = 0;
	while ((c = getCharFromString (&s)) != 0)
	{
		int w = c == 'W' ? 12 : c == 'i' ? 5 : 6;
		width += w;
		if (pdelta)
			*pdelta++ = w;
	}
	if (width > 0 && pdelta)
		--pdelta[-1];
	memset (pRect, 0, sizeof *pRect);
	pRect->extent.width = width > 0 ? width - 1 : 0;
	return width > 0;
}

STRING_TABLE
LoadStringTableInstance (RESOURCE res)
{
	STRING_TABLE table;
	if (strcmp (res, JOYSTICK_ALPHA_STRTAB))
		return 0;
	table = AllocStringTable (3, 0);
	table->strings[0].data = strdup (" ABCDEFGHIJKLMNOPQRSTUVWXYZ-");
	table->strings[1].data = strdup ("ABCDEFGHIJKLMNOPQRSTUVWXYZ");
	table->strings[2].data = strdup ("abcdefghijklmnopqrstuvwxyz");
	return table;
}

/* ------------------------------------------------------------ the steps */

struct step { int abort; TimeCount t; char *events; };
static struct step steps[MAX_STEPS];
static int num_steps, next_step;

static void
emit (int closed)
{
	const MELEE_STATE *pMS = pMeleeState;
	const char *state = closed ? "closed" : in_problem ? "problem" : entry ? "name"
			: pMS->InputFunc == DoMelee ? "menu" : pMS->InputFunc == DoEdit ? "edit"
			: pMS->InputFunc == DoPickShip ? "pick" : pMS->InputFunc == DoLoadTeam ? "load"
			: pMS->InputFunc == DoConfirmSettings ? "confirm" : "?";
	printf ("{\"state\": \"%s\", \"option\": %d, \"at\": [%d, %d, %d], \"ship\": %d, \"panel\": %s, \"load\": [%d, %d], "
			"\"setup\": ", state, pMS->MeleeOption, pMS->side, pMS->row, pMS->col, (int) pMS->currentShip, panel,
			pMS->load.top, pMS->load.cur);
	print_setup (pMS);
	printf (", \"entry\": ");
	if (entry && !closed)
	{
		printf ("[");
		print_hex (entry->BaseStr);
		printf (", %d, %s]", entry->CursorPos, entry->JoystickMode ? "true" : "false");
	}
	else
		printf ("null");
	printf (", \"sounds\": [%s], \"events\": [%s]}\n", sounds, events);
	sounds[0] = events[0] = '\0';
}

/* The next step taken for a turn, the last one's outcome recorded. Once
 * the screen is aborted the turns that end it take none. */
static void
next_turn (void)
{
	char *tok;
	struct step *s;
	if (GLOBAL (CurrentActivity) & CHECK_ABORT)
		return;
	emit (0);
	if (next_step == num_steps)
	{
		fprintf (stderr, "the steps ran out with the screen open\n");
		exit (3);
	}
	s = &steps[next_step++];
	now = s->t;
	for (tok = strtok (s->events, " "); tok; tok = strtok (NULL, " "))
	{
		int mask = atoi (tok + 1);
		if (tok[0] == 'c')
			type_char ((UniChar) strtoul (tok + 2, NULL, 16));
		if (tok[0] == '+' || tok[0] == '=')
			key_down (mask);
		if (tok[0] == '-' || tok[0] == '=')
			key_up (mask);
	}
	if (s->abort)
		GLOBAL (CurrentActivity) |= CHECK_ABORT;
}

/* gameinp.c's MenuKeysToSoundFlags. */
static MENU_SOUND_FLAGS
sound_flags (void)
{
	static const struct { int key; MENU_SOUND_FLAGS flag; } of[] = {
		{ KEY_MENU_UP, MENU_SOUND_UP }, { KEY_MENU_DOWN, MENU_SOUND_DOWN }, { KEY_MENU_LEFT, MENU_SOUND_LEFT },
		{ KEY_MENU_RIGHT, MENU_SOUND_RIGHT }, { KEY_MENU_SELECT, MENU_SOUND_SELECT },
		{ KEY_MENU_CANCEL, MENU_SOUND_CANCEL }, { KEY_MENU_SPECIAL, MENU_SOUND_SPECIAL },
		{ KEY_MENU_PAGE_UP, MENU_SOUND_PAGEUP }, { KEY_MENU_PAGE_DOWN, MENU_SOUND_PAGEDOWN },
		{ KEY_MENU_DELETE, MENU_SOUND_DELETE }, { KEY_MENU_BACKSPACE, MENU_SOUND_DELETE },
	};
	MENU_SOUND_FLAGS f = MENU_SOUND_NONE;
	size_t i;
	for (i = 0; i < sizeof of / sizeof of[0]; ++i)
		if (PulsedInputState.menu[of[i].key])
			f |= of[i].flag;
	return f;
}

/* gameinp.c's DoInput, a turn a step. */
void
__wrap_DoInput (void *pInputState, BOOLEAN resetInput)
{
	static int depth;   /* the ship pick runs in the grid's turn, the text entry too */
	int naming = pInputState != pMeleeState;
	++depth;
	if (naming)
		entry = pInputState;
	if (resetInput)
		FlushInput ();
	do
	{
		MENU_SOUND_FLAGS f, s0, s1;
		next_turn ();
		UpdateInputState ();
		f = sound_flags ();
		GetMenuSounds (&s0, &s1);
		if (f & (s0 | s1))
			PlayMenuSound ((f & s1) ? MENU_SOUND_SUCCESS : MENU_SOUND_MOVE);
	} while ((*(BOOLEAN (**) (void *)) pInputState) (pInputState));
	if (resetInput)
		FlushInput ();
	if (naming)
		entry = NULL;
	if (--depth == 0)
		emit (1);
}

BOOLEAN __real_AnyButtonPress (BOOLEAN CheckSpecial);

BOOLEAN
__wrap_AnyButtonPress (BOOLEAN CheckSpecial)
{
	next_turn ();
	return __real_AnyButtonPress (CheckSpecial);
}

int
main (int argc, char *argv[])
{
	static char line[65536];

	if (argc != 3)
		return 1;
	read_names (argv[2]);
	SetAbsStringTableIndex (GameStrings, MELEE_STRING_BASE + 0)->data = "{Empty}";
	SetAbsStringTableIndex (GameStrings, MELEE_STRING_BASE + 2)->data = "{Team}";
	while (fgets (line, sizeof line, stdin))
	{
		char kind[16];
		unsigned long t;
		int n = 0;
		line[strcspn (line, "\n")] = '\0';
		if (num_steps == MAX_STEPS || sscanf (line, "%15s %lu%n", kind, &t, &n) != 2)
		{
			fprintf (stderr, "bad step %s\n", line);
			return 1;
		}
		steps[num_steps].abort = !strcmp (kind, "abort");
		steps[num_steps].t = t;
		steps[num_steps++].events = strdup (line + n);
	}
	if (!open_config (argv[1]))
		return 1;

	LoadMasterShipList (NULL);
	SetDefaultMenuRepeatDelay ();   /* restart.c's, which opens the melee */
	Melee ();
	if (next_step != num_steps)
	{
		fprintf (stderr, "the screen closed with %d steps left\n", num_steps - next_step);
		return 3;
	}
	return 0;
}
