using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Items;
using Gravebound.Quests;

namespace Gravebound.UI;

public partial class NpcDialogUI : CanvasLayer
{
    public static NpcDialogUI? Instance { get; private set; }

    private PanelContainer _panel = null!;
    private Label _titleLabel = null!;
    private Label _greetingLabel = null!;
    private Label _goldLabel = null!;
    private VBoxContainer _questBox = null!;
    private Label _questTitle = null!;
    private Label _questDesc = null!;
    private Button _questBtn = null!;
    private HBoxContainer _shopColumns = null!;
    private VBoxContainer _buyList = null!;
    private VBoxContainer _sellList = null!;
    private Label _feedbackLabel = null!;
    private Button _closeBtn = null!;

    private HeroController? _hero;
    private string _questId = "";
    private readonly List<ItemData> _wares = new();
    private bool _hasShop;

    public bool IsOpen => _panel != null && _panel.Visible;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public override void _Ready()
    {
        Layer = 25;
        BuildUI();
        _panel.Visible = false;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsOpen && @event.IsActionPressed("ui_cancel"))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildUI()
    {
        var center = new CenterContainer { AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(center);

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(760, 480) };
        center.AddChild(_panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 18);
        margin.AddThemeConstantOverride("margin_right", 18);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        _panel.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        margin.AddChild(vbox);

        var header = new HBoxContainer();
        vbox.AddChild(header);

        _titleLabel = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _titleLabel.AddThemeFontSizeOverride("font_size", 20);
        _titleLabel.Modulate = new Color(0.95f, 0.82f, 0.45f);
        header.AddChild(_titleLabel);

        _goldLabel = new Label();
        _goldLabel.AddThemeFontSizeOverride("font_size", 16);
        _goldLabel.Modulate = new Color(1.0f, 0.88f, 0.3f);
        header.AddChild(_goldLabel);

        _greetingLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _greetingLabel.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(_greetingLabel);

        _questBox = new VBoxContainer();
        _questBox.AddThemeConstantOverride("separation", 4);
        vbox.AddChild(_questBox);

        _questTitle = new Label();
        _questTitle.AddThemeFontSizeOverride("font_size", 15);
        _questTitle.Modulate = new Color(1.0f, 0.85f, 0.3f);
        _questBox.AddChild(_questTitle);

        _questDesc = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _questDesc.AddThemeFontSizeOverride("font_size", 13);
        _questBox.AddChild(_questDesc);

        _questBtn = new Button { CustomMinimumSize = new Vector2(0, 32) };
        _questBtn.Pressed += OnQuestBtnPressed;
        _questBox.AddChild(_questBtn);

        vbox.AddChild(new HSeparator());

        _shopColumns = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _shopColumns.AddThemeConstantOverride("separation", 16);
        vbox.AddChild(_shopColumns);

        var buyCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var buyHeader = new Label { Text = "🛒 КУПИТИ" };
        buyHeader.AddThemeFontSizeOverride("font_size", 14);
        buyCol.AddChild(buyHeader);
        var buyScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        buyCol.AddChild(buyScroll);
        _buyList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        buyScroll.AddChild(_buyList);
        _shopColumns.AddChild(buyCol);

        var sellCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var sellHeader = new Label { Text = "💰 ПРОДАТИ З РЮКЗАКА" };
        sellHeader.AddThemeFontSizeOverride("font_size", 14);
        sellCol.AddChild(sellHeader);
        var sellScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        sellCol.AddChild(sellScroll);
        _sellList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        sellScroll.AddChild(_sellList);
        _shopColumns.AddChild(sellCol);

        _feedbackLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _feedbackLabel.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(_feedbackLabel);

        _closeBtn = new Button { Text = "ЗАКРИТИ [Esc]", CustomMinimumSize = new Vector2(180, 32), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _closeBtn.Pressed += Close;
        vbox.AddChild(_closeBtn);
    }

    public void Open(string npcName, string role, string greeting, List<ItemData> wares, string questId, bool hasShop)
    {
        _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        _titleLabel.Text = $"{npcName} — {role}";
        _greetingLabel.Text = greeting;
        _questId = questId;
        _hasShop = hasShop;
        _wares.Clear();
        _wares.AddRange(wares);
        _feedbackLabel.Text = "";

        RefreshUI();
        _panel.Visible = true;
    }

    public void Close()
    {
        _panel.Visible = false;
    }

    private void RefreshUI()
    {
        int gold = _hero?.Inventory?.Gold ?? 0;
        _goldLabel.Text = $"💰 {gold} Золота";

        // Quest section
        var q = !string.IsNullOrEmpty(_questId) ? QuestManager.Instance?.GetQuest(_questId) : null;
        if (q != null)
        {
            _questBox.Visible = true;
            _questTitle.Text = $"📜 {q.Title} ({q.CurrentAmount}/{q.TargetAmount})";
            if (q.IsCompleted)
            {
                _questDesc.Text = "Завдання виконано! Дякую за службу.";
                _questBtn.Text = "✔ ВИКОНАНО";
                _questBtn.Disabled = true;
            }
            else if (q.IsReadyToTurnIn)
            {
                _questDesc.Text = $"{q.Description}\nНагорода: +{q.RewardGold} Золота, +{q.RewardXp} XP";
                _questBtn.Text = "✦ ЗДАТИ ЗАВДАННЯ";
                _questBtn.Disabled = false;
            }
            else if (q.IsAccepted)
            {
                _questDesc.Text = $"{q.Description}\nПрогрес: {q.ObjectiveText} ({q.CurrentAmount}/{q.TargetAmount})";
                _questBtn.Text = "⏳ У ПРОЦЕСІ";
                _questBtn.Disabled = true;
            }
            else
            {
                _questDesc.Text = $"{q.Description}\nНагорода: +{q.RewardGold} Золота, +{q.RewardXp} XP";
                _questBtn.Text = "✦ ПРИЙНЯТИ ЗАВДАННЯ";
                _questBtn.Disabled = false;
            }
        }
        else
        {
            _questBox.Visible = false;
        }

        // Shop section
        _shopColumns.Visible = _hasShop;
        if (!_hasShop) return;

        foreach (Node c in _buyList.GetChildren()) c.QueueFree();
        foreach (var item in _wares)
        {
            int price = item.GoldValue;
            var btn = new Button
            {
                Text = $"{item.ItemName}  ({price} 💰)",
                Alignment = HorizontalAlignment.Left
            };
            btn.Pressed += () => BuyItem(item, price);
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
                var btn = new Button
                {
                    Text = $"{item.ItemName}  (+{sellPrice} 💰)",
                    Alignment = HorizontalAlignment.Left
                };
                btn.Pressed += () => SellItem(slotIdx, item, sellPrice);
                _sellList.AddChild(btn);
            }
        }
    }

    private void OnQuestBtnPressed()
    {
        var q = QuestManager.Instance?.GetQuest(_questId);
        if (q == null) return;

        if (!q.IsAccepted)
        {
            QuestManager.Instance?.AcceptQuest(_questId);
            _feedbackLabel.Text = $"Прийнято квест: {q.Title}";
        }
        else if (q.IsReadyToTurnIn)
        {
            QuestManager.Instance?.CompleteQuest(_questId, _hero);
            _feedbackLabel.Text = $"Квест виконано! +{q.RewardGold} золота, +{q.RewardXp} XP";
        }
        RefreshUI();
    }

    private void BuyItem(ItemData item, int price)
    {
        var inv = _hero?.Inventory;
        if (inv == null) return;

        if (inv.Gold < price)
        {
            _feedbackLabel.Text = "Недостатньо золота!";
            return;
        }
        if (!inv.TryAddItem(item))
        {
            _feedbackLabel.Text = "Рюкзак переповнений!";
            return;
        }
        inv.TrySpendGold(price);
        _feedbackLabel.Text = $"Куплено: {item.ItemName}";
        RefreshUI();
    }

    private void SellItem(int slotIdx, ItemData item, int sellPrice)
    {
        var inv = _hero?.Inventory;
        if (inv == null) return;

        inv.RemoveItem(slotIdx);
        inv.AddGold(sellPrice);
        _feedbackLabel.Text = $"Продано {item.ItemName} за {sellPrice} золота!";
        RefreshUI();
    }
}
