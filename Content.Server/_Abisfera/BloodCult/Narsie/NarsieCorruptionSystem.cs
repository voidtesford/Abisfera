// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Server.Body.Systems;
using Content.Server.Mind;
using Content.Shared._Abisfera.BloodCult.BloodCultist;
using Content.Shared._Abisfera.BloodCult.Narsie;
using Content.Shared.Doors.Components;
using Content.Shared.Ghost;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Utility;

namespace Content.Server._Abisfera.BloodCult.Narsie;

/// <summary>
/// Corrupts floors / normal walls / normal airlocks. Never destroys via EventHorizon.
/// Skips shutters, blast doors, radiation shutters.
/// </summary>
public sealed class NarsieCorruptionSystem : EntitySystem
{
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDef = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedTransformSystem _xform = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly BodySystem _body = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NarsieCorruptionComponent, GetVerbsEvent<Verb>>(OnGetVerb);
    }

    private void OnGetVerb(Entity<NarsieCorruptionComponent> narsie, ref GetVerbsEvent<Verb> args)
    {
        if (!HasComp<GhostComponent>(args.User))
            return;

        var user = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("narsie-verb-become-harvester"),
            Icon = new SpriteSpecifier.Rsi(new ResPath("/Textures/Mobs/Demons/narsie.rsi"), "narsie"),
            Priority = 20,
            DoContactInteraction = false,
            Act = () => BecomeHarvester(narsie, user),
        });
    }

    private void BecomeHarvester(Entity<NarsieCorruptionComponent> narsie, EntityUid user)
    {
        if (TerminatingOrDeleted(user) || TerminatingOrDeleted(narsie))
            return;

        if (!TryComp<MindContainerComponent>(user, out var mindContainer) || mindContainer.Mind is not { } mindId)
        {
            _popup.PopupEntity(Loc.GetString("narsie-ghost-no-mind"), narsie, user);
            return;
        }

        var coords = Transform(narsie).Coordinates.Offset(new Vector2(1.2f, 0f));
        var harvester = Spawn(narsie.Comp.HarvesterProto, coords);
        _mind.TransferTo(mindId, harvester, ghostCheckOverride: true);
        _popup.PopupEntity(Loc.GetString("narsie-ghost-harvester"), harvester, harvester);

        if (!TerminatingOrDeleted(user) && HasComp<GhostComponent>(user))
            QueueDel(user);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NarsieCorruptionComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            comp.Accumulator += frameTime;
            if (comp.Accumulator < comp.Interval)
                continue;
            comp.Accumulator = 0f;

            CorruptAndGib(uid, comp, xform);
        }
    }

    private static bool IsShutterOrBlast(string? id)
    {
        if (id is null)
            return false;
        return id.Contains("Shutter", StringComparison.OrdinalIgnoreCase)
               || id.Contains("BlastDoor", StringComparison.OrdinalIgnoreCase)
               || id.Contains("Blast", StringComparison.OrdinalIgnoreCase)
                  && id.Contains("Door", StringComparison.OrdinalIgnoreCase);
    }

    private void CorruptAndGib(EntityUid narsie, NarsieCorruptionComponent comp, TransformComponent xform)
    {
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var center = _xform.GetWorldPosition(xform);
        var radius = comp.Radius;
        var r2 = radius * radius;

        var centerTile = _map.WorldToTile(gridUid, grid, center);
        var rInt = (int)Math.Ceiling(radius);
        for (var x = -rInt; x <= rInt; x++)
        {
            for (var y = -rInt; y <= rInt; y++)
            {
                if (x * x + y * y > r2)
                    continue;

                var tilePos = new Vector2i(centerTile.X + x, centerTile.Y + y);
                var tileRef = _map.GetTileRef(gridUid, grid, tilePos);
                if (tileRef.Tile.IsEmpty)
                    continue;

                try
                {
                    var def = _tileDef[tileRef.Tile.TypeId];
                    if (def.ID == comp.FloorTile || def.ID == "Space")
                        continue;
                    _map.SetTile(gridUid, grid, tilePos, new Tile(_tileDef[comp.FloorTile].TileId));
                }
                catch
                {
                    // CultFloor missing
                }
            }
        }

        var box = Box2.CenteredAround(center, new Vector2(radius * 2f, radius * 2f));
        foreach (var ent in _lookup.GetEntitiesIntersecting(xform.MapID, box))
        {
            if (ent == narsie || TerminatingOrDeleted(ent))
                continue;

            if ((_xform.GetWorldPosition(Transform(ent)) - center).LengthSquared() > r2)
                continue;

            var id = MetaData(ent).EntityPrototype?.ID;

            if (id is "MobNarsie" or "MobNarsieSpawn" or "ConstructHarvester"
                or "ConstructJuggernaut" or "ConstructArtificer" or "ConstructWraith"
                or "ConstructJuggernautHoly" or "ConstructArtificerHoly" or "ConstructWraithHoly"
                or "ShadeCult" or "WallCult" or "CultDoor" or "CultGirder")
                continue;

            // Never convert shutters / blast doors / radiation shutters
            if (IsShutterOrBlast(id))
                continue;

            if (id != null && id.StartsWith("Wall"))
            {
                var pos = Transform(ent).Coordinates;
                QueueDel(ent);
                var wall = Spawn(comp.WallProto, pos);
                if (TryComp(wall, out TransformComponent? wx))
                    _xform.AnchorEntity((wall, wx));
                continue;
            }

            // Normal airlocks / doors only (not shutters — already filtered)
            if (HasComp<FirelockComponent>(ent))
                continue;

            if (HasComp<DoorComponent>(ent) && id is not null && !id.Contains("Cult") && !id.Contains("Firelock", StringComparison.OrdinalIgnoreCase))
            {
                // Extra safety: shutter-like doors without matching id pattern
                if (id.Contains("Shutter", StringComparison.OrdinalIgnoreCase)
                    || id.Contains("Blast", StringComparison.OrdinalIgnoreCase))
                    continue;

                var pos = Transform(ent).Coordinates;
                QueueDel(ent);
                var door = Spawn(comp.DoorProto, pos);
                if (TryComp(door, out TransformComponent? dx))
                    _xform.AnchorEntity((door, dx));
                continue;
            }

            if (!HasComp<MobStateComponent>(ent) || HasComp<GhostComponent>(ent))
                continue;

            GibEntity(ent, comp);
        }
    }

    private void GibEntity(EntityUid victim, NarsieCorruptionComponent comp)
    {
        if (TerminatingOrDeleted(victim))
            return;

        var isCultist = HasComp<BloodCultistComponent>(victim);
        EntityUid? mindId = null;
        if (TryComp<MindContainerComponent>(victim, out var mindContainer) && mindContainer.Mind is { } m)
            mindId = m;

        var coords = Transform(victim).Coordinates;

        if (isCultist && mindId != null)
        {
            var harvester = Spawn(comp.HarvesterProto, coords.Offset(new Vector2(0.5f, 0f)));
            _mind.TransferTo(mindId.Value, harvester, ghostCheckOverride: true);
            _popup.PopupEntity(Loc.GetString("narsie-cultist-harvester"), harvester, harvester);
        }

        try
        {
            _body.GibBody(victim, true);
        }
        catch
        {
            QueueDel(victim);
        }
    }
}
