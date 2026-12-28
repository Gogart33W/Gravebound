using Godot;
using Gravebound.Actors;
using Gravebound.Combat;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class InventoryUI : CanvasLayer
{
    [Export] public PackedScene? SlotScene { get; set; }

    public static bool IsAnyModalOpen { get; private set; }

    private static readonly Color PositiveFeedbackColor = new(0.451f, 0.922f, 0.549f, 1.0f);
    private static readonly Color WarningFeedbackColor = new(0.949f, 0.420f, 0.361f, 1.0f);
    private static readonly Color MutedGearColor = new(0.62f, 0.62f, 0.67f, 1.0f);

    private Control _rootControl = null!;
    private Control _windowPanel = null!;
    private GridContainer _inventoryGrid = null!;

    // Equipment Slots
    private ItemSlotUI _slotHelmet = null!;
    private ItemSlotUI _slotBodyArmor = null!;
    private ItemSlotUI _slotGloves = null!;
    private ItemSlotUI _slotBoots = null!;
    private ItemSlotUI _slotMainHand = null!;
    private ItemSlotUI _slotOffHand = null!;
    private ItemSlotUI _slotAmulet = null!;
    private ItemSlotUI _slotRing1 = null!;
    private ItemSlotUI? _slotRing2;

    // Stats & Feedback Labels
    private Label _statHealth = null!;
    private Label _statMana = null!;
    private Label _statDamage = null!;
    private Label _statArmor = null!;
    private Label _statSpeed = null!;
    private Label _bonusAttackLabel = null!;
    private Label _bonusHealthLabel = null!;
    private Label _bonusArmorLabel = null!;
    private Label _bonusSpeedLabel = null!;
    private Label _attackRateLabel = null!;
    private Label _meleeRangeLabel = null!;
    private Label _feedbackLabel = null!;

    private Label? _resFireLabel;
    private Label? _resColdLabel;
    private Label? _resPoisonLabel;
    private ScrollContainer? _statsScroll;

    private ItemTooltipUI _tooltip = null!;
    private Button _closeButton = null!;
    private Label _capacityLabel = null!;

    private readonly Godot.Collections.Array<ItemSlotUI> _inventorySlots = new();

    private HeroController? _hero;
    private HealthComponent? _healthComp;
    private ResourceComponent? _resourceComp;
    private InventoryComponent? _inventory;
    private EquipmentComponent? _equipment;
    private StatsComponent? _stats;
    private double _feedbackTimer;

    private Label? _attrHeaderLabel;
    private Label? _strLabel;
    private Label? _dexLabel;
    private Label? _intLabel;
    private Label? _vitLabel;
    private Button? _strBtn;
    private Button? _dexBtn;
    private Button? _intBtn;
    private Button? _vitBtn;

    private void BuildAttributesSection()
    {
        var statsParent = _statHealth?.GetParent()?.GetParent();
        if (statsParent == null) return;

        _statsScroll = statsParent.GetParent<ScrollContainer>();

        var resSep = new HSeparator();
        statsParent.AddChild(resSep);

        var resHeader = new Label { Text = "RESISTANCES (MAX 75%)" };
        resHeader.AddThemeFontSizeOverride("font_size", 11);
        resHeader.AddThemeColorOverride("font_color", new Color(0.78f, 0.64f, 0.36f, 1.0f));
        statsParent.AddChild(resHeader);

        _resFireLabel = AddResistanceRow(statsParent, "Fire Resist: 0%", new Color(0.98f, 0.55f, 0.32f, 1.0f));
        _resColdLabel = AddResistanceRow(statsParent, "Cold Resist: 0%", new Color(0.48f, 0.80f, 1.0f, 1.0f));
        _resPoisonLabel = AddResistanceRow(statsParent, "Poison Resist: 0%", new Color(0.55f, 0.90f, 0.48f, 1.0f));

        var sep = new HSeparator();
        statsParent.AddChild(sep);

        _attrHeaderLabel = new Label { Text = "Level 1 | Points: 0" };
        _attrHeaderLabel.AddThemeFontSizeOverride("font_size", 14);
        statsParent.AddChild(_attrHeaderLabel);

        (_strLabel, _strBtn) = AddAttributeRow(statsParent, "Strength (STR)", "str");
        (_dexLabel, _dexBtn) = AddAttributeRow(statsParent, "Dexterity (DEX)", "dex");
        (_intLabel, _intBtn) = AddAttributeRow(statsParent, "Will (WILL)", "will");
        (_vitLabel, _vitBtn) = AddAttributeRow(statsParent, "Vitality (VIT)", "vit");
    }

    private static Label AddResistanceRow(Node parent, string initialText, Color color)
    {
        var lbl = new Label { Text = initialText };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        lbl.AddThemeColorOverride("font_color", color);
        parent.AddChild(lbl);
        return lbl;
    }

    private (Label, Button) AddAttributeRow(Node parent, string labelText, string attrKey)
    {
        var hbox = new HBoxContainer();
        var lbl = new Label
        {
            Text = $"{labelText}: 10",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        lbl.AddThemeFontSizeOverride("font_size", 13);

        var btn = new Button
        {
            Text = "+",
            CustomMinimumSize = new Vector2(28, 24),
            Disabled = true
        };
        btn.Pressed += () =>
        {
            if (_hero?.Stats != null && _hero.Stats.TrySpendAttributePoint(attrKey))
            {
                Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
                UpdateStatsDisplay();
            }
        };

        hbox.AddChild(lbl);
        hbox.AddChild(btn);
        parent.AddChild(hbox);
        return (lbl, btn);
    }

    private void UpdateAttributesSection()
    {
        var stats = _hero?.Stats;
        if (stats == null) return;

        if (_attrHeaderLabel != null)
        {
            _attrHeaderLabel.Text = $"Lv.{stats.Level} ({stats.CurrentXp}/{stats.XpToNextLevel} XP) | Points: {stats.AttributePoints}";
            _attrHeaderLabel.Modulate = stats.AttributePoints > 0 ? new Color(1.0f, 0.85f, 0.3f) : Colors.White;
        }

        bool canSpend = stats.AttributePoints > 0;
        if (_strLabel != null) _strLabel.Text = $"Strength (STR): {stats.Strength}";
        if (_dexLabel != null) _dexLabel.Text = $"Dexterity (DEX): {stats.Dexterity}";
        if (_intLabel != null) _intLabel.Text = $"Will (WILL): {stats.Will}";
        if (_vitLabel != null) _vitLabel.Text = $"Vitality (VIT): {stats.Vitality}";

        if (_strBtn != null) _strBtn.Disabled = !canSpend;
        if (_dexBtn != null) _dexBtn.Disabled = !canSpend;
        if (_intBtn != null) _intBtn.Disabled = !canSpend;
        if (_vitBtn != null) _vitBtn.Disabled = !canSpend;
    }

    public bool IsOpen => _rootControl?.Visible ?? false;

    public override void _Ready()
    {
        _rootControl = GetNode<Control>("RootControl");
        _rootControl.AddToGroup("ModalUI");

        _windowPanel = GetNode<Control>("%WindowPanel");
        _inventoryGrid = GetNode<GridContainer>("%InventoryGrid");
        _tooltip = GetNode<ItemTooltipUI>("%ItemTooltipUI");
        _closeButton = GetNode<Button>("%CloseButton");
        _capacityLabel = GetNode<Label>("%CapacityLabel");
        _feedbackLabel = GetNode<Label>("%FeedbackLabel");

        // Equipment Slots
        _slotHelmet = GetNode<ItemSlotUI>("%SlotHelmet");
        _slotBodyArmor = GetNode<ItemSlotUI>("%SlotBodyArmor");
        _slotGloves = GetNode<ItemSlotUI>("%SlotGloves");
        _slotBoots = GetNode<ItemSlotUI>("%SlotBoots");
        _slotMainHand = GetNode<ItemSlotUI>("%SlotMainHand");
        _slotOffHand = GetNode<ItemSlotUI>("%SlotOffHand");
        _slotAmulet = GetNode<ItemSlotUI>("%SlotAmulet");
        _slotRing1 = GetNodeOrNull<ItemSlotUI>("%SlotRing1") ?? GetNode<ItemSlotUI>("%SlotRing");
        _slotRing2 = GetNodeOrNull<ItemSlotUI>("%SlotRing2");

        // Stats Labels
        _statHealth = GetNode<Label>("%StatHealth");
        _statMana = GetNode<Label>("%StatMana");
        _statDamage = GetNode<Label>("%StatDamage");
        _statArmor = GetNode<Label>("%StatArmor");
        _statSpeed = GetNode<Label>("%StatSpeed");
        _bonusAttackLabel = GetNode<Label>("%BonusAttackLabel");
        _bonusHealthLabel = GetNode<Label>("%BonusHealthLabel");
        _bonusArmorLabel = GetNode<Label>("%BonusArmorLabel");
        _bonusSpeedLabel = GetNode<Label>("%BonusSpeedLabel");
        _attackRateLabel = GetNode<Label>("%AttackRateLabel");
        _meleeRangeLabel = GetNode<Label>("%MeleeRangeLabel");

        _closeButton.Pressed += OnCloseButtonPressed;

        SetupEquipmentSlot(_slotHelmet, ItemType.Helmet);
        SetupEquipmentSlot(_slotBodyArmor, ItemType.BodyArmor);
        SetupEquipmentSlot(_slotGloves, ItemType.Gloves);
        SetupEquipmentSlot(_slotBoots, ItemType.Boots);
        SetupEquipmentSlot(_slotMainHand, ItemType.MainHand);
        SetupEquipmentSlot(_slotOffHand, ItemType.OffHand);
        SetupEquipmentSlot(_slotAmulet, ItemType.Amulet);
        SetupEquipmentSlot(_slotRing1, ItemType.Ring);
        if (_slotRing2 != null)
        {
            SetupEquipmentSlot(_slotRing2, ItemType.Ring2);
        }

        BuildInventoryGrid();
        BuildAttributesSection();

        SetOpen(false);
        CallDeferred(nameof(ConnectToHero));
    }

    public override void _ExitTree()
    {
        if (_closeButton != null)
        {
            _closeButton.Pressed -= OnCloseButtonPressed;
        }

        DisconnectEquipmentSlot(_slotHelmet);
        DisconnectEquipmentSlot(_slotBodyArmor);
        DisconnectEquipmentSlot(_slotGloves);
        DisconnectEquipmentSlot(_slotBoots);
        DisconnectEquipmentSlot(_slotMainHand);
        DisconnectEquipmentSlot(_slotOffHand);
        DisconnectEquipmentSlot(_slotAmulet);
        DisconnectEquipmentSlot(_slotRing1);
        DisconnectEquipmentSlot(_slotRing2);

        DisconnectInventorySlots();
        DisconnectHeroSignals();
        IsAnyModalOpen = false;
    }

    public override void _Process(double delta)
    {
        if (_feedbackTimer > 0.0)
        {
            _feedbackTimer -= delta;
            if (_feedbackTimer <= 0.0 && _feedbackLabel != null)
            {
                _feedbackLabel.Text = string.Empty;
            }
        }
    }

    private void OnCloseButtonPressed()
    {
        SetOpen(false);
    }

    private void SetupEquipmentSlot(ItemSlotUI slot, ItemType type)
    {
        slot.IsEquipmentSlot = true;
        slot.EquipmentSlotType = type;
        slot.SlotHovered += OnSlotHovered;
        slot.SlotUnhovered += OnSlotUnhovered;
        slot.EquipSlotRightClicked += OnEquipSlotRightClicked;
    }

    private void DisconnectEquipmentSlot(ItemSlotUI? slot)
    {
        if (slot == null)
        {
            return;
        }

        slot.SlotHovered -= OnSlotHovered;
        slot.SlotUnhovered -= OnSlotUnhovered;
        slot.EquipSlotRightClicked -= OnEquipSlotRightClicked;
    }

    private void DisconnectInventorySlots()
    {
        foreach (var slot in _inventorySlots)
        {
            if (IsInstanceValid(slot))
            {
                slot.SlotHovered -= OnSlotHovered;
                slot.SlotUnhovered -= OnSlotUnhovered;
                slot.SlotRightClicked -= OnInventorySlotRightClicked;
            }
        }
    }

    private void DisconnectHeroSignals()
    {
        if (_inventory != null && IsInstanceValid(_inventory))
        {
            _inventory.InventoryUpdated -= RefreshUI;
            _inventory.GoldChanged -= OnHeroGoldChanged;
        }
        if (_equipment != null && IsInstanceValid(_equipment))
        {
            _equipment.EquipmentUpdated -= RefreshUI;
        }
        if (_healthComp != null && IsInstanceValid(_healthComp))
        {
            _healthComp.HealthChanged -= OnHeroHealthChanged;
        }
        if (_resourceComp != null && IsInstanceValid(_resourceComp))
        {
            _resourceComp.ResourceChanged -= OnHeroResourceChanged;
        }
        if (_stats != null && IsInstanceValid(_stats))
        {
            _stats.StatsChanged -= OnHeroStatsChanged;
            _stats.XpChanged -= OnHeroXpChanged;
        }
        _inventory = null;
        _equipment = null;
        _healthComp = null;
        _resourceComp = null;
        _stats = null;
    }

    private void ConnectToHero()
    {
        var heroNode = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        if (heroNode != null)
        {
            SetHero(heroNode);
        }
    }

    public void SetHero(HeroController hero)
    {
        DisconnectHeroSignals();

        _hero = hero;
        _inventory = hero.Inventory;
        _equipment = hero.Equipment;
        _healthComp = hero.HealthComp;
        _resourceComp = hero.ResourceComp;
        _stats = hero.Stats;

        if (_inventory != null)
        {
            _inventory.InventoryUpdated += RefreshUI;
            _inventory.GoldChanged += OnHeroGoldChanged;
        }
        if (_equipment != null)
        {
            _equipment.EquipmentUpdated += RefreshUI;
        }
        if (_healthComp != null)
        {
            _healthComp.HealthChanged += OnHeroHealthChanged;
        }
        if (_resourceComp != null)
        {
            _resourceComp.ResourceChanged += OnHeroResourceChanged;
        }
        if (_stats != null)
        {
            _stats.StatsChanged += OnHeroStatsChanged;
            _stats.XpChanged += OnHeroXpChanged;
        }

        BuildInventoryGrid();
        RefreshUI();
    }

    private void OnHeroGoldChanged(int newGold)
    {
        RefreshUI();
    }

    private void OnHeroStatsChanged()
    {
        UpdateStatsDisplay();
    }

    private void OnHeroXpChanged(int currentXp, int xpToNext, int level)
    {
        UpdateStatsDisplay();
    }

    private void OnHeroHealthChanged(float current, float max)
    {
        if (!IsOpen)
        {
            return;
        }

        UpdateStatsDisplay();
    }

    private void OnHeroResourceChanged(float current, float max)
    {
        if (!IsOpen)
        {
            return;
        }

        UpdateStatsDisplay();
    }

    private void BuildInventoryGrid()
    {
        DisconnectInventorySlots();

        foreach (var child in _inventoryGrid.GetChildren())
        {
            child.QueueFree();
        }
        _inventorySlots.Clear();

        SlotScene ??= Core.GameManager.GetOrLoadPinnedResource<PackedScene>("res://scenes/ui/ItemSlotUI.tscn");
        if (SlotScene == null)
        {
            return;
        }

        int capacity = _inventory?.Capacity ?? 40;
        for (int i = 0; i < capacity; i++)
        {
            var slotUI = SlotScene.Instantiate<ItemSlotUI>();
            slotUI.IsEquipmentSlot = false;
            slotUI.SlotIndex = i;
            slotUI.SlotHovered += OnSlotHovered;
            slotUI.SlotUnhovered += OnSlotUnhovered;
            slotUI.SlotRightClicked += OnInventorySlotRightClicked;

            _inventoryGrid.AddChild(slotUI);
            _inventorySlots.Add(slotUI);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (GetTree().Paused || Core.GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        if (@event.IsActionPressed("toggle_inventory") ||
            (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo &&
             (keyEvent.Keycode == Key.I || keyEvent.PhysicalKeycode == Key.I)))
        {
            if (NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true)
            {
                return;
            }
            Toggle();
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed("toggle_stats") ||
                 (@event is InputEventKey statsKey && statsKey.Pressed && !statsKey.Echo &&
                  (statsKey.Keycode == Key.C || statsKey.PhysicalKeycode == Key.C)))
        {
            if (NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true)
            {
                return;
            }
            ToggleStatsFocus();
            GetViewport().SetInputAsHandled();
        }
        else if (IsOpen && (@event.IsActionPressed("ui_cancel") ||
                  (@event is InputEventKey escKey && escKey.Pressed && !escKey.Echo &&
                   (escKey.Keycode == Key.Escape || escKey.PhysicalKeycode == Key.Escape))))
        {
            SetOpen(false);
            GetViewport().SetInputAsHandled();
        }
    }

    public void ToggleStatsFocus()
    {
        if (IsOpen)
        {
            SetOpen(false);
        }
        else
        {
            SetOpen(true);
            CallDeferred(MethodName.ScrollStatsToBottom);
        }
    }

    private void ScrollStatsToBottom()
    {
        if (_statsScroll != null && IsInstanceValid(_statsScroll))
        {
            _statsScroll.ScrollVertical = _statsScroll.GetVScrollBar()?.MaxValue is double max ? (int)max : 0;
        }
    }

    public void Toggle()
    {
        SetOpen(!IsOpen);
    }

    public void SetOpen(bool open)
    {
        if (open && (NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true))
        {
            return;
        }

        if (open)
        {
            QuestJournalUI.Instance?.Close();
            WorldMapUI.Instance?.Close();
        }

        _rootControl.Visible = open;
        IsAnyModalOpen = open;

        if (!open)
        {
            _tooltip.HideTooltip();
            if (_feedbackLabel != null)
            {
                _feedbackLabel.Text = string.Empty;
                _feedbackTimer = 0.0;
            }
        }
        else
        {
            RefreshUI();
        }
    }

    public void RefreshUI()
    {
        if (_inventory != null)
        {
            var slots = _inventory.GetSlots();
            int filledCount = 0;
            for (int i = 0; i < _inventorySlots.Count; i++)
            {
                var item = i < slots.Count ? slots[i] : null;
                _inventorySlots[i].SetItem(item);
                if (item != null)
                {
                    filledCount++;
                }
            }

            if (_capacityLabel != null)
            {
                _capacityLabel.Text = $"Gold: {_inventory.Gold}  |  Backpack: {filledCount} / {_inventory.Capacity}";
            }
        }

        if (_equipment != null)
        {
            _slotHelmet.SetItem(_equipment.GetEquipped(EquipmentSlot.Helmet));
            _slotBodyArmor.SetItem(_equipment.GetEquipped(EquipmentSlot.BodyArmor));
            _slotGloves.SetItem(_equipment.GetEquipped(EquipmentSlot.Gloves));
            _slotBoots.SetItem(_equipment.GetEquipped(EquipmentSlot.Boots));
            _slotMainHand.SetItem(_equipment.GetEquipped(EquipmentSlot.MainHand));
            _slotOffHand.SetItem(_equipment.GetEquipped(EquipmentSlot.OffHand));
            _slotAmulet.SetItem(_equipment.GetEquipped(EquipmentSlot.Amulet));
            _slotRing1.SetItem(_equipment.GetEquipped(EquipmentSlot.Ring1));
            _slotRing2?.SetItem(_equipment.GetEquipped(EquipmentSlot.Ring2));
        }

        UpdateStatsDisplay();
    }

    private void UpdateStatsDisplay()
    {
        if (_hero == null)
        {
            return;
        }

        if (_statHealth != null && _hero.HealthComp != null)
        {
            _statHealth.Text = $"Health: {Mathf.CeilToInt(_hero.HealthComp.CurrentHealth)} / {Mathf.CeilToInt(_hero.HealthComp.MaxHealth)}";
        }

        UpdateAttributesSection();

        if (_statMana != null && _hero.ResourceComp != null)
        {
            _statMana.Text = $"Mana: {Mathf.CeilToInt(_hero.ResourceComp.CurrentResource)} / {Mathf.CeilToInt(_hero.ResourceComp.MaxResource)}";
        }

        float bonusAtk = _hero.BonusAttackPower;
        if (_statDamage != null)
        {
            string atkStr = bonusAtk > 0.001f
                ? $"{_hero.AttackDamage:0} (+{bonusAtk:0})"
                : $"{_hero.AttackDamage:0}";
            _statDamage.Text = $"Attack Power: {atkStr}";
        }

        float armor = _hero.TotalArmor;
        float gearArmor = _equipment?.GetTotalStatModifier("armor") ?? 0.0f;
        float clampedArmor = Mathf.Max(0.0f, armor);
        float mitigation = clampedArmor > 0.0f ? (clampedArmor / (100.0f + clampedArmor)) * 100.0f : 0.0f;
        if (_statArmor != null)
        {
            _statArmor.Text = $"Armor: {armor:0} ({mitigation:0.#}% Mit.)";
        }

        if (_statSpeed != null)
        {
            _statSpeed.Text = $"Move Speed: {_hero.MoveSpeed:0.0} m/s";
        }

        if (_resFireLabel != null)
        {
            _resFireLabel.Text = $"Fire Resist: {_hero.FireResistance:0}%";
        }
        if (_resColdLabel != null)
        {
            _resColdLabel.Text = $"Cold Resist: {_hero.ColdResistance:0}%";
        }
        if (_resPoisonLabel != null)
        {
            _resPoisonLabel.Text = $"Poison Resist: {_hero.PoisonResistance:0}%";
        }

        float bonusHealth = _equipment?.GetTotalStatModifier("max_health") ?? 0.0f;
        float bonusSpeed = _equipment?.GetTotalStatModifier("move_speed") ?? 0.0f;

        UpdateGearBonusLabel(_bonusAttackLabel, bonusAtk, "Attack Power", "0");
        UpdateGearBonusLabel(_bonusHealthLabel, bonusHealth, "Max Health", "0");
        UpdateGearBonusLabel(_bonusArmorLabel, gearArmor, "Armor", "0");
        UpdateGearBonusLabel(_bonusSpeedLabel, bonusSpeed, "Move Speed", "0.0");

        if (_attackRateLabel != null)
        {
            float rate = _hero.AttackCooldown > 0.001f ? 1.0f / _hero.AttackCooldown : 0.0f;
            _attackRateLabel.Text = $"Attack Rate: {rate:0.00} /s";
        }

        if (_meleeRangeLabel != null)
        {
            _meleeRangeLabel.Text = $"Melee Range: {_hero.AttackRange:0.0} m";
        }
    }

    private static void UpdateGearBonusLabel(Label? label, float value, string statName, string format)
    {
        if (label == null)
        {
            return;
        }

        string sign = value >= 0.0f ? "+" : string.Empty;
        label.Text = $"{sign}{value.ToString(format)} {statName}";
        label.AddThemeColorOverride("font_color", value > 0.001f ? PositiveFeedbackColor : MutedGearColor);
    }

    private void ShowFeedback(string message, bool isWarning)
    {
        if (_feedbackLabel == null)
        {
            return;
        }

        _feedbackLabel.Text = message;
        _feedbackLabel.AddThemeColorOverride("font_color", isWarning ? WarningFeedbackColor : PositiveFeedbackColor);
        _feedbackTimer = 2.5;
    }

    private void OnInventorySlotRightClicked(int slotIndex)
    {
        if (_inventory == null || _equipment == null)
        {
            return;
        }

        var item = _inventory.GetItem(slotIndex);
        if (item == null)
        {
            return;
        }

        if (_hero?.IsDead == true || _hero?.HealthComp?.IsDead == true)
        {
            string deadMsg = item.Type == ItemType.Consumable
                ? "Cannot use items while dead."
                : "Cannot change equipment while dead.";
            ShowFeedback(deadMsg, isWarning: true);
            return;
        }

        if (item.Type == ItemType.Consumable)
        {
            if (item.IsQuestItem)
            {
                ShowFeedback("Quest items cannot be used directly.", isWarning: true);
                return;
            }

            float healAmount = 0.0f;
            bool hasHeal = item.StatModifiers != null &&
                           (item.StatModifiers.TryGetValue("heal_amount", out healAmount) ||
                            item.StatModifiers.TryGetValue("health_restore", out healAmount));

            float manaAmount = 0.0f;
            bool hasMana = item.StatModifiers != null &&
                           item.StatModifiers.TryGetValue("mana_restore", out manaAmount);

            if (hasHeal && healAmount > 0.0f)
            {
                if (_hero?.HealthComp == null)
                {
                    ShowFeedback("Cannot use healing item right now.", isWarning: true);
                    return;
                }

                if (_hero.HealthComp.CurrentHealth >= _hero.HealthComp.MaxHealth - 0.01f)
                {
                    ShowFeedback("Health is already full.", isWarning: true);
                    return;
                }

                float prevHealth = _hero.HealthComp.CurrentHealth;
                if (!_hero.HealthComp.Heal(healAmount) || _hero.HealthComp.CurrentHealth <= prevHealth)
                {
                    ShowFeedback("Health could not be restored.", isWarning: true);
                    return;
                }

                float restored = _hero.HealthComp.CurrentHealth - prevHealth;
                _inventory.RemoveItem(slotIndex);
                Core.AudioManager.Instance?.PlaySfx("sfx_potion");
                ShowFeedback($"Restored {restored:0} Health.", isWarning: false);
                GD.Print($"[InventoryUI] Consumed {item.ItemName} (+{restored:0} HP)");
                return;
            }

            if (hasMana && manaAmount > 0.0f)
            {
                if (_hero?.ResourceComp == null)
                {
                    ShowFeedback("Cannot restore mana right now.", isWarning: true);
                    return;
                }
                if (_hero.ResourceComp.CurrentResource >= _hero.ResourceComp.MaxResource - 0.01f)
                {
                    ShowFeedback("Mana is already full.", isWarning: true);
                    return;
                }

                float prevMana = _hero.ResourceComp.CurrentResource;
                _hero.ResourceComp.Restore(manaAmount);
                float restored = _hero.ResourceComp.CurrentResource - prevMana;
                _inventory.RemoveItem(slotIndex);
                Core.AudioManager.Instance?.PlaySfx("sfx_potion");
                ShowFeedback($"Restored {restored:0} Mana.", isWarning: false);
                return;
            }

            _inventory.RemoveItem(slotIndex);
            Core.AudioManager.Instance?.PlaySfx("sfx_potion");
            ShowFeedback($"Used {item.ItemName}.", isWarning: false);
            return;
        }

        // Equip item: swap with previously equipped item if any
        if (_equipment.Equip(item, out var oldEquipped))
        {
            _inventory.SetItem(slotIndex, oldEquipped);
        }
    }

    private void OnEquipSlotRightClicked(int slotType)
    {
        if (_inventory == null || _equipment == null)
        {
            return;
        }

        if (_hero?.IsDead == true || _hero?.HealthComp?.IsDead == true)
        {
            ShowFeedback("Cannot change equipment while dead.", isWarning: true);
            return;
        }

        var slot = (EquipmentSlot)slotType;
        var equippedItem = _equipment.GetEquipped(slot);
        if (equippedItem == null)
        {
            return;
        }

        if (_inventory.TryAddItem(equippedItem))
        {
            _equipment.Unequip(slot);
            Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        }
        else
        {
            ShowFeedback("Inventory is full — cannot unequip.", isWarning: true);
            GD.Print("[InventoryUI] Cannot unequip: Inventory is full!");
        }
    }

    private void OnSlotHovered(ItemData item, Rect2 slotRect, bool isEquipSlot)
    {
        _tooltip.ShowItem(item, slotRect, isEquipSlot);
    }

    private void OnSlotUnhovered()
    {
        _tooltip.HideTooltip();
    }
}
