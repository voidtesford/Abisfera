// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Abisfera.BloodCult.Narsie;

/// <summary>
/// Nar'Sie walks, corrupts structure in radius, gibs living; cultists/ghosts become harvesters.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NarsieCorruptionComponent : Component
{
    [DataField]
    public float Radius = 6f;

    [DataField]
    public float Interval = 1f;

    [DataField]
    public EntProtoId WallProto = "WallCult";

    [DataField]
    public EntProtoId DoorProto = "CultDoor";

    [DataField]
    public string FloorTile = "CultFloor";

    [DataField]
    public EntProtoId HarvesterProto = "ConstructHarvester";

    public float Accumulator;
}
