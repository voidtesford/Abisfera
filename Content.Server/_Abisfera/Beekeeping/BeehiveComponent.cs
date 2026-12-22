namespace Content.Server._Abisfera.Beekeeping;

/// <summary>
/// Пасека / улей. Ресурсы приносят рабочие пчёлы с растений.
/// </summary>
[RegisterComponent]
public sealed partial class BeehiveComponent : Component
{
    [DataField]
    public int MaxFrames = 3;

    [DataField]
    public float Resources;

    [DataField]
    public float HoneycombCost = 100f;

    [DataField]
    public float BeeCost = 50f;

    [DataField]
    public float BeeSpawnChance = 0.20f;

    [DataField]
    public float BeeSpawnInterval = 2f;

    public float BeeSpawnAccumulator;

    [DataField]
    public float PlantSearchRadius = 8f;

    [DataField]
    public bool HasQueen;

    [DataField]
    public string? ChemicalId;

    /// <summary>Логическое число пчёл колонии (лимит спавна мобов).</summary>
    [DataField]
    public int BeeCount;

    [DataField]
    public int MaxHoneyPerFrame = 10;

    [DataField]
    public int MaxBeesPerFrame = 5;

    /// <summary>Как часто улей сверяет число живых рабочих с BeeCount.</summary>
    [DataField]
    public float SyncInterval = 3f;

    public float SyncAccumulator;
}

[RegisterComponent]
public sealed partial class HoneycombFrameComponent : Component
{
}

[RegisterComponent]
public sealed partial class QueenBeeComponent : Component
{
    [DataField]
    public string? ChemicalId;

    [DataField]
    public float RequiredReagent = 5f;
}

[RegisterComponent]
public sealed partial class RoyalJellyComponent : Component
{
}

/// <summary>
/// Рабочая пчела. Сама ищет растение, баффает его и приносит ресурсы улью.
/// </summary>
[RegisterComponent]
public sealed partial class WorkerBeeComponent : Component
{
    [DataField]
    public EntityUid? Hive;

    [DataField]
    public string? ChemicalId;

    [DataField]
    public float SprayAmount = 5f;

    /// <summary>Интервал попытки работы.</summary>
    [DataField]
    public float WorkInterval = 5f;

    public float WorkAccumulator;

    /// <summary>Кулдаун повторной работы на том же растении.</summary>
    [DataField]
    public float PlantCooldown = 20f;

    public EntityUid? LastPlant;
    public TimeSpan LastPlantTime;

    /// <summary>Шанс «полениться» и не работать в этот тик.</summary>
    [DataField]
    public float LazyChance = 0.15f;

    [DataField]
    public float SearchRadius = 8f;
}
