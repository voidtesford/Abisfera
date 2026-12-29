using Robust.Shared.GameObjects;
﻿using Content.Shared.Actions.Components;
using Content.Server.Actions;
using Content.Server.DoAfter;
using Content.Server.Emp;
using Content.Server.Hands.Systems;
using Content.Server.Popups;
using Content.Shared.Actions;
using Content.Shared.Actions.Events;
using Content.Shared.Clothing.Components;
using Content.Shared.DoAfter;
using Content.Shared.Inventory;
using Content.Shared.Mindshield.Components;
using Content.Shared.Popups;
using Content.Shared._White.RadialSelector;
using Content.Shared.StatusEffect;
using Content.Shared.Verbs;
using Content.Shared._Abisfera.BloodCult.Spells;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Abisfera.BloodCult.Spells;

public sealed class BloodCultSpellsSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;

    [Dependency] private readonly ActionsSystem _actions = default!;
    [Dependency] private readonly DoAfterSystem _doAfter = default!;
    [Dependency] private readonly EmpSystem _empSystem = default!;
    [Dependency] private readonly HandsSystem _hands = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly TransformSystem _transform = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly StatusEffectsSystem _statusEffects = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BaseCultSpellComponent, ComponentStartup>(OnSpellStartup);
        SubscribeLocalEvent<BaseCultSpellComponent, EntityTargetActionEvent>(OnCultTargetEvent);

        SubscribeLocalEvent<BloodCultSpellsHolderComponent, ComponentStartup>(OnComponentStartup);
        SubscribeLocalEvent<BloodCultSpellsHolderComponent, GetVerbsEvent<ExamineVerb>>(OnGetVerbs);
        SubscribeLocalEvent<BloodCultSpellsHolderComponent, RadialSelectorSelectedMessage>(OnSpellSelected);
        SubscribeLocalEvent<BloodCultSpellsHolderComponent, CreateSpeellDoAfterEvent>(OnSpellCreated);

        SubscribeLocalEvent<BloodCultEmpEvent>(OnEmp);
        SubscribeLocalEvent<SummonEquipmentEvent>(OnSummonEquipment);
    }

    #region BaseHandlers

    private void OnSpellStartup(Entity<BaseCultSpellComponent> action, ref ComponentStartup args)
    {
        if (TryComp<ActionComponent>(action.Owner, out var actionComp) && actionComp.UseDelay is not null)
            _actions.StartUseDelay((action.Owner, actionComp));
    }

    private void OnCultTargetEvent(Entity<BaseCultSpellComponent> spell, ref EntityTargetActionEvent args)
    {
        if (_statusEffects.HasStatusEffect(args.Performer, "Muted"))
        {
            args.Handled = true;
            return;
        }

        if (spell.Comp.BypassProtection)
            return;

        if (HasComp<MindShieldComponent>(args.Target))
            args.Handled = true;
    }

    private void OnComponentStartup(Entity<BloodCultSpellsHolderComponent> cultist, ref ComponentStartup args) =>
        cultist.Comp.MaxSpells = cultist.Comp.DefaultMaxSpells;

    private void OnGetVerbs(Entity<BloodCultSpellsHolderComponent> cultist, ref GetVerbsEvent<ExamineVerb> args)
    {
        if (args.User != args.Target)
            return;

        // Not VerbCategory.Antag — those show as broken pink antag icons in the menu.
        // Keep as regular examine verbs with dagger icon.
        var daggerIcon = new SpriteSpecifier.Rsi(new ResPath("/Textures/Objects/Weapons/Melee/cult_dagger.rsi"), "icon");
        var addVerb = new ExamineVerb
        {
            Text = Loc.GetString("blood-cult-select-spells-verb"),
            Priority = 1,
            Icon = daggerIcon,
            Act = () => SelectBloodSpells(cultist)
        };
        var removeVerb = new ExamineVerb
        {
            Text = Loc.GetString("blood-cult-remove-spells-verb"),
            Priority = 0,
            Icon = daggerIcon,
            Act = () => RemoveBloodSpells(cultist)
        };

        args.Verbs.Add(removeVerb);
        args.Verbs.Add(addVerb);
    }

    private void OnSpellSelected(Entity<BloodCultSpellsHolderComponent> cultist, ref RadialSelectorSelectedMessage args)
    {
        if (!cultist.Comp.AddSpellsMode)
        {
            if (EntityUid.TryParse(args.SelectedItem, out var actionUid))
            {
                _actions.RemoveAction(cultist.Owner, actionUid);
                cultist.Comp.SelectedSpells.Remove(actionUid);
            }

            return;
        }

        if (cultist.Comp.SelectedSpells.Count >= cultist.Comp.MaxSpells)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-spells-too-many"), cultist, cultist, PopupType.Medium);
            return;
        }

        var createSpellEvent = new CreateSpeellDoAfterEvent
        {
            ActionProtoId = args.SelectedItem
        };

        var doAfter = new DoAfterArgs(
            EntityManager,
            cultist.Owner,
            cultist.Comp.SpellCreationTime,
            createSpellEvent,
            cultist.Owner)
        {
            BreakOnMove = true
        };

        if (_doAfter.TryStartDoAfter(doAfter, out var doAfterId))
            cultist.Comp.DoAfterId = doAfterId;
    }

    private void OnSpellCreated(Entity<BloodCultSpellsHolderComponent> cultist, ref CreateSpeellDoAfterEvent args)
    {
        cultist.Comp.DoAfterId = null;
        if (args.Handled || args.Cancelled)
            return;

        var action = _actions.AddAction(cultist, args.ActionProtoId);
        if (action is { } actionUid && HasComp<ActionComponent>(actionUid))
            cultist.Comp.SelectedSpells.Add(actionUid);
        else
            _popup.PopupEntity(Loc.GetString("blood-cult-spell-failed"), cultist, cultist, PopupType.Medium);
    }

    #endregion

    #region SpellsHandlers

    private void OnEmp(BloodCultEmpEvent ev)
    {
        if (ev.Handled)
            return;

        _empSystem.EmpPulse(_transform.GetMapCoordinates(ev.Performer), ev.Range, ev.EnergyConsumption, TimeSpan.FromSeconds(ev.Duration));
        ev.Handled = true;
    }

    private void OnSummonEquipment(SummonEquipmentEvent ev)
    {
        if (ev.Handled)
            return;

        foreach (var (slot, protoId) in ev.Prototypes)
        {
            var entity = Spawn(protoId, _transform.GetMapCoordinates(ev.Performer));
            if (!_hands.TryPickupAnyHand(ev.Performer, entity) && !ev.Force)
            {
                _popup.PopupEntity(Loc.GetString("cult-magic-no-empty-hand"), ev.Performer, ev.Performer);
                _actions.SetCooldown((EntityUid?)ev.Action, TimeSpan.FromSeconds(1));
                QueueDel(entity);
                return;
            }

            if (!TryComp(entity, out ClothingComponent? _))
                continue;

            _inventory.TryUnequip(ev.Performer, slot);
            _inventory.TryEquip(ev.Performer, entity, slot, force: true);
        }

        ev.Handled = true;
    }

    #endregion

    #region Helpers

    private void EnsureRadialUi(EntityUid uid)
    {
        var uiComp = EnsureComp<UserInterfaceComponent>(uid);
        _ui.SetUi((uid, uiComp), RadialSelectorUiKey.Key, new InterfaceData("RadialSelectorMenuBUI"));
    }

    private static SpriteSpecifier SpellIcon(string state) =>
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_Abisfera/WhiteDream/BloodCult/actions.rsi"), state);

    private static SpriteSpecifier? IconForSpellProto(string protoId) => protoId switch
    {
        "ActionBloodCultStun" => SpellIcon("stun"),
        "ActionBloodCultTeleport" => SpellIcon("teleport"),
        "ActionBloodCultEmp" => SpellIcon("create_emp"),
        "ActionBloodCultShadowShackles" => SpellIcon("shackles"),
        "ActionBloodCultTwistedConstruction" => SpellIcon("transmute"),
        "ActionBloodCultSummonCombatEquipment" => SpellIcon("summon_combat_equipment"),
        "ActionBloodCultSummonRitualDagger" => SpellIcon("summon_dagger"),
        "ActionBloodCultBloodRites" => SpellIcon("blood_rites"),
        _ => SpellIcon("blood_spells"),
    };
    private void SelectBloodSpells(Entity<BloodCultSpellsHolderComponent> cultist)
    {
        if (cultist.Comp.SelectedSpells.Count >= cultist.Comp.MaxSpells)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-spells-too-many"), cultist, cultist, PopupType.Medium);
            return;
        }

        cultist.Comp.AddSpellsMode = true;

        string[] spellPool =
        [
            "ActionBloodCultStun",
            "ActionBloodCultTeleport",
            "ActionBloodCultEmp",
            "ActionBloodCultShadowShackles",
            "ActionBloodCultTwistedConstruction",
            "ActionBloodCultSummonCombatEquipment",
            "ActionBloodCultSummonRitualDagger",
            "ActionBloodCultBloodRites",
        ];

        var radialList = new List<RadialSelectorEntry>();
        foreach (var spellId in spellPool)
            radialList.Add(new RadialSelectorEntry { Prototype = spellId, Icon = IconForSpellProto(spellId) });

        EnsureRadialUi(cultist.Owner);
        var state = new RadialSelectorState(radialList, true);
        _ui.SetUiState(cultist.Owner, RadialSelectorUiKey.Key, state);
        _ui.OpenUi(cultist.Owner, RadialSelectorUiKey.Key, cultist.Owner);
    }

    private void RemoveBloodSpells(Entity<BloodCultSpellsHolderComponent> cultist)
    {
        // Clean dead/invalid action refs
        cultist.Comp.SelectedSpells.RemoveAll(uid => TerminatingOrDeleted(uid) || !HasComp<ActionComponent>(uid));

        if (cultist.Comp.SelectedSpells.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-no-spells"), cultist, cultist, PopupType.Medium);
            return;
        }

        cultist.Comp.AddSpellsMode = false;

        var radialList = new List<RadialSelectorEntry>();
        foreach (var spell in cultist.Comp.SelectedSpells)
        {
            var protoId = MetaData(spell).EntityPrototype?.ID ?? spell.ToString();
            radialList.Add(new RadialSelectorEntry
            {
                // For remove mode SelectedItem must be EntityUid string
                Prototype = spell.ToString(),
                Icon = GetActionIcon(spell) ?? SpellIcon("blood_spells") ?? new SpriteSpecifier.Rsi(
                    new ResPath("/Textures/_Abisfera/WhiteDream/BloodCult/actions.rsi"), "stun"),
            });
        }

        EnsureRadialUi(cultist.Owner);
        var state = new RadialSelectorState(radialList, true);
        _ui.SetUiState(cultist.Owner, RadialSelectorUiKey.Key, state);
        _ui.OpenUi(cultist.Owner, RadialSelectorUiKey.Key, cultist.Owner);
    }

    private SpriteSpecifier? GetActionIcon(EntityUid actionUid)
    {
        if (TryComp<ActionComponent>(actionUid, out var action))
            return action.Icon;

        return null;
    }

    #endregion
}

