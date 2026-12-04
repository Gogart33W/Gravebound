using System;
using Godot;

namespace Gravebound.Combat;

public partial class HealthComponent : Node
{
    public sealed class HealthState
    {
        public float MaxHealth { get; private set; }
        public float CurrentHealth { get; private set; }
        public bool IsInvulnerable { get; set; }
        public bool IsDead => CurrentHealth <= 0.0f;

        public HealthState(float maxHealth = 100.0f, bool isInvulnerable = false)
        {
            MaxHealth = SanitizeMaxHealth(maxHealth);
            CurrentHealth = MaxHealth;
            IsInvulnerable = isInvulnerable;
        }

        public void InitializeMaxHealth(float maxHealth)
        {
            MaxHealth = SanitizeMaxHealth(maxHealth);
            CurrentHealth = MaxHealth;
        }

        public bool TakeDamage(float amount)
        {
            if (IsDead || IsInvulnerable || float.IsNaN(amount) || amount <= 0.0f)
            {
                return false;
            }

            CurrentHealth = MathF.Max(0.0f, CurrentHealth - amount);
            return true;
        }

        public bool Heal(float amount)
        {
            if (IsDead || float.IsNaN(amount) || amount <= 0.0f)
            {
                return false;
            }

            float previous = CurrentHealth;
            CurrentHealth = MathF.Min(MaxHealth, CurrentHealth + amount);
            return CurrentHealth > previous;
        }

        /// <summary>
        /// Updates MaxHealth without granting free healing on equip/unequip cycles.
        /// Clamps newMax >= 1.0f and preserves health ratio (or clamps if preserveRatio is false).
        /// </summary>
        public void SetMaxHealth(float newMax, bool preserveRatio = true)
        {
            float clampedMax = SanitizeMaxHealth(newMax);
            float oldMax = MaxHealth;
            MaxHealth = clampedMax;

            if (IsDead)
            {
                CurrentHealth = 0.0f;
                return;
            }

            if (MathF.Abs(clampedMax - oldMax) < 0.00001f)
            {
                CurrentHealth = Math.Clamp(CurrentHealth, 0.0f, MaxHealth);
                return;
            }

            if (preserveRatio && oldMax > 0.0f)
            {
                double ratio = Math.Clamp((double)CurrentHealth / oldMax, 0.0, 1.0);
                CurrentHealth = Math.Clamp((float)(clampedMax * ratio), 0.0f, MaxHealth);
            }
            else
            {
                CurrentHealth = Math.Clamp(CurrentHealth, 0.0f, MaxHealth);
            }
        }

        public void ResetHealth()
        {
            CurrentHealth = MaxHealth;
        }

        public void SetCurrentHealth(float value)
        {
            CurrentHealth = float.IsFinite(value) ? Math.Clamp(value, 0.0f, MaxHealth) : MaxHealth;
        }

        private static float SanitizeMaxHealth(float value)
        {
            return !float.IsFinite(value) ? 1.0f : MathF.Max(1.0f, value);
        }
    }

    [Signal] public delegate void HealthChangedEventHandler(float current, float max);
    [Signal] public delegate void DiedEventHandler();

    private readonly HealthState _state = new(100.0f);

    [Export]
    public float MaxHealth
    {
        get => _state.MaxHealth;
        set => _state.InitializeMaxHealth(value);
    }

    [Export]
    public bool IsInvulnerable
    {
        get => _state.IsInvulnerable;
        set => _state.IsInvulnerable = value;
    }

    public float CurrentHealth => _state.CurrentHealth;
    public bool IsDead => _state.IsDead;

    public override void _Ready()
    {
        _state.ResetHealth();
    }

    public void TakeDamage(float amount)
    {
        if (!_state.TakeDamage(amount))
        {
            return;
        }

        EmitSignal(SignalName.HealthChanged, _state.CurrentHealth, _state.MaxHealth);

        if (_state.IsDead)
        {
            EmitSignal(SignalName.Died);
        }
    }

    public bool Heal(float amount)
    {
        if (!_state.Heal(amount))
        {
            return false;
        }

        EmitSignal(SignalName.HealthChanged, _state.CurrentHealth, _state.MaxHealth);
        return true;
    }

    public void SetMaxHealth(float newMax, bool preserveRatio = true)
    {
        _state.SetMaxHealth(newMax, preserveRatio);
        EmitSignal(SignalName.HealthChanged, _state.CurrentHealth, _state.MaxHealth);
    }

    public void ResetHealth()
    {
        _state.ResetHealth();
        EmitSignal(SignalName.HealthChanged, _state.CurrentHealth, _state.MaxHealth);
    }

    public void SetCurrentHealth(float value)
    {
        _state.SetCurrentHealth(value);
        EmitSignal(SignalName.HealthChanged, _state.CurrentHealth, _state.MaxHealth);
    }
}
