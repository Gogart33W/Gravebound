using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Items;

namespace Gravebound.Quests;

public class QuestEntry
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Giver { get; set; } = "";
    public string Description { get; set; } = "";
    public string ObjectiveText { get; set; } = "";
    public int TargetAmount { get; set; } = 1;
    public int CurrentAmount { get; set; } = 0;
    public bool IsAccepted { get; set; } = false;
    public bool IsCompleted { get; set; } = false;
    public int RewardGold { get; set; } = 50;
    public int RewardXp { get; set; } = 75;

    public bool IsReadyToTurnIn => IsAccepted && !IsCompleted && CurrentAmount >= TargetAmount;
}

public partial class QuestManager : Node
{
    public static QuestManager? Instance { get; private set; }

    [Signal] public delegate void QuestsUpdatedEventHandler();

    private static readonly Dictionary<string, QuestEntry> _quests = new();
    private static bool _initialized;

    public override void _EnterTree()
    {
        Instance = this;
        if (!_initialized)
        {
            _initialized = true;
            InitQuests();
        }
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private static void InitQuests()
    {
        _quests.Clear();

        _quests["quest_ashgraves_clear"] = new QuestEntry
        {
            Id = "quest_ashgraves_clear",
            Title = "Очищення Попелястих Пусток",
            Giver = "Старійшина Ольгерд",
            Description = "Повсталі воїни наближаються до табору Оукхейвен. Вийдіть на арену та знищіть 3 ворогів.",
            ObjectiveText = "Знищити ворогів",
            TargetAmount = 3,
            RewardGold = 80,
            RewardXp = 100
        };

        _quests["quest_first_gear"] = new QuestEntry
        {
            Id = "quest_first_gear",
            Title = "Спорядження Вартового",
            Giver = "Коваль Бранн",
            Description = "Без сталі в пустках не вижити. Знайдіть або купіть будь-який предмет екіпіровки та одягніть його.",
            ObjectiveText = "Одягнути предмет",
            TargetAmount = 1,
            RewardGold = 60,
            RewardXp = 60
        };
    }

    public IEnumerable<QuestEntry> GetAllQuests() => _quests.Values;

    public QuestEntry? GetQuest(string id) => _quests.TryGetValue(id, out var q) ? q : null;

    public bool AcceptQuest(string id)
    {
        if (!_quests.TryGetValue(id, out var q) || q.IsAccepted || q.IsCompleted) return false;
        q.IsAccepted = true;
        EmitSignal(SignalName.QuestsUpdated);
        return true;
    }

    public bool AdvanceQuest(string id, int amount = 1)
    {
        if (!_quests.TryGetValue(id, out var q) || !q.IsAccepted || q.IsCompleted) return false;
        int prev = q.CurrentAmount;
        q.CurrentAmount = Mathf.Clamp(q.CurrentAmount + amount, 0, q.TargetAmount);
        if (q.CurrentAmount != prev)
        {
            EmitSignal(SignalName.QuestsUpdated);
        }
        return true;
    }

    public bool CompleteQuest(string id, HeroController? hero)
    {
        if (!_quests.TryGetValue(id, out var q) || !q.IsReadyToTurnIn) return false;
        q.IsCompleted = true;
        hero?.Inventory?.AddGold(q.RewardGold);
        hero?.Stats?.AddXp(q.RewardXp);
        EmitSignal(SignalName.QuestsUpdated);
        return true;
    }
}
