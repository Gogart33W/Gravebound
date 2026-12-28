using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Core;

namespace Gravebound.UI;

public enum WorldMapHotspotState
{
    Current = 0,
    Travelable = 1,
    Locked = 2,
    Uncharted = 3
}

public sealed record WorldMapHotspotSpec(
    string ZoneId,
    string ObeliskId,
    string ScenePath,
    string Title,
    string Subtitle,
    float AnchorLeft,
    float AnchorTop,
    float AnchorRight,
    float AnchorBottom,
    bool IsTravelableRegion);

public static class WorldMapHotspotEvaluator
{
    public const float MapWidth = 7708.0f;
    public const float MapHeight = 4300.0f;
    public const float MapAspectRatio = MapWidth / MapHeight;

    public static readonly IReadOnlyList<WorldMapHotspotSpec> DefaultHotspots = new WorldMapHotspotSpec[]
    {
        new(
            ZoneId: "ashgraves",
            ObeliskId: "obelisk_ashgraves",
            ScenePath: "res://scenes/world/ValgardOverworld.tscn",
            Title: "The Ashgraves",
            Subtitle: "Ashen burial wastes where the Graveborn awaken.",
            AnchorLeft: 0.078f,
            AnchorTop: 0.572f,
            AnchorRight: 0.188f,
            AnchorBottom: 0.617f,
            IsTravelableRegion: true),
        new(
            ZoneId: "hub_oakhaven",
            ObeliskId: "obelisk_oakhaven",
            ScenePath: "res://scenes/world/ValgardOverworld.tscn",
            Title: "Oakhaven Bastion",
            Subtitle: "Last fortified refuge of the Order of the Graveborn.",
            AnchorLeft: 0.595f,
            AnchorTop: 0.635f,
            AnchorRight: 0.724f,
            AnchorBottom: 0.683f,
            IsTravelableRegion: true),
        new(
            ZoneId: "lost_catacombs",
            ObeliskId: "obelisk_catacombs",
            ScenePath: "res://scenes/world/LostCatacombs.tscn",
            Title: "The Lost Catacombs",
            Subtitle: "Subterranean crypts guarded by Horn, Keeper of Graves.",
            AnchorLeft: 0.458f,
            AnchorTop: 0.714f,
            AnchorRight: 0.592f,
            AnchorBottom: 0.760f,
            IsTravelableRegion: true),
        new(
            ZoneId: "obsidian_necropolis",
            ObeliskId: "obelisk_necropolis",
            ScenePath: "res://scenes/world/ObsidianNecropolis.tscn",
            Title: "The Obsidian Necropolis",
            Subtitle: "High citadel of Mor-Gul, sealed behind the Ember Gate.",
            AnchorLeft: 0.596f,
            AnchorTop: 0.071f,
            AnchorRight: 0.757f,
            AnchorBottom: 0.121f,
            IsTravelableRegion: true),
        new(
            ZoneId: "whispering_woods",
            ObeliskId: "",
            ScenePath: "",
            Title: "The Whispering Woods & Cragpass",
            Subtitle: "Ancient northern borderlands choked in ash-mist.",
            AnchorLeft: 0.182f,
            AnchorTop: 0.211f,
            AnchorRight: 0.387f,
            AnchorBottom: 0.258f,
            IsTravelableRegion: false),
        new(
            ZoneId: "deadwood_forest",
            ObeliskId: "obelisk_deadwood",
            ScenePath: "res://scenes/world/ValgardOverworld.tscn",
            Title: "Deadwood Forest",
            Subtitle: "Charred timberland separating the Ashgraves from Oakhaven.",
            AnchorLeft: 0.319f,
            AnchorTop: 0.635f,
            AnchorRight: 0.442f,
            AnchorBottom: 0.692f,
            IsTravelableRegion: true),
        new(
            ZoneId: "rotmire",
            ObeliskId: "",
            ScenePath: "",
            Title: "The Rotmire",
            Subtitle: "Plague-soaked eastern fens beyond the bastion walls.",
            AnchorLeft: 0.788f,
            AnchorTop: 0.876f,
            AnchorRight: 0.894f,
            AnchorBottom: 0.921f,
            IsTravelableRegion: false)
    };

    public static int GetActiveObeliskCount(Func<string, bool>? sceneExists = null)
    {
        int count = 0;
        foreach (var spec in DefaultHotspots)
        {
            if (spec.IsTravelableRegion &&
                !string.IsNullOrWhiteSpace(spec.ObeliskId) &&
                !string.IsNullOrWhiteSpace(spec.ScenePath) &&
                (sceneExists == null || sceneExists(spec.ScenePath)))
            {
                count++;
            }
        }
        return count;
    }

    public static int GetActiveShardCount(Func<string, bool>? sceneExists = null)
    {
        Func<string, bool> exists = sceneExists ?? (_ => false);
        int count = 1;
        if (exists("res://scenes/world/Act2_Cragpass.tscn"))
        {
            count++;
        }
        if (exists("res://scenes/world/Act3_Rotmire.tscn"))
        {
            count++;
        }
        return count;
    }

    public static WorldMapHotspotState EvaluateState(
        WorldMapHotspotSpec spec,
        string? currentZoneId,
        IReadOnlyCollection<string>? activatedObelisks)
    {
        if (!spec.IsTravelableRegion)
        {
            return WorldMapHotspotState.Uncharted;
        }

        string normalizedCurrentZone = SaveSerializationHelper.NormalizeZoneId(currentZoneId);
        if (!string.IsNullOrEmpty(normalizedCurrentZone) &&
            string.Equals(normalizedCurrentZone, spec.ZoneId, StringComparison.OrdinalIgnoreCase))
        {
            return WorldMapHotspotState.Current;
        }

        if (activatedObelisks != null && !string.IsNullOrEmpty(spec.ObeliskId))
        {
            foreach (string id in activatedObelisks)
            {
                if (string.Equals(id, spec.ObeliskId, StringComparison.OrdinalIgnoreCase))
                {
                    return WorldMapHotspotState.Travelable;
                }
            }
        }

        return WorldMapHotspotState.Locked;
    }

    public static bool CanFastTravel(
        WorldMapHotspotSpec spec,
        string? currentZoneId,
        IReadOnlyCollection<string>? activatedObelisks,
        Func<string, bool>? sceneExists = null)
    {
        if (EvaluateState(spec, currentZoneId, activatedObelisks) != WorldMapHotspotState.Travelable)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(spec.ScenePath))
        {
            return false;
        }

        return sceneExists == null || sceneExists(spec.ScenePath);
    }

    public static string GetStatusText(WorldMapHotspotState state, bool isVisited)
    {
        return state switch
        {
            WorldMapHotspotState.Current => "Current Region",
            WorldMapHotspotState.Travelable => "Runic Obelisk Attuned — Click to Fast Travel",
            WorldMapHotspotState.Locked => isVisited
                ? "Explored — Attune Runic Obelisk to Fast Travel"
                : "Locked — Discover and Attune Runic Obelisk",
            _ => "Uncharted Borderlands — Lore Region"
        };
    }
}

public partial class WorldMapUI : CanvasLayer
{
    public static WorldMapUI? Instance { get; private set; }

    private sealed class ZoneHotspotNode
    {
        public WorldMapHotspotSpec Spec { get; init; } = null!;
        public Button Button { get; init; } = null!;
        public ColorRect IndicatorPip { get; init; } = null!;
        public WorldMapHotspotState State { get; set; }
    }

    private Control _modalRoot = null!;
    private PanelContainer _panel = null!;
    private AspectRatioContainer _mapAspect = null!;
    private TextureRect _mapRect = null!;
    private Label _statusLabel = null!;
    private Button _closeBtn = null!;
    private PanelContainer _tooltipPanel = null!;
    private Label _tooltipTitleLabel = null!;
    private Label _tooltipStatusLabel = null!;
    private Label _tooltipSubLabel = null!;

    private FontFile? _serifBoldFont;
    private readonly List<ZoneHotspotNode> _hotspots = new();
    private StyleBoxEmpty _emptyStyle = null!;

    public bool IsOpen => _modalRoot != null && _modalRoot.Visible;
    public int HotspotCount => _hotspots.Count;
    public float MapAspectRatio => _mapAspect != null ? _mapAspect.Ratio : WorldMapHotspotEvaluator.MapAspectRatio;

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
        if (GetTree().Paused || GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        if (@event.IsActionPressed("toggle_map") || IsKeyJustPressed(@event, Key.M) || IsKeyJustPressed(@event, Key.Tab))
        {
            if (NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true || ObeliskUI.Instance?.IsOpen == true)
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
        Theme? theme = GameManager.GetOrLoadPinnedResource<Theme>("res://assets/ui/themes/gravebound_theme.tres");
        _serifBoldFont = GameManager.GetOrLoadPinnedResource<FontFile>("res://assets/ui/fonts/LiberationSerif-Bold.ttf");
        Texture2D? closeIcon = GameManager.GetOrLoadPinnedResource<Texture2D>("res://assets/ui/icons/ic_close.svg");
        Texture2D? mapTexture = GameManager.GetOrLoadPinnedResource<Texture2D>("res://assets/ui/Game_map.jpg");

        _emptyStyle = new StyleBoxEmpty();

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
            Color = new Color(0.02f, 0.02f, 0.03f, 0.76f)
        };
        _modalRoot.AddChild(backdrop);

        var center = new CenterContainer
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _modalRoot.AddChild(center);

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(1180, 690) };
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
        header.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(header);

        var title = new Label
        {
            Text = "WORLD MAP OF VALGARD  [M / Tab]",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (_serifBoldFont != null)
        {
            title.AddThemeFontOverride("font", _serifBoldFont);
        }
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", new Color(0.95f, 0.82f, 0.45f));
        header.AddChild(title);

        _statusLabel = new Label { VerticalAlignment = VerticalAlignment.Center };
        _statusLabel.AddThemeFontSizeOverride("font_size", 13);
        _statusLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.86f, 0.90f));
        header.AddChild(_statusLabel);

        _closeBtn = new Button
        {
            Text = closeIcon != null ? "" : "X",
            Icon = closeIcon,
            ExpandIcon = true,
            CustomMinimumSize = new Vector2(32, 30),
            TooltipText = "Close [Esc]",
            FocusMode = Control.FocusModeEnum.None
        };
        _closeBtn.Pressed += Close;
        header.AddChild(_closeBtn);

        _mapAspect = new AspectRatioContainer
        {
            Ratio = WorldMapHotspotEvaluator.MapAspectRatio,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        vbox.AddChild(_mapAspect);

        _mapRect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Pass,
            Texture = mapTexture
        };
        _mapAspect.AddChild(_mapRect);

        foreach (var spec in WorldMapHotspotEvaluator.DefaultHotspots)
        {
            CreateHotspot(spec);
        }

        BuildTooltip();
    }

    private void BuildTooltip()
    {
        var tooltipStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.055f, 0.078f, 0.96f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.76f, 0.60f, 0.30f, 0.95f),
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomRight = 5,
            CornerRadiusBottomLeft = 5,
            ContentMarginLeft = 12.0f,
            ContentMarginRight = 12.0f,
            ContentMarginTop = 8.0f,
            ContentMarginBottom = 8.0f
        };

        _tooltipPanel = new PanelContainer
        {
            Name = "MapTooltip",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 20,
            CustomMinimumSize = new Vector2(260, 0),
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin
        };
        _tooltipPanel.AddThemeStyleboxOverride("panel", tooltipStyle);
        _modalRoot.AddChild(_tooltipPanel);

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 3);
        _tooltipPanel.AddChild(vbox);

        _tooltipTitleLabel = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        if (_serifBoldFont != null)
        {
            _tooltipTitleLabel.AddThemeFontOverride("font", _serifBoldFont);
        }
        _tooltipTitleLabel.AddThemeFontSizeOverride("font_size", 15);
        _tooltipTitleLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.83f, 0.44f));
        vbox.AddChild(_tooltipTitleLabel);

        _tooltipStatusLabel = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _tooltipStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_tooltipStatusLabel);

        _tooltipSubLabel = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(236.0f, 0.0f)
        };
        _tooltipSubLabel.AddThemeFontSizeOverride("font_size", 11);
        _tooltipSubLabel.AddThemeColorOverride("font_color", new Color(0.76f, 0.76f, 0.80f));
        vbox.AddChild(_tooltipSubLabel);
    }

    private void CreateHotspot(WorldMapHotspotSpec spec)
    {
        var btn = new Button
        {
            Name = $"Hotspot_{spec.ZoneId}",
            Text = "",
            Flat = true,
            FocusMode = Control.FocusModeEnum.All,
            AnchorLeft = spec.AnchorLeft,
            AnchorTop = spec.AnchorTop,
            AnchorRight = spec.AnchorRight,
            AnchorBottom = spec.AnchorBottom,
            OffsetLeft = 0.0f,
            OffsetTop = 0.0f,
            OffsetRight = 0.0f,
            OffsetBottom = 0.0f
        };
        btn.AddThemeStyleboxOverride("normal", _emptyStyle);
        btn.AddThemeStyleboxOverride("disabled", _emptyStyle);

        var pip = new ColorRect
        {
            Name = "StatePip",
            AnchorLeft = 1.0f,
            AnchorRight = 1.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetLeft = -8.0f,
            OffsetRight = -2.0f,
            OffsetTop = 2.0f,
            OffsetBottom = 8.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = new Color(0.95f, 0.82f, 0.35f, 0.8f)
        };
        btn.AddChild(pip);

        var node = new ZoneHotspotNode
        {
            Spec = spec,
            Button = btn,
            IndicatorPip = pip,
            State = WorldMapHotspotState.Locked
        };

        btn.Pressed += () => OnHotspotClicked(node);
        btn.MouseEntered += () => ShowTooltipFor(node);
        btn.MouseExited += HideTooltip;
        btn.FocusEntered += () => ShowTooltipFor(node);
        btn.FocusExited += HideTooltip;

        _mapRect.AddChild(btn);
        _hotspots.Add(node);
    }

    private void OnHotspotClicked(ZoneHotspotNode node)
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        bool canTravel = WorldMapHotspotEvaluator.CanFastTravel(
            node.Spec,
            gm.CurrentZoneId,
            gm.ActivatedObelisks,
            p => ResourceLoader.Exists(p));

        if (!canTravel)
        {
            return;
        }

        AudioManager.Instance?.PlaySfx("sfx_obelisk");
        Close();
        gm.TransitionToZone(node.Spec.ScenePath, node.Spec.ObeliskId);
    }

    private void ShowTooltipFor(ZoneHotspotNode node)
    {
        if (_tooltipPanel == null) return;

        var gm = GameManager.Instance;
        bool visited = gm?.VisitedZones.Contains(node.Spec.ZoneId) == true;
        WorldMapHotspotState state = WorldMapHotspotEvaluator.EvaluateState(
            node.Spec,
            gm?.CurrentZoneId,
            gm?.ActivatedObelisks);

        _tooltipTitleLabel.Text = node.Spec.Title;
        _tooltipStatusLabel.Text = WorldMapHotspotEvaluator.GetStatusText(state, visited);
        _tooltipStatusLabel.AddThemeColorOverride("font_color", state switch
        {
            WorldMapHotspotState.Current => new Color(0.98f, 0.84f, 0.40f),
            WorldMapHotspotState.Travelable => new Color(0.45f, 0.92f, 1.0f),
            WorldMapHotspotState.Locked => new Color(0.74f, 0.72f, 0.76f),
            _ => new Color(0.68f, 0.66f, 0.72f)
        });
        _tooltipSubLabel.Text = node.Spec.Subtitle;
        _tooltipPanel.Visible = true;
        _tooltipPanel.Size = Vector2.Zero;
        _tooltipPanel.ResetSize();

        Rect2 rect = node.Button.GetGlobalRect();
        Vector2 tipSize = _tooltipPanel.GetCombinedMinimumSize();
        if (tipSize.X < 260.0f) tipSize.X = 260.0f;
        if (tipSize.Y < 68.0f) tipSize.Y = 74.0f;

        Vector2 vpSize = GetViewport().GetVisibleRect().Size;
        float x = rect.Position.X + (rect.Size.X - tipSize.X) * 0.5f;
        float y = rect.Position.Y - tipSize.Y - 8.0f;
        if (y < 12.0f)
        {
            y = rect.Position.Y + rect.Size.Y + 8.0f;
        }
        x = Mathf.Clamp(x, 12.0f, Math.Max(12.0f, vpSize.X - tipSize.X - 12.0f));
        y = Mathf.Clamp(y, 12.0f, Math.Max(12.0f, vpSize.Y - tipSize.Y - 12.0f));

        _tooltipPanel.GlobalPosition = new Vector2(x, y);
    }

    private void HideTooltip()
    {
        if (_tooltipPanel != null)
        {
            _tooltipPanel.Visible = false;
        }
    }

    private static StyleBoxFlat CreateHoverStyle(WorldMapHotspotState state)
    {
        (Color bg, Color border) = state switch
        {
            WorldMapHotspotState.Current => (
                new Color(0.95f, 0.80f, 0.32f, 0.10f),
                new Color(0.95f, 0.82f, 0.38f, 0.65f)),
            WorldMapHotspotState.Travelable => (
                new Color(0.35f, 0.85f, 0.98f, 0.11f),
                new Color(0.42f, 0.90f, 1.0f, 0.72f)),
            _ => (
                new Color(0.75f, 0.75f, 0.80f, 0.08f),
                new Color(0.62f, 0.62f, 0.68f, 0.45f))
        };

        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = border,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomRight = 4,
            CornerRadiusBottomLeft = 4
        };
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true || ObeliskUI.Instance?.IsOpen == true)
        {
            return;
        }

        QuestJournalUI.Instance?.Close();
        var invUi = GetTree()?.Root.FindChild("InventoryUI", true, false) as InventoryUI;
        if (invUi != null && invUi.IsOpen)
        {
            invUi.SetOpen(false);
        }

        HideTooltip();
        RefreshPins();
        _modalRoot.Visible = true;
    }

    public void Close()
    {
        HideTooltip();
        if (_modalRoot != null)
        {
            _modalRoot.Visible = false;
        }
    }

    public void RefreshPins()
    {
        var gm = GameManager.Instance;
        string currentZone = gm?.CurrentZoneId ?? "";

        foreach (var node in _hotspots)
        {
            WorldMapHotspotState state = WorldMapHotspotEvaluator.EvaluateState(
                node.Spec,
                currentZone,
                gm?.ActivatedObelisks);
            node.State = state;

            node.Button.Text = "";
            node.Button.Disabled = false;
            node.Button.MouseDefaultCursorShape = state == WorldMapHotspotState.Travelable
                ? Control.CursorShape.PointingHand
                : Control.CursorShape.Arrow;

            var hoverStyle = CreateHoverStyle(state);
            node.Button.AddThemeStyleboxOverride("hover", hoverStyle);
            node.Button.AddThemeStyleboxOverride("focus", hoverStyle);
            node.Button.AddThemeStyleboxOverride("pressed", hoverStyle);

            switch (state)
            {
                case WorldMapHotspotState.Current:
                    node.IndicatorPip.Visible = true;
                    node.IndicatorPip.Color = new Color(0.96f, 0.82f, 0.34f, 0.85f);
                    break;
                case WorldMapHotspotState.Travelable:
                    node.IndicatorPip.Visible = true;
                    node.IndicatorPip.Color = new Color(0.38f, 0.90f, 1.0f, 0.82f);
                    break;
                case WorldMapHotspotState.Locked:
                    node.IndicatorPip.Visible = true;
                    node.IndicatorPip.Color = new Color(0.65f, 0.65f, 0.72f, 0.22f);
                    break;
                default:
                    node.IndicatorPip.Visible = false;
                    break;
            }
        }

        string currentTitle = SaveSerializationHelper.GetZoneDisplayName(currentZone, gm?.CurrentZonePath);
        int activeObelisks = WorldMapHotspotEvaluator.GetActiveObeliskCount(p => ResourceLoader.Exists(p));
        int activeShards = WorldMapHotspotEvaluator.GetActiveShardCount(p => ResourceLoader.Exists(p));
        _statusLabel.Text = $"Region: {currentTitle}  |  Obelisks: {gm?.ActivatedObelisks.Count ?? 0}/{activeObelisks}  |  Chalice Shards: {gm?.OwnedChaliceShards ?? 0}/{activeShards}";
    }
}

