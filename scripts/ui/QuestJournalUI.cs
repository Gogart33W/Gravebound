using Godot;
using Gravebound.Actors;
using Gravebound.Quests;

namespace Gravebound.UI;

public partial class QuestJournalUI : CanvasLayer
{
    public static QuestJournalUI? Instance { get; private set; }

    private Control _modalRoot = null!;
    private PanelContainer _panel = null!;
    private Button _questsTabBtn = null!;
    private Button _loreTabBtn = null!;
    private VBoxContainer _listBox = null!;
    private Button _closeBtn = null!;

    private bool _showingLoreTab;
    private bool _questsSignalConnected;

    public bool IsOpen => _modalRoot != null && _modalRoot.Visible;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _ExitTree()
    {
        if (_questsSignalConnected && QuestManager.Instance != null && IsInstanceValid(QuestManager.Instance))
        {
            QuestManager.Instance.QuestsUpdated -= Refresh;
        }
        _questsSignalConnected = false;

        if (_closeBtn != null) _closeBtn.Pressed -= Close;

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public override void _Ready()
    {
        Layer = 24;
        BuildUI();
        _modalRoot.Visible = false;

        if (!InputMap.HasAction("toggle_quest_log"))
        {
            InputMap.AddAction("toggle_quest_log");
            InputMap.ActionAddEvent("toggle_quest_log", new InputEventKey { Keycode = Key.L, PhysicalKeycode = Key.L });
        }

        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.QuestsUpdated += Refresh;
            _questsSignalConnected = true;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (GetTree().Paused)
        {
            return;
        }

        if (@event.IsActionPressed("toggle_quest_log") || IsKeyJustPressed(@event, Key.L))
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

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(640, 440) };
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
        header.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(header);

        var title = new Label
        {
            Text = "📜 ЖУРНАЛ ОРДЕНУ [L]",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.Modulate = new Color(0.95f, 0.82f, 0.45f);
        header.AddChild(title);

        _questsTabBtn = new Button { Text = "Завдання", CustomMinimumSize = new Vector2(110, 30) };
        _questsTabBtn.Pressed += () => SelectTab(loreTab: false);
        header.AddChild(_questsTabBtn);

        _loreTabBtn = new Button { Text = "Лор", CustomMinimumSize = new Vector2(110, 30) };
        _loreTabBtn.Pressed += () => SelectTab(loreTab: true);
        header.AddChild(_loreTabBtn);

        vbox.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        vbox.AddChild(scroll);

        _listBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _listBox.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_listBox);

        _closeBtn = new Button
        {
            Text = "ЗАКРИТИ [L / Esc]",
            CustomMinimumSize = new Vector2(180, 32),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        _closeBtn.Pressed += Close;
        vbox.AddChild(_closeBtn);
    }

    public void SelectTab(bool loreTab)
    {
        _showingLoreTab = loreTab;
        Refresh();
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open(bool loreTab = false)
    {
        if (NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true)
        {
            return;
        }

        WorldMapUI.Instance?.Close();
        var invUi = GetTree()?.Root.FindChild("InventoryUI", true, false) as InventoryUI;
        if (invUi != null && invUi.IsOpen)
        {
            invUi.SetOpen(false);
        }

        _showingLoreTab = loreTab;
        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as HeroController;
        QuestManager.Instance?.SyncRetroactiveProgress(hero);
        _modalRoot.Visible = true;
        Refresh();
    }

    public void Close()
    {
        if (_modalRoot != null)
        {
            _modalRoot.Visible = false;
        }
    }

    public void Refresh()
    {
        if (_listBox == null) return;
        foreach (Node c in _listBox.GetChildren()) c.QueueFree();

        if (_questsTabBtn != null) _questsTabBtn.Disabled = !_showingLoreTab;
        if (_loreTabBtn != null) _loreTabBtn.Disabled = _showingLoreTab;

        var qm = QuestManager.Instance;
        if (qm == null) return;

        if (_showingLoreTab)
        {
            RefreshLoreTab(qm);
        }
        else
        {
            RefreshQuestsTab(qm);
        }
    }

    private void RefreshQuestsTab(QuestManager qm)
    {
        bool any = false;
        foreach (var q in qm.GetAllQuests())
        {
            if (!q.IsAccepted && !q.IsCompleted) continue;
            any = true;
            string badge = q.IsCompleted
                ? "✔ ВИКОНАНО"
                : (q.IsReadyToTurnIn ? "✦ ГОТОВО ДО ЗДАЧІ" : $"⏳ {q.CurrentAmount}/{q.TargetAmount}");

            var objLines = new System.Text.StringBuilder();
            foreach (var obj in q.Objectives)
            {
                string mark = obj.IsComplete ? "✔" : "•";
                objLines.Append($"\n   {mark} {obj.Description}: {obj.CurrentAmount}/{obj.TargetAmount}");
            }

            var lbl = new Label
            {
                Text = $"[{badge}] {q.Title} (від: {q.Giver}){objLines}\n   Нагорода: {q.RewardGold} Золота, {q.RewardXp} XP",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            lbl.AddThemeFontSizeOverride("font_size", 13);
            lbl.Modulate = q.IsCompleted
                ? new Color(0.55f, 0.9f, 0.6f)
                : (q.IsReadyToTurnIn ? new Color(1.0f, 0.88f, 0.45f) : Colors.White);
            _listBox.AddChild(lbl);
        }

        if (!any)
        {
            var empty = new Label
            {
                Text = "Немає активних завдань. Поговоріть з NPC в Оукхейвені (ЛКМ або [F]).",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            empty.AddThemeFontSizeOverride("font_size", 13);
            _listBox.AddChild(empty);
        }
    }

    private void RefreshLoreTab(QuestManager qm)
    {
        foreach (var lore in qm.GetAllLore())
        {
            bool unlocked = qm.IsLoreUnlocked(lore.Id);
            var entryBox = new VBoxContainer();
            entryBox.AddThemeConstantOverride("separation", 3);

            var titleLbl = new Label
            {
                Text = unlocked ? $"📖 {lore.Title}  —  {lore.Location}" : $"🔒 [Незнайдено]  —  {lore.Location}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            titleLbl.AddThemeFontSizeOverride("font_size", 14);
            titleLbl.Modulate = unlocked ? new Color(0.95f, 0.82f, 0.45f) : new Color(0.55f, 0.55f, 0.6f);
            entryBox.AddChild(titleLbl);

            if (unlocked)
            {
                var bodyLbl = new Label
                {
                    Text = lore.Text,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                bodyLbl.AddThemeFontSizeOverride("font_size", 12);
                entryBox.AddChild(bodyLbl);
            }

            _listBox.AddChild(entryBox);
            _listBox.AddChild(new HSeparator());
        }
    }
}
