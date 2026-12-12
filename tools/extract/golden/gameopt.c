/*
 * Attack on Crateris: record what UQM draws on the save/load screen
 * (gameopt.c's PickGame: DoPickGame, DrawGameSelection,
 * DrawSavegameSummary, NameSaveGame with getchar.c's DoTextEntry,
 * ConfirmSaveLoad, and save.c's SaveProblem), for the C# port
 * (docs/plans/stage-6.md, 6a item 2), as golden/screens.c records the
 * starbase's screens.
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * golden/screens.c is included whole (its drawing primitives, contexts,
 * frames and strings; its main renamed and not run; its DrawStamp, string
 * tables and string addresses renamed and called by this program's own,
 * which add the screen's saved pictures and the joystick alphabet), then
 * UQM's gameopt.c and getchar.c. Linked with sis.c, menu.c, border.c,
 * util.c, pixmap.c, build.c, displist.c and random.c as screens is, and
 * with save.c (SaveProblem and SaveProblemMessage, UQM's own; its SaveGame
 * replaced by this program's, by name), planets/lander.c
 * (InitLander, UQM's own) and libs/strings/unicode.c (the text entry's
 * UTF-8). This program's own: LoadGame (the slots' summaries as given),
 * SaveGame (a result as given), FindStar (the star given for a slot),
 * GetClusterName ("{cluster}"), TextRect (font.c's, copied: the fonts'
 * characters come as their metrics, read from the content, since font.c
 * brings UQM's own font loading with it), and the input: DoInput feeds
 * each step to the screen's input function, as UQM's does a frame at a
 * time, and WaitForAnyButton takes a step as the key (util.c's is
 * replaced by the linker's --wrap, the program built with
 * -Wl,--wrap=WaitForAnyButton).
 *
 * SaveContextFrame (util.c) is UQM's; its CopyContextRect here records
 * ["save", x, y, width, height, CLIP] (the screen's rectangle it keeps),
 * and a stamp of a frame so kept records ["restore", x, y, width, height,
 * CLIP] (where it is put back, and its size).
 *
 * Input (stdin), one item per line:
 *   the frame counts: "RESOURCE COUNT ..." pairs;
 *   the frames' rectangles: "RESOURCE:INDEX:HOTX:HOTY:WIDTH:HEIGHT ...";
 *   the fonts' leading: StarCon, Tiny, Micro;
 *   the StarCon font's characters: "CHAR:DISPWIDTH:DISPHEIGHT:HOTY ..."
 *     (in decimal), then the Tiny font's;
 *   the joystick alphabet's three strings (text.joyalpha), in hex;
 *   the game: the date (month day year), the status message's mode
 *     (0 the date, 1 the resource units: the starbase's) and
 *     CHMMR_BOMB_STATE;
 *   each race's status icons' resource ("-" none), races.h's order (the
 *     fleet's ships, CloneShipFragment's icons);
 *   lastUsedSlot;
 *   SaveGame's result (1 or 0) and LoadGame's (1 or 0);
 *   the summary a save writes (the game's: PrepareSummary's, its name
 *     then the one given);
 *   the 50 slots' summaries, a line each: "-" for an empty slot, else
 *     year month day activity flags credits resunits fuel crew bio
 *     landers log_x log_y, the 8 element amounts, the 16 module, 11
 *     drive and 8 jet slots, the number of ships then their races, the
 *     number of devices then the devices, the star's x and y (universe;
 *     -1 -1 for none, FindStar's result), and the save's name, the
 *     ship's, the captain's and the planet's in hex ("-" empty);
 *   the steps, space-separated: "save" and "load" open PickGame
 *     (saving or loading, not from the main menu); u, d, l, r, s, c, pu,
 *     pd, home, end, del, bs a key (KEY_MENU_...); esc Escape (KEY_MENU_
 *     CANCEL and KEY_MENU_EDIT_CANCEL); ch:HEX a character typed (the
 *     character's number in hex, put in the character buffer).
 *
 * Output: one JSON line a step, {"step": s, "draw": [...], "flash": [x, y,
 * width, height] or null}, what was drawn from the step's key until the
 * next key was asked for, each drawing call as golden/screens.c writes it,
 * and these of this program's: ["save", ...] and ["restore", ...] above;
 * ["saved", slot, name] SaveGame called; ["loaded", slot] LoadGame called
 * to load (not for a summary); ["done", success, lastUsedSlot] PickGame
 * returned.
 */

#define main screens_main
#define DrawStamp screens_DrawStamp
#define GetStringAddress screens_GetStringAddress
#define SetAbsStringTableIndex screens_SetAbsStringTableIndex
#define LoadStringTableInstance screens_LoadStringTableInstance
#define SetNamingCallback screens_SetNamingCallback
#define GameOptions screens_GameOptions
#define utf8StringCopy screens_utf8StringCopy
#include "screens.c"
#undef main
#undef DrawStamp
#undef GetStringAddress
#undef SetAbsStringTableIndex
#undef LoadStringTableInstance
#undef SetNamingCallback
#undef GameOptions
#undef utf8StringCopy

#include "libs/unicode.h"
#include "libs/alarm.h"
#include "libs/log.h"

#define MAX_DELTAS 100   /* libs/graphics/font.h's */
#define MAX_SAVED_GAMES 50   /* gameopt.c's */

void DrawStamp (STAMP *s);
UNICODE *GetStringAddress (STRING s);
STRING SetAbsStringTableIndex (STRING_TABLE t, COUNT i);
STRING_TABLE LoadStringTableInstance (RESOURCE res);
BOOLEAN LoadGame (COUNT which_game, SUMMARY_DESC *summary);
BOOLEAN gameopt_SaveGame (COUNT which_game, SUMMARY_DESC *summary, const char *name);
#define SaveGame gameopt_SaveGame

int ScreenWidth = 320, ScreenHeight = 240;   /* screens_stubs.c's, which this program doesn't link */
FRAME MiscDataFrame;
extern FRAME LanderFrame[8];
static struct context_desc radar_ctx = { "Radar" };
CONTEXT RadarContext = &radar_ctx;

/* ------------------------------------------------------------ saved pictures */

static struct { DRAWABLE_DESC *d; int w, h; } saved[64];
static int saved_n;

DRAWABLE
CopyContextRect (const RECT *r)
{
	char b[160];
	RECT at;
	DRAWABLE_DESC *d;
	if (r)
	{
		at = *r;
		at.corner.x += ox ();
		at.corner.y += oy ();
	}
	else
		GetContextClipRect (&at);
	snprintf (b, sizeof b, "[\"save\", %d, %d, %d, %d, %s]", at.corner.x, at.corner.y,
			at.extent.width, at.extent.height, clip4 ());
	emit (b);
	d = calloc (1, sizeof *d);
	d->MaxIndex = 0;
	d->Frame = calloc (1, sizeof (FRAME_DESC));
	d->Frame[0].parent = d;
	saved[saved_n % 64].d = d;
	saved[saved_n % 64].w = at.extent.width;
	saved[saved_n % 64].h = at.extent.height;
	++saved_n;
	return d;
}

void
DrawStamp (STAMP *s)
{
	int i;
	if (s->frame)
		for (i = 0; i < 64 && i < saved_n; ++i)
			if (saved[i].d == s->frame->parent)
			{
				char b[160];
				snprintf (b, sizeof b, "[\"restore\", %d, %d, %d, %d, %s]", ox () + s->origin.x,
						oy () + s->origin.y, saved[i].w, saved[i].h, clip4 ());
				emit (b);
				return;
			}
	screens_DrawStamp (s);
}

/* ------------------------------------------------------------ the joystick alphabet */

#define JOY_TABLE ((STRING_TABLE) 2)
#define JOY_BASE 0x20000
static char joy[3][512];

STRING_TABLE
LoadStringTableInstance (RESOURCE res)
{
	if (!strcmp (res, JOYSTICK_ALPHA_STRTAB))
		return JOY_TABLE;
	return screens_LoadStringTableInstance (res);
}

STRING
SetAbsStringTableIndex (STRING_TABLE t, COUNT i)
{
	if (t == JOY_TABLE)
		return (STRING) (intptr_t) (JOY_BASE + i);
	return screens_SetAbsStringTableIndex (t, i);
}

UNICODE *
GetStringAddress (STRING s)
{
	intptr_t i = (intptr_t) s;
	if (i >= JOY_BASE && i < JOY_BASE + 3)
		return joy[i - JOY_BASE];
	return screens_GetStringAddress (s);
}

/* ------------------------------------------------------------ fonts */

/* Each font's characters: their DispWidth, DispHeight and hot spot's y. */
struct glyph { int dw, dh, hy, known; };
static struct glyph starcon_glyphs[0x10000], tiny_glyphs[0x10000];

static struct glyph *
glyphs_of (FONT f)
{
	if (f == StarConFont)
		return starcon_glyphs;
	if (f == TinyFont)
		return tiny_glyphs;
	return 0;
}

/* font.c's TextRect, as UQM 0.8.0 has it, over the characters' metrics
 * (getCharFrame: the character, or none). */
BOOLEAN
TextRect (TEXT *lpText, RECT *pRect, BYTE *pdelta)
{
	BYTE char_delta_array[MAX_DELTAS];
	struct glyph *FontPtr;

	FontPtr = glyphs_of (cur->font);
	if (FontPtr != 0 && lpText->CharCount != 0)
	{
		COORD top_y, bot_y;
		SIZE width;
		UniChar next_ch = 0;
		const char *pStr;
		COUNT num_chars;

		num_chars = lpText->CharCount;
		if (pdelta == 0)
		{
			pdelta = char_delta_array;
			if (num_chars > MAX_DELTAS)
			{
				num_chars = MAX_DELTAS;
				lpText->CharCount = MAX_DELTAS;
			}
		}

		top_y = 0;
		bot_y = 0;
		width = 0;
		pStr = lpText->pStr;
		if (num_chars > 0)
		{
			next_ch = getCharFromString ((const unsigned char **) &pStr);
			if (next_ch == '\0')
				num_chars = 0;
		}
		while (num_chars--)
		{
			UniChar ch;
			SIZE last_width;
			struct glyph *charFrame;

			last_width = width;

			ch = next_ch;
			if (num_chars > 0)
			{
				next_ch = getCharFromString ((const unsigned char **) &pStr);
				if (next_ch == '\0')
				{
					lpText->CharCount -= num_chars;
					num_chars = 0;
				}
			}

			charFrame = ch < 0x10000 && FontPtr[ch].known ? &FontPtr[ch] : NULL;
			if (charFrame != NULL && charFrame->dw)
			{
				COORD y;

				y = -charFrame->hy;
				if (y < top_y)
					top_y = y;
				y += charFrame->dh;
				if (y > bot_y)
					bot_y = y;

				width += charFrame->dw;
			}

			*pdelta++ = (BYTE)(width - last_width);
		}

		if (width > 0 && (bot_y -= top_y) > 0)
		{
			/* subtract off default character spacing */
			if (pdelta[-1] > 0)
			{
				--pdelta[-1];
				--width;
			}

			if (lpText->align == ALIGN_LEFT)
				pRect->corner.x = 0;
			else if (lpText->align == ALIGN_CENTER)
				pRect->corner.x = -(width >> 1);
			else
				pRect->corner.x = -width;
			pRect->corner.y = top_y;
			pRect->extent.width = width;
			pRect->extent.height = bot_y;

			pRect->corner.x += lpText->baseline.x;
			pRect->corner.y += lpText->baseline.y;

			return (TRUE);
		}
	}

	pRect->corner = lpText->baseline;
	pRect->extent.width = 0;
	pRect->extent.height = 0;

	return (FALSE);
}

/* ------------------------------------------------------------ the slots */

static SUMMARY_DESC slots[MAX_SAVED_GAMES], written;
static int slot_used[MAX_SAVED_GAMES];
static POINT slot_star[MAX_SAVED_GAMES], written_star;
static int save_result, load_result;

BOOLEAN
LoadGame (COUNT which_game, SUMMARY_DESC *summary)
{
	if (summary)
	{
		if (!slot_used[which_game])
			return FALSE;
		*summary = slots[which_game];
		return TRUE;
	}
	{
		char b[64];
		snprintf (b, sizeof b, "[\"loaded\", %d]", which_game);
		emit (b);
	}
	return load_result;
}

static void
emit_text_call (const char *head, int n, const char *text)
{
	static char b[1024];
	int k, at;
	at = snprintf (b, sizeof b, "[\"%s\", %d, \"", head, n);
	for (k = 0; text[k] && at < (int) sizeof b - 16; ++k)
	{
		unsigned char ch = (unsigned char) text[k];
		if (ch == '"' || ch == '\\')
			at += snprintf (b + at, sizeof b - at, "\\%c", ch);
		else if (ch < 0x20)
			at += snprintf (b + at, sizeof b - at, "\\u%04x", ch);
		else
			b[at++] = ch;
	}
	snprintf (b + at, sizeof b - at, "\"]");
	emit (b);
}

BOOLEAN
gameopt_SaveGame (COUNT which_game, SUMMARY_DESC *summary, const char *name)
{
	(void) summary;
	emit_text_call ("saved", which_game, name);
	if (save_result)
	{	/* the slot holds the game now, named */
		slots[which_game] = written;
		memset (slots[which_game].SaveName, 0, SAVE_NAME_SIZE);
		strncpy (slots[which_game].SaveName, name, SAVE_NAME_SIZE - 1);
		slot_star[which_game] = written_star;
		slot_used[which_game] = 1;
	}
	return save_result;
}

/* starmap.c's FindStar, over the stars given for the slots (and for the
 * game a save writes): the first within the bounds of the place. */
STAR_DESC *
FindStar (STAR_DESC *LastSDPtr, POINT *puniverse, SIZE xbounds, SIZE ybounds)
{
	static STAR_DESC sd;
	int i;
	(void) LastSDPtr;
	for (i = 0; i <= MAX_SAVED_GAMES; ++i)
	{
		POINT p = i < MAX_SAVED_GAMES ? slot_star[i] : written_star;
		if (p.x < 0 || abs (p.x - puniverse->x) > xbounds || abs (p.y - puniverse->y) > ybounds)
			continue;
		memset (&sd, 0, sizeof sd);
		sd.star_pt = p;
		return &sd;
	}
	return NULL;
}

void
GetClusterName (const STAR_DESC *pSD, UNICODE buf[])
{
	(void) pSD;
	strcpy (buf, "{cluster}");
}

/* ------------------------------------------------------------ input */

static char *step_tok;
static char steps_buf[1 << 16];
static char *step_save;
static int step_count;
static UniChar char_buf;

/* The step just run: its line, with what was drawn since its key. */
static void
flush_step (void)
{
	if (!step_tok)
		return;
	printf ("{\"step\": \"%s\", \"draw\": [%s], ", step_tok, out);
	if (flash_on)
		printf ("\"flash\": [%d, %d, %d, %d]}\n", flash_at.corner.x, flash_at.corner.y,
				flash_at.extent.width, flash_at.extent.height);
	else
		printf ("\"flash\": null}\n");
	fflush (stdout);
	out[0] = '\0';
}

/* The next step's token (the last one's line written first), or NULL at the end. */
static char *
next_token (void)
{
	char *tok;
	flush_step ();
	tok = strtok_r (step_count++ ? NULL : steps_buf, " ", &step_save);
	step_tok = tok;
	return tok;
}

/* The next step as a key: the menu keys and the character buffer as it gives them. */
static void
next_key (void)
{
	char *tok = next_token ();
	int key;
	if (!tok)
		exit (0);   /* the screen stays as it is */
	memset (&PulsedInputState, 0, sizeof PulsedInputState);
	char_buf = 0;
	if (!strncmp (tok, "ch:", 3))
	{
		char_buf = (UniChar) strtoul (tok + 3, NULL, 16);
		return;
	}
	if (!strcmp (tok, "esc"))
	{
		PulsedInputState.menu[KEY_MENU_CANCEL] = 1;
		PulsedInputState.menu[KEY_MENU_EDIT_CANCEL] = 1;
		return;
	}
	key = !strcmp (tok, "u") ? KEY_MENU_UP : !strcmp (tok, "d") ? KEY_MENU_DOWN
			: !strcmp (tok, "l") ? KEY_MENU_LEFT : !strcmp (tok, "r") ? KEY_MENU_RIGHT
			: !strcmp (tok, "s") ? KEY_MENU_SELECT : !strcmp (tok, "c") ? KEY_MENU_CANCEL
			: !strcmp (tok, "pu") ? KEY_MENU_PAGE_UP : !strcmp (tok, "pd") ? KEY_MENU_PAGE_DOWN
			: !strcmp (tok, "home") ? KEY_MENU_HOME : !strcmp (tok, "end") ? KEY_MENU_END
			: !strcmp (tok, "del") ? KEY_MENU_DELETE : !strcmp (tok, "bs") ? KEY_MENU_BACKSPACE
			: -1;
	if (key < 0)
	{
		printf ("{\"error\": \"step %s\"}\n", tok);
		exit (1);
	}
	PulsedInputState.menu[key] = 1;
}

typedef struct { BOOLEAN (*InputFunc) (void *pInputState); } INPUT_FUNC_STATE;

/* DoInput: each step a frame of input to the input function, until it says it's done. */
void
DoInput (void *pInputState, BOOLEAN resetInput)
{
	INPUT_FUNC_STATE *state = pInputState;
	(void) resetInput;
	do
		next_key ();
	while ((*state->InputFunc) (pInputState));
}

BOOLEAN
__wrap_WaitForAnyButton (BOOLEAN newButton, TimePeriod duration, BOOLEAN resetInput)
{
	(void) newButton;
	(void) duration;
	(void) resetInput;
	next_key ();
	return TRUE;
}

UniChar
GetNextCharacter (void)
{
	UniChar c = char_buf;
	char_buf = 0;
	return c;
}

UniChar GetLastCharacter (void) { return 0; }
void EnterCharacterMode (void) {}
void ExitCharacterMode (void) {}

/* ------------------------------------------------------------ music, fades, flashes: nothing */

TimeCount FadeMusic (BYTE end_vol, SIZE TimeInterval) { (void) end_vol; (void) TimeInterval; return 0; }
void PauseMusic (void) {}
void ResumeMusic (void) {}
void StopSound (void) {}
DWORD FadeScreen (ScreenFadeType fadeType, SIZE TimeInterval) { (void) fadeType; (void) TimeInterval; return 0; }
void FlushGraphics (void) {}
void SleepThreadUntil (TimeCount t) { (void) t; }
InputFrameCallback *SetInputCallback (InputFrameCallback *cb) { (void) cb; return 0; }
void Flash_setMergeFactors (FlashContext *c, int a, int b, int d) { (void) c; (void) a; (void) b; (void) d; }
void Flash_setSpeed (FlashContext *c, TimeCount a, TimeCount b, TimeCount d, TimeCount e) { (void) c; (void) a; (void) b; (void) d; (void) e; }
void Flash_setFrameTime (FlashContext *c, TimeCount t) { (void) c; (void) t; }
void Flash_start (FlashContext *c) { (void) c; }
TimeCount Flash_nextTime (FlashContext *c) { (void) c; return 0; }
void Flash_preUpdate (FlashContext *c) { (void) c; }
void Flash_postUpdate (FlashContext *c) { (void) c; }
Alarm *Alarm_addAbsoluteMs (uint32 ms, AlarmCallback callback, AlarmCallbackArg arg) { (void) ms; (void) callback; (void) arg; return 0; }
void Alarm_remove (Alarm *alarm) { (void) alarm; }
BOOLEAN DestroyStringTable (STRING_TABLE t) { (void) t; return TRUE; }
STRING_TABLE ReleaseStringTable (STRING s) { (void) s; return 0; }
void log_add (log_Level level, const char *fmt, ...) { (void) level; (void) fmt; }

#include "uqm/gameopt.c"
#include "uqm/getchar.c"

/* ------------------------------------------------------------ main */

static void
read_glyphs (struct glyph *g, char *line)
{
	char *tok;
	for (tok = strtok (line, " "); tok; tok = strtok (NULL, " "))
	{
		int ch, dw, dh, hy;
		if (sscanf (tok, "%d:%d:%d:%d", &ch, &dw, &dh, &hy) == 4 && ch >= 0 && ch < 0x10000)
		{
			g[ch].dw = dw;
			g[ch].dh = dh;
			g[ch].hy = hy;
			g[ch].known = 1;
		}
	}
}

static void
unhex (char *dst, size_t size, const char *hex)
{
	size_t n = 0;
	if (strcmp (hex, "-"))
		for (; hex[0] && hex[1] && n + 1 < size; hex += 2)
		{
			unsigned v;
			sscanf (hex, "%2x", &v);
			dst[n++] = (char) v;
		}
	dst[n] = '\0';
}

/* A summary as its line gives it (none: "-"). */
static int
read_summary (char *line, SUMMARY_DESC *s, POINT *star)
{
	char *tok, *save = NULL;
	long v[13];
	int i, n;
	memset (s, 0, sizeof *s);
	star->x = star->y = -1;
	tok = strtok_r (line, " ", &save);
	if (!tok || !strcmp (tok, "-"))
		return 0;
#define NEXT() (tok ? atol (tok) : 0); tok = strtok_r (NULL, " ", &save)
	for (i = 0; i < 13; ++i)
	{
		v[i] = NEXT ();
	}
	s->year_index = v[0];
	s->month_index = v[1];
	s->day_index = v[2];
	s->Activity = v[3];
	s->Flags = v[4];
	s->MCreditLo = LOBYTE (v[5]);
	s->MCreditHi = HIBYTE (v[5]);
	s->SS.ResUnits = v[6];
	s->SS.FuelOnBoard = v[7];
	s->SS.CrewEnlisted = v[8];
	s->SS.TotalBioMass = v[9];
	s->SS.NumLanders = v[10];
	s->SS.log_x = v[11];
	s->SS.log_y = v[12];
	for (i = 0; i < NUM_ELEMENT_CATEGORIES; ++i)
	{
		s->SS.ElementAmounts[i] = NEXT ();
		s->SS.TotalElementMass += s->SS.ElementAmounts[i];
	}
	for (i = 0; i < NUM_MODULE_SLOTS; ++i)
	{
		s->SS.ModuleSlots[i] = NEXT ();
	}
	for (i = 0; i < NUM_DRIVE_SLOTS; ++i)
	{
		s->SS.DriveSlots[i] = NEXT ();
	}
	for (i = 0; i < NUM_JET_SLOTS; ++i)
	{
		s->SS.JetSlots[i] = NEXT ();
	}
	n = NEXT ();
	s->NumShips = n;
	for (i = 0; i < n; ++i)
	{
		s->ShipList[i] = NEXT ();
	}
	n = NEXT ();
	s->NumDevices = n;
	for (i = 0; i < n; ++i)
	{
		s->DeviceList[i] = NEXT ();
	}
	star->x = NEXT ();
	star->y = NEXT ();
#undef NEXT
	unhex (s->SaveName, SAVE_NAME_SIZE, tok ? tok : "-");
	tok = strtok_r (NULL, " ", &save);
	unhex (s->SS.ShipName, SIS_NAME_SIZE, tok ? tok : "-");
	tok = strtok_r (NULL, " ", &save);
	unhex (s->SS.CommanderName, SIS_NAME_SIZE, tok ? tok : "-");
	tok = strtok_r (NULL, " ", &save);
	unhex (s->SS.PlanetName, SIS_NAME_SIZE, tok ? tok : "-");
	return 1;
}

int
main (void)
{
	static char line[1 << 16];
	char *tok;
	int i;
	unsigned month, day, year, mode, bomb;

	read_line (line, sizeof line);
	for (tok = strtok (line, " "); tok; tok = strtok (NULL, " "))
	{
		strncpy (counts[count_n].name, tok, sizeof counts[count_n].name - 1);
		tok = strtok (NULL, " ");
		counts[count_n++].count = tok ? atoi (tok) : 0;
	}
	read_line (line, sizeof line);
	for (tok = strtok (line, " "); tok && rect_n < 4096; tok = strtok (NULL, " "), ++rect_n)
	{
		char *colon = strchr (tok, ':');
		if (!colon)
			return 2;
		*colon = '\0';
		strncpy (rects[rect_n].name, tok, sizeof rects[rect_n].name - 1);
		sscanf (colon + 1, "%d:%d:%d:%d:%d", &rects[rect_n].index, &rects[rect_n].hx, &rects[rect_n].hy,
				&rects[rect_n].w, &rects[rect_n].h);
	}
	read_line (line, sizeof line);
	sscanf (line, "%d %d %d", &starcon.leading, &tiny.leading, &micro.leading);
	read_line (line, sizeof line);
	read_glyphs (starcon_glyphs, line);
	read_line (line, sizeof line);
	read_glyphs (tiny_glyphs, line);
	for (i = 0; i < 3; ++i)
	{
		read_line (line, sizeof line);
		unhex (joy[i], sizeof joy[i], line);
	}
	read_line (line, sizeof line);
	if (sscanf (line, "%u %u %u %u %u", &month, &day, &year, &mode, &bomb) != 5)
		return 2;
	GLOBAL (GameClock.month_index) = month;
	GLOBAL (GameClock.day_index) = day;
	GLOBAL (GameClock.year_index) = year;
	SET_GAME_STATE (CHMMR_BOMB_STATE, bomb);
	SetStatusMessageMode (mode ? SMM_RES_UNITS : SMM_DATE);
	read_line (line, sizeof line);
	{
		int allied[NUM_AVAILABLE_RACES], crew[NUM_AVAILABLE_RACES];
		tok = strtok (line, " ");
		for (i = 0; i < NUM_AVAILABLE_RACES; ++i, tok = strtok (NULL, " "))
		{
			allied[i] = BAD_GUY;
			crew[i] = race_max_crew[i] = 0;
			race_icons[i] = tok && strcmp (tok, "-") ? CaptureDrawable (LoadGraphic (strdup (tok))) : 0;
			race_melee[i] = 0;
		}
		make_races (allied, crew);
	}
	read_line (line, sizeof line);
	lastUsedSlot = atoi (line);
	read_line (line, sizeof line);
	if (sscanf (line, "%d %d", &save_result, &load_result) != 2)
		return 2;
	read_line (line, sizeof line);
	read_summary (line, &written, &written_star);
	for (i = 0; i < MAX_SAVED_GAMES; ++i)
	{
		read_line (line, sizeof line);
		slot_used[i] = read_summary (line, &slots[i], &slot_star[i]);
	}
	read_line (steps_buf, sizeof steps_buf);

	/* setup.c's InitContexts and border.c's InitSISContexts. */
	status_ctx.clipped = 1;
	status_ctx.clip.corner.x = SPACE_WIDTH + SAFE_X;
	status_ctx.clip.corner.y = SAFE_Y;
	status_ctx.clip.extent.width = STATUS_WIDTH;
	status_ctx.clip.extent.height = STATUS_HEIGHT;
	space_ctx.clipped = 1;
	space_ctx.clip.corner.x = SIS_ORG_X;
	space_ctx.clip.corner.y = SIS_ORG_Y;
	space_ctx.clip.extent.width = SIS_SCREEN_WIDTH;
	space_ctx.clip.extent.height = SIS_SCREEN_HEIGHT;
	radar_ctx.clipped = 1;
	radar_ctx.clip.corner.x = RADAR_X;
	radar_ctx.clip.corner.y = RADAR_Y;
	radar_ctx.clip.extent.width = RADAR_WIDTH;
	radar_ctx.clip.extent.height = RADAR_HEIGHT;
	PlayFrame = CaptureDrawable (LoadGraphic (PLAYMENU_ANIM));
	FontGradFrame = CaptureDrawable (LoadGraphic (FONTGRAD_PMAP_ANIM));
	FlagStatFrame = CaptureDrawable (LoadGraphic (FLAGSTAT_MASK_PMAP_ANIM));
	MiscDataFrame = CaptureDrawable (LoadGraphic (MISCDATA_MASK_PMAP_ANIM));
	/* Loaded on entering a system (solarsys.c's LoadLanderData): as if one has been. */
	LanderFrame[0] = CaptureDrawable (LoadGraphic (LANDER_MASK_PMAP_ANIM));

	while ((tok = next_token ()))
	{
		BOOLEAN saving, done;
		char b[64];
		if (strcmp (tok, "save") && strcmp (tok, "load"))
		{
			printf ("{\"error\": \"step %s\"}\n", tok);
			return 1;
		}
		saving = !strcmp (tok, "save");
		done = PickGame (saving, FALSE);
		snprintf (b, sizeof b, "[\"done\", %d, %d]", done ? 1 : 0, lastUsedSlot);
		emit (b);
	}
	return 0;
}
