using Godot;
using Gravebound.Actors;
using Gravebound.Combat;
using Gravebound.Core;

namespace Gravebound.World;

[GlobalClass]
public partial class FloorTrap : Area3D
{
    public enum TrapState { Armed, Telegraph, Triggered }

    [Export] public float Damage { get; set; } = 18.0f;
    [Export] public DamageType TrapDamageType { get; set; } = DamageType.Physical;
    [Export] public float ArmedDuration { get; set; } = 2.0f;
    [Export] public float TelegraphDuration { get; set; } = 0.85f;
    [Export] public float TriggeredDuration { get; set; } = 1.1f;
    [Export] public float InitialDelay { get; set; } = 0.0f;

    public TrapState CurrentState { get; private set; } = TrapState.Armed;

    private Node3D? _spikesNode;
    private MeshInstance3D? _warningPlate;
    private OmniLight3D? _glowLight;
    private StandardMaterial3D? _warningMat;

    private float _stateTimer;
    private bool _hitHeroThisCycle;
    private float _baseSpikesY;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2;

        _spikesNode = GetNodeOrNull<Node3D>("TrapModel")?.FindChild("spikes", true, false) as Node3D;
        if (_spikesNode != null)
        {
            _baseSpikesY = _spikesNode.Position.Y;
        }

        _warningPlate = GetNodeOrNull<MeshInstance3D>("WarningPlate");
        _glowLight = GetNodeOrNull<OmniLight3D>("GlowLight");

        if (_warningPlate != null)
        {
            _warningMat = new StandardMaterial3D
            {
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color(0.85f, 0.24f, 0.12f, 0.08f),
                EmissionEnabled = true,
                Emission = new Color(1.0f, 0.30f, 0.10f),
                EmissionEnergyMultiplier = 0.5f
            };
            _warningPlate.MaterialOverride = _warningMat;
        }

        BodyEntered += OnBodyEntered;

        CurrentState = TrapState.Armed;
        _stateTimer = ArmedDuration + Mathf.Max(0.0f, InitialDelay);
        ApplyStateVisuals();
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _stateTimer -= dt;

        if (_stateTimer <= 0.0f)
        {
            switch (CurrentState)
            {
                case TrapState.Armed:
                    CurrentState = TrapState.Telegraph;
                    _stateTimer = TelegraphDuration;
                    ApplyStateVisuals();
                    break;

                case TrapState.Telegraph:
                    TriggerTrap();
                    break;

                case TrapState.Triggered:
                    CurrentState = TrapState.Armed;
                    _stateTimer = ArmedDuration;
                    _hitHeroThisCycle = false;
                    ApplyStateVisuals();
                    break;
            }
        }
        else if (CurrentState == TrapState.Triggered && !_hitHeroThisCycle)
        {
            CheckOverlappingHero();
        }
    }

    public void TriggerTrap()
    {
        CurrentState = TrapState.Triggered;
        _stateTimer = TriggeredDuration;
        _hitHeroThisCycle = false;
        ApplyStateVisuals();
        AudioManager.Instance?.PlaySfx("sfx_swing", -15.0f);
        CheckOverlappingHero();
    }

    private void OnBodyEntered(Node3D body)
    {
        if (CurrentState == TrapState.Triggered && !_hitHeroThisCycle && body is HeroController hero)
        {
            HitHero(hero);
        }
    }

    private void CheckOverlappingHero()
    {
        foreach (Node3D body in GetOverlappingBodies())
        {
            if (body is HeroController hero)
            {
                HitHero(hero);
                break;
            }
        }
    }

    private void HitHero(HeroController hero)
    {
        if (_hitHeroThisCycle || hero.IsDead || GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        _hitHeroThisCycle = true;
        hero.TakeDamage(Damage, TrapDamageType);
        AudioManager.Instance?.PlaySfx("sfx_hit", -12.0f);
    }

    private void ApplyStateVisuals()
    {
        switch (CurrentState)
        {
            case TrapState.Armed:
                if (_spikesNode != null)
                {
                    _spikesNode.Position = new Vector3(_spikesNode.Position.X, _baseSpikesY - 0.85f, _spikesNode.Position.Z);
                }
                if (_warningMat != null)
                {
                    _warningMat.AlbedoColor = new Color(0.85f, 0.24f, 0.12f, 0.06f);
                    _warningMat.EmissionEnergyMultiplier = 0.3f;
                }
                if (_glowLight != null)
                {
                    _glowLight.LightEnergy = 0.25f;
                }
                break;

            case TrapState.Telegraph:
                if (_spikesNode != null)
                {
                    _spikesNode.Position = new Vector3(_spikesNode.Position.X, _baseSpikesY - 0.58f, _spikesNode.Position.Z);
                }
                if (_warningMat != null)
                {
                    _warningMat.AlbedoColor = new Color(1.0f, 0.38f, 0.12f, 0.48f);
                    _warningMat.EmissionEnergyMultiplier = 2.6f;
                }
                if (_glowLight != null)
                {
                    _glowLight.LightEnergy = 2.0f;
                }
                break;

            case TrapState.Triggered:
                if (_spikesNode != null)
                {
                    _spikesNode.Position = new Vector3(_spikesNode.Position.X, _baseSpikesY + 0.08f, _spikesNode.Position.Z);
                }
                if (_warningMat != null)
                {
                    _warningMat.AlbedoColor = new Color(1.0f, 0.18f, 0.08f, 0.65f);
                    _warningMat.EmissionEnergyMultiplier = 3.5f;
                }
                if (_glowLight != null)
                {
                    _glowLight.LightEnergy = 3.0f;
                }
                break;
        }
    }
}
