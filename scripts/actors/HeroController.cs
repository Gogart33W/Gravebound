using Godot;
using Gravebound.Combat;
using Gravebound.Items;

namespace Gravebound.Actors;

public partial class HeroController : CharacterBody3D, IDamageable
{
    public static class MovementHysteresis
    {
        public const float GroundStopDistance = 0.15f;
        public const float GroundStartMoveDistance = 0.25f;
        public const float HoldRepathStartDistance = 0.38f;
        public const float NavTargetUpdateThresholdSq = 0.01f;
        public const float SlowdownBand = 0.45f;

        public static bool ShouldStartGroundMove(float flatDistance, bool isNavigating, bool isHoldRepath)
        {
            if (isNavigating)
            {
                return flatDistance > GroundStopDistance;
            }

            float startThreshold = isHoldRepath ? HoldRepathStartDistance : GroundStartMoveDistance;
            return flatDistance >= startThreshold;
        }

        public static float ComputeTargetSpeed(float baseMoveSpeed, float horizontalDistance, float stopDistance)
        {
            if (horizontalDistance <= stopDistance || baseMoveSpeed <= 0.0f)
            {
                return 0.0f;
            }

            float distPastStop = horizontalDistance - stopDistance;
            float t = Mathf.Clamp(distPastStop / SlowdownBand, 0.0f, 1.0f);
            float factor = Mathf.Lerp(0.18f, 1.0f, t * t * (3.0f - 2.0f * t));
            return baseMoveSpeed * factor;
        }
    }

    [Export] public float MoveSpeed { get; set; } = 5.0f;
    [Export] public float RotationSpeed { get; set; } = 12.0f;
    [Export] public float AttackRange { get; set; } = 2.0f;
    [Export] public float AttackCooldown { get; set; } = 0.8f;
    [Export] public float AttackDamage { get; set; } = 25.0f;
    [Export] public uint CombatRaycastMask { get; set; } = 13u; // Layer 1 (Ground=1) | Layer 3 (Enemies=4) | Layer 4 (Items=8)

    [Export] public SkillBase? SkillQ { get; set; }
    [Export] public SkillBase? SkillW { get; set; }

    public float CooldownQ => _cooldownQTimer;
    public float CooldownW => _cooldownWTimer;
    public float MaxCooldownQ => SkillQ?.Cooldown ?? 0.0f;
    public float MaxCooldownW => SkillW?.Cooldown ?? 0.0f;
    public bool IsNavigating => _isNavigating;
    public bool IsDashing => _isDashing;

    public HealthComponent? HealthComp => _healthComponent;
    public ResourceComponent? ResourceComp => _resourceComponent;
    public InventoryComponent? Inventory => _inventoryComponent;
    public EquipmentComponent? Equipment => _equipmentComponent;
    public EquipmentVisuals? Visuals => _equipmentVisuals;
    public StatsComponent? Stats => _statsComponent;
    public Node3D? CurrentAttackTarget => _attackTarget;
    public float BaseAttackDamage => _baseAttackDamage;

    public event System.Action<Node3D>? TargetEngaged;

    private NavigationAgent3D _navAgent = null!;
    private HeroAnimator? _animator;
    private HealthComponent? _healthComponent;
    private ResourceComponent? _resourceComponent;
    private InventoryComponent? _inventoryComponent;
    private EquipmentComponent? _equipmentComponent;
    private EquipmentVisuals? _equipmentVisuals;
    private StatsComponent? _statsComponent;

    private bool _isNavigating;
    private Vector3 _currentTarget;
    private Node3D? _attackTarget;
    private WorldItem? _itemTarget;
    private Node3D? _interactTarget;
    private float _attackCooldownTimer;
    private float _cooldownQTimer;
    private float _cooldownWTimer;
    private bool _isHoldingLmb;
    private float _holdRepathTimer;
    private bool _isSingleAttack;

    // Dash state
    private bool _isDashing;
    private Vector3 _dashDirection;
    private float _dashSpeed;
    private float _dashTimeRemaining;
    private float _invulnerableTimeRemaining;
    private float _castLockTimer;

    private float _baseAttackDamage;
    private float _baseMoveSpeed;
    private float _baseMaxHealth;
    private float _baseMaxMana;

    public float BonusAttackPower => _equipmentComponent?.GetTotalStatModifier("attack_power") ?? 0.0f;
    public float TotalArmor => _statsComponent != null
        ? _statsComponent.TotalArmor
        : (_equipmentComponent?.GetTotalStatModifier("armor") ?? 0.0f);
    public float MaxHealth => _healthComponent?.MaxHealth ?? _baseMaxHealth;
    public bool IsDead => _healthComponent?.IsDead ?? false;

    private float _chaseRepathTimer;
    private float? _pendingFacingAngle;

    public override void _Ready()
    {
        AddToGroup("Hero");
        _navAgent = GetNode<NavigationAgent3D>("NavigationAgent3D");
        _animator = GetNodeOrNull<HeroAnimator>("HeroAnimator");
        _healthComponent = GetNodeOrNull<HealthComponent>("HealthComponent");
        _resourceComponent = GetNodeOrNull<ResourceComponent>("ResourceComponent");
        _inventoryComponent = GetNodeOrNull<InventoryComponent>("InventoryComponent");
        _equipmentComponent = GetNodeOrNull<EquipmentComponent>("EquipmentComponent");
        _equipmentVisuals = GetNodeOrNull<EquipmentVisuals>("EquipmentVisuals");
        _statsComponent = GetNodeOrNull<StatsComponent>("StatsComponent");

        _baseAttackDamage = AttackDamage;
        _baseMoveSpeed = MoveSpeed;
        _baseMaxHealth = _healthComponent?.MaxHealth ?? 100.0f;
        _baseMaxMana = _resourceComponent?.MaxResource ?? 100.0f;

        if (_statsComponent != null)
        {
            _statsComponent.StatsChanged += UpdateEquipmentStats;
            _statsComponent.LevelUp += OnHeroLevelUp;
        }

        if (_equipmentComponent != null)
        {
            _equipmentComponent.EquipmentUpdated += UpdateEquipmentStats;
            _equipmentComponent.ItemEquipped += OnEquipmentItemEquipped;
        }

        if (_healthComponent != null)
        {
            _healthComponent.Died += OnHeroDied;
        }

        SkillQ ??= new Skill_MeleeCleave();
        SkillW ??= new Skill_Dash();

        // NavMesh surface sits ~0.48m above Floor Y=0; keep NavigationAgent3D thresholds above 0.48m
        // so 3D waypoint/target completion never stalls on Y offset, while horizontal GroundStopDistance=0.15m governs arrival.
        _navAgent.PathDesiredDistance = 0.70f;
        _navAgent.TargetDesiredDistance = 0.55f;

        if (Core.GameManager.Instance != null && Core.GameManager.Instance.HasActiveHeroState)
        {
            Core.GameManager.Instance.RestoreHeroState(this);
        }
        else
        {
            UpdateEquipmentStats();
        }

        Core.GameManager.Instance?.ApplyPendingSpawn(this);
    }

    public override void _ExitTree()
    {
        if (_statsComponent != null && IsInstanceValid(_statsComponent))
        {
            _statsComponent.StatsChanged -= UpdateEquipmentStats;
            _statsComponent.LevelUp -= OnHeroLevelUp;
        }

        if (_equipmentComponent != null && IsInstanceValid(_equipmentComponent))
        {
            _equipmentComponent.EquipmentUpdated -= UpdateEquipmentStats;
            _equipmentComponent.ItemEquipped -= OnEquipmentItemEquipped;
        }

        if (_healthComponent != null && IsInstanceValid(_healthComponent))
        {
            _healthComponent.Died -= OnHeroDied;
        }
    }

    private void OnEquipmentItemEquipped(int slotType, ItemData item)
    {
        if (item != null)
        {
            Core.EventBus.Instance?.EmitItemEquipped(item.Id);
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut ||
            what == NotificationWMWindowFocusOut ||
            what == NotificationPaused)
        {
            _isHoldingLmb = false;
        }
    }

    public static bool IsModalUiOpen(SceneTree? tree)
    {
        if (tree == null)
        {
            return false;
        }

        if (tree.Paused)
        {
            return true;
        }

        foreach (Node node in tree.GetNodesInGroup("ModalUI"))
        {
            if (!IsInstanceValid(node))
            {
                continue;
            }

            if (node is CanvasItem ci && ci.IsVisibleInTree())
            {
                return true;
            }

            if (node is CanvasLayer cl && cl.Visible && IsCanvasLayerModalVisible(cl))
            {
                return true;
            }
        }

        // Fallback check for InventoryUI before/without ModalUI group registration
        Node? inv = tree.CurrentScene?.GetNodeOrNull("InventoryUI") ?? tree.Root.GetNodeOrNull("InventoryUI");
        if (inv != null && IsInstanceValid(inv))
        {
            var windowPanel = inv.GetNodeOrNull<Control>("%WindowPanel")
                           ?? inv.GetNodeOrNull<Control>("RootControl/WindowPanel");
            if (windowPanel != null && windowPanel.IsVisibleInTree())
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCanvasLayerModalVisible(CanvasLayer layer)
    {
        var windowPanel = layer.GetNodeOrNull<Control>("%WindowPanel");
        if (windowPanel != null && windowPanel.IsVisibleInTree())
        {
            return true;
        }

        foreach (Node child in layer.GetChildren())
        {
            if (HasVisibleStopControl(child))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasVisibleStopControl(Node node)
    {
        if (node is Control ctrl)
        {
            if (!ctrl.Visible)
            {
                return false;
            }

            if (ctrl.MouseFilter == Control.MouseFilterEnum.Stop)
            {
                return true;
            }
        }

        foreach (Node child in node.GetChildren())
        {
            if (HasVisibleStopControl(child))
            {
                return true;
            }
        }

        return false;
    }

    public void UpdateEquipmentStats()
    {
        if (_statsComponent != null)
        {
            _statsComponent.Recalculate(_equipmentComponent, _baseAttackDamage, _baseMaxHealth, _baseMaxMana, _baseMoveSpeed);
            AttackDamage = _statsComponent.TotalAttackPower;
            MoveSpeed = _statsComponent.TotalMoveSpeed;
            _healthComponent?.SetMaxHealth(_statsComponent.TotalMaxHealth);
            if (_resourceComponent != null)
            {
                _resourceComponent.MaxResource = _statsComponent.TotalMaxMana;
            }
            return;
        }

        if (_equipmentComponent == null)
        {
            return;
        }

        float bonusAttack = _equipmentComponent.GetTotalStatModifier("attack_power");
        AttackDamage = _baseAttackDamage + bonusAttack;

        float bonusSpeed = _equipmentComponent.GetTotalStatModifier("move_speed");
        MoveSpeed = Mathf.Max(0.5f, _baseMoveSpeed + bonusSpeed);

        float bonusHealth = _equipmentComponent.GetTotalStatModifier("max_health");
        if (_healthComponent != null)
        {
            _healthComponent.SetMaxHealth(_baseMaxHealth + bonusHealth);
        }

        GD.Print($"[HeroController] Stats updated -> ATK: {AttackDamage} (Base {_baseAttackDamage} + {bonusAttack}), Armor: {TotalArmor}, MaxHP: {_healthComponent?.MaxHealth}");
    }

    public override void _Input(InputEvent @event)
    {
        // Always catch LMB release even if cursor moved over a UI Control
        if (@event is InputEventMouseButton mouseButton &&
            mouseButton.ButtonIndex == MouseButton.Left &&
            !mouseButton.Pressed)
        {
            _isHoldingLmb = false;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsDead || IsModalUiOpen(GetTree()))
        {
            _isHoldingLmb = false;
            return;
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.ButtonIndex == MouseButton.Left)
        {
            if (mouseButton.Pressed)
            {
                _isHoldingLmb = true;
                SetTargetFromMouse(isClick: true);
            }
            else
            {
                _isHoldingLmb = false;
            }
            return;
        }

        // Skills trigger on action or physical key
        if (@event.IsActionPressed("skill_q") || IsKeyJustPressed(@event, Key.Q))
        {
            CastSkillQ();
        }
        else if (@event.IsActionPressed("skill_w") || @event.IsActionPressed("skill_space") ||
                 IsKeyJustPressed(@event, Key.W) || IsKeyJustPressed(@event, Key.Space))
        {
            CastSkillW();
        }
        else if (@event.IsActionPressed("toggle_loot") || IsKeyJustPressed(@event, Key.X))
        {
            WorldItem.ToggleLabels(GetTree());
        }
    }

    private static bool IsKeyJustPressed(InputEvent @event, Key key)
    {
        return @event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo &&
               (keyEvent.Keycode == key || keyEvent.PhysicalKeycode == key);
    }

    public void RequestFacingDirection(Vector3 direction)
    {
        direction.Y = 0.0f;
        if (direction.LengthSquared() > 0.001f)
        {
            _pendingFacingAngle = Mathf.Atan2(direction.X, direction.Z);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        if (_attackCooldownTimer > 0.0f)
        {
            _attackCooldownTimer -= dt;
        }

        if (_cooldownQTimer > 0.0f)
        {
            _cooldownQTimer -= dt;
        }

        if (_cooldownWTimer > 0.0f)
        {
            _cooldownWTimer -= dt;
        }

        // Handle invulnerability timer from dash
        if (_invulnerableTimeRemaining > 0.0f)
        {
            _invulnerableTimeRemaining -= dt;
            if (_invulnerableTimeRemaining <= 0.0f && _healthComponent != null)
            {
                _healthComponent.IsInvulnerable = false;
            }
        }

        if (IsDead)
        {
            _isHoldingLmb = false;
            _isNavigating = false;
            _attackTarget = null;
            _itemTarget = null;
            _interactTarget = null;
            _isSingleAttack = false;
            _isDashing = false;
            _castLockTimer = 0.0f;
            _pendingFacingAngle = null;
            Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);
            ApplyGravity(delta);
            MoveAndSlide();
            return;
        }

        if (_pendingFacingAngle.HasValue)
        {
            Rotation = new Vector3(Rotation.X, _pendingFacingAngle.Value, Rotation.Z);
            _pendingFacingAngle = null;
        }

        if (IsModalUiOpen(GetTree()))
        {
            _isHoldingLmb = false;
            _holdRepathTimer = 0.0f;
        }

        // Handle active dash
        if (_isDashing)
        {
            _dashTimeRemaining -= dt;
            Velocity = new Vector3(_dashDirection.X * _dashSpeed, Velocity.Y, _dashDirection.Z * _dashSpeed);
            ApplyGravity(delta);
            MoveAndSlide();

            if (_dashTimeRemaining <= 0.0f)
            {
                _isDashing = false;
                Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);
            }
            return;
        }

        // Handle cast lock (e.g. executing stationary melee cleave)
        if (_castLockTimer > 0.0f)
        {
            _castLockTimer -= dt;
            Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);
            ApplyGravity(delta);
            MoveAndSlide();
            return;
        }

        // Check if attack target is valid and still alive
        if (_attackTarget != null)
        {
            bool isAlive = IsInstanceValid(_attackTarget);
            if (isAlive)
            {
                if (_attackTarget is DummyEnemy dummy)
                {
                    isAlive = !dummy.IsDead && dummy.Visible;
                }
                else
                {
                    var health = _attackTarget.GetNodeOrNull<HealthComponent>("HealthComponent");
                    isAlive = health == null || !health.IsDead;
                }
            }

            if (!isAlive)
            {
                _attackTarget = null;
                _isSingleAttack = false;
                _isNavigating = false;
                Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);
            }
        }

        // Check if item target is valid
        if (_itemTarget != null && (!IsInstanceValid(_itemTarget) || _itemTarget.Item == null))
        {
            _itemTarget = null;
            _isNavigating = false;
        }

        // Check if interactable target is valid
        if (_interactTarget != null && (!IsInstanceValid(_interactTarget) || _interactTarget is not World.IInteractable))
        {
            _interactTarget = null;
            _isNavigating = false;
        }

        // If holding LMB without an enemy, item, or interactable target, follow cursor on ground (throttled)
        if (_isHoldingLmb && _attackTarget == null && _itemTarget == null && _interactTarget == null)
        {
            _holdRepathTimer -= dt;
            if (_holdRepathTimer <= 0.0f)
            {
                _holdRepathTimer = 0.06f;
                SetTargetFromMouse(isClick: false);
            }
        }
        else
        {
            _holdRepathTimer = 0.0f;
        }

        if (!_isNavigating && _attackTarget == null && _itemTarget == null && _interactTarget == null)
        {
            SmoothDampHorizontalVelocity(Vector3.Zero, 30.0f, dt);
            ApplyGravity(delta);
            MoveAndSlide();
            return;
        }

        // Throttled target following logic (avoid 60Hz navigation path recomputation)
        if (_attackTarget != null)
        {
            _currentTarget = _attackTarget.GlobalPosition;
            UpdateChaseNavTarget(_currentTarget, dt);
        }
        else if (_itemTarget != null)
        {
            _currentTarget = _itemTarget.GlobalPosition;
            UpdateChaseNavTarget(_currentTarget, dt);
        }
        else if (_interactTarget != null)
        {
            _currentTarget = _interactTarget.GlobalPosition;
            UpdateChaseNavTarget(_currentTarget, dt);
        }

        float horizontalDistance = new Vector2(GlobalPosition.X - _currentTarget.X, GlobalPosition.Z - _currentTarget.Z).Length();

        // Check if close enough to interactable target
        if (_interactTarget is World.IInteractable activeInteractable && horizontalDistance <= activeInteractable.InteractRange)
        {
            _isNavigating = false;
            _isHoldingLmb = false;
            Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);

            Vector3 toTarget = _interactTarget.GlobalPosition - GlobalPosition;
            toTarget.Y = 0.0f;
            if (toTarget.LengthSquared() > 0.001f)
            {
                Rotation = new Vector3(Rotation.X, Mathf.Atan2(toTarget.X, toTarget.Z), Rotation.Z);
            }

            _interactTarget = null;
            activeInteractable.Interact(this);
            ApplyGravity(delta);
            MoveAndSlide();
            return;
        }

        // Check if close enough to pick up item target (within 1.5m)
        if (_itemTarget != null && horizontalDistance <= 1.5f)
        {
            _isNavigating = false;
            Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);

            var itemToCollect = _itemTarget.Item;
            if (itemToCollect != null)
            {
                if (_inventoryComponent != null)
                {
                    if (_inventoryComponent.TryAddItem(itemToCollect))
                    {
                        var pickedItem = _itemTarget.Collect();
                        if (pickedItem != null)
                        {
                            Core.EventBus.Instance?.EmitItemPickedUp(pickedItem.Id);
                            GD.Print($"Picked up {pickedItem.ItemName}");
                        }
                    }
                    else
                    {
                        GD.Print($"[HeroController] Inventory is full! Could not pick up {itemToCollect.ItemName}");
                    }
                }
                else
                {
                    var pickedItem = _itemTarget.Collect();
                    if (pickedItem != null)
                    {
                        Core.EventBus.Instance?.EmitItemPickedUp(pickedItem.Id);
                        GD.Print($"Picked up {pickedItem.ItemName}");
                    }
                }
            }

            _itemTarget = null;
            ApplyGravity(delta);
            MoveAndSlide();
            return;
        }

        // Check if close enough to attack target enemy
        if (_attackTarget != null && horizontalDistance <= AttackRange)
        {
            _isNavigating = false;
            Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);

            // Rotate smoothly towards attack target
            Vector3 toTarget = _attackTarget.GlobalPosition - GlobalPosition;
            toTarget.Y = 0.0f;
            if (toTarget.LengthSquared() > 0.001f)
            {
                float targetAngle = Mathf.Atan2(toTarget.X, toTarget.Z);
                float newAngle = Mathf.LerpAngle(Rotation.Y, targetAngle, (float)(RotationSpeed * delta));
                Rotation = new Vector3(Rotation.X, newAngle, Rotation.Z);
            }

            // Attack logic: continue if holding LMB or perform single requested attack
            if (_isHoldingLmb || _isSingleAttack)
            {
                if (_attackCooldownTimer <= 0.0f)
                {
                    _attackCooldownTimer = AttackCooldown;
                    _animator?.PlayAttack();

                    if (_attackTarget is IDamageable damageable)
                    {
                        damageable.TakeDamage(AttackDamage);
                    }
                    else if (_attackTarget.GetNodeOrNull<HealthComponent>("HealthComponent") is HealthComponent hp)
                    {
                        hp.TakeDamage(AttackDamage);
                    }

                    // If single click attack, complete and release target
                    if (_isSingleAttack)
                    {
                        _isSingleAttack = false;
                        _attackTarget = null;
                    }
                    else if (_attackTarget is DummyEnemy dummy && (dummy.IsDead || !dummy.Visible))
                    {
                        _attackTarget = null;
                    }
                }
            }

            ApplyGravity(delta);
            MoveAndSlide();
            return;
        }

        // Normal movement arrival check
        float stopDistance = _attackTarget != null
            ? AttackRange
            : (_itemTarget != null
                ? 1.5f
                : (_interactTarget is World.IInteractable stopInteractable
                    ? stopInteractable.InteractRange
                    : MovementHysteresis.GroundStopDistance));
        if (horizontalDistance <= stopDistance)
        {
            _isNavigating = false;
            SmoothDampHorizontalVelocity(Vector3.Zero, 32.0f, dt);
            ApplyGravity(delta);
            MoveAndSlide();
            return;
        }

        // Stop cleanly if NavMesh path finished and target is unreachable (e.g. inside obstacle / outside NavMesh)
        if (_navAgent.IsNavigationFinished())
        {
            Vector3 finalPos = _navAgent.GetFinalPosition();
            float finalToTarget = new Vector2(finalPos.X - _currentTarget.X, finalPos.Z - _currentTarget.Z).Length();
            bool isTargetChase = _attackTarget != null || _itemTarget != null || _interactTarget != null;
            bool unreachableGround = !isTargetChase && finalToTarget > 0.35f;
            if (unreachableGround || (isTargetChase && horizontalDistance > stopDistance + 0.5f))
            {
                _isNavigating = false;
                if (isTargetChase)
                {
                    _attackTarget = null;
                    _itemTarget = null;
                    _interactTarget = null;
                    _isSingleAttack = false;
                }
                SmoothDampHorizontalVelocity(Vector3.Zero, 32.0f, dt);
                ApplyGravity(delta);
                MoveAndSlide();
                return;
            }
        }

        Vector3 nextPathPos = _navAgent.GetNextPathPosition();
        Vector3 direction = nextPathPos - GlobalPosition;
        direction.Y = 0.0f;

        if (_navAgent.IsNavigationFinished() || direction.LengthSquared() < 0.04f)
        {
            direction = _currentTarget - GlobalPosition;
            direction.Y = 0.0f;
        }

        if (direction.LengthSquared() > 0.001f)
        {
            direction = direction.Normalized();

            float currentSpeed = MovementHysteresis.ComputeTargetSpeed(MoveSpeed, horizontalDistance, stopDistance);
            Vector3 desiredHorizontal = new Vector3(direction.X * currentSpeed, 0.0f, direction.Z * currentSpeed);
            SmoothDampHorizontalVelocity(desiredHorizontal, 38.0f, dt);

            if (horizontalDistance > stopDistance + 0.08f)
            {
                float targetAngle = Mathf.Atan2(direction.X, direction.Z);
                float newAngle = Mathf.LerpAngle(Rotation.Y, targetAngle, (float)(RotationSpeed * delta));
                Rotation = new Vector3(Rotation.X, newAngle, Rotation.Z);
            }
        }
        else
        {
            _isNavigating = false;
            SmoothDampHorizontalVelocity(Vector3.Zero, 32.0f, dt);
        }

        ApplyGravity(delta);
        MoveAndSlide();
    }

    private void SmoothDampHorizontalVelocity(Vector3 desiredHorizontal, float rate, float dt)
    {
        Vector2 current = new Vector2(Velocity.X, Velocity.Z);
        Vector2 target = new Vector2(desiredHorizontal.X, desiredHorizontal.Z);
        Vector2 next = current.MoveToward(target, rate * dt);
        if (target == Vector2.Zero && next.LengthSquared() < 0.0004f)
        {
            next = Vector2.Zero;
        }
        Velocity = new Vector3(next.X, Velocity.Y, next.Y);
    }

    private void UpdateChaseNavTarget(Vector3 targetPos, float dt)
    {
        _chaseRepathTimer -= dt;
        float distSq = _navAgent.TargetPosition.DistanceSquaredTo(targetPos);
        if (!_isNavigating ||
            distSq > 0.25f ||
            (_chaseRepathTimer <= 0.0f && distSq > 0.0144f))
        {
            _navAgent.TargetPosition = targetPos;
            _isNavigating = true;
            _chaseRepathTimer = 0.06f;
        }
    }

    public void CastSkillQ()
    {
        TryCastSkill(SkillQ, ref _cooldownQTimer, null);
    }

    public void CastSkillQAt(Vector3 targetPos)
    {
        TryCastSkill(SkillQ, ref _cooldownQTimer, targetPos);
    }

    public void CastSkillW()
    {
        TryCastSkill(SkillW, ref _cooldownWTimer, null);
    }

    public void CastSkillWAt(Vector3 targetPos)
    {
        TryCastSkill(SkillW, ref _cooldownWTimer, targetPos);
    }

    private bool TryCastSkill(SkillBase? skill, ref float cooldownTimer, Vector3? targetOverride = null)
    {
        if (IsDead || skill == null || cooldownTimer > 0.0f || _isDashing || _castLockTimer > 0.0f)
        {
            return false;
        }

        if (_resourceComponent != null && _resourceComponent.CurrentResource < skill.ResourceCost)
        {
            GD.Print($"[HeroController] Not enough resource for {skill.SkillName}! Requires {skill.ResourceCost}, have {_resourceComponent.CurrentResource}");
            return false;
        }

        Node3D? validAttackTarget = (_attackTarget != null && IsInstanceValid(_attackTarget)) ? _attackTarget : null;
        if (validAttackTarget == null && _attackTarget != null)
        {
            _attackTarget = null;
        }

        Vector3 targetPos = targetOverride ?? (validAttackTarget != null ? validAttackTarget.GlobalPosition : GetMouseWorldPosition());
        if (skill.Cast(this, targetPos, validAttackTarget))
        {
            _resourceComponent?.TryConsume(skill.ResourceCost);
            cooldownTimer = skill.Cooldown;
            _isNavigating = false;
            Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);
            if (skill is not Skill_Dash)
            {
                _castLockTimer = 0.45f;
            }
            return true;
        }

        return false;
    }

    public void StartDash(Vector3 direction, float speed, float duration, float invulnerableDuration)
    {
        _isDashing = true;
        _dashDirection = direction.Normalized();
        _dashSpeed = speed;
        _dashTimeRemaining = duration;
        _invulnerableTimeRemaining = invulnerableDuration;
        RequestFacingDirection(_dashDirection);

        _attackTarget = null;
        _itemTarget = null;
        _interactTarget = null;
        _isSingleAttack = false;
        _isNavigating = false;

        if (_healthComponent != null)
        {
            _healthComponent.IsInvulnerable = true;
        }
    }

    public Vector3 GetMouseWorldPosition()
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera != null)
        {
            Vector2 mousePos = GetViewport().GetMousePosition();
            Vector3 rayOrigin = camera.ProjectRayOrigin(mousePos);
            Vector3 rayNormal = camera.ProjectRayNormal(mousePos);
            Vector3 rayEnd = rayOrigin + (rayNormal * 1000.0f);

            var spaceState = GetWorld3D().DirectSpaceState;
            var query = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, 1u); // Ground layer 1
            var result = spaceState.IntersectRay(query);
            if (result.Count > 0 && result.TryGetValue("position", out Variant hitPosVar))
            {
                return hitPosVar.AsVector3();
            }

            // Fallback plane at Y = GlobalPosition.Y
            Plane groundPlane = new Plane(Vector3.Up, GlobalPosition.Y);
            Vector3? planeHit = groundPlane.IntersectsRay(rayOrigin, rayNormal);
            if (planeHit.HasValue)
            {
                return planeHit.Value;
            }
        }

        return GlobalPosition - (GlobalTransform.Basis.Z * 4.0f);
    }

    private void SetTargetFromMouse(bool isClick)
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera == null)
        {
            return;
        }

        Vector2 mousePos = GetViewport().GetMousePosition();
        Vector3 rayOrigin = camera.ProjectRayOrigin(mousePos);
        Vector3 rayNormal = camera.ProjectRayNormal(mousePos);
        Vector3 rayEnd = rayOrigin + (rayNormal * 1000.0f);

        PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, CombatRaycastMask);
        query.CollideWithAreas = true;

        var result = spaceState.IntersectRay(query);
        if (result.Count > 0 && result.TryGetValue("position", out Variant hitPosVariant))
        {
            var colliderObj = result["collider"].AsGodotObject();

            // 1. Check if clicked an item / WorldItem (walk parent chain)
            WorldItem? worldItem = FindWorldItem(colliderObj);
            if (worldItem != null && IsInstanceValid(worldItem) && worldItem.Item != null)
            {
                TargetItem(worldItem);
                GD.Print($"[HeroController] Targeted item: {worldItem.Item.ItemName}");
                return;
            }

            // 2. Check if clicked an IInteractable (NPC, ZonePortal, StashChest, Obelisk, etc.)
            if (isClick)
            {
                World.IInteractable? interactable = FindInteractableTarget(colliderObj, out Node3D? interactNode);
                if (interactable != null && interactNode != null && IsInstanceValid(interactNode))
                {
                    TargetInteractable(interactNode);
                    GD.Print($"[HeroController] Targeted interactable: {interactNode.Name}");
                    return;
                }
            }

            // 3. Check if clicked an enemy / IDamageable (walk parent chain to resolve actual Node3D implementing IDamageable)
            IDamageable? damageable = FindDamageableTarget(colliderObj, out Node3D? targetNode3D);
            if (damageable != null && targetNode3D != null && targetNode3D != this)
            {
                bool isAlive = true;
                if (targetNode3D is DummyEnemy dummy)
                {
                    isAlive = !dummy.IsDead && dummy.Visible;
                }
                else if (targetNode3D.GetNodeOrNull<HealthComponent>("HealthComponent") is HealthComponent hp)
                {
                    isAlive = !hp.IsDead;
                }

                if (isAlive)
                {
                    AttackTarget(targetNode3D, isSingleAttack: isClick);
                    GD.Print($"[HeroController] Targeted enemy: {targetNode3D.Name} at {_currentTarget}");
                    return;
                }
            }

            // 4. Clicked on ground or obstacle
            MoveToWithRepath(hitPosVariant.AsVector3(), isHoldRepath: !isClick);
        }
    }

    private static WorldItem? FindWorldItem(GodotObject? obj)
    {
        Node? current = obj as Node;
        for (int i = 0; i < 8 && current != null; i++)
        {
            if (current is WorldItem worldItem)
            {
                return worldItem;
            }
            current = current.GetParent();
        }
        return null;
    }

    private static World.IInteractable? FindInteractableTarget(GodotObject? obj, out Node3D? targetNode)
    {
        Node? current = obj as Node;
        for (int i = 0; i < 8 && current != null; i++)
        {
            if (current is World.IInteractable interactable && current is Node3D node3D)
            {
                targetNode = node3D;
                return interactable;
            }
            current = current.GetParent();
        }

        targetNode = null;
        return null;
    }

    private static IDamageable? FindDamageableTarget(GodotObject? obj, out Node3D? targetNode)
    {
        Node? current = obj as Node;
        for (int i = 0; i < 8 && current != null; i++)
        {
            if (current is IDamageable damageable && current is Node3D node3D)
            {
                targetNode = node3D;
                return damageable;
            }
            current = current.GetParent();
        }

        targetNode = null;
        return null;
    }

    public void TargetInteractable(Node3D target)
    {
        if (_castLockTimer > 0.0f || IsDead || !IsInstanceValid(target) || target is not World.IInteractable interactable)
        {
            return;
        }

        _attackTarget = null;
        _itemTarget = null;
        _isSingleAttack = false;
        _interactTarget = target;
        _currentTarget = target.GlobalPosition;

        float dist = new Vector2(GlobalPosition.X - _currentTarget.X, GlobalPosition.Z - _currentTarget.Z).Length();
        if (dist <= interactable.InteractRange)
        {
            _isNavigating = false;
            _isHoldingLmb = false;
            _interactTarget = null;
            interactable.Interact(this);
            return;
        }

        _navAgent.TargetPosition = _currentTarget;
        _chaseRepathTimer = 0.06f;
        _isNavigating = true;
        _animator?.StopOneShot();
    }

    public void TargetItem(WorldItem item)
    {
        if (_castLockTimer > 0.0f || IsDead)
        {
            return;
        }

        _attackTarget = null;
        _interactTarget = null;
        _isSingleAttack = false;
        _itemTarget = item;
        _currentTarget = item.GlobalPosition;
        _navAgent.TargetPosition = _currentTarget;
        _chaseRepathTimer = 0.06f;
        _isNavigating = true;
        _animator?.StopOneShot();
    }

    public void AttackTarget(Node3D target, bool isSingleAttack = false)
    {
        if (_castLockTimer > 0.0f || IsDead || !IsInstanceValid(target))
        {
            return;
        }

        bool switchingTarget = _attackTarget != target;
        _itemTarget = null;
        _interactTarget = null;
        _attackTarget = target;
        _isSingleAttack = isSingleAttack;
        _currentTarget = target.GlobalPosition;
        TargetEngaged?.Invoke(target);

        float distSq = new Vector2(GlobalPosition.X - _currentTarget.X, GlobalPosition.Z - _currentTarget.Z).LengthSquared();
        if (distSq > AttackRange * AttackRange)
        {
            _navAgent.TargetPosition = _currentTarget;
            _chaseRepathTimer = 0.06f;
            _isNavigating = true;
            if (switchingTarget)
            {
                _animator?.StopOneShot();
            }
        }
        else
        {
            _isNavigating = false;
        }
    }

    public void MoveTo(Vector3 destination)
    {
        MoveToWithRepath(destination, isHoldRepath: false);
    }

    public void MoveToWithRepath(Vector3 destination, bool isHoldRepath = false)
    {
        if (_castLockTimer > 0.0f || IsDead)
        {
            return;
        }

        float flatDist = new Vector2(GlobalPosition.X - destination.X, GlobalPosition.Z - destination.Z).Length();
        if (!MovementHysteresis.ShouldStartGroundMove(flatDist, _isNavigating, isHoldRepath))
        {
            if (_isNavigating && flatDist <= MovementHysteresis.GroundStopDistance)
            {
                _attackTarget = null;
                _itemTarget = null;
                _interactTarget = null;
                _isSingleAttack = false;
                _isNavigating = false;
            }
            return;
        }

        _attackTarget = null;
        _itemTarget = null;
        _interactTarget = null;
        _isSingleAttack = false;
        _currentTarget = destination;
        if (!_isNavigating || _navAgent.TargetPosition.DistanceSquaredTo(destination) > MovementHysteresis.NavTargetUpdateThresholdSq)
        {
            _navAgent.TargetPosition = destination;
        }
        _isNavigating = true;
        _animator?.StopOneShot();
    }

    private void OnHeroLevelUp(int newLevel)
    {
        UpdateEquipmentStats();
        _healthComponent?.Heal(99999.0f);
        _resourceComponent?.Restore(99999.0f);
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0.0f)
        {
            return;
        }

        float mitigated = CombatMath.CalculateArmorMitigatedDamage(amount, TotalArmor);
        _healthComponent?.TakeDamage(mitigated);
    }

    private void OnHeroDied()
    {
        _isHoldingLmb = false;
        _isNavigating = false;
        _attackTarget = null;
        _itemTarget = null;
        _interactTarget = null;
        _isSingleAttack = false;
        _isDashing = false;
        _dashTimeRemaining = 0.0f;
        _castLockTimer = 0.0f;
        _pendingFacingAngle = null;
        if (_healthComponent != null)
        {
            _healthComponent.IsInvulnerable = false;
        }
        _animator?.PlayOneShot(HeroAnimator.ClipHelper.DefaultDeathAnim, 0.12);
        Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);
        Core.EventBus.Instance?.EmitPlayerDied();
        GD.Print("[HeroController] Hero has died.");
    }

    public void ResetForRespawn()
    {
        _healthComponent?.ResetHealth();
        _resourceComponent?.ResetResource();
        _isHoldingLmb = false;
        _isNavigating = false;
        _attackTarget = null;
        _itemTarget = null;
        _interactTarget = null;
        _isSingleAttack = false;
        _isDashing = false;
        _dashTimeRemaining = 0.0f;
        _invulnerableTimeRemaining = 0.0f;
        _castLockTimer = 0.0f;
        _cooldownQTimer = 0.0f;
        _cooldownWTimer = 0.0f;
        _attackCooldownTimer = 0.0f;
        _pendingFacingAngle = null;
        _animator?.StopOneShot();
        Velocity = Vector3.Zero;
    }

    private void ApplyGravity(double delta)
    {
        if (!IsOnFloor())
        {
            Velocity += Vector3.Down * 9.8f * (float)delta;
        }
        else if (Velocity.Y < 0.0f)
        {
            Velocity = new Vector3(Velocity.X, -0.1f, Velocity.Z);
        }
    }
}
