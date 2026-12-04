using Godot;
using Gravebound.Quests;

namespace Gravebound.UI;

public partial class QuestJournalUI : CanvasLayer
{
    public static QuestJournalUI? Instance { get; private set; }

    private PanelContainer _panel = null!;
    private VBoxContainer _listBox = null!;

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
        Layer = 24;
        BuildUI();
        _panel.Visible = false;

        if (!InputMap.HasAction("toggle_quest_log"))
        {
            InputMap.AddAction("toggle_quest_log");
            InputMap.ActionAddEvent("toggle_quest_log", new InputEventKey { Keycode = Key.L, PhysicalKeycode = Key.L });
        }

        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.QuestsUpdated += Refresh;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("toggle_quest_log"))
        {
            Toggle();
            GetViewport().SetInputAsHandled();
        }
        else if (IsOpen && @event.IsActionPressed("ui_cancel"))
        {
            _panel.Visible = false;
            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildUI()
    {
        var center = new CenterContainer { AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(center);

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(560, 380) };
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

        var title = new Label { Text = "📜 ЖУРНАЛ ЗАВДАНЬ [L]" };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.Modulate = new Color(0.95f, 0.82f, 0.45f);
        vbox.AddChild(title);

        vbox.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        vbox.AddChild(scroll);

        _listBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _listBox.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_listBox);

        var closeBtn = new Button { Text = "ЗАКРИТИ [L / Esc]", CustomMinimumSize = new Vector2(180, 32), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        closeBtn.Pressed += () => _panel.Visible = false;
        vbox.AddChild(closeBtn);
    }

    public void Toggle()
    {
        _panel.Visible = !_panel.Visible;
        if (_panel.Visible) Refresh();
    }

    public void Refresh()
    {
        if (_listBox == null) return;
        foreach (Node c in _listBox.GetChildren()) c.QueueFree();

        var qm = QuestManager.Instance;
        if (qm == null) return;

        bool any = false;
        foreach (var q in qm.GetAllQuests())
        {
            if (!q.IsAccepted && !q.IsCompleted) continue;
            any = true;
            string badge = q.IsCompleted ? "✔ ВИКОНАНО" : (q.IsReadyToTurnIn ? "✦ ГОТОВО ДО ЗДАЧІ" : $"⏳ {q.CurrentAmount}/{q.TargetAmount}");
            var lbl = new Label
            {
                Text = $"[{badge}] {q.Title} (від: {q.Giver})\n  {q.ObjectiveText}: {q.CurrentAmount}/{q.TargetAmount} | Нагорода: {q.RewardGold} Золота, {q.RewardXp} XP",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            lbl.AddThemeFontSizeOverride("font_size", 13);
            lbl.Modulate = q.IsCompleted ? new Color(0.55f, 0.9f, 0.6f) : Colors.White;
            _listBox.AddChild(lbl);
        }

        if (!any)
        {
            var empty = new Label { Text = "Немає активних завдань. Поговоріть з NPC в таборі Оукхейвен (натисніть [E])." };
            empty.AddThemeFontSizeOverride("font_size", 13);
            _listBox.AddChild(empty);
        }
    }
}
