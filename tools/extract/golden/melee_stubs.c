/*
 * Attack on Crateris: the rest of UQM that melee.c, loadmele.c and master.c
 * call, for the melee teams' recording program (golden/melee.c). They draw,
 * sound, wait or start the battle, none of which the recording looks at:
 * each does nothing and gives 0. Declared without UQM's headers (each is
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
NOTHING (Battle)
NOTHING (BuildBuildPickFrame)
NOTHING (BuildPickMeleeFrame)
NOTHING (BuildPickShip)
NOTHING (CaptureDrawable)
NOTHING (ClearDrawable)
NOTHING (ClearPlayerInputAll)
NOTHING (ClearShipStatus)
NOTHING (ConfirmSaveLoad)
NOTHING (DestroyBuildPickFrame)
NOTHING (DestroyDrawable)
NOTHING (DestroyMusic)
NOTHING (DestroyPickMeleeFrame)
NOTHING (DestroySound)
NOTHING (DoTextEntry)
NOTHING (DrawFilledRectangle)
NOTHING (DrawPickFrame)
NOTHING (DrawPickIcon)
NOTHING (DrawRectangle)
NOTHING (DrawStamp)
NOTHING (DrawStarConBox)
NOTHING (FadeMusic)
NOTHING (FadeScreen)
NOTHING (FillPickMeleeFrame)
NOTHING (FlushColorXForms)
NOTHING (FlushInput)
NOTHING (font_DrawText)
NOTHING (free_gravity_well)
NOTHING (GetBuildPickFrameRect)
NOTHING (GetContextClipRect)
NOTHING (GetFrameRect)
NOTHING (GetTimeCounter)
NOTHING (InitGlobData)
NOTHING (InitShipStatus)
NOTHING (InitSpace)
NOTHING (LoadGraphicInstance)
NOTHING (load_gravity_well)
NOTHING (LoadMusicInstance)
NOTHING (LoadSoundInstance)
NOTHING (log_add)
NOTHING (PlayMenuSound)
NOTHING (PlayMusic)
NOTHING (ReleaseDrawable)
NOTHING (SaveProblem)
NOTHING (SeedRandomNumbers)
NOTHING (SetAbsFrameIndex)
NOTHING (SetContext)
NOTHING (SetContextBackGroundColor)
NOTHING (SetContextClipRect)
NOTHING (SetContextFGFrame)
NOTHING (SetContextFont)
NOTHING (SetContextForeGroundColor)
NOTHING (SetContextOrigin)
NOTHING (SetMenuSounds)
NOTHING (SetPlayerInputAll)
NOTHING (SleepThreadUntil)
NOTHING (StopMusic)
NOTHING (TextRect)
NOTHING (TFB_Random)
NOTHING (UnbatchGraphics)
NOTHING (UninitSpace)
NOTHING (WaitForSoundEnd)

int ScreenWidth = 320, ScreenHeight = 240, GamePaused;
void *GameSounds, *MicroFont, *StarConFont, *Screen, *ScreenContext, *SpaceContext, *StatusContext;
char PulsedInputState[4096];
