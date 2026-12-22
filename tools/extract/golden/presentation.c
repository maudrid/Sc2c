/*
 * Attack on Crateris: record what UQM's presentation player does with a
 * slide show (intro.c's ShowSlidePresentation and DoPresentation, run from
 * fmv.c's Victory, or from its Introduction for the intro), for the C# port
 * (docs/plans/endgame.md, items 7, 8 and 9),
 * as golden/screens.c records the starbase's screens.
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * UQM's intro.c is included here whole, and linked with fmv.c (Victory),
 * the string table loader (libs/strings: getstr.c, strings.c, sfileins.c,
 * over the C library's files, golden/uio_files.c), pixmap.c (the frames'
 * index arithmetic), png2sdl.c (UQM's PNG loader, over the SDL stand-in,
 * golden/sdl.c) and, included below, libs/graphics/sdl/rotozoom.c (the
 * rotation RotateFrame does). Everything else intro.c calls is this
 * program's, and records itself with the program's clock, in UQM's ticks
 * (ONE_SECOND 840), starting at 0 as Victory (or Introduction) starts:
 *
 *   - the clock moves only in SleepThread and SleepThreadUntil (TaskSwitch,
 *     the input loop's yield, takes no time), so the times are UQM's own
 *     arithmetic: each wait's poll every ONE_SECOND / 84, the fades' and
 *     the music's fade's times as cmap.c's FadeScreen and sound.c's
 *     FadeMusic give them (FadeMusic's fade is accepted with no music
 *     playing, so each slide show ends ONE_SECOND + 1 after its last
 *     command), and ScreenTransition's wait (the text's fades, gfx_common.c:
 *     a SleepThread of ONE_SECOND / 100 until ONE_SECOND * 31 / 60 has
 *     passed) as gfx_common.c's loop, each step's TransitionAmount recorded;
 *   - the text: a FONT command's folder loaded for its Leading (the
 *     characters' heights, as gfxload.c's _GetFontData gives it), the
 *     context's font set and destroyed as font.c does, each font_DrawText
 *     recorded with its string (byte for byte), baseline, alignment,
 *     colour, font and clip, font_DrawTracedText font.c's own (its four
 *     traces and the text, five font_DrawTexts), and SetTransitionSource
 *     gfx_common.c's own (ExpandRect's rectangle copied to the transition
 *     screen); where the characters go is the port's UqmFont, checked
 *     against UQM's TextRect and _text_blt by tests/golden/fonts.json;
 *   - the input loop is gameinp.c's DoInput without its sounds: FlushInput
 *     as it starts and ends, and before each call of the input function the
 *     keys pressed by then (each pressed once, at its time) are that pass's
 *     PulsedInputState; a flush forgets the keys pressed by then;
 *   - the drawing calls record what they draw on the screen in the screen's
 *     coordinates (the clip rectangle's corner added) with the context's
 *     clip rectangle; the frames of an ANI command's file are counted from
 *     the content, a frame's picture loaded (UQM's PNG loader, the colour
 *     key process_image gives it) only when RotateFrame wants it; the
 *     flagship's skeleton and
 *     modules (Present_GenerateSIS) are real pictures, loaded with UQM's own
 *     PNG loader, given their colour maps (TFB_Prim_Stamp: a palette image
 *     whose frame names a colour map is drawn with it) and blitted as SDL
 *     1.2 blits a keyed palette image onto a 32-bit surface; RotateFrame is
 *     drawable.c's, its rotation canvas.c's TFB_DrawCanvas_Rotate over
 *     rotozoom.c's own rotateSurface; the pictures it makes are recorded as
 *     SHA-256 hashes (the content is CC BY-NC-SA 2.5, so not its pixels).
 *
 * Input (stdin), one item per line:
 *   the slide show's file (the resource slides.ending's, or another), run
 *     by Victory; or "intro FILE" (slides.intro's), run by Introduction
 *     (fmv.c: ShowPresentation, then its half-second fade to black);
 *   the frame's slots: the 11 drive slots, the 8 jet slots and the 16
 *     module slots (GLOBAL_SIS (DriveSlots), JetSlots, ModuleSlots);
 *   the keys: "TIME:KEY ..." (KEY cancel, select, special or right: each
 *     pressed once at TIME) or "-";
 *   each of the two resources Present_GenerateSIS loads: "RESOURCE FILE";
 *   then any number of colour maps: "MAP INDEX HEX" (256 RGB colours).
 * Paths are relative to the current directory, the content's files there.
 *
 * Output: a JSON array of the calls, each [TIME, NAME, ...]:
 *   [t, "load", file, strings]        a slide show's string table loaded
 *                                     (strings -1: the file doesn't load)
 *   [t, "begin", file]                ShowSlidePresentation starts a show
 *   [t, "end", file, how]             its input loop ends: "done" (run out)
 *                                     or "cancel" (the cancel key)
 *   [t, "clip", x, y, w, h]           SetContextClipRect on the screen
 *   [t, "clear", x, y, w, h, r, g, b] ClearDrawable on the screen
 *   [t, "ani", file, count]           an ANI command's frames (0: none)
 *   [t, "music", file]                a MUSIC command's file
 *   [t, "stamp", kind, frame, x, y, scale, mode, cx, cy, cw, ch]
 *                                     DrawStamp on the screen: kind "ani"
 *                                     (frame its index), "sis" (0) or "rot"
 *                                     (the rotated frame: frame the angle
 *                                     RotateFrame was given); scale and mode
 *                                     GetGraphicScale and GetGraphicScaleMode
 *                                     (1 nearest, 2 bilinear)
 *   [t, "sis", res, frame, x, y]      a stamp onto the flagship's picture
 *   [t, "sisdone", w, h, sha]         the flagship's picture made: its
 *                                     size and the SHA-256 of its pixels'
 *                                     RGB, row by row (the transparent
 *                                     colour's included)
 *   [t, "rotate", angle, w, h, hx, hy, sha]
 *                                     RotateFrame: the angle given, the
 *                                     picture's size, hot spot and pixels
 *                                     as "sisdone"'s (a palette picture's
 *                                     through its palette)
 *   [t, "line", x1, y1, x2, y2, r, g, b, cx, cy, cw, ch]   DrawLine
 *   [t, "savebg", x, y, w, h], [t, "restbg", x, y, w, h]
 *                                     TFB_DrawScreen_Copy to and from the
 *                                     extra screen
 *   [t, "batch"], [t, "unbatch"]      BatchGraphics, UnbatchGraphics
 *   [t, "fade", kind, ticks]          FadeScreen: "black", "color", "white"
 *   [t, "font", file, leading]        LoadFontFile: the font's Leading,
 *                                     -1 for none (not a folder)
 *   [t, "setfont", file]              SetContextFont on the screen ("":
 *                                     none)
 *   [t, "text", string, x, y, align, r, g, b, font, cx, cy, cw, ch]
 *                                     font_DrawText on the screen: the
 *                                     baseline, align (0 left, 1 center, 2
 *                                     right), the foreground colour, the
 *                                     font's file ("" none), the clip; the
 *                                     string byte for byte (bytes above 127
 *                                     as \u0080 to \u00ff)
 *   [t, "transitionsource", x, y, w, h]
 *                                     SetTransitionSource's copy of the
 *                                     main screen to the transition screen
 *   [t, "transition", x, y, w, h]     ScreenTransition starts (its clip
 *                                     rectangle; TransitionAmount 0)
 *   [t, "transitionstep", amount]     its TransitionAmount set, each
 *                                     ONE_SECOND / 100 (255: done)
 *   [t, "key", key], [t, "flushed", key]
 *                                     a key given to a pass of the input
 *                                     loop, or forgotten by a flush
 *   [t, "over"]                       Victory (or Introduction) returns
 *   [t, "m:play", file, loop], [t, "m:stop"], [t, "m:fade", volume, ticks]
 *                                     the music's calls (stage 6c item 5):
 *                                     PlayMusic (the file, whether it
 *                                     loops), StopMusic, FadeMusic (0 ticks
 *                                     sets the volume at once), kept apart
 *                                     by the recorder (the scenario's music)
 */

#include "uqm/intro.c"

#include "libs/graphics/drawable.h"
#include "libs/graphics/cmap.h"
#include "uqm/controls.h"
#include <math.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* UQM's rotation (libs/graphics/sdl/rotozoom.c), over the SDL stand-in:
 * rotozoom.c's own headers want the real SDL, so what it needs from them is
 * declared here and they're skipped. */
#include "sdl/SDL.h"
#define SDL_COMMON_H
#define ROTOZOOM_H
typedef struct tColorRGBA { Uint8 r, g, b, a; } tColorRGBA;
typedef struct tColorY { Uint8 y; } tColorY;
int SDL_BlitSurface (SDL_Surface *src, void *srcrect, SDL_Surface *dst, void *dstrect);
int TFB_GetColorKey (SDL_Surface *surface, Uint32 *key);
int TFB_SetColorKey (SDL_Surface *surface, Uint32 key, int rleaccel);
void TFB_SetSurfaceAlphaMod (SDL_Surface *surface, Uint8 alpha);
void rotozoomSurfaceSize (int width, int height, double angle, double zoom, int *dstwidth, int *dstheight);
int rotateSurface (SDL_Surface *src, SDL_Surface *dst, double angle, int smooth);
#include "libs/graphics/sdl/rotozoom.c"

#include "sha256.h"
#include <stdarg.h>
#include <dirent.h>
#include <sys/stat.h>

extern SDL_Surface *TFB_png_to_sdl (SDL_RWops *src);

GLOBDATA GlobData;
CONTROLLER_INPUT_STATE PulsedInputState;
const char *_cur_resfile_name;
int ScreenWidth = 320, ScreenHeight = 240;   /* units.h's SCREEN_WIDTH and SCREEN_HEIGHT are these */

/* rotateSurface's angle 0: the picture as it is (its target the same size,
 * filled with its colour key, so a copy). */
int
SDL_BlitSurface (SDL_Surface *src, void *srcrect, SDL_Surface *dst, void *dstrect)
{
	int y;
	(void) srcrect;
	(void) dstrect;
	for (y = 0; y < src->h && y < dst->h; ++y)
		memcpy ((Uint8 *) dst->pixels + y * dst->pitch, (Uint8 *) src->pixels + y * src->pitch,
				4 * (src->w < dst->w ? src->w : dst->w));
	return 0;
}
int TFB_SetColorKey (SDL_Surface *s, Uint32 key, int rle) { (void) rle; return SDL_SetColorKey (s, SDL_SRCCOLORKEY, key); }
void TFB_SetSurfaceAlphaMod (SDL_Surface *s, Uint8 a) { (void) s; (void) a; }
void FlushColorXForms (void) { }
size_t utf8StringCountN (const char *start, const char *end) { return (size_t) (end - start); }

/* ------------------------------------------------------------ the log */

static TimeCount now;
static int first = 1;

static void
call (const char *fmt, ...)
{
	va_list ap;
	printf ("%s[%u, ", first ? "" : ",\n", (unsigned) now);
	first = 0;
	va_start (ap, fmt);
	vprintf (fmt, ap);
	va_end (ap);
	putchar (']');
}

/* ------------------------------------------------------------ the clock */

TimeCount GetTimeCounter (void) { return now; }
void SleepThread (TimePeriod t) { now += t; }
void SleepThreadUntil (TimeCount t) { if (t > now) now = t; }
void TaskSwitch (void) {}

/* cmap.c's FadeScreen: how long the fade takes (QuitPosted is never set). */
DWORD
FadeScreen (ScreenFadeType fadeType, SIZE TimeInterval)
{
	const char *kind;
	switch (fadeType)
	{
	case FadeAllToBlack: case FadeSomeToBlack: kind = "black"; break;
	case FadeAllToColor: case FadeSomeToColor: kind = "color"; break;
	case FadeAllToWhite: case FadeSomeToWhite: kind = "white"; break;
	default: return now;
	}
	call ("\"fade\", \"%s\", %d", kind, (int) TimeInterval);
	return TimeInterval <= 0 ? now : now + TimeInterval + 1;
}

/* sound.c's FadeMusic: a fade of any length is accepted (SetMusicStreamFade),
 * playing or not. The music's calls (stage 6c item 5) are recorded as
 * "m:..." calls, which the recorder keeps apart from the rest: "m:play"
 * (the file, whether it loops), "m:stop", "m:fade" (the volume and the
 * ticks; 0 ticks sets the volume at once). */
DWORD
FadeMusic (BYTE end_vol, SIZE TimeInterval)
{
	if (TimeInterval < 0)
		TimeInterval = 0;
	call ("\"m:fade\", %d, %d", (int) end_vol, (int) TimeInterval);
	return TimeInterval ? now + TimeInterval + 1 : now;
}

/* Each file loaded, by its MUSIC_REF (its number, from 1). */
static char *music_files[256];
static int music_count;

MUSIC_REF
LoadMusicFile (const char *pStr)
{
	call ("\"music\", \"%s\"", pStr);
	if (music_count == 256)
		exit (3);
	music_files[music_count] = strdup (pStr);
	return (MUSIC_REF) (intptr_t) ++music_count;
}
void
PlayMusic (MUSIC_REF m, BOOLEAN c, BYTE p)
{
	intptr_t i = (intptr_t) m;
	(void) p;
	call ("\"m:play\", \"%s\", %d", i >= 1 && i <= music_count ? music_files[i - 1] : "", c ? 1 : 0);
}
void StopMusic (void) { call ("\"m:stop\""); }
BOOLEAN DestroyMusic (MUSIC_REF m) { (void) m; return TRUE; }
void SetMenuSounds (MENU_SOUND_FLAGS s0, MENU_SOUND_FLAGS s1) { (void) s0; (void) s1; }

/* gfx_common.c's ScreenTransition: synchronous, ONE_SECOND * 31 / 60 long.
 * Recorded: its clip rectangle as it starts (TransitionAmount 0: the
 * transition screen drawn over the main one within it, opaque, FlushGraphics
 * having let any batch go, TFB_DrawScreen_WaitForSignal's TFB_BatchReset),
 * and each step's TransitionAmount as it sets it (the transition screen
 * drawn at 255 minus it; at 255 it's gone). */
void
ScreenTransition (int TransType, const RECT *pRect)
{
	const TimePeriod DURATION = ONE_SECOND * 31 / 60;
	TimeCount startTime;
	RECT r;
	int amount = 0;
	(void) TransType;
	if (pRect)
		r = *pRect;
	else
	{
		r.corner.x = 0;
		r.corner.y = 0;
		r.extent.width = ScreenWidth;
		r.extent.height = ScreenHeight;
	}
	call ("\"transition\", %d, %d, %d, %d", r.corner.x, r.corner.y, r.extent.width, r.extent.height);
	FlushGraphics ();
	startTime = GetTimeCounter ();
	while (amount < 255)
	{
		int newAmount;
		SleepThread (ONE_SECOND / 100);
		newAmount = (GetTimeCounter () - startTime) * 255 / DURATION;
		amount = newAmount > 255 ? 255 : newAmount;
		call ("\"transitionstep\", %d", amount);
	}
}

/* gfx_common.c's SetTransitionSource and ExpandRect, as they are: the
 * rectangle grown by 2 each way within the screen, copied from the main
 * screen to the transition screen (TFB_DrawScreen_Copy, below). */
static void
ExpandRect (RECT *rect, int expansion)
{
	if (rect->corner.x - expansion >= 0)
	{
		rect->extent.width += expansion;
		rect->corner.x -= expansion;
	}
	else
	{
		rect->extent.width += rect->corner.x;
		rect->corner.x = 0;
	}

	if (rect->corner.y - expansion >= 0)
	{
		rect->extent.height += expansion;
		rect->corner.y -= expansion;
	}
	else
	{
		rect->extent.height += rect->corner.y;
		rect->corner.y = 0;
	}

	if (rect->corner.x + rect->extent.width + expansion <= ScreenWidth)
		rect->extent.width += expansion;
	else
		rect->extent.width = ScreenWidth - rect->corner.x;

	if (rect->corner.y + rect->extent.height + expansion <= ScreenHeight)
		rect->extent.height += expansion;
	else
		rect->extent.height = ScreenHeight - rect->corner.y;
}

void
SetTransitionSource (const RECT *pRect)
{
	RECT ActualRect;

	if (pRect)
	{	/* expand the rect to accomodate scalers in OpenGL mode */
		ActualRect = *pRect;
		pRect = &ActualRect;
		ExpandRect (&ActualRect, 2);
	}
	TFB_DrawScreen_Copy (pRect, TFB_SCREEN_MAIN, TFB_SCREEN_TRANSITION);
}
void FlushGraphics (void) {}

/* ------------------------------------------------------------ the text */

/* A string in the log: each byte as the character of its number (control
 * characters, the quote, the backslash and every byte above 127 escaped as
 * \u00XX or \" and \\), so a string that isn't UTF-8 is recorded byte for
 * byte. */
static const char *
jstr (const char *s)
{
	static char b[4][4096];
	static int n;
	char *start = b[n++ % 4], *o = start, *e = start + 4096 - 8;
	const unsigned char *p = (const unsigned char *) s;
	*o++ = '"';
	for (; *p && o < e; ++p)
	{
		if (*p == '"' || *p == '\\')
		{
			*o++ = '\\';
			*o++ = (char) *p;
		}
		else if (*p < 0x20 || *p >= 0x7f)
			o += sprintf (o, "\\u%04x", *p);
		else
			*o++ = (char) *p;
	}
	*o++ = '"';
	*o = '\0';
	return start;
}

/* A slide show's font: LoadFontFile's, its folder and its Leading. */
typedef struct
{
	char file[256];
	int leading;
} SLIDE_FONT;

static const char *font_file (FONT f) { return f ? ((SLIDE_FONT *) f)->file : ""; }

/* filegfx.c's LoadFontFile and gfxload.c's _GetFontData, for its Leading:
 * a folder (res_OpenResFile's directory). LoadDirEntryTable's listing: the
 * regular files whose names have a '.', not first, in name order (uio
 * sorts its listings); none gives no font (_GetFontData's err). Anything
 * but a folder gives no font here: UQM 0.8.0 tries a file (not a zip) as
 * a zip and then lists it as a folder it can't open (NULL to
 * uio_getDirList once the assert is compiled out), which the port takes
 * as no font (endgame item 8, reading (bj)); a zip would be mounted and
 * give a font in UQM, none here or in the port (the content has no zip).
 * Each listed name that sscanf (name, "%x.") reads
 * as a character up to 0xFFFF, loaded with UQM's PNG loader (one that
 * doesn't load, or is empty, skipped); then qsort by character, glibc's a
 * merge sort, so each character's images stay in name order, and the
 * first kept, the rest dropped ("Duplicate image for character"); the
 * tallest kept character's height plus one, plus one.
 * tests/golden/fonts.json has the same folders loaded by UQM's own
 * _GetFontData. Recorded: [t, "font", file, leading], leading -1 for no
 * font. */
static SDL_Surface *load_png (const char *path);

typedef struct
{
	unsigned index;
	char name[256];
	int height;
} FONT_CHAR;

static int
compare_names (const void *a, const void *b)
{
	return strcmp (*(char *const *) a, *(char *const *) b);
}

static int
compare_chars (const void *a, const void *b)
{
	const FONT_CHAR *x = a, *y = b;
	return x->index < y->index ? -1 : x->index > y->index;
}

FONT
LoadFontFile (const char *pStr)
{
	struct stat sb;
	DIR *d;
	struct dirent *e;
	char **names = 0;
	FONT_CHAR *chars = 0;
	int count = 0, numChars = 0, i, leading = 0;
	SLIDE_FONT *f;

	if (stat (pStr, &sb) != 0 || !S_ISDIR (sb.st_mode) || !(d = opendir (pStr)))
	{
		call ("\"font\", %s, -1", jstr (pStr));
		return 0;
	}
	while ((e = readdir (d)))
	{
		char path[4096];
		if (!strstr (e->d_name, ".") || e->d_name[0] == '.')
			continue;
		snprintf (path, sizeof path, "%s/%s", pStr, e->d_name);
		if (stat (path, &sb) != 0 || !S_ISREG (sb.st_mode))
			continue;
		names = realloc (names, (count + 1) * sizeof *names);
		names[count++] = strdup (e->d_name);
	}
	closedir (d);
	if (count == 0)
	{
		call ("\"font\", %s, -1", jstr (pStr));
		return 0;
	}
	qsort (names, count, sizeof *names, compare_names);
	for (i = 0; i < count; i++)
	{
		char path[4096];
		unsigned index;
		SDL_Surface *s;
		if (sscanf (names[i], "%x.", &index) == 1 && index <= 0xffff)
		{
			snprintf (path, sizeof path, "%s/%s", pStr, names[i]);
			if ((s = load_png (path)))
			{
				if (s->w && s->h)
				{
					chars = realloc (chars, (numChars + 1) * sizeof *chars);
					chars[numChars].index = index;
					strncpy (chars[numChars].name, names[i], sizeof chars[numChars].name - 1);
					chars[numChars].name[sizeof chars[numChars].name - 1] = 0;
					chars[numChars].height = s->h;
					numChars++;
				}
				SDL_FreeSurface (s);
			}
		}
		free (names[i]);
	}
	free (names);
	qsort (chars, numChars, sizeof *chars, compare_chars);
	for (i = 0; i < numChars; i++)
	{
		if (i > 0 && chars[i].index == chars[i - 1].index)
			continue;   /* a duplicate image for the character: dropped */
		if (chars[i].height + 1 > leading)
			leading = chars[i].height + 1;
	}
	free (chars);
	f = calloc (1, sizeof *f);
	strncpy (f->file, pStr, sizeof f->file - 1);
	f->leading = leading + 1;
	call ("\"font\", %s, %d", jstr (pStr), f->leading);
	return (FONT) f;
}

/* font.c's, the screen context's font standing for _CurFontPtr (only the
 * screen context is given one here). Recorded: [t, "setfont", file], ""
 * for none. */
static FONT screen_font;

FONT
SetContextFont (FONT Font)
{
	FONT LastFont = screen_font;
	screen_font = Font;
	call ("\"setfont\", %s", jstr (font_file (Font)));
	return LastFont;
}

BOOLEAN
DestroyFont (FONT FontRef)
{
	if (FontRef == NULL)
		return (FALSE);

	if (screen_font && screen_font == FontRef)
		SetContextFont ((FONT)NULL);

	free (FontRef);
	return TRUE;
}

BOOLEAN
GetContextFontLeading (SIZE *pheight)
{
	if (screen_font != 0)
	{
		*pheight = (SIZE) ((SLIDE_FONT *) screen_font)->leading;
		return (TRUE);
	}

	*pheight = 0;
	return (FALSE);
}

/* font_DrawText on the screen: [t, "text", string, x, y, align, r, g, b,
 * font, cx, cy, cw, ch], the baseline in the screen's pixels (the clip
 * rectangle's corner added), align 0 left, 1 center, 2 right, the colour
 * the context's foreground, the font's folder ("" for none: TextRect then
 * draws nothing), the clip rectangle; the string up to its NUL (CharCount
 * is always ~0 here, font_DrawText cutting it to MAX_DELTAS). */
static const char *clip4 (void);
static int ox (void);
static int oy (void);
static Color context_fg (void);

void
font_DrawText (TEXT *t)
{
	Color fg = context_fg ();
	call ("\"text\", %s, %d, %d, %d, %d, %d, %d, %s, %s", jstr (t->pStr), t->baseline.x + ox (),
			t->baseline.y + oy (), (int) t->align, fg.r, fg.g, fg.b, jstr (font_file (screen_font)), clip4 ());
}

/* font.c's, as it is. */
void
font_DrawTracedText (TEXT *pText, Color text, Color trace)
{
	// Preserve current foreground color for full correctness
	Color oldfg = SetContextForeGroundColor (trace);
	pText->baseline.x--;
	font_DrawText (pText);
	pText->baseline.x += 2;
	font_DrawText (pText);
	pText->baseline.x--;
	pText->baseline.y--;
	font_DrawText (pText);
	pText->baseline.y += 2;
	font_DrawText (pText);
	pText->baseline.y--;
	SetContextForeGroundColor (text);
	font_DrawText (pText);
	SetContextForeGroundColor (oldfg);
}

/* ------------------------------------------------------------ input */

static struct { TimeCount at; int key; } keys[256];
static int key_n;
static const char *const key_names[] = { "cancel", "select", "special", "right" };
static const int key_menu[] = { KEY_MENU_CANCEL, KEY_MENU_SELECT, KEY_MENU_SPECIAL, KEY_MENU_RIGHT };

static void
take_keys (int flush)
{
	int i, j;
	for (i = j = 0; i < key_n; ++i)
	{
		if (keys[i].at <= now)
		{
			if (flush)
				call ("\"flushed\", \"%s\"", key_names[keys[i].key]);
			else
			{
				call ("\"key\", \"%s\"", key_names[keys[i].key]);
				PulsedInputState.menu[key_menu[keys[i].key]] = 1;
			}
			continue;
		}
		keys[j++] = keys[i];
	}
	key_n = j;
}

void
FlushInput (void)
{
	memset (&PulsedInputState, 0, sizeof PulsedInputState);
	take_keys (1);
}

/* The slide show's file: the string table last loaded (ShowPresentation and
 * ShowPresentationFile load it just before ShowSlidePresentation runs). */
static const char *loading = "";

typedef struct { BOOLEAN (*InputFunc) (void *pInputState); } INPUT_STATE_DESC;

/* gameinp.c's DoInput, its sounds and callbacks left out. Only
 * ShowSlidePresentation calls it here, just after setting its StartTime, so
 * a show's beginning and end are recorded here: it ended by the cancel key
 * if the last pass was given it (DoPresentation's first test). */
void
DoInput (void *pInputState, BOOLEAN resetInput)
{
	const char *file = loading;
	call ("\"begin\", \"%s\"", file);
	if (resetInput)
		FlushInput ();
	do
	{
		TaskSwitch ();
		memset (&PulsedInputState, 0, sizeof PulsedInputState);
		take_keys (0);
	} while (((INPUT_STATE_DESC *) pInputState)->InputFunc (pInputState));
	call ("\"end\", \"%s\", \"%s\"", file, PulsedInputState.menu[KEY_MENU_CANCEL] ? "cancel" : "done");
	if (resetInput)
		FlushInput ();
}

/* ------------------------------------------------------------ strings */

static char show_file[256];

const char *
res_GetResourceType (RESOURCE res)
{
	return strcmp (res, "slides.ending") == 0 || strcmp (res, "slides.intro") == 0 ? "STRTAB" : NULL;
}

STRING_TABLE
LoadStringTableInstance (RESOURCE res)
{
	(void) res;
	return LoadStringTableFile (contentDir, show_file);
}

/* port.c's strupr. */
char *
strupr (char *str)
{
	char *s;
	for (s = str; *s; ++s)
		*s = toupper ((unsigned char) *s);
	return str;
}

/* unicode.c's utf8StringCopy, as it is: strncpy (the rest of the buffer
 * zeroed), the last byte NUL. */
unsigned char *
utf8StringCopy (char *dst, size_t size, const char *src)
{
	if (size == 0)
		return 0;

	strncpy ((char *) dst, (const char *) src, size);
	dst[size - 1] = '\0';

	return (unsigned char *) dst;
}

/* ------------------------------------------------------------ frames */

enum { D_ANI, D_PIX, D_SIS, D_ROT };

/* A frame with a picture: its surface, colour map (-1 none). */
struct pix
{
	SDL_Surface *s;
	int cmap;
	int angle;   /* a rotated frame's: the angle RotateFrame was given */
};

static struct { DRAWABLE_DESC *d; int kind; char name[256]; } drawables[256];
static int drawable_n;
static unsigned char cmaps[256][768];
static int cmap_set[256];

static DRAWABLE_DESC *
new_drawable (int kind, const char *name, int n)
{
	int i;
	DRAWABLE_DESC *d = calloc (1, sizeof *d);
	d->MaxIndex = n - 1;
	d->Frame = calloc (n, sizeof (FRAME_DESC));
	for (i = 0; i < n; ++i)
	{
		d->Frame[i].Index = i;
		d->Frame[i].parent = d;
	}
	drawables[drawable_n].d = d;
	drawables[drawable_n].kind = kind;
	strncpy (drawables[drawable_n++].name, name, 255);
	return d;
}

static int
kind_of (FRAME f, const char **name)
{
	int i;
	for (i = drawable_n - 1; i >= 0; --i)
		if (drawables[i].d == f->parent)
		{
			if (name)
				*name = drawables[i].name;
			return drawables[i].kind;
		}
	return -1;
}

static struct pix *pix_of (FRAME f) { return (struct pix *) f->image; }

/* An .ani file's lines: "FILE TRANSPARENT CMAP HOTX HOTY". */
static int
ani_lines (const char *path, char files[][256], int *transparent, int *cmap, int *hx, int *hy, int max)
{
	char line[512];
	int n = 0;
	FILE *f = fopen (path, "r");
	if (!f)
		return -1;
	while (n < max && fgets (line, sizeof line, f))
	{
		char name[256];
		int t, c, x, y;
		if (sscanf (line, "%255s %d %d %d %d", name, &t, &c, &x, &y) != 5)
			continue;
		if (files)
		{
			const char *slash = strrchr (path, '/');
			snprintf (files[n], 256, "%.*s%s", slash ? (int) (slash - path + 1) : 0, path, name);
			transparent[n] = t;
			cmap[n] = c;
			hx[n] = x;
			hy[n] = y;
		}
		++n;
	}
	fclose (f);
	return n;
}

/* An ANI command's file: its frames counted (none if it doesn't load). */
DRAWABLE
LoadGraphicFile (const char *pStr)
{
	int n = ani_lines (pStr, NULL, NULL, NULL, NULL, NULL, 4096);
	call ("\"ani\", \"%s\", %d", pStr, n < 0 ? 0 : n);
	return n > 0 ? new_drawable (D_ANI, pStr, n) : NULL;
}

static struct { char res[64]; char file[256]; } resources[2];

static SDL_Surface *
load_png (const char *path)
{
	SDL_RWops rw;
	SDL_Surface *s;
	rw.f = fopen (path, "rb");
	s = rw.f ? TFB_png_to_sdl (&rw) : NULL;
	if (rw.f)
		fclose (rw.f);
	return s;
}

/* Present_GenerateSIS's two resources: real pictures, keyed as process_image
 * keys a palette image (its .ani transparent index). */
void *
LoadGraphicInstance (RESOURCE res)
{
	static char files[64][256];
	static int t[64], c[64], hx[64], hy[64];
	int i, n;
	const char *file = NULL;
	DRAWABLE_DESC *d;
	for (i = 0; i < 2; ++i)
		if (!strcmp (resources[i].res, res))
			file = resources[i].file;
	if (!file || (n = ani_lines (file, files, t, c, hx, hy, 64)) <= 0)
	{
		fprintf (stderr, "presentation: no frames for %s\n", res);
		exit (3);
	}
	d = new_drawable (D_PIX, res, n);
	for (i = 0; i < n; ++i)
	{
		struct pix *p = calloc (1, sizeof *p);
		p->s = load_png (files[i]);
		if (!p->s)
		{
			fprintf (stderr, "presentation: %s doesn't load\n", files[i]);
			exit (3);
		}
		if (p->s->format->palette && t[i] >= 0)
			SDL_SetColorKey (p->s, SDL_SRCCOLORKEY, t[i]);
		p->cmap = c[i];
		d->Frame[i].image = (TFB_Image *) p;
		d->Frame[i].HotSpot.x = hx[i];
		d->Frame[i].HotSpot.y = hy[i];
		d->Frame[i].Bounds.width = p->s->w;
		d->Frame[i].Bounds.height = p->s->h;
	}
	return d;
}

static SDL_Surface *
new_surface (int w, int h)
{
	/* TFB_DrawCanvas_New_TrueColor without alpha: 32 bits, red lowest. */
	return SDL_CreateRGBSurface (SDL_SWSURFACE, w, h, 32, 0xff, 0xff00, 0xff0000, 0);
}

DRAWABLE
CreateDrawable (CREATE_FLAGS flags, SIZE width, SIZE height, COUNT num_frames)
{
	DRAWABLE_DESC *d = new_drawable (D_SIS, "sis", 1);
	struct pix *p = calloc (1, sizeof *p);
	(void) flags;
	(void) num_frames;
	p->s = new_surface (width, height);
	p->cmap = -1;
	d->Frame[0].image = (TFB_Image *) p;
	d->Frame[0].Bounds.width = width;
	d->Frame[0].Bounds.height = height;
	return d;
}

BOOLEAN DestroyDrawable (DRAWABLE d) { (void) d; return TRUE; }

BOOLEAN
GetFrameRect (FRAME f, RECT *r)
{
	r->corner.x = -f->HotSpot.x;
	r->corner.y = -f->HotSpot.y;
	r->extent = f->Bounds;
	return TRUE;
}

static void hash_rgb (SDL_Surface *s, char out[65]);

HOT_SPOT
SetFrameHot (FRAME f, HOT_SPOT h)
{
	HOT_SPOT old = f->HotSpot;
	f->HotSpot = h;
	/* Present_GenerateSIS's last touch of the flagship's picture. */
	if (kind_of (f, NULL) == D_SIS)
	{
		char sha[65];
		SDL_Surface *s = pix_of (f)->s;
		hash_rgb (s, sha);
		call ("\"sisdone\", %d, %d, \"%s\"", s->w, s->h, sha);
	}
	return old;
}

void
SetFrameTransparentColor (FRAME f, Color c)
{
	SDL_Surface *s = pix_of (f)->s;
	SDL_SetColorKey (s, SDL_SRCCOLORKEY, SDL_MapRGB (s->format, c.r, c.g, c.b));
}

static void
hash_rgb (SDL_Surface *s, char out[65])
{
	Sha256 h;
	int x, y;
	sha256_init (&h);
	for (y = 0; y < s->h; ++y)
		for (x = 0; x < s->w; ++x)
			if (s->format->palette)
			{
				SDL_Color *c = &s->format->palette->colors[((Uint8 *) s->pixels)[y * s->pitch + x]];
				Uint8 rgb[3] = { c->r, c->g, c->b };
				sha256_add (&h, rgb, 3);
			}
			else
				sha256_add (&h, (Uint8 *) s->pixels + y * s->pitch + x * 4, 3);
	sha256_hex (&h, out);
}

int
TFB_GetColorKey (SDL_Surface *s, Uint32 *key)
{
	if (!(s->flags & SDL_SRCCOLORKEY))
		return -1;
	*key = s->format->colorkey;
	return 0;
}

/* An ANI command's frame's picture, loaded when RotateFrame first wants it:
 * UQM's PNG loader, then process_image's colour key (a palette picture's
 * transparent index from the .ani file, none for -1) and its hot spot and
 * size. TFB_DrawImage_New keeps a palette picture as it is; the content's
 * slide shows' frames are all palette pictures without colour maps, and a
 * true colour one or one with a map (whose rotation would take the
 * surface's palette as the frame's last drawing left it) stops the
 * recorder. */
static struct pix *
ani_pix (FRAME f)
{
	static char files[4096][256];
	static int t[4096], c[4096], hx[4096], hy[4096];
	const char *path = NULL;
	struct pix *p;
	int n;
	if (kind_of (f, &path) != D_ANI || (n = ani_lines (path, files, t, c, hx, hy, 4096)) <= f->Index)
		return NULL;
	p = calloc (1, sizeof *p);
	p->s = load_png (files[f->Index]);
	if (!p->s)
	{
		fprintf (stderr, "presentation: %s doesn't load\n", files[f->Index]);
		exit (3);
	}
	if (!p->s->format->palette || c[f->Index] >= 0)
	{
		fprintf (stderr, "presentation: %s isn't a palette picture without a colour map\n", files[f->Index]);
		exit (3);
	}
	if (t[f->Index] >= 0)
		SDL_SetColorKey (p->s, SDL_SRCCOLORKEY, t[f->Index]);
	else if (t[f->Index] == -1)
		p->s->flags &= ~SDL_SRCCOLORKEY;   /* TFB_DrawCanvas_SetTransparentIndex (-1) */
	p->cmap = -1;
	f->image = (TFB_Image *) p;
	f->HotSpot.x = hx[f->Index];
	f->HotSpot.y = hy[f->Index];
	f->Bounds.width = p->s->w;
	f->Bounds.height = p->s->h;
	return p;
}

/* drawable.c's RotateFrame, with tfb_draw.c's TFB_DrawImage_New_Rotated and
 * canvas.c's rotation target (the source's format and its transparency:
 * TFB_DrawCanvas_CopyTransparencyInfo) and TFB_DrawCanvas_Rotate (a true
 * colour target with a colour key filled with it first; a palette one is
 * cleared by rotozoom.c's transformSurfaceY to the key, or to index 0
 * without one, its palette copied), the rotation itself rotozoom.c's.
 * A palette target gets no colour key, as in UQM 0.8.0:
 * TFB_DrawCanvas_GetTransparentIndex tests TFB_GetColorKey's result the
 * wrong way round (it returns 0 on success), so CopyTransparencyInfo turns
 * a keyed source's target's key off; for a source without a key it gives
 * the target an uninitialised key, undefined behaviour, taken here as none.
 * The hash is of the RGB alone, so the key doesn't change it. */
DRAWABLE
RotateFrame (FRAME Frame, int angle_deg)
{
	DRAWABLE_DESC *d;
	struct pix *src = pix_of (Frame), *p;
	int w, h;
	if (!src)
		src = ani_pix (Frame);
	if (!src)
	{
		fprintf (stderr, "presentation: RotateFrame of a frame with no picture\n");
		exit (3);
	}
	double dx, dy, dd;
	double angle = angle_deg * M_PI / 180;
	Uint32 key;
	char sha[65];

	rotozoomSurfaceSize (src->s->w, src->s->h, angle_deg, 1, &w, &h);
	p = calloc (1, sizeof *p);
	p->cmap = -1;
	p->angle = angle_deg;
	if (src->s->format->palette)
	{
		p->s = SDL_CreateRGBSurface (SDL_SWSURFACE, w, h, 8, 0, 0, 0, 0);
		p->s->flags &= ~SDL_SRCCOLORKEY;   /* TFB_DrawCanvas_SetTransparentIndex (-1) */
	}
	else
	{
		p->s = new_surface (w, h);
		if (TFB_GetColorKey (src->s, &key) == 0)
		{
			Uint32 *px = p->s->pixels;
			int i;
			SDL_SetColorKey (p->s, SDL_SRCCOLORKEY, key);
			for (i = 0; i < w * h; ++i)   /* SDL_FillRect with SDL_MapRGBA (key's colour, alpha 0): no alpha mask */
				px[i] = key & 0xffffff;
		}
	}
	rotateSurface (src->s, p->s, angle_deg, 0);
	d = new_drawable (D_ROT, "rot", 1);
	d->Frame[0].image = (TFB_Image *) p;
	d->Frame[0].Bounds.width = w;
	d->Frame[0].Bounds.height = h;

	dx = Frame->HotSpot.x - (GetFrameWidth (Frame) / 2);
	dy = Frame->HotSpot.y - (GetFrameHeight (Frame) / 2);
	dd = sqrt ((double)dx*dx + (double)dy*dy);
	if ((int)dd != 0)
	{
		double organg = atan2 (-dy, dx);
		dx = cos (organg + angle) * dd;
		dy = -sin (organg + angle) * dd;
	}
	d->Frame[0].HotSpot.x = (w / 2) + (int)dx;
	d->Frame[0].HotSpot.y = (h / 2) + (int)dy;
	hash_rgb (p->s, sha);
	call ("\"rotate\", %d, %d, %d, %d, %d, \"%s\"", angle_deg, w, h, d->Frame[0].HotSpot.x, d->Frame[0].HotSpot.y, sha);
	return d;
}

/* ------------------------------------------------------------ contexts */

struct context_desc
{
	int clipped;
	RECT clip;
	Color fg, bg;
	FRAME fgframe;   /* NULL: the screen */
};
static struct context_desc screen_ctx, offscreen_ctx;
CONTEXT ScreenContext = &screen_ctx, OffScreenContext = &offscreen_ctx;
static CONTEXT cur = &screen_ctx;

CONTEXT SetContext (CONTEXT c) { CONTEXT old = cur; if (c) cur = c; return old; }
Color SetContextForeGroundColor (Color c) { Color old = cur->fg; cur->fg = c; return old; }
static Color context_fg (void) { return cur->fg; }
Color SetContextBackGroundColor (Color c) { Color old = cur->bg; cur->bg = c; return old; }
FRAME SetContextFGFrame (FRAME f) { FRAME old = cur->fgframe; cur->fgframe = f; return old; }

static RECT
fg_rect (void)
{
	RECT r;
	r.corner.x = r.corner.y = 0;
	if (cur->fgframe)
		r.extent = cur->fgframe->Bounds;
	else
	{
		r.extent.width = SCREEN_WIDTH;
		r.extent.height = SCREEN_HEIGHT;
	}
	return r;
}

/* context.c's: a rectangle the size of the foreground frame is no clip. */
BOOLEAN
SetContextClipRect (RECT *r)
{
	RECT f = fg_rect ();
	if (r && !(r->corner.x == f.corner.x && r->corner.y == f.corner.y
			&& r->extent.width == f.extent.width && r->extent.height == f.extent.height))
	{
		cur->clipped = 1;
		cur->clip = *r;
	}
	else
		cur->clipped = 0;
	if (cur == &screen_ctx)
	{
		RECT c;
		GetContextClipRect (&c);
		call ("\"clip\", %d, %d, %d, %d", c.corner.x, c.corner.y, c.extent.width, c.extent.height);
	}
	return TRUE;
}

BOOLEAN
GetContextClipRect (RECT *r)
{
	*r = cur->clipped ? cur->clip : fg_rect ();
	return cur->clipped;
}

static int ox (void) { return cur->clipped ? cur->clip.corner.x : 0; }
static int oy (void) { return cur->clipped ? cur->clip.corner.y : 0; }

static const char *
clip4 (void)
{
	static char b[64];
	RECT r;
	GetContextClipRect (&r);
	snprintf (b, sizeof b, "%d, %d, %d, %d", r.corner.x, r.corner.y, r.extent.width, r.extent.height);
	return b;
}

static void
fill (SDL_Surface *s, Color c)
{
	int i;
	Uint32 v = SDL_MapRGB (s->format, c.r, c.g, c.b);
	for (i = 0; i < s->w * s->h; ++i)
		((Uint32 *) s->pixels)[i] = v;
}

void
ClearDrawable (void)
{
	RECT r;
	if (cur->fgframe)
	{
		fill (pix_of (cur->fgframe)->s, cur->bg);
		return;
	}
	GetContextClipRect (&r);
	call ("\"clear\", %d, %d, %d, %d, %d, %d, %d", r.corner.x, r.corner.y, r.extent.width, r.extent.height,
			cur->bg.r, cur->bg.g, cur->bg.b);
}

static int gscale = GSCALE_IDENTITY, gscale_mode = TFB_SCALE_NEAREST;

int SetGraphicScale (int scale) { int old = gscale; gscale = scale ? scale : GSCALE_IDENTITY; return old; }
int GetGraphicScale (void) { return gscale; }
int SetGraphicScaleMode (int mode) { int old = gscale_mode; gscale_mode = mode; return old; }
int GetGraphicScaleMode (void) { return gscale_mode; }

/* A keyed palette picture blitted onto a 32-bit one, as SDL 1.2 blits it:
 * each pixel not the key in its colour (the frame's colour map's, if it
 * names one: TFB_Prim_Stamp). */
static void
blit (struct pix *src, int left, int top, SDL_Surface *dst)
{
	int x, y;
	SDL_Surface *s = src->s;
	if (!s->format->palette)
	{
		fprintf (stderr, "presentation: the flagship's pieces are palette pictures\n");
		exit (3);
	}
	for (y = 0; y < s->h; ++y)
		for (x = 0; x < s->w; ++x)
		{
			int dx = left + x, dy = top + y;
			Uint8 i = ((Uint8 *) s->pixels)[y * s->pitch + x];
			Uint8 r, g, b;
			if ((s->flags & SDL_SRCCOLORKEY) && i == s->format->colorkey)
				continue;
			if (dx < 0 || dy < 0 || dx >= dst->w || dy >= dst->h)
				continue;
			if (src->cmap >= 0)
			{
				if (!cmap_set[src->cmap])
				{
					fprintf (stderr, "presentation: colour map %d not given\n", src->cmap);
					exit (3);
				}
				r = cmaps[src->cmap][i * 3];
				g = cmaps[src->cmap][i * 3 + 1];
				b = cmaps[src->cmap][i * 3 + 2];
			}
			else
			{
				r = s->format->palette->colors[i].r;
				g = s->format->palette->colors[i].g;
				b = s->format->palette->colors[i].b;
			}
			((Uint32 *) dst->pixels)[dy * (dst->pitch / 4) + dx] = SDL_MapRGB (dst->format, r, g, b);
		}
}

void
DrawStamp (STAMP *s)
{
	const char *name = "";
	int kind;
	if (!s->frame)
		return;   /* TFB_Prim_Stamp: "Tried to draw a NULL frame" */
	kind = kind_of (s->frame, &name);
	if (cur->fgframe)
	{	/* onto the flagship's picture (Present_GenerateSIS) */
		call ("\"sis\", \"%s\", %d, %d, %d", name, s->frame->Index, s->origin.x, s->origin.y);
		blit (pix_of (s->frame), s->origin.x - s->frame->HotSpot.x, s->origin.y - s->frame->HotSpot.y,
				pix_of (cur->fgframe)->s);
		return;
	}
	call ("\"stamp\", \"%s\", %d, %d, %d, %d, %d, %s",
			kind == D_ANI ? "ani" : kind == D_SIS ? "sis" : kind == D_ROT ? "rot" : "?",
			kind == D_ROT ? pix_of (s->frame)->angle : s->frame->Index,
			s->origin.x + ox (), s->origin.y + oy (), gscale, gscale_mode, clip4 ());
}

void
DrawLine (LINE *l)
{
	call ("\"line\", %d, %d, %d, %d, %d, %d, %d, %s", l->first.x + ox (), l->first.y + oy (),
			l->second.x + ox (), l->second.y + oy (), cur->fg.r, cur->fg.g, cur->fg.b, clip4 ());
}

void BatchGraphics (void) { call ("\"batch\""); }
void UnbatchGraphics (void) { call ("\"unbatch\""); }

void
TFB_DrawScreen_Copy (const RECT *r, SCREEN src, SCREEN dest)
{
	call ("\"%s\", %d, %d, %d, %d", dest == TFB_SCREEN_TRANSITION ? "transitionsource"
			: src == TFB_SCREEN_MAIN ? "savebg" : "restbg", r->corner.x, r->corner.y, r->extent.width, r->extent.height);
}

/* ------------------------------------------------------------ the show */

/* The string tables loaded (linked with --wrap=LoadStringTableFile): each
 * file's name kept for DoInput's record of the show, and recorded:
 * [t, "load", file, strings] (strings -1 if the file doesn't load). */
STRING_TABLE __real_LoadStringTableFile (uio_DirHandle *dir, const char *fileName);

STRING_TABLE
__wrap_LoadStringTableFile (uio_DirHandle *dir, const char *fileName)
{
	STRING_TABLE t = __real_LoadStringTableFile (dir, fileName);
	static char names[64][256];
	static int n;
	strncpy (names[n % 64], fileName, 255);
	loading = names[n++ % 64];
	call ("\"load\", \"%s\", %d", fileName, t ? (int) GetStringTableCount (CaptureStringTable (t)) : -1);
	return t;
}

static void
read_line (char *buf, int size)
{
	if (!fgets (buf, size, stdin))
		buf[0] = '\0';
	buf[strcspn (buf, "\r\n")] = '\0';
}

int
main (void)
{
	static char line[65536];
	char *tok;
	int i, n, intro;

	read_line (show_file, sizeof show_file);
	/* "intro FILE": the intro, run by Introduction (endgame item 9). */
	intro = strncmp (show_file, "intro ", 6) == 0;
	if (intro)
		memmove (show_file, show_file + 6, strlen (show_file + 6) + 1);
	read_line (line, sizeof line);
	{
		int v[NUM_DRIVE_SLOTS + NUM_JET_SLOTS + NUM_MODULE_SLOTS], k = 0;
		for (tok = strtok (line, " "); tok && k < (int) (sizeof v / sizeof v[0]); tok = strtok (NULL, " "))
			v[k++] = atoi (tok);
		if (k != (int) (sizeof v / sizeof v[0]))
			return 2;
		for (i = 0; i < NUM_DRIVE_SLOTS; ++i)
			GLOBAL_SIS (DriveSlots[i]) = v[i];
		for (i = 0; i < NUM_JET_SLOTS; ++i)
			GLOBAL_SIS (JetSlots[i]) = v[NUM_DRIVE_SLOTS + i];
		for (i = 0; i < NUM_MODULE_SLOTS; ++i)
			GLOBAL_SIS (ModuleSlots[i]) = v[NUM_DRIVE_SLOTS + NUM_JET_SLOTS + i];
	}
	read_line (line, sizeof line);
	if (strcmp (line, "-"))
		for (tok = strtok (line, " "); tok && key_n < 256; tok = strtok (NULL, " "))
		{
			char name[32];
			unsigned at;
			if (sscanf (tok, "%u:%31s", &at, name) != 2)
				return 2;
			for (i = 0; i < 4 && strcmp (name, key_names[i]); ++i)
				;
			if (i == 4)
				return 2;
			keys[key_n].at = at;
			keys[key_n++].key = i;
		}
	for (i = 0; i < 2; ++i)
	{
		read_line (line, sizeof line);
		if (sscanf (line, "%63s %255s", resources[i].res, resources[i].file) != 2)
			return 2;
	}
	for (;;)
	{
		char *p;
		read_line (line, sizeof line);
		if (!line[0])
			break;
		if (sscanf (line, "MAP %d%n", &i, &n) != 1 || i < 0 || i > 255)
			return 2;
		p = line + n;
		while (*p == ' ')
			++p;
		if (strlen (p) != 768 * 2)
			return 2;
		for (n = 0; n < 768; ++n)
		{
			unsigned b;
			sscanf (p + n * 2, "%2x", &b);
			cmaps[i][n] = b;
		}
		cmap_set[i] = 1;
	}

	printf ("[\n");
	now = 0;
	if (intro)
		Introduction ();
	else
		Victory ();
	call ("\"over\"");
	printf ("\n]\n");
	return 0;
}
