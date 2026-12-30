using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Items;
using Gravebound.Quests;

namespace Gravebound.Core;

public partial class GameManager : Node
{
    public const int InventoryCapacity = 40;
    public const int StashCapacity = 40;

    public static GameManager? Instance { get; private set; }

    [Signal] public delegate void StashUpdatedEventHandler();

    public bool HasActiveHeroState { get; set; }
    public int Level { get; set; } = 1;
    public int Xp { get; set; } = 0;
    public int AttributePoints { get; set; } = 0;
    public int Strength { get; set; } = 10;
    public int Dexterity { get; set; } = 10;
    public int Intelligence { get; set; } = 10;
    public int Vitality { get; set; } = 10;
    public float CurrentHealth { get; set; } = 100.0f;
    public float CurrentMana { get; set; } = 100.0f;
    public int Gold { get; set; } = 100;

    public string?[] InventoryItemIds { get; } = new string?[InventoryCapacity];
    public Dictionary<int, string> EquippedItemIds { get; } = new();
    public string?[] StashItemIds { get; } = new string?[StashCapacity];

    public HashSet<string> ActivatedObelisks { get; } = new();
    public HashSet<string> ActivatedRegions { get; } = new();
    public HashSet<string> VisitedZones { get; } = new();
    public string LastRespawnObeliskId { get; set; } = "";
    public string LastRespawnZonePath { get; set; } = "res://scenes/world/ValgardOverworld.tscn";
    public string PendingSpawnMarker { get; set; } = "";
    public Vector3? PendingSpawnPosition { get; set; }
    public string CurrentZonePath { get; set; } = "";
    public string CurrentZoneId { get; set; } = "";
    public bool SuppressNextAutoSave { get; set; }
    public bool PendingAutoSaveOnZoneEntered { get; set; }
    public const string CutscenePlayerPath = "res://scenes/ui/CutscenePlayer.tscn";

    public string PendingCutsceneVideoPath { get; set; } = "";
    public string PendingCutsceneNextScenePath { get; set; } = "";
    public string PendingCutsceneNextSpawnMarker { get; set; } = "";
    public string PendingCutsceneRespawnZonePath { get; set; } = "";
    public string PendingCutsceneRespawnObeliskId { get; set; } = "";

    public bool IsSpectatorSession { get; set; }
    public bool IsSpectatorMode { get; set; }
    private int _deathRespawnGeneration;

    public void CancelPendingDeathRespawn() => _deathRespawnGeneration++;

    public void EnterSpectatorSession()
    {
        ResetNewGame();
        IsSpectatorSession = true;
        IsSpectatorMode = true;
        SuppressNextAutoSave = true;
    }

    public void ExitSpectatorSession()
    {
        CancelPendingDeathRespawn();
        IsSpectatorSession = false;
        IsSpectatorMode = false;
    }

    public HashSet<string> DefeatedBosses { get; } = new();
    public int OwnedChaliceShards { get; set; } = 0;
    public HashSet<string> GrantedShardIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> CollectedLore { get; } = new();
    public HashSet<string> CollectedWorldPickups { get; } = new();
    public HashSet<string> OpenedGates { get; } = new();

    // Session-only spawn & dead-memory (persists across zone transitions/fast-travel; resets only on New/Load/MainMenu; never serialized into SaveData)
    private readonly SessionSpawnMemory _sessionSpawnMemory = new();
    public int SessionSpawnSeed => _sessionSpawnMemory.Seed;
    public HashSet<string> SessionKilledEnemyIds => _sessionSpawnMemory.KilledEnemyIds;
    public Dictionary<string, int> SessionKilledEnemyTypeCounts => _sessionSpawnMemory.KilledEnemyTypeCounts;

    public void ResetSessionSpawnMemory(int seedOverride = 0) =>
        _sessionSpawnMemory.Reset(seedOverride == 0 ? null : seedOverride);

    public int GetSessionKilledEnemyCount() => _sessionSpawnMemory.KilledEnemyIds.Count;

    public bool IsEnemyKilledInSession(string? spawnKey) => _sessionSpawnMemory.IsEnemyKilled(spawnKey);

    public void MarkEnemyKilledInSession(string? spawnKey, string? enemyTypeId) =>
        _sessionSpawnMemory.MarkEnemyKilled(spawnKey, enemyTypeId);

    public int GetSessionKillCountByType(string? enemyTypeId) =>
        _sessionSpawnMemory.GetKillCountByType(enemyTypeId);

    public bool ShouldSpawnInSession(string spawnKey, bool isGuaranteed, float spawnChance) =>
        _sessionSpawnMemory.ShouldSpawn(spawnKey, isGuaranteed, spawnChance);

    public int RollSpawnVariantInSession(string spawnKey, int optionCount) =>
        _sessionSpawnMemory.RollSpawnVariant(spawnKey, optionCount);

    public static string? ResolveShardKeyForItem(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        return itemId.Trim().ToLowerInvariant() switch
        {
            "chalice_shard_1" => "shard_1",
            "chalice_shard_2" => "shard_2",
            "chalice_shard_3" => "shard_3",
            _ => null
        };
    }

    public static string? ResolveShardKeyForBoss(string? bossId)
    {
        if (string.IsNullOrWhiteSpace(bossId))
        {
            return null;
        }

        return bossId.Trim().ToLowerInvariant() switch
        {
            "horn" => "shard_1",
            "edrik" => "shard_2",
            "mother_of_rot" => "shard_3",
            _ => null
        };
    }

    public bool GrantChaliceShard(string? shardKey)
    {
        if (string.IsNullOrWhiteSpace(shardKey))
        {
            return false;
        }

        string normalized = shardKey.Trim().ToLowerInvariant();
        if (!GrantedShardIds.Add(normalized))
        {
            return false;
        }

        CollectedWorldPickups.Add($"shard:{normalized}");
        OwnedChaliceShards = Math.Max(OwnedChaliceShards, GrantedShardIds.Count);
        return true;
    }

    private static readonly Dictionary<string, Resource> _pinnedResources = new(StringComparer.Ordinal);

    private readonly Dictionary<string, ItemData> _itemCache = new(StringComparer.Ordinal);
    private bool _itemsScanned;
    private bool _eventBusConnected;
    private bool _questManagerConnected;
    private bool _finaleTransitionPending;
    private bool _sceneChangePending;
    public bool IsSceneChangePending => _sceneChangePending;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Ready()
    {
        if (SessionSpawnSeed == 0)
        {
            ResetSessionSpawnMemory();
        }
        ConnectEventBus();
        if (!_itemsScanned)
        {
            ScanItemsDirectory();
        }
        ScanLootTablesDirectory();
    }

    public override void _ExitTree()
    {
        DisconnectEventBus();
        _sceneChangePending = false;
        _pinnedResources.Clear();
        _itemCache.Clear();
        _itemsScanned = false;
        World.TestArena.ClearStaticCaches();
        DummyEnemy.ClearStaticCaches();
        EquipmentVisuals.ClearStaticCaches();
        HeroAnimator.ClearStaticCaches();
        NPC.MerchantNPC.ClearStaticCaches();
        EnemyProjectile.ClearStaticCaches();
        Combat.FlameProjectile.ClearStaticCaches();
        Combat.Skill_Dash.ClearStaticCaches();
        Combat.Skill_FlameStrike.ClearStaticCaches();
        Combat.Skill_MeleeCleave.ClearStaticCaches();
        Combat.Skill_OrdersCry.ClearStaticCaches();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public static T? GetOrLoadPinnedResource<T>(string path) where T : Resource
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        if (_pinnedResources.TryGetValue(path, out var cached) && IsInstanceValid(cached))
        {
            return cached as T;
        }

        if (!ResourceLoader.Exists(path))
        {
            return null;
        }

        var res = GD.Load<T>(path);
        if (res != null)
        {
            _pinnedResources[path] = res;
        }
        return res;
    }

    public static void PinResource(string key, Resource? res)
    {
        if (string.IsNullOrWhiteSpace(key) || res == null || !IsInstanceValid(res))
        {
            return;
        }
        _pinnedResources[key] = res;
    }

    public static PackedScene? GetOrLoadPinnedScene(string path) => GetOrLoadPinnedResource<PackedScene>(path);

    public static LootTable? LoadLootTable(string path)
    {
        var table = GetOrLoadPinnedResource<LootTable>(path);
        if (table?.Entries != null)
        {
            int entryIdx = 0;
            foreach (var entry in table.Entries)
            {
                if (entry == null || !IsInstanceValid(entry))
                {
                    entryIdx++;
                    continue;
                }

                string entryKey = !string.IsNullOrEmpty(entry.ResourcePath)
                    ? entry.ResourcePath
                    : $"__loot_entry_{path}_{entryIdx}";
                _pinnedResources[entryKey] = entry;
                entryIdx++;

                if (entry.Item != null && IsInstanceValid(entry.Item))
                {
                    if (!string.IsNullOrEmpty(entry.Item.ResourcePath))
                    {
                        _pinnedResources[entry.Item.ResourcePath] = entry.Item;
                    }
                    PinItemSubResources(entry.Item);
                }
            }
        }
        return table;
    }

    private static void PinItemSubResources(ItemData item)
    {
        if (item.Icon != null && IsInstanceValid(item.Icon))
        {
            string iconKey = !string.IsNullOrEmpty(item.Icon.ResourcePath)
                ? item.Icon.ResourcePath
                : $"__item_icon_{item.Id}_{item.Icon.GetInstanceId()}";
            _pinnedResources[iconKey] = item.Icon;
        }

        if (item.WorldVisual != null && IsInstanceValid(item.WorldVisual))
        {
            string wvKey = !string.IsNullOrEmpty(item.WorldVisual.ResourcePath)
                ? item.WorldVisual.ResourcePath
                : $"__item_wv_{item.Id}_{item.WorldVisual.GetInstanceId()}";
            _pinnedResources[wvKey] = item.WorldVisual;
        }

        if (item.GroundVisual != null && IsInstanceValid(item.GroundVisual))
        {
            string gvKey = !string.IsNullOrEmpty(item.GroundVisual.ResourcePath)
                ? item.GroundVisual.ResourcePath
                : $"__item_gv_{item.Id}_{item.GroundVisual.GetInstanceId()}";
            _pinnedResources[gvKey] = item.GroundVisual;
        }
    }

    public void ChangeSceneDeferred(string path)
    {
        if (_sceneChangePending || string.IsNullOrWhiteSpace(path) || !IsInsideTree())
        {
            return;
        }

        var packed = GetOrLoadPinnedScene(path);
        if (packed != null)
        {
            _sceneChangePending = true;
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            CallDeferred(MethodName.ClearPendingSceneChange);
        }
        else if (ResourceLoader.Exists(path))
        {
            _sceneChangePending = true;
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, path);
            CallDeferred(MethodName.ClearPendingSceneChange);
        }
    }

    private void ClearPendingSceneChange()
    {
        _sceneChangePending = false;
    }

    public void ClearPendingCutscene()
    {
        PendingCutsceneVideoPath = "";
        PendingCutsceneNextScenePath = "";
        PendingCutsceneNextSpawnMarker = "";
        PendingCutsceneRespawnZonePath = "";
        PendingCutsceneRespawnObeliskId = "";
    }

    public void PlayCutsceneAndTransition(
        string videoPath,
        string nextScenePath,
        string nextSpawnMarker = "",
        string respawnZonePath = "",
        string respawnObeliskId = "")
    {
        if (_sceneChangePending || string.IsNullOrWhiteSpace(nextScenePath) || !IsInsideTree())
        {
            return;
        }

        PendingCutsceneVideoPath = videoPath;
        PendingCutsceneNextScenePath = nextScenePath;
        PendingCutsceneNextSpawnMarker = nextSpawnMarker;
        PendingCutsceneRespawnZonePath = respawnZonePath;
        PendingCutsceneRespawnObeliskId = respawnObeliskId;
        ChangeSceneDeferred(CutscenePlayerPath);
    }

    private void ConnectEventBus()
    {
        if (!_eventBusConnected && EventBus.Instance != null)
        {
            _eventBusConnected = true;
            EventBus.Instance.EnemyKilled += OnEnemyKilled;
            EventBus.Instance.ItemPickedUp += OnItemPickedUp;
            EventBus.Instance.ItemEquipped += OnItemEquipped;
            EventBus.Instance.ZoneEntered += OnZoneEntered;
            EventBus.Instance.ObeliskActivated += OnObeliskActivated;
            EventBus.Instance.BossDefeated += OnBossDefeated;
            EventBus.Instance.LoreCollected += OnLoreCollected;
            EventBus.Instance.PlayerDied += OnPlayerDied;
        }

        if (!_questManagerConnected && QuestManager.Instance != null)
        {
            _questManagerConnected = true;
            QuestManager.Instance.FinaleTriggered += OnFinaleTriggered;
        }
    }

    private void DisconnectEventBus()
    {
        if (_eventBusConnected)
        {
            _eventBusConnected = false;
            if (EventBus.Instance != null && IsInstanceValid(EventBus.Instance))
            {
                EventBus.Instance.EnemyKilled -= OnEnemyKilled;
                EventBus.Instance.ItemPickedUp -= OnItemPickedUp;
                EventBus.Instance.ItemEquipped -= OnItemEquipped;
                EventBus.Instance.ZoneEntered -= OnZoneEntered;
                EventBus.Instance.ObeliskActivated -= OnObeliskActivated;
                EventBus.Instance.BossDefeated -= OnBossDefeated;
                EventBus.Instance.LoreCollected -= OnLoreCollected;
                EventBus.Instance.PlayerDied -= OnPlayerDied;
            }
        }

        if (_questManagerConnected)
        {
            _questManagerConnected = false;
            if (QuestManager.Instance != null && IsInstanceValid(QuestManager.Instance))
            {
                QuestManager.Instance.FinaleTriggered -= OnFinaleTriggered;
            }
        }
    }

    public ItemData? ResolveItemById(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        if (_itemCache.TryGetValue(itemId, out var cached) && IsInstanceValid(cached))
        {
            return cached;
        }

        string directPath = $"res://data/items/{itemId}.tres";
        if (ResourceLoader.Exists(directPath))
        {
            var direct = GetOrLoadPinnedResource<ItemData>(directPath);
            if (direct != null)
            {
                PinItemSubResources(direct);
                string key = string.IsNullOrEmpty(direct.Id) ? itemId : direct.Id;
                _itemCache[key] = direct;
                if (key == itemId)
                {
                    return direct;
                }
            }
        }

        if (!_itemsScanned)
        {
            ScanItemsDirectory();
        }

        return _itemCache.TryGetValue(itemId, out var found) && IsInstanceValid(found) ? found : null;
    }

    private void ScanItemsDirectory()
    {
        _itemsScanned = true;
        const string dirPath = "res://data/items";
        using var dir = DirAccess.Open(dirPath);
        if (dir == null)
        {
            return;
        }

        dir.ListDirBegin();
        while (true)
        {
            string fileName = dir.GetNext();
            if (string.IsNullOrEmpty(fileName))
            {
                break;
            }
            if (dir.CurrentIsDir())
            {
                continue;
            }

            string cleanName = fileName;
            if (cleanName.EndsWith(".tres.remap", StringComparison.OrdinalIgnoreCase))
            {
                cleanName = cleanName[..^".remap".Length];
            }

            if (!cleanName.EndsWith(".tres", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string fullPath = $"{dirPath}/{cleanName}";
            if (!ResourceLoader.Exists(fullPath))
            {
                continue;
            }

            var item = GetOrLoadPinnedResource<ItemData>(fullPath);
            if (item == null)
            {
                continue;
            }

            PinItemSubResources(item);
            string stem = System.IO.Path.GetFileNameWithoutExtension(cleanName);
            if (!string.IsNullOrEmpty(item.Id))
            {
                _itemCache[item.Id] = item;
            }
            _itemCache.TryAdd(stem, item);
        }
        dir.ListDirEnd();
    }

    private static void ScanLootTablesDirectory()
    {
        const string dirPath = "res://data/loot";
        using var dir = DirAccess.Open(dirPath);
        if (dir == null)
        {
            return;
        }

        dir.ListDirBegin();
        while (true)
        {
            string fileName = dir.GetNext();
            if (string.IsNullOrEmpty(fileName))
            {
                break;
            }
            if (dir.CurrentIsDir())
            {
                continue;
            }

            string cleanName = fileName;
            if (cleanName.EndsWith(".tres.remap", StringComparison.OrdinalIgnoreCase))
            {
                cleanName = cleanName[..^".remap".Length];
            }

            if (!cleanName.EndsWith(".tres", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string fullPath = $"{dirPath}/{cleanName}";
            if (ResourceLoader.Exists(fullPath))
            {
                LoadLootTable(fullPath);
            }
        }
        dir.ListDirEnd();
    }

    public void CaptureHeroState(HeroController? hero)
    {
        if (hero == null || !IsInstanceValid(hero))
        {
            return;
        }

        if (hero.Stats != null)
        {
            Level = hero.Stats.Level;
            Xp = hero.Stats.CurrentXp;
            AttributePoints = hero.Stats.AttributePoints;
            Strength = hero.Stats.Strength;
            Dexterity = hero.Stats.Dexterity;
            Intelligence = hero.Stats.Intelligence;
            Vitality = hero.Stats.Vitality;
        }

        if (hero.HealthComp != null)
        {
            CurrentHealth = hero.HealthComp.CurrentHealth;
        }

        if (hero.ResourceComp != null)
        {
            CurrentMana = hero.ResourceComp.CurrentResource;
        }

        if (hero.Inventory != null)
        {
            Gold = hero.Inventory.Gold;
            for (int i = 0; i < InventoryCapacity; i++)
            {
                var item = i < hero.Inventory.Capacity ? hero.Inventory.GetItem(i) : null;
                InventoryItemIds[i] = item != null ? ResolveEffectiveItemId(item) : null;
            }
        }

        if (hero.Equipment != null)
        {
            EquippedItemIds.Clear();
            foreach (var kvp in hero.Equipment.GetAllEquipped())
            {
                if (kvp.Value != null)
                {
                    string id = ResolveEffectiveItemId(kvp.Value);
                    if (!string.IsNullOrEmpty(id))
                    {
                        EquippedItemIds[kvp.Key] = id;
                    }
                }
            }
        }

        HasActiveHeroState = true;
    }

    private string ResolveEffectiveItemId(ItemData item)
    {
        if (!string.IsNullOrEmpty(item.Id))
        {
            _itemCache[item.Id] = item;
            return item.Id;
        }

        if (!string.IsNullOrEmpty(item.ResourcePath))
        {
            string stem = System.IO.Path.GetFileNameWithoutExtension(item.ResourcePath);
            if (!string.IsNullOrEmpty(stem))
            {
                _itemCache[stem] = item;
                return stem;
            }
        }

        return string.Empty;
    }

    public bool RestoreHeroState(HeroController? hero)
    {
        if (!HasActiveHeroState || hero == null || !IsInstanceValid(hero))
        {
            return false;
        }

        if (hero.Stats != null)
        {
            hero.Stats.SetState(Level, Xp, AttributePoints, Strength, Dexterity, Intelligence, Vitality);
        }

        if (hero.Equipment != null)
        {
            hero.Equipment.ClearAll();
            foreach (var kvp in EquippedItemIds)
            {
                var item = ResolveItemById(kvp.Value);
                if (item != null)
                {
                    if (!hero.Equipment.EquipToSlot(kvp.Key, item))
                    {
                        hero.Equipment.Equip(item);
                    }
                }
            }
        }

        if (hero.Inventory != null)
        {
            hero.Inventory.SetGold(Gold);
            hero.Inventory.ClearAll();
            int limit = Math.Min(InventoryCapacity, hero.Inventory.Capacity);
            for (int i = 0; i < limit; i++)
            {
                string? id = InventoryItemIds[i];
                if (!string.IsNullOrEmpty(id))
                {
                    var item = ResolveItemById(id);
                    if (item != null)
                    {
                        hero.Inventory.SetItem(i, item);
                    }
                }
            }
        }

        hero.UpdateEquipmentStats();

        if (hero.HealthComp != null)
        {
            float hp = CurrentHealth > 0.0f ? CurrentHealth : hero.HealthComp.MaxHealth;
            hero.HealthComp.SetCurrentHealth(hp);
        }

        if (hero.ResourceComp != null)
        {
            float mp = CurrentMana >= 0.0f ? CurrentMana : hero.ResourceComp.MaxResource;
            hero.ResourceComp.SetCurrentResource(mp);
        }

        EnsureHornShardPreserved(hero);
        QuestManager.Instance?.SyncRetroactiveProgress(hero);
        return true;
    }

    public bool IsGateOpened(string? gateId)
    {
        if (string.IsNullOrEmpty(gateId))
        {
            return false;
        }
        return OpenedGates.Contains(gateId) || CollectedWorldPickups.Contains($"gate:{gateId}");
    }

    public void MarkGateOpened(string gateId, bool autoSave = true)
    {
        if (string.IsNullOrEmpty(gateId))
        {
            return;
        }
        OpenedGates.Add(gateId);
        CollectedWorldPickups.Add($"gate:{gateId}");
        if (autoSave && IsInsideTree())
        {
            SaveSystem.Instance?.SaveGame();
        }
    }

    public void EnsureHornShardPreserved(HeroController? hero)
    {
        if (OwnedChaliceShards < 1 && !DefeatedBosses.Contains("horn"))
        {
            return;
        }

        GrantChaliceShard("shard_1");

        if (QuestManager.Instance?.IsQuestCompleted("quest_shard1") == true)
        {
            return;
        }

        bool hasInInv = (hero?.Inventory?.CountItemById("chalice_shard_1") ?? 0) > 0;
        if (!hasInInv)
        {
            foreach (string? id in InventoryItemIds)
            {
                if (id == "chalice_shard_1")
                {
                    hasInInv = true;
                    break;
                }
            }
        }
        if (!hasInInv)
        {
            foreach (string? id in StashItemIds)
            {
                if (id == "chalice_shard_1")
                {
                    hasInInv = true;
                    break;
                }
            }
        }
        if (hasInInv)
        {
            return;
        }

        var shard = ResolveItemById("chalice_shard_1");
        if (shard == null)
        {
            return;
        }

        if (hero?.Inventory != null && hero.Inventory.TryAddItem(shard))
        {
            CaptureHeroState(hero);
            return;
        }

        TryAddStashItem(shard);
    }

    public static string? ResolveFallbackSpawnMarker(Func<string, bool> markerExists, string? requestedMarker = null)
    {
        if (!string.IsNullOrEmpty(requestedMarker) && markerExists(requestedMarker))
        {
            return requestedMarker;
        }

        string[] fallbacks = { "obelisk_oakhaven", "SpawnFromAshgraves", "HeroSpawn" };
        for (int i = 0; i < fallbacks.Length; i++)
        {
            if (markerExists(fallbacks[i]))
            {
                return fallbacks[i];
            }
        }
        return null;
    }

    public void ApplyPendingSpawn(HeroController hero)
    {
        if (!IsInstanceValid(hero))
        {
            return;
        }

        if (PendingSpawnPosition.HasValue)
        {
            hero.GlobalPosition = PendingSpawnPosition.Value;
            hero.ResetPhysicsInterpolation();
            PendingSpawnPosition = null;
            PendingSpawnMarker = "";
            return;
        }

        if (!string.IsNullOrEmpty(PendingSpawnMarker))
        {
            Node? currentScene = GetTree().CurrentScene;
            Node3D? marker = currentScene?.FindChild(PendingSpawnMarker, true, false) as Node3D;
            if (marker == null || !IsInstanceValid(marker))
            {
                GD.PushWarning($"[GameManager] ApplyPendingSpawn: marker '{PendingSpawnMarker}' not found in '{currentScene?.Name ?? "null"}'; trying fallback spawn markers.");
                string? fallbackName = ResolveFallbackSpawnMarker(
                    name => currentScene?.FindChild(name, true, false) is Node3D node && IsInstanceValid(node),
                    PendingSpawnMarker);
                marker = !string.IsNullOrEmpty(fallbackName)
                    ? currentScene?.FindChild(fallbackName, true, false) as Node3D
                    : null;
            }

            if (marker != null && IsInstanceValid(marker))
            {
                if (marker is Marker3D)
                {
                    hero.GlobalPosition = marker.GlobalPosition;
                }
                else
                {
                    Vector3 offset = marker.GlobalTransform.Basis.Z.Normalized() * 2.4f;
                    hero.GlobalPosition = marker.GlobalPosition + offset;
                }
                hero.ResetPhysicsInterpolation();
            }
            PendingSpawnMarker = "";
        }
    }

    public void TransitionToZone(string scenePath, string spawnMarker) => TransitionToZone(scenePath, spawnMarker, null);

    public void TransitionToZone(string scenePath, string spawnMarker = "", HeroController? hero = null)
    {
        if (string.IsNullOrWhiteSpace(scenePath))
        {
            return;
        }

        if (IsSpectatorMode)
        {
            GD.PushWarning($"[GameManager] TransitionToZone('{scenePath}', '{spawnMarker}') blocked while IsSpectatorMode is active.");
            return;
        }

        if (_sceneChangePending)
        {
            GD.PushWarning($"[GameManager] TransitionToZone('{scenePath}', '{spawnMarker}') ignored while a scene change is already pending.");
            return;
        }

        hero ??= GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        if (hero != null && IsInstanceValid(hero))
        {
            CaptureHeroState(hero);
        }
        else if (!HasActiveHeroState && string.IsNullOrEmpty(spawnMarker) && string.IsNullOrEmpty(PendingSpawnMarker))
        {
            GD.PushWarning($"[GameManager] TransitionToZone('{scenePath}') invoked with null Hero and no HasActiveHeroState or spawnMarker.");
        }

        _finaleTransitionPending = false;
        Node? currentScene = GetTree().CurrentScene;
        string currentScenePath = currentScene?.SceneFilePath ?? CurrentZonePath;
        if (currentScene != null &&
            !string.IsNullOrEmpty(currentScenePath) &&
            string.Equals(currentScenePath, scenePath, StringComparison.OrdinalIgnoreCase) &&
            hero != null &&
            IsInstanceValid(hero))
        {
            if (!string.IsNullOrEmpty(spawnMarker))
            {
                Node3D? marker = currentScene.FindChild(spawnMarker, true, false) as Node3D;
                if (marker == null || !IsInstanceValid(marker))
                {
                    GD.PushWarning($"[GameManager] TransitionToZone: marker '{spawnMarker}' not found in '{currentScene.Name}'; trying fallback spawn markers.");
                    string? fallbackName = ResolveFallbackSpawnMarker(
                        name => currentScene.FindChild(name, true, false) is Node3D node && IsInstanceValid(node),
                        spawnMarker);
                    marker = !string.IsNullOrEmpty(fallbackName)
                        ? currentScene.FindChild(fallbackName, true, false) as Node3D
                        : null;
                }

                if (marker != null && IsInstanceValid(marker))
                {
                    if (marker is Marker3D)
                    {
                        hero.GlobalPosition = marker.GlobalPosition;
                    }
                    else
                    {
                        Vector3 offset = marker.GlobalTransform.Basis.Z.Normalized() * 2.4f;
                        hero.GlobalPosition = marker.GlobalPosition + offset;
                    }
                    hero.ResetPhysicsInterpolation();
                }
            }

            hero.CancelNavigation();
            if (currentScene.FindChild("IsoCameraRig", true, false) is IsoCamera isoCam)
            {
                isoCam.SnapToTarget();
            }

            PendingSpawnMarker = "";
            PendingSpawnPosition = null;
            World.RegionTrigger.ResolveAndApplyAtHero(currentScene, hero, suppressBanner: false);
            return;
        }

        PendingSpawnMarker = spawnMarker;
        PendingSpawnPosition = null;
        ChangeSceneDeferred(scenePath);
    }

    public void ResetNewGame()
    {
        HasActiveHeroState = false;
        _finaleTransitionPending = false;
        Level = 1;
        Xp = 0;
        AttributePoints = 0;
        Strength = 10;
        Dexterity = 10;
        Intelligence = 10;
        Vitality = 10;
        CurrentHealth = 100.0f;
        CurrentMana = 100.0f;
        Gold = 100;

        Array.Clear(InventoryItemIds, 0, InventoryItemIds.Length);
        EquippedItemIds.Clear();
        Array.Clear(StashItemIds, 0, StashItemIds.Length);

        ActivatedObelisks.Clear();
        ActivatedRegions.Clear();
        VisitedZones.Clear();
        LastRespawnObeliskId = "";
        LastRespawnZonePath = "res://scenes/world/ValgardOverworld.tscn";
        PendingSpawnMarker = "";
        PendingSpawnPosition = null;
        ClearPendingCutscene();
        CurrentZonePath = "";
        CurrentZoneId = "";
        SuppressNextAutoSave = false;
        PendingAutoSaveOnZoneEntered = false;
        IsSpectatorSession = false;
        IsSpectatorMode = false;
        CancelPendingDeathRespawn();

        DefeatedBosses.Clear();
        OwnedChaliceShards = 0;
        GrantedShardIds.Clear();
        CollectedLore.Clear();
        CollectedWorldPickups.Clear();
        OpenedGates.Clear();
        ResetSessionSpawnMemory();

        QuestManager.Instance?.ResetAllQuests();
        EmitSignal(SignalName.StashUpdated);
    }

    public void RespawnHeroAtLastAnchor(HeroController hero)
    {
        if (IsSpectatorMode || !IsInstanceValid(hero))
        {
            return;
        }
        _deathRespawnGeneration++;

        hero.ResetForRespawn();
        CurrentHealth = hero.HealthComp?.MaxHealth ?? 100.0f;
        CurrentMana = hero.ResourceComp?.MaxResource ?? 100.0f;
        CaptureHeroState(hero);

        Node? currentScene = GetTree().CurrentScene;
        string currentPath = currentScene?.SceneFilePath ?? CurrentZonePath;
        if (!string.IsNullOrEmpty(LastRespawnZonePath) &&
            !string.Equals(currentPath, LastRespawnZonePath, StringComparison.OrdinalIgnoreCase) &&
            ResourceLoader.Exists(LastRespawnZonePath))
        {
            PendingAutoSaveOnZoneEntered = true;
            TransitionToZone(LastRespawnZonePath, LastRespawnObeliskId, hero);
            return;
        }

        if (!string.IsNullOrEmpty(LastRespawnObeliskId))
        {
            Node3D? anchor = currentScene?.FindChild(LastRespawnObeliskId, true, false) as Node3D;
            if (anchor != null && IsInstanceValid(anchor))
            {
                hero.GlobalPosition = anchor is Marker3D
                    ? anchor.GlobalPosition
                    : anchor.GlobalPosition + new Vector3(0.0f, 0.0f, 2.2f);
                hero.ResetPhysicsInterpolation();
                hero.CancelNavigation();
                if (currentScene?.FindChild("IsoCameraRig", true, false) is IsoCamera isoCam)
                {
                    isoCam.SnapToTarget();
                }
                World.RegionTrigger.ResolveAndApplyAtHero(currentScene, hero, suppressBanner: true, forceRefreshMusic: true);
                SaveSystem.Instance?.SaveGame();
                return;
            }
        }

        Node3D? defaultSpawn = currentScene?.FindChild("HeroSpawn", true, false) as Node3D;
        hero.GlobalPosition = defaultSpawn != null ? defaultSpawn.GlobalPosition : new Vector3(0.0f, 0.0f, 4.0f);
        hero.ResetPhysicsInterpolation();
        hero.CancelNavigation();
        if (currentScene?.FindChild("IsoCameraRig", true, false) is IsoCamera isoCamFallback)
        {
            isoCamFallback.SnapToTarget();
        }
        World.RegionTrigger.ResolveAndApplyAtHero(currentScene, hero, suppressBanner: true, forceRefreshMusic: true);
        SaveSystem.Instance?.SaveGame();
    }

    public bool IsAnyModalUiOpen() => HeroController.IsModalUiOpen(GetTree());

    public ItemData? GetStashItem(int slot)
    {
        if (slot < 0 || slot >= StashCapacity)
        {
            return null;
        }

        return ResolveItemById(StashItemIds[slot]);
    }

    public int FindFirstEmptyStashSlot()
    {
        for (int i = 0; i < StashCapacity; i++)
        {
            if (string.IsNullOrEmpty(StashItemIds[i]))
            {
                return i;
            }
        }
        return -1;
    }

    public bool TryAddStashItem(ItemData? item)
    {
        if (item == null)
        {
            return false;
        }

        int slot = FindFirstEmptyStashSlot();
        if (slot == -1)
        {
            return false;
        }

        StashItemIds[slot] = ResolveEffectiveItemId(item);
        EmitSignal(SignalName.StashUpdated);
        return true;
    }

    public bool SetStashItem(int slot, ItemData? item)
    {
        if (slot < 0 || slot >= StashCapacity)
        {
            return false;
        }

        StashItemIds[slot] = item != null ? ResolveEffectiveItemId(item) : null;
        EmitSignal(SignalName.StashUpdated);
        return true;
    }

    public ItemData? RemoveStashItem(int slot)
    {
        if (slot < 0 || slot >= StashCapacity)
        {
            return null;
        }

        string? id = StashItemIds[slot];
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        StashItemIds[slot] = null;
        EmitSignal(SignalName.StashUpdated);
        return ResolveItemById(id);
    }

    public bool DepositFromHero(HeroController? hero, int invSlot)
    {
        if (hero?.Inventory == null)
        {
            return false;
        }

        ItemData? item = hero.Inventory.GetItem(invSlot);
        if (item == null || !TryAddStashItem(item))
        {
            return false;
        }

        hero.Inventory.RemoveItem(invSlot);
        CaptureHeroState(hero);
        if (IsInsideTree())
        {
            SaveSystem.Instance?.SaveGame();
        }
        return true;
    }

    public bool WithdrawToHero(HeroController? hero, int stashSlot)
    {
        if (hero?.Inventory == null)
        {
            return false;
        }

        ItemData? item = GetStashItem(stashSlot);
        if (item == null || !hero.Inventory.TryAddItem(item))
        {
            return false;
        }

        RemoveStashItem(stashSlot);
        CaptureHeroState(hero);
        if (IsInsideTree())
        {
            SaveSystem.Instance?.SaveGame();
        }
        return true;
    }

    private void OnEnemyKilled(string enemyTypeId, bool isBoss)
    {
        QuestManager.Instance?.OnEnemyKilled(enemyTypeId, isBoss);
    }

    private void OnItemPickedUp(string itemId)
    {
        string? shardKey = ResolveShardKeyForItem(itemId);
        if (shardKey != null)
        {
            GrantChaliceShard(shardKey);
        }
        var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        QuestManager.Instance?.OnItemPickedUp(itemId, hero);
    }

    private void OnItemEquipped(string itemId)
    {
        var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        QuestManager.Instance?.SyncRetroactiveProgress(hero);
    }

    private void OnZoneEntered(string zoneId)
    {
        _sceneChangePending = false;
        CurrentZoneId = zoneId;
        string scenePath = GetTree().CurrentScene?.SceneFilePath ?? "";
        if (!string.IsNullOrEmpty(scenePath))
        {
            CurrentZonePath = scenePath;
        }
        if (IsSpectatorMode)
        {
            PendingAutoSaveOnZoneEntered = false;
            SuppressNextAutoSave = false;
            return;
        }
        if (!string.IsNullOrEmpty(zoneId))
        {
            VisitedZones.Add(zoneId);
        }

        var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        QuestManager.Instance?.OnZoneEntered(zoneId, hero);

        bool isHub = string.Equals(zoneId, "hub_oakhaven", StringComparison.OrdinalIgnoreCase) ||
                     scenePath.EndsWith("HubOakhaven.tscn", StringComparison.OrdinalIgnoreCase);
        if (isHub && string.IsNullOrEmpty(LastRespawnObeliskId))
        {
            LastRespawnZonePath = ResourceLoader.Exists("res://scenes/world/ValgardOverworld.tscn")
                ? "res://scenes/world/ValgardOverworld.tscn"
                : scenePath;
            LastRespawnObeliskId = "SpawnFromAshgraves";
        }

        bool shouldAutoSave = isHub || PendingAutoSaveOnZoneEntered;
        PendingAutoSaveOnZoneEntered = false;

        if (SuppressNextAutoSave)
        {
            SuppressNextAutoSave = false;
        }
        else if (shouldAutoSave && !IsSpectatorMode)
        {
            SaveSystem.Instance?.SaveGame();
        }
    }

    private void OnObeliskActivated(string obeliskId, string regionId)
    {
        if (!string.IsNullOrEmpty(obeliskId))
        {
            ActivatedObelisks.Add(obeliskId);
            LastRespawnObeliskId = obeliskId;
        }
        string normalizedRegion = SaveSerializationHelper.NormalizeZoneId(regionId);
        if (!string.IsNullOrEmpty(normalizedRegion))
        {
            ActivatedRegions.Add(normalizedRegion);
        }

        string scenePath = GetTree().CurrentScene?.SceneFilePath ?? CurrentZonePath;
        if (!string.IsNullOrEmpty(scenePath))
        {
            LastRespawnZonePath = scenePath;
        }

        QuestManager.Instance?.OnObeliskActivated(normalizedRegion);
        SaveSystem.Instance?.SaveGame();
    }

    private void OnBossDefeated(string bossId)
    {
        bool isMorGul = false;
        if (!string.IsNullOrEmpty(bossId))
        {
            DefeatedBosses.Add(bossId);
            if (string.Equals(bossId, "mor_gul", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(bossId, "morgul", StringComparison.OrdinalIgnoreCase))
            {
                DefeatedBosses.Add("mor_gul");
                DefeatedBosses.Add("morgul");
                isMorGul = true;
            }
            string? shardKey = ResolveShardKeyForBoss(bossId);
            if (shardKey != null)
            {
                GrantChaliceShard(shardKey);
            }
        }

        QuestManager.Instance?.OnBossDefeated(bossId);
        if (isMorGul)
        {
            var hero = IsInsideTree() ? GetTree().GetFirstNodeInGroup("Hero") as HeroController : null;
            if (QuestManager.Instance != null &&
                QuestManager.Instance.IsQuestAccepted("quest_final") &&
                !QuestManager.Instance.IsQuestCompleted("quest_final"))
            {
                QuestManager.Instance.CompleteQuest("quest_final", hero);
            }
            TriggerEndingSequence(2.5f);
        }
        SaveSystem.Instance?.SaveGame();
    }

    private void OnFinaleTriggered()
    {
        TriggerEndingSequence(1.4f);
    }

    public void TriggerEndingSequence(float delaySeconds = 2.5f)
    {
        if (_finaleTransitionPending || !IsInsideTree())
        {
            return;
        }

        const string endingPath = "res://scenes/ui/EndingScreen.tscn";
        if (!ResourceLoader.Exists(endingPath))
        {
            return;
        }

        _finaleTransitionPending = true;
        var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        if (hero != null && IsInstanceValid(hero))
        {
            CaptureHeroState(hero);
        }

        // Ensure Continue / Respawn points back to safe Hub after victory
        if (ResourceLoader.Exists("res://scenes/world/ValgardOverworld.tscn"))
        {
            LastRespawnZonePath = "res://scenes/world/ValgardOverworld.tscn";
            LastRespawnObeliskId = ActivatedObelisks.Contains("obelisk_oakhaven")
                ? "obelisk_oakhaven"
                : "SpawnFromAshgraves";
        }

        UI.DebugCombatUI.ShowGlobalBanner(
            "MOR-GUL VANQUISHED!",
            "The Chalice of Aether Flame is restored — the Order's soul is free.",
            3.0f);

        SaveSystem.Instance?.SaveGame();

        var timer = GetTree().CreateTimer(Mathf.Max(0.1f, delaySeconds));
        timer.Timeout += () =>
        {
            if (!IsInstanceValid(this) || !_finaleTransitionPending || !IsInsideTree())
            {
                return;
            }
            _finaleTransitionPending = false;
            PendingSpawnMarker = "";
            PendingSpawnPosition = null;
            ChangeSceneDeferred(endingPath);
        };
    }

    public bool IsBossDefeated(string bossId)
    {
        if (string.IsNullOrEmpty(bossId))
        {
            return false;
        }
        if (DefeatedBosses.Contains(bossId))
        {
            return true;
        }
        if (string.Equals(bossId, "mor_gul", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(bossId, "morgul", StringComparison.OrdinalIgnoreCase))
        {
            return DefeatedBosses.Contains("mor_gul") || DefeatedBosses.Contains("morgul");
        }
        return false;
    }

    public bool IsObeliskActivated(string obeliskId) => !string.IsNullOrEmpty(obeliskId) && ActivatedObelisks.Contains(obeliskId);
    public bool IsRegionActivated(string regionId) => !string.IsNullOrEmpty(regionId) && ActivatedRegions.Contains(regionId);
    public int GetActivatedRegionCount() => ActivatedRegions.Count;
    public int GetActivatedObeliskCount() => ActivatedObelisks.Count;
    public int GetCollectedLoreCount() => CollectedLore.Count;

    private void OnLoreCollected(string loreId)
    {
        if (!string.IsNullOrEmpty(loreId))
        {
            CollectedLore.Add(loreId);
        }
    }

    private void OnPlayerDied()
    {
        if (!IsInsideTree() || IsSpectatorMode)
        {
            return;
        }

        int respawnGeneration = ++_deathRespawnGeneration;
        var timer = GetTree().CreateTimer(1.6f);
        timer.Timeout += () =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || IsSpectatorMode || respawnGeneration != _deathRespawnGeneration)
            {
                return;
            }
            var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
            if (hero != null && IsInstanceValid(hero) && hero.IsDead)
            {
                RespawnHeroAtLastAnchor(hero);
            }
        };
    }
}

public sealed class SessionSpawnMemory
{
    public int Seed { get; private set; }
    public HashSet<string> KilledEnemyIds { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> KilledEnemyTypeCounts { get; } = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _spawnRolls = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _spawnVariants = new(StringComparer.Ordinal);

    public void Reset(int? seedOverride = null)
    {
        KilledEnemyIds.Clear();
        KilledEnemyTypeCounts.Clear();
        _spawnRolls.Clear();
        _spawnVariants.Clear();

        if (seedOverride.HasValue && seedOverride.Value != 0)
        {
            Seed = seedOverride.Value;
            return;
        }

        string? envSeed = System.Environment.GetEnvironmentVariable("E2E_SPAWN_SEED");
        if (!string.IsNullOrWhiteSpace(envSeed) && int.TryParse(envSeed, out int parsed) && parsed != 0)
        {
            Seed = parsed;
            return;
        }

        Seed = Random.Shared.Next(1, int.MaxValue);
    }

    public bool IsEnemyKilled(string? spawnKey)
        => !string.IsNullOrEmpty(spawnKey) && KilledEnemyIds.Contains(spawnKey);

    public void MarkEnemyKilled(string? spawnKey, string? enemyTypeId)
    {
        if (!string.IsNullOrEmpty(spawnKey))
        {
            KilledEnemyIds.Add(spawnKey);
        }

        if (!string.IsNullOrWhiteSpace(enemyTypeId))
        {
            string key = enemyTypeId.Trim();
            KilledEnemyTypeCounts.TryGetValue(key, out int prev);
            KilledEnemyTypeCounts[key] = prev + 1;
        }
    }

    public int GetKillCountByType(string? enemyTypeId)
        => !string.IsNullOrWhiteSpace(enemyTypeId) &&
           KilledEnemyTypeCounts.TryGetValue(enemyTypeId.Trim(), out int count)
            ? count
            : 0;

    public bool ShouldSpawn(string spawnKey, bool isGuaranteed, float spawnChance)
    {
        if (IsEnemyKilled(spawnKey))
        {
            return false;
        }
        if (isGuaranteed || spawnChance >= 0.999f)
        {
            return true;
        }
        if (spawnChance <= 0.001f)
        {
            return false;
        }
        if (string.IsNullOrEmpty(spawnKey))
        {
            return true;
        }
        if (_spawnRolls.TryGetValue(spawnKey, out bool cached))
        {
            return cached;
        }
        if (Seed == 0)
        {
            Reset();
        }

        float roll01 = ComputeDeterministicUnitFloat(Seed, spawnKey);
        bool shouldSpawn = roll01 < Math.Clamp(spawnChance, 0.0f, 1.0f);
        _spawnRolls[spawnKey] = shouldSpawn;
        return shouldSpawn;
    }

    public int RollSpawnVariant(string spawnKey, int optionCount)
    {
        if (optionCount <= 1 || string.IsNullOrEmpty(spawnKey))
        {
            return 0;
        }
        if (_spawnVariants.TryGetValue(spawnKey, out int cached))
        {
            return Math.Clamp(cached, 0, optionCount - 1);
        }
        if (Seed == 0)
        {
            Reset();
        }

        uint hash = ComputeDeterministicHash(Seed ^ 0x517cc1b7, spawnKey);
        int idx = (int)(hash % (uint)optionCount);
        _spawnVariants[spawnKey] = idx;
        return idx;
    }

    private static uint ComputeDeterministicHash(int seed, string key)
    {
        unchecked
        {
            uint h = 2166136261u ^ (uint)seed;
            for (int i = 0; i < key.Length; i++)
            {
                h ^= key[i];
                h *= 16777619u;
            }
            h ^= h >> 16;
            h *= 0x85ebca6bu;
            h ^= h >> 13;
            return h;
        }
    }

    private static float ComputeDeterministicUnitFloat(int seed, string key)
    {
        uint h = ComputeDeterministicHash(seed, key);
        return (h & 0x00FFFFFFu) / 16777216.0f;
    }
}
