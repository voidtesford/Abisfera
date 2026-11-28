using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Containers;

namespace Content.Server._Abisfera.Beekeeping;

public sealed class BeehiveSystem : EntitySystem
{
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BeehiveComponent, InteractUsingEvent>(OnInteractUsing);
    }

    private void OnInteractUsing(EntityUid uid, BeehiveComponent component, InteractUsingEvent args)
    {
        if (HasComp<QueenBeeComponent>(args.Used))
        {
            if (component.HasQueen)
            {
                _popup.PopupEntity("В улье уже есть матка.", uid, args.User);
                return;
            }

            component.HasQueen = true;
            QueueDel(args.Used);
            _popup.PopupEntity("Матка помещена в улей. Колония начинает работать.", uid, args.User);
            args.Handled = true;
            return;
        }

        if (HasComp<HoneycombFrameComponent>(args.Used))
        {
            if (!_containers.TryGetContainer(uid, "frames", out var frames))
                return;

            if (frames.Count >= component.MaxFrames)
            {
                _popup.PopupEntity("В улье больше нет места для рамок.", uid, args.User);
                return;
            }

            if (_containers.Insert(args.Used, frames))
            {
                _popup.PopupEntity("Рамка установлена.", uid, args.User);
                args.Handled = true;
            }
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<BeehiveComponent>();
        while (query.MoveNext(out var uid, out var hive))
        {
            if (!hive.HasQueen)
                continue;

            var frameCount = 0;
            if (_containers.TryGetContainer(uid, "frames", out var frames))
                frameCount = frames.Count;

            var interval = hive.ProductionInterval / Math.Max(1, frameCount);
            hive.Accumulator += frameTime;

            if (hive.Accumulator < interval)
                continue;

            hive.Accumulator = 0;

            var honeycomb = Spawn("Honeycomb", Transform(uid).Coordinates);
            if (_containers.TryGetContainer(uid, "honey", out var honeyContainer) &&
                honeyContainer.Count < 10)
            {
                _containers.Insert(honeycomb, honeyContainer);
            }
        }
    }
}