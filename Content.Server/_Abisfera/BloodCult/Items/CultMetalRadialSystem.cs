using Content.Server.Popups;
using Content.Server.Stack;
using Content.Shared._Abisfera.BloodCult.Components;
using Content.Shared._White.RadialSelector;
using Content.Shared.Stacks;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server._Abisfera.BloodCult.Items;

/// <summary>
/// Opens radial menu on runed metal and builds cult structures by consuming sheets.
/// </summary>
public sealed class CultMetalRadialSystem : EntitySystem
{
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly StackSystem _stack = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    // construction id / entity id -> sheet cost
    private static readonly Dictionary<string, (string Entity, int Cost)> Builds = new()
    {
        ["CultDoor"] = ("CultDoor", 1),
        ["CultGirder"] = ("CultGirder", 1),
        ["CultPylon"] = ("CultPylon", 4),
        ["CultFactoryAltar"] = ("CultFactoryAltar", 3),
        ["CultFactoryForge"] = ("CultFactoryForge", 3),
        ["CultFactoryArchives"] = ("CultFactoryArchives", 3),
        ["WallCult"] = ("WallCult", 2),
    };

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultMetalRadialComponent, ActivatableUIOpenAttemptEvent>(OnTryOpen);
        SubscribeLocalEvent<CultMetalRadialComponent, BeforeActivatableUIOpenEvent>(OnBeforeOpen);
        SubscribeLocalEvent<CultMetalRadialComponent, RadialSelectorSelectedMessage>(OnSelected);
    }

    private void OnTryOpen(Entity<CultMetalRadialComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (ent.Comp.Entries.Count == 0)
            args.Cancel();
    }

    private void OnBeforeOpen(Entity<CultMetalRadialComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        _ui.SetUiState(ent.Owner, RadialSelectorUiKey.Key, new RadialSelectorState(ent.Comp.Entries));
    }

    private void OnSelected(Entity<CultMetalRadialComponent> ent, ref RadialSelectorSelectedMessage args)
    {
        if (!Builds.TryGetValue(args.SelectedItem, out var build))
        {
            _popup.PopupEntity(Loc.GetString("cult-metal-unknown-structure"), args.Actor, args.Actor);
            return;
        }

        if (!TryComp<StackComponent>(ent.Owner, out var stack) || stack.Count < build.Cost)
        {
            _popup.PopupEntity(Loc.GetString("cult-metal-not-enough", ("amount", build.Cost)), args.Actor, args.Actor);
            return;
        }

        if (!_stack.TryUse((ent.Owner, stack), build.Cost))
            return;

        var coords = Transform(args.Actor).Coordinates;
        var built = Spawn(build.Entity, coords);
        if (TryComp(built, out TransformComponent? xform))
            _transform.AnchorEntity((built, xform));
        _ui.CloseUi(ent.Owner, RadialSelectorUiKey.Key, args.Actor);
        _popup.PopupEntity(Loc.GetString("cult-metal-built"), built, args.Actor);
    }
}
