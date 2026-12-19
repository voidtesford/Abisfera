using Content.Client.UserInterface.Controls;
using Content.Shared._White.RadialSelector;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.Input;

// ReSharper disable InconsistentNaming

namespace Content.Client._White.RadialSelector;

[UsedImplicitly]
public sealed class RadialSelectorMenuBUI : RadialSelectorMenuBUIBase
{
    [Dependency] private readonly IClyde _displayManager = default!;
    [Dependency] private readonly IInputManager _inputManager = default!;

    private readonly RadialMenu _menu = new()
    {
        HorizontalExpand = true,
        VerticalExpand = true,
        BackButtonStyleClass = "RadialMenuBackButton",
        CloseButtonStyleClass = "RadialMenuCloseButton"
    };

    private bool _openCentered;

    public RadialSelectorMenuBUI(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _menu.OnClose += Close;

        if (_openCentered)
            _menu.OpenCentered();
        else
            _menu.OpenCenteredAt(_inputManager.MouseScreenPosition.Position / _displayManager.ScreenSize);
    }

    private static readonly List<RadialSelectorEntry> FallbackEntries = new()
    {
        new() { Prototype = "CultDoor" },
        new() { Prototype = "CultGirder" },
        new() { Prototype = "CultPylon" },
        new() { Prototype = "CultFactoryAltar" },
        new() { Prototype = "CultFactoryForge" },
        new() { Prototype = "CultFactoryArchives" },
    };

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        var entries = FallbackEntries;
        if (state is RadialSelectorState radialSelectorState && radialSelectorState.Entries.Count > 0)
            entries = radialSelectorState.Entries;

        ClearExistingContainers(_menu);
        CreateMenu(entries, _menu);

        if (!_menu.IsOpen)
            _menu.OpenCenteredAt(_inputManager.MouseScreenPosition.Position / _displayManager.ScreenSize);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _menu.Dispose();
    }
}
