/*
 * Attack on Crateris: record UQM's ovals (planets/oval.c's DrawOval and
 * DrawFilledOval, the star map's spheres and fuel circle) for the C# port
 * (docs/plans/stage-6.md, 6b item 5).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * Built by tools/extract/golden_uqm.py against the UQM 0.8.0 source. It
 * includes UQM's planets/oval.c and is linked with UQM's
 * libs/graphics/clipline.c (_clip_line, which finds the quarters that may
 * show). This program's own: the screen's size (320 by 240: the space
 * window SIS_SCREEN_WIDTH by SIS_SCREEN_HEIGHT, 242 by 227), DrawBatch, which follows the primitives'
 * links as frame.c's does and records each primitive, and DrawLine,
 * which records the line.
 *
 * Input, a line an oval: "o X Y W H OFF" (DrawOval, OFF the points left
 * out between those drawn) or "f X Y W H" (DrawFilledOval); "end".
 *
 * Output: a JSON line each: [prim, ...], each ["p", x, y] (POINT_PRIM),
 * ["r", x, y, w, h] (RECTFILL_PRIM) or ["l", x1, y1, x2, y2] (DrawLine),
 * in the order drawn.
 */

#include "planets/oval.c"

#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static CONTEXT_DESC ctx;
CONTEXT _pCurContext = &ctx;
int ScreenWidth = 320, ScreenHeight = 240;   /* SIS_SCREEN_WIDTH and _HEIGHT come from them */
static int first;

static void
sep (void)
{
	if (!first)
		printf (", ");
	first = 0;
}

void
DrawBatch (PRIMITIVE *base, PRIM_LINKS links, BATCH_FLAGS flags)
{
	COUNT i;
	(void) flags;
	for (i = GetPredLink (links); i != END_OF_LIST; i = GetSuccLink (GetPrimLinks (&base[i])))
	{
		PRIMITIVE *p = &base[i];
		sep ();
		switch (GetPrimType (p))
		{
			case POINT_PRIM:
				printf ("[\"p\", %d, %d]", p->Object.Point.x, p->Object.Point.y);
				break;
			case RECTFILL_PRIM:
				printf ("[\"r\", %d, %d, %d, %d]", p->Object.Rect.corner.x, p->Object.Rect.corner.y,
						p->Object.Rect.extent.width, p->Object.Rect.extent.height);
				break;
			default:
				fprintf (stderr, "ovals: a primitive of type %d\n", (int) GetPrimType (p));
				exit (3);
		}
	}
}

void
DrawLine (LINE *l)
{
	sep ();
	printf ("[\"l\", %d, %d, %d, %d]", l->first.x, l->first.y, l->second.x, l->second.y);
}

int
main (void)
{
	char line[256];
	while (fgets (line, sizeof line, stdin))
	{
		char kind;
		int x, y, w, h, off = 0;
		RECT r;
		if (!strncmp (line, "end", 3))
			break;
		if (sscanf (line, "%c %d %d %d %d %d", &kind, &x, &y, &w, &h, &off) < 5)
		{
			fprintf (stderr, "ovals: bad line %s", line);
			return 2;
		}
		r.corner.x = x;
		r.corner.y = y;
		r.extent.width = w;
		r.extent.height = h;
		first = 1;
		printf ("[");
		if (kind == 'o')
			DrawOval (&r, (BYTE) off);
		else
			DrawFilledOval (&r);
		printf ("]\n");
	}
	return 0;
}
