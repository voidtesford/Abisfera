// SPDX-License-Identifier: AGPL-3.0-or-later
using Robust.Shared.Prototypes;

namespace Content.Shared._Abisfera.BloodCult.Runes;

[Prototype]
public sealed partial class RuneSelectorPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; set; } = default!;

    [DataField("prototype")]
    public EntProtoId Prototype { get; set; }
}
