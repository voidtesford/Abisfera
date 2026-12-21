using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Doors;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Electrocution;
using Content.Shared.Interaction;
using Content.Shared.Prying.Components;
using Content.Shared._Abisfera.BloodCult.BloodCultist;
using Content.Shared._Abisfera.BloodCult.Constructs;
using Content.Goobstation.Maths.FixedPoint;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared._Abisfera.BloodCult.RunedDoor;

/// <summary>
/// Cult door: cultists only, electrocutes others, auto-closes without power.
/// </summary>
public sealed class RunedDoorSystem : EntitySystem
{
    [Dependency] private readonly SharedElectrocutionSystem _electrocution = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedDoorSystem _door = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private static readonly DamageSpecifier BurnFallback = new()
    {
        DamageDict = { ["Heat"] = FixedPoint2.New(20) }
    };

    private readonly Dictionary<EntityUid, TimeSpan> _lastShock = new();
    private static readonly TimeSpan ShockCooldown = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan StunTime = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan AutoCloseDelay = TimeSpan.FromSeconds(5);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RunedDoorComponent, BeforeDoorOpenedEvent>(OnBeforeDoorOpened);
        SubscribeLocalEvent<RunedDoorComponent, BeforePryEvent>(OnBeforePry);
        SubscribeLocalEvent<RunedDoorComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<RunedDoorComponent, StartCollideEvent>(OnStartCollide);
        SubscribeLocalEvent<RunedDoorComponent, DoorStateChangedEvent>(OnDoorStateChanged);
    }

    private void OnBeforeDoorOpened(Entity<RunedDoorComponent> door, ref BeforeDoorOpenedEvent args)
    {
        if (args.User is not { } user)
            return;

        if (CanInteract(user))
            return;

        args.Cancel();
        TryShock(door, user);
    }

    private void OnBeforePry(Entity<RunedDoorComponent> door, ref BeforePryEvent args)
    {
        args.Cancelled = true;
        if (args.User != default)
            TryShock(door, args.User);
    }

    private void OnInteractHand(Entity<RunedDoorComponent> door, ref InteractHandEvent args)
    {
        if (CanInteract(args.User))
            return;

        TryShock(door, args.User);
    }

    private void OnStartCollide(Entity<RunedDoorComponent> door, ref StartCollideEvent args)
    {
        if (!TryComp<DoorComponent>(door, out var doorComp))
            return;

        if (doorComp.State is not (DoorState.Closed or DoorState.Denying))
            return;

        if (CanInteract(args.OtherEntity))
            return;

        TryShock(door, args.OtherEntity);
    }

    private void OnDoorStateChanged(Entity<RunedDoorComponent> door, ref DoorStateChangedEvent args)
    {
        // Auto-close without Airlock/power: schedule close when fully open.
        if (args.State != DoorState.Open)
            return;

        _door.SetNextStateChange(door, AutoCloseDelay);
    }

    private void TryShock(EntityUid door, EntityUid user)
    {
        var now = _timing.CurTime;
        if (_lastShock.TryGetValue(user, out var last) && now - last < ShockCooldown)
            return;

        _lastShock[user] = now;

        var stunned = _electrocution.TryDoElectrocution(
            user, door, 20, StunTime, true, 1f, ignoreInsulation: true);

        if (!stunned)
            _damageable.TryChangeDamage(user, BurnFallback, origin: door);
    }

    private bool CanInteract(EntityUid user)
    {
        return HasComp<BloodCultistComponent>(user) || HasComp<ConstructComponent>(user);
    }
}
