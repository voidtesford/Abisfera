using Content.Server.Botany.Components;

namespace Content.Server._Abisfera.Beekeeping;

/// <summary>
/// Active beehives (with queen) give a permanent yield bonus to nearby plants.
/// </summary>
public sealed class BeehivePlantBuffSystem : EntitySystem
{
    private const float BuffRadius = 5f;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<BeehiveComponent>();
        while (query.MoveNext(out var uid, out var hive))
        {
            if (!hive.HasQueen)
                continue;

            var plantQuery = EntityQueryEnumerator<PlantHolderComponent, TransformComponent>();
            while (plantQuery.MoveNext(out var plantUid, out var plant, out var plantXform))
            {
                if (!plantXform.Coordinates.TryDistance(EntityManager, Transform(uid).Coordinates, out var distance))
                    continue;

                if (distance > BuffRadius)
                    continue;

                // Permanent +1 yield (plant system clamps it to maximum 2)
                if (plant.YieldMod < 2)
                    plant.YieldMod += 1;
            }
        }
    }
}