using System;
using System.Collections.Generic;
using Gravebound.Actors;
using Gravebound.Items;
using Xunit;

namespace Gravebound.Tests;

public class LootAndAnimationTests
{
    private sealed record TestLootItem(string Id);

    [Fact]
    public void LootRoller_ZeroTableDropChance_ReturnsEmpty()
    {
        var entries = new List<LootTable.LootRollCandidate<TestLootItem>>
        {
            new(new TestLootItem("sword"), 1.0f, 1.0f)
        };

        var drops = LootTable.LootRoller.RollDrops(
            entries,
            minDrops: 1,
            maxDrops: 2,
            tableDropChance: 0.0f,
            nextUnitFloat: () => 0.5,
            nextIntInclusive: (min, max) => max);

        Assert.Empty(drops);
    }

    [Fact]
    public void LootRoller_EmptyOrZeroWeightEntries_ReturnsEmpty()
    {
        var zeroWeight = new List<LootTable.LootRollCandidate<TestLootItem>>
        {
            new(new TestLootItem("sword"), 0.0f, 1.0f)
        };

        Assert.Empty(LootTable.LootRoller.RollDrops(
            new List<LootTable.LootRollCandidate<TestLootItem>>(),
            1, 2, 1.0f, () => 0.1, (min, _) => min));

        Assert.Empty(LootTable.LootRoller.RollDrops(
            zeroWeight,
            1, 2, 1.0f, () => 0.1, (min, _) => min));
    }

    [Fact]
    public void LootRoller_WeightedSelection_RespectsWeightsAndBounds()
    {
        var common = new TestLootItem("common");
        var rare = new TestLootItem("rare");
        var entries = new List<LootTable.LootRollCandidate<TestLootItem>>
        {
            new(common, 1.0f, 1.0f),
            new(rare, 3.0f, 1.0f)
        };

        var rng = new Random(42);
        var drops = LootTable.LootRoller.RollDrops(
            entries,
            minDrops: 200,
            maxDrops: 200,
            tableDropChance: 1.0f,
            nextUnitFloat: () => rng.NextDouble(),
            nextIntInclusive: (min, max) => rng.Next(min, max + 1));

        Assert.Equal(200, drops.Count);
        int rareCount = drops.FindAll(d => d == rare).Count;
        int commonCount = drops.FindAll(d => d == common).Count;
        Assert.True(rareCount > commonCount, $"Expected 3x weight rare ({rareCount}) > common ({commonCount})");
    }

    [Fact]
    public void LootRoller_ReversedMinMax_ClampsSafely()
    {
        var item = new TestLootItem("potion");
        var entries = new List<LootTable.LootRollCandidate<TestLootItem>>
        {
            new(item, 1.0f, 1.0f)
        };

        var drops = LootTable.LootRoller.RollDrops(
            entries,
            minDrops: 3,
            maxDrops: 1,
            tableDropChance: 1.0f,
            nextUnitFloat: () => 0.25,
            nextIntInclusive: (min, max) =>
            {
                Assert.Equal(3, min);
                Assert.Equal(3, max);
                return min;
            });

        Assert.Equal(3, drops.Count);
    }

    [Fact]
    public void ClipHelper_DefaultsMatchImportedGodotClips()
    {
        Assert.Equal("Idle_Shield", HeroAnimator.ClipHelper.DefaultIdleAnim);
        Assert.Equal("Jog_Fwd", HeroAnimator.ClipHelper.DefaultRunAnim);
        Assert.Equal("Sword_Regular_A", HeroAnimator.ClipHelper.DefaultAttackAnim);
        Assert.Equal("Sword_Regular_C", HeroAnimator.ClipHelper.DefaultCleaveAnim);
        Assert.Equal("Roll", HeroAnimator.ClipHelper.DefaultDashAnim);
    }

    [Theory]
    [InlineData("Rig|Jog_Fwd", "Jog_Fwd")]
    [InlineData("Rig|Roll", "Roll")]
    [InlineData("Idle_Shield", "Idle_Shield")]
    [InlineData("", "")]
    public void ClipHelper_StripRigPrefix_WorksCorrectly(string raw, string expected)
    {
        Assert.Equal(expected, HeroAnimator.ClipHelper.StripRigPrefix(raw));
    }

    [Fact]
    public void ClipHelper_RetargetAndFbxScaling_DoesNotScaleGlbRigTracks()
    {
        string retargeted = HeroAnimator.ClipHelper.RetargetTrackPath("Rig/Skeleton3D:pelvis", out bool isRigTrack);
        Assert.True(isRigTrack);
        Assert.Equal("Armature/Skeleton3D:pelvis", retargeted);

        // Regression check for || isRigTrack bug: GLB files with Rig/ tracks must NOT be scaled 100x
        Assert.True(HeroAnimator.ClipHelper.ShouldScaleFbxPositions(isFbx: true));
        Assert.False(HeroAnimator.ClipHelper.ShouldScaleFbxPositions(isFbx: false));
    }

    [Theory]
    [InlineData("Idle_Shield", false, true)]
    [InlineData("Jog_Fwd", false, true)]
    [InlineData("Sprint", false, true)]
    [InlineData("Walk", false, true)]
    [InlineData("Custom_Loop", false, true)]
    [InlineData("Idle_Shield_Break", false, false)]
    [InlineData("Idle_Rail_Call", false, false)]
    [InlineData("LayToIdle", false, false)]
    [InlineData("Sword_Regular_A", false, false)]
    [InlineData("Roll", false, false)]
    [InlineData("Sword_Regular_A", true, true)]
    public void ClipHelper_ShouldLoopAnimation_HandlesLocomotionAndExcludesOneShotIdles(
        string clipName,
        bool alreadyLooping,
        bool expected)
    {
        Assert.Equal(expected, HeroAnimator.ClipHelper.ShouldLoopAnimation(clipName, alreadyLooping));
    }
}
