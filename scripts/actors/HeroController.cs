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

        public const float MinWalkableGroundNormalY = 0.55f;
        public const float UnwalkableCliffHeightDelta = 4.0f;
        public const float UnwalkableCliffNavDistance = 2.5f;
        public const float SteepCliffRayAdvance = 0.25f;
        public const int MaxSteepCliffRaycastPasses = 3;

        public static bool ShouldRejectTerrainClick(
            float hitNormalY,
            float hitHeightDeltaFromHero,
            float navClosestDistance)
        {
            if (hitNormalY < MinWalkableGroundNormalY)
            {
                return true;
            }

            if (hitHeightDeltaFromHero > UnwalkableCliffHeightDelta &&
                navClosestDistance > UnwalkableCliffNavDistance)
            {
                return true;
            }

            return false;
        }
    }

    [Export] public float MoveSpeed { get; set; } = 5.0f;
    [Export] public float RotationSpeed { get; set; } = 12.0f;
    [Export] public float AttackRange { get; set; } = 2.0f;
    [Export] public float AttackCooldown { get; set; } = 0.8f;
    [Export] public float AttackDamage { get; set; } = 25.0f;
    [Export] public uint CombatRaycastMask { get; set; } = 13u; // Layer 1 (Ground=1) | Layer 3 (Enemies=4) | Layer 4 (Items=8)

    [Export] public SkillBase? SkillRmb { get; set; }
    [Export] public SkillBase? SkillQ { get; set; }
    [Export] public SkillBase? SkillW { get; set; }
    [Export] public SkillBase? SkillE { get; set; }

    public float CooldownRmb => _cooldownRmbTimer;
    public float CooldownQ => _cooldownQTimer;
    public float CooldownW => _cooldownWTimer;
    public float CooldownE => _cooldownETimer;
    public float MaxCooldownRmb => SkillRmb?.Cooldown ?? 0.0f;
    public float MaxCooldownQ => SkillQ?.Cooldown ?? 0.0f;
    public float MaxCooldownW => SkillW?.Cooldown ?? 0.0f;
    public float MaxCooldownE => SkillE?.Cooldown ?? 0.0f;
    public float PotionCooldown => _potionCooldownTimer;
    public float MaxPotionCooldown => 1.0f;
    public bool IsWarcryActive => _warcryTimer > 0.0f;
    public float WarcryTimeRemaining => _warcryTimer;
    public bool IsNavigating => _isNavigating;
    public bool IsDashing => _isDashing;

    public bool IsSkillUnlocked(SkillBase? skill)
    {
        int level = _statsComponent?.Level ?? 1;
        return skill != null && skill.IsUnlockedForLevel(level);
    }

    public HealthComponent? HealthComp => _healthComponent;
    public ResourceComponent? ResourceComp => _resourceComponent;
    public InventoryComponent? Inventory => _inventoryComponent;
    public EquipmentComponent? Equipment => _equipmentComponent;
    public EquipmentVisuals? Visuals => _equipmentVisuals;
    public StatsComponent? Stats => _statsComponent;
    public Node3D? CurrentAttackTarget => _attackTarget;
    public Node3D? HoveredEnemy { get; private set; }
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
    private float _cooldownRmbTimer;
    private float _cooldownQTimer;
    private float _cooldownWTimer;
    private float _cooldownETimer;
    private float _potionCooldownTimer;
    private float _warcryTimer;
    private float _footstepTimer;
    private bool _isHoldingLmb;
    private float _holdRepathTimer;
    private bool _isSingleAttack;
    private float _hoverRaycastTimer;

    // Dash state
    private bool _isDashing;
    private Vector3 _dashDirection;
    private float _dashSpeed;
    private float _dashTimeRemaining;
    private float _invulnerableTimeRemaining;
    private float _dashImpactDamage;
    private float _dashStunDuration;
    private float _dashImpactRadius;
    private readonly System.Collections.Generic.HashSet<Node3D> _dashHitTargets = new();
    private float _castLockTimer;

    private float _baseAttackDamage;
    private float _baseMoveSpeed;
    private float _baseMaxHealth;
    private float _baseMaxMana;

    public float BonusAttackPower => _equipmentComponent?.GetTotalStatModifier("attack_power") ?? 0.0f;
    public float TotalArmor => _statsComponent != null
        ? _statsComponent.TotalArmor
        : (_equipmentComponent?.GetTotalStatModifier("armor") ?? 0.0f);
    public float FireResistance => _statsComponent != null
        ? _statsComponent.FireResistance
        : Mathf.Clamp((_equipmentComponent?.GetTotalStatModifier("fire_resist") ?? 0.0f) + (_equipmentComponent?.GetTotalStatModifier("all_resist") ?? 0.0f), 0.0f, CombatMath.MaxResistancePercent);
    public float ColdResistance => _statsComponent != null
        ? _statsComponent.ColdResistance
        : Mathf.Clamp((_equipmentComponent?.GetTotalStatModifier("cold_resist") ?? 0.0f) + (_equipmentComponent?.GetTotalStatModifier("all_resist") ?? 0.0f), 0.0f, CombatMath.MaxResistancePercent);
    public float PoisonResistance => _statsComponent != null
        ? _statsComponent.PoisonResistance
        : Mathf.Clamp((_equipmentComponent?.GetTotalStatModifier("poison_resist") ?? 0.0f) + (_equipmentComponent?.GetTotalStatModifier("all_resist") ?? 0.0f), 0.0f, CombatMath.MaxResistancePercent);
    public float MaxHealth => _healthComponent?.MaxHealth ?? _baseMaxHealth;
    public bool IsDead => _healthComponent?.IsDead ?? false;

    private float _chaseRepathTimer;
    private float? _pendingFacingAngle;
    private float _stunTimer;
    private Vector3 _knockbackVelocity;
    private uint _savedCollisionLayer = 2u;
    private uint _savedCollisionMask = 17u;
    private bool _spectatorInactive;

    public override void _Ready()
    {
        AddToGroup("Hero");
        _savedCollisionLayer = CollisionLayer;
        _savedCollisionMask = CollisionMask;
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

        SkillRmb ??= new Skill_WhirlwindCleave();
        SkillQ ??= new Skill_Dash();
        SkillW ??= new Skill_FlameStrike();
        SkillE ??= new Skill_OrdersCry();

        string sceneKey = GetTree().CurrentScene?.SceneFilePath ?? "hero";
        Core.GameManager.PinResource($"__skill_{sceneKey}_rmb", SkillRmb);
        Core.GameManager.PinResource($"__skill_{sceneKey}_q", SkillQ);
        Core.GameManager.PinResource($"__skill_{sceneKey}_w", SkillW);
        Core.GameManager.PinResource($"__skill_{sceneKey}_e", SkillE);

        // NavMesh surface sits ~0.48m above Floor Y=0; keep NavigationAgent3D thresholds above 0.48m
        // so 3D waypoint/target completion never stalls on Y offset, while horizontal GroundStopDistance=0.15m governs arrival.
        _navAgent.PathDesiredDistance = 1.20f;
        _navAgent.TargetDesiredDistance = 0.85f;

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
            Core.AudioManager.Instance?.PlaySfx("sfx_equip");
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
        if (_spectatorInactive || Core.GameManager.Instance?.IsSpectatorMode == true || IsDead || IsModalUiOpen(GetTree()))
        {
            _isHoldingLmb = false;
            return;
        }

        if (@event is InputEventMouseButton mouseButton)
        {
            if (mouseButton.ButtonIndex == MouseButton.Left)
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

            if (mouseButton.ButtonIndex == MouseButton.Right && mouseButton.Pressed)
            {
                CastSkillRmb();
                return;
            }
        }

        if (@event.IsActionPressed("skill_rmb"))
        {
            CastSkillRmb();
        }
        else if (@event.IsActionPressed("skill_q") || IsKeyJustPressed(@event, Key.Q))
        {
            CastSkillQ();
        }
        else if (@event.IsActionPressed("skill_w") || IsKeyJustPressed(@event, Key.W))
        {
            CastSkillW();
        }
        else if (@event.IsActionPressed("skill_e") || IsKeyJustPressed(@event, Key.E))
        {
            CastSkillE();
        }
        else if (@event.IsActionPressed("quickbar_1") || IsKeyJustPressed(@event, Key.Key1))
        {
            UseQuickbarSlot(0);
        }
        else if (@event.IsActionPressed("quickbar_2") || IsKeyJustPressed(@event, Key.Key2))
        {
            UseQuickbarSlot(1);
        }
        else if (@event.IsActionPressed("quickbar_3") || IsKeyJustPressed(@event, Key.Key3))
        {
            UseQuickbarSlot(2);
        }
        else if (@event.IsActionPressed("quickbar_4") || IsKeyJustPressed(@event, Key.Key4))
        {
            UseQuickbarSlot(3);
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
        if (_spectatorInactive || Core.GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        float dt = (float)delta;

        if (_attackCooldownTimer > 0.0f)
        {
            _attackCooldownTimer = Mathf.Max(0.0f, _attackCooldownTimer - dt);
        }

        if (_cooldownRmbTimer > 0.0f)
        {
            _cooldownRmbTimer = Mathf.Max(0.0f, _cooldownRmbTimer - dt);
        }

        if (_cooldownQTimer > 0.0f)
        {
            _cooldownQTimer = Mathf.Max(0.0f, _cooldownQTimer - dt);
        }

        if (_cooldownWTimer > 0.0f)
        {
            _cooldownWTimer = Mathf.Max(0.0f, _cooldownWTimer - dt);
        }

        if (_cooldownETimer > 0.0f)
        {
            _cooldownETimer = Mathf.Max(0.0f, _cooldownETimer - dt);
        }

        if (_potionCooldownTimer > 0.0f)
        {
            _potionCooldownTimer = Mathf.Max(0.0f, _potionCooldownTimer - dt);
        }

        if (_warcryTimer > 0.0f)
        {
            _warcryTimer -= dt;
            if (_warcryTimer <= 0.0f)
            {
                _warcryTimer = 0.0f;
                _statsComponent?.SetTemporaryBuffs(0.0f, 0.0f);
            }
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
            HoveredEnemy = null;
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
            HoveredEnemy = null;
        }
        else
        {
            UpdateHoveredEnemy(dt);
        }

        // Handle active dash
        if (_isDashing)
        {
            _dashTimeRemaining -= dt;
            Velocity = new Vector3(_dashDirection.X * _dashSpeed, Velocity.Y, _dashDirection.Z * _dashSpeed);
            ApplyGravity(delta);
            MoveAndSlide();
            CheckDashImpacts();

            if (_dashTimeRemaining <= 0.0f)
            {
                _isDashing = false;
                Velocity = new Vector3(0.0f, Velocity.Y, 0.0f);
            }
            return;
        }

        // Handle stun / knockback (e.g., BossHorn Shield Bash)
        if (_stunTimer > 0.0f)
        {
            _stunTimer = Mathf.Max(0.0f, _stunTimer - dt);
            _knockbackVelocity = _knockbackVelocity.MoveToward(Vector3.Zero, 24.0f * dt);
            Velocity = new Vector3(_knockbackVelocity.X, Velocity.Y, _knockbackVelocity.Z);
            ApplyGravity(delta);
            MoveAndSlide();
            return;
        }

        if (_knockbackVelocity.LengthSquared() > 0.01f)
        {
            _knockbackVelocity = _knockbackVelocity.MoveToward(Vector3.Zero, 28.0f * dt);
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
                            Core.AudioManager.Instance?.PlaySfx("sfx_pickup");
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
                        Core.AudioManager.Instance?.PlaySfx("sfx_pickup");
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
                    Core.AudioManager.Instance?.PlaySfx("sfx_swing");

                    if (_attackTarget is IDamageable damageable)
                    {
                        damageable.TakeDamage(AttackDamage);
                        Core.AudioManager.Instance?.PlaySfx("sfx_hit");
                    }
                    else if (_attackTarget.GetNodeOrNull<HealthComponent>("HealthComponent") is HealthComponent hp)
                    {
                        hp.TakeDamage(AttackDamage);
                        Core.AudioManager.Instance?.PlaySfx("sfx_hit");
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
        UpdateFootstepAudio(dt);
    }

    private void UpdateFootstepAudio(float dt)
    {
        float speed = new Vector2(Velocity.X, Velocity.Z).Length();
        if (speed > 1.2f && IsOnFloor() && !_isDashing)
        {
            _footstepTimer -= dt;
            if (_footstepTimer <= 0.0f)
            {
                _footstepTimer = 0.36f;
                Core.AudioManager.Instance?.PlaySfx("sfx_footstep", -16.0f);
            }
        }
        else
        {
            _footstepTimer = 0.08f;
        }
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

    public bool CastSkillRmb() => TryCastSkill(SkillRmb, ref _cooldownRmbTimer, null);
    public bool CastSkillRmbAt(Vector3 targetPos) => TryCastSkill(SkillRmb, ref _cooldownRmbTimer, targetPos);

    public bool CastSkillQ() => TryCastSkill(SkillQ, ref _cooldownQTimer, null);
    public bool CastSkillQAt(Vector3 targetPos) => TryCastSkill(SkillQ, ref _cooldownQTimer, targetPos);

    public bool CastSkillW() => TryCastSkill(SkillW, ref _cooldownWTimer, null);
    public bool CastSkillWAt(Vector3 targetPos) => TryCastSkill(SkillW, ref _cooldownWTimer, targetPos);

    public bool CastSkillE() => TryCastSkill(SkillE, ref _cooldownETimer, null);
    public bool CastSkillEAt(Vector3 targetPos) => TryCastSkill(SkillE, ref _cooldownETimer, targetPos);

    private bool TryCastSkill(SkillBase? skill, ref float cooldownTimer, Vector3? targetOverride = null)
    {
        if (IsDead || skill == null || cooldownTimer > 0.0f || _isDashing || _castLockTimer > 0.0f)
        {
            return false;
        }

        int heroLevel = _statsComponent?.Level ?? 1;
        if (!skill.IsUnlockedForLevel(heroLevel))
        {
            GD.Print($"[HeroController] {skill.SkillName} requires Level {skill.RequiredLevel} (current Lv.{heroLevel}).");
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
            if (skill is Skill_FlameStrike)
            {
                _castLockTimer = 0.24f;
            }
            else if (skill is not Skill_Dash && skill is not Skill_OrdersCry)
            {
                _castLockTimer = 0.45f;
            }
            return true;
        }

        return false;
    }

    public void StartDash(
        Vector3 direction,
        float speed,
        float duration,
        float invulnerableDuration,
        float impactDamage = 0.0f,
        float stunDuration = 0.0f,
        float impactRadius = 1.35f)
    {
        _isDashing = true;
        _dashDirection = direction.Normalized();
        _dashSpeed = speed;
        _dashTimeRemaining = duration;
        _invulnerableTimeRemaining = invulnerableDuration;
        _dashImpactDamage = impactDamage;
        _dashStunDuration = stunDuration;
        _dashImpactRadius = impactRadius;
        _dashHitTargets.Clear();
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

        CheckDashImpacts();
    }

    private void CheckDashImpacts()
    {
        if (!IsInsideTree() || (_dashImpactDamage <= 0.0f && _dashStunDuration <= 0.0f))
        {
            return;
        }

        var enemies = GetTree().GetNodesInGroup("Enemies");
        foreach (Node node in enemies)
        {
            if (node is not Node3D enemy || !IsInstanceValid(enemy) || enemy == this || !_dashHitTargets.Add(enemy))
            {
                continue;
            }

            if (enemy is DummyEnemy d && (d.IsDead || !d.Visible))
            {
                continue;
            }

            float flatDist = new Vector2(enemy.GlobalPosition.X - GlobalPosition.X, enemy.GlobalPosition.Z - GlobalPosition.Z).Length();
            if (flatDist <= _dashImpactRadius)
            {
                if (_dashImpactDamage > 0.0f)
                {
                    IDamageable? dmg = enemy as IDamageable ?? enemy.GetNodeOrNull<HealthComponent>("HealthComponent") as IDamageable;
                    dmg?.TakeDamage(_dashImpactDamage);
                }

                if (_dashStunDuration > 0.0f)
                {
                    if (enemy is DummyEnemy dummy)
                    {
                        dummy.ApplyStun(_dashStunDuration);
                    }
                    else
                    {
                        enemy.GetNodeOrNull<EnemyAI>("EnemyAI")?.ApplyStun(_dashStunDuration);
                    }
                }

                Core.AudioManager.Instance?.PlaySfx("sfx_hit");
            }
            else
            {
                _dashHitTargets.Remove(enemy);
            }
        }
    }

    public void ApplyWarcryBuff(float armorBonus, float moveSpeedPercentBonus, float duration)
    {
        _warcryTimer = Mathf.Max(_warcryTimer, duration);
        _statsComponent?.SetTemporaryBuffs(armorBonus, moveSpeedPercentBonus);
        UpdateEquipmentStats();
    }

    public string GetQuickbarItemId(int slotIndex)
    {
        if (slotIndex == 0) return "potion_health";
        if (slotIndex == 1) return "potion_greater_elixir";

        if (_inventoryComponent == null)
        {
            return slotIndex == 2 ? "potion_mana" : "";
        }

        var extras = new System.Collections.Generic.List<string>();
        foreach (var item in _inventoryComponent.GetSlots())
        {
            if (item == null || item.Type != ItemType.Consumable || item.IsQuestItem)
            {
                continue;
            }

            string id = item.Id;
            if (string.IsNullOrEmpty(id) || id == "potion_health" || id == "potion_greater_elixir")
            {
                continue;
            }

            if (!extras.Contains(id))
            {
                extras.Add(id);
            }
        }

        int extraIdx = slotIndex - 2;
        if (extraIdx >= 0 && extraIdx < extras.Count)
        {
            return extras[extraIdx];
        }

        return slotIndex == 2 ? "potion_mana" : "";
    }

    public int GetQuickbarSlotCount(int slotIndex)
    {
        if (_inventoryComponent == null) return 0;
        string itemId = GetQuickbarItemId(slotIndex);
        return string.IsNullOrEmpty(itemId) ? 0 : _inventoryComponent.CountItemById(itemId);
    }

    public bool UseQuickbarSlot(int slotIndex)
    {
        if (IsDead || _inventoryComponent == null || _potionCooldownTimer > 0.0f)
        {
            return false;
        }

        string targetId = GetQuickbarItemId(slotIndex);
        if (string.IsNullOrEmpty(targetId))
        {
            return false;
        }

        int bagSlot = -1;
        ItemData? foundItem = null;
        var slots = _inventoryComponent.GetSlots();
        for (int i = 0; i < slots.Count; i++)
        {
            var candidate = slots[i];
            if (candidate != null && candidate.Id == targetId && candidate.Type == ItemType.Consumable && !candidate.IsQuestItem)
            {
                bagSlot = i;
                foundItem = candidate;
                break;
            }
        }

        if (foundItem == null || bagSlot < 0)
        {
            return false;
        }

        if (!TryConsumeConsumable(bagSlot, foundItem))
        {
            return false;
        }

        _potionCooldownTimer = MaxPotionCooldown;
        return true;
    }

    public bool TryConsumeConsumable(int bagSlotIndex, ItemData item)
    {
        if (IsDead || _inventoryComponent == null || item == null || item.Type != ItemType.Consumable || item.IsQuestItem)
        {
            return false;
        }

        float healAmount = 0.0f;
        bool hasHeal = item.StatModifiers != null &&
                       (item.StatModifiers.TryGetValue("heal_amount", out healAmount) ||
                        item.StatModifiers.TryGetValue("health_restore", out healAmount));

        float manaAmount = 0.0f;
        bool hasMana = item.StatModifiers != null &&
                       item.StatModifiers.TryGetValue("mana_restore", out manaAmount);

        bool applied = false;

        if (hasHeal && healAmount > 0.0f)
        {
            if (_healthComponent != null && _healthComponent.CurrentHealth < _healthComponent.MaxHealth - 0.01f)
            {
                if (_healthComponent.Heal(healAmount))
                {
                    applied = true;
                }
            }
        }

        if (hasMana && manaAmount > 0.0f)
        {
            if (_resourceComponent != null && _resourceComponent.CurrentResource < _resourceComponent.MaxResource - 0.01f)
            {
                _resourceComponent.Restore(manaAmount);
                applied = true;
            }
        }

        if ((hasHeal || hasMana) && !applied)
        {
            return false;
        }

        _inventoryComponent.RemoveItem(bagSlotIndex);
        Core.AudioManager.Instance?.PlaySfx("sfx_potion");
        GD.Print($"[HeroController] Consumed {item.ItemName} via quickbar/bag.");
        return true;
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

    private void UpdateHoveredEnemy(float dt)
    {
        if (IsDead || IsModalUiOpen(GetTree()))
        {
            HoveredEnemy = null;
            return;
        }

        _hoverRaycastTimer -= dt;
        if (_hoverRaycastTimer > 0.0f)
        {
            return;
        }
        _hoverRaycastTimer = 0.05f;

        Viewport? viewport = GetViewport();
        if (viewport == null || viewport.GuiGetHoveredControl() != null)
        {
            HoveredEnemy = null;
            return;
        }

        Camera3D? camera = viewport.GetCamera3D();
        World3D? world3D = GetWorld3D();
        if (camera == null || !IsInstanceValid(camera) || world3D == null)
        {
            HoveredEnemy = null;
            return;
        }

        Vector2 mousePos = viewport.GetMousePosition();
        Vector3 rayOrigin = camera.ProjectRayOrigin(mousePos);
        Vector3 rayNormal = camera.ProjectRayNormal(mousePos);
        Vector3 rayEnd = rayOrigin + (rayNormal * 1000.0f);

        PhysicsDirectSpaceState3D spaceState = world3D.DirectSpaceState;
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, CombatRaycastMask);
        query.CollideWithAreas = true;

        var result = spaceState.IntersectRay(query);
        if (result.Count > 0 && result.TryGetValue("collider", out Variant colliderVar))
        {
            IDamageable? damageable = FindDamageableTarget(colliderVar.AsGodotObject(), out Node3D? targetNode3D);
            if (damageable != null && targetNode3D != null && targetNode3D != this && IsInstanceValid(targetNode3D))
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
                    HoveredEnemy = targetNode3D;
                    return;
                }
            }
        }

        HoveredEnemy = null;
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
        Vector3 rayDir = camera.ProjectRayNormal(mousePos);
        Vector3 rayEnd = rayOrigin + (rayDir * 1000.0f);

        PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
        Rid navMap = _navAgent != null && IsInstanceValid(_navAgent)
            ? _navAgent.GetNavigationMap()
            : GetWorld3D().NavigationMap;
        bool hasActiveNavMap = navMap.IsValid && NavigationServer3D.MapGetIterationId(navMap) > 0;

        for (int pass = 0; pass < MovementHysteresis.MaxSteepCliffRaycastPasses; pass++)
        {
            if (rayOrigin.DistanceSquaredTo(rayEnd) <= 0.01f)
            {
                return;
            }

            PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, CombatRaycastMask);
            query.CollideWithAreas = true;
            query.HitBackFaces = false;

            var result = spaceState.IntersectRay(query);
            if (result.Count == 0 || !result.TryGetValue("position", out Variant hitPosVariant))
            {
                return;
            }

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

            // 4. Clicked on ground or obstacle (guard against steep cliff faces / unwalkable foreground cliff shoulders)
            Vector3 hitPos = hitPosVariant.AsVector3();
            bool isLayer1Ground = colliderObj is CollisionObject3D colObj && (colObj.CollisionLayer & 1u) != 0u;
            if (isLayer1Ground)
            {
                Vector3 hitNormal = result.TryGetValue("normal", out Variant normalVariant)
                    ? normalVariant.AsVector3()
                    : Vector3.Up;
                float hitHeightDelta = hitPos.Y - GlobalPosition.Y;
                float navClosestDist = hasActiveNavMap && hitHeightDelta > MovementHysteresis.UnwalkableCliffHeightDelta
                    ? NavigationServer3D.MapGetClosestPoint(navMap, hitPos).DistanceTo(hitPos)
                    : 0.0f;

                if (MovementHysteresis.ShouldRejectTerrainClick(hitNormal.Y, hitHeightDelta, navClosestDist))
                {
                    rayOrigin = hitPos + (rayDir * MovementHysteresis.SteepCliffRayAdvance);
                    continue;
                }
            }

            MoveToWithRepath(hitPos, isHoldRepath: !isClick);
            return;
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

    public void CancelNavigation()
    {
        _isNavigating = false;
        _isHoldingLmb = false;
        _attackTarget = null;
        _itemTarget = null;
        _interactTarget = null;
        _isSingleAttack = false;
        _holdRepathTimer = 0.0f;
        Velocity = Vector3.Zero;
        if (_navAgent != null && IsInstanceValid(_navAgent))
        {
            _navAgent.TargetPosition = GlobalPosition;
        }
    }

    public void SetSpectatorInactive(bool inactive)
    {
        _spectatorInactive = inactive;
        if (inactive)
        {
            CancelNavigation();
            _isDashing = false;
            _dashTimeRemaining = 0.0f;
            _castLockTimer = 0.0f;
            _stunTimer = 0.0f;
            _knockbackVelocity = Vector3.Zero;
            HoveredEnemy = null;
            Visible = false;
            SetProcess(false);
            SetPhysicsProcess(false);
            SetProcessUnhandledInput(false);
            var col = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
            if (col != null)
            {
                col.Disabled = true;
            }
            CollisionLayer = 0u;
            CollisionMask = 0u;
        }
        else
        {
            CollisionLayer = _savedCollisionLayer != 0u ? _savedCollisionLayer : 2u;
            CollisionMask = _savedCollisionMask != 0u ? _savedCollisionMask : 17u;
            var col = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
            if (col != null)
            {
                col.Disabled = false;
            }
            Visible = true;
            CancelNavigation();
            ResetPhysicsInterpolation();
            SetProcess(true);
            SetPhysicsProcess(true);
            SetProcessUnhandledInput(true);
        }
    }

    private void OnHeroLevelUp(int newLevel)
    {
        UpdateEquipmentStats();
        _healthComponent?.Heal(99999.0f);
        _resourceComponent?.Restore(99999.0f);
        Core.AudioManager.Instance?.PlaySfx("sfx_levelup");
    }

    public void ApplyStunAndKnockback(float stunSeconds, Vector3 knockbackVelocity)
    {
        if (_spectatorInactive || Core.GameManager.Instance?.IsSpectatorMode == true ||
            IsDead || (_healthComponent != null && _healthComponent.IsInvulnerable))
        {
            return;
        }

        if (stunSeconds > 0.0f)
        {
            _stunTimer = Mathf.Max(_stunTimer, stunSeconds);
            _isNavigating = false;
            _isHoldingLmb = false;
        }

        knockbackVelocity.Y = 0.0f;
        if (knockbackVelocity.LengthSquared() > 0.01f)
        {
            _knockbackVelocity = knockbackVelocity;
        }
    }

    public void TakeDamage(float amount)
    {
        TakeDamage(amount, DamageType.Physical);
    }

    public void TakeDamage(float amount, DamageType damageType)
    {
        if (_spectatorInactive || Core.GameManager.Instance?.IsSpectatorMode == true ||
            IsDead || amount <= 0.0f)
        {
            return;
        }

        float mitigated = CombatMath.CalculateMitigatedDamage(
            amount,
            damageType,
            TotalArmor,
            FireResistance,
            ColdResistance,
            PoisonResistance);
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
        _stunTimer = 0.0f;
        _knockbackVelocity = Vector3.Zero;
        _warcryTimer = 0.0f;
        _statsComponent?.SetTemporaryBuffs(0.0f, 0.0f);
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
        _stunTimer = 0.0f;
        _knockbackVelocity = Vector3.Zero;
        _cooldownRmbTimer = 0.0f;
        _cooldownQTimer = 0.0f;
        _cooldownWTimer = 0.0f;
        _cooldownETimer = 0.0f;
        _potionCooldownTimer = 0.0f;
        _warcryTimer = 0.0f;
        _statsComponent?.SetTemporaryBuffs(0.0f, 0.0f);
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
