using Godot;
using Gravebound.Combat;

namespace Gravebound.Actors;

[GlobalClass]
public partial class EnemyAI : Node
{
    public enum State { Idle, Chase, Attack, Dead }

    [Export] public float AggroRange { get; set; } = 9.0f;
    [Export] public float LeashRange { get; set; } = 18.0f;
    [Export] public float AttackRange { get; set; } = 1.9f;
    [Export] public float MoveSpeed { get; set; } = 3.2f;
    [Export] public float RotationSpeed { get; set; } = 10.0f;
    [Export] public float AttackDamage { get; set; } = 12.0f;
    [Export] public float AttackCooldown { get; set; } = 1.4f;

    public State CurrentState { get; private set; } = State.Idle;

    private CharacterBody3D? _body;
    private NavigationAgent3D? _navAgent;
    private HealthComponent? _health;
    private AnimationPlayer? _animPlayer;
    private HeroController? _hero;

    private Vector3 _spawnPosition;
    private float _attackTimer;
    private float _repathTimer;
    private float _stunTimer;
    private string _currentAnim = "";

    public bool IsStunned => _stunTimer > 0.0f || (_body is DummyEnemy d && d.IsStunned);

    public void ApplyStun(float seconds)
    {
        if (CurrentState == State.Dead || seconds <= 0.0f)
        {
            return;
        }
        _stunTimer = Mathf.Max(_stunTimer, seconds);
    }

    public override void _Ready()
    {
        _body = GetParent<CharacterBody3D>();
        if (_body == null) return;

        _spawnPosition = _body.GlobalPosition;
        _navAgent = _body.GetNodeOrNull<NavigationAgent3D>("NavigationAgent3D");
        _health = _body.GetNodeOrNull<HealthComponent>("HealthComponent");
        _animPlayer = _body.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");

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

    private void OnDied()
    {
        CurrentState = State.Dead;
        _stunTimer = 0.0f;
        if (_body != null)
        {
            _body.Velocity = Vector3.Zero;
        }
        PlayAnim("Death01");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_body == null || CurrentState == State.Dead) return;

        float dt = (float)delta;
        if (_attackTimer > 0.0f) _attackTimer -= dt;

        if (_stunTimer > 0.0f)
        {
            _stunTimer = Mathf.Max(0.0f, _stunTimer - dt);
        }

        if (IsStunned)
        {
            _body.Velocity = new Vector3(0.0f, _body.Velocity.Y, 0.0f);
            ApplyGravity(dt);
            _body.MoveAndSlide();
            PlayAnim("Zombie_Idle");
            return;
        }

        if (_hero == null || !IsInstanceValid(_hero))
        {
            _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        }

        if (_hero == null || _hero.IsDead)
        {
            CurrentState = State.Idle;
            _body.Velocity = Vector3.Zero;
            PlayAnim("Zombie_Idle");
            return;
        }

        float distToHero = _body.GlobalPosition.DistanceTo(_hero.GlobalPosition);
        float distFromSpawn = _body.GlobalPosition.DistanceTo(_spawnPosition);

        switch (CurrentState)
        {
            case State.Idle:
                _body.Velocity = Vector3.Zero;
                PlayAnim("Zombie_Idle");
                if (distToHero <= AggroRange)
                {
                    CurrentState = State.Chase;
                    _repathTimer = 0.0f;
                }
                break;

            case State.Chase:
                if (distFromSpawn > LeashRange)
                {
                    CurrentState = State.Idle;
                    break;
                }
                if (distToHero <= AttackRange)
                {
                    CurrentState = State.Attack;
                    _body.Velocity = Vector3.Zero;
                    break;
                }

                _repathTimer -= dt;
                if (_navAgent != null && _repathTimer <= 0.0f)
                {
                    _repathTimer = 0.15f;
                    _navAgent.TargetPosition = _hero.GlobalPosition;
                }

                Vector3 nextPos = (_navAgent != null && !_navAgent.IsNavigationFinished())
                    ? _navAgent.GetNextPathPosition()
                    : _hero.GlobalPosition;

                Vector3 dir = nextPos - _body.GlobalPosition;
                dir.Y = 0.0f;
                if (dir.LengthSquared() < 0.04f)
                {
                    dir = _hero.GlobalPosition - _body.GlobalPosition;
                    dir.Y = 0.0f;
                }
                if (dir.LengthSquared() > 0.001f)
                {
                    dir = dir.Normalized();
                    _body.Velocity = new Vector3(dir.X * MoveSpeed, _body.Velocity.Y, dir.Z * MoveSpeed);
                    float targetYaw = Mathf.Atan2(dir.X, dir.Z);
                    _body.Rotation = new Vector3(0.0f, Mathf.LerpAngle(_body.Rotation.Y, targetYaw, RotationSpeed * dt), 0.0f);
                }

                ApplyGravity(dt);
                _body.MoveAndSlide();
                PlayAnim("Zombie_Walk_Fwd");
                break;

            case State.Attack:
                if (distToHero > AttackRange + 0.45f)
                {
                    CurrentState = State.Chase;
                    break;
                }

                _body.Velocity = Vector3.Zero;
                Vector3 toHero = _hero.GlobalPosition - _body.GlobalPosition;
                toHero.Y = 0.0f;
                if (toHero.LengthSquared() > 0.001f)
                {
                    float targetYaw = Mathf.Atan2(toHero.X, toHero.Z);
                    _body.Rotation = new Vector3(0.0f, Mathf.LerpAngle(_body.Rotation.Y, targetYaw, RotationSpeed * dt), 0.0f);
                }

                if (_attackTimer <= 0.0f)
                {
                    _attackTimer = AttackCooldown;
                    PlayAnim("Punch_Jab", force: true);
                    _hero.TakeDamage(AttackDamage);
                }
                else
                {
                    PlayAnim("Zombie_Idle");
                }
                break;
        }
    }

    private void ApplyGravity(float dt)
    {
        if (_body == null) return;
        if (!_body.IsOnFloor())
        {
            _body.Velocity = new Vector3(_body.Velocity.X, _body.Velocity.Y - 20.0f * dt, _body.Velocity.Z);
        }
    }

    private void PlayAnim(string animName, bool force = false)
    {
        if (_animPlayer == null || (!_animPlayer.HasAnimation(animName))) return;
        if (!force && _currentAnim == animName) return;
        _currentAnim = animName;
        _animPlayer.Play(animName, customBlend: 0.12);
    }
}
