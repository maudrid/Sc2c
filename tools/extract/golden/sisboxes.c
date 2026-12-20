/*
 * Attack on Crateris: record what UQM draws in the SIS boxes (sis.c's
 * DrawSISTitle, DrawHyperCoords, DrawSISMessage, DrawSISMessageEx in its
 * normal and editing states, DrawStatusMessage and DrawAutoPilotMessage's
 * blink), for the C# port (docs/plans/stage-6.md, 6b item 6), as
 * golden/screens.c records the starbase's screens.
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * golden/screens.c is included whole (its drawing primitives, contexts,
 * the flashing highlight's Flash_* calls, the clock and the game's
 * strings, "{gs:N}"; its main renamed and not run), and linked with
 * sis.c, menu.c, border.c, util.c, pixmap.c, build.c, displist.c and
 * random.c as screens is, and with libs/strings/unicode.c (the editing
 * state's skipUTF8Chars). This program's own: TextRect (font.c's, copied
 * as golden/gameopt.c has it: the Tiny font's characters come as their
 * metrics, read from the content), GetClusterName ("{cluster}"),
 * inHyperSpace (globdata.c's: the activity IN_HYPERSPACE and
 * ARILOU_SPACE_SIDE 1 or less), and the steps below. The steps call
 * sis.c's own functions; the composite steps (enter-..., frame-...,
 * map-close, day) call them as UQM's callers do (each one's comment
 * names its lines), which is the order the port's FlightBoxes draws in.
 *
 * Input (stdin), one item per line:
 *   the Tiny font's characters: "CHAR:DISPWIDTH:DISPHEIGHT:HOTY ...";
 *   the steps, space-separated:
 *     t:N            the clock (GetTimeCounter) is N;
 *     act:N          LOBYTE (CurrentActivity) is N (globdata.h's: 1
 *                    IN_LAST_BATTLE, 2 IN_ENCOUNTER, 3 IN_HYPERSPACE, 4
 *                    IN_INTERPLANETARY);
 *     side:N         ARILOU_SPACE_SIDE is N;
 *     abort:N        CHECK_ABORT set (1) or not (0);
 *     auto:X:Y       GLOBAL (autopilot) is (X, Y); auto:- none (~0, ~0);
 *     fuel:N         GLOBAL_SIS (FuelOnBoard);
 *     crew:N         GLOBAL_SIS (CrewEnlisted) (65535: the flagship lost);
 *     date:M:D:Y     the game's date;
 *     planet:HEX     GLOBAL_SIS (PlanetName);
 *     title:HEX      DrawSISTitle;
 *     coords:X:Y     DrawHyperCoords;
 *     msg:HEX        DrawSISMessage; msg:- DrawSISMessage (NULL);
 *     msgex:HEX:CUR:EX:FLAGS   DrawSISMessageEx (its result kept);
 *     status:HEX     DrawStatusMessage; status:- DrawStatusMessage (NULL);
 *     pilot          DrawAutoPilotMessage (FALSE); reset: (TRUE);
 *     enter-hyper    starcon.c:279-284's DrawAutoPilotMessage (TRUE),
 *                    then hyper.c:352-355's LoadHyperspace: the
 *                    message (NULL) only with no autopilot set;
 *     enter-system:X:Y   starcon.c:270-275's DrawAutoPilotMessage
 *                    (TRUE), then solarsys.c:1379 DrawSISMessage (NULL)
 *                    and DrawOuterSystem's DrawHyperCoords (the star at
 *                    X, Y; solarsys.c:1218); enter-inner the same with
 *                    DrawInnerSystem's DrawSISTitle (PlanetName),
 *                    solarsys.c:1210;
 *     return:X:Y     comm.c:1329-1333's (and encount.c:569-573's) redraw
 *                    after a screen of its own: DrawSISMessage (NULL),
 *                    then DrawHyperCoords (X, Y); return-inner: the
 *                    title DrawSISTitle (PlanetName) (comm.c:1335);
 *     enter-orbit    planets.c:200-201: DrawSISMessage (NULL),
 *                    DrawSISTitle (PlanetName);
 *     frame-hyper:X:Y    on_battle_frame (starcon.c:84-90): SeedUniverse's
 *                    DrawHyperCoords when the ship's place differs from
 *                    ShipStamp.origin (hyper.c:1614-1619; the place kept
 *                    as it), then DrawAutoPilotMessage (FALSE);
 *     outer:X:Y, inner   DrawOuterSystem's and DrawInnerSystem's titles
 *                    (a transition between the two);
 *     map-close:X:Y  StarMap's end (pstarmap.c:1620-1622):
 *                    DrawHyperCoords (X, Y), DrawSISMessage (NULL),
 *                    DrawStatusMessage (NULL);
 *     map-close-outer:X:Y   the system menu's map (solarsys.c:1940-1945):
 *                    StarMap's end as map-close, then TransitionSystemIn's
 *                    DrawOuterSystem: DrawHyperCoords (X, Y) again;
 *     map-close-inner:X:Y   the same in an inner system: map-close, then
 *                    DrawInnerSystem's DrawSISTitle (PlanetName);
 *     map-close-orbit:X:Y   the orbit menu's map with no autopilot set
 *                    (planets.c:423-432): map-close, then
 *                    DrawOrbitalDisplay (DRAW_ORBITAL_FULL)'s
 *                    DrawSISMessage (NULL) and DrawSISTitle (PlanetName)
 *                    (planets.c:199-201); with one set the menu leaves
 *                    orbit, plain map-close then leave-orbit;
 *     leave-orbit    leaving orbit (solarsys.c:1302-1310): the system
 *                    reloaded, TransitionSystemIn's DrawInnerSystem:
 *                    DrawSISTitle (PlanetName);
 *     leave          an activity over (starcon.c:288): SetFlashRect (NULL);
 *     day            clock.c:84's DrawStatusMessage (NULL).
 *
 * Output: one JSON line a step, {"step": s, "draw": [...], "flash": [x,
 * y, width, height] or null, "ret": DrawSISMessageEx's result (msgex) or
 * null}, each drawing call as golden/screens.c writes it.
 */

#define main screens_main
#define utf8StringCopy screens_utf8StringCopy
#include "screens.c"
#undef main
#undef utf8StringCopy

#include "libs/unicode.h"
#include "libs/alarm.h"
#include "libs/log.h"

#define MAX_DELTAS 100   /* libs/graphics/font.h's */

int ScreenWidth = 320, ScreenHeight = 240;   /* screens_stubs.c's, which this program doesn't link */
FRAME MiscDataFrame;
STAR_DESC *CurStarDescPtr;

/* ------------------------------------------------------------ the Tiny font */

struct glyph { int dw, dh, hy, known; };
static struct glyph tiny_glyphs[0x10000];

/* font.c's TextRect, as UQM 0.8.0 has it, over the characters' metrics
 * (getCharFrame: the character, or none), as golden/gameopt.c has it. */
BOOLEAN
TextRect (TEXT *lpText, RECT *pRect, BYTE *pdelta)
{
	BYTE char_delta_array[MAX_DELTAS];
	struct glyph *FontPtr;

	FontPtr = cur->font == TinyFont ? tiny_glyphs : 0;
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

/* ------------------------------------------------------------ the game's state */

void
GetClusterName (const STAR_DESC *pSD, UNICODE buf[])
{
	(void) pSD;
	strcpy (buf, "{cluster}");
}

BOOLEAN
inHyperSpace (void)
{
	return LOBYTE (GLOBAL (CurrentActivity)) == IN_HYPERSPACE && GET_GAME_STATE (ARILOU_SPACE_SIDE) <= 1;
}

/* The flashing highlight's timing and the alarms: nothing (screens.c keeps where it is). */
void Flash_setMergeFactors (FlashContext *c, int a, int b, int d) { (void) c; (void) a; (void) b; (void) d; }
void Flash_setSpeed (FlashContext *c, TimeCount a, TimeCount b, TimeCount d, TimeCount e) { (void) c; (void) a; (void) b; (void) d; (void) e; }
void Flash_setFrameTime (FlashContext *c, TimeCount t) { (void) c; (void) t; }
void Flash_start (FlashContext *c) { (void) c; }
TimeCount Flash_nextTime (FlashContext *c) { (void) c; return 0; }
void Flash_preUpdate (FlashContext *c) { (void) c; }
void Flash_postUpdate (FlashContext *c) { (void) c; }
Alarm *Alarm_addAbsoluteMs (uint32 ms, AlarmCallback callback, AlarmCallbackArg arg) { (void) ms; (void) callback; (void) arg; return (Alarm *) 1; }
void Alarm_remove (Alarm *alarm) { (void) alarm; }
void log_add (log_Level level, const char *fmt, ...) { (void) level; (void) fmt; }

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

static POINT ship_stamp = { -1, -1 };   /* GLOBAL (ShipStamp.origin) in hyperspace: SeedUniverse's last place */

static void
draw_coords (int x, int y)
{
	POINT p;
	p.x = x;
	p.y = y;
	DrawHyperCoords (p);
}

int
main (void)
{
	static char line[1 << 16], steps[1 << 16];
	char *tok, *save = NULL;

	read_line (line, sizeof line);
	read_glyphs (tiny_glyphs, line);
	read_line (steps, sizeof steps);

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
	SetStatusMessageMode (SMM_DEFAULT);
	GLOBAL (CurrentActivity) = MAKE_WORD (IN_HYPERSPACE, 0);
	GLOBAL (autopilot.x) = GLOBAL (autopilot.y) = ~0;
	GLOBAL_SIS (FuelOnBoard) = 100;
	GLOBAL_SIS (CrewEnlisted) = 1;
	GLOBAL (GameClock.month_index) = 2;
	GLOBAL (GameClock.day_index) = 17;
	GLOBAL (GameClock.year_index) = 2155;

	for (tok = strtok_r (steps, " ", &save); tok; tok = strtok_r (NULL, " ", &save))
	{
		static char text[512];
		int a, b, c, ret = -1;
		if (sscanf (tok, "t:%d", &a) == 1)
			now = a;
		else if (sscanf (tok, "act:%d", &a) == 1)
			GLOBAL (CurrentActivity) = (GLOBAL (CurrentActivity) & ~0xFF) | a;
		else if (sscanf (tok, "side:%d", &a) == 1)
			SET_GAME_STATE (ARILOU_SPACE_SIDE, a);
		else if (sscanf (tok, "abort:%d", &a) == 1)
		{
			if (a)
				GLOBAL (CurrentActivity) |= CHECK_ABORT;
			else
				GLOBAL (CurrentActivity) &= ~CHECK_ABORT;
		}
		else if (!strcmp (tok, "auto:-"))
			GLOBAL (autopilot.x) = GLOBAL (autopilot.y) = ~0;
		else if (sscanf (tok, "auto:%d:%d", &a, &b) == 2)
		{
			GLOBAL (autopilot.x) = a;
			GLOBAL (autopilot.y) = b;
		}
		else if (sscanf (tok, "fuel:%d", &a) == 1)
			GLOBAL_SIS (FuelOnBoard) = a;
		else if (sscanf (tok, "crew:%d", &a) == 1)
			GLOBAL_SIS (CrewEnlisted) = a;
		else if (sscanf (tok, "date:%d:%d:%d", &a, &b, &c) == 3)
		{
			GLOBAL (GameClock.month_index) = a;
			GLOBAL (GameClock.day_index) = b;
			GLOBAL (GameClock.year_index) = c;
		}
		else if (!strncmp (tok, "planet:", 7))
			unhex (GLOBAL_SIS (PlanetName), sizeof GLOBAL_SIS (PlanetName), tok + 7);
		else if (!strncmp (tok, "title:", 6))
		{
			unhex (text, sizeof text, tok + 6);
			DrawSISTitle (text);
		}
		else if (sscanf (tok, "coords:%d:%d", &a, &b) == 2)
			draw_coords (a, b);
		else if (!strcmp (tok, "msg:-"))
			DrawSISMessage (NULL);
		else if (!strncmp (tok, "msg:", 4))
		{
			unhex (text, sizeof text, tok + 4);
			DrawSISMessage (text);
		}
		else if (!strncmp (tok, "msgex:", 6))
		{
			char hex[512];
			int cur_pos, ex_pos, flags;
			if (sscanf (tok + 6, "%511[^:]:%d:%d:%d", hex, &cur_pos, &ex_pos, &flags) != 4)
				return 2;
			unhex (text, sizeof text, hex);
			ret = DrawSISMessageEx (text, cur_pos, ex_pos, flags) ? 1 : 0;
		}
		else if (!strcmp (tok, "status:-"))
			DrawStatusMessage (NULL);
		else if (!strncmp (tok, "status:", 7))
		{
			unhex (text, sizeof text, tok + 7);
			DrawStatusMessage (text);
		}
		else if (!strcmp (tok, "pilot"))
			DrawAutoPilotMessage (FALSE);
		else if (!strcmp (tok, "reset"))
			DrawAutoPilotMessage (TRUE);
		else if (!strcmp (tok, "enter-hyper"))
		{
			GLOBAL (CurrentActivity) = MAKE_WORD (IN_HYPERSPACE, 0);
			DrawAutoPilotMessage (TRUE);
			if (!(GLOBAL (autopilot.x) != ~0 && GLOBAL (autopilot.y) != ~0))
				DrawSISMessage (NULL);
			ship_stamp.x = ship_stamp.y = -1;   /* the system's ShipStamp: a place on its screen */
		}
		else if (sscanf (tok, "enter-system:%d:%d", &a, &b) == 2 || !strcmp (tok, "enter-inner"))
		{
			GLOBAL (CurrentActivity) = MAKE_WORD (IN_INTERPLANETARY, 0);
			DrawAutoPilotMessage (TRUE);
			DrawSISMessage (NULL);
			if (!strcmp (tok, "enter-inner"))
				DrawSISTitle (GLOBAL_SIS (PlanetName));
			else
				draw_coords (a, b);
		}
		else if (sscanf (tok, "return:%d:%d", &a, &b) == 2)
		{
			DrawSISMessage (NULL);
			draw_coords (a, b);
			if (LOBYTE (GLOBAL (CurrentActivity)) == IN_HYPERSPACE)
				ship_stamp.x = a, ship_stamp.y = b;
		}
		else if (!strcmp (tok, "return-inner"))
		{
			DrawSISMessage (NULL);
			DrawSISTitle (GLOBAL_SIS (PlanetName));
		}
		else if (!strcmp (tok, "enter-orbit"))
		{
			DrawSISMessage (NULL);
			DrawSISTitle (GLOBAL_SIS (PlanetName));
		}
		else if (sscanf (tok, "frame-hyper:%d:%d", &a, &b) == 2)
		{
			if (a != ship_stamp.x || b != ship_stamp.y)
			{
				ship_stamp.x = a;
				ship_stamp.y = b;
				draw_coords (a, b);
			}
			DrawAutoPilotMessage (FALSE);
		}
		else if (sscanf (tok, "outer:%d:%d", &a, &b) == 2)
			draw_coords (a, b);
		else if (!strcmp (tok, "inner"))
			DrawSISTitle (GLOBAL_SIS (PlanetName));
		else if (sscanf (tok, "map-close:%d:%d", &a, &b) == 2)
		{
			draw_coords (a, b);
			DrawSISMessage (NULL);
			DrawStatusMessage (NULL);
		}
		else if (sscanf (tok, "map-close-outer:%d:%d", &a, &b) == 2)
		{
			draw_coords (a, b);
			DrawSISMessage (NULL);
			DrawStatusMessage (NULL);
			draw_coords (a, b);
		}
		else if (sscanf (tok, "map-close-inner:%d:%d", &a, &b) == 2)
		{
			draw_coords (a, b);
			DrawSISMessage (NULL);
			DrawStatusMessage (NULL);
			DrawSISTitle (GLOBAL_SIS (PlanetName));
		}
		else if (sscanf (tok, "map-close-orbit:%d:%d", &a, &b) == 2)
		{
			draw_coords (a, b);
			DrawSISMessage (NULL);
			DrawStatusMessage (NULL);
			DrawSISMessage (NULL);
			DrawSISTitle (GLOBAL_SIS (PlanetName));
		}
		else if (!strcmp (tok, "leave-orbit"))
			DrawSISTitle (GLOBAL_SIS (PlanetName));
		else if (!strcmp (tok, "leave"))
			SetFlashRect (NULL);
		else if (!strcmp (tok, "day"))
			DrawStatusMessage (NULL);
		else
		{
			printf ("{\"error\": \"step %s\"}\n", tok);
			return 1;
		}
		printf ("{\"step\": \"%s\", \"draw\": [%s], ", tok, out);
		if (flash_on)
			printf ("\"flash\": [%d, %d, %d, %d], ", flash_at.corner.x, flash_at.corner.y,
					flash_at.extent.width, flash_at.extent.height);
		else
			printf ("\"flash\": null, ");
		if (ret < 0)
			printf ("\"ret\": null}\n");
		else
			printf ("\"ret\": %d}\n", ret);
		out[0] = '\0';
	}
	return 0;
}
