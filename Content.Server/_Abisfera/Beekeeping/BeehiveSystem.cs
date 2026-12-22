using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Goobstation.Maths.FixedPoint;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;
using System.Numerics;

namespace Content.Server._Abisfera.Beekeeping;

/// <summary>
/// Улей: матка, рамки, лимит пчёл, производство сот.
/// Работу с растениями делают WorkerBee (см. WorkerBeeSystem).
/// </summary>
public sealed class BeehiveSystem : EntitySystem
{
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedTransformSystem _xform = default!;
    [Dependency] private readonly SharedStackSystem _stack = default!;

    private static readonly EntProtoId WorkerBeeProto = "MobBee";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BeehiveComponent, InteractUsingEvent>(OnHiveInteractUsing);
        SubscribeLocalEvent<BeehiveComponent, InteractHandEvent>(OnHiveInteractHand);
        SubscribeLocalEvent<BeehiveComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<QueenBeeComponent, InteractUsingEvent>(OnQueenInteractUsing);
    }

    private void OnExamined(EntityUid uid, BeehiveComponent component, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var frames = GetFrameCount(uid);
        var maxBees = Math.Max(1, frames * component.MaxBeesPerFrame);
        var maxHoney = frames * component.MaxHoneyPerFrame;
        var honeyCount = CountHoneycombs(uid);
        var alive = CountAliveWorkers(uid);

        args.PushMarkup($"Матка: {(component.HasQueen ? "[color=green]есть[/color]" : "[color=red]нет[/color]")}");
        args.PushMarkup($"Рамки: {frames}/{component.MaxFrames}");
        args.PushMarkup($"Пчёлы: {component.BeeCount}/{maxBees} (в полёте: {alive})");
        args.PushMarkup($"Соты: {honeyCount}/{Math.Max(0, maxHoney)}");
        args.PushMarkup($"Ресурсы: {component.Resources:0}");
        if (component.ChemicalId != null)
            args.PushMarkup($"Реагент колонии: [color=yellow]{component.ChemicalId}[/color]");
    }

    private void OnHiveInteractUsing(EntityUid uid, BeehiveComponent component, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<QueenBeeComponent>(args.Used, out var queen))
        {
            if (component.HasQueen)
            {
                _popup.PopupEntity("В улье уже есть матка.", uid, args.User);
                return;
            }

            component.HasQueen = true;
            if (queen.ChemicalId != null)
                component.ChemicalId = queen.ChemicalId;

            if (component.BeeCount <= 0)
                component.BeeCount = 1;

            QueueDel(args.Used);
            _popup.PopupEntity("Матка помещена в улей. Колония начинает работать.", uid, args.User);
            args.Handled = true;
            // Сразу выпустим первую пчелу
            SyncWorkers(uid, component);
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

    private void OnHiveInteractHand(EntityUid uid, BeehiveComponent component, InteractHandEvent args)
    {
        if (args.Handled)
            return;

        if (!_containers.TryGetContainer(uid, "honey", out var honey) || honey.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity("В улье нет сот.", uid, args.User);
            return;
        }

        var comb = honey.ContainedEntities[^1];
        if (_containers.Remove(comb, honey))
        {
            _xform.SetCoordinates(comb, Transform(args.User).Coordinates);
            _popup.PopupEntity("Вы достали соты.", uid, args.User);
            args.Handled = true;
        }
    }

    private void OnQueenInteractUsing(EntityUid uid, QueenBeeComponent component, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (component.ChemicalId != null)
        {
            _popup.PopupEntity("Матка уже модифицирована реагентом.", uid, args.User);
            return;
        }

        if (!TryComp<SolutionContainerManagerComponent>(args.Used, out var manager))
            return;

        foreach (var (name, soln) in _solutions.EnumerateSolutions((args.Used, manager)))
        {
            if (name == null)
                continue;

            var solution = soln.Comp.Solution;
            if (solution.Volume < FixedPoint2.New(component.RequiredReagent))
                continue;

            foreach (var reagent in solution.Contents)
            {
                if (reagent.Quantity < FixedPoint2.New(component.RequiredReagent))
                    continue;

                var proto = reagent.Reagent.Prototype;
                if (proto == "Honey" || proto == "RoyalJelly")
                    continue;

                var removed = _solutions.RemoveReagent(soln, proto, FixedPoint2.New(component.RequiredReagent));
                if (removed < FixedPoint2.New(component.RequiredReagent))
                    continue;

                component.ChemicalId = proto;
                _popup.PopupEntity($"Матка модифицирована реагентом: {proto}.", uid, args.User);
                args.Handled = true;
                return;
            }
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<BeehiveComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var hive, out var xform))
        {
            if (!hive.HasQueen)
                continue;

            if (hive.BeeCount <= 0)
                hive.BeeCount = 1;

            var frames = GetFrameCount(uid);
            if (frames <= 0)
            {
                // Без рамок держим одну пчелу
                SyncWorkers(uid, hive);
                continue;
            }

            var maxBees = frames * hive.MaxBeesPerFrame;
            var maxHoney = frames * hive.MaxHoneyPerFrame;

            // Рост логического числа пчёл
            hive.BeeSpawnAccumulator += frameTime;
            if (hive.BeeSpawnAccumulator >= hive.BeeSpawnInterval)
            {
                hive.BeeSpawnAccumulator = 0f;
                if (hive.BeeCount < maxBees &&
                    hive.Resources >= hive.BeeCost &&
                    _random.Prob(hive.BeeSpawnChance))
                {
                    hive.Resources -= hive.BeeCost;
                    hive.BeeCount++;
                }
            }

            // Соты
            if (hive.Resources >= hive.HoneycombCost && CountHoneycombs(uid) < maxHoney)
            {
                hive.Resources -= hive.HoneycombCost;
                TryAddHoneycomb(uid, hive, xform);
            }

            // Сверяем живых рабочих с BeeCount
            hive.SyncAccumulator += frameTime;
            if (hive.SyncAccumulator >= hive.SyncInterval)
            {
                hive.SyncAccumulator = 0f;
                SyncWorkers(uid, hive);
            }
        }
    }

    /// <summary>
    /// Держит на карте ровно BeeCount рабочих от этого улья (добивает недостающих).
    /// </summary>
    private void SyncWorkers(EntityUid hiveUid, BeehiveComponent hive)
    {
        var alive = new List<EntityUid>();
        var q = EntityQueryEnumerator<WorkerBeeComponent>();
        while (q.MoveNext(out var beeUid, out var worker))
        {
            if (worker.Hive == hiveUid)
                alive.Add(beeUid);
        }

        // Лишних убираем (если BeeCount уменьшился)
        while (alive.Count > hive.BeeCount)
        {
            var last = alive[^1];
            alive.RemoveAt(alive.Count - 1);
            QueueDel(last);
        }

        // Недостающих спавним у улья — они сами полетят к растениям
        var need = hive.BeeCount - alive.Count;
        if (need <= 0)
            return;

        var coords = Transform(hiveUid).Coordinates;
        for (var i = 0; i < need; i++)
        {
            var offset = new Vector2(_random.NextFloat(-0.4f, 0.4f), _random.NextFloat(-0.4f, 0.4f));
            var bee = SpawnAtPosition(WorkerBeeProto, coords.Offset(offset));

            var worker = EnsureComp<WorkerBeeComponent>(bee);
            worker.Hive = hiveUid;
            worker.ChemicalId = hive.ChemicalId;
            worker.SearchRadius = hive.PlantSearchRadius;

            // Не деспавним по таймеру — живут, пока колония их держит
            // Если убьют — SyncWorkers доспавнит
        }
    }

    private int CountAliveWorkers(EntityUid hiveUid)
    {
        var n = 0;
        var q = EntityQueryEnumerator<WorkerBeeComponent>();
        while (q.MoveNext(out _, out var worker))
        {
            if (worker.Hive == hiveUid)
                n++;
        }
        return n;
    }

    private int CountHoneycombs(EntityUid uid)
    {
        if (!_containers.TryGetContainer(uid, "honey", out var honey))
            return 0;

        var count = 0;
        foreach (var ent in honey.ContainedEntities)
        {
            if (TryComp<StackComponent>(ent, out var stack))
                count += stack.Count;
            else
                count++;
        }
        return count;
    }

    private void TryAddHoneycomb(EntityUid hiveUid, BeehiveComponent hive, TransformComponent xform)
    {
        if (!_containers.TryGetContainer(hiveUid, "honey", out var honeyContainer))
            return;

        foreach (var ent in honeyContainer.ContainedEntities)
        {
            if (!TryComp<StackComponent>(ent, out var stack))
                continue;

            var max = _stack.GetMaxCount(stack);
            if (stack.Count >= max)
                continue;

            _stack.SetCount((ent, stack), stack.Count + 1);
            return;
        }

        var honeycomb = SpawnAtPosition("Honeycomb", xform.Coordinates);

        if (hive.ChemicalId != null &&
            _solutions.TryGetSolution(honeycomb, "food", out var foodSoln, out _))
        {
            _solutions.TryAddReagent(foodSoln.Value, hive.ChemicalId, FixedPoint2.New(5));
        }

        _containers.Insert(honeycomb, honeyContainer);
    }

    private int GetFrameCount(EntityUid uid)
    {
        if (_containers.TryGetContainer(uid, "frames", out var frames))
            return frames.Count;
        return 0;
    }
}
