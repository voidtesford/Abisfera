using Content.Shared._Abisfera.BloodCult.Components;
using Content.Shared._White.RadialSelector;
using Content.Shared.UserInterface;

namespace Content.Shared._Abisfera.BloodCult.Items;

/// <summary>
/// Sets radial menu state before opening so the client can show build options.
/// </summary>
public sealed class SharedCultMetalRadialSystem : EntitySystem
{
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;

    // Fallback entries if the component list is empty (e.g. on client before state arrives)
    private static readonly List<RadialSelectorEntry> DefaultEntries = new()
    {
        new() { Prototype = "CultDoor" },
        new() { Prototype = "CultGirder" },
        new() { Prototype = "CultPylon" },
        new() { Prototype = "CultFactoryAltar" },
        new() { Prototype = "CultFactoryForge" },
        new() { Prototype = "CultFactoryArchives" },
    };

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultMetalRadialComponent, ActivatableUIOpenAttemptEvent>(OnTryOpen);
        SubscribeLocalEvent<CultMetalRadialComponent, BeforeActivatableUIOpenEvent>(OnBeforeOpen);
    }

    private void OnTryOpen(Entity<CultMetalRadialComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        // Always allow open; we have fallback entries
    }

    private void OnBeforeOpen(Entity<CultMetalRadialComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        var entries = ent.Comp.Entries.Count > 0 ? ent.Comp.Entries : DefaultEntries;
        _ui.SetUiState(ent.Owner, RadialSelectorUiKey.Key, new RadialSelectorState(entries));
    }
}