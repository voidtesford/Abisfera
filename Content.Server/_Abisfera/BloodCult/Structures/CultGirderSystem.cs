using Content.Shared._Abisfera.BloodCult.Structures;
using Content.Server.Stack;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared._Abisfera.BloodCult.BloodCultist;
using Content.Shared._Abisfera.BloodCult.Runes;
using Content.Goobstation.Maths.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Server._Abisfera.BloodCult.Structures;

public sealed class CultGirderSystem : EntitySystem
{
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly StackSystem _stack = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solution = default!;
    [Dependency] private readonly SharedBodySystem _body = default!;
    [Dependency] private readonly SharedTransformSystem _xform = default!;

    /// <summary>Стена как в CultMetalRadial (WallCult).</summary>
    private static readonly EntProtoId WallProto = "WallCult";
    private static readonly EntProtoId MetalProto = "RunedMetal";

    /// <summary>С разборки балки — 1 рунический метал.</summary>
    private const int MetalReturn = 1;

    /// <summary>С балки в стену — 1 рунический метал.</summary>
    private const int MetalToWall = 1;

    private const string HolyReagent = "Holywater";
    private static readonly FixedPoint2 HolyAmount = FixedPoint2.New(40);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultGirderComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<RuneDrawerComponent, MeleeHitEvent>(OnDaggerHit);
    }

    private void OnInteractUsing(Entity<CultGirderComponent> girder, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!HasComp<BloodCultistComponent>(args.User))
            return;

        // Кинжал культа — разборка
        if (HasComp<RuneDrawerComponent>(args.Used))
        {
            args.Handled = true;
            Deconstruct(girder);
            return;
        }

        // Accept any stack of RunedMetalSheets (RunedMetal, RunedMetal1, RunedMetal4, RunedMetal20, ...)
        if (!TryComp<StackComponent>(args.Used, out var stack) || stack.StackTypeId != "RunedMetalSheets")
            return;

        if (stack.Count < MetalToWall)
        {
            _popup.PopupEntity(Loc.GetString("cult-metal-not-enough", ("amount", MetalToWall)), girder, args.User);
            return;
        }

        args.Handled = true;
        _stack.ReduceCount((args.Used, stack), MetalToWall);

        var pos = Transform(girder).Coordinates;
        Del(girder.Owner);
        var wall = Spawn(WallProto, pos);
        if (TryComp(wall, out TransformComponent? xform))
            _xform.AnchorEntity((wall, xform));
    }

    private void OnDaggerHit(Entity<RuneDrawerComponent> dagger, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0)
            return;

        foreach (var target in args.HitEntities)
        {
            if (HasComp<CultGirderComponent>(target))
            {
                if (!HasComp<BloodCultistComponent>(args.User))
                    continue;
                Deconstruct((target, Comp<CultGirderComponent>(target)));
                continue;
            }

            if (target == args.User)
                continue;
            if (!HasComp<BloodCultistComponent>(args.User) || !HasComp<BloodCultistComponent>(target))
                continue;

            var removed = FixedPoint2.Zero;

            if (TryComp<BloodstreamComponent>(target, out var blood) &&
                _solution.TryGetSolution(target, blood.BloodSolutionName, out var bloodSoln, out _))
            {
                removed += _solution.RemoveReagent(bloodSoln.Value, HolyReagent, HolyAmount);
            }

            foreach (var (organId, _) in _body.GetBodyOrgans(target))
            {
                if (!HasComp<StomachComponent>(organId))
                    continue;
                if (!_solution.TryGetSolution(organId, StomachSystem.DefaultSolutionName, out var stomachSoln, out _))
                    continue;
                removed += _solution.RemoveReagent(stomachSoln.Value, HolyReagent, HolyAmount);
            }

            if (removed <= FixedPoint2.Zero)
                continue;

            _popup.PopupEntity(Loc.GetString("cult-dagger-purge-holy", ("amount", removed)), target, args.User);
            _popup.PopupEntity(Loc.GetString("cult-dagger-purge-holy-self", ("amount", removed)), target, target);
        }
    }

    private void Deconstruct(Entity<CultGirderComponent> girder)
    {
        var coords = Transform(girder).Coordinates;
        var stackEnt = Spawn(MetalProto, coords);
        _stack.SetCount(stackEnt, MetalReturn);
        Del(girder.Owner);
    }
}
