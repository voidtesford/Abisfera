using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Electrocution;
using Content.Shared.Interaction;
using Content.Shared.UserInterface;
using Content.Shared._Abisfera.BloodCult.BloodCultist;
using Content.Shared._Abisfera.BloodCult.Constructs;
using Content.Goobstation.Maths.FixedPoint;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared._Abisfera.BloodCult.Structures;

/// <summary>
/// Blocks non-cultist UI use and electrocutes on touch (same as cult door).
/// </summary>
public sealed class CultRestrictedSystem : EntitySystem
{
    [Dependency] private readonly SharedElectrocutionSystem _electrocution = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private static readonly DamageSpecifier BurnFallback = new()
    {
        DamageDict = { ["Heat"] = FixedPoint2.New(20) }
    };

    private readonly Dictionary<EntityUid, TimeSpan> _lastShock = new();
    private static readonly TimeSpan ShockCooldown = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan StunTime = TimeSpan.FromSeconds(3);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultRestrictedComponent, ActivatableUIOpenAttemptEvent>(OnUiAttempt);
        SubscribeLocalEvent<CultRestrictedComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<CultRestrictedComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);
        SubscribeLocalEvent<CultRestrictedComponent, StartCollideEvent>(OnCollide);
    }

    private void OnUiAttempt(Entity<CultRestrictedComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (IsCultist(args.User))
            return;

        args.Cancel();
        TryShock(ent, args.User);
    }

    private void OnBeforeUiOpen(Entity<CultRestrictedComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        // Extra safety if attempt event is skipped
        if (IsCultist(args.User))
            return;

        TryShock(ent, args.User);
    }

    private void OnInteractHand(Entity<CultRestrictedComponent> ent, ref InteractHandEvent args)
    {
        if (IsCultist(args.User))
            return;

        args.Handled = true;
        TryShock(ent, args.User);
    }

    private void OnCollide(Entity<CultRestrictedComponent> ent, ref StartCollideEvent args)
    {
        if (IsCultist(args.OtherEntity))
            return;

        TryShock(ent, args.OtherEntity);
    }

    private void TryShock(EntityUid source, EntityUid user)
    {
        var now = _timing.CurTime;
        if (_lastShock.TryGetValue(user, out var last) && now - last < ShockCooldown)
            return;

        _lastShock[user] = now;

        var stunned = _electrocution.TryDoElectrocution(
            user, source, 20, StunTime, true, 1f, ignoreInsulation: true);

        if (!stunned)
            _damageable.TryChangeDamage(user, BurnFallback, origin: source);
    }

    private bool IsCultist(EntityUid user)
    {
        return HasComp<BloodCultistComponent>(user) || HasComp<ConstructComponent>(user);
    }
}
