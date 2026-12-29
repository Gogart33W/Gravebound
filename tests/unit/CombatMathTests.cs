using System.Collections.Generic;
using Godot;
using Gravebound.Combat;
using Gravebound.Core;
using Gravebound.UI;
using Xunit;

namespace Gravebound.Tests;

public class CombatMathTests
{
    [Fact]
    public void CalculateArmorMitigatedDamage_ZeroArmor_ReturnsRawDamage()
    {
        float result = CombatMath.CalculateArmorMitigatedDamage(40.0f, 0.0f);
        Assert.Equal(40.0f, result, 3);
    }

    [Fact]
    public void CalculateArmorMitigatedDamage_PositiveArmor_AppliesStandardFormula()
    {
        // 100 armor => 50% damage taken
        Assert.Equal(50.0f, CombatMath.CalculateArmorMitigatedDamage(100.0f, 100.0f), 3);

        // 25 armor => 100 / 125 = 0.8 => 80% damage taken
        Assert.Equal(80.0f, CombatMath.CalculateArmorMitigatedDamage(100.0f, 25.0f), 3);
    }

    [Fact]
    public void CalculateArmorMitigatedDamage_NegativeArmor_ClampsToZeroArmor()
    {
        Assert.Equal(50.0f, CombatMath.CalculateArmorMitigatedDamage(50.0f, -40.0f), 3);
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(-15.0f)]
    [InlineData(float.NaN)]
    public void CalculateArmorMitigatedDamage_NonPositiveOrNaN_ReturnsZero(float rawDamage)
    {
        Assert.Equal(0.0f, CombatMath.CalculateArmorMitigatedDamage(rawDamage, 50.0f), 3);
    }

    [Fact]
    public void IsWithinCleaveArc_OverlappingTarget_HitsTarget()
    {
        Vector3 origin = new Vector3(2.0f, 0.0f, -3.0f);
        Vector3 forward = new Vector3(0.0f, 0.0f, 1.0f);

        Assert.True(CombatMath.IsWithinCleaveArc(origin, forward, origin, range: 3.5f, arcDegrees: 150.0f));
        Assert.True(CombatMath.IsWithinCleaveArc(origin, forward, origin + new Vector3(0.0005f, 5.0f, 0.0f), range: 3.5f, arcDegrees: 150.0f));
    }

    [Fact]
    public void IsWithinCleaveArc_RespectsArcAngleAndRangeWithRadius()
    {
        Vector3 origin = Vector3.Zero;
        Vector3 forward = Vector3.Back; // (0, 0, 1)

        // Straight ahead within range
        Assert.True(CombatMath.IsWithinCleaveArc(origin, forward, new Vector3(0.0f, 0.0f, 3.0f), 3.5f, 150.0f));

        // Slightly past range center, but within enemy radius (3.8 <= 3.5 + 0.45)
        Assert.True(CombatMath.IsWithinCleaveArc(origin, forward, new Vector3(0.0f, 0.0f, 3.8f), 3.5f, 150.0f, targetRadius: 0.45f));

        // Beyond range + radius (4.1 > 3.5 + 0.45)
        Assert.False(CombatMath.IsWithinCleaveArc(origin, forward, new Vector3(0.0f, 0.0f, 4.1f), 3.5f, 150.0f, targetRadius: 0.45f));

        // Behind caster (outside 150 degree cone)
        Assert.False(CombatMath.IsWithinCleaveArc(origin, forward, new Vector3(0.0f, 0.0f, -1.5f), 3.5f, 150.0f));
    }

    [Fact]
    public void ComputeZoomFactor_MinEqualsMax_DoesNotReturnNaN()
    {
        float factor = CombatMath.ComputeZoomFactor(10.0f, 10.0f, 10.0f);
        Assert.False(float.IsNaN(factor));
        Assert.Equal(0.0f, factor, 3);
    }

    [Fact]
    public void ComputeZoomFactor_ClampsWithinZeroToOne()
    {
        Assert.Equal(0.0f, CombatMath.ComputeZoomFactor(1.0f, 3.0f, 20.0f), 3);
        Assert.Equal(1.0f, CombatMath.ComputeZoomFactor(30.0f, 3.0f, 20.0f), 3);
        Assert.Equal(0.5f, CombatMath.ComputeZoomFactor(11.5f, 3.0f, 20.0f), 3);
    }

    [Fact]
    public void CalculateMitigatedDamage_ElementalResistances_CapAt75Percent()
    {
        Assert.Equal(75.0f, CombatMath.CalculateMitigatedDamage(100.0f, DamageType.Fire, armor: 50.0f, fireResist: 25.0f), 3);
        Assert.Equal(25.0f, CombatMath.CalculateMitigatedDamage(100.0f, DamageType.Cold, armor: 0.0f, coldResist: 90.0f), 3);
        Assert.Equal(100.0f, CombatMath.CalculateMitigatedDamage(100.0f, DamageType.Poison, armor: 0.0f, poisonResist: -20.0f), 3);
        Assert.Equal(0.0f, CombatMath.CalculateResistanceMitigatedDamage(float.NaN, 50.0f), 3);
    }

    [Fact]
    public void IsoCamera_StepBoomDistance_ClampsImmediateAndRespectsHysteresis()
    {
        // Immediate or currentlyIntersecting snaps straight to safeDist
        Assert.Equal(7.5f, IsoCamera.StepBoomDistance(13.0f, 7.5f, 0.016f, 20.0f, 6.5f, immediate: true, currentlyIntersecting: false), 3);
        Assert.Equal(7.5f, IsoCamera.StepBoomDistance(13.0f, 7.5f, 0.016f, 20.0f, 6.5f, immediate: false, currentlyIntersecting: true), 3);
        Assert.Equal(0.50f, IsoCamera.StepBoomDistance(16.88f, 0.50f, 0.016f, 20.0f, 6.5f, immediate: false, currentlyIntersecting: true), 3);
        Assert.Equal(0.0f, IsoCamera.StepBoomDistance(6.0f, 0.0f, 0.016f, 20.0f, 6.5f, immediate: false, currentlyIntersecting: true), 3);

        // Pull-out inside +0.12m hysteresis deadband holds steady
        Assert.Equal(8.0f, IsoCamera.StepBoomDistance(8.0f, 8.10f, 0.016f, 20.0f, 6.5f, immediate: false, currentlyIntersecting: false), 3);

        // Pull-in is faster than pull-out over the same delta-t
        float pulledIn = IsoCamera.StepBoomDistance(13.0f, 8.0f, 0.05f, 20.0f, 6.5f, immediate: false, currentlyIntersecting: false);
        float pulledOut = IsoCamera.StepBoomDistance(8.0f, 13.0f, 0.05f, 20.0f, 6.5f, immediate: false, currentlyIntersecting: false);
        float inProgress = (13.0f - pulledIn) / 5.0f;
        float outProgress = (pulledOut - 8.0f) / 5.0f;
        Assert.True(inProgress > outProgress);
    }

    [Fact]
    public void GroundItemLabelsOverlay_ResolvePillRect_DeOverlapsColocatedPillsAndAvoidsHud()
    {
        Vector2 vp = new(1920.0f, 1080.0f);
        Rect2 hotbar = new(610.0f, 940.0f, 700.0f, 130.0f);
        var topRects = new List<Rect2> { new(690.0f, 12.0f, 540.0f, 82.0f) };
        var placed = new List<Rect2>();
        Vector2 pillSize = new(120.0f, 24.0f);

        // 3 co-located items at screen center
        for (int i = 0; i < 3; i++)
        {
            Rect2 rect = GroundItemLabelsOverlay.ResolvePillRect(new Vector2(960.0f, 540.0f), pillSize, vp, hotbar, topRects, placed);
            for (int j = 0; j < placed.Count; j++)
            {
                Assert.False(rect.Intersects(placed[j]), $"Pill {i} must not intersect pill {j}");
            }
            Assert.False(rect.Intersects(hotbar));
            placed.Add(rect);
        }

        // Item near bottom hotbar pushes safely above hotbar
        Rect2 nearHotbar = GroundItemLabelsOverlay.ResolvePillRect(new Vector2(960.0f, 1000.0f), pillSize, vp, hotbar, topRects, placed);
        Assert.True(nearHotbar.End.Y <= hotbar.Position.Y);
    }

    [Fact]
    public void GroundItemLabelsOverlay_IsWithinFocusDistance_FiltersFarBiomeItems()
    {
        Vector3 heroPos = new(43.0f, 1.6f, 18.0f);
        Vector3 camPos = new(52.0f, 16.0f, 28.0f);

        // In-viewport item 35m from Hero remains visible
        Assert.True(GroundItemLabelsOverlay.IsWithinFocusDistance(heroPos + new Vector3(35.0f, 0.0f, 0.0f), heroPos, camPos));
        // Exact boundary 48m from Hero remains visible
        Assert.True(GroundItemLabelsOverlay.IsWithinFocusDistance(heroPos + new Vector3(48.0f, 0.0f, 0.0f), heroPos, camPos));
        // Far-biome item 160m away is filtered out
        Assert.False(GroundItemLabelsOverlay.IsWithinFocusDistance(heroPos + new Vector3(160.0f, 0.0f, 0.0f), heroPos, camPos));

        // Without active Hero, falls back to 60m from Camera3D
        Assert.True(GroundItemLabelsOverlay.IsWithinFocusDistance(camPos + new Vector3(55.0f, 0.0f, 0.0f), null, camPos));
        Assert.False(GroundItemLabelsOverlay.IsWithinFocusDistance(camPos + new Vector3(75.0f, 0.0f, 0.0f), null, camPos));
    }
}
