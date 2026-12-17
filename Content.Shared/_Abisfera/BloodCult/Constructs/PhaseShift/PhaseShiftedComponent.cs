using Content.Shared.Physics;
using Content.Shared.StatusEffect;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Abisfera.BloodCult.Constructs.PhaseShift;

[RegisterComponent]
public sealed partial class BloodCultPhaseShiftedComponent : Component
{
    [DataField]
    public ProtoId<StatusEffectPrototype> StatusEffectId = "BloodCultPhaseShifted";

    [DataField]
    public float MovementSpeedBuff = 1.5f;

    [DataField]
    public int CollisionMask = (int) CollisionGroup.GhostImpassable;

    [DataField]
    public int CollisionLayer;

    [DataField]
    public EntProtoId PhaseInEffect = "EffectEmpPulseNoSound";

    [DataField]
    public EntProtoId PhaseOutEffect = "EffectEmpPulseNoSound";

    [DataField]
    public SoundSpecifier PhaseInSound = new SoundPathSpecifier(new ResPath("/Audio/_Abisfera/WhiteDream/BloodCult/veilin.ogg"));

    [DataField]
    public SoundSpecifier PhaseOutSound =
        new SoundPathSpecifier(new ResPath("/Audio/_Abisfera/WhiteDream/BloodCult/veilout.ogg"));

    public int StoredMask;
    public int StoredLayer;
}