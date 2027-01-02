using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Godot;
using Gravebound.Actors;
using Gravebound.Quests;

namespace Gravebound.Core;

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
    public int SchemaVersion { get; set; }
    public int Version { get; set; }
    public string SlotId { get; set; } = "";
    public string SlotName { get; set; } = "";
    public string SavedAtUtc { get; set; } = "";

    public int Level { get; set; } = 1;
    public int Xp { get; set; }
    public int AttributePoints { get; set; }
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
    public string LastRespawnZonePath { get; set; } = SaveSerializationHelper.DefaultStartZonePath;

    public List<string> DefeatedBosses { get; set; } = new();
    public int OwnedChaliceShards { get; set; }
    public List<string> CollectedLore { get; set; } = new();
    public List<string> CollectedWorldPickups { get; set; } = new();
    public List<string> OpenedGates { get; set; } = new();

    public string CurrentZonePath { get; set; } = "";
    public string CurrentZoneId { get; set; } = "";
    public bool HasHeroPosition { get; set; }
    public float HeroPosX { get; set; }
    public float HeroPosY { get; set; }
    public float HeroPosZ { get; set; }

    public List<QuestSaveEntry> Quests { get; set; } = new();
}

public sealed class SaveSlotMetadata
{
    public string SlotId { get; set; } = "";
    public string SlotName { get; set; } = "";
    public int SchemaVersion { get; set; }
    public string SavedAtUtc { get; set; } = "";
    public int Level { get; set; } = 1;
    public string CurrentZoneId { get; set; } = "";
    public string CurrentZoneDisplayName { get; set; } = "";
    public int ActivatedObeliskCount { get; set; }
    public int DefeatedBossCount { get; set; }
    public bool IsValid { get; set; }
    public bool IsCorrupt { get; set; }
    public string FilePath { get; set; } = "";
}

public static class SaveSerializationHelper
{
    public const int CurrentSchemaVersion = 2;
    public const string SavesDirectory = "user://saves";
    public const string LegacySavePath = "user://save.json";
    public const string DefaultFirstSlotId = "slot_1";
    public const string DefaultStartZonePath = "res://scenes/world/ValgardOverworld.tscn";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string NormalizeSlotId(string? rawSlotId)
    {
        if (string.IsNullOrWhiteSpace(rawSlotId))
        {
            return DefaultFirstSlotId;
        }

        string trimmed = rawSlotId.Trim().ToLowerInvariant();
        var sb = new StringBuilder(trimmed.Length);
        foreach (char c in trimmed)
        {
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
            {
                sb.Append(c);
            }
            else if (c == ' ')
            {
                sb.Append('_');
            }
        }

        string clean = sb.ToString().Trim('_', '-');
        if (string.IsNullOrEmpty(clean))
        {
            return DefaultFirstSlotId;
        }

        return clean.StartsWith("slot_", StringComparison.Ordinal) ? clean : $"slot_{clean}";
    }

    public static string GetSlotFilePath(string? slotId)
    {
        return $"{SavesDirectory}/{NormalizeSlotId(slotId)}.json";
    }

    public static string ResolveAutoSaveSlotId(
        string? explicitSlotId,
        string? activeSlotId,
        Func<string, bool> slotFileExists)
    {
        if (!string.IsNullOrWhiteSpace(explicitSlotId))
        {
            return NormalizeSlotId(explicitSlotId);
        }

        if (!string.IsNullOrWhiteSpace(activeSlotId))
        {
            return NormalizeSlotId(activeSlotId);
        }

        int index = 1;
        while (true)
        {
            string candidateId = $"slot_{index}";
            if (!slotFileExists(candidateId))
            {
                return candidateId;
            }
            index++;
        }
    }

    public static string SerializeSaveData(SaveData data)
    {
        data.SchemaVersion = CurrentSchemaVersion;
        data.Version = CurrentSchemaVersion;
        if (string.IsNullOrWhiteSpace(data.SavedAtUtc))
        {
            data.SavedAtUtc = DateTime.UtcNow.ToString("O");
        }
        return JsonSerializer.Serialize(data, JsonOptions);
    }

    public static bool TryParseSaveData(string? json, out SaveData? data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        SaveData? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<SaveData>(json, JsonOptions);
        }
        catch
        {
            return false;
        }

        if (parsed == null)
        {
            return false;
        }

        int schema = parsed.SchemaVersion > 0 ? parsed.SchemaVersion : parsed.Version;
        if (schema != CurrentSchemaVersion)
        {
            return false;
        }

        if (!float.IsFinite(parsed.CurrentHealth) ||
            !float.IsFinite(parsed.CurrentMana) ||
            !float.IsFinite(parsed.HeroPosX) ||
            !float.IsFinite(parsed.HeroPosY) ||
            !float.IsFinite(parsed.HeroPosZ))
        {
            return false;
        }

        parsed.SchemaVersion = CurrentSchemaVersion;
        parsed.Version = CurrentSchemaVersion;
        parsed.InventoryItemIds ??= new List<string?>();
        parsed.EquippedItemIds ??= new Dictionary<int, string>();
        parsed.StashItemIds ??= new List<string?>();
        parsed.ActivatedObelisks ??= new List<string>();
        parsed.ActivatedRegions ??= new List<string>();
        parsed.VisitedZones ??= new List<string>();
        parsed.DefeatedBosses ??= new List<string>();
        parsed.CollectedLore ??= new List<string>();
        parsed.CollectedWorldPickups ??= new List<string>();
        parsed.OpenedGates ??= new List<string>();
        parsed.Quests ??= new List<QuestSaveEntry>();

        data = parsed;
        return true;
    }

    public static SaveSlotMetadata ExtractMetadata(string slotId, string filePath, string? json)
    {
        string normalizedId = NormalizeSlotId(slotId);
        if (!TryParseSaveData(json, out SaveData? data) || data == null)
        {
            return new SaveSlotMetadata
            {
                SlotId = normalizedId,
                SlotName = normalizedId,
                SchemaVersion = 0,
                SavedAtUtc = "",
                Level = 1,
                CurrentZoneId = "",
                CurrentZoneDisplayName = "Corrupted Save",
                ActivatedObeliskCount = 0,
                DefeatedBossCount = 0,
                IsValid = false,
                IsCorrupt = true,
                FilePath = filePath
            };
        }

        string effectiveId = string.IsNullOrWhiteSpace(data.SlotId) ? normalizedId : NormalizeSlotId(data.SlotId);
        string displayName = string.IsNullOrWhiteSpace(data.SlotName) ? effectiveId : data.SlotName.Trim();

        return new SaveSlotMetadata
        {
            SlotId = effectiveId,
            SlotName = displayName,
            SchemaVersion = data.SchemaVersion,
            SavedAtUtc = data.SavedAtUtc ?? "",
            Level = Math.Max(1, data.Level),
            CurrentZoneId = NormalizeZoneId(data.CurrentZoneId),
            CurrentZoneDisplayName = GetZoneDisplayName(data.CurrentZoneId, data.CurrentZonePath),
            ActivatedObeliskCount = data.ActivatedObelisks.Count,
            DefeatedBossCount = CountDefeatedBosses(data.DefeatedBosses),
            IsValid = true,
            IsCorrupt = false,
            FilePath = filePath
        };
    }

    public static string NormalizeZoneId(string? zoneId)
    {
        if (string.IsNullOrWhiteSpace(zoneId))
        {
            return "";
        }

        string trimmed = zoneId.Trim().ToLowerInvariant();
        return trimmed switch
        {
            "deadwood_road" => "deadwood_forest",
            "highlands" => "valgard_highlands",
            "oakhaven" => "hub_oakhaven",
            "catacombs" => "lost_catacombs",
            "necropolis" => "obsidian_necropolis",
            _ => trimmed
        };
    }

    public static int CountDefeatedBosses(IEnumerable<string>? defeatedBosses)
    {
        if (defeatedBosses == null)
        {
            return 0;
        }

        bool horn = false;
        bool morgul = false;
        int otherCount = 0;
        var seenOthers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string boss in defeatedBosses)
        {
            if (string.IsNullOrWhiteSpace(boss)) continue;
            if (string.Equals(boss, "horn", StringComparison.OrdinalIgnoreCase))
            {
                horn = true;
            }
            else if (string.Equals(boss, "mor_gul", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(boss, "morgul", StringComparison.OrdinalIgnoreCase))
            {
                morgul = true;
            }
            else if (seenOthers.Add(boss))
            {
                otherCount++;
            }
        }

        return (horn ? 1 : 0) + (morgul ? 1 : 0) + otherCount;
    }

    public static string GetZoneDisplayName(string? zoneId, string? zonePath)
    {
        string id = NormalizeZoneId(zoneId);
        if (string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(zonePath))
        {
            if (zonePath.EndsWith("PrologueTower.tscn", StringComparison.OrdinalIgnoreCase)) id = "prologue_tower";
            else if (zonePath.EndsWith("ValgardOverworld.tscn", StringComparison.OrdinalIgnoreCase)) id = "ashgraves";
            else if (zonePath.EndsWith("HighlandBarrow.tscn", StringComparison.OrdinalIgnoreCase)) id = "highland_barrow";
            else if (zonePath.EndsWith("HubOakhaven.tscn", StringComparison.OrdinalIgnoreCase)) id = "hub_oakhaven";
            else if (zonePath.EndsWith("Ashgraves.tscn", StringComparison.OrdinalIgnoreCase)) id = "ashgraves";
            else if (zonePath.EndsWith("LostCatacombs.tscn", StringComparison.OrdinalIgnoreCase)) id = "lost_catacombs";
            else if (zonePath.EndsWith("Act2_Cragpass.tscn", StringComparison.OrdinalIgnoreCase)) id = "whispering_woods";
            else if (zonePath.EndsWith("Act3_Rotmire.tscn", StringComparison.OrdinalIgnoreCase)) id = "rotmire";
            else if (zonePath.EndsWith("ObsidianNecropolis.tscn", StringComparison.OrdinalIgnoreCase)) id = "obsidian_necropolis";
            else if (zonePath.EndsWith("TestArena.tscn", StringComparison.OrdinalIgnoreCase)) id = "test_arena";
        }

        return id switch
        {
            "prologue_tower" => "Black Tower Crypts",
            "hub_oakhaven" => "Oakhaven Bastion",
            "ashgraves" => "The Ashgraves",
            "deadwood_forest" => "Deadwood Forest",
            "valgard_highlands" => "Valgard Highlands",
            "highland_barrow" => "Highland Barrow",
            "whispering_woods" => "The Whispering Woods & Cragpass",
            "catacombs_foothills" => "Catacombs Foothills",
            "rotmire" => "The Rotmire",
            "necropolis_ridge" => "Obsidian Ridge",
            "lost_catacombs" => "The Lost Catacombs",
            "obsidian_necropolis" => "The Obsidian Necropolis",
            "test_arena" => "Training Arena",
            _ => string.IsNullOrEmpty(id) ? "Valgard" : id
        };
    }

    public static DateTime ParseSavedAtUtc(string? savedAtUtc)
    {
        if (!string.IsNullOrWhiteSpace(savedAtUtc) &&
            DateTime.TryParse(savedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime parsed))
        {
            return parsed;
        }
        return DateTime.MinValue;
    }
}

public partial class SaveSystem : Node
{
    public const int CurrentSchemaVersion = SaveSerializationHelper.CurrentSchemaVersion;
    public const string SavesDirectory = SaveSerializationHelper.SavesDirectory;
    public const string DefaultSavePath = SaveSerializationHelper.LegacySavePath;

    public static SaveSystem? Instance { get; private set; }

    public string ActiveSlotId { get; private set; } = "";
    public string ActiveSlotName { get; private set; } = "";
    public string SavesDirectoryOverride { get; set; } = "";
    private bool _loggedSpectatorAutoSaveSkip;

    public void ResetActiveSlot()
    {
        ActiveSlotId = "";
        ActiveSlotName = "";
        _loggedSpectatorAutoSaveSkip = false;
    }

    public string GetActiveSavesDirectory()
    {
        if (!string.IsNullOrWhiteSpace(SavesDirectoryOverride))
        {
            return SavesDirectoryOverride.TrimEnd('/');
        }
        string? envDir = System.Environment.GetEnvironmentVariable("E2E_SAVE_DIR");
        if (!string.IsNullOrWhiteSpace(envDir))
        {
            return envDir.TrimEnd('/');
        }
        return SavesDirectory;
    }

    private string GetActiveSlotFilePath(string? slotId)
    {
        return $"{GetActiveSavesDirectory()}/{SaveSerializationHelper.NormalizeSlotId(slotId)}.json";
    }

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Ready()
    {
        EnsureSavesDirectory();
        CleanupLegacySaveFile();
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void EnsureSavesDirectory()
    {
        string absDir = ProjectSettings.GlobalizePath(GetActiveSavesDirectory());
        if (!Directory.Exists(absDir))
        {
            Directory.CreateDirectory(absDir);
        }
    }

    public bool CleanupLegacySaveFile()
    {
        if (!Godot.FileAccess.FileExists(DefaultSavePath))
        {
            return false;
        }

        string absPath = ProjectSettings.GlobalizePath(DefaultSavePath);
        try
        {
            if (File.Exists(absPath))
            {
                File.Delete(absPath);
                return true;
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveSystem] Failed to remove legacy save {absPath}: {ex.Message}");
        }
        return false;
    }

    public bool HasValidSaveSlot()
    {
        return GetMostRecentValidSlot() != null;
    }

    public bool HasSaveFile() => HasValidSaveSlot();

    public bool HasSaveFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path == DefaultSavePath)
        {
            return HasValidSaveSlot();
        }
        if (!Godot.FileAccess.FileExists(path))
        {
            return false;
        }
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
        if (file == null) return false;
        return SaveSerializationHelper.TryParseSaveData(file.GetAsText(), out _);
    }

    public List<SaveSlotMetadata> ListSaveSlots()
    {
        EnsureSavesDirectory();
        CleanupLegacySaveFile();

        var slots = new List<SaveSlotMetadata>();
        string activeDir = GetActiveSavesDirectory();
        string absDir = ProjectSettings.GlobalizePath(activeDir);
        if (!Directory.Exists(absDir))
        {
            return slots;
        }

        foreach (string absFile in Directory.GetFiles(absDir, "slot_*.json", SearchOption.TopDirectoryOnly))
        {
            string fileName = Path.GetFileName(absFile);
            string slotId = Path.GetFileNameWithoutExtension(fileName);
            string resPath = $"{activeDir}/{fileName}";

            string? json = null;
            try
            {
                json = File.ReadAllText(absFile, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[SaveSystem] Could not read slot {absFile}: {ex.Message}");
            }

            slots.Add(SaveSerializationHelper.ExtractMetadata(slotId, resPath, json));
        }

        slots.Sort((a, b) =>
        {
            if (a.IsValid != b.IsValid)
            {
                return a.IsValid ? -1 : 1;
            }
            int dateCmp = SaveSerializationHelper.ParseSavedAtUtc(b.SavedAtUtc)
                .CompareTo(SaveSerializationHelper.ParseSavedAtUtc(a.SavedAtUtc));
            if (dateCmp != 0)
            {
                return dateCmp;
            }
            return string.Compare(a.SlotId, b.SlotId, StringComparison.OrdinalIgnoreCase);
        });

        return slots;
    }

    public Godot.Collections.Array<Godot.Collections.Dictionary> ListSaveSlotsAsDicts()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (var s in ListSaveSlots())
        {
            result.Add(new Godot.Collections.Dictionary
            {
                ["SlotId"] = s.SlotId,
                ["SlotName"] = s.SlotName,
                ["SchemaVersion"] = s.SchemaVersion,
                ["SavedAtUtc"] = s.SavedAtUtc,
                ["Level"] = s.Level,
                ["CurrentZoneId"] = s.CurrentZoneId,
                ["CurrentZoneDisplayName"] = s.CurrentZoneDisplayName,
                ["ActivatedObeliskCount"] = s.ActivatedObeliskCount,
                ["DefeatedBossCount"] = s.DefeatedBossCount,
                ["IsValid"] = s.IsValid,
                ["IsCorrupt"] = s.IsCorrupt,
                ["FilePath"] = s.FilePath
            });
        }
        return result;
    }

    public string CreateNewSlotId(string slotName, bool resetGameState = false)
    {
        return CreateNewSlot(slotName, resetGameState).SlotId;
    }

    public SaveSlotMetadata? GetMostRecentValidSlot()
    {
        foreach (var slot in ListSaveSlots())
        {
            if (slot.IsValid && !slot.IsCorrupt)
            {
                return slot;
            }
        }
        return null;
    }

    public SaveSlotMetadata CreateNewSlot(string? slotName, bool resetGameState = false, string? targetSlotId = null)
    {
        EnsureSavesDirectory();
        CleanupLegacySaveFile();

        string newSlotId;
        int index = 1;
        if (!string.IsNullOrWhiteSpace(targetSlotId))
        {
            newSlotId = SaveSerializationHelper.NormalizeSlotId(targetSlotId);
        }
        else
        {
            while (true)
            {
                string candidateId = $"slot_{index}";
                string candidateAbs = ProjectSettings.GlobalizePath(GetActiveSlotFilePath(candidateId));
                if (!File.Exists(candidateAbs))
                {
                    break;
                }
                index++;
            }
            newSlotId = $"slot_{index}";
        }

        string resolvedName = string.IsNullOrWhiteSpace(slotName) ? $"Graveborn {index}" : slotName.Trim();

        if (resetGameState)
        {
            GameManager.Instance?.ResetNewGame();
        }

        ActiveSlotId = newSlotId;
        ActiveSlotName = resolvedName;
        _loggedSpectatorAutoSaveSkip = false;

        var initialData = new SaveData
        {
            SchemaVersion = CurrentSchemaVersion,
            Version = CurrentSchemaVersion,
            SlotId = newSlotId,
            SlotName = resolvedName,
            SavedAtUtc = DateTime.UtcNow.ToString("O"),
            LastRespawnZonePath = SaveSerializationHelper.DefaultStartZonePath,
            CurrentZonePath = SaveSerializationHelper.DefaultStartZonePath,
            CurrentZoneId = "ashgraves",
            HasHeroPosition = false
        };

        string json = SaveSerializationHelper.SerializeSaveData(initialData);
        string slotPath = GetActiveSlotFilePath(newSlotId);
        WriteJsonAtomically(slotPath, json);
        return SaveSerializationHelper.ExtractMetadata(newSlotId, slotPath, json);
    }

    public bool DeleteSlot(string slotId)
    {
        if (string.IsNullOrWhiteSpace(slotId))
        {
            return false;
        }

        string normalized = SaveSerializationHelper.NormalizeSlotId(slotId);
        string slotPath = GetActiveSlotFilePath(normalized);
        string absPath = ProjectSettings.GlobalizePath(slotPath);
        string absTmp = absPath + ".tmp";

        bool deleted = false;
        try
        {
            if (File.Exists(absTmp))
            {
                File.Delete(absTmp);
            }
            if (File.Exists(absPath))
            {
                File.Delete(absPath);
                deleted = true;
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveSystem] Failed to delete slot {normalized}: {ex.Message}");
            return false;
        }

        if (string.Equals(ActiveSlotId, normalized, StringComparison.OrdinalIgnoreCase))
        {
            ActiveSlotId = "";
            ActiveSlotName = "";
        }

        return deleted;
    }

    public bool DeleteSaveFile()
    {
        bool any = CleanupLegacySaveFile();
        if (!string.IsNullOrWhiteSpace(ActiveSlotId))
        {
            any |= DeleteSlot(ActiveSlotId);
        }
        return any;
    }

    public bool DeleteSaveFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }
        if (path == DefaultSavePath)
        {
            return CleanupLegacySaveFile();
        }
        if (!path.StartsWith("user://", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return DeleteSlot(path);
        }

        string absPath = ProjectSettings.GlobalizePath(path);
        if (!File.Exists(absPath))
        {
            return false;
        }
        try
        {
            File.Delete(absPath);
            return true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveSystem] Failed to delete save file {absPath}: {ex.Message}");
            return false;
        }
    }

    public string SerializeToJson()
    {
        string targetId = string.IsNullOrWhiteSpace(ActiveSlotId)
            ? SaveSerializationHelper.DefaultFirstSlotId
            : SaveSerializationHelper.NormalizeSlotId(ActiveSlotId);
        string targetName = string.IsNullOrWhiteSpace(ActiveSlotName) ? "Graveborn 1" : ActiveSlotName;
        var data = BuildSaveData(targetId, targetName);
        return SaveSerializationHelper.SerializeSaveData(data);
    }

    private SaveData BuildSaveData(string slotId, string slotName)
    {
        var gm = GameManager.Instance;
        var hero = IsInsideTree() ? GetTree()?.GetFirstNodeInGroup("Hero") as HeroController : null;
        if (gm != null && hero != null && IsInstanceValid(hero))
        {
            gm.CaptureHeroState(hero);
        }

        var data = new SaveData
        {
            SchemaVersion = CurrentSchemaVersion,
            Version = CurrentSchemaVersion,
            SlotId = slotId,
            SlotName = slotName,
            SavedAtUtc = DateTime.UtcNow.ToString("O")
        };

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
            data.LastRespawnZonePath = string.IsNullOrEmpty(gm.LastRespawnZonePath)
                ? SaveSerializationHelper.DefaultStartZonePath
                : gm.LastRespawnZonePath;

            data.DefeatedBosses = new List<string>(gm.DefeatedBosses);
            data.OwnedChaliceShards = gm.OwnedChaliceShards;
            data.CollectedLore = new List<string>(gm.CollectedLore);

            var pickupSet = new HashSet<string>(gm.CollectedWorldPickups, StringComparer.Ordinal);
            var gateSet = new HashSet<string>(gm.OpenedGates, StringComparer.Ordinal);
            foreach (string pickup in pickupSet)
            {
                if (pickup.StartsWith("gate:", StringComparison.Ordinal) && pickup.Length > 5)
                {
                    gateSet.Add(pickup[5..]);
                }
            }
            foreach (string gate in gateSet)
            {
                pickupSet.Add($"gate:{gate}");
            }
            data.CollectedWorldPickups = new List<string>(pickupSet);
            data.OpenedGates = new List<string>(gateSet);

            string liveScenePath = IsInsideTree() ? (GetTree()?.CurrentScene?.SceneFilePath ?? "") : "";
            bool isWorldScene = !string.IsNullOrEmpty(liveScenePath) && liveScenePath.Contains("/world/", StringComparison.OrdinalIgnoreCase);
            data.CurrentZonePath = isWorldScene
                ? liveScenePath
                : (!string.IsNullOrEmpty(gm.CurrentZonePath) ? gm.CurrentZonePath : SaveSerializationHelper.DefaultStartZonePath);
            data.CurrentZoneId = !string.IsNullOrEmpty(gm.CurrentZoneId)
                ? gm.CurrentZoneId
                : (data.CurrentZonePath.EndsWith("HubOakhaven.tscn", StringComparison.OrdinalIgnoreCase) ? "hub_oakhaven" : "ashgraves");
        }

        if (hero != null && IsInstanceValid(hero))
        {
            data.HasHeroPosition = true;
            data.HeroPosX = hero.GlobalPosition.X;
            data.HeroPosY = hero.GlobalPosition.Y;
            data.HeroPosZ = hero.GlobalPosition.Z;
        }
        else
        {
            data.HasHeroPosition = false;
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

        return data;
    }

    public bool SaveActiveSlot() => SaveGame(null);

    public bool SaveGame(string? slotId = null)
    {
        if (GameManager.Instance?.IsSpectatorMode == true)
        {
            return false;
        }
        if (GameManager.Instance?.IsSpectatorSession == true &&
            string.IsNullOrWhiteSpace(slotId) &&
            string.IsNullOrWhiteSpace(ActiveSlotId))
        {
            if (!_loggedSpectatorAutoSaveSkip)
            {
                _loggedSpectatorAutoSaveSkip = true;
                GD.PushWarning("[SaveSystem] Auto-save skipped: Spectator session has no active save slot. Open Pause -> Save / Load Slots to save progress.");
            }
            return false;
        }

        try
        {
            EnsureSavesDirectory();
            CleanupLegacySaveFile();

            string targetSlotId = SaveSerializationHelper.ResolveAutoSaveSlotId(
                slotId,
                ActiveSlotId,
                candidateId => File.Exists(ProjectSettings.GlobalizePath(GetActiveSlotFilePath(candidateId))));

            string targetName = ResolveSlotNameForSave(targetSlotId);
            ActiveSlotId = targetSlotId;
            ActiveSlotName = targetName;
            _loggedSpectatorAutoSaveSkip = false;

            var data = BuildSaveData(targetSlotId, targetName);
            string json = SaveSerializationHelper.SerializeSaveData(data);
            string slotPath = GetActiveSlotFilePath(targetSlotId);
            return WriteJsonAtomically(slotPath, json);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveSystem] SaveGame error: {ex.Message}");
            return false;
        }
    }

    private string ResolveSlotNameForSave(string normalizedSlotId)
    {
        if (string.Equals(ActiveSlotId, normalizedSlotId, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(ActiveSlotName))
        {
            return ActiveSlotName;
        }

        string slotPath = GetActiveSlotFilePath(normalizedSlotId);
        string absPath = ProjectSettings.GlobalizePath(slotPath);
        if (File.Exists(absPath))
        {
            try
            {
                string existingJson = File.ReadAllText(absPath, Encoding.UTF8);
                var meta = SaveSerializationHelper.ExtractMetadata(normalizedSlotId, slotPath, existingJson);
                if (meta.IsValid && !string.IsNullOrWhiteSpace(meta.SlotName))
                {
                    return meta.SlotName;
                }
            }
            catch
            {
                // fallback below
            }
        }

        if (normalizedSlotId.StartsWith("slot_", StringComparison.Ordinal) &&
            int.TryParse(normalizedSlotId[5..], out int num) && num > 0)
        {
            return $"Graveborn {num}";
        }
        return normalizedSlotId;
    }

    private static bool WriteJsonAtomically(string resPath, string json)
    {
        string absPath = ProjectSettings.GlobalizePath(resPath);
        string? dir = Path.GetDirectoryName(absPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tmpPath = absPath + ".tmp";
        File.WriteAllText(tmpPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tmpPath, absPath, overwrite: true);
        return true;
    }

    public bool DeserializeFromJson(string json, bool changeScene = true)
    {
        if (!SaveSerializationHelper.TryParseSaveData(json, out SaveData? data) || data == null)
        {
            GD.PushWarning("[SaveSystem] Rejected invalid or incompatible save JSON.");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(data.SlotId))
        {
            ActiveSlotId = SaveSerializationHelper.NormalizeSlotId(data.SlotId);
            ActiveSlotName = string.IsNullOrWhiteSpace(data.SlotName) ? ActiveSlotId : data.SlotName.Trim();
        }

        return ApplySaveData(data, changeScene);
    }

    private bool ApplySaveData(SaveData data, bool changeScene)
    {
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

            foreach (string s in data.ActivatedObelisks)
            {
                if (!string.IsNullOrEmpty(s)) gm.ActivatedObelisks.Add(s);
            }
            foreach (string s in data.ActivatedRegions)
            {
                string normalized = SaveSerializationHelper.NormalizeZoneId(s);
                if (!string.IsNullOrEmpty(normalized)) gm.ActivatedRegions.Add(normalized);
            }
            foreach (string s in data.VisitedZones)
            {
                string normalized = SaveSerializationHelper.NormalizeZoneId(s);
                if (!string.IsNullOrEmpty(normalized)) gm.VisitedZones.Add(normalized);
            }
            gm.LastRespawnObeliskId = data.LastRespawnObeliskId ?? "";
            gm.LastRespawnZonePath = string.IsNullOrEmpty(data.LastRespawnZonePath)
                ? SaveSerializationHelper.DefaultStartZonePath
                : data.LastRespawnZonePath;

            foreach (string s in data.DefeatedBosses)
            {
                if (string.IsNullOrEmpty(s)) continue;
                gm.DefeatedBosses.Add(s);
                string? bossShardKey = GameManager.ResolveShardKeyForBoss(s);
                if (bossShardKey != null)
                {
                    gm.GrantedShardIds.Add(bossShardKey);
                    gm.CollectedWorldPickups.Add($"shard:{bossShardKey}");
                }
            }
            gm.OwnedChaliceShards = Math.Max(0, data.OwnedChaliceShards);
            foreach (string s in data.CollectedLore)
            {
                if (!string.IsNullOrEmpty(s)) gm.CollectedLore.Add(s);
            }
            foreach (string s in data.CollectedWorldPickups)
            {
                if (string.IsNullOrEmpty(s)) continue;
                gm.CollectedWorldPickups.Add(s);
                if (s.StartsWith("gate:", StringComparison.Ordinal) && s.Length > 5)
                {
                    gm.OpenedGates.Add(s[5..]);
                }
                else if (s.StartsWith("shard:", StringComparison.Ordinal) && s.Length > 6)
                {
                    gm.GrantedShardIds.Add(s[6..]);
                }
            }
            if (gm.OwnedChaliceShards >= 1 && gm.GrantedShardIds.Count == 0)
            {
                gm.GrantedShardIds.Add("shard_1");
                gm.CollectedWorldPickups.Add("shard:shard_1");
            }
            gm.OwnedChaliceShards = Math.Max(gm.OwnedChaliceShards, gm.GrantedShardIds.Count);
            foreach (string gateId in data.OpenedGates)
            {
                if (string.IsNullOrEmpty(gateId)) continue;
                gm.OpenedGates.Add(gateId);
                gm.CollectedWorldPickups.Add($"gate:{gateId}");
            }

            gm.CurrentZonePath = data.CurrentZonePath ?? "";
            gm.CurrentZoneId = SaveSerializationHelper.NormalizeZoneId(data.CurrentZoneId);

            if (data.HasHeroPosition)
            {
                float heroY = data.HeroPosY;
                if ((data.CurrentZonePath ?? "").EndsWith("ValgardOverworld.tscn", StringComparison.OrdinalIgnoreCase))
                {
                    float groundY = World.TerrainBuilder.SampleHeight(data.HeroPosX, data.HeroPosZ);
                    if (!float.IsFinite(heroY) || Mathf.Abs(heroY - groundY) > 1.5f)
                    {
                        heroY = groundY + 0.05f;
                    }
                }
                gm.PendingSpawnPosition = new Vector3(data.HeroPosX, heroY, data.HeroPosZ);
                gm.PendingSpawnMarker = "";
            }
            else
            {
                gm.PendingSpawnPosition = null;
                gm.PendingSpawnMarker = "HeroSpawn";
            }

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

        SceneTree? tree = IsInsideTree() ? GetTree() : null;
        if (tree != null)
        {
            tree.Paused = false;
        }

        if (willChangeScene)
        {
            if (gm != null)
            {
                gm.ChangeSceneDeferred(data.CurrentZonePath!);
            }
            else if (tree != null)
            {
                var packed = GameManager.GetOrLoadPinnedScene(data.CurrentZonePath!);
                if (packed != null)
                {
                    tree.CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
                }
                else
                {
                    tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, data.CurrentZonePath!);
                }
            }
        }
        else if (tree != null)
        {
            var hero = tree.GetFirstNodeInGroup("Hero") as HeroController;
            if (hero != null && IsInstanceValid(hero) && gm != null)
            {
                gm.RestoreHeroState(hero);
                gm.ApplyPendingSpawn(hero);
                hero.CancelNavigation();
                if (tree.CurrentScene?.FindChild("IsoCameraRig", true, false) is IsoCamera isoCam)
                {
                    isoCam.SnapToTarget();
                }
                World.RegionTrigger.ResolveAndApplyAtHero(tree.CurrentScene, hero, suppressBanner: true, forceRefreshMusic: true);
                RefreshGatesInScene(tree.CurrentScene);
            }
            else if (gm != null)
            {
                gm.EnsureHornShardPreserved(null);
                QuestManager.Instance?.SyncRetroactiveProgress(null);
            }
        }

        return true;
    }

    private static void RefreshGatesInScene(Node? root)
    {
        if (root == null) return;
        foreach (Node child in root.GetChildren())
        {
            if (child is World.EmberGate gate)
            {
                gate.RefreshStateFromGameManager();
            }
            if (child.GetChildCount() > 0)
            {
                RefreshGatesInScene(child);
            }
        }
    }

    public bool LoadSlot(string slotId, bool changeScene = true)
    {
        if (string.IsNullOrWhiteSpace(slotId))
        {
            return false;
        }

        string normalized = SaveSerializationHelper.NormalizeSlotId(slotId);
        string slotPath = GetActiveSlotFilePath(normalized);
        string absPath = ProjectSettings.GlobalizePath(slotPath);
        if (!File.Exists(absPath))
        {
            return false;
        }

        string json;
        try
        {
            json = File.ReadAllText(absPath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SaveSystem] Failed to read slot {normalized}: {ex.Message}");
            return false;
        }

        if (!SaveSerializationHelper.TryParseSaveData(json, out SaveData? data) || data == null)
        {
            GD.PushWarning($"[SaveSystem] Corrupt or incompatible save in slot {normalized}; load aborted without altering state.");
            return false;
        }

        ActiveSlotId = normalized;
        ActiveSlotName = string.IsNullOrWhiteSpace(data.SlotName) ? normalized : data.SlotName.Trim();
        return ApplySaveData(data, changeScene);
    }

    public bool LoadGame(string? slotOrPath = null, bool changeScene = true)
    {
        if (string.IsNullOrWhiteSpace(slotOrPath) || slotOrPath == DefaultSavePath)
        {
            var recent = GetMostRecentValidSlot();
            if (recent == null)
            {
                return false;
            }
            return LoadSlot(recent.SlotId, changeScene);
        }

        if (!slotOrPath.StartsWith("user://", StringComparison.OrdinalIgnoreCase) &&
            !slotOrPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return LoadSlot(slotOrPath, changeScene);
        }

        if (!Godot.FileAccess.FileExists(slotOrPath))
        {
            return false;
        }

        using var file = Godot.FileAccess.Open(slotOrPath, Godot.FileAccess.ModeFlags.Read);
        if (file == null)
        {
            return false;
        }

        string json = file.GetAsText();
        return DeserializeFromJson(json, changeScene);
    }
}

