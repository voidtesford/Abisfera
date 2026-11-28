using Content.Shared.Chemistry.Reagent;
using Robust.Shared.GameStates;

namespace Content.Server._Abisfera.Beekeeping;

[RegisterComponent]
public sealed partial class BeehiveComponent : Component
{
    [DataField]
    public int MaxFrames = 3;

    [DataField]
    public float ProductionInterval = 45f;

    public float Accumulator;

    public bool HasQueen;

    [DataField]
    public string? ChemicalId;

    public int QueensProduced;

    [DataField]
    public int BeeCount = 5;
}

[RegisterComponent]
public sealed partial class HoneycombFrameComponent : Component
{
}

[RegisterComponent]
public sealed partial class QueenBeeComponent : Component
{
    [DataField]
    public string? ChemicalId;
}

[RegisterComponent]
public sealed partial class RoyalJellyComponent : Component
{
}