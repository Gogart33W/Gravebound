using Godot;
using Gravebound.Combat;

namespace Gravebound.Actors;

public partial class EnemyProjectile : Area3D
{
    [Export] public float Speed { get; set; } = 12.0f;
    [Export] public float MaxRange { get; set; } = 16.0f;
    [Export] public float Damage { get; set; } = 12.0f;
    [Export] public DamageType ProjectileDamageType { get; set; } = DamageType.Physical;
    [Export] public Color ProjectileColor { get; set; } = new Color(0.75f, 0.28f, 1.0f);
    [Export] public bool IsArrow { get; set; } = false;

    private const string HitImpactVfxPath = "res://scenes/vfx/HitImpactVFX.tscn";
    private static PackedScene? _impactVfxScene;

    public static void ClearStaticCaches()
    {
        _impactVfxScene = null;
    }

    private Node3D? _caster;
    private Vector3 _direction = Vector3.Forward;
    private float _distanceTraveled;
    private bool _impacted;

    private Node3D? _arrowVisual;
    private MeshInstance3D? _orbVisual;
    private OmniLight3D? _light;
    private GpuParticles3D? _trailParticles;
    private bool _initialized;

    public void Initialize(
        Node3D caster,
        Vector3 direction,
        float damage,
        float speed,
        DamageType damageType,
        Color color,
        bool isArrow,
        float maxRange = 16.0f)
    {
        _caster = caster;
        direction.Y = 0.0f;
        _direction = direction.LengthSquared() > 0.001f ? direction.Normalized() : Vector3.Forward;
        Damage = damage;
        Speed = Mathf.Max(2.0f, speed);
        ProjectileDamageType = damageType;
        ProjectileColor = color;
        IsArrow = isArrow;
        MaxRange = Mathf.Max(2.0f, maxRange);
        _initialized = true;

        Rotation = new Vector3(0.0f, Mathf.Atan2(_direction.X, _direction.Z), 0.0f);
        ApplyVisualStyle();
    }

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 19; // Layer 1 (ground) | Layer 2 (Hero) | Layer 5 (Walls)
        BodyEntered += OnBodyEntered;

        _arrowVisual = GetNodeOrNull<Node3D>("ArrowVisual");
        _orbVisual = GetNodeOrNull<MeshInstance3D>("OrbVisual");
        _light = GetNodeOrNull<OmniLight3D>("GlowLight");
        _trailParticles = GetNodeOrNull<GpuParticles3D>("TrailParticles");

        if (_initialized)
        {
            ApplyVisualStyle();
        }
        else
        {
            CallDeferred(nameof(ApplyDefaultVisualIfUninitialized));
        }
    }

    private void ApplyDefaultVisualIfUninitialized()
    {
        if (!_initialized && IsInsideTree())
        {
            ApplyVisualStyle();
        }
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
    }

    private void ApplyVisualStyle()
    {
        if (_arrowVisual != null)
        {
            _arrowVisual.Visible = IsArrow;
        }
        if (_orbVisual != null)
        {
            _orbVisual.Visible = !IsArrow;
            if (!IsArrow)
            {
                var mat = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = ProjectileColor,
                    EmissionEnabled = true,
                    Emission = ProjectileColor,
                    EmissionEnergyMultiplier = 3.0f
                };
                _orbVisual.MaterialOverride = mat;
            }
        }
        if (_light != null)
        {
            _light.Visible = !IsArrow;
            _light.LightColor = ProjectileColor;
        }
        if (_trailParticles != null)
        {
            _trailParticles.Visible = !IsArrow;
            _trailParticles.Emitting = !IsArrow;
            if (!IsArrow && _trailParticles.ProcessMaterial is ParticleProcessMaterial pm)
            {
                var copy = (ParticleProcessMaterial)pm.Duplicate();
                copy.Color = ProjectileColor;
                _trailParticles.ProcessMaterial = copy;
            }
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_impacted || body == _caster || body.IsInGroup("Enemies"))
        {
            return;
        }

        if (body is HeroController hero)
        {
            if (Core.GameManager.Instance?.IsSpectatorMode == true)
            {
                return;
            }
            HitHero(hero);
            return;
        }

        ImpactAndFree();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_impacted || !IsInsideTree())
        {
            return;
        }

        float dt = (float)delta;
        float step = Speed * dt;
        GlobalPosition += _direction * step;
        _distanceTraveled += step;

        if (Core.GameManager.Instance?.IsSpectatorMode != true &&
            GetTree().GetFirstNodeInGroup("Hero") is HeroController hero &&
            IsInstanceValid(hero) &&
            !hero.IsDead)
        {
            float flatDist = new Vector2(
                hero.GlobalPosition.X - GlobalPosition.X,
                hero.GlobalPosition.Z - GlobalPosition.Z).Length();
            if (flatDist <= 0.65f)
            {
                HitHero(hero);
                return;
            }
        }

        if (_distanceTraveled >= MaxRange)
        {
            ImpactAndFree();
        }
    }

    private void HitHero(HeroController hero)
    {
        if (_impacted) return;
        if (!hero.IsDead)
        {
            hero.TakeDamage(Damage, ProjectileDamageType);
            Core.AudioManager.Instance?.PlaySfx("sfx_hit", -16.0f);
        }
        ImpactAndFree(spawnVfx: !IsArrow);
    }

    private void ImpactAndFree(bool spawnVfx = false)
    {
        if (_impacted) return;
        _impacted = true;

        if (spawnVfx && IsInsideTree())
        {
            SpawnImpactVfx();
        }

        QueueFree();
    }

    private void SpawnImpactVfx()
    {
        if ((_impactVfxScene == null || !IsInstanceValid(_impactVfxScene)) &&
            ResourceLoader.Exists(HitImpactVfxPath))
        {
            _impactVfxScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(HitImpactVfxPath);
        }

        if (_impactVfxScene == null)
        {
            return;
        }

        SceneTree tree = GetTree();
        Node parent = tree.CurrentScene ?? tree.Root;
        var vfx = _impactVfxScene.Instantiate<Node3D>();
        vfx.Position = GlobalPosition;
        vfx.Scale = new Vector3(0.75f, 0.75f, 0.75f);
        parent.AddChild(vfx);

        var sparks = vfx.GetNodeOrNull<GpuParticles3D>("Sparks");
        if (sparks != null)
        {
            sparks.Emitting = true;
        }

        var timer = tree.CreateTimer(0.35f);
        timer.Timeout += () =>
        {
            if (IsInstanceValid(vfx))
            {
                vfx.QueueFree();
            }
        };
    }
}
