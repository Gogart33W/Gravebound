using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Combat;
using Gravebound.Core;
using Gravebound.Items;

namespace Gravebound.Actors;

[GlobalClass]
public partial class BossController : Node
{
    public enum BossArchetype { Horn = 0, MorGul = 1 }

    [Export] public string BossId { get; set; } = "horn";
    [Export] public string BossDisplayName { get; set; } = "Horn";
    [Export] public string BossTitle { get; set; } = "Keeper of Graves";
    [Export] public BossArchetype Archetype { get; set; } = BossArchetype.Horn;
    [Export] public float Phase2HpThreshold { get; set; } = 0.5f;
    [Export] public float AggroRange { get; set; } = 13.5f;
    [Export] public Vector3 ArenaCenter { get; set; } = Vector3.Zero;
    [Export] public float ArenaRadius { get; set; } = 14.0f;

    [ExportGroup("Combat Tuning")]
    [Export] public float MoveSpeedPhase1 { get; set; } = 3.2f;
    [Export] public float MoveSpeedPhase2 { get; set; } = 4.2f;
    [Export] public float RotationSpeed { get; set; } = 10.0f;
    [Export] public float AttackRange { get; set; } = 2.4f;
    [Export] public float AttackDamage { get; set; } = 28.0f;
    [Export] public float AttackCooldownPhase1 { get; set; } = 1.6f;
    [Export] public float AttackCooldownPhase2 { get; set; } = 1.15f;

    [ExportGroup("Phase 2 & Adds")]
    [Export] public string AddScenePath { get; set; } = "res://scenes/actors/SkeletonWarrior.tscn";
    [Export] public int AddSummonCount { get; set; } = 2;
    [Export] public float MinSafeRadius { get; set; } = 6.5f;
    [Export] public float FireRingShrinkDuration { get; set; } = 24.0f;
    [Export] public float FireRingDps { get; set; } = 14.0f;

    public int CurrentPhase { get; private set; } = 1;
    public bool IsEngaged { get; private set; }
    public bool IsUninterruptible => _windupTimer > 0.0f;
    public IReadOnlyList<Node3D> SummonedAdds => _summonedAdds;
    public int SummonedAddCount => _summonedAdds.Count;
    public Godot.Collections.Array<Node3D> GetSummonedAdds()
    {
        var arr = new Godot.Collections.Array<Node3D>();
        foreach (var add in _summonedAdds)
        {
            if (IsInstanceValid(add))
            {
                arr.Add(add);
            }
        }
        return arr;
    }
    public float CurrentSafeRadius => _currentSafeRadius;
    public bool IsFireRingActive => _fireRingActive;

    private const string EnemyProjectilePath = "res://scenes/vfx/EnemyProjectile.tscn";
    private const string HitImpactVfxPath = "res://scenes/vfx/HitImpactVFX.tscn";
    private const string OrderCryVfxPath = "res://scenes/vfx/OrderCryVFX.tscn";
    private const string EnemyDeathVfxPath = "res://scenes/vfx/EnemyDeathVFX.tscn";

    private CharacterBody3D? _body;
    private DummyEnemy? _dummy;
    private HealthComponent? _health;
    private NavigationAgent3D? _navAgent;
    private HeroController? _hero;

    private Vector3 _spawnPosition;
    private readonly List<Node3D> _summonedAdds = new();
    private readonly List<Node3D> _activeTelegraphs = new();
    private MeshInstance3D? _fireRingMesh;
    private bool _fireRingActive;
    private float _currentSafeRadius;
    private float _fireRingTickTimer;

    private float _attackTimer;
    private float _specialTimer = 4.5f;
    private float _secondaryTimer = 6.0f;
    private float _repathTimer;
    private float _windupTimer;
    private string _pendingSpecial = "";
    private Vector3 _pendingSlamCenter;
    private readonly List<Vector3> _ashStormTargets = new();
    private int _teleportIdx;
    private bool _deathHandled;

    public override void _EnterTree()
    {
        AddToGroup("Bosses");
    }

    public override void _Ready()
    {
        _body = GetParent<CharacterBody3D>();
        _dummy = _body as DummyEnemy;
        if (_body == null)
        {
            return;
        }

        if (IsAlreadyDefeated())
        {
            _body.QueueFree();
            return;
        }

        _spawnPosition = _body.GlobalPosition;
        if (ArenaCenter == Vector3.Zero)
        {
            ArenaCenter = _spawnPosition;
        }
        _currentSafeRadius = ArenaRadius;

        _health = _body.GetNodeOrNull<HealthComponent>("HealthComponent");
        _navAgent = _body.GetNodeOrNull<NavigationAgent3D>("NavigationAgent3D");

        if (_navAgent != null)
        {
            _navAgent.PathDesiredDistance = Mathf.Max(_navAgent.PathDesiredDistance, 1.25f);
            _navAgent.TargetDesiredDistance = Mathf.Max(_navAgent.TargetDesiredDistance, 0.90f);
        }
        _body.FloorSnapLength = Mathf.Max(_body.FloorSnapLength, 0.25f);
        _body.FloorMaxAngle = Mathf.Max(_body.FloorMaxAngle, 0.8378f);

        if (_health != null)
        {
            _health.HealthChanged += OnHealthChanged;
        }
        if (EventBus.Instance != null)
        {
            EventBus.Instance.PlayerDied += OnPlayerDied;
        }
    }

    public override void _ExitTree()
    {
        if (_health != null && IsInstanceValid(_health))
        {
            _health.HealthChanged -= OnHealthChanged;
        }
        if (EventBus.Instance != null && IsInstanceValid(EventBus.Instance))
        {
            EventBus.Instance.PlayerDied -= OnPlayerDied;
        }
        CleanupHazards();
    }

    private bool IsAlreadyDefeated()
    {
        var gm = GameManager.Instance;
        if (gm == null || string.IsNullOrEmpty(BossId))
        {
            return false;
        }
        if (gm.DefeatedBosses.Contains(BossId))
        {
            return true;
        }
        if (string.Equals(BossId, "mor_gul", StringComparison.OrdinalIgnoreCase) &&
            gm.DefeatedBosses.Contains("morgul"))
        {
            return true;
        }
        return false;
    }

    private void OnHealthChanged(float current, float max)
    {
        if (_deathHandled || current <= 0.0f)
        {
            return;
        }

        _dummy?.SetHibernated(false, false);

        if (!IsEngaged && current < max)
        {
            EngageBoss();
        }

        if (CurrentPhase == 1 && max > 0.0f && current <= max * Phase2HpThreshold)
        {
            EnterPhase2();
        }
    }

    public void EngageBoss()
    {
        if (IsEngaged || _deathHandled)
        {
            return;
        }
        IsEngaged = true;
        _dummy?.SetHibernated(false, false);
        AudioManager.Instance?.PlayVo($"vo_{BossId}_intro");
        GD.Print($"[BossController] {BossDisplayName} ({BossTitle}) engaged!");
    }

    public void EnterPhase2()
    {
        if (CurrentPhase >= 2 || _deathHandled || _body == null)
        {
            return;
        }

        CurrentPhase = 2;
        IsEngaged = true;
        _dummy?.SetHibernated(false, false);
        GD.Print($"[BossController] {BossDisplayName} entered PHASE II!");

        AudioManager.Instance?.PlaySfx("sfx_cry");
        AudioManager.Instance?.PlayVo($"vo_{BossId}_phase2");
        SpawnBurstVfx(OrderCryVfxPath, _body.GlobalPosition, 1.8f);
        _dummy?.TriggerVisualFlash(1.0f);

        SummonAdds();

        if (Archetype == BossArchetype.Horn)
        {
            _specialTimer = 2.0f; // Trigger slam soon after phase 2 starts
        }
        else if (Archetype == BossArchetype.MorGul)
        {
            ActivateFireRing();
            _specialTimer = 2.4f; // Trigger Ash Storm soon after phase 2 starts
            _secondaryTimer = 4.5f;
        }
    }

    private void SummonAdds()
    {
        if (_body == null || !IsInsideTree() || AddSummonCount <= 0 || string.IsNullOrEmpty(AddScenePath))
        {
            return;
        }
        if (!ResourceLoader.Exists(AddScenePath))
        {
            return;
        }

        var addPacked = GameManager.GetOrLoadPinnedResource<PackedScene>(AddScenePath);
        if (addPacked == null)
        {
            return;
        }

        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        for (int i = 0; i < AddSummonCount; i++)
        {
            float angle = (i * Mathf.Pi) + 0.55f;
            float dist = Mathf.Min(4.2f, ArenaRadius * 0.45f);
            Vector3 offset = new Vector3(Mathf.Cos(angle) * dist, 0.0f, Mathf.Sin(angle) * dist);
            Vector3 spawnPos = ArenaCenter + offset;

            var addNode = addPacked.Instantiate<Node3D>();
            if (addNode is DummyEnemy addEnemy)
            {
                addEnemy.ResetsOnDeath = false;
                addEnemy.PersistSessionDeath = false;
                addEnemy.DropTable = null;
                addEnemy.XpReward = 15;
                addEnemy.GoldDropMin = 0;
                addEnemy.GoldDropMax = 0;
            }
            addNode.Position = spawnPos;
            parent.AddChild(addNode);

            var ai = addNode.GetNodeOrNull<EnemyAI>("EnemyAI");
            ai?.ResetSpawnPosition(spawnPos);
            _summonedAdds.Add(addNode);
        }

        GD.Print($"[BossController] {BossDisplayName} summoned {AddSummonCount} adds.");
    }

    private void ActivateFireRing()
    {
        if (_fireRingActive || !IsInsideTree())
        {
            return;
        }

        _fireRingActive = true;
        _currentSafeRadius = ArenaRadius;
        _fireRingTickTimer = 0.4f;

        var ringMesh = new CylinderMesh
        {
            TopRadius = _currentSafeRadius,
            BottomRadius = _currentSafeRadius,
            Height = 1.4f,
            RadialSegments = 48,
            Rings = 1,
            CapTop = false,
            CapBottom = false
        };

        var ringMat = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(1.0f, 0.34f, 0.08f, 0.48f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.38f, 0.06f),
            EmissionEnergyMultiplier = 3.2f
        };

        _fireRingMesh = new MeshInstance3D
        {
            Name = "MorGulFireRing",
            Mesh = ringMesh,
            MaterialOverride = ringMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = ArenaCenter + new Vector3(0.0f, 0.7f, 0.0f)
        };

        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        parent.AddChild(_fireRingMesh);
    }

    private void UpdateFireRing(float dt)
    {
        if (!_fireRingActive)
        {
            return;
        }

        float shrinkRate = (ArenaRadius - MinSafeRadius) / Mathf.Max(4.0f, FireRingShrinkDuration);
        _currentSafeRadius = Mathf.Max(MinSafeRadius, _currentSafeRadius - shrinkRate * dt);

        if (_fireRingMesh != null && IsInstanceValid(_fireRingMesh) && _fireRingMesh.Mesh is CylinderMesh cm)
        {
            cm.TopRadius = _currentSafeRadius;
            cm.BottomRadius = _currentSafeRadius;
        }

        _fireRingTickTimer -= dt;
        if (_fireRingTickTimer <= 0.0f)
        {
            _fireRingTickTimer = 0.5f;
            if (GameManager.Instance?.IsSpectatorMode != true &&
                _hero != null && IsInstanceValid(_hero) && !_hero.IsDead)
            {
                float dist = FlatDistance(_hero.GlobalPosition, ArenaCenter);
                if (dist > _currentSafeRadius && dist <= ArenaRadius + 6.0f)
                {
                    _hero.TakeDamage(FireRingDps * 0.5f, DamageType.Fire);
                }
            }
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_body == null || _deathHandled || (_dummy != null && _dummy.IsDead))
        {
            return;
        }

        float dt = (float)delta;
        if (GameManager.Instance?.IsSpectatorMode == true)
        {
            MoveWithGravity(Vector3.Zero, dt);
            _dummy?.PlayAnimation(_dummy.IdleAnimName);
            return;
        }

        if (_attackTimer > 0.0f) _attackTimer -= dt;
        if (_specialTimer > 0.0f) _specialTimer -= dt;
        if (_secondaryTimer > 0.0f) _secondaryTimer -= dt;

        if (_fireRingActive)
        {
            UpdateFireRing(dt);
        }

        if (_hero == null || !IsInstanceValid(_hero))
        {
            _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        }

        if (_hero == null || _hero.IsDead)
        {
            MoveWithGravity(Vector3.Zero, dt);
            _dummy?.PlayAnimation(_dummy.IdleAnimName);
            return;
        }

        float distToHero = FlatDistance(_body.GlobalPosition, _hero.GlobalPosition);
        if (!IsEngaged)
        {
            MoveWithGravity(Vector3.Zero, dt);
            _dummy?.PlayAnimation(_dummy.IdleAnimName);
            if (distToHero <= AggroRange)
            {
                EngageBoss();
            }
            return;
        }

        // Handle active windup telegraph (Shield Bash, Radial Slam, Ash Storm)
        if (_windupTimer > 0.0f)
        {
            _windupTimer -= dt;
            MoveWithGravity(Vector3.Zero, dt);
            FaceTarget(_hero.GlobalPosition, dt);
            if (_windupTimer <= 0.0f)
            {
                ExecutePendingSpecial();
            }
            return;
        }

        if (Archetype == BossArchetype.Horn)
        {
            ProcessHorn(distToHero, dt);
        }
        else
        {
            ProcessMorGul(distToHero, dt);
        }
    }

    private void ProcessHorn(float distToHero, float dt)
    {
        if (_body == null || _hero == null) return;

        FaceTarget(_hero.GlobalPosition, dt);

        if (CurrentPhase >= 2 && _specialTimer <= 0.0f && distToHero <= 5.5f)
        {
            StartHornGroundSlam();
            return;
        }

        if (_secondaryTimer <= 0.0f && distToHero <= 3.6f)
        {
            StartHornShieldBash();
            return;
        }

        if (distToHero > AttackRange)
        {
            float speed = CurrentPhase >= 2 ? MoveSpeedPhase2 : MoveSpeedPhase1;
            NavigateToward(_hero.GlobalPosition, speed, dt);
            _dummy?.PlayAnimation(_dummy.WalkAnimName);
        }
        else
        {
            MoveWithGravity(Vector3.Zero, dt);
            if (_attackTimer <= 0.0f)
            {
                _attackTimer = CurrentPhase >= 2 ? AttackCooldownPhase2 : AttackCooldownPhase1;
                string atkAnim = CurrentPhase >= 2 ? "Sword_Regular_B" : "Sword_Regular_A";
                _dummy?.PlayAnimation(atkAnim, force: true);
                _hero.TakeDamage(AttackDamage, DamageType.Physical);
                AudioManager.Instance?.PlaySfx("sfx_swing", -13.0f);
            }
            else if (!IsAttackAnimationPlaying("Sword_Regular_A", "Sword_Regular_B"))
            {
                _dummy?.PlayAnimation(_dummy.IdleAnimName);
            }
        }
    }

    private void StartHornShieldBash()
    {
        if (_body == null) return;
        _secondaryTimer = CurrentPhase >= 2 ? 5.0f : 6.0f;
        _windupTimer = 0.65f;
        _pendingSpecial = "horn_shield_bash";
        _pendingSlamCenter = _body.GlobalPosition;
        _dummy?.PlayAnimation("Shield_OneShot", force: true);
        SpawnTelegraphCircle(_body.GlobalPosition, 2.8f, new Color(1.0f, 0.55f, 0.15f, 0.45f), 0.65f);
    }

    private void StartHornGroundSlam()
    {
        if (_body == null) return;
        _specialTimer = 6.5f;
        _windupTimer = 0.90f;
        _pendingSpecial = "horn_ground_slam";
        _pendingSlamCenter = _body.GlobalPosition;
        _dummy?.PlayAnimation("Sword_Regular_C", force: true);
        SpawnTelegraphCircle(_body.GlobalPosition, 4.2f, new Color(1.0f, 0.22f, 0.08f, 0.50f), 0.90f);
    }

    private void ProcessMorGul(float distToHero, float dt)
    {
        if (_body == null || _hero == null) return;

        FaceTarget(_hero.GlobalPosition, dt);
        MoveWithGravity(Vector3.Zero, dt);

        if (CurrentPhase >= 2 && _specialTimer <= 0.0f)
        {
            StartMorGulAshStorm();
            return;
        }

        if (_secondaryTimer <= 0.0f)
        {
            _secondaryTimer = CurrentPhase >= 2 ? 5.2f : 6.5f;
            PerformMorGulTeleport();
        }

        if (_attackTimer <= 0.0f)
        {
            _attackTimer = CurrentPhase >= 2 ? AttackCooldownPhase2 : AttackCooldownPhase1;
            _dummy?.PlayAnimation("OverhandThrow", force: true);
            FireMorGulSoulVolley();
        }
        else if (!IsAttackAnimationPlaying("OverhandThrow"))
        {
            _dummy?.PlayAnimation(_dummy.IdleAnimName);
        }
    }

    private bool IsAttackAnimationPlaying(params string[] animNames)
    {
        var player = _dummy?.AnimPlayer;
        if (player == null || !IsInstanceValid(player) || !player.IsPlaying())
        {
            return false;
        }
        string current = player.CurrentAnimation;
        foreach (string name in animNames)
        {
            if (current == name)
            {
                return true;
            }
        }
        return false;
    }

    private void PerformMorGulTeleport()
    {
        if (_body == null || _hero == null) return;

        SpawnBurstVfx(EnemyDeathVfxPath, _body.GlobalPosition, 1.1f);

        Vector3[] offsets =
        {
            new Vector3(0.0f, 0.0f, -ArenaRadius * 0.52f),
            new Vector3(ArenaRadius * 0.52f, 0.0f, 0.0f),
            new Vector3(0.0f, 0.0f, ArenaRadius * 0.52f),
            new Vector3(-ArenaRadius * 0.52f, 0.0f, 0.0f)
        };

        _teleportIdx = (_teleportIdx + 1) % offsets.Length;
        Vector3 candidate = ArenaCenter + offsets[_teleportIdx];
        if (FlatDistance(candidate, _hero.GlobalPosition) < 4.0f)
        {
            _teleportIdx = (_teleportIdx + 1) % offsets.Length;
            candidate = ArenaCenter + offsets[_teleportIdx];
        }

        _body.GlobalPosition = new Vector3(candidate.X, _body.GlobalPosition.Y, candidate.Z);
        _body.ResetPhysicsInterpolation();
        SpawnBurstVfx(OrderCryVfxPath, _body.GlobalPosition, 1.0f);
        AudioManager.Instance?.PlaySfx("sfx_obelisk", -16.0f);
    }

    private void FireMorGulSoulVolley()
    {
        if (_body == null || _hero == null || !IsInsideTree()) return;
        if (!ResourceLoader.Exists(EnemyProjectilePath)) return;

        var packed = GameManager.GetOrLoadPinnedResource<PackedScene>(EnemyProjectilePath);
        if (packed == null) return;

        Vector3 toHero = _hero.GlobalPosition - _body.GlobalPosition;
        toHero.Y = 0.0f;
        Vector3 baseDir = toHero.LengthSquared() > 0.001f ? toHero.Normalized() : Vector3.Forward;

        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        float[] spreadDeg = { -18.0f, 0.0f, 18.0f };
        foreach (float deg in spreadDeg)
        {
            Vector3 dir = baseDir.Rotated(Vector3.Up, Mathf.DegToRad(deg));
            var proj = packed.Instantiate<EnemyProjectile>();
            parent.AddChild(proj);
            proj.GlobalPosition = _body.GlobalPosition + new Vector3(0.0f, 1.3f, 0.0f) + dir * 0.75f;
            proj.Initialize(
                _body,
                dir,
                AttackDamage,
                11.5f,
                DamageType.Fire,
                new Color(1.0f, 0.36f, 0.14f),
                isArrow: false,
                maxRange: Mathf.Max(ArenaRadius * 1.6f, 18.0f));
        }

        AudioManager.Instance?.PlaySfx("sfx_fireball", -13.0f);
    }

    private void StartMorGulAshStorm()
    {
        if (_hero == null) return;

        _specialTimer = 5.5f;
        _windupTimer = 1.2f;
        _pendingSpecial = "morgul_ash_storm";
        _ashStormTargets.Clear();

        Vector3 heroPos = _hero.GlobalPosition;
        Vector3[] offsets =
        {
            Vector3.Zero,
            new Vector3(2.8f, 0.0f, 1.8f),
            new Vector3(-2.6f, 0.0f, -2.0f)
        };

        foreach (var off in offsets)
        {
            Vector3 spot = heroPos + off;
            Vector3 delta = spot - ArenaCenter;
            delta.Y = 0.0f;
            float maxR = Mathf.Max(2.0f, ArenaRadius - 2.0f);
            if (delta.Length() > maxR)
            {
                spot = ArenaCenter + delta.Normalized() * maxR;
            }
            spot.Y = ArenaCenter.Y;
            _ashStormTargets.Add(spot);
            SpawnTelegraphCircle(spot, 2.4f, new Color(1.0f, 0.25f, 0.06f, 0.52f), 1.2f);
        }

        _dummy?.PlayAnimation("Idle_Lantern", force: true);
    }

    private void ExecutePendingSpecial()
    {
        if (_body == null) return;

        switch (_pendingSpecial)
        {
            case "horn_shield_bash":
                if (_hero != null && IsInstanceValid(_hero) && !_hero.IsDead)
                {
                    float dist = FlatDistance(_hero.GlobalPosition, _body.GlobalPosition);
                    if (dist <= 3.1f)
                    {
                        Vector3 knock = (_hero.GlobalPosition - _body.GlobalPosition);
                        knock.Y = 0.0f;
                        knock = knock.LengthSquared() > 0.001f ? knock.Normalized() : Vector3.Forward;
                        _hero.TakeDamage(AttackDamage * 1.45f, DamageType.Physical);
                        _hero.ApplyStunAndKnockback(0.9f, knock * 8.5f);
                        SpawnBurstVfx(HitImpactVfxPath, _hero.GlobalPosition + Vector3.Up, 1.3f);
                        AudioManager.Instance?.PlaySfx("sfx_hit", -11.0f);
                    }
                }
                break;

            case "horn_ground_slam":
                SpawnBurstVfx(HitImpactVfxPath, _pendingSlamCenter + Vector3.Up * 0.4f, 2.4f);
                AudioManager.Instance?.PlaySfx("sfx_hit", -9.0f);
                if (_hero != null && IsInstanceValid(_hero) && !_hero.IsDead)
                {
                    float dist = FlatDistance(_hero.GlobalPosition, _pendingSlamCenter);
                    if (dist <= 4.3f)
                    {
                        Vector3 knock = (_hero.GlobalPosition - _pendingSlamCenter);
                        knock.Y = 0.0f;
                        knock = knock.LengthSquared() > 0.001f ? knock.Normalized() : Vector3.Forward;
                        _hero.TakeDamage(AttackDamage * 1.70f, DamageType.Physical);
                        _hero.ApplyStunAndKnockback(0.6f, knock * 9.5f);
                    }
                }
                break;

            case "morgul_ash_storm":
                AudioManager.Instance?.PlaySfx("sfx_fireball", -10.0f);
                bool hitHero = false;
                foreach (var spot in _ashStormTargets)
                {
                    SpawnBurstVfx(HitImpactVfxPath, spot + Vector3.Up * 0.5f, 1.8f);
                    if (!hitHero && _hero != null && IsInstanceValid(_hero) && !_hero.IsDead)
                    {
                        if (FlatDistance(_hero.GlobalPosition, spot) <= 2.5f)
                        {
                            _hero.TakeDamage(36.0f, DamageType.Fire);
                            hitHero = true;
                        }
                    }
                }
                _ashStormTargets.Clear();
                break;
        }

        _pendingSpecial = "";
    }

    private void SpawnTelegraphCircle(Vector3 center, float radius, Color color, float duration)
    {
        if (!IsInsideTree()) return;

        var disc = new CylinderMesh
        {
            TopRadius = radius,
            BottomRadius = radius,
            Height = 0.04f,
            RadialSegments = 32
        };

        var mat = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = new Color(color.R, color.G, color.B),
            EmissionEnergyMultiplier = 2.4f
        };

        var node = new MeshInstance3D
        {
            Mesh = disc,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(center.X, center.Y + 0.06f, center.Z)
        };

        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        parent.AddChild(node);
        _activeTelegraphs.Add(node);

        var timer = GetTree().CreateTimer(duration);
        timer.Timeout += () =>
        {
            if (IsInstanceValid(this))
            {
                _activeTelegraphs.Remove(node);
            }
            if (IsInstanceValid(node))
            {
                node.QueueFree();
            }
        };
    }

    private void SpawnBurstVfx(string path, Vector3 pos, float scale)
    {
        if (!IsInsideTree() || !ResourceLoader.Exists(path)) return;
        var packed = GameManager.GetOrLoadPinnedResource<PackedScene>(path);
        if (packed == null) return;

        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        var vfx = packed.Instantiate<Node3D>();
        vfx.Position = pos;
        vfx.Scale = new Vector3(scale, scale, scale);
        parent.AddChild(vfx);

        foreach (Node child in vfx.GetChildren())
        {
            if (child is GpuParticles3D gp)
            {
                gp.Emitting = true;
            }
        }

        var timer = GetTree().CreateTimer(0.85f);
        timer.Timeout += () =>
        {
            if (IsInstanceValid(vfx))
            {
                vfx.QueueFree();
            }
        };
    }

    public void OnBossDied()
    {
        if (_deathHandled)
        {
            return;
        }
        _deathHandled = true;
        IsEngaged = false;
        _windupTimer = 0.0f;
        _pendingSpecial = "";

        CleanupHazards();

        AudioManager.Instance?.PlayVo($"vo_{BossId}_death");

        if (Archetype == BossArchetype.Horn || string.Equals(BossId, "horn", StringComparison.OrdinalIgnoreCase))
        {
            GrantChaliceShard1();
        }

        EventBus.Instance?.EmitBossDefeated(BossId);
        GD.Print($"[BossController] {BossDisplayName} defeated! BossDefeated('{BossId}') emitted.");
    }

    private void GrantChaliceShard1()
    {
        var gm = GameManager.Instance;
        gm?.GrantChaliceShard("shard_1");

        const string shardPath = "res://data/items/chalice_shard_1.tres";
        var shard = GameManager.GetOrLoadPinnedResource<ItemData>(shardPath);
        if (shard == null)
        {
            return;
        }

        var hero = IsInsideTree() ? GetTree().GetFirstNodeInGroup("Hero") as HeroController : null;
        if (hero != null)
        {
            bool alreadyHas = (hero.Inventory?.CountItemById("chalice_shard_1") ?? 0) > 0;
            if (!alreadyHas)
            {
                bool added = hero.Inventory?.TryAddItem(shard) == true ||
                             (gm != null && gm.TryAddStashItem(shard));
                if (added)
                {
                    EventBus.Instance?.EmitItemPickedUp("chalice_shard_1");
                    AudioManager.Instance?.PlaySfx("sfx_pickup");
                }
                else
                {
                    SpawnShardWorldItem(shard);
                }
            }
        }
        else
        {
            SpawnShardWorldItem(shard);
        }
    }

    private void SpawnShardWorldItem(ItemData shard)
    {
        if (_body == null || !IsInsideTree())
        {
            return;
        }

        var wiPacked = GameManager.GetOrLoadPinnedResource<PackedScene>("res://scenes/items/WorldItem.tscn");
        if (wiPacked == null) return;

        var worldItem = wiPacked.Instantiate<WorldItem>();
        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        worldItem.Position = _body.GlobalPosition + new Vector3(0.0f, 0.0f, 1.0f);
        parent.AddChild(worldItem);
        worldItem.Initialize(shard);
    }

    private void OnPlayerDied()
    {
        if (_deathHandled || (_dummy != null && _dummy.IsDead))
        {
            return;
        }
        ResetEncounter();
    }

    public void ResetEncounter()
    {
        if (_deathHandled || _body == null)
        {
            return;
        }

        CurrentPhase = 1;
        IsEngaged = false;
        _windupTimer = 0.0f;
        _pendingSpecial = "";
        _attackTimer = 0.5f;
        _specialTimer = 4.5f;
        _secondaryTimer = 6.0f;
        _currentSafeRadius = ArenaRadius;

        CleanupHazards();
        CleanupSummonedAdds();

        _dummy?.ClearStatusEffects();
        _health?.ResetHealth();
        _body.GlobalPosition = _spawnPosition;
        _body.Velocity = Vector3.Zero;
        _body.ResetPhysicsInterpolation();
        _dummy?.PlayAnimation(_dummy.IdleAnimName, force: true);
        GD.Print($"[BossController] {BossDisplayName} encounter reset.");
    }

    private void CleanupSummonedAdds()
    {
        foreach (var add in _summonedAdds)
        {
            if (IsInstanceValid(add))
            {
                add.QueueFree();
            }
        }
        _summonedAdds.Clear();
    }

    private void CleanupHazards()
    {
        _fireRingActive = false;
        if (_fireRingMesh != null && IsInstanceValid(_fireRingMesh))
        {
            _fireRingMesh.QueueFree();
        }
        _fireRingMesh = null;

        foreach (var t in _activeTelegraphs)
        {
            if (IsInstanceValid(t))
            {
                t.QueueFree();
            }
        }
        _activeTelegraphs.Clear();
        _ashStormTargets.Clear();
    }

    private void NavigateToward(Vector3 targetPos, float speed, float dt)
    {
        if (_body == null) return;

        _repathTimer -= dt;
        if (_navAgent != null)
        {
            float targetShiftSq = _navAgent.TargetPosition.DistanceSquaredTo(targetPos);
            Vector3[] curPath = _navAgent.GetCurrentNavigationPath();
            bool hasPath = curPath != null && curPath.Length > 0;
            if (!hasPath || (_repathTimer <= 0.0f && targetShiftSq > 0.04f) || targetShiftSq > 0.64f)
            {
                _repathTimer = 0.15f;
                _navAgent.TargetPosition = targetPos;
            }
        }

        Vector3 nextPos = targetPos;
        if (_navAgent != null && !_navAgent.IsNavigationFinished())
        {
            nextPos = _navAgent.GetNextPathPosition();
            Vector3[] path = _navAgent.GetCurrentNavigationPath();
            int idx = _navAgent.GetCurrentNavigationPathIndex();
            if (path != null && idx >= 0 && idx < path.Length)
            {
                while (idx < path.Length - 1)
                {
                    float dHoriz = FlatDistance(_body.GlobalPosition, path[idx]);
                    if (dHoriz < 0.65f)
                    {
                        idx++;
                        continue;
                    }
                    if (dHoriz < 1.35f)
                    {
                        Vector3 seg = path[idx + 1] - path[idx];
                        seg.Y = 0.0f;
                        Vector3 toWp = path[idx] - _body.GlobalPosition;
                        toWp.Y = 0.0f;
                        if (seg.LengthSquared() > 0.001f && toWp.Dot(seg) < 0.0f)
                        {
                            idx++;
                            continue;
                        }
                    }
                    break;
                }
                nextPos = (idx >= path.Length - 1 && FlatDistance(_body.GlobalPosition, path[idx]) < 0.65f)
                    ? targetPos
                    : path[idx];
            }
        }

        Vector3 dir = nextPos - _body.GlobalPosition;
        dir.Y = 0.0f;
        if (dir.LengthSquared() < 0.04f)
        {
            dir = targetPos - _body.GlobalPosition;
            dir.Y = 0.0f;
        }

        Vector3 horiz = dir.LengthSquared() > 0.001f ? dir.Normalized() * speed : Vector3.Zero;
        MoveWithGravity(horiz, dt);
    }

    private void FaceTarget(Vector3 targetPos, float dt)
    {
        if (_body == null) return;
        Vector3 toTarget = targetPos - _body.GlobalPosition;
        toTarget.Y = 0.0f;
        if (toTarget.LengthSquared() > 0.001f)
        {
            float yaw = Mathf.Atan2(toTarget.X, toTarget.Z);
            _body.Rotation = new Vector3(0.0f, Mathf.LerpAngle(_body.Rotation.Y, yaw, RotationSpeed * dt), 0.0f);
        }
    }

    private void MoveWithGravity(Vector3 horizontalVelocity, float dt)
    {
        if (_body == null) return;
        float vy = _body.Velocity.Y;
        if (!_body.IsOnFloor())
        {
            vy -= 20.0f * dt;
        }
        else if (vy < 0.0f)
        {
            vy = -0.1f;
        }
        _body.Velocity = new Vector3(horizontalVelocity.X, vy, horizontalVelocity.Z);
        _body.MoveAndSlide();
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
