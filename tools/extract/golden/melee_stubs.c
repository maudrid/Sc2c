/*
 * Attack on Crateris: the rest of UQM that melee.c, loadmele.c and master.c
 * call, for the melee teams' recording program (golden/melee.c). They draw,
 * sound, wait or start the battle, none of which the recording looks at:
 * each does nothing and gives 0. Built with MELEE_MENU, those golden/meleemenu.c
 * has or links itself are left out. Declared without UQM's headers (each is
 * called through its own prototype; 0 is a null pointer, FALSE or 0 for all).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 */

#define NOTHING(name) long name (void) { return 0; }

NOTHING (BatchGraphics)
NOTHING (BuildPickMeleeFrame)
NOTHING (CaptureDrawable)
NOTHING (ClearPlayerInputAll)
NOTHING (DestroyDrawable)
NOTHING (DestroyMusic)
NOTHING (DestroyPickMeleeFrame)
NOTHING (DestroySound)
NOTHING (DrawFilledRectangle)
NOTHING (DrawRectangle)
NOTHING (DrawStamp)
NOTHING (FadeMusic)
NOTHING (FadeScreen)
NOTHING (FillPickMeleeFrame)
NOTHING (FlushColorXForms)
NOTHING (free_gravity_well)
NOTHING (GetContextClipRect)
NOTHING (GetFrameRect)
NOTHING (InitGlobData)
NOTHING (InitSpace)
NOTHING (LoadGraphicInstance)
NOTHING (load_gravity_well)
NOTHING (LoadMusicInstance)
NOTHING (LoadSoundInstance)
NOTHING (log_add)
NOTHING (PlayMusic)
NOTHING (ReleaseDrawable)
NOTHING (SetAbsFrameIndex)
NOTHING (SetContext)
NOTHING (SetContextBackGroundColor)
NOTHING (SetContextClipRect)
NOTHING (SetContextFGFrame)
NOTHING (SetContextFont)
NOTHING (SetContextForeGroundColor)
NOTHING (SetContextOrigin)
NOTHING (StopMusic)
NOTHING (TFB_Random)
NOTHING (UnbatchGraphics)
NOTHING (UninitSpace)
NOTHING (WaitForSoundEnd)

#ifndef MELEE_MENU
NOTHING (Battle)
NOTHING (BuildBuildPickFrame)
NOTHING (BuildPickShip)
NOTHING (ClearDrawable)
NOTHING (ClearShipStatus)
NOTHING (ConfirmSaveLoad)
NOTHING (DestroyBuildPickFrame)
NOTHING (DoTextEntry)
NOTHING (DrawPickFrame)
NOTHING (DrawPickIcon)
NOTHING (DrawStarConBox)
NOTHING (FlushInput)
NOTHING (font_DrawText)
NOTHING (GetBuildPickFrameRect)
NOTHING (GetTimeCounter)
NOTHING (InitShipStatus)
NOTHING (PlayMenuSound)
NOTHING (SaveProblem)
NOTHING (SeedRandomNumbers)
NOTHING (SetMenuSounds)
NOTHING (SetPlayerInputAll)
NOTHING (SleepThreadUntil)
NOTHING (TextRect)

int GamePaused;
char PulsedInputState[4096];
#endif

int ScreenWidth = 320, ScreenHeight = 240;
void *GameSounds, *MicroFont, *StarConFont, *Screen, *ScreenContext, *SpaceContext, *StatusContext;
