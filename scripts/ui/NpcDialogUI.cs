using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.Items;
using Gravebound.Quests;

namespace Gravebound.UI;

public partial class NpcDialogUI : CanvasLayer
{
    public static NpcDialogUI? Instance { get; private set; }

    private Control _modalRoot = null!;
    private PanelContainer _panel = null!;
    private TextureRect _portraitRect = null!;
    private Label _titleLabel = null!;
    private Label _greetingLabel = null!;
    private Label _goldLabel = null!;
    private VBoxContainer _questBox = null!;
    private HBoxContainer _questTabsBox = null!;
    private Label _questTitle = null!;
    private Label _questDesc = null!;
    private Button _questBtn = null!;
    private HBoxContainer _shopColumns = null!;
    private VBoxContainer _buyList = null!;
    private VBoxContainer _sellList = null!;
    private Label _feedbackLabel = null!;
    private Button _closeBtn = null!;
    private ItemTooltipUI _tooltip = null!;

    private HeroController? _hero;
    private InventoryComponent? _heroInventory;
    private readonly List<string> _questIds = new();
    private string _activeQuestId = "";
    private readonly List<ItemData> _wares = new();
    private bool _hasShop;
    private bool _questsSignalConnected;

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

        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.QuestsUpdated += OnQuestsUpdated;
            _questsSignalConnected = true;
        }
    }

    private void DisconnectSignals()
    {
        if (_questsSignalConnected && QuestManager.Instance != null && IsInstanceValid(QuestManager.Instance))
        {
            QuestManager.Instance.QuestsUpdated -= OnQuestsUpdated;
        }
        _questsSignalConnected = false;

        if (_heroInventory != null && IsInstanceValid(_heroInventory))
        {
            _heroInventory.GoldChanged -= OnGoldChanged;
            _heroInventory.InventoryUpdated -= OnInventoryUpdated;
        }
        _heroInventory = null;

        if (_questBtn != null) _questBtn.Pressed -= OnQuestBtnPressed;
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

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(860, 540) };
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

        // Header row: portrait + NPC name/role/greeting + Gold
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        vbox.AddChild(headerRow);

        var portraitFrame = new PanelContainer { CustomMinimumSize = new Vector2(88, 88) };
        headerRow.AddChild(portraitFrame);
        _portraitRect = new TextureRect
        {
            CustomMinimumSize = new Vector2(80, 80),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        portraitFrame.AddChild(_portraitRect);

        var headerInfo = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        headerInfo.AddThemeConstantOverride("separation", 4);
        headerRow.AddChild(headerInfo);

        var titleBar = new HBoxContainer();
        headerInfo.AddChild(titleBar);

        _titleLabel = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _titleLabel.AddThemeFontSizeOverride("font_size", 20);
        _titleLabel.Modulate = new Color(0.95f, 0.82f, 0.45f);
        titleBar.AddChild(_titleLabel);

        _goldLabel = new Label();
        _goldLabel.AddThemeFontSizeOverride("font_size", 16);
        _goldLabel.Modulate = new Color(1.0f, 0.88f, 0.3f);
        titleBar.AddChild(_goldLabel);

        _greetingLabel = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MaxLinesVisible = 3
        };
        _greetingLabel.AddThemeFontSizeOverride("font_size", 13);
        headerInfo.AddChild(_greetingLabel);

        // Quest section
        _questBox = new VBoxContainer();
        _questBox.AddThemeConstantOverride("separation", 5);
        vbox.AddChild(_questBox);

        _questTabsBox = new HBoxContainer();
        _questTabsBox.AddThemeConstantOverride("separation", 6);
        _questBox.AddChild(_questTabsBox);

        _questTitle = new Label();
        _questTitle.AddThemeFontSizeOverride("font_size", 15);
        _questTitle.Modulate = new Color(1.0f, 0.85f, 0.3f);
        _questBox.AddChild(_questTitle);

        _questDesc = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MaxLinesVisible = 3
        };
        _questDesc.AddThemeFontSizeOverride("font_size", 13);
        _questBox.AddChild(_questDesc);

        _questBtn = new Button { CustomMinimumSize = new Vector2(0, 32) };
        _questBtn.Pressed += OnQuestBtnPressed;
        _questBox.AddChild(_questBtn);

        vbox.AddChild(new HSeparator());

        // Shop columns
        _shopColumns = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _shopColumns.AddThemeConstantOverride("separation", 16);
        vbox.AddChild(_shopColumns);

        var buyCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var buyHeader = new Label { Text = "🛒 КУПИТИ (ЛКМ або ПКМ)" };
        buyHeader.AddThemeFontSizeOverride("font_size", 14);
        buyHeader.Modulate = new Color(0.88f, 0.78f, 0.52f);
        buyCol.AddChild(buyHeader);
        var buyScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        buyCol.AddChild(buyScroll);
        _buyList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _buyList.AddThemeConstantOverride("separation", 4);
        buyScroll.AddChild(_buyList);
        _shopColumns.AddChild(buyCol);

        var sellCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var sellHeader = new Label { Text = "💰 ПРОДАТИ З РЮКЗАКА (ЛКМ або ПКМ)" };
        sellHeader.AddThemeFontSizeOverride("font_size", 14);
        sellHeader.Modulate = new Color(0.88f, 0.78f, 0.52f);
        sellCol.AddChild(sellHeader);
        var sellScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        sellCol.AddChild(sellScroll);
        _sellList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _sellList.AddThemeConstantOverride("separation", 4);
        sellScroll.AddChild(_sellList);
        _shopColumns.AddChild(sellCol);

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

    public void Open(
        string npcName,
        string role,
        string greeting,
        List<ItemData> wares,
        string questId,
        bool hasShop,
        Texture2D? portrait = null)
    {
        var ids = new List<string>();
        if (!string.IsNullOrWhiteSpace(questId))
        {
            ids.Add(questId);
        }
        Open(npcName, role, greeting, wares, ids, hasShop, portrait);
    }

    public void Open(
        string npcName,
        string role,
        string greeting,
        List<ItemData> wares,
        IReadOnlyList<string> questIds,
        bool hasShop,
        Texture2D? portrait = null)
    {
        if (_heroInventory != null && IsInstanceValid(_heroInventory))
        {
            _heroInventory.GoldChanged -= OnGoldChanged;
            _heroInventory.InventoryUpdated -= OnInventoryUpdated;
        }

        _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        _heroInventory = _hero?.Inventory;
        if (_heroInventory != null)
        {
            _heroInventory.GoldChanged += OnGoldChanged;
            _heroInventory.InventoryUpdated += OnInventoryUpdated;
        }

        _titleLabel.Text = $"{npcName} — {role}";
        _greetingLabel.Text = greeting;
        _portraitRect.Texture = portrait;
        _portraitRect.GetParent<Control>().Visible = portrait != null;

        _questIds.Clear();
        foreach (string qid in questIds)
        {
            if (!string.IsNullOrWhiteSpace(qid))
            {
                _questIds.Add(qid);
            }
        }

        var primary = QuestManager.Instance?.GetPrimaryQuestForNpc(_questIds);
        _activeQuestId = primary?.Id ?? (_questIds.Count > 0 ? _questIds[0] : "");

        _hasShop = hasShop;
        _wares.Clear();
        _wares.AddRange(wares);
        _feedbackLabel.Text = "";
        _tooltip?.HideTooltip();

        QuestJournalUI.Instance?.Close();
        WorldMapUI.Instance?.Close();
        StashUI.Instance?.Close();
        var invUi = GetTree()?.Root.FindChild("InventoryUI", true, false) as InventoryUI;
        if (invUi != null && invUi.IsOpen)
        {
            invUi.SetOpen(false);
        }

        QuestManager.Instance?.SyncRetroactiveProgress(_hero);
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

    private void OnQuestsUpdated()
    {
        if (IsOpen)
        {
            RefreshUI();
        }
    }

    private void OnGoldChanged(int newGold)
    {
        if (IsOpen)
        {
            _goldLabel.Text = $"💰 {newGold} Золота";
        }
    }

    private void OnInventoryUpdated()
    {
        if (IsOpen)
        {
            RefreshUI();
        }
    }

    private void RefreshUI()
    {
        int gold = _hero?.Inventory?.Gold ?? 0;
        _goldLabel.Text = $"💰 {gold} Золота";

        RefreshQuestSection();
        RefreshShopSection();
    }

    private void RefreshQuestSection()
    {
        foreach (Node c in _questTabsBox.GetChildren()) c.QueueFree();

        var qm = QuestManager.Instance;
        if (qm == null || _questIds.Count == 0)
        {
            _questBox.Visible = false;
            return;
        }

        var visibleQuests = new List<QuestEntry>();
        foreach (string id in _questIds)
        {
            var entry = qm.GetQuest(id);
            if (entry != null && (entry.IsUnlocked || entry.IsAccepted || entry.IsCompleted))
            {
                visibleQuests.Add(entry);
            }
        }

        if (visibleQuests.Count == 0)
        {
            _questBox.Visible = false;
            return;
        }

        _questBox.Visible = true;

        QuestEntry? selected = visibleQuests.Find(x => x.Id == _activeQuestId);
        if (selected == null)
        {
            selected = qm.GetPrimaryQuestForNpc(_questIds) ?? visibleQuests[0];
            _activeQuestId = selected.Id;
        }

        _questTabsBox.Visible = visibleQuests.Count > 1;
        if (visibleQuests.Count > 1)
        {
            foreach (var vq in visibleQuests)
            {
                string tag = vq.IsCompleted ? "✔" : (vq.IsReadyToTurnIn ? "[?]" : (vq.IsAccepted ? "⏳" : "[!]"));
                var tabBtn = new Button
                {
                    Text = $"{tag} {vq.Title}",
                    Disabled = vq.Id == _activeQuestId
                };
                string capturedId = vq.Id;
                tabBtn.Pressed += () =>
                {
                    _activeQuestId = capturedId;
                    RefreshQuestSection();
                };
                _questTabsBox.AddChild(tabBtn);
            }
        }

        string rewardText = FormatRewardText(selected);
        _questTitle.Text = $"📜 {selected.Title} ({selected.CurrentAmount}/{selected.TargetAmount})";

        if (selected.IsCompleted)
        {
            _questDesc.Text = "Завдання виконано! Дякую за службу.";
            _questBtn.Text = "✔ ВИКОНАНО";
            _questBtn.Disabled = true;
        }
        else if (selected.IsReadyToTurnIn)
        {
            _questDesc.Text = $"{selected.Description}\nНагорода: {rewardText}";
            _questBtn.Text = "✦ ЗДАТИ ЗАВДАННЯ";
            _questBtn.Disabled = false;
        }
        else if (selected.IsAccepted)
        {
            _questDesc.Text = $"{selected.Description}\nЦілі: {selected.ObjectiveText}";
            _questBtn.Text = "⏳ У ПРОЦЕСІ";
            _questBtn.Disabled = true;
        }
        else
        {
            _questDesc.Text = $"{selected.Description}\nНагорода: {rewardText}";
            _questBtn.Text = "✦ ПРИЙНЯТИ ЗАВДАННЯ";
            _questBtn.Disabled = false;
        }
    }

    private static string FormatRewardText(QuestEntry q)
    {
        var parts = new List<string>();
        if (q.RewardGold > 0) parts.Add($"+{q.RewardGold} Золота");
        if (q.RewardXp > 0) parts.Add($"+{q.RewardXp} XP");
        if (!string.IsNullOrEmpty(q.RewardItemId))
        {
            var item = GameManager.Instance?.ResolveItemById(q.RewardItemId);
            string itemName = item?.ItemName ?? q.RewardItemId;
            parts.Add(q.RewardItemCount > 1 ? $"{q.RewardItemCount}x {itemName}" : itemName);
        }
        return parts.Count > 0 ? string.Join(", ", parts) : "Фінал";
    }

    private void RefreshShopSection()
    {
        _shopColumns.Visible = _hasShop;
        if (!_hasShop) return;

        foreach (Node c in _buyList.GetChildren()) c.QueueFree();
        foreach (var item in _wares)
        {
            int price = item.GoldValue;
            var btn = CreateTradeRowButton(item, $"{item.ItemName}  ({price} 💰)", disabled: false);
            btn.Pressed += () => BuyItem(item, price);
            btn.GuiInput += (ev) =>
            {
                if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Right)
                {
                    BuyItem(item, price);
                }
            };
            _buyList.AddChild(btn);
        }

        foreach (Node c in _sellList.GetChildren()) c.QueueFree();
        var inv = _hero?.Inventory;
        if (inv != null)
        {
            for (int i = 0; i < inv.Capacity; i++)
            {
                var item = inv.GetItem(i);
                if (item == null) continue;
                int slotIdx = i;
                int sellPrice = Mathf.Max(1, item.GoldValue / 2);
                bool blocked = item.IsQuestItem;
                string rowText = blocked
                    ? $"{item.ItemName}  (Квестовий предмет)"
                    : $"{item.ItemName}  (+{sellPrice} 💰)";

                var btn = CreateTradeRowButton(item, rowText, disabled: blocked);
                if (!blocked)
                {
                    btn.Pressed += () => SellItem(slotIdx, item, sellPrice);
                    btn.GuiInput += (ev) =>
                    {
                        if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Right)
                        {
                            SellItem(slotIdx, item, sellPrice);
                        }
                    };
                }
                _sellList.AddChild(btn);
            }
        }
    }

    private Button CreateTradeRowButton(ItemData item, string text, bool disabled)
    {
        var btn = new Button
        {
            Text = text,
            Icon = item.Icon,
            ExpandIcon = true,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, 36),
            Disabled = disabled
        };
        btn.AddThemeConstantOverride("icon_max_width", 26);
        btn.AddThemeColorOverride("font_color", item.Rarity.GetColor());
        btn.AddThemeColorOverride("font_hover_color", item.Rarity.GetColor().Lerp(Colors.White, 0.25f));

        btn.MouseEntered += () =>
        {
            if (_tooltip != null && IsInstanceValid(btn))
            {
                _tooltip.ShowItem(item, btn.GetGlobalRect(), false);
            }
        };
        btn.MouseExited += () =>
        {
            _tooltip?.HideTooltip();
        };

        return btn;
    }

    private void OnQuestBtnPressed()
    {
        var q = QuestManager.Instance?.GetQuest(_activeQuestId);
        if (q == null) return;

        if (!q.IsAccepted)
        {
            if (QuestManager.Instance?.AcceptQuest(_activeQuestId) == true)
            {
                _feedbackLabel.Text = $"Прийнято квест: {q.Title}";
            }
        }
        else if (q.IsReadyToTurnIn)
        {
            if (QuestManager.Instance?.CompleteQuest(_activeQuestId, _hero) == true)
            {
                _feedbackLabel.Text = $"Квест виконано! {FormatRewardText(q)}";
            }
            else
            {
                _feedbackLabel.Text = "Не вистачає квестових предметів у рюкзаку!";
            }
        }
        RefreshUI();
    }

    public bool BuyItem(ItemData item, int price)
    {
        var inv = _hero?.Inventory;
        if (inv == null) return false;

        if (inv.Gold < price)
        {
            _feedbackLabel.Text = "Недостатньо золота!";
            return false;
        }
        if (!inv.TryAddItem(item))
        {
            _feedbackLabel.Text = "Рюкзак переповнений!";
            return false;
        }
        inv.TrySpendGold(price);
        _tooltip?.HideTooltip();
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        _feedbackLabel.Text = $"Куплено: {item.ItemName}";
        RefreshUI();
        return true;
    }

    public bool SellItem(int slotIdx, ItemData item, int sellPrice)
    {
        var inv = _hero?.Inventory;
        if (inv == null || item.IsQuestItem) return false;

        if (inv.GetItem(slotIdx) != item) return false;

        inv.RemoveItem(slotIdx);
        inv.AddGold(sellPrice);
        _tooltip?.HideTooltip();
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        _feedbackLabel.Text = $"Продано {item.ItemName} за {sellPrice} золота!";
        RefreshUI();
        return true;
    }
}
