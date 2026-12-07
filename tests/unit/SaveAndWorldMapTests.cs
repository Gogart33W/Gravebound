using System;
using System.Collections.Generic;
using Gravebound.Core;
using Gravebound.UI;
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
    [InlineData("deadwood_forest", 0.319f, 0.635f, 0.442f, 0.692f, false)]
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
}
