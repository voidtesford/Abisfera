using Content.Shared._White.RadialSelector;
using Robust.Shared.GameStates;

namespace Content.Shared._Abisfera.BloodCult.Components;

/// <summary>
/// Provides a radial menu of cult structures when using runed metal in-hand.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CultMetalRadialComponent : Component
{
    [DataField, AutoNetworkedField]
    public List<RadialSelectorEntry> Entries = new();
}
