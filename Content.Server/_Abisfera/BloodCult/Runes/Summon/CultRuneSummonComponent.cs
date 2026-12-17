using Robust.Shared.Audio;

namespace Content.Server._Abisfera.BloodCult.Runes.Summon;

[RegisterComponent]
public sealed partial class CultRuneSummonComponent : Component
{
    [DataField]
    public SoundPathSpecifier TeleportSound = new("/Audio/_Abisfera/WhiteDream/BloodCult/veilin.ogg");
}

