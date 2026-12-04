using Godot;
using Gravebound.Combat;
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
}
