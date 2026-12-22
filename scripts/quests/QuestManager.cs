using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.Items;

namespace Gravebound.Quests;

public class QuestObjective
{
    public string Key { get; set; } = "";
    public string Description { get; set; } = "";
    public int TargetAmount { get; set; } = 1;
    public int CurrentAmount { get; set; } = 0;
    public string RequiredItemId { get; set; } = "";
    public bool ConsumeItemOnTurnIn { get; set; } = true;

    public bool IsComplete => CurrentAmount >= TargetAmount;
}

public class QuestEntry
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Giver { get; set; } = "";
    public string Description { get; set; } = "";
    public List<QuestObjective> Objectives { get; set; } = new();
    public bool IsUnlocked { get; set; } = true;
    public bool IsAccepted { get; set; } = false;
    public bool IsCompleted { get; set; } = false;
    public int RewardGold { get; set; } = 0;
    public int RewardXp { get; set; } = 0;
    public string RewardItemId { get; set; } = "";
    public int RewardItemCount { get; set; } = 1;
    public List<string> UnlocksQuestIds { get; set; } = new();

    public string ObjectiveText => Objectives.Count > 0
        ? string.Join("; ", Objectives.Select(o => $"{o.Description}: {o.CurrentAmount}/{o.TargetAmount}"))
        : "";

    public int TargetAmount => Objectives.Count > 0 ? Objectives.Sum(o => o.TargetAmount) : 1;
    public int CurrentAmount => Objectives.Count > 0 ? Objectives.Sum(o => Math.Clamp(o.CurrentAmount, 0, o.TargetAmount)) : 0;
    public bool IsReadyToTurnIn => IsAccepted && !IsCompleted && Objectives.All(o => o.IsComplete);
}

public class LoreEntry
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Location { get; set; } = "";
    public string Text { get; set; } = "";
}

public partial class QuestManager : Node
{
    public static QuestManager? Instance { get; private set; }

    [Signal] public delegate void QuestsUpdatedEventHandler();
    [Signal] public delegate void FinaleTriggeredEventHandler();

    private readonly Dictionary<string, QuestEntry> _quests = new(StringComparer.Ordinal);
    private readonly List<LoreEntry> _lore = new();

    public override void _EnterTree()
    {
        Instance = this;
        if (_quests.Count == 0)
        {
            InitQuests();
        }
        if (_lore.Count == 0)
        {
            InitLore();
        }
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void ResetAllQuests()
    {
        InitQuests();
        EmitSignal(SignalName.QuestsUpdated);
    }

    private void InitQuests()
    {
        _quests.Clear();

        // 1. Prologue: Пробудження в Попелі (Elder Olgerd)
        _quests["quest_wake"] = new QuestEntry
        {
            Id = "quest_wake",
            Title = "Пробудження в Попелі",
            Giver = "Старійшина Ольгерд",
            Description = "«Якщо чуєш мене — ти ще належиш Ордену. Знищ 5 скелетів у пустках і дістанься бастіону Оукхейвен.»",
            IsUnlocked = true,
            RewardGold = 60,
            RewardXp = 120,
            UnlocksQuestIds = new() { "quest_ashbloom", "quest_steel", "quest_obelisks", "quest_shard1", "quest_bounty_deadwood" },
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "reach_oakhaven",
                    Description = "Дістатися Оукхейвена",
                    TargetAmount = 1
                },
                new QuestObjective
                {
                    Key = "kill_skeleton",
                    Description = "Знищити скелетів",
                    TargetAmount = 5
                }
            }
        };

        // 2. Act I: Сталь для Варти (Blacksmith Brann)
        _quests["quest_steel"] = new QuestEntry
        {
            Id = "quest_steel",
            Title = "Сталь для Варти",
            Giver = "Коваль Бранн",
            Description = "«У Загублених Катакомбах лишився Зачарований Залізний Меч. Принеси його — викую тобі справжні лати.»",
            IsUnlocked = false,
            RewardGold = 100,
            RewardXp = 200,
            RewardItemId = "armor_riveted_plate",
            RewardItemCount = 1,
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "collect_enchanted_iron_sword",
                    Description = "Знайти Зачарований Залізний Меч",
                    TargetAmount = 1,
                    RequiredItemId = "enchanted_iron_sword",
                    ConsumeItemOnTurnIn = true
                }
            }
        };

        // 3. Act I: Попелолист (Alchemist Selena)
        _quests["quest_ashbloom"] = new QuestEntry
        {
            Id = "quest_ashbloom",
            Title = "Попелолист",
            Giver = "Алхімік Селена",
            Description = "«Мені потрібні 5 квіток Попелолисту з Попелястих Могил, щоб зварити зілля проти Мертвого Попелу.»",
            IsUnlocked = false,
            RewardGold = 80,
            RewardXp = 150,
            RewardItemId = "potion_health",
            RewardItemCount = 2,
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "collect_ashbloom",
                    Description = "Зібрати Попелолист",
                    TargetAmount = 5,
                    RequiredItemId = "ashbloom",
                    ConsumeItemOnTurnIn = true
                }
            }
        };

        // 4. Act I: Обеліски Предків (Elder Olgerd)
        _quests["quest_obelisks"] = new QuestEntry
        {
            Id = "quest_obelisks",
            Title = "Обеліски Предків",
            Giver = "Старійшина Ольгерд",
            Description = "«Запали рунічні обеліски у 3 різних регіонах Валґарда, щоб душі Ордену могли тримати зв'язок.»",
            IsUnlocked = false,
            RewardGold = 150,
            RewardXp = 300,
            RewardItemId = "potion_greater_elixir",
            RewardItemCount = 1,
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "activate_obelisk_region",
                    Description = "Активувати обеліски в регіонах",
                    TargetAmount = 3
                }
            }
        };

        // 5. Act I: Перший Уламок (Elder Olgerd)
        _quests["quest_shard1"] = new QuestEntry
        {
            Id = "quest_shard1",
            Title = "Перший Уламок",
            Giver = "Старійшина Ольгерд",
            Description = "«Хорн, Хранитель Могил, стереже Перший Уламок Чаші у Катакомбах. Подолай його та принеси Уламок.»",
            IsUnlocked = false,
            RewardGold = 250,
            RewardXp = 450,
            RewardItemId = "ring_of_flame",
            RewardItemCount = 1,
            UnlocksQuestIds = new() { "quest_final", "quest_ridge_vanguard" },
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "defeat_horn",
                    Description = "Перемогти Хорна",
                    TargetAmount = 1
                },
                new QuestObjective
                {
                    Key = "collect_chalice_shard_1",
                    Description = "Принести Перший Уламок Чаші",
                    TargetAmount = 1,
                    RequiredItemId = "chalice_shard_1",
                    ConsumeItemOnTurnIn = true
                }
            }
        };

        // 6. Finale: Брама Некрополя (Elder Olgerd)
        _quests["quest_final"] = new QuestEntry
        {
            Id = "quest_final",
            Title = "Брама Некрополя",
            Giver = "Старійшина Ольгерд",
            Description = "«Відчини Браму Попелу Уламком Чаші в Обсидіановому Некрополі та знищ Мор-Гула назавжди.»",
            IsUnlocked = false,
            RewardGold = 0,
            RewardXp = 0,
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "defeat_morgul",
                    Description = "Знищити Мор-Гула в Некрополі",
                    TargetAmount = 1
                }
            }
        };

        // 7. Side Quest: Полювання в Мертволіссі (Captain Torin)
        _quests["quest_bounty_deadwood"] = new QuestEntry
        {
            Id = "quest_bounty_deadwood",
            Title = "Полювання в Мертволіссі",
            Giver = "Капітан Торін",
            Description = "«На північ від тракту Мертволісся з'явився ватажок упирів. Знищ Ловця Мертволісся та розжени його зграю, щоб убезпечити дорогу.»",
            IsUnlocked = false,
            RewardGold = 180,
            RewardXp = 320,
            RewardItemId = "shield_aegis_oakhaven",
            RewardItemCount = 1,
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "kill_miniboss_deadwood_stalker",
                    Description = "Знищити Ловця Мертволісся",
                    TargetAmount = 1
                },
                new QuestObjective
                {
                    Key = "kill_ghoul",
                    Description = "Знищити упирів",
                    TargetAmount = 4
                }
            }
        };

        // 8. Side Quest: Гнилі реліквії (Alchemist Selena)
        _quests["quest_rotmire_relics"] = new QuestEntry
        {
            Id = "quest_rotmire_relics",
            Title = "Гнилі реліквії",
            Giver = "Алхімік Селена",
            Description = "«Східні болота Ротмайру заражені зіпсутим Ефіром. Збери 3 спори Гнилі та здолай Матріарха Боліт, перш ніж морок дістанеться стін.»",
            IsUnlocked = false,
            RewardGold = 240,
            RewardXp = 420,
            RewardItemId = "amulet_ether_heart",
            RewardItemCount = 1,
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "collect_rotmire_spore",
                    Description = "Зібрати спори Гнилі",
                    TargetAmount = 3,
                    RequiredItemId = "rotmire_spore",
                    ConsumeItemOnTurnIn = true
                },
                new QuestObjective
                {
                    Key = "kill_miniboss_rotmire_matriarch",
                    Description = "Знищити Матріарха Боліт",
                    TargetAmount = 1
                }
            }
        };

        // 9. Side Quest: Прорив Обсидіанового Хребта (Captain Torin)
        _quests["quest_ridge_vanguard"] = new QuestEntry
        {
            Id = "quest_ridge_vanguard",
            Title = "Прорив Обсидіанового Хребта",
            Giver = "Капітан Торін",
            Description = "«Печать Хребта впала, та передові загони Мор-Гула тримають перевал. Знищ Капітана Хребта й Попелястого Вартового у військовому таборі.»",
            IsUnlocked = false,
            RewardGold = 320,
            RewardXp = 550,
            RewardItemId = "sword_soulcleaver",
            RewardItemCount = 1,
            Objectives = new()
            {
                new QuestObjective
                {
                    Key = "kill_miniboss_ridge_captain",
                    Description = "Знищити Капітана Хребта",
                    TargetAmount = 1
                },
                new QuestObjective
                {
                    Key = "kill_miniboss_ashforged_warden",
                    Description = "Знищити Попелястого Вартового",
                    TargetAmount = 1
                }
            }
        };
    }

    private void InitLore()
    {
        _lore.Clear();

        _lore.Add(new LoreEntry
        {
            Id = "lore_1",
            Title = "Останній запис літопису",
            Location = "Попелясті Могили (The Ashgraves)",
            Text = "День помер опівдні. Не від хмар — від попелу, що впав з розколотого неба. Ми чули, як дзвін Оукхейвена пробив тричі й замовк. Ті, кого накрив Мертвий Попіл, підвелися знову, та в їхніх очах не лишилося ні пам'яті, ні спокою."
        });

        _lore.Add(new LoreEntry
        {
            Id = "lore_2",
            Title = "Обітниця Ордену",
            Location = "Бастіон Оукхейвен (Oakhaven Bastion)",
            Text = "«Смерть не візьме нас, доки попіл панує над Валґардом. Ми поляжемо в пилу — і повстанемо зі сталі. Наш клинок — закон спокою, наша броня — попіл предків.» — Клятва Могилонароджених на жертовнику Ефірного Вогню."
        });

        _lore.Add(new LoreEntry
        {
            Id = "lore_3",
            Title = "Щоденник Мор-Гула, ч. 1",
            Location = "Загублені Катакомби (Lost Catacombs)",
            Text = "Вони називають мене зрадником, бо бояться переступити межу смерті. Я не прагну руїни Валґарду — я шукаю вічність без згасання. Якщо Чаша утримувала рівновагу, то жива душа архімага всередині неї зробить Вогонь незгасним."
        });

        _lore.Add(new LoreEntry
        {
            Id = "lore_4",
            Title = "Щоденник Мор-Гула, ч. 2",
            Location = "Загублені Катакомби (Lost Catacombs)",
            Text = "Печать майже завершена, але мій перший учень відмовився ступити за поріг Врат. Він поклявся зупинити мене, навіть якщо доведеться прив'язати власну душу до каменю обелісків. Нехай іде — попіл розсудить, хто з нас врятує Валґард."
        });

        _lore.Add(new LoreEntry
        {
            Id = "lore_5",
            Title = "Лист Едріка",
            Location = "Шепотливі Ліси та Кряж (Whispering Woods & Cragpass)",
            Text = "Я тримав перевал біля старої вежі сім днів, поки попіл не засипав джерела. Ми надсилали гонців до Оукхейвена, та ворота не відчинилися. Коли сила Ордену згасла в серцях варти, я прийняв Ефір Попелу, щоб хоч так втримати варту на Кряжі."
        });

        _lore.Add(new LoreEntry
        {
            Id = "lore_6",
            Title = "Нотатки цілителів",
            Location = "Гниле Болото (The Rotmire)",
            Text = "Живий Вогонь не вмирає миттєво — без нагляду він загниває. У східних трясовинах іскри Ефіру в'їлися в коріння та гриби, перетворивши цілющу воду на зелений гній. Навіть рунічні камені тут дихають отруйним холодом."
        });

        _lore.Add(new LoreEntry
        {
            Id = "lore_7",
            Title = "Останній указ Мор-Гула",
            Location = "Обсидіановий Некрополь (Obsidian Necropolis)",
            Text = "«Хто увійде в двір Некрополя без Уламка Чаші — хай стане попелом під ногами Лицарів Смерті. Усім гарнізонам Хребта тримати перевал до завершення ритуалу Вічного Полум'я.»"
        });
    }

    public IEnumerable<QuestEntry> GetAllQuests() => _quests.Values;

    public QuestEntry? GetQuest(string id) => _quests.TryGetValue(id, out var q) ? q : null;

    public bool IsQuestUnlocked(string id) => _quests.TryGetValue(id, out var q) && q.IsUnlocked;
    public bool IsQuestAccepted(string id) => _quests.TryGetValue(id, out var q) && q.IsAccepted;
    public bool IsQuestStarted(string id) => IsQuestAccepted(id);
    public bool IsQuestCompleted(string id) => _quests.TryGetValue(id, out var q) && q.IsCompleted;
    public bool IsQuestReadyToTurnIn(string id) => _quests.TryGetValue(id, out var q) && q.IsReadyToTurnIn;
    public int GetQuestObjectiveProgress(string questId, string objectiveKey)
    {
        if (!_quests.TryGetValue(questId, out var q)) return 0;
        var obj = q.Objectives.FirstOrDefault(o => o.Key == objectiveKey);
        return obj?.CurrentAmount ?? 0;
    }

    public IReadOnlyList<LoreEntry> GetAllLore() => _lore;

    public LoreEntry? GetLore(string loreId) => _lore.FirstOrDefault(l => l.Id == loreId);

    public bool UnlockLore(string loreId)
    {
        if (string.IsNullOrEmpty(loreId) || GetLore(loreId) == null)
        {
            return false;
        }

        var gm = GameManager.Instance;
        if (gm == null)
        {
            return false;
        }

        bool added = gm.CollectedLore.Add(loreId);
        if (added)
        {
            EventBus.Instance?.EmitLoreCollected(loreId);
            EmitSignal(SignalName.QuestsUpdated);
        }
        return added;
    }

    public bool IsLoreUnlocked(string loreId)
    {
        return GameManager.Instance?.CollectedLore.Contains(loreId) == true;
    }

    public bool AcceptQuest(string id)
    {
        if (!_quests.TryGetValue(id, out var q) || !q.IsUnlocked || q.IsAccepted || q.IsCompleted)
        {
            return false;
        }

        q.IsAccepted = true;
        var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        SyncRetroactiveProgressInternal(hero, emitSignal: false);
        EmitSignal(SignalName.QuestsUpdated);
        return true;
    }

    public bool AdvanceQuest(string id, int amount = 1)
    {
        if (!_quests.TryGetValue(id, out var q) || !q.IsAccepted || q.IsCompleted || q.Objectives.Count == 0)
        {
            return false;
        }

        return AdvanceObjective(id, q.Objectives[0].Key, amount);
    }

    public bool AdvanceObjective(string questId, string objectiveKey, int amount = 1)
    {
        if (amount <= 0 || !_quests.TryGetValue(questId, out var q) || !q.IsAccepted || q.IsCompleted)
        {
            return false;
        }

        var obj = q.Objectives.FirstOrDefault(o => o.Key == objectiveKey);
        if (obj == null)
        {
            return false;
        }

        int prev = obj.CurrentAmount;
        obj.CurrentAmount = Math.Clamp(obj.CurrentAmount + amount, 0, obj.TargetAmount);
        if (obj.CurrentAmount != prev)
        {
            EmitSignal(SignalName.QuestsUpdated);
        }
        return true;
    }

    public bool SetObjectiveProgress(string questId, string objectiveKey, int value)
    {
        if (!_quests.TryGetValue(questId, out var q) || !q.IsAccepted || q.IsCompleted)
        {
            return false;
        }

        var obj = q.Objectives.FirstOrDefault(o => o.Key == objectiveKey);
        if (obj == null)
        {
            return false;
        }

        int clamped = Math.Clamp(value, 0, obj.TargetAmount);
        if (clamped != obj.CurrentAmount)
        {
            obj.CurrentAmount = clamped;
            EmitSignal(SignalName.QuestsUpdated);
        }
        return true;
    }

    public void SyncRetroactiveProgress(HeroController? hero = null)
    {
        if (SyncRetroactiveProgressInternal(hero, emitSignal: true))
        {
            // signal already emitted
        }
    }

    private bool SyncRetroactiveProgressInternal(HeroController? hero, bool emitSignal)
    {
        bool changed = false;
        var gm = GameManager.Instance;
        hero ??= GetTree()?.GetFirstNodeInGroup("Hero") as HeroController;

        foreach (var q in _quests.Values)
        {
            if (!q.IsAccepted || q.IsCompleted)
            {
                continue;
            }

            foreach (var obj in q.Objectives)
            {
                int targetVal = obj.CurrentAmount;

                if (obj.Key == "reach_oakhaven" && gm != null)
                {
                    if (gm.VisitedZones.Contains("hub_oakhaven") ||
                        string.Equals(gm.CurrentZoneId, "hub_oakhaven", StringComparison.OrdinalIgnoreCase))
                    {
                        targetVal = 1;
                    }
                }
                else if (obj.Key == "activate_obelisk_region" && gm != null)
                {
                    targetVal = Math.Clamp(gm.ActivatedRegions.Count, 0, obj.TargetAmount);
                }
                else if (obj.Key == "defeat_horn" && gm != null && gm.DefeatedBosses.Contains("horn"))
                {
                    targetVal = 1;
                }
                else if (obj.Key == "defeat_morgul" && gm != null &&
                         (gm.DefeatedBosses.Contains("morgul") || gm.DefeatedBosses.Contains("mor_gul")))
                {
                    targetVal = 1;
                }
                else if (!string.IsNullOrEmpty(obj.RequiredItemId))
                {
                    int owned = CountItemForHeroOrState(obj.RequiredItemId, hero, gm);
                    targetVal = Math.Clamp(owned, 0, obj.TargetAmount);
                }

                if (targetVal != obj.CurrentAmount)
                {
                    obj.CurrentAmount = targetVal;
                    changed = true;
                }
            }
        }

        if (gm != null &&
            _quests.TryGetValue("quest_shard1", out var qs1) && qs1.IsCompleted &&
            _quests.TryGetValue("quest_final", out var qf) && !qf.IsUnlocked &&
            gm.OwnedChaliceShards >= GetActiveShardRequirement())
        {
            qf.IsUnlocked = true;
            changed = true;
        }

        if (changed && emitSignal)
        {
            EmitSignal(SignalName.QuestsUpdated);
        }
        return changed;
    }

    private static int GetActiveShardRequirement() =>
        UI.WorldMapHotspotEvaluator.GetActiveShardCount(p => ResourceLoader.Exists(p));

    private static int CountItemForHeroOrState(string itemId, HeroController? hero, GameManager? gm)
    {
        int count = 0;
        if (hero != null)
        {
            count += hero.Inventory?.CountItemById(itemId) ?? 0;
            if (hero.Equipment != null)
            {
                foreach (var kvp in hero.Equipment.GetAllEquipped())
                {
                    if (kvp.Value != null && kvp.Value.Id == itemId)
                    {
                        count++;
                    }
                }
            }
        }
        else if (gm != null)
        {
            foreach (string? id in gm.InventoryItemIds)
            {
                if (id == itemId) count++;
            }
            foreach (string id in gm.EquippedItemIds.Values)
            {
                if (id == itemId) count++;
            }
        }

        if (gm != null && itemId == "chalice_shard_1")
        {
            foreach (string? id in gm.StashItemIds)
            {
                if (id == itemId) count++;
            }
            if (count == 0 && (gm.OwnedChaliceShards >= 1 || gm.DefeatedBosses.Contains("horn")))
            {
                count = Math.Max(count, 1);
            }
        }

        return count;
    }

    public bool CompleteQuest(string id, HeroController? hero)
    {
        if (!_quests.TryGetValue(id, out var q) || q.IsCompleted)
        {
            return false;
        }

        hero ??= GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        SyncRetroactiveProgressInternal(hero, emitSignal: false);

        if (!q.IsReadyToTurnIn)
        {
            return false;
        }

        // Verify and consume required delivery items (checking Inventory + Equipment atomically)
        var gm = GameManager.Instance;
        foreach (var obj in q.Objectives)
        {
            if (string.IsNullOrEmpty(obj.RequiredItemId) || !obj.ConsumeItemOnTurnIn)
            {
                continue;
            }

            if (CountItemForHeroOrState(obj.RequiredItemId, hero, gm) < obj.TargetAmount)
            {
                return false;
            }
        }

        foreach (var obj in q.Objectives)
        {
            if (string.IsNullOrEmpty(obj.RequiredItemId) || !obj.ConsumeItemOnTurnIn)
            {
                continue;
            }

            int remaining = obj.TargetAmount;
            if (hero != null)
            {
                if (hero.Inventory != null && remaining > 0)
                {
                    int inBag = hero.Inventory.CountItemById(obj.RequiredItemId);
                    int toConsumeFromBag = Math.Min(remaining, inBag);
                    if (toConsumeFromBag > 0 && hero.Inventory.TryConsumeItemsById(obj.RequiredItemId, toConsumeFromBag))
                    {
                        remaining -= toConsumeFromBag;
                    }
                }

                if (hero.Equipment != null && remaining > 0)
                {
                    var equippedKeys = hero.Equipment.GetAllEquipped().Keys.ToList();
                    foreach (int slotKey in equippedKeys)
                    {
                        if (remaining <= 0) break;
                        var eqItem = hero.Equipment.GetEquipped((EquipmentSlot)slotKey);
                        if (eqItem != null && eqItem.Id == obj.RequiredItemId)
                        {
                            hero.Equipment.Unequip((EquipmentSlot)slotKey);
                            remaining--;
                        }
                    }
                }
            }
            else if (gm != null)
            {
                for (int i = 0; i < gm.InventoryItemIds.Length && remaining > 0; i++)
                {
                    if (gm.InventoryItemIds[i] == obj.RequiredItemId)
                    {
                        gm.InventoryItemIds[i] = null;
                        remaining--;
                    }
                }
                if (remaining > 0)
                {
                    var eqKeys = gm.EquippedItemIds.Keys.ToList();
                    foreach (int slotKey in eqKeys)
                    {
                        if (remaining <= 0) break;
                        if (gm.EquippedItemIds.TryGetValue(slotKey, out string? eqId) && eqId == obj.RequiredItemId)
                        {
                            gm.EquippedItemIds.Remove(slotKey);
                            remaining--;
                        }
                    }
                }
            }

            if (remaining > 0 && gm != null && obj.RequiredItemId == "chalice_shard_1")
            {
                for (int i = 0; i < gm.StashItemIds.Length && remaining > 0; i++)
                {
                    if (gm.StashItemIds[i] == obj.RequiredItemId)
                    {
                        gm.SetStashItem(i, null);
                        remaining--;
                    }
                }
                if (remaining > 0 && (gm.OwnedChaliceShards >= 1 || gm.DefeatedBosses.Contains("horn")))
                {
                    remaining = 0;
                }
            }

            if (remaining > 0) return false;
        }

        q.IsCompleted = true;

        if (q.RewardGold > 0)
        {
            if (hero?.Inventory != null)
            {
                hero.Inventory.AddGold(q.RewardGold);
            }
            else if (gm != null)
            {
                gm.Gold += q.RewardGold;
            }
        }

        if (q.RewardXp > 0)
        {
            if (hero?.Stats != null)
            {
                hero.Stats.AddXp(q.RewardXp);
            }
        }

        if (!string.IsNullOrEmpty(q.RewardItemId) && q.RewardItemCount > 0)
        {
            ItemData? rewardItem = gm?.ResolveItemById(q.RewardItemId);
            if (rewardItem != null)
            {
                for (int i = 0; i < q.RewardItemCount; i++)
                {
                    if (hero?.Inventory != null && hero.Inventory.TryAddItem(rewardItem))
                    {
                        continue;
                    }
                    if (gm != null && gm.TryAddStashItem(rewardItem))
                    {
                        continue;
                    }
                }
            }
        }

        int activeShards = GetActiveShardRequirement();
        foreach (string unlockId in q.UnlocksQuestIds)
        {
            if (_quests.TryGetValue(unlockId, out var unlocked))
            {
                if (unlockId == "quest_final" && (gm?.OwnedChaliceShards ?? 0) < activeShards)
                {
                    continue;
                }
                unlocked.IsUnlocked = true;
            }
        }

        if (hero != null)
        {
            gm?.CaptureHeroState(hero);
        }

        if (IsInsideTree() && q.Id != "quest_final")
        {
            SaveSystem.Instance?.SaveGame();
        }

        EmitSignal(SignalName.QuestsUpdated);
        if (q.Id == "quest_final")
        {
            EmitSignal(SignalName.FinaleTriggered);
        }

        return true;
    }

    public void OnZoneEntered(string zoneId, HeroController? hero = null)
    {
        if (string.Equals(zoneId, "hub_oakhaven", StringComparison.OrdinalIgnoreCase))
        {
            SetObjectiveProgress("quest_wake", "reach_oakhaven", 1);
        }
        SyncRetroactiveProgress(hero);
    }

    public void OnEnemyKilled(string enemyTypeId, bool isBoss)
    {
        bool isSkeleton = string.IsNullOrEmpty(enemyTypeId) ||
                          enemyTypeId.Contains("skeleton", StringComparison.OrdinalIgnoreCase) ||
                          enemyTypeId.Contains("undead", StringComparison.OrdinalIgnoreCase) ||
                          enemyTypeId.Contains("ghoul", StringComparison.OrdinalIgnoreCase);
        if (isSkeleton)
        {
            AdvanceObjective("quest_wake", "kill_skeleton", 1);
        }

        if (!string.IsNullOrEmpty(enemyTypeId))
        {
            if (enemyTypeId.Contains("ghoul", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceObjective("quest_bounty_deadwood", "kill_ghoul", 1);
            }
            if (string.Equals(enemyTypeId, "miniboss_deadwood_stalker", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceObjective("quest_bounty_deadwood", "kill_miniboss_deadwood_stalker", 1);
            }
            if (string.Equals(enemyTypeId, "miniboss_rotmire_matriarch", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceObjective("quest_rotmire_relics", "kill_miniboss_rotmire_matriarch", 1);
            }
            if (string.Equals(enemyTypeId, "miniboss_ridge_captain", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceObjective("quest_ridge_vanguard", "kill_miniboss_ridge_captain", 1);
            }
            if (string.Equals(enemyTypeId, "miniboss_ashforged_warden", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceObjective("quest_ridge_vanguard", "kill_miniboss_ashforged_warden", 1);
            }
        }
    }

    public void OnItemPickedUp(string itemId, HeroController? hero = null)
    {
        SyncRetroactiveProgress(hero);
    }

    public void OnObeliskActivated(string regionId)
    {
        int regionCount = GameManager.Instance?.ActivatedRegions.Count ?? 1;
        SetObjectiveProgress("quest_obelisks", "activate_obelisk_region", regionCount);
    }

    public void OnBossDefeated(string bossId)
    {
        if (string.Equals(bossId, "horn", StringComparison.OrdinalIgnoreCase))
        {
            SetObjectiveProgress("quest_shard1", "defeat_horn", 1);
            if (_quests.TryGetValue("quest_ridge_vanguard", out var vanguard) && !vanguard.IsUnlocked)
            {
                vanguard.IsUnlocked = true;
                EmitSignal(SignalName.QuestsUpdated);
            }
        }
        else if (string.Equals(bossId, "morgul", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(bossId, "mor_gul", StringComparison.OrdinalIgnoreCase))
        {
            SetObjectiveProgress("quest_final", "defeat_morgul", 1);
        }

        if (GameManager.ResolveShardKeyForBoss(bossId) != null)
        {
            SyncRetroactiveProgress(null);
        }
    }

    public QuestEntry? GetPrimaryQuestForNpc(IEnumerable<string> questIds)
    {
        QuestEntry? turnIn = null;
        QuestEntry? available = null;
        QuestEntry? active = null;

        foreach (string id in questIds)
        {
            var q = GetQuest(id);
            if (q == null || q.IsCompleted)
            {
                continue;
            }
            if (q.IsReadyToTurnIn && turnIn == null)
            {
                turnIn = q;
            }
            else if (q.IsUnlocked && !q.IsAccepted && available == null)
            {
                available = q;
            }
            else if (q.IsAccepted && active == null)
            {
                active = q;
            }
        }

        return turnIn ?? available ?? active;
    }

    public void RestoreQuestState(string id, bool isUnlocked, bool isAccepted, bool isCompleted, Dictionary<string, int>? progress)
    {
        if (!_quests.TryGetValue(id, out var q))
        {
            return;
        }

        q.IsUnlocked = isUnlocked;
        q.IsAccepted = isAccepted;
        q.IsCompleted = isCompleted;
        if (progress != null)
        {
            foreach (var obj in q.Objectives)
            {
                if (progress.TryGetValue(obj.Key, out int val))
                {
                    obj.CurrentAmount = Math.Clamp(val, 0, obj.TargetAmount);
                }
            }
        }
    }
}
