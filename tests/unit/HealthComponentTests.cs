using Gravebound.Combat;
using Xunit;

namespace Gravebound.Tests;

public class HealthComponentTests
{
    [Fact]
    public void TakeDamage_ReducesHealthAndMarksDeadAtZero()
    {
        var health = new HealthComponent.HealthState(100.0f);

        Assert.True(health.TakeDamage(40.0f));
        Assert.Equal(60.0f, health.CurrentHealth, 3);
        Assert.False(health.IsDead);

        Assert.True(health.TakeDamage(80.0f));
        Assert.Equal(0.0f, health.CurrentHealth, 3);
        Assert.True(health.IsDead);
    }

    [Fact]
    public void TakeDamage_WhenInvulnerable_DoesNothing()
    {
        var health = new HealthComponent.HealthState(100.0f, isInvulnerable: true);

        Assert.False(health.TakeDamage(50.0f));
        Assert.Equal(100.0f, health.CurrentHealth, 3);
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(-10.0f)]
    [InlineData(float.NaN)]
    public void TakeDamage_NonPositiveOrNaN_IsIgnored(float amount)
    {
        var health = new HealthComponent.HealthState(100.0f);

        Assert.False(health.TakeDamage(amount));
        Assert.Equal(100.0f, health.CurrentHealth, 3);
    }

    [Fact]
    public void Heal_WhenAlive_ClampsToMaxHealth()
    {
        var health = new HealthComponent.HealthState(100.0f);
        health.TakeDamage(30.0f);

        Assert.True(health.Heal(50.0f));
        Assert.Equal(100.0f, health.CurrentHealth, 3);
    }

    [Fact]
    public void Heal_WhenDead_DoesNotRevive()
    {
        var health = new HealthComponent.HealthState(100.0f);
        health.TakeDamage(100.0f);

        Assert.True(health.IsDead);
        Assert.False(health.Heal(50.0f));
        Assert.Equal(0.0f, health.CurrentHealth, 3);
        Assert.True(health.IsDead);
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(-25.0f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void SetMaxHealth_ClampsMinimumToOne(float invalidMax)
    {
        var health = new HealthComponent.HealthState(100.0f);
        health.SetMaxHealth(invalidMax);

        Assert.True(float.IsFinite(health.MaxHealth));
        Assert.True(float.IsFinite(health.CurrentHealth));
        Assert.Equal(1.0f, health.MaxHealth, 3);
        Assert.InRange(health.CurrentHealth, 0.0f, 1.0f);
    }

    [Theory]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.NaN)]
    public void SetMaxHealth_AndInitialize_NonFinite_NeverPropagatesInfinity(float nonFiniteMax)
    {
        var wounded = new HealthComponent.HealthState(100.0f);
        wounded.TakeDamage(67.0f);
        wounded.SetMaxHealth(nonFiniteMax, preserveRatio: false);

        Assert.True(float.IsFinite(wounded.MaxHealth));
        Assert.True(float.IsFinite(wounded.CurrentHealth));
        Assert.Equal(1.0f, wounded.MaxHealth, 3);
        Assert.Equal(1.0f, wounded.CurrentHealth, 3);

        var initialized = new HealthComponent.HealthState(nonFiniteMax);
        Assert.Equal(1.0f, initialized.MaxHealth, 3);
        Assert.Equal(1.0f, initialized.CurrentHealth, 3);
    }

    [Fact]
    public void SetMaxHealth_EquipUnequipCycle_DoesNotGrantInfiniteHealing()
    {
        var health = new HealthComponent.HealthState(100.0f);
        health.TakeDamage(50.0f); // 50 / 100 HP (50%)

        for (int i = 0; i < 1000; i++)
        {
            health.SetMaxHealth(150.0f); // Equip +50 MaxHealth
            Assert.Equal(75.0f, health.CurrentHealth, 3);

            health.SetMaxHealth(100.0f); // Unequip +50 MaxHealth
            Assert.Equal(50.0f, health.CurrentHealth, 3);
        }
    }

    [Fact]
    public void SetMaxHealth_WithoutPreservingRatio_ClampsDownOnly()
    {
        var health = new HealthComponent.HealthState(100.0f);
        health.TakeDamage(30.0f); // 70 / 100

        health.SetMaxHealth(150.0f, preserveRatio: false);
        Assert.Equal(70.0f, health.CurrentHealth, 3);

        health.SetMaxHealth(50.0f, preserveRatio: false);
        Assert.Equal(50.0f, health.CurrentHealth, 3);
    }

    [Fact]
    public void SetMaxHealth_WhenDead_RemainsDead()
    {
        var health = new HealthComponent.HealthState(100.0f);
        health.TakeDamage(100.0f);

        health.SetMaxHealth(200.0f);
        Assert.Equal(0.0f, health.CurrentHealth, 3);
        Assert.True(health.IsDead);
    }

    [Fact]
    public void ResetHealth_RestoresFullHealth()
    {
        var health = new HealthComponent.HealthState(120.0f);
        health.TakeDamage(120.0f);
        Assert.True(health.IsDead);

        health.ResetHealth();
        Assert.False(health.IsDead);
        Assert.Equal(120.0f, health.CurrentHealth, 3);
    }
}
