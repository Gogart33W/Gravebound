using System;
using System.Collections.Generic;
using Gravebound.Core;
using Xunit;

namespace Gravebound.Tests;

public class SessionSpawnMemoryTests
{
    [Fact]
    public void SessionSpawnMemory_MarkEnemyKilled_PersistsAndBlocksRespawnUntilReset()
    {
        var memory = new SessionSpawnMemory();
        memory.Reset(12345);

        const string key1 = "res://scenes/world/ValgardOverworld.tscn::SkeletonWarrior_1";
        const string key2 = "res://scenes/world/ValgardOverworld.tscn::MiniBoss_DeadwoodStalker";

        Assert.True(memory.ShouldSpawn(key1, isGuaranteed: true, spawnChance: 1.0f));
        Assert.True(memory.ShouldSpawn(key2, isGuaranteed: true, spawnChance: 1.0f));

        memory.MarkEnemyKilled(key1, "skeleton");
        memory.MarkEnemyKilled(key2, "miniboss_deadwood_stalker");

        Assert.True(memory.IsEnemyKilled(key1));
        Assert.True(memory.IsEnemyKilled(key2));
        Assert.False(memory.ShouldSpawn(key1, isGuaranteed: true, spawnChance: 1.0f));
        Assert.False(memory.ShouldSpawn(key2, isGuaranteed: true, spawnChance: 1.0f));
        Assert.Equal(1, memory.GetKillCountByType("skeleton"));
        Assert.Equal(1, memory.GetKillCountByType("MINIBOSS_DEADWOOD_STALKER"));
        Assert.Equal(0, memory.GetKillCountByType("ghoul"));

        memory.Reset(67890);

        Assert.Empty(memory.KilledEnemyIds);
        Assert.Empty(memory.KilledEnemyTypeCounts);
        Assert.False(memory.IsEnemyKilled(key1));
        Assert.Equal(0, memory.GetKillCountByType("miniboss_deadwood_stalker"));
        Assert.True(memory.ShouldSpawn(key1, isGuaranteed: true, spawnChance: 1.0f));
        Assert.True(memory.ShouldSpawn(key2, isGuaranteed: true, spawnChance: 1.0f));
    }

    [Fact]
    public void SessionSpawnMemory_ProbabilisticRoll_IsDeterministicPerSeedAndCachedWithinSession()
    {
        var memory = new SessionSpawnMemory();
        memory.Reset(424242);

        var firstPass = new Dictionary<string, bool>();
        for (int i = 0; i < 40; i++)
        {
            string key = $"res://scenes/world/ValgardOverworld.tscn::OptionalEnemy_{i}";
            firstPass[key] = memory.ShouldSpawn(key, isGuaranteed: false, spawnChance: 0.5f);
        }

        // Calling again in the same session returns identical cached results even if chance changes
        for (int i = 0; i < 40; i++)
        {
            string key = $"res://scenes/world/ValgardOverworld.tscn::OptionalEnemy_{i}";
            Assert.Equal(firstPass[key], memory.ShouldSpawn(key, isGuaranteed: false, spawnChance: 0.1f));
        }

        // Resetting with the exact same seed produces the exact same roll outcomes
        var secondMemory = new SessionSpawnMemory();
        secondMemory.Reset(424242);
        int trueCount = 0;
        for (int i = 0; i < 40; i++)
        {
            string key = $"res://scenes/world/ValgardOverworld.tscn::OptionalEnemy_{i}";
            bool rolled = secondMemory.ShouldSpawn(key, isGuaranteed: false, spawnChance: 0.5f);
            Assert.Equal(firstPass[key], rolled);
            if (rolled)
            {
                trueCount++;
            }
        }
        Assert.InRange(trueCount, 8, 32);

        // Resetting with a different seed re-rolls and changes at least some entries
        memory.Reset(999999);
        int differences = 0;
        for (int i = 0; i < 40; i++)
        {
            string key = $"res://scenes/world/ValgardOverworld.tscn::OptionalEnemy_{i}";
            bool rerolled = memory.ShouldSpawn(key, isGuaranteed: false, spawnChance: 0.5f);
            if (rerolled != firstPass[key])
            {
                differences++;
            }
        }
        Assert.True(differences > 0, "Expected different seed to alter at least one probabilistic spawn roll.");
    }

    [Fact]
    public void SessionSpawnMemory_RollSpawnVariant_IsDeterministicAndBounded()
    {
        var memory = new SessionSpawnMemory();
        memory.Reset(777);

        const string slotKey = "res://scenes/world/ValgardOverworld.tscn::PatrolSlot_A";
        int first = memory.RollSpawnVariant(slotKey, 4);
        Assert.InRange(first, 0, 3);
        Assert.Equal(first, memory.RollSpawnVariant(slotKey, 4));
        Assert.Equal(0, memory.RollSpawnVariant(slotKey, 1));

        var sameSeed = new SessionSpawnMemory();
        sameSeed.Reset(777);
        Assert.Equal(first, sameSeed.RollSpawnVariant(slotKey, 4));
    }

    [Fact]
    public void SessionSpawnMemory_Reset_HonorsEnvSeedWhenNoOverrideGiven()
    {
        string? prev = Environment.GetEnvironmentVariable("E2E_SPAWN_SEED");
        try
        {
            Environment.SetEnvironmentVariable("E2E_SPAWN_SEED", "54321");
            var memory = new SessionSpawnMemory();
            memory.Reset();
            Assert.Equal(54321, memory.Seed);

            // Explicit override takes precedence over env var
            memory.Reset(11111);
            Assert.Equal(11111, memory.Seed);
        }
        finally
        {
            Environment.SetEnvironmentVariable("E2E_SPAWN_SEED", prev);
        }
    }
}
