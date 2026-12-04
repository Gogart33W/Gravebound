using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class StashUI : CanvasLayer
{
    public static StashUI? Instance { get; private set; }

    private Control _modalRoot = null!;
    private PanelContainer _panel = null!;
    private GridContainer _stashGrid = null!;
    private GridContainer _bagGrid = null!;
    private Label _feedbackLabel = null!;
    private Button _closeBtn = null!;
    private ItemTooltipUI _tooltip = null!;

    private readonly List<ItemSlotUI> _stashSlots = new();
    private readonly List<ItemSlotUI> _bagSlots = new();
    private HeroController? _hero;
    private InventoryComponent? _heroInv;
    private bool _gmConnected;

    public bool IsOpen => _modalRoot != null && _modalRoot.Visible;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _ExitTree()
    {
        DisconnectSignals();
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

        if (GameManager.Instance != null)
        {
            GameManager.Instance.StashUpdated += RefreshUI;
            _gmConnected = true;
        }
    }

    private void DisconnectSignals()
    {
        if (_gmConnected && GameManager.Instance != null && IsInstanceValid(GameManager.Instance))
        {
            GameManager.Instance.StashUpdated -= RefreshUI;
        }
        _gmConnected = false;

        if (_heroInv != null && IsInstanceValid(_heroInv))
        {
            _heroInv.InventoryUpdated -= RefreshUI;
        }
        _heroInv = null;

        foreach (var s in _stashSlots)
        {
            if (IsInstanceValid(s))
            {
                s.SlotHovered -= OnSlotHovered;
                s.SlotUnhovered -= OnSlotUnhovered;
            }
        }
        foreach (var s in _bagSlots)
        {
            if (IsInstanceValid(s))
            {
                s.SlotHovered -= OnSlotHovered;
                s.SlotUnhovered -= OnSlotUnhovered;
            }
        }

        if (_closeBtn != null) _closeBtn.Pressed -= Close;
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
            Color = new Color(0.02f, 0.02f, 0.03f, 0.65f)
        };
        _modalRoot.AddChild(backdrop);

        var center = new CenterContainer
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _modalRoot.AddChild(center);

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(960, 480) };
        center.AddChild(_panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        _panel.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        margin.AddChild(vbox);

        var title = new Label { Text = "📦 СХРОН ОРДЕНУ (STASH)  •  ЛКМ або ПКМ для перенесення" };
        title.AddThemeFontSizeOverride("font_size", 18);
        title.Modulate = new Color(0.95f, 0.82f, 0.45f);
        vbox.AddChild(title);

        vbox.AddChild(new HSeparator());

        var split = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 16);
        vbox.AddChild(split);

        var stashCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        stashCol.AddChild(new Label { Text = "СХРОН (40 слотів)" });
        var stashScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        stashCol.AddChild(stashScroll);
        _stashGrid = new GridContainer { Columns = 8 };
        _stashGrid.AddThemeConstantOverride("h_separation", 4);
        _stashGrid.AddThemeConstantOverride("v_separation", 4);
        stashScroll.AddChild(_stashGrid);
        split.AddChild(stashCol);

        split.AddChild(new VSeparator());

        var bagCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        bagCol.AddChild(new Label { Text = "РЮКЗАК ГЕРОЯ (40 слотів)" });
        var bagScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        bagCol.AddChild(bagScroll);
        _bagGrid = new GridContainer { Columns = 8 };
        _bagGrid.AddThemeConstantOverride("h_separation", 4);
        _bagGrid.AddThemeConstantOverride("v_separation", 4);
        bagScroll.AddChild(_bagGrid);
        split.AddChild(bagCol);

        var slotScene = ResourceLoader.Exists("res://scenes/ui/ItemSlotUI.tscn")
            ? GD.Load<PackedScene>("res://scenes/ui/ItemSlotUI.tscn")
            : null;

        if (slotScene != null)
        {
            for (int i = 0; i < GameManager.StashCapacity; i++)
            {
                int idx = i;
                var slot = slotScene.Instantiate<ItemSlotUI>();
                slot.SlotIndex = i;
                slot.SlotHovered += OnSlotHovered;
                slot.SlotUnhovered += OnSlotUnhovered;
                slot.GuiInput += (ev) =>
                {
                    if (ev is InputEventMouseButton mb && mb.Pressed &&
                        (mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Right))
                    {
                        WithdrawSlot(idx);
                    }
                };
                _stashGrid.AddChild(slot);
                _stashSlots.Add(slot);
            }

            for (int i = 0; i < GameManager.InventoryCapacity; i++)
            {
                int idx = i;
                var slot = slotScene.Instantiate<ItemSlotUI>();
                slot.SlotIndex = i;
                slot.SlotHovered += OnSlotHovered;
                slot.SlotUnhovered += OnSlotUnhovered;
                slot.GuiInput += (ev) =>
                {
                    if (ev is InputEventMouseButton mb && mb.Pressed &&
                        (mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Right))
                    {
                        DepositSlot(idx);
                    }
                };
                _bagGrid.AddChild(slot);
                _bagSlots.Add(slot);
            }
        }

        _feedbackLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _feedbackLabel.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(_feedbackLabel);

        _closeBtn = new Button
        {
            Text = "ЗАКРИТИ [Esc]",
            CustomMinimumSize = new Vector2(180, 32),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        _closeBtn.Pressed += Close;
        vbox.AddChild(_closeBtn);

        if (ResourceLoader.Exists("res://scenes/ui/ItemTooltipUI.tscn"))
        {
            var tooltipScene = GD.Load<PackedScene>("res://scenes/ui/ItemTooltipUI.tscn");
            _tooltip = tooltipScene.Instantiate<ItemTooltipUI>();
        }
        else
        {
            _tooltip = new ItemTooltipUI();
        }
        _modalRoot.AddChild(_tooltip);
        _tooltip.Visible = false;
    }

    public void Open(HeroController? hero = null)
    {
        if (_heroInv != null && IsInstanceValid(_heroInv))
        {
            _heroInv.InventoryUpdated -= RefreshUI;
        }

        _hero = hero ?? (GetTree()?.GetFirstNodeInGroup("Hero") as HeroController);
        _heroInv = _hero?.Inventory;
        if (_heroInv != null)
        {
            _heroInv.InventoryUpdated += RefreshUI;
        }

        QuestJournalUI.Instance?.Close();
        WorldMapUI.Instance?.Close();
        NpcDialogUI.Instance?.Close();
        var invUi = GetTree()?.Root.FindChild("InventoryUI", true, false) as InventoryUI;
        if (invUi != null && invUi.IsOpen)
        {
            invUi.SetOpen(false);
        }

        _feedbackLabel.Text = "";
        _tooltip?.HideTooltip();
        RefreshUI();
        _modalRoot.Visible = true;
    }

    public void Close()
    {
        _tooltip?.HideTooltip();
        if (_modalRoot != null)
        {
            _modalRoot.Visible = false;
        }
    }

    public bool DepositSlot(int invSlot)
    {
        var gm = GameManager.Instance;
        if (gm == null || _hero == null) return false;
        if (gm.DepositFromHero(_hero, invSlot))
        {
            _feedbackLabel.Text = "Предмет перенесено до Схрону.";
            RefreshUI();
            return true;
        }
        _feedbackLabel.Text = "Схрон заповнений або слот порожній!";
        return false;
    }

    public bool WithdrawSlot(int stashSlot)
    {
        var gm = GameManager.Instance;
        if (gm == null || _hero == null) return false;
        if (gm.WithdrawToHero(_hero, stashSlot))
        {
            _feedbackLabel.Text = "Предмет забрано до рюкзака.";
            RefreshUI();
            return true;
        }
        _feedbackLabel.Text = "Рюкзак заповнений або слот порожній!";
        return false;
    }

    public void RefreshUI()
    {
        var gm = GameManager.Instance;
        for (int i = 0; i < _stashSlots.Count; i++)
        {
            _stashSlots[i].SetItem(gm?.GetStashItem(i));
        }

        for (int i = 0; i < _bagSlots.Count; i++)
        {
            var item = (_heroInv != null && i < _heroInv.Capacity) ? _heroInv.GetItem(i) : null;
            _bagSlots[i].SetItem(item);
        }
    }

    private void OnSlotHovered(ItemData item, Rect2 slotRect, bool isEquipSlot)
    {
        _tooltip?.ShowItem(item, slotRect, isEquipSlot);
    }

    private void OnSlotUnhovered()
    {
        _tooltip?.HideTooltip();
    }
}
