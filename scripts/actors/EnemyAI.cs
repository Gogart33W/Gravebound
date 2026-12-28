using Godot;
using Gravebound.Combat;

namespace Gravebound.Actors;

[GlobalClass]
public partial class EnemyAI : Node
{
    public enum State { Idle, Chase, ReturnToSpawn, Attack, Dead }

    [Export] public float AggroRange { get; set; } = 9.0f;
    [Export] public float LeashRange { get; set; } = 18.0f;
    [Export] public float AttackRange { get; set; } = 1.9f;
    [Export] public float MoveSpeed { get; set; } = 3.2f;
    [Export] public float RotationSpeed { get; set; } = 10.0f;
    [Export] public float AttackDamage { get; set; } = 12.0f;
    [Export] public float AttackCooldown { get; set; } = 1.4f;

    [ExportGroup("Ranged & Caster")]
    [Export] public bool IsRanged { get; set; } = false;
    [Export] public float PreferredRange { get; set; } = 8.5f;
    [Export] public float KiteDistance { get; set; } = 3.5f;
    [Export] public float ProjectileSpeed { get; set; } = 12.0f;
    [Export] public DamageType ProjectileDamageType { get; set; } = DamageType.Physical;
    [Export] public Color ProjectileColor { get; set; } = new Color(0.75f, 0.28f, 1.0f);
    [Export] public bool ProjectileIsArrow { get; set; } = false;
    [Export] public string ProjectileScenePath { get; set; } = "res://scenes/vfx/EnemyProjectile.tscn";

    [ExportGroup("Animations")]
    [Export] public string IdleAnim { get; set; } = "Zombie_Idle";
    [Export] public string WalkAnim { get; set; } = "Zombie_Walk_Fwd";
    [Export] public string AttackAnim { get; set; } = "Punch_Jab";
    [Export] public string HitAnim { get; set; } = "Hit_Chest";
    [Export] public string DeathAnim { get; set; } = "Death01";

    public State CurrentState { get; private set; } = State.Idle;
    public Vector3 SpawnPosition => _spawnPosition;

    private CharacterBody3D? _body;
    private DummyEnemy? _dummy;
    private NavigationAgent3D? _navAgent;
    private HealthComponent? _health;
    private AnimationPlayer? _animPlayer;
    private HeroController? _hero;
    private PackedScene? _projectileScene;

    private Vector3 _spawnPosition;
    private float _attackTimer;
    private float _repathTimer;
    private float _stunTimer;
    private float _staggerTimer;
    private string _currentAnim = "";

    public bool IsStunned => _stunTimer > 0.0f || (_body is DummyEnemy d && d.IsStunned);
    public bool IsStaggered => _staggerTimer > 0.0f;
    public bool IsHibernated { get; private set; }

    public void SetHibernated(bool hibernated)
    {
        if (hibernated)
        {
            if (CurrentState != State.Idle || IsStunned || IsStaggered)
            {
                return;
            }
            IsHibernated = true;
            SetPhysicsProcess(false);
            if (_body != null)
            {
                _body.Velocity = Vector3.Zero;
            }
            if (_animPlayer != null && IsInstanceValid(_animPlayer))
            {
                _animPlayer.Active = false;
            }
        }
        else if (IsHibernated)
        {
            IsHibernated = false;
            SetPhysicsProcess(true);
            if (_animPlayer != null && IsInstanceValid(_animPlayer))
            {
                _animPlayer.Active = true;
            }
            _body?.ResetPhysicsInterpolation();
        }
    }

    public void ResetSpawnPosition(Vector3 spawnPos)
    {
        _spawnPosition = spawnPos;
    }

    public void ApplyStun(float seconds)
    {
        if (CurrentState == State.Dead || seconds <= 0.0f)
        {
            return;
        }
        if (IsHibernated) SetHibernated(false);
        _stunTimer = Mathf.Max(_stunTimer, seconds);
    }

    public void ApplyHitStagger(float seconds)
    {
        if (CurrentState == State.Dead || seconds <= 0.0f || IsStunned)
        {
            return;
        }
        if (IsHibernated) SetHibernated(false);
        _staggerTimer = Mathf.Max(_staggerTimer, seconds);
        PlayAnim(ResolveHitAnim(), force: true);
    }

    public override void _Ready()
    {
        _body = GetParent<CharacterBody3D>();
        if (_body == null) return;

        _dummy = _body as DummyEnemy;
        _spawnPosition = _body.GlobalPosition;
        _navAgent = _body.GetNodeOrNull<NavigationAgent3D>("NavigationAgent3D");
        _health = _body.GetNodeOrNull<HealthComponent>("HealthComponent");
        ResolveAnimPlayer();

        if (_navAgent != null)
        {
            _navAgent.PathDesiredDistance = Mathf.Max(_navAgent.PathDesiredDistance, 1.25f);
            _navAgent.TargetDesiredDistance = Mathf.Max(_navAgent.TargetDesiredDistance, 0.90f);
        }
        _body.FloorSnapLength = Mathf.Max(_body.FloorSnapLength, 0.25f);
        _body.FloorMaxAngle = Mathf.Max(_body.FloorMaxAngle, 0.8378f);

        if (_health != null)
        {
            _health.Died += OnDied;
        }
    }

    public override void _ExitTree()
    {
        if (_health != null && IsInstanceValid(_health))
        {
            _health.Died -= OnDied;
        }
    }

    private void ResolveAnimPlayer()
    {
        if (_animPlayer != null && IsInstanceValid(_animPlayer))
        {
            return;
        }
        _animPlayer = _dummy?.AnimPlayer
                   ?? _body?.GetNodeOrNull<AnimationPlayer>("AnimationPlayer")
                   ?? _body?.GetNodeOrNull<AnimationPlayer>("CharacterModel/AnimationPlayer");
    }

    private void OnDied()
    {
        IsHibernated = false;
        SetPhysicsProcess(true);
        if (_animPlayer != null && IsInstanceValid(_animPlayer))
        {
            _animPlayer.Active = true;
        }
        CurrentState = State.Dead;
        _stunTimer = 0.0f;
        _staggerTimer = 0.0f;
        if (_body != null)
        {
            _body.Velocity = Vector3.Zero;
        }
        PlayAnim(ResolveDeathAnim(), force: true);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_body == null || CurrentState == State.Dead) return;
        ResolveAnimPlayer();

        float dt = (float)delta;
        if (_attackTimer > 0.0f) _attackTimer -= dt;

        if (_stunTimer > 0.0f)
        {
            _stunTimer = Mathf.Max(0.0f, _stunTimer - dt);
        }

        if (_staggerTimer > 0.0f)
        {
            _staggerTimer = Mathf.Max(0.0f, _staggerTimer - dt);
        }

        if (IsStunned)
        {
            MoveWithGravity(Vector3.Zero, dt);
            PlayAnim(ResolveIdleAnim());
            return;
        }

        if (_staggerTimer > 0.0f)
        {
            MoveWithGravity(Vector3.Zero, dt);
            return;
        }

        if (_hero == null || !IsInstanceValid(_hero))
        {
            _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        }

        float distFromSpawn = FlatDistance(_body.GlobalPosition, _spawnPosition);

        if (_hero == null || _hero.IsDead || Core.GameManager.Instance?.IsSpectatorMode == true)
        {
            if (distFromSpawn > 1.5f)
            {
                CurrentState = State.ReturnToSpawn;
                ProcessReturnToSpawn(distFromSpawn, dt);
            }
            else
            {
                CurrentState = State.Idle;
                MoveWithGravity(Vector3.Zero, dt);
                PlayAnim(ResolveIdleAnim());
            }
            return;
        }

        float distToHero = FlatDistance(_body.GlobalPosition, _hero.GlobalPosition);

        switch (CurrentState)
        {
            case State.Idle:
                MoveWithGravity(Vector3.Zero, dt);
                PlayAnim(ResolveIdleAnim());
                if (distToHero <= AggroRange)
                {
                    CurrentState = State.Chase;
                    _repathTimer = 0.0f;
                }
                break;

            case State.Chase:
                if (distFromSpawn > LeashRange)
                {
                    CurrentState = State.ReturnToSpawn;
                    _repathTimer = 0.0f;
                    break;
                }
                float enterAttackRange = IsRanged && PreferredRange > 0.0f
                    ? Mathf.Min(AttackRange, PreferredRange)
                    : AttackRange;
                if (distToHero <= enterAttackRange)
                {
                    CurrentState = State.Attack;
                    MoveWithGravity(Vector3.Zero, dt);
                    break;
                }

                NavigateToward(_hero.GlobalPosition, MoveSpeed, dt);
                PlayAnim(ResolveWalkAnim());
                break;

            case State.ReturnToSpawn:
                if (distToHero <= AggroRange * 0.65f && distFromSpawn <= LeashRange * 0.60f)
                {
                    CurrentState = State.Chase;
                    _repathTimer = 0.0f;
                    break;
                }
                ProcessReturnToSpawn(distFromSpawn, dt);
                break;

            case State.Attack:
                if (distFromSpawn > LeashRange)
                {
                    CurrentState = State.ReturnToSpawn;
                    _repathTimer = 0.0f;
                    break;
                }
                if (distToHero > AttackRange + 0.55f)
                {
                    CurrentState = State.Chase;
                    _repathTimer = 0.0f;
                    break;
                }

                Vector3 toHero = _hero.GlobalPosition - _body.GlobalPosition;
                toHero.Y = 0.0f;
                if (toHero.LengthSquared() > 0.001f)
                {
                    float targetYaw = Mathf.Atan2(toHero.X, toHero.Z);
                    _body.Rotation = new Vector3(0.0f, Mathf.LerpAngle(_body.Rotation.Y, targetYaw, RotationSpeed * dt), 0.0f);
                }

                Vector3 attackMoveVel = Vector3.Zero;
                bool isKiting = IsRanged && KiteDistance > 0.0f && distToHero < KiteDistance && distFromSpawn < LeashRange - 1.2f;
                if (isKiting && toHero.LengthSquared() > 0.001f)
                {
                    Vector3 away = (-toHero).Normalized();
                    attackMoveVel = away * (MoveSpeed * 0.72f);
                }

                MoveWithGravity(attackMoveVel, dt);

                if (_attackTimer <= 0.0f)
                {
                    _attackTimer = AttackCooldown;
                    PlayAnim(ResolveAttackAnim(), force: true);
                    if (IsRanged)
                    {
                        FireProjectileAtHero();
                    }
                    else
                    {
                        _hero.TakeDamage(AttackDamage, DamageType.Physical);
                        Core.AudioManager.Instance?.PlaySfx("sfx_swing", -16.0f);
                    }
                }
                else if (isKiting)
                {
                    PlayAnim(ResolveWalkAnim());
                }
                else if (_animPlayer == null || !_animPlayer.IsPlaying() || _currentAnim != ResolveAttackAnim())
                {
                    PlayAnim(ResolveIdleAnim());
                }
                break;
        }
    }

    private void ProcessReturnToSpawn(float distFromSpawn, float dt)
    {
        if (_body == null) return;

        if (distFromSpawn <= 1.25f)
        {
            CurrentState = State.Idle;
            MoveWithGravity(Vector3.Zero, dt);
            PlayAnim(ResolveIdleAnim());
            return;
        }

        NavigateToward(_spawnPosition, MoveSpeed * 1.15f, dt);
        PlayAnim(ResolveWalkAnim());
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
                // Advance horizontally past waypoints already reached or passed in XZ regardless of NavMesh Y quantization offset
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

        Vector3 horizontalVel = Vector3.Zero;
        if (dir.LengthSquared() > 0.001f)
        {
            dir = dir.Normalized();
            horizontalVel = new Vector3(dir.X * speed, 0.0f, dir.Z * speed);
            float targetYaw = Mathf.Atan2(dir.X, dir.Z);
            _body.Rotation = new Vector3(0.0f, Mathf.LerpAngle(_body.Rotation.Y, targetYaw, RotationSpeed * dt), 0.0f);
        }

        MoveWithGravity(horizontalVel, dt);
    }

    private void FireProjectileAtHero()
    {
        if (_body == null || _hero == null || !IsInsideTree())
        {
            return;
        }

        if ((_projectileScene == null || !IsInstanceValid(_projectileScene)) &&
            ResourceLoader.Exists(ProjectileScenePath))
        {
            _projectileScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(ProjectileScenePath);
        }

        if (_projectileScene == null)
        {
            return;
        }

        Vector3 toHero = _hero.GlobalPosition - _body.GlobalPosition;
        toHero.Y = 0.0f;
        Vector3 dir = toHero.LengthSquared() > 0.001f ? toHero.Normalized() : Vector3.Forward;

        var proj = _projectileScene.Instantiate<EnemyProjectile>();
        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        parent.AddChild(proj);
        proj.GlobalPosition = _body.GlobalPosition + new Vector3(0.0f, 1.15f, 0.0f) + dir * 0.65f;
        proj.Initialize(
            _body,
            dir,
            AttackDamage,
            ProjectileSpeed,
            ProjectileDamageType,
            ProjectileColor,
            ProjectileIsArrow,
            Mathf.Max(AttackRange + 4.0f, 14.0f));

        Core.AudioManager.Instance?.PlaySfx(ProjectileIsArrow ? "sfx_swing" : "sfx_fireball", -15.0f);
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

    private string ResolveIdleAnim() => PickAvailableAnim(IdleAnim, _dummy?.IdleAnimName, "Idle", "Zombie_Idle");
    private string ResolveWalkAnim() => PickAvailableAnim(WalkAnim, _dummy?.WalkAnimName, "Walking_A", "Zombie_Walk_Fwd");
    private string ResolveAttackAnim() => PickAvailableAnim(AttackAnim, _dummy?.AttackAnimName, "1H_Melee_Attack_Chop", "Punch_Jab");
    private string ResolveHitAnim() => PickAvailableAnim(HitAnim, _dummy?.HitAnimName, "Hit_A", "Hit_Chest");
    private string ResolveDeathAnim() => PickAvailableAnim(DeathAnim, _dummy?.DeathAnimName, "Death_A", "Death01");

    private string PickAvailableAnim(string primary, string? secondary, string fallbackA, string fallbackB)
    {
        if (_animPlayer == null) return primary;
        if (!string.IsNullOrEmpty(primary) && _animPlayer.HasAnimation(primary)) return primary;
        if (!string.IsNullOrEmpty(secondary) && _animPlayer.HasAnimation(secondary)) return secondary;
        if (_animPlayer.HasAnimation(fallbackA)) return fallbackA;
        if (_animPlayer.HasAnimation(fallbackB)) return fallbackB;
        return primary;
    }

    private void PlayAnim(string animName, bool force = false)
    {
        if (_animPlayer == null || string.IsNullOrEmpty(animName) || !_animPlayer.HasAnimation(animName))
        {
            return;
        }
        if (!force && _currentAnim == animName && _animPlayer.IsPlaying())
        {
            return;
        }
        _currentAnim = animName;
        if (force && _animPlayer.IsPlaying() && _animPlayer.CurrentAnimation == animName)
        {
            _animPlayer.Seek(0.0, true);
        }
        _animPlayer.Play(animName, customBlend: 0.12);
    }
}
