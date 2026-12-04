using System.Collections.Generic;
using Godot;
using Gravebound.Core;

namespace Gravebound.UI;

public partial class WorldMapUI : CanvasLayer
{
    public static WorldMapUI? Instance { get; private set; }

    private sealed class ZonePinInfo
    {
        public string ZoneId { get; init; } = "";
        public string Title { get; init; } = "";
        public Vector2 NormalizedPos { get; init; }
        public PanelContainer Badge { get; set; } = null!;
        public Label Label { get; set; } = null!;
    }

    private Control _modalRoot = null!;
    private PanelContainer _panel = null!;
    private TextureRect _mapRect = null!;
    private Label _statusLabel = null!;
    private Button _closeBtn = null!;
    private readonly List<ZonePinInfo> _pins = new();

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
        Layer = 26;
        BuildUI();
        _modalRoot.Visible = false;

        if (!InputMap.HasAction("toggle_map"))
        {
            InputMap.AddAction("toggle_map");
            InputMap.ActionAddEvent("toggle_map", new InputEventKey { Keycode = Key.M, PhysicalKeycode = Key.M });
            InputMap.ActionAddEvent("toggle_map", new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab });
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (GetTree().Paused)
        {
            return;
        }

        if (@event.IsActionPressed("toggle_map") || IsKeyJustPressed(@event, Key.M) || IsKeyJustPressed(@event, Key.Tab))
        {
            if (NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true)
            {
                return;
            }
            Toggle();
            GetViewport().SetInputAsHandled();
        }
        else if (IsOpen && (@event.IsActionPressed("ui_cancel") || IsKeyJustPressed(@event, Key.Escape)))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    private static bool IsKeyJustPressed(InputEvent @event, Key key)
    {
        return @event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo &&
               (keyEvent.Keycode == key || keyEvent.PhysicalKeycode == key);
    }

    private void BuildUI()
    {
        Theme? theme = ResourceLoader.Exists("res://assets/ui/themes/gravebound_theme.tres")
            ? GD.Load<Theme>("res://assets/ui/themes/gravebound_theme.tres")
            : null;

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
            Color = new Color(0.02f, 0.02f, 0.03f, 0.72f)
        };
        _modalRoot.AddChild(backdrop);

        var center = new CenterContainer
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _modalRoot.AddChild(center);

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(1140, 680) };
        center.AddChild(_panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 14);
        margin.AddThemeConstantOverride("margin_right", 14);
        margin.AddThemeConstantOverride("margin_top", 10);
        margin.AddThemeConstantOverride("margin_bottom", 10);
        _panel.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        margin.AddChild(vbox);

        var header = new HBoxContainer();
        vbox.AddChild(header);

        var title = new Label
        {
            Text = "🗺 КАРТА ВАЛҐАРДА [M / Tab]",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.Modulate = new Color(0.95f, 0.82f, 0.45f);
        header.AddChild(title);

        _statusLabel = new Label();
        _statusLabel.AddThemeFontSizeOverride("font_size", 14);
        _statusLabel.Modulate = new Color(0.84f, 0.88f, 0.94f);
        header.AddChild(_statusLabel);

        _closeBtn = new Button { Text = "✕", CustomMinimumSize = new Vector2(34, 30) };
        _closeBtn.Pressed += Close;
        header.AddChild(_closeBtn);

        var aspect = new AspectRatioContainer
        {
            Ratio = 16.0f / 9.0f,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        vbox.AddChild(aspect);

        _mapRect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (ResourceLoader.Exists("res://assets/ui/Game_map.jpg"))
        {
            _mapRect.Texture = GD.Load<Texture2D>("res://assets/ui/Game_map.jpg");
        }
        aspect.AddChild(_mapRect);

        CreatePin("ashgraves", "The Ashgraves", new Vector2(0.135f, 0.61f));
        CreatePin("hub_oakhaven", "Oakhaven Bastion", new Vector2(0.655f, 0.51f));
        CreatePin("lost_catacombs", "The Lost Catacombs", new Vector2(0.52f, 0.675f));
        CreatePin("obsidian_necropolis", "The Obsidian Necropolis", new Vector2(0.79f, 0.19f));
    }

    private void CreatePin(string zoneId, string title, Vector2 normalizedPos)
    {
        var pin = new PanelContainer
        {
            AnchorLeft = normalizedPos.X,
            AnchorRight = normalizedPos.X,
            AnchorTop = normalizedPos.Y,
            AnchorBottom = normalizedPos.Y,
            OffsetLeft = -88.0f,
            OffsetRight = 88.0f,
            OffsetTop = -20.0f,
            OffsetBottom = 20.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        var lbl = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        pin.AddChild(lbl);

        _mapRect.AddChild(pin);
        _pins.Add(new ZonePinInfo
        {
            ZoneId = zoneId,
            Title = title,
            NormalizedPos = normalizedPos,
            Badge = pin,
            Label = lbl
        });
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true)
        {
            return;
        }

        QuestJournalUI.Instance?.Close();
        var invUi = GetTree()?.Root.FindChild("InventoryUI", true, false) as InventoryUI;
        if (invUi != null && invUi.IsOpen)
        {
            invUi.SetOpen(false);
        }

        RefreshPins();
        _modalRoot.Visible = true;
    }

    public void Close()
    {
        if (_modalRoot != null)
        {
            _modalRoot.Visible = false;
        }
    }

    private void RefreshPins()
    {
        var gm = GameManager.Instance;
        string currentZone = gm?.CurrentZoneId ?? "";

        foreach (var pin in _pins)
        {
            bool isCurrent = string.Equals(currentZone, pin.ZoneId, System.StringComparison.OrdinalIgnoreCase);
            bool obeliskActive = gm?.ActivatedRegions.Contains(pin.ZoneId) == true;
            bool visited = gm?.VisitedZones.Contains(pin.ZoneId) == true;

            string prefix = isCurrent ? "★ " : (obeliskActive ? "✦ " : (visited ? "• " : ""));
            string suffix = isCurrent ? "\n[Ви тут]" : (obeliskActive ? "\n[Обеліск]" : "");
            pin.Label.Text = $"{prefix}{pin.Title}{suffix}";
            pin.Badge.Modulate = isCurrent
                ? new Color(1.0f, 0.88f, 0.35f)
                : (obeliskActive ? new Color(0.55f, 0.95f, 0.72f) : new Color(0.85f, 0.85f, 0.9f));
        }

        string currentTitle = currentZone switch
        {
            "hub_oakhaven" => "Oakhaven Bastion",
            "ashgraves" => "The Ashgraves",
            "lost_catacombs" => "The Lost Catacombs",
            "obsidian_necropolis" => "The Obsidian Necropolis",
            "test_arena" => "Training Arena",
            _ => string.IsNullOrEmpty(currentZone) ? "Valgard" : currentZone
        };
        _statusLabel.Text = $"Поточна зона: {currentTitle}  |  Уламків Чаші: {gm?.OwnedChaliceShards ?? 0}/1";
    }
}
