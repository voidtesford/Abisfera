using System.Linq;
using System.Numerics;
using Content.Client.Construction;
using Content.Client.UserInterface.Controls;
using Content.Shared._White.RadialSelector;
using Content.Shared.Construction.Prototypes;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

// ReSharper disable InconsistentNaming

namespace Content.Client._White.RadialSelector;

public class RadialSelectorMenuBUIBase : BoundUserInterface
{
    [Dependency] protected readonly IPrototypeManager ProtoManager = default!;
    [Dependency] protected readonly IResourceCache Resources = default!;
    [Dependency] private readonly IComponentFactory _compFactory = default!;

    protected readonly ConstructionSystem _constructionSystem;
    protected readonly SpriteSystem _spriteSystem;

    private readonly HashSet<RadialContainer> _cachedContainers = new();
    private readonly Vector2 ItemSize = Vector2.One * 64;

    public RadialSelectorMenuBUIBase(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        _constructionSystem = EntMan.System<ConstructionSystem>();
        _spriteSystem = EntMan.System<SpriteSystem>();
    }

    protected void CreateMenu(List<RadialSelectorEntry> entries, RadialMenu menu, string parentCategory = "")
    {
        var container = new RadialContainer
        {
            Name = !string.IsNullOrEmpty(parentCategory) ? parentCategory : "Main",
            InitialRadius = 48f + 24f * MathF.Log(Math.Max(entries.Count, 1)),
        };

        menu.AddChild(container);
        _cachedContainers.Add(container);

        foreach (var entry in entries)
        {
            // Never let one bad prototype kill the whole radial UI.
            try
            {
                if (entry.Category != null)
                {
                    var button = CreateButton(entry.Category.Name, _spriteSystem.Frame0(entry.Category.Icon));
                    button.TargetLayer = container;
                    CreateMenu(entry.Category.Entries, menu, entry.Category.Name);
                    container.AddChild(button);
                }
                else if (entry.Prototype != null)
                {
                    var name = GetName(entry.Prototype);
                    var icons = GetTextures(entry);
                    var button = CreateButton(name, icons.Count > 0 ? icons[0] : FallbackTexture()[0]);
                    button.OnButtonUp += _ =>
                    {
                        SendPredictedMessage(new RadialSelectorSelectedMessage(entry.Prototype));
                    };
                    container.AddChild(button);
                }
            }
            catch (Exception e)
            {
                Logger.Warning($"RadialSelector: skip entry ({entry.Prototype}): {e.Message}");
            }
        }
    }

    private string GetName(string proto)
    {
        if (ProtoManager.TryIndex(proto, out var prototype))
            return prototype.Name;

        if (ProtoManager.TryIndex(proto, out ConstructionPrototype? constructionPrototype))
            return constructionPrototype.Name ?? proto;

        return proto;
    }

    /// <summary>
    /// Icons without requiring every prototype to fully spawn (spawn breaks cult clothing etc.).
    /// </summary>
    private List<Texture> GetTextures(RadialSelectorEntry entry)
    {
        try
        {
            if (entry.Icon is not null)
                return new List<Texture> { _spriteSystem.Frame0(entry.Icon) };

            if (entry.Prototype is null)
                return FallbackTexture();

            if (!TryResolveEntityProto(entry.Prototype, out var entityProto) || entityProto is null)
                return FallbackTexture();

            // 1) Explicit Icon component — no entity spawn
            if (entityProto.TryComp(out IconComponent? iconComp, _compFactory))
                return new List<Texture> { _spriteSystem.GetIcon(iconComp) };

            // 2) Sprite data from prototype registry (no spawn)
            if (entityProto.Components.TryGetValue("Sprite", out var spriteEntry)
                && spriteEntry.Component is SpriteComponent spriteComp)
            {
                // Prefer already-resolved icon
                if (spriteComp.Icon is { } rsiLike)
                    return new List<Texture> { rsiLike.Default };

                // Load RSI from prototype sprite path field via specifier helpers
                // Sprite YAML: sprite: path/to.rsi + state: icon
                if (entityProto.TryComp(out SpriteComponent? sprite, _compFactory))
                {
                    // Attempt RSI states without dummy entity: use BaseRSI if deserializer filled it
                    if (sprite.BaseRSI is { } baseRsi)
                    {
                        if (baseRsi.TryGetState(new RSI.StateId("icon"), out var iconState))
                            return new List<Texture> { iconState.Frame0 };

                        // first state
                        foreach (var st in baseRsi)
                        {
                            return new List<Texture> { st.Frame0 };
                        }
                    }
                }
            }

            // 3) Last resort: old path (may spawn) — isolated so failures don't break the menu
            try
            {
                var textures = SpriteComponent.GetPrototypeTextures(entityProto, Resources)
                    .Select(o => o.Default)
                    .ToList();
                if (textures.Count > 0)
                    return textures;
            }
            catch (Exception e)
            {
                Logger.Debug($"RadialSelector: spawn-icon failed for {entry.Prototype}: {e.Message}");
            }
        }
        catch (Exception e)
        {
            Logger.Warning($"RadialSelector: GetTextures {entry.Prototype}: {e.Message}");
        }

        return FallbackTexture();
    }

    private bool TryResolveEntityProto(string id, out EntityPrototype? entityProto)
    {
        if (ProtoManager.TryIndex(id, out entityProto))
            return true;

        if (ProtoManager.TryIndex(id, out ConstructionPrototype? constructionProto)
            && _constructionSystem.TryGetRecipePrototype(constructionProto.ID, out var targetProtoId)
            && ProtoManager.TryIndex(targetProtoId, out entityProto))
            return true;

        entityProto = null;
        return false;
    }

    private List<Texture> FallbackTexture()
    {
        return new List<Texture> { Resources.GetFallback<TextureResource>().Texture };
    }

    private RadialMenuButton CreateButton(string name, Texture icon)
    {
        var button = new RadialMenuButton
        {
            ToolTip = Loc.GetString(name),
            StyleClasses = { "RadialMenuButton" },
            SetSize = ItemSize
        };

        var size = icon.Size;
        if (size.X <= 0 || size.Y <= 0)
            size = new Vector2i(32, 32);

        button.AddChild(new TextureRect
        {
            VerticalAlignment = Control.VAlignment.Center,
            HorizontalAlignment = Control.HAlignment.Center,
            Texture = icon,
            TextureScale = ItemSize / size
        });
        return button;
    }

    private RadialMenuButton CreateButton(string name, List<Texture> icons)
    {
        if (icons.Count == 0)
            icons = FallbackTexture();

        var button = new RadialMenuButton
        {
            ToolTip = Loc.GetString(name),
            StyleClasses = { "RadialMenuButton" },
            SetSize = ItemSize
        };

        var size = icons[0].Size;
        if (size.X <= 0 || size.Y <= 0)
            size = new Vector2i(32, 32);

        button.AddChild(new LayeredTextureRect
        {
            VerticalAlignment = Control.VAlignment.Center,
            HorizontalAlignment = Control.HAlignment.Center,
            Textures = icons,
            TextureScale = ItemSize / size
        });
        return button;
    }

    protected void ClearExistingContainers(RadialMenu menu)
    {
        foreach (var container in _cachedContainers)
            menu.RemoveChild(container);

        _cachedContainers.Clear();
    }
}
