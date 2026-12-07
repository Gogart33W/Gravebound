using System.Collections.Generic;
using Godot;
using Gravebound.Actors;

namespace Gravebound.Combat;

public partial class FlameProjectile : Area3D
{
    [Export] public float Speed { get; set; } = 16.0f;
    [Export] public float MaxRange { get; set; } = 12.0f;
    [Export] public float ImpactDamage { get; set; } = 35.0f;
    [Export] public float BurnDps { get; set; } = 12.0f;
    [Export] public float BurnDuration { get; set; } = 4.0f;
    [Export] public float ExplosionRadius { get; set; } = 2.5f;

    private const string HitImpactVfxPath = "res://scenes/vfx/HitImpactVFX.tscn";
    private static PackedScene? _explosionVfxScene;

    public static void ClearStaticCaches()
    {
        _explosionVfxScene = null;
    }

    private Vector3 _direction = Vector3.Forward;
    private Node3D? _caster;
    private float _distanceTraveled;
    private bool _detonated;

    public void Initialize(
        Node3D caster,
        Vector3 direction,
        float impactDamage,
        float burnDps,
        float burnDuration,
        float explosionRadius,
        float maxRange)
    {
        _caster = caster;
        direction.Y = 0.0f;
        _direction = direction.LengthSquared() > 0.001f ? direction.Normalized() : Vector3.Forward;
        ImpactDamage = impactDamage;
        BurnDps = burnDps;
        BurnDuration = burnDuration;
        ExplosionRadius = explosionRadius;
        MaxRange = maxRange;
    }

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 21; // Layer 1 (ground) | Layer 3 (enemies) | Layer 5 (Walls)
        BodyEntered += OnBodyEntered;
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_detonated || body == _caster)
        {
            return;
        }

        if (body is DummyEnemy dummy && (dummy.IsDead || !dummy.Visible))
        {
            return;
        }

        Detonate();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_detonated)
        {
            return;
        }

        float dt = (float)delta;
        float step = Speed * dt;
        GlobalPosition += _direction * step;
        _distanceTraveled += step;

        // Proximity check against Enemies group for reliable hit detection
        var enemies = GetTree().GetNodesInGroup("Enemies");
        foreach (Node node in enemies)
        {
            if (node is not Node3D enemy || !IsInstanceValid(enemy) || enemy == _caster)
            {
                continue;
            }
            if (enemy is DummyEnemy dummy && (dummy.IsDead || !dummy.Visible))
            {
                continue;
            }

            float flatDist = new Vector2(enemy.GlobalPosition.X - GlobalPosition.X, enemy.GlobalPosition.Z - GlobalPosition.Z).Length();
            if (flatDist <= 0.85f)
            {
                Detonate();
                return;
            }
        }

        if (_distanceTraveled >= MaxRange)
        {
            Detonate();
        }
    }

    public void Detonate()
    {
        if (_detonated || !IsInsideTree())
        {
            return;
        }
        _detonated = true;

        var hitTargets = new HashSet<IDamageable>();
        Vector3 blastCenter = GlobalPosition;

        foreach (Node node in GetTree().GetNodesInGroup("Enemies"))
        {
            if (node is not Node3D enemy || !IsInstanceValid(enemy) || enemy == _caster)
            {
                continue;
            }
            if (enemy is DummyEnemy d && (d.IsDead || !d.Visible))
            {
                continue;
            }

            float flatDist = new Vector2(enemy.GlobalPosition.X - blastCenter.X, enemy.GlobalPosition.Z - blastCenter.Z).Length();
            if (flatDist <= ExplosionRadius + 0.45f)
            {
                IDamageable? damageable = enemy as IDamageable
                    ?? enemy.GetNodeOrNull<HealthComponent>("HealthComponent") as IDamageable;
                if (damageable != null && hitTargets.Add(damageable))
                {
                    damageable.TakeDamage(ImpactDamage);
                }

                if (enemy is DummyEnemy dummyTarget && !dummyTarget.IsDead)
                {
                    dummyTarget.ApplyBurn(BurnDps, BurnDuration);
                }
            }
        }

        SpawnExplosionVfx(blastCenter);
        if (hitTargets.Count > 0)
        {
            Core.AudioManager.Instance?.PlaySfx("sfx_hit");
        }

        QueueFree();
    }

    private void SpawnExplosionVfx(Vector3 center)
    {
        if ((_explosionVfxScene == null || !IsInstanceValid(_explosionVfxScene)) &&
            ResourceLoader.Exists(HitImpactVfxPath))
        {
            _explosionVfxScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(HitImpactVfxPath);
        }

        if (_explosionVfxScene == null)
        {
            return;
        }

        SceneTree tree = GetTree();
        Node parent = tree.CurrentScene ?? tree.Root;
        var vfx = _explosionVfxScene.Instantiate<Node3D>();
        vfx.Position = center;
        float scaleFactor = Mathf.Max(1.0f, ExplosionRadius * 0.85f);
        vfx.Scale = new Vector3(scaleFactor, scaleFactor, scaleFactor);
        parent.AddChild(vfx);

        var sparks = vfx.GetNodeOrNull<GpuParticles3D>("Sparks");
        if (sparks != null)
        {
            sparks.Emitting = true;
        }

        var flashRing = vfx.GetNodeOrNull<MeshInstance3D>("FlashRing");
        if (flashRing != null)
        {
            flashRing.SetInstanceShaderParameter("progress", 0.0f);
            flashRing.SetInstanceShaderParameter("fade_alpha", 1.0f);
            var tween = vfx.CreateTween();
            tween.SetParallel(true);
            tween.TweenProperty(flashRing, "instance_shader_parameters/progress", 1.0f, 0.28f)
                 .SetTrans(Tween.TransitionType.Cubic)
                 .SetEase(Tween.EaseType.Out);
            tween.TweenProperty(flashRing, "instance_shader_parameters/fade_alpha", 0.0f, 0.28f);
            tween.Chain().TweenInterval(0.15f);
            tween.TweenCallback(Callable.From(() =>
            {
                if (IsInstanceValid(vfx))
                {
                    vfx.QueueFree();
                }
            }));
        }
        else
        {
            var timer = tree.CreateTimer(0.45f);
            timer.Timeout += () =>
            {
                if (IsInstanceValid(vfx))
                {
                    vfx.QueueFree();
                }
            };
        }
    }
}
