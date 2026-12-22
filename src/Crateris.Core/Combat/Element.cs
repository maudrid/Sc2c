// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/element.h, units.h,
// src/libs/graphics/pixmap.c: the frame indexing), Copyright Paul Reiche,
// Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Uqm;

namespace Crateris.Core.Combat;

/// <summary>ELEMENT_FLAGS (element.h): what an element is and where it is in the frame's steps.</summary>
[Flags]
public enum ElementFlags : ushort
{
    None = 0,
    /// <summary>A ship a side flies (not a shot, crew, an asteroid...).</summary>
    PlayerShip = 1 << 2,
    /// <summary>New this frame: set up on its first step.</summary>
    Appearing = 1 << 3,
    /// <summary>Gone: removed from the list at the end of the frame.</summary>
    Disappearing = 1 << 4,
    /// <summary>Its frame or place changed.</summary>
    Changing = 1 << 5,
    /// <summary>Touches nothing.</summary>
    NonSolid = 1 << 6,
    /// <summary>Has collided this frame.</summary>
    Collision = 1 << 7,
    /// <summary>Passes through elements of the same parent with this flag too (a ship's own shots).</summary>
    IgnoreSimilar = 1 << 8,
    DefyPhysics = 1 << 9,
    /// <summary>Its life counts down each frame.</summary>
    FiniteLife = 1 << 10,
    /// <summary>Stepped before moving this frame.</summary>
    PreProcess = 1 << 11,
    /// <summary>Stepped after moving this frame.</summary>
    PostProcess = 1 << 12,
    IgnoreVelocity = 1 << 13,
    /// <summary>Crew floating in space.</summary>
    CrewObject = 1 << 14,
    BackgroundObject = 1 << 15,
}

/// <summary>An element's display primitive's type (GRAPHICS_PRIM, prim.h); <see cref="None"/> is NO_PRIM, not drawn.</summary>
public enum PrimType : byte
{
    Point = 0,
    Stamp,
    StampFill,
    Line,
    Text,
    Rect,
    RectFill,
    /// <summary>NO_PRIM (NUM_PRIMS): not drawn, and to TrackShip cloaked.</summary>
    None,
}

/// <summary>
/// A sprite sheet a battle draws or tests (a DRAWABLE): its resource, how
/// many frames it has, and for the big size (the one collisions test,
/// InitIntersectFrame's farray[0]) each frame's shape.
/// </summary>
public sealed class Sheet
{
    public Sheet(string id, int count, IReadOnlyList<IntersectFrame>? shapes = null,
        IReadOnlyList<FrameRect>? rects = null)
    {
        if (count < 1)
            throw new ArgumentException($"{id} has no frames");
        if (shapes != null && shapes.Count != count)
            throw new ArgumentException($"{id} has {count} frames but {shapes.Count} shapes");
        if (rects != null && rects.Count != count)
            throw new ArgumentException($"{id} has {count} frames but {rects.Count} sizes");
        Id = id;
        Count = count;
        Shapes = shapes;
        Rects = rects;
    }

    public string Id { get; }
    public int Count { get; }
    public IReadOnlyList<IntersectFrame>? Shapes { get; }

    /// <summary>Each frame's size and hot spot, at any size (GetFrameRect), where known.</summary>
    public IReadOnlyList<FrameRect>? Rects { get; }

    public override string ToString() => Id;
}

/// <summary>A frame's size and hot spot (GetFrameRect: its extent, and its corner at minus the hot spot).</summary>
public readonly record struct FrameRect(int Width, int Height, int HotSpotX, int HotSpotY);

/// <summary>
/// A FRAME: a sheet and an index in it, compared as UQM compares the
/// pointers (the same sheet and index); <c>default</c> is the null frame.
/// The indexing is pixmap.c's.
/// </summary>
public readonly record struct Frame(Sheet? Sheet, ushort Index)
{
    public bool IsNull => Sheet is null;

    /// <summary>GetFrameCount: 0 for the null frame.</summary>
    public int Count => Sheet?.Count ?? 0;

    /// <summary>SetAbsFrameIndex: the index taken round the sheet's frames.</summary>
    public Frame SetAbs(int index) => Sheet is null ? this : new Frame(Sheet, (ushort)((ushort)index % Sheet.Count));

    /// <summary>SetRelFrameIndex.</summary>
    public Frame SetRel(int offset)
    {
        if (Sheet is null)
            return this;
        short offs = (short)offset;
        if (offs < 0)
            while ((offs = (short)(offs + Sheet.Count)) < 0)
            {
            }
        return new Frame(Sheet, (ushort)((Index + offs) % Sheet.Count));
    }

    /// <summary>IncFrameIndex: the next frame, the first after the last.</summary>
    public Frame Inc() => Sheet is null ? this : new Frame(Sheet, (ushort)(Index < Sheet.Count - 1 ? Index + 1 : 0));

    /// <summary>DecFrameIndex: the frame before, the last before the first.</summary>
    public Frame Dec() => Sheet is null ? this : new Frame(Sheet, (ushort)(Index > 0 ? Index - 1 : Sheet.Count - 1));

    /// <summary>SetEquFrameIndex: <paramref name="dst"/>'s sheet at <paramref name="src"/>'s index; null if either is.</summary>
    public static Frame SetEqu(Frame dst, Frame src) => dst.IsNull || src.IsNull ? default : dst.SetAbs(src.Index);

    /// <summary>
    /// GetFrameRect: the frame's size and hot spot (its corner is minus the
    /// hot spot), from its sheet's sizes or, for a sheet collisions test,
    /// its shape.
    /// </summary>
    public FrameRect Rect => Sheet?.Rects?[Index]
        ?? (Sheet?.Shapes?[Index] is { } s ? new FrameRect(s.Width, s.Height, s.HotSpotX, s.HotSpotY)
            : throw new InvalidOperationException($"{Sheet?.Id ?? "a null frame"} frame {Index} has no size"));

    /// <summary>The frame's shape, for a sheet collisions test.</summary>
    public IntersectFrame Shape => Sheet?.Shapes?[Index]
        ?? throw new InvalidOperationException($"{Sheet?.Id ?? "a null frame"} frame {Index} has no shape to test");

    public override string ToString() => Sheet is null ? "null" : $"{Sheet.Id}[{Index}]";
}

/// <summary>
/// A farray: a sheet's three sizes, big, medium and small (the zoom picks
/// one, PostProcessQueue). stars_in_space has the one size: its elements
/// (crew, lasers, ion trails) are points and lines, never stamps.
/// </summary>
public sealed class Views
{
    private readonly Sheet[] _sheets;

    public Views(params Sheet[] sheets)
    {
        if (sheets.Length is not (1 or ShipGraphics.Views))
            throw new ArgumentException("a sheet comes in one size or three");
        _sheets = sheets;
    }

    /// <summary>farray[zoom]: the size's first frame.</summary>
    public Frame this[int zoom] => zoom < _sheets.Length ? new Frame(_sheets[zoom], 0)
        : throw new InvalidOperationException($"{_sheets[0].Id} has one size");

    public int Sizes => _sheets.Length;
}

/// <summary>STATE: a place (world units, which the camera's scroll moves) and an image.</summary>
public struct ElementState
{
    public short X, Y;
    public Frame Frame;
    public Views? FrameArray;
}

/// <summary>UQM's ELEMENT callbacks: before or after moving, and on dying.</summary>
public delegate void ElementProcess(Element element);

/// <summary>UQM's collision callback: each element and where it was when they touched (display units).</summary>
public delegate void ElementCollision(Element element0, (short X, short Y) at0, Element element1, (short X, short Y) at1);

/// <summary>
/// An element of a battle (element.h's ELEMENT): a ship, a shot, an
/// asteroid, the planet, crew floating, an explosion. Its fields are UQM's,
/// with UQM's types: the unions are kept as aliases (<see cref="HitPoints"/>
/// is <see cref="CrewLevel"/>, <see cref="BlastOffset"/> and
/// <see cref="NextTurn"/> are <see cref="ThrustWait"/>). Elements live in
/// a <see cref="DisplayList"/>'s slots and are reused once freed, as UQM's
/// handles are: a stale <see cref="Target"/> may point to a new element.
/// </summary>
public sealed class Element
{
    internal Element(int slot) => Slot = slot;

    /// <summary>The element's slot in its list (UQM's handle), 1 to the list's size.</summary>
    public int Slot { get; }

    /// <summary>
    /// The element's number in its battle (stage 6c item 4): given by its
    /// list as it's allocated (<see cref="DisplayList.Alloc"/>), counting
    /// up through the battle, so it stays the element's while it lives and
    /// no other element of the battle has it, where <see cref="Slot"/> is
    /// reused. The snapshot sends it with each element and with each sound
    /// placed at one, for a client's sound to follow its element. Not
    /// UQM's (its handles are reused); copied only by <see cref="Copy"/>.
    /// </summary>
    public int Serial { get; internal set; }

    internal Element? Pred, Succ;
    internal bool InList;

    public ElementProcess? PreprocessFunc, PostprocessFunc, DeathFunc;
    public ElementCollision? CollisionFunc;

    /// <summary>The side the element is: 0 or 1, or -1 neutral (NEUTRAL_PLAYER_NUM).</summary>
    public short PlayerNr;
    public ElementFlags StateFlags;
    public ushort LifeSpan;

    /// <summary>A ship's crew (crew_level), or anything else's hit points.</summary>
    public ushort CrewLevel;
    public byte MassPoints, TurnWait, ThrustWait, ColorCycleIndex;
    public Velocity Velocity;
    public readonly IntersectControl Intersect = new();

    /// <summary>
    /// IntersectControl.IntersectStamp.frame as a frame of its sheet (the
    /// big size's, <see cref="Intersect"/>'s shape is its): the AI measures
    /// a ship by the sheet's first frame (tactical_intelligence's footprint),
    /// which is the sheet the ship was last set up with for contact, not
    /// always the one it's drawn with (the Arilou teleporting, non-solid,
    /// keeps its hull's). The default before one is set.
    /// </summary>
    public Frame IntersectStamp;
    public PrimType Prim;

    /// <summary>
    /// The primitive's colour as UQM's MAKE_RGB15 gives it (red, green,
    /// blue, 5 bits each), 0 black; <see cref="NoColor"/> before any is
    /// set (a zeroed primitive, whose alpha 0 isn't BLACK_COLOR). UQM keeps
    /// it in the element's primitive, which <see cref="Clear"/> leaves as
    /// AllocElement's memset does: an element reusing a slot starts with
    /// the colour its last one left (each slot has its own primitive, as
    /// UQM hands out both last freed first).
    /// </summary>
    public int PrimColor = NoColor;

    /// <summary><see cref="PrimColor"/> never set.</summary>
    public const int NoColor = -1;
    public ElementState Current, Next;

    /// <summary>The ship the element belongs to (pParent), or none.</summary>
    public Starship? Parent;

    /// <summary>The element it homes in on or follows (hTarget), or none.</summary>
    public Element? Target;

    /// <summary>
    /// Co-op: its <see cref="Target"/> was a player's ship whose crew ran
    /// out, let go as it died (Untarget) before the tracker next looked at
    /// it; the Sa-Matra's sentinels then take one at random as for a dead
    /// target still kept (<see cref="Battle.RetargetAfterDeadTarget"/>,
    /// audit finding F21). UQM has no such field.
    /// </summary>
    internal bool TargetDied;

    /// <summary>
    /// A ship's code's own state for the element, not UQM's: what UQM's
    /// code tells by comparing callbacks, which are closures here (an Orz
    /// marine aboard a ship, ORZ_MARINE in shofixti.c, keeps the ship it
    /// boarded: <see cref="OrzShip"/>). Copied and cleared with the rest.
    /// </summary>
    internal object? Tag;

    /// <summary>
    /// The ship whose shot left this blast (weapon_collision's), not UQM's:
    /// a blast has no <see cref="Parent"/>, as UQM's, so that the ship's
    /// going leaves it be; only the Orz's turret flash reads it, to tell its
    /// own shot's blast from a teammate's. Copied and cleared with the rest.
    /// </summary>
    internal Starship? BlastOf;

    /// <summary>hit_points: <see cref="CrewLevel"/>'s other name.</summary>
    public ushort HitPoints
    {
        get => CrewLevel;
        set => CrewLevel = value;
    }

    /// <summary>blast_offset: <see cref="ThrustWait"/>'s other name, for a shot.</summary>
    public byte BlastOffset
    {
        get => ThrustWait;
        set => ThrustWait = value;
    }

    /// <summary>
    /// A line's start as last drawn (its place before the frame's
    /// PostProcess, in the frame's moved coordinates): after the frame its
    /// place and next are both the line's end. Not UQM's (its display list
    /// keeps the line's two points); only read, for the players' view.
    /// </summary>
    public short LineStartX, LineStartY;

    /// <summary>
    /// The point of its display primitive as PostProcessQueue last set it
    /// (UQM's Object.Point; a line's Line.first, its start, in the same
    /// place of the primitive's union), in world units: a line's place
    /// before the frame's PostProcess, anything else's after, in the
    /// frame's moved coordinates; as it was in a frame that didn't set it
    /// (the view still and the element neither appearing nor changing).
    /// What a sound placed at it is placed at (CalcSoundPosition).
    /// Kept by AllocElement, as the primitive is; copied with the element.
    /// </summary>
    public short PrimPointX, PrimPointY;

    /// <summary>
    /// <see cref="PrimPointX"/> as UQM's display list holds it and
    /// CalcSoundPosition gives it: display pixels at the frame's zoom
    /// (CalcDisplayCoord), less half the space window.
    /// </summary>
    public short PanX, PanY;

    /// <summary>
    /// The pass of <see cref="Battle"/>'s PostProcessQueue that last put it in
    /// the display list (InsertPrim; -1 none): an element added after the
    /// queue went past its place (the Chmmr's tractor beam's shadows, put
    /// at the list's head in its postprocess) isn't drawn until the next
    /// frame (<see cref="Battle.Drawn"/>).
    /// </summary>
    public int DrawnPass = -1;

    /// <summary>next_turn: <see cref="ThrustWait"/>'s other name, for an animation.</summary>
    public byte NextTurn
    {
        get => ThrustWait;
        set => ThrustWait = value;
    }

    /// <summary>The element after this one in its list, or none.</summary>
    public Element? Successor => Succ;

    /// <summary>The element before this one in its list (GetPredElement), or none.</summary>
    public Element? Predecessor => Pred;

    /// <summary>
    /// A copy of the element, outside the list and its slot (UQM's struct
    /// copies, <c>Ship = *ShipPtr</c>: the AI works on one): every field
    /// as the element's, its intersection control copied too; it shares the
    /// element's slot number and links, but the list never holds it.
    /// </summary>
    internal Element Copy()
    {
        var c = new Element(Slot);
        c.CopyFrom(this);
        c.Serial = Serial;
        return c;
    }

    /// <summary>
    /// UQM's <c>*e = *src</c> on a list element's struct (a ship's code
    /// copying a shot into a newly allocated element, its primitive with
    /// it): every field as <paramref name="src"/>'s, its intersection
    /// control too, and its links (which putting it in the list sets
    /// again); its own slot, and whether it's in the list, stay its own.
    /// </summary>
    internal void CopyFrom(Element src)
    {
        Pred = src.Pred;
        Succ = src.Succ;
        PreprocessFunc = src.PreprocessFunc;
        PostprocessFunc = src.PostprocessFunc;
        DeathFunc = src.DeathFunc;
        CollisionFunc = src.CollisionFunc;
        PlayerNr = src.PlayerNr;
        StateFlags = src.StateFlags;
        LifeSpan = src.LifeSpan;
        CrewLevel = src.CrewLevel;
        MassPoints = src.MassPoints;
        TurnWait = src.TurnWait;
        ThrustWait = src.ThrustWait;
        ColorCycleIndex = src.ColorCycleIndex;
        Velocity = src.Velocity;
        Prim = src.Prim;
        PrimColor = src.PrimColor;
        PrimPointX = src.PrimPointX;
        PrimPointY = src.PrimPointY;
        PanX = src.PanX;
        PanY = src.PanY;
        Current = src.Current;
        Next = src.Next;
        Parent = src.Parent;
        Target = src.Target;
        TargetDied = src.TargetDied;
        Tag = src.Tag;
        BlastOf = src.BlastOf;
        Intersect.Frame = src.Intersect.Frame;
        IntersectStamp = src.IntersectStamp;
        Intersect.OriginX = src.Intersect.OriginX;
        Intersect.OriginY = src.Intersect.OriginY;
        Intersect.EndX = src.Intersect.EndX;
        Intersect.EndY = src.Intersect.EndY;
        Intersect.LastTime = src.Intersect.LastTime;
    }

    /// <summary>AllocElement's memset: every field cleared but the primitive's colour (<see cref="PrimColor"/>), not drawn.</summary>
    internal void Clear()
    {
        Pred = Succ = null;
        PreprocessFunc = PostprocessFunc = DeathFunc = null;
        CollisionFunc = null;
        PlayerNr = 0;
        StateFlags = ElementFlags.None;
        LifeSpan = 0;
        CrewLevel = 0;
        MassPoints = TurnWait = ThrustWait = ColorCycleIndex = 0;
        Velocity = default;
        Intersect.Clear();
        IntersectStamp = default;
        Prim = PrimType.None;
        Current = Next = default;
        Parent = null;
        Target = null;
        TargetDied = false;
        Tag = null;
        BlastOf = null;
    }

    public override string ToString() => $"element {Slot} ({StateFlags}, {Current.Frame})";
}
