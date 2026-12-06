using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;
using Gravebound.Actors;
using Gravebound.Quests;

namespace Gravebound.Core;

public partial class SaveSystem : Node
{
    public const string DefaultSavePath = "user://save.json";

    public static SaveSystem? Instance { get; private set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public sealed class QuestSaveEntry
    {
        public string Id { get; set; } = "";
        public bool IsUnlocked { get; set; }
        public bool IsAccepted { get; set; }
        public bool IsCompleted { get; set; }
        public Dictionary<string, int> ObjectiveProgress { get; set; } = new();
    }

    public sealed class SaveData
    {
        public int Version { get; set; } = 1;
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

        public List<string?> InventoryItemIds { get; set; } = new();
        public Dictionary<int, string> EquippedItemIds { get; set; } = new();
        public List<string?> StashItemIds { get; set; } = new();

        public List<string> ActivatedObelisks { get; set; } = new();
        public List<string> ActivatedRegions { get; set; } = new();
        public List<string> VisitedZones { get; set; } = new();
        public string LastRespawnObeliskId { get; set; } = "";
        public string LastRespawnZonePath { get; set; } = "res://scenes/world/HubOakhaven.tscn";

        public List<string> DefeatedBosses { get; set; } = new();
        public int OwnedChaliceShards { get; set; } = 0;
        public List<string> CollectedLore { get; set; } = new();
        public List<string> CollectedWorldPickups { get; set; } = new();

        public string CurrentZonePath { get; set; } = "";
        public string CurrentZoneId { get; set; } = "";
        public float HeroPosX { get; set; }
        public float HeroPosY { get; set; }
        public float HeroPosZ { get; set; }

        public List<QuestSaveEntry> Quests { get; set; } = new();
    }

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

    public bool HasSaveFile() => HasSaveFile(DefaultSavePath);

    public bool HasSaveFile(string path)
    {
        return FileAccess.FileExists(path);
    }

    public bool DeleteSaveFile() => DeleteSaveFile(DefaultSavePath);

    public bool DeleteSaveFile(string path)
    {
        if (!FileAccess.FileExists(path))
        {
            return false;
        }

        string absPath = ProjectSettings.GlobalizePath(path);
        Error err = DirAccess.RemoveAbsolute(absPath);
        if (err != Error.Ok)
        {
            GD.PushWarning($"[SaveSystem] Failed to delete save file {absPath}: {err}");
            return false;
        }
        return true;
    }

    public string SerializeToJson()
    {
        var gm = GameManager.Instance;
        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as HeroController;
        if (gm != null && hero != null && IsInstanceValid(hero))
        {
            gm.CaptureHeroState(hero);
        }

        var data = new SaveData();
        if (gm != null)
        {
            data.Level = gm.Level;
            data.Xp = gm.Xp;
            data.AttributePoints = gm.AttributePoints;
            data.Strength = gm.Strength;
            data.Dexterity = gm.Dexterity;
            data.Intelligence = gm.Intelligence;
            data.Vitality = gm.Vitality;
            data.CurrentHealth = gm.CurrentHealth;
            data.CurrentMana = gm.CurrentMana;
            data.Gold = gm.Gold;

            data.InventoryItemIds = new List<string?>(gm.InventoryItemIds);
            data.EquippedItemIds = new Dictionary<int, string>(gm.EquippedItemIds);
            data.StashItemIds = new List<string?>(gm.StashItemIds);

            data.ActivatedObelisks = new List<string>(gm.ActivatedObelisks);
            data.ActivatedRegions = new List<string>(gm.ActivatedRegions);
            data.VisitedZones = new List<string>(gm.VisitedZones);
            data.LastRespawnObeliskId = gm.LastRespawnObeliskId;
            data.LastRespawnZonePath = gm.LastRespawnZonePath;

            data.DefeatedBosses = new List<string>(gm.DefeatedBosses);
            data.OwnedChaliceShards = gm.OwnedChaliceShards;
            data.CollectedLore = new List<string>(gm.CollectedLore);
            data.CollectedWorldPickups = new List<string>(gm.CollectedWorldPickups);

            string liveScenePath = GetTree()?.CurrentScene?.SceneFilePath ?? "";
            bool isWorldScene = !string.IsNullOrEmpty(liveScenePath) && liveScenePath.Contains("/world/");
            data.CurrentZonePath = isWorldScene
                ? liveScenePath
                : (!string.IsNullOrEmpty(gm.CurrentZonePath) ? gm.CurrentZonePath : "res://scenes/world/HubOakhaven.tscn");
            data.CurrentZoneId = gm.CurrentZoneId;
        }

        if (hero != null && IsInstanceValid(hero))
        {
            data.HeroPosX = hero.GlobalPosition.X;
            data.HeroPosY = hero.GlobalPosition.Y;
            data.HeroPosZ = hero.GlobalPosition.Z;
        }

        var qm = QuestManager.Instance;
        if (qm != null)
        {
            foreach (var q in qm.GetAllQuests())
            {
                var qEntry = new QuestSaveEntry
                {
                    Id = q.Id,
                    IsUnlocked = q.IsUnlocked,
                    IsAccepted = q.IsAccepted,
                    IsCompleted = q.IsCompleted
                };
                foreach (var obj in q.Objectives)
                {
                    qEntry.ObjectiveProgress[obj.Key] = obj.CurrentAmount;
                }
                data.Quests.Add(qEntry);
            }
        }

        return JsonSerializer.Serialize(data, JsonOptions);
    }

    public bool SaveGame(string path = DefaultSavePath)
    {
        try
        {
            string json = SerializeToJson();
            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
            if (file == null)
            {
                GD.PushWarning($"[SaveSystem] Failed to open {path} for writing: {FileAccess.GetOpenError()}");
                return false;
            }
            file.StoreString(json);
            return true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveSystem] SaveGame error: {ex.Message}");
            return false;
        }
    }

    public bool DeserializeFromJson(string json, bool changeScene = true)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        SaveData? data;
        try
        {
            data = JsonSerializer.Deserialize<SaveData>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveSystem] Invalid save JSON: {ex.Message}");
            return false;
        }

        if (data == null)
        {
            return false;
        }

        bool willChangeScene = changeScene && !string.IsNullOrEmpty(data.CurrentZonePath) && ResourceLoader.Exists(data.CurrentZonePath);

        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.ResetNewGame();
            gm.Level = Math.Max(1, data.Level);
            gm.Xp = Math.Max(0, data.Xp);
            gm.AttributePoints = Math.Max(0, data.AttributePoints);
            gm.Strength = Math.Max(1, data.Strength);
            gm.Dexterity = Math.Max(1, data.Dexterity);
            gm.Intelligence = Math.Max(1, data.Intelligence);
            gm.Vitality = Math.Max(1, data.Vitality);
            gm.CurrentHealth = data.CurrentHealth;
            gm.CurrentMana = data.CurrentMana;
            gm.Gold = Math.Max(0, data.Gold);

            for (int i = 0; i < GameManager.InventoryCapacity; i++)
            {
                gm.InventoryItemIds[i] = i < data.InventoryItemIds.Count ? data.InventoryItemIds[i] : null;
            }

            foreach (var kvp in data.EquippedItemIds)
            {
                if (!string.IsNullOrEmpty(kvp.Value))
                {
                    gm.EquippedItemIds[kvp.Key] = kvp.Value;
                }
            }

            for (int i = 0; i < GameManager.StashCapacity; i++)
            {
                gm.StashItemIds[i] = i < data.StashItemIds.Count ? data.StashItemIds[i] : null;
            }

            foreach (string s in data.ActivatedObelisks) gm.ActivatedObelisks.Add(s);
            foreach (string s in data.ActivatedRegions) gm.ActivatedRegions.Add(s);
            foreach (string s in data.VisitedZones) gm.VisitedZones.Add(s);
            gm.LastRespawnObeliskId = data.LastRespawnObeliskId ?? "";
            gm.LastRespawnZonePath = string.IsNullOrEmpty(data.LastRespawnZonePath)
                ? "res://scenes/world/HubOakhaven.tscn"
                : data.LastRespawnZonePath;

            foreach (string s in data.DefeatedBosses) gm.DefeatedBosses.Add(s);
            gm.OwnedChaliceShards = Math.Max(0, data.OwnedChaliceShards);
            foreach (string s in data.CollectedLore) gm.CollectedLore.Add(s);
            foreach (string s in data.CollectedWorldPickups) gm.CollectedWorldPickups.Add(s);

            gm.CurrentZonePath = data.CurrentZonePath ?? "";
            gm.CurrentZoneId = data.CurrentZoneId ?? "";
            gm.PendingSpawnPosition = new Vector3(data.HeroPosX, data.HeroPosY, data.HeroPosZ);
            gm.PendingSpawnMarker = "";
            gm.HasActiveHeroState = true;
            gm.SuppressNextAutoSave = willChangeScene;
        }

        var qm = QuestManager.Instance;
        if (qm != null)
        {
            foreach (var q in data.Quests)
            {
                qm.RestoreQuestState(q.Id, q.IsUnlocked, q.IsAccepted, q.IsCompleted, q.ObjectiveProgress);
            }
            qm.EmitSignal(QuestManager.SignalName.QuestsUpdated);
        }

        if (willChangeScene)
        {
            if (gm != null)
            {
                gm.ChangeSceneDeferred(data.CurrentZonePath!);
            }
            else
            {
                var packed = GameManager.GetOrLoadPinnedScene(data.CurrentZonePath!);
                if (packed != null)
                {
                    GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
                }
                else
                {
                    GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, data.CurrentZonePath!);
                }
            }
        }
        else
        {
            var hero = GetTree()?.GetFirstNodeInGroup("Hero") as HeroController;
            if (hero != null && IsInstanceValid(hero) && gm != null)
            {
                gm.RestoreHeroState(hero);
                gm.ApplyPendingSpawn(hero);
            }
        }

        return true;
    }

    public bool LoadGame(string path = DefaultSavePath, bool changeScene = true)
    {
        if (!FileAccess.FileExists(path))
        {
            return false;
        }

        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            return false;
        }

        string json = file.GetAsText();
        return DeserializeFromJson(json, changeScene);
    }
}
