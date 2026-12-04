using System;
using Godot;

namespace Gravebound.Combat;

public partial class ResourceComponent : Node
{
    public sealed class ResourceState
    {
        public float MaxResource { get; private set; }
        public float CurrentResource { get; private set; }
        public float ResourceRegenRate { get; set; }

        public ResourceState(float maxResource = 100.0f, float regenRate = 10.0f)
        {
            MaxResource = SanitizeNonNegative(maxResource);
            CurrentResource = MaxResource;
            ResourceRegenRate = SanitizeNonNegative(regenRate);
        }

        public void InitializeMaxResource(float maxResource)
        {
            MaxResource = SanitizeNonNegative(maxResource);
            CurrentResource = MaxResource;
        }

        public bool TryConsume(float amount)
        {
            if (float.IsNaN(amount) || amount < 0.0f)
            {
                return false;
            }

            if (amount == 0.0f)
            {
                return true;
            }

            if (CurrentResource >= amount)
            {
                CurrentResource = MathF.Max(0.0f, CurrentResource - amount);
                return true;
            }

            return false;
        }

        public bool Restore(float amount)
        {
            if (float.IsNaN(amount) || amount <= 0.0f)
            {
                return false;
            }

            float old = CurrentResource;
            CurrentResource = MathF.Min(MaxResource, CurrentResource + amount);
            return MathF.Abs(CurrentResource - old) > 0.0001f;
        }

        public bool TickRegen(float deltaSeconds)
        {
            if (float.IsNaN(deltaSeconds) || deltaSeconds <= 0.0f || ResourceRegenRate <= 0.0f || CurrentResource >= MaxResource)
            {
                return false;
            }

            return Restore(ResourceRegenRate * deltaSeconds);
        }

        public void ResetResource()
        {
            CurrentResource = MaxResource;
        }

        public void SetCurrentResource(float value)
        {
            CurrentResource = float.IsFinite(value) ? Math.Clamp(value, 0.0f, MaxResource) : MaxResource;
        }

        private static float SanitizeNonNegative(float value)
        {
            return float.IsNaN(value) ? 0.0f : MathF.Max(0.0f, value);
        }
    }

    [Signal]
    public delegate void ResourceChangedEventHandler(float current, float max);

    private readonly ResourceState _state = new(100.0f, 10.0f);

    [Export]
    public float MaxResource
    {
        get => _state.MaxResource;
        set => _state.InitializeMaxResource(value);
    }

    [Export]
    public float ResourceRegenRate
    {
        get => _state.ResourceRegenRate;
        set => _state.ResourceRegenRate = float.IsNaN(value) ? 0.0f : MathF.Max(0.0f, value);
    }

    public float CurrentResource => _state.CurrentResource;

    public override void _Ready()
    {
        _state.ResetResource();
        EmitSignal(SignalName.ResourceChanged, _state.CurrentResource, _state.MaxResource);
    }

    public override void _Process(double delta)
    {
        if (_state.TickRegen((float)delta))
        {
            EmitSignal(SignalName.ResourceChanged, _state.CurrentResource, _state.MaxResource);
        }
    }

    public bool TryConsume(float amount)
    {
        bool hadChange = amount > 0.0f && _state.CurrentResource >= amount;
        bool consumed = _state.TryConsume(amount);
        if (consumed && hadChange)
        {
            EmitSignal(SignalName.ResourceChanged, _state.CurrentResource, _state.MaxResource);
        }
        return consumed;
    }

    public void Restore(float amount)
    {
        if (_state.Restore(amount))
        {
            EmitSignal(SignalName.ResourceChanged, _state.CurrentResource, _state.MaxResource);
        }
    }

    public void ResetResource()
    {
        _state.ResetResource();
        EmitSignal(SignalName.ResourceChanged, _state.CurrentResource, _state.MaxResource);
    }

    public void SetCurrentResource(float value)
    {
        _state.SetCurrentResource(value);
        EmitSignal(SignalName.ResourceChanged, _state.CurrentResource, _state.MaxResource);
    }
}
