using System;
using System.Collections.Generic;
using Gravebound.Core;
using Gravebound.UI;
using Gravebound.World;
using Xunit;

namespace Gravebound.Tests;

public class SaveAndWorldMapTests
{
    [Fact]
    public void SaveData_RoundTrip_PreservesAllPlayerWorldAndGateFields()
    {
        var original = new SaveData
        {
            SlotId = "slot_2",
            SlotName = "Sir Aldric",
            SavedAtUtc = "2026-12-07T01:15:00.0000000Z",
            Level = 7,
            Xp = 1420,
            AttributePoints = 5,
            Strength = 22,
            Dexterity = 16,
            Intelligence = 14,
            Vitality = 19,
            CurrentHealth = 185.5f,
            CurrentMana = 92.25f,
            Gold = 845,
            InventoryItemIds = new List<string?> { "sword_iron", null, "potion_health" },
            EquippedItemIds = new Dictionary<int, string>
            {
                [0] = "enchanted_iron_sword",
                [3] = "armor_riveted_plate",
                [8] = "ring_of_flame"
            },
            StashItemIds = new List<string?> { "ashbloom", "chalice_shard_1" },
            ActivatedObelisks = new List<string> { "obelisk_ashgraves", "obelisk_oakhaven", "obelisk_catacombs" },
            ActivatedRegions = new List<string> { "ashgraves", "oakhaven", "catacombs" },
            VisitedZones = new List<string> { "ashgraves", "hub_oakhaven", "lost_catacombs" },
            LastRespawnObeliskId = "obelisk_catacombs",
            LastRespawnZonePath = "res://scenes/world/LostCatacombs.tscn",
            DefeatedBosses = new List<string> { "horn" },
            OwnedChaliceShards = 1,
            CollectedLore = new List<string> { "lore_1", "lore_2", "lore_3" },
            CollectedWorldPickups = new List<string> { "ashbloom_1", "gate:ember_gate_necropolis" },
            OpenedGates = new List<string> { "ember_gate_necropolis" },
            CurrentZonePath = "res://scenes/world/ObsidianNecropolis.tscn",
            CurrentZoneId = "obsidian_necropolis",
            HasHeroPosition = true,
            HeroPosX = 12.5f,
            HeroPosY = 0.25f,
            HeroPosZ = -18.75f,
            Quests = new List<QuestSaveEntry>
            {
                new()
                {
                    Id = "quest_shard1",
                    IsUnlocked = true,
                    IsAccepted = true,
                    IsCompleted = true,
                    ObjectiveProgress = new Dictionary<string, int> { ["defeat_horn"] = 1, ["collect_chalice_shard_1"] = 1 }
                }
            }
        };

        string json = SaveSerializationHelper.SerializeSaveData(original);
        bool parsedOk = SaveSerializationHelper.TryParseSaveData(json, out SaveData? restored);

        Assert.True(parsedOk);
        Assert.NotNull(restored);
        Assert.Equal(SaveSerializationHelper.CurrentSchemaVersion, restored!.SchemaVersion);
        Assert.Equal("slot_2", restored.SlotId);
        Assert.Equal("Sir Aldric", restored.SlotName);
        Assert.Equal(7, restored.Level);
        Assert.Equal(1420, restored.Xp);
        Assert.Equal(5, restored.AttributePoints);
        Assert.Equal(22, restored.Strength);
        Assert.Equal(16, restored.Dexterity);
        Assert.Equal(14, restored.Intelligence);
        Assert.Equal(19, restored.Vitality);
        Assert.Equal(185.5f, restored.CurrentHealth, 3);
        Assert.Equal(92.25f, restored.CurrentMana, 3);
        Assert.Equal(845, restored.Gold);
        Assert.Equal(new string?[] { "sword_iron", null, "potion_health" }, restored.InventoryItemIds);
        Assert.Equal("ring_of_flame", restored.EquippedItemIds[8]);
        Assert.Equal(new string?[] { "ashbloom", "chalice_shard_1" }, restored.StashItemIds);
        Assert.Equal(3, restored.ActivatedObelisks.Count);
        Assert.Equal("obelisk_catacombs", restored.LastRespawnObeliskId);
        Assert.Equal("res://scenes/world/LostCatacombs.tscn", restored.LastRespawnZonePath);
        Assert.Contains("horn", restored.DefeatedBosses);
        Assert.Equal(1, restored.OwnedChaliceShards);
        Assert.Equal(3, restored.CollectedLore.Count);
        Assert.Contains("ember_gate_necropolis", restored.OpenedGates);
        Assert.Equal("res://scenes/world/ObsidianNecropolis.tscn", restored.CurrentZonePath);
        Assert.Equal("obsidian_necropolis", restored.CurrentZoneId);
        Assert.True(restored.HasHeroPosition);
        Assert.Equal(12.5f, restored.HeroPosX, 3);
        Assert.Equal(0.25f, restored.HeroPosY, 3);
        Assert.Equal(-18.75f, restored.HeroPosZ, 3);
        Assert.Single(restored.Quests);
        Assert.True(restored.Quests[0].IsCompleted);
        Assert.Equal(1, restored.Quests[0].ObjectiveProgress["defeat_horn"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{}")]
    [InlineData("{ not valid json")]
    [InlineData("{\"Version\": 1, \"Level\": 3, \"CurrentZonePath\": \"res://scenes/world/Ashgraves.tscn\"}")]
    [InlineData("{\"SchemaVersion\": 1, \"Level\": 3}")]
    public void TryParseSaveData_RejectsEmptyCorruptAndLegacyV1Json(string? invalidJson)
    {
        bool ok = SaveSerializationHelper.TryParseSaveData(invalidJson, out SaveData? data);

        Assert.False(ok);
        Assert.Null(data);
    }

    [Fact]
    public void ExtractMetadata_ValidSave_DeduplicatesMorGulAliasesAndFormatsZone()
    {
        var data = new SaveData
        {
            SlotId = "slot_3",
            SlotName = "Valkyrie",
            SavedAtUtc = "2026-12-07T02:00:00Z",
            Level = 10,
            CurrentZoneId = "obsidian_necropolis",
            CurrentZonePath = "res://scenes/world/ObsidianNecropolis.tscn",
            ActivatedObelisks = new List<string> { "obelisk_ashgraves", "obelisk_oakhaven", "obelisk_catacombs", "obelisk_necropolis" },
            DefeatedBosses = new List<string> { "horn", "mor_gul", "morgul" }
        };

        string json = SaveSerializationHelper.SerializeSaveData(data);
        SaveSlotMetadata meta = SaveSerializationHelper.ExtractMetadata("slot_3", "user://saves/slot_3.json", json);

        Assert.True(meta.IsValid);
        Assert.False(meta.IsCorrupt);
        Assert.Equal("slot_3", meta.SlotId);
        Assert.Equal("Valkyrie", meta.SlotName);
        Assert.Equal(10, meta.Level);
        Assert.Equal("The Obsidian Necropolis", meta.CurrentZoneDisplayName);
        Assert.Equal(4, meta.ActivatedObeliskCount);
        Assert.Equal(2, meta.DefeatedBossCount);
    }

    [Fact]
    public void ExtractMetadata_CorruptSave_MarksCorruptAndInvalid()
    {
        SaveSlotMetadata meta = SaveSerializationHelper.ExtractMetadata(
            "slot_9",
            "user://saves/slot_9.json",
            "corrupted{{{payload");

        Assert.False(meta.IsValid);
        Assert.True(meta.IsCorrupt);
        Assert.Equal("slot_9", meta.SlotId);
        Assert.Equal("Corrupted Save", meta.CurrentZoneDisplayName);
    }

    [Theory]
    [InlineData("1", "user://saves/slot_1.json")]
    [InlineData("slot_2", "user://saves/slot_2.json")]
    [InlineData("My Hero!", "user://saves/slot_my_hero.json")]
    public void GetSlotFilePath_NormalizesSlotIdsConsistently(string rawId, string expectedPath)
    {
        Assert.Equal(expectedPath, SaveSerializationHelper.GetSlotFilePath(rawId));
    }

    [Fact]
    public void SaveData_DefaultLastRespawnZonePath_MatchesAshgravesStartZone()
    {
        var fresh = new SaveData();
        Assert.Equal("res://scenes/world/ValgardOverworld.tscn", fresh.LastRespawnZonePath);
        Assert.False(fresh.HasHeroPosition);
    }

    [Fact]
    public void WorldMapHotspotEvaluator_MapAspectRatio_MatchesExactGameMapDimensions()
    {
        Assert.Equal(7708.0f / 4300.0f, WorldMapHotspotEvaluator.MapAspectRatio, 5);
        Assert.Equal(7, WorldMapHotspotEvaluator.DefaultHotspots.Count);
    }

    [Theory]
    [InlineData("ashgraves", 0.078f, 0.572f, 0.188f, 0.617f, true)]
    [InlineData("hub_oakhaven", 0.595f, 0.635f, 0.724f, 0.683f, true)]
    [InlineData("lost_catacombs", 0.458f, 0.714f, 0.592f, 0.760f, true)]
    [InlineData("obsidian_necropolis", 0.596f, 0.071f, 0.757f, 0.121f, true)]
    [InlineData("whispering_woods", 0.182f, 0.211f, 0.387f, 0.258f, false)]
    [InlineData("deadwood_forest", 0.319f, 0.635f, 0.442f, 0.692f, true)]
    [InlineData("rotmire", 0.788f, 0.876f, 0.894f, 0.921f, false)]
    public void WorldMapHotspotEvaluator_HasExactNormalizedRibbonCoordinates(
        string zoneId,
        float expectedLeft,
        float expectedTop,
        float expectedRight,
        float expectedBottom,
        bool expectedTravelable)
    {
        WorldMapHotspotSpec? found = null;
        foreach (var h in WorldMapHotspotEvaluator.DefaultHotspots)
        {
            if (h.ZoneId == zoneId)
            {
                found = h;
                break;
            }
        }

        Assert.NotNull(found);
        Assert.Equal(expectedLeft, found!.AnchorLeft, 3);
        Assert.Equal(expectedTop, found.AnchorTop, 3);
        Assert.Equal(expectedRight, found.AnchorRight, 3);
        Assert.Equal(expectedBottom, found.AnchorBottom, 3);
        Assert.Equal(expectedTravelable, found.IsTravelableRegion);
    }

    [Fact]
    public void WorldMapHotspotEvaluator_EvaluatesCurrentTravelableLockedAndUnchartedStates()
    {
        var obelisks = new HashSet<string> { "obelisk_ashgraves", "obelisk_oakhaven" };
        var byZone = new Dictionary<string, WorldMapHotspotSpec>();
        foreach (var h in WorldMapHotspotEvaluator.DefaultHotspots)
        {
            byZone[h.ZoneId] = h;
        }

        Assert.Equal(WorldMapHotspotState.Current,
            WorldMapHotspotEvaluator.EvaluateState(byZone["hub_oakhaven"], "hub_oakhaven", obelisks));
        Assert.False(WorldMapHotspotEvaluator.CanFastTravel(byZone["hub_oakhaven"], "hub_oakhaven", obelisks));

        Assert.Equal(WorldMapHotspotState.Travelable,
            WorldMapHotspotEvaluator.EvaluateState(byZone["ashgraves"], "hub_oakhaven", obelisks));
        Assert.True(WorldMapHotspotEvaluator.CanFastTravel(byZone["ashgraves"], "hub_oakhaven", obelisks));

        Assert.Equal(WorldMapHotspotState.Locked,
            WorldMapHotspotEvaluator.EvaluateState(byZone["deadwood_forest"], "hub_oakhaven", obelisks));
        Assert.False(WorldMapHotspotEvaluator.CanFastTravel(byZone["deadwood_forest"], "hub_oakhaven", obelisks));

        var withDeadwood = new HashSet<string>(obelisks) { "obelisk_deadwood" };
        Assert.Equal(WorldMapHotspotState.Travelable,
            WorldMapHotspotEvaluator.EvaluateState(byZone["deadwood_forest"], "hub_oakhaven", withDeadwood));
        Assert.True(WorldMapHotspotEvaluator.CanFastTravel(byZone["deadwood_forest"], "hub_oakhaven", withDeadwood));

        Assert.Equal(WorldMapHotspotState.Current,
            WorldMapHotspotEvaluator.EvaluateState(byZone["deadwood_forest"], "deadwood_road", withDeadwood));

        Assert.Equal(WorldMapHotspotState.Locked,
            WorldMapHotspotEvaluator.EvaluateState(byZone["lost_catacombs"], "hub_oakhaven", obelisks));
        Assert.False(WorldMapHotspotEvaluator.CanFastTravel(byZone["lost_catacombs"], "hub_oakhaven", obelisks));

        Assert.Equal(WorldMapHotspotState.Uncharted,
            WorldMapHotspotEvaluator.EvaluateState(byZone["rotmire"], "hub_oakhaven", obelisks));
        Assert.False(WorldMapHotspotEvaluator.CanFastTravel(byZone["rotmire"], "hub_oakhaven", obelisks));
    }

    [Fact]
    public void ResolveAutoSaveSlotId_WhenActiveSlotEmptyAndSlot1Exists_AllocatesNextUnusedSlot()
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "slot_1" };

        string resolved = SaveSerializationHelper.ResolveAutoSaveSlotId(
            explicitSlotId: null,
            activeSlotId: "",
            slotFileExists: id => existing.Contains(id));

        Assert.Equal("slot_2", resolved);
    }

    [Fact]
    public void ResolveAutoSaveSlotId_RespectsExplicitAndActiveAndFallsBackToSlot1WhenEmpty()
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "slot_1", "slot_2" };

        Assert.Equal("slot_1", SaveSerializationHelper.ResolveAutoSaveSlotId("slot_1", "slot_2", id => existing.Contains(id)));
        Assert.Equal("slot_2", SaveSerializationHelper.ResolveAutoSaveSlotId(null, "slot_2", id => existing.Contains(id)));
        Assert.Equal("slot_3", SaveSerializationHelper.ResolveAutoSaveSlotId(null, "", id => existing.Contains(id)));
        Assert.Equal("slot_1", SaveSerializationHelper.ResolveAutoSaveSlotId(null, "", _ => false));
    }

    [Theory]
    [InlineData(true, 1, 1, "horn", true, "", false, "", false, true)]
    [InlineData(true, 1, 0, "horn", true, "", false, "", false, false)]
    [InlineData(true, 1, 1, "horn", false, "", false, "", false, false)]
    [InlineData(true, 0, 0, "horn", true, "", false, "quest_rotmire_relics", true, true)]
    [InlineData(true, 0, 0, "horn", true, "", false, "quest_rotmire_relics", false, false)]
    [InlineData(true, 0, 0, "", false, "quest_wake", true, "", false, true)]
    [InlineData(true, 0, 0, "", false, "quest_wake", false, "", false, false)]
    [InlineData(false, 1, 0, "horn", true, "", false, "", false, true)]
    [InlineData(false, 0, 0, "", false, "", false, "", false, true)]
    public void EmberGate_EvaluateUnlockConditions_EnforcesStrictAndAndOrModes(
        bool requireAll,
        int requiredShards,
        int ownedShards,
        string requiredBoss,
        bool isBossDefeated,
        string requiredCompletedQuest,
        bool isQuestCompleted,
        string requiredAcceptedQuest,
        bool isQuestAccepted,
        bool expected)
    {
        bool actual = EmberGate.EvaluateUnlockConditions(
            requireAll,
            requiredShards,
            ownedShards,
            requiredBoss,
            isBossDefeated,
            requiredCompletedQuest,
            isQuestCompleted,
            requiredAcceptedQuest,
            isQuestAccepted);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void EmberGate_FormatLockedText_HandlesNonShardAndMalformedStringsSafely()
    {
        Assert.Equal("Speak with Elder Olgerd first.",
            EmberGate.FormatLockedText("Speak with Elder Olgerd first.", 0, 0, "Fallback"));
        Assert.Equal("Bastion Postern",
            EmberGate.FormatLockedText("Sealed by the Ember Gate — Requires {0} Chalice Shard ({1}/{0})", 0, 0, "Bastion Postern"));
        Assert.Equal("Requires 2 Shards (1/2)",
            EmberGate.FormatLockedText("Requires {0} Shards ({1}/{0})", 2, 1, "Fallback"));
        Assert.Equal("Bad {2} format",
            EmberGate.FormatLockedText("Bad {2} format", 1, 0, "Fallback"));
    }

    [Theory]
    [InlineData(true, "horn", true, 1, 1, true)]
    [InlineData(true, "horn", true, 1, 0, false)]
    [InlineData(true, "horn", false, 1, 1, false)]
    [InlineData(false, "horn", true, 1, 0, true)]
    [InlineData(false, "", false, 0, 0, true)]
    public void ZoneEntrance_EvaluateUnlockConditions_EnforcesStrictAndAndOrModes(
        bool requireAll,
        string requiredBoss,
        bool isBossDefeated,
        int requiredShards,
        int ownedShards,
        bool expected)
    {
        Assert.Equal(expected, ZoneEntrance.EvaluateUnlockConditions(
            requireAll, requiredBoss, isBossDefeated, requiredShards, ownedShards));
    }

    [Fact]
    public void GameManager_ResolveShardKeys_MapBossAndItemSourcesIdempotently()
    {
        Assert.Equal("shard_1", GameManager.ResolveShardKeyForItem("chalice_shard_1"));
        Assert.Equal("shard_2", GameManager.ResolveShardKeyForItem("chalice_shard_2"));
        Assert.Equal("shard_3", GameManager.ResolveShardKeyForItem("chalice_shard_3"));
        Assert.Null(GameManager.ResolveShardKeyForItem("potion_health"));

        Assert.Equal("shard_1", GameManager.ResolveShardKeyForBoss("horn"));
        Assert.Equal("shard_2", GameManager.ResolveShardKeyForBoss("edrik"));
        Assert.Equal("shard_3", GameManager.ResolveShardKeyForBoss("mother_of_rot"));
        Assert.Null(GameManager.ResolveShardKeyForBoss("mor_gul"));
    }

    [Fact]
    public void WorldMapHotspotEvaluator_DynamicCounters_ReflectActiveSceneScope()
    {
        static bool RefZoneScenesExist(string path) =>
            path is "res://scenes/world/ValgardOverworld.tscn"
                 or "res://scenes/world/LostCatacombs.tscn"
                 or "res://scenes/world/ObsidianNecropolis.tscn";

        Assert.Equal(5, WorldMapHotspotEvaluator.GetActiveObeliskCount(RefZoneScenesExist));
        Assert.Equal(1, WorldMapHotspotEvaluator.GetActiveShardCount(RefZoneScenesExist));
        Assert.Equal(2, WorldMapHotspotEvaluator.GetActiveShardCount(p =>
            RefZoneScenesExist(p) || p == "res://scenes/world/Act2_Cragpass.tscn"));
        Assert.Equal(3, WorldMapHotspotEvaluator.GetActiveShardCount(p =>
            RefZoneScenesExist(p) || p == "res://scenes/world/Act2_Cragpass.tscn" || p == "res://scenes/world/Act3_Rotmire.tscn"));
    }

    [Theory]
    [InlineData("deadwood_road", "deadwood_forest", "Deadwood Forest")]
    [InlineData("deadwood_forest", "deadwood_forest", "Deadwood Forest")]
    [InlineData("oakhaven", "hub_oakhaven", "Oakhaven Bastion")]
    [InlineData("hub_oakhaven", "hub_oakhaven", "Oakhaven Bastion")]
    [InlineData("catacombs", "lost_catacombs", "The Lost Catacombs")]
    [InlineData("necropolis", "obsidian_necropolis", "The Obsidian Necropolis")]
    [InlineData("whispering_woods", "whispering_woods", "The Whispering Woods & Cragpass")]
    public void SaveSerializationHelper_NormalizeZoneIdAndGetZoneDisplayName_MapLegacyAndCanonicalIds(
        string rawZoneId,
        string expectedNormalized,
        string expectedDisplayName)
    {
        Assert.Equal(expectedNormalized, SaveSerializationHelper.NormalizeZoneId(rawZoneId));
        Assert.Equal(expectedDisplayName, SaveSerializationHelper.GetZoneDisplayName(rawZoneId, null));
    }

    [Fact]
    public void SaveData_LargeInventoryAndFullEquipment_PreservesAllSlotsAndWorldState()
    {
        var inventory = new List<string?>(GameManager.InventoryCapacity);
        for (int i = 0; i < GameManager.InventoryCapacity; i++)
        {
            inventory.Add(i < 28 ? $"item_id_{i:00}" : null);
        }

        var original = new SaveData
        {
            SlotId = "slot_45",
            SlotName = "Graveborn 48",
            SavedAtUtc = "2026-12-28T21:19:17.5588880Z",
            Level = 15,
            Xp = 410,
            AttributePoints = 2,
            Strength = 34,
            Dexterity = 22,
            Intelligence = 16,
            Vitality = 28,
            CurrentHealth = 420.0f,
            CurrentMana = 140.0f,
            Gold = 1467,
            InventoryItemIds = inventory,
            EquippedItemIds = new Dictionary<int, string>
            {
                [0] = "sword_obsidian",
                [1] = "shield_aegis_oakhaven",
                [2] = "helm_plate",
                [3] = "armor_riveted_plate",
                [4] = "gloves_plate",
                [5] = "boots_plate",
                [8] = "ring_of_flame"
            },
            ActivatedObelisks = new List<string>
            {
                "obelisk_ashgraves", "obelisk_deadwood", "obelisk_oakhaven", "obelisk_catacombs"
            },
            DefeatedBosses = new List<string> { "horn", "mor_gul", "morgul" },
            OwnedChaliceShards = 1,
            OpenedGates = new List<string>
            {
                "oakhaven_ne_gate", "oakhaven_south_postern", "obsidian_ridge_ward", "ember_gate_necropolis"
            },
            CurrentZonePath = "res://scenes/world/ValgardOverworld.tscn",
            CurrentZoneId = "hub_oakhaven",
            HasHeroPosition = true,
            HeroPosX = 174.0f,
            HeroPosY = 1.1f,
            HeroPosZ = -7.6f,
            Quests = new List<QuestSaveEntry>
            {
                new()
                {
                    Id = "quest_wake",
                    IsUnlocked = true,
                    IsAccepted = true,
                    IsCompleted = true,
                    ObjectiveProgress = new Dictionary<string, int> { ["kill_skeleton_warrior"] = 5, ["enter_hub_oakhaven"] = 1 }
                },
                new()
                {
                    Id = "quest_final",
                    IsUnlocked = true,
                    IsAccepted = true,
                    IsCompleted = false,
                    ObjectiveProgress = new Dictionary<string, int> { ["defeat_morgul"] = 0 }
                }
            }
        };

        string json = SaveSerializationHelper.SerializeSaveData(original);
        Assert.True(SaveSerializationHelper.TryParseSaveData(json, out SaveData? restored));
        Assert.NotNull(restored);

        Assert.Equal(15, restored!.Level);
        Assert.Equal(410, restored.Xp);
        Assert.Equal(1467, restored.Gold);
        Assert.Equal(GameManager.InventoryCapacity, restored.InventoryItemIds.Count);
        int nonNullCount = 0;
        for (int i = 0; i < GameManager.InventoryCapacity; i++)
        {
            if (i < 28)
            {
                Assert.Equal($"item_id_{i:00}", restored.InventoryItemIds[i]);
                nonNullCount++;
            }
            else
            {
                Assert.Null(restored.InventoryItemIds[i]);
            }
        }
        Assert.Equal(28, nonNullCount);
        Assert.Equal(7, restored.EquippedItemIds.Count);
        Assert.Equal("ring_of_flame", restored.EquippedItemIds[8]);
        Assert.Equal(4, restored.ActivatedObelisks.Count);
        Assert.Equal(4, restored.OpenedGates.Count);
        Assert.Equal(2, restored.Quests.Count);
        Assert.True(restored.Quests[0].IsCompleted);
        Assert.False(restored.Quests[1].IsCompleted);
    }

    [Fact]
    public void GameManager_ResolveFallbackSpawnMarker_PrioritizesRequestedThenFallbacks()
    {
        var allMarkers = new HashSet<string> { "obelisk_oakhaven", "SpawnFromAshgraves", "HeroSpawn" };
        Assert.Equal("obelisk_oakhaven", GameManager.ResolveFallbackSpawnMarker(allMarkers.Contains, "missing_marker"));

        var noObelisk = new HashSet<string> { "SpawnFromAshgraves", "HeroSpawn" };
        Assert.Equal("SpawnFromAshgraves", GameManager.ResolveFallbackSpawnMarker(noObelisk.Contains, "missing_marker"));

        var onlyHeroSpawn = new HashSet<string> { "HeroSpawn" };
        Assert.Equal("HeroSpawn", GameManager.ResolveFallbackSpawnMarker(onlyHeroSpawn.Contains, "missing_marker"));

        var withRequested = new HashSet<string> { "SpawnFromCatacombs", "obelisk_oakhaven", "HeroSpawn" };
        Assert.Equal("SpawnFromCatacombs", GameManager.ResolveFallbackSpawnMarker(withRequested.Contains, "SpawnFromCatacombs"));

        Assert.Null(GameManager.ResolveFallbackSpawnMarker(_ => false, "missing_marker"));
    }

    [Fact]
    public void SaveSerializationHelper_GetZoneDisplayName_ResolvesPrologueTower()
    {
        Assert.Equal("Black Tower Crypts", SaveSerializationHelper.GetZoneDisplayName("prologue_tower", null));
        Assert.Equal("Black Tower Crypts", SaveSerializationHelper.GetZoneDisplayName(null, "res://scenes/world/PrologueTower.tscn"));
    }

    [Fact]
    public void MainMenu_EvaluateShouldRunPrologue_HonorsHeadlessAndEnvOverrides()
    {
        Assert.False(MainMenu.EvaluateShouldRunPrologue(isHeadless: true, skipEnv: null, runEnv: null, prologueExists: true));
        Assert.True(MainMenu.EvaluateShouldRunPrologue(isHeadless: true, skipEnv: null, runEnv: "1", prologueExists: true));
        Assert.False(MainMenu.EvaluateShouldRunPrologue(isHeadless: true, skipEnv: "1", runEnv: "1", prologueExists: true));
        Assert.True(MainMenu.EvaluateShouldRunPrologue(isHeadless: false, skipEnv: null, runEnv: null, prologueExists: true));
        Assert.False(MainMenu.EvaluateShouldRunPrologue(isHeadless: false, skipEnv: "1", runEnv: null, prologueExists: true));
        Assert.False(MainMenu.EvaluateShouldRunPrologue(isHeadless: false, skipEnv: null, runEnv: null, prologueExists: false));
        Assert.Equal("res://scenes/ui/CutscenePlayer.tscn", GameManager.CutscenePlayerPath);
    }
}
