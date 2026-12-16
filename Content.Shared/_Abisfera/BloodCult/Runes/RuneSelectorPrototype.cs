// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared.Damage;
using Robust.Shared.Prototypes;

namespace Content.Shared._Abisfera.BloodCult.Runes;

[Prototype]
public sealed partial class RuneSelectorPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; set; } = default!;

    [DataField("prototype")]
    public EntProtoId Prototype { get; set; }

    // alias used by some systems
    public EntProtoId Proto => Prototype;

    [DataField]
    public float DrawTime = 4f;

    [DataField]
    public bool RequireTargetDead;

    [DataField]
    public int RequiredTotalCultists = 1;

    [DataField]
    public DamageSpecifier DrawDamage = new() { DamageDict = new() { ["Slash"] = 15 } };
}

