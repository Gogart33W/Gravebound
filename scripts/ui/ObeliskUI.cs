using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Core;

namespace Gravebound.UI;

public partial class ObeliskUI : CanvasLayer
{
    public static ObeliskUI? Instance { get; private set; }

    public sealed record ObeliskDestination(
        string ObeliskId,
        string RegionId,
        string DisplayName,
        string ScenePath);

    private static readonly ObeliskDestination[] Destinations =
    {
        new("obelisk_oakhaven", "hub_oakhaven", "Oakhaven Bastion (Hub)", "res://scenes/world/ValgardOverworld.tscn"),
        new("obelisk_ashgraves", "ashgraves", "The Ashgraves", "res://scenes/world/ValgardOverworld.tscn"),
        new("obelisk_deadwood", "deadwood_forest", "Deadwood Bridge", "res://scenes/world/ValgardOverworld.tscn"),
        new("obelisk_catacombs", "lost_catacombs", "The Lost Catacombs", "res://scenes/world/LostCatacombs.tscn"),
        new("obelisk_necropolis", "obsidian_necropolis", "The Obsidian Necropolis", "res://scenes/world/ObsidianNecropolis.tscn"),
    };

    private Control _modalRoot = null!;
    private Label _anchorLabel = null!;
    private VBoxContainer _destList = null!;
    private Button _closeBtn = null!;
    private string _currentObeliskId = "";

    public bool IsOpen => _modalRoot != null && _modalRoot.Visible;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _ExitTree()
    {
        if (_closeBtn != null) _closeBtn.Pressed -= Close;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public override void _Ready()
    {
        Layer = 25;
        BuildUI();
        _modalRoot.Visible = false;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (GetTree().Paused)
        {
            return;
        }

        if (IsOpen && (@event.IsActionPressed("ui_cancel") || IsEscapeKey(@event)))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    private static bool IsEscapeKey(InputEvent @event)
    {
        return @event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo &&
               (keyEvent.Keycode == Key.Escape || keyEvent.PhysicalKeycode == Key.Escape);
    }

    private void BuildUI()
    {
        Theme? theme = Core.GameManager.GetOrLoadPinnedResource<Theme>("res://assets/ui/themes/gravebound_theme.tres");

        _modalRoot = new Control
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Stop,
            Theme = theme
        };
        _modalRoot.AddToGroup("ModalUI");
        AddChild(_modalRoot);

        var backdrop = new ColorRect
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = new Color(0.02f, 0.02f, 0.04f, 0.72f)
        };
        _modalRoot.AddChild(backdrop);

        var center = new CenterContainer
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _modalRoot.AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(560, 420) };
        center.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 20);
        margin.AddThemeConstantOverride("margin_right", 20);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_bottom", 16);
        panel.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        margin.AddChild(vbox);

        var title = new Label
        {
            Text = "✦ РУНІЧНІ ОБЕЛІСКИ ОРДЕНУ ✦",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.Modulate = new Color(0.48f, 0.88f, 1.0f);
        vbox.AddChild(title);

        _anchorLabel = new Label
        {
            Text = "Точку відродження прив'язано. Гру збережено.",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _anchorLabel.AddThemeFontSizeOverride("font_size", 12);
        _anchorLabel.Modulate = new Color(0.82f, 0.90f, 0.85f);
        vbox.AddChild(_anchorLabel);

        vbox.AddChild(new HSeparator());

        _destList = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _destList.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(_destList);

        _closeBtn = new Button
        {
            Text = "ЗАКРИТИ [Esc]",
            CustomMinimumSize = new Vector2(180, 34),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        _closeBtn.Pressed += Close;
        vbox.AddChild(_closeBtn);
    }

    public void Open(string currentObeliskId)
    {
        _currentObeliskId = currentObeliskId;

        QuestJournalUI.Instance?.Close();
        WorldMapUI.Instance?.Close();
        NpcDialogUI.Instance?.Close();
        StashUI.Instance?.Close();
        var invUi = GetTree()?.Root.FindChild("InventoryUI", true, false) as InventoryUI;
        if (invUi != null && invUi.IsOpen)
        {
            invUi.SetOpen(false);
        }

        RefreshDestinations();
        _modalRoot.Visible = true;
    }

    public void Close()
    {
        if (_modalRoot != null)
        {
            _modalRoot.Visible = false;
        }
    }

    public void RefreshDestinations()
    {
        if (_destList == null) return;
        foreach (Node c in _destList.GetChildren())
        {
            c.QueueFree();
        }

        var gm = GameManager.Instance;
        int discoveredCount = 0;

        foreach (var dest in Destinations)
        {
            bool discovered = gm?.ActivatedObelisks.Contains(dest.ObeliskId) == true;
            if (discovered) discoveredCount++;

            bool isHere = string.Equals(_currentObeliskId, dest.ObeliskId, StringComparison.OrdinalIgnoreCase);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);

            var nameLbl = new Label
            {
                Text = discovered ? $"✦ {dest.DisplayName}" : $"🔒 {dest.DisplayName}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 14);
            nameLbl.Modulate = isHere
                ? new Color(1.0f, 0.88f, 0.42f)
                : (discovered ? new Color(0.90f, 0.95f, 0.98f) : new Color(0.55f, 0.55f, 0.62f));
            row.AddChild(nameLbl);

            var travelBtn = new Button
            {
                CustomMinimumSize = new Vector2(165, 34),
                Text = isHere ? "★ Ви тут" : (discovered ? "Подорожувати" : "Не відкрито"),
                Disabled = !discovered || isHere
            };

            string targetObeliskId = dest.ObeliskId;
            travelBtn.Pressed += () => TravelTo(targetObeliskId);
            row.AddChild(travelBtn);

            _destList.AddChild(row);
        }

        int activeObelisks = 0;
        foreach (var dest in Destinations)
        {
            if (ResourceLoader.Exists(dest.ScenePath))
            {
                activeObelisks++;
            }
        }
        if (activeObelisks == 0) activeObelisks = Destinations.Length;

        _anchorLabel.Text = $"Душу прив'язано до обеліска • Відкрито: {discoveredCount}/{activeObelisks} • Прогрес збережено";
    }

    public bool TravelTo(string obeliskId)
    {
        var gm = GameManager.Instance;
        if (gm == null || !gm.ActivatedObelisks.Contains(obeliskId))
        {
            return false;
        }

        foreach (var dest in Destinations)
        {
            if (string.Equals(dest.ObeliskId, obeliskId, StringComparison.OrdinalIgnoreCase) &&
                ResourceLoader.Exists(dest.ScenePath))
            {
                AudioManager.Instance?.PlaySfx("sfx_obelisk");
                Close();
                gm.TransitionToZone(dest.ScenePath, dest.ObeliskId);
                return true;
            }
        }
        return false;
    }

    public static IReadOnlyList<ObeliskDestination> GetAllDestinations() => Destinations;
}
