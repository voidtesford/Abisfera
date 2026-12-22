using Content.Server.Botany.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Goobstation.Maths.FixedPoint;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using System.Numerics;

namespace Content.Server._Abisfera.Beekeeping;

/// <summary>
/// Рабочие пчёлы сами баффают растения и приносят ресурсы родному улью.
/// </summary>
public sealed class WorkerBeeSystem : EntitySystem
{
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedTransformSystem _xform = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<WorkerBeeComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var bee, out var xform))
        {
            // Без улья — просто декоративная/дикая, не работаем
            if (bee.Hive is not { Valid: true } hiveUid || !Exists(hiveUid))
                continue;

            if (!TryComp<BeehiveComponent>(hiveUid, out var hive) || !hive.HasQueen)
                continue;

            bee.WorkAccumulator += frameTime;
            if (bee.WorkAccumulator < bee.WorkInterval)
                continue;

            bee.WorkAccumulator = 0f;

            if (_random.Prob(bee.LazyChance))
                continue;

            TryWorkPlant(uid, bee, xform, hive, hiveUid, now);
        }
    }

    private void TryWorkPlant(
        EntityUid beeUid,
        WorkerBeeComponent bee,
        TransformComponent beeXform,
        BeehiveComponent hive,
        EntityUid hiveUid,
        TimeSpan now)
    {
        var radius = bee.SearchRadius > 0 ? bee.SearchRadius : hive.PlantSearchRadius;
        var bestPlant = EntityUid.Invalid;
        var bestDist = float.MaxValue;

        var plantQuery = EntityQueryEnumerator<PlantHolderComponent, TransformComponent>();
        while (plantQuery.MoveNext(out var plantUid, out var plant, out var plantXform))
        {
            if (plant.Seed == null || plant.Dead)
                continue;

            if (!plantXform.Coordinates.TryDistance(EntityManager, beeXform.Coordinates, out var dist))
                continue;

            if (dist > radius)
                continue;

            // Не долбить одно и то же растение слишком часто
            if (bee.LastPlant == plantUid &&
                (now - bee.LastPlantTime).TotalSeconds < bee.PlantCooldown)
                continue;

            if (dist < bestDist)
            {
                bestDist = dist;
                bestPlant = plantUid;
            }
        }

        if (bestPlant == EntityUid.Invalid || !TryComp<PlantHolderComponent>(bestPlant, out var target))
            return;

        // Перемещаемся к растению (визуально «летим» работать)
        var plantCoords = Transform(bestPlant).Coordinates;
        var offset = new Vector2(_random.NextFloat(-0.35f, 0.35f), _random.NextFloat(-0.35f, 0.35f));
        _xform.SetCoordinates(beeUid, plantCoords.Offset(offset));

        bee.LastPlant = bestPlant;
        bee.LastPlantTime = now;

        // Одна пчела = +10 ресурсов улью
        hive.Resources += 10f;

        // Баффы растения — от пчелы, с шансами
        var maxHealth = target.Seed?.Endurance ?? 100f;
        target.Health = Math.Min(maxHealth, target.Health + 0.5f);

        if (_random.Prob(0.33f))
            target.WeedLevel = Math.Max(0f, target.WeedLevel - 10f);

        if (target.Seed != null && _random.Prob(0.50f))
            target.Seed.Potency = Math.Min(100f, target.Seed.Potency + 1f);

        if (_random.Prob(0.33f))
            target.YieldMod = Math.Min(2, target.YieldMod + 1);

        // Распыление реагента колонии
        var chem = bee.ChemicalId ?? hive.ChemicalId;
        if (chem != null &&
            _solutions.TryGetSolution(bestPlant, target.SoilSolutionName, out var soln, out _))
        {
            _solutions.TryAddReagent(soln.Value, chem, FixedPoint2.New(bee.SprayAmount));
        }
    }
}
