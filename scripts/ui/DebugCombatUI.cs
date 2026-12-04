using Godot;
using Gravebound.Actors;
using Gravebound.Combat;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class DebugCombatUI : CanvasLayer
{
    private static readonly Color SkillQReadyColor = new(1.0f, 0.68f, 0.30f, 1.0f);
    private static readonly Color SkillWReadyColor = new(0.45f, 0.85f, 1.0f, 1.0f);
    private static readonly Color SkillCooldownColor = new(0.74f, 0.74f, 0.80f, 0.90f);
    private static readonly Color SkillNoManaColor = new(0.95f, 0.42f, 0.36f, 0.92f);
    private static readonly Color LabelsOnColor = new(0.451f, 0.922f, 0.549f, 1.0f);
    private static readonly Color LabelsOffColor = new(0.62f, 0.62f, 0.67f, 1.0f);

    private ProgressBar _healthBar = null!;
    private ProgressBar _resourceBar = null!;
    private Label _healthLabel = null!;
    private Label _resourceLabel = null!;
    private Label _atkLabel = null!;
    private Label _armorLabel = null!;
    private Label _speedLabel = null!;

    private Button _inventoryButton = null!;
    private Button _menuButton = null!;
    private Button _skillQBtn = null!;
    private Button _skillWBtn = null!;
    private Button _lootToggleBtn = null!;
    private ColorRect _skillQCooldownFill = null!;
    private ColorRect _skillWCooldownFill = null!;
    private Label _skillQStateLabel = null!;
    private Label _skillWStateLabel = null!;
    private Label _lootStateLabel = null!;

    // Target Frame
    private PanelContainer _targetPanel = null!;
    private Label _targetNameLabel = null!;
    private ProgressBar _targetHealthBar = null!;
    private Label _targetHealthLabel = null!;

    // Pause Overlay
    private Control _pauseOverlay = null!;
    private Button _resumeButton = null!;
    private Button _quitButton = null!;
    private CheckButton _fullscreenCheck = null!;
    private CheckButton _labelsCheck = null!;

    private HeroController? _hero;
    private HealthComponent? _heroHealth;
    private ResourceComponent? _heroResource;
    private EquipmentComponent? _heroEquipment;
    private Node3D? _currentTarget;
    private HealthComponent? _targetHealth;
    private double _targetVisibleTimer;

    private bool? _cachedLootLabelsVisible;
    private SkillButtonCache _skillQCache;
    private SkillButtonCache _skillWCache;

    private struct SkillButtonCache
    {
        public bool Initialized;
        public bool CooldownVisible;
        public float AnchorTop;
        public string Text;
        public Color Color;
    }

    public override void _Ready()
    {
        _healthBar = GetNode<ProgressBar>("%HealthBar");
        _resourceBar = GetNode<ProgressBar>("%ResourceBar");
        _healthLabel = GetNode<Label>("%HealthLabel");
        _resourceLabel = GetNode<Label>("%ResourceLabel");
        _atkLabel = GetNode<Label>("%AtkLabel");
        _armorLabel = GetNode<Label>("%ArmorLabel");
        _speedLabel = GetNode<Label>("%SpeedLabel");

        _inventoryButton = GetNode<Button>("%InventoryButton");
        _menuButton = GetNode<Button>("%MenuButton");
        _skillQBtn = GetNode<Button>("%SkillQBtn");
        _skillWBtn = GetNode<Button>("%SkillWBtn");
        _lootToggleBtn = GetNode<Button>("%LootToggleBtn");
        _skillQCooldownFill = GetNode<ColorRect>("%SkillQCooldownFill");
        _skillWCooldownFill = GetNode<ColorRect>("%SkillWCooldownFill");
        _skillQStateLabel = GetNode<Label>("%SkillQStateLabel");
        _skillWStateLabel = GetNode<Label>("%SkillWStateLabel");
        _lootStateLabel = GetNode<Label>("%LootStateLabel");

        _targetPanel = GetNode<PanelContainer>("Control/TargetPanel");
        _targetNameLabel = GetNode<Label>("%TargetNameLabel");
        _targetHealthBar = GetNode<ProgressBar>("%TargetHealthBar");
        _targetHealthLabel = GetNode<Label>("%TargetHealthLabel");

        _pauseOverlay = GetNode<Control>("PauseOverlay");
        _pauseOverlay.AddToGroup("ModalUI");
        _pauseOverlay.Visible = false;

        _resumeButton = GetNode<Button>("%ResumeButton");
        _quitButton = GetNode<Button>("%QuitButton");
        _fullscreenCheck = GetNode<CheckButton>("%FullscreenCheck");
        _labelsCheck = GetNode<CheckButton>("%LabelsCheck");

        _inventoryButton.Pressed += OnInventoryButtonPressed;
        _menuButton.Pressed += OnMenuButtonPressed;
        _skillQBtn.Pressed += OnSkillQButtonPressed;
        _skillWBtn.Pressed += OnSkillWButtonPressed;
        _lootToggleBtn.Pressed += OnLootToggleButtonPressed;
        _resumeButton.Pressed += OnResumeButtonPressed;
        _quitButton.Pressed += OnQuitButtonPressed;
        _fullscreenCheck.Toggled += OnFullscreenToggled;
        _labelsCheck.Toggled += OnLabelsToggled;

        _targetPanel.Visible = false;
        SyncLootLabelDisplay();

        CallDeferred(nameof(InitHeroConnections));
    }

    public override void _ExitTree()
    {
        DisconnectHeroConnections();

        if (_inventoryButton != null) _inventoryButton.Pressed -= OnInventoryButtonPressed;
        if (_menuButton != null) _menuButton.Pressed -= OnMenuButtonPressed;
        if (_skillQBtn != null) _skillQBtn.Pressed -= OnSkillQButtonPressed;
        if (_skillWBtn != null) _skillWBtn.Pressed -= OnSkillWButtonPressed;
        if (_lootToggleBtn != null) _lootToggleBtn.Pressed -= OnLootToggleButtonPressed;
        if (_resumeButton != null) _resumeButton.Pressed -= OnResumeButtonPressed;
        if (_quitButton != null) _quitButton.Pressed -= OnQuitButtonPressed;
        if (_fullscreenCheck != null) _fullscreenCheck.Toggled -= OnFullscreenToggled;
        if (_labelsCheck != null) _labelsCheck.Toggled -= OnLabelsToggled;

        SceneTree? tree = GetTree();
        if (tree != null && _pauseOverlay != null && _pauseOverlay.Visible)
        {
            tree.Paused = false;
        }
    }

    private void DisconnectTargetConnections()
    {
        if (_targetHealth != null && IsInstanceValid(_targetHealth))
        {
            _targetHealth.Died -= OnCurrentTargetDied;
        }
        _targetHealth = null;
        _currentTarget = null;
        _targetVisibleTimer = 0.0;
    }

    private void DisconnectHeroConnections()
    {
        DisconnectTargetConnections();

        if (_hero != null && IsInstanceValid(_hero))
        {
            _hero.TargetEngaged -= OnHeroTargetEngaged;
        }
        if (_heroHealth != null && IsInstanceValid(_heroHealth))
        {
            _heroHealth.HealthChanged -= OnHealthChanged;
        }
        if (_heroResource != null && IsInstanceValid(_heroResource))
        {
            _heroResource.ResourceChanged -= OnResourceChanged;
        }
        if (_heroEquipment != null && IsInstanceValid(_heroEquipment))
        {
            _heroEquipment.EquipmentUpdated -= UpdateHeroStatsDisplay;
        }
        _heroHealth = null;
        _heroResource = null;
        _heroEquipment = null;
    }

    private void InitHeroConnections()
    {
        DisconnectHeroConnections();

        _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        if (_hero == null)
        {
            return;
        }

        _hero.TargetEngaged += OnHeroTargetEngaged;

        _heroHealth = _hero.HealthComp;
        if (_heroHealth != null)
        {
            _heroHealth.HealthChanged += OnHealthChanged;
            OnHealthChanged(_heroHealth.CurrentHealth, _heroHealth.MaxHealth);
        }

        _heroResource = _hero.ResourceComp;
        if (_heroResource != null)
        {
            _heroResource.ResourceChanged += OnResourceChanged;
            OnResourceChanged(_heroResource.CurrentResource, _heroResource.MaxResource);
        }

        _heroEquipment = _hero.Equipment;
        if (_heroEquipment != null)
        {
            _heroEquipment.EquipmentUpdated += UpdateHeroStatsDisplay;
        }
        if (_hero.Stats != null)
        {
            _hero.Stats.StatsChanged += UpdateHeroStatsDisplay;
            _hero.Stats.XpChanged += (_, _, _) => UpdateHeroStatsDisplay();
        }

        UpdateHeroStatsDisplay();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel") ||
            (@event is InputEventKey escKey && escKey.Pressed && !escKey.Echo &&
             (escKey.Keycode == Key.Escape || escKey.PhysicalKeycode == Key.Escape)))
        {
            if (_pauseOverlay.Visible)
            {
                SetPaused(false);
                GetViewport().SetInputAsHandled();
            }
            else if (!IsAnyOtherModalOpen())
            {
                SetPaused(true);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private bool IsAnyOtherModalOpen()
    {
        foreach (Node node in GetTree().GetNodesInGroup("ModalUI"))
        {
            if (node != _pauseOverlay && node is CanvasItem ci && ci.Visible)
            {
                return true;
            }
        }
        return false;
    }

    public void SetPaused(bool paused)
    {
        _pauseOverlay.Visible = paused;
        GetTree().Paused = paused;

        if (paused)
        {
            var mode = DisplayServer.WindowGetMode();
            bool isFs = mode == DisplayServer.WindowMode.Fullscreen ||
                        mode == DisplayServer.WindowMode.ExclusiveFullscreen;
            _fullscreenCheck.SetPressedNoSignal(isFs);
            _labelsCheck.SetPressedNoSignal(WorldItem.LabelsVisible);
        }
    }

    private void OnInventoryButtonPressed()
    {
        if (GetTree().Paused)
        {
            return;
        }

        var invUi = GetTree().Root.FindChild("InventoryUI", true, false) as InventoryUI;
        invUi?.Toggle();
    }

    private void OnMenuButtonPressed()
    {
        SetPaused(!_pauseOverlay.Visible);
    }

    private void OnSkillQButtonPressed()
    {
        if (GetTree().Paused || IsAnyOtherModalOpen())
        {
            return;
        }

        _hero?.CastSkillQ();
    }

    private void OnSkillWButtonPressed()
    {
        if (GetTree().Paused || IsAnyOtherModalOpen())
        {
            return;
        }

        _hero?.CastSkillW();
    }

    private void OnLootToggleButtonPressed()
    {
        WorldItem.ToggleLabels(GetTree());
        SyncLootLabelDisplay();
    }

    private void OnResumeButtonPressed()
    {
        SetPaused(false);
    }

    private void OnQuitButtonPressed()
    {
        GetTree().Paused = false;
        GetTree().Quit();
    }

    private static void OnFullscreenToggled(bool enabled)
    {
        DisplayServer.WindowSetMode(enabled
            ? DisplayServer.WindowMode.Fullscreen
            : DisplayServer.WindowMode.Windowed);
    }

    private void OnLabelsToggled(bool showLabels)
    {
        if (WorldItem.LabelsVisible != showLabels)
        {
            WorldItem.ToggleLabels(GetTree());
        }
        SyncLootLabelDisplay();
    }

    private void SyncLootLabelDisplay()
    {
        bool labelsVisible = WorldItem.LabelsVisible;
        if (_lootStateLabel != null && _cachedLootLabelsVisible != labelsVisible)
        {
            _cachedLootLabelsVisible = labelsVisible;
            _lootStateLabel.Text = labelsVisible ? "ON" : "OFF";
            _lootStateLabel.AddThemeColorOverride("font_color", labelsVisible ? LabelsOnColor : LabelsOffColor);
        }
        if (_labelsCheck != null && _pauseOverlay != null && _pauseOverlay.Visible && _labelsCheck.ButtonPressed != labelsVisible)
        {
            _labelsCheck.SetPressedNoSignal(labelsVisible);
        }
    }

    private void UpdateHeroStatsDisplay()
    {
        if (_hero == null)
        {
            return;
        }

        if (_atkLabel != null)
        {
            float bonusAtk = _hero.BonusAttackPower;
            float totalAtk = _hero.AttackDamage;
            string atkStr = bonusAtk > 0.001f
                ? $"ATK: {totalAtk:0} (+{bonusAtk:0})"
                : $"ATK: {totalAtk:0}";
            string lvlStr = _hero.Stats != null
                ? $"Lv.{_hero.Stats.Level} ({_hero.Stats.CurrentXp}/{_hero.Stats.XpToNextLevel} XP)  |  "
                : "";
            _atkLabel.Text = lvlStr + atkStr;
        }

        if (_armorLabel != null)
        {
            float armor = _hero.Equipment?.GetTotalStatModifier("armor") ?? 0.0f;
            _armorLabel.Text = $"ARM: {armor:0}";
        }

        if (_speedLabel != null)
        {
            _speedLabel.Text = $"SPD: {_hero.MoveSpeed:0.0}";
        }
    }

    private void OnHealthChanged(float current, float max)
    {
        if (_healthBar != null)
        {
            _healthBar.MaxValue = max;
            _healthBar.Value = current;
        }

        if (_healthLabel != null)
        {
            _healthLabel.Text = $"HP: {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }

        UpdateHeroStatsDisplay();
    }

    private void OnResourceChanged(float current, float max)
    {
        if (_resourceBar != null)
        {
            _resourceBar.MaxValue = max;
            _resourceBar.Value = current;
        }

        if (_resourceLabel != null)
        {
            _resourceLabel.Text = $"MP: {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }
    }

    public override void _Process(double delta)
    {
        if (GetTree().Paused)
        {
            return;
        }

        SyncLootLabelDisplay();

        if (_hero == null)
        {
            _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
            if (_hero != null)
            {
                InitHeroConnections();
            }
            return;
        }

        float currentMana = _hero.ResourceComp?.CurrentResource ?? 0.0f;
        float costQ = _hero.SkillQ?.ResourceCost ?? 25.0f;
        float costW = _hero.SkillW?.ResourceCost ?? 15.0f;

        UpdateSkillButton(
            _skillQCooldownFill,
            _skillQStateLabel,
            _hero.CooldownQ,
            _hero.MaxCooldownQ,
            currentMana >= costQ,
            costQ,
            SkillQReadyColor,
            ref _skillQCache);

        UpdateSkillButton(
            _skillWCooldownFill,
            _skillWStateLabel,
            _hero.CooldownW,
            _hero.MaxCooldownW,
            currentMana >= costW,
            costW,
            SkillWReadyColor,
            ref _skillWCache);

        ProcessTargetFrame(delta);
    }

    private static void UpdateSkillButton(
        ColorRect cooldownFill,
        Label stateLabel,
        float cooldown,
        float maxCooldown,
        bool hasEnoughMana,
        float manaCost,
        Color readyColor,
        ref SkillButtonCache cache)
    {
        bool cdVisible;
        float anchorTop;
        string targetText;
        Color targetColor;

        if (cooldown > 0.0f)
        {
            float ratio = maxCooldown > 0.001f ? Mathf.Clamp(cooldown / maxCooldown, 0.0f, 1.0f) : 0.0f;
            cdVisible = ratio > 0.0f;
            anchorTop = 1.0f - ratio;
            targetText = $"{cooldown:F1}s";
            targetColor = SkillCooldownColor;
        }
        else
        {
            cdVisible = false;
            anchorTop = 0.0f;
            if (!hasEnoughMana)
            {
                targetText = $"{manaCost:0} MP • Low";
                targetColor = SkillNoManaColor;
            }
            else
            {
                targetText = $"{manaCost:0} MP • READY";
                targetColor = readyColor;
            }
        }

        if (!cache.Initialized || cache.CooldownVisible != cdVisible)
        {
            cooldownFill.Visible = cdVisible;
            cache.CooldownVisible = cdVisible;
        }

        if (!cache.Initialized || !Mathf.IsEqualApprox(cache.AnchorTop, anchorTop))
        {
            cooldownFill.AnchorTop = anchorTop;
            cache.AnchorTop = anchorTop;
        }

        if (!cache.Initialized || !string.Equals(cache.Text, targetText, System.StringComparison.Ordinal))
        {
            stateLabel.Text = targetText;
            cache.Text = targetText;
        }

        if (!cache.Initialized || cache.Color != targetColor)
        {
            stateLabel.AddThemeColorOverride("font_color", targetColor);
            cache.Color = targetColor;
        }

        cache.Initialized = true;
    }

    private void OnHeroTargetEngaged(Node3D target)
    {
        SetCurrentTarget(target);
    }

    private void OnCurrentTargetDied()
    {
        DisconnectTargetConnections();
        if (_targetPanel != null)
        {
            _targetPanel.Visible = false;
        }
    }

    private void SetCurrentTarget(Node3D? target)
    {
        if (target == null || !GodotObject.IsInstanceValid(target))
        {
            DisconnectTargetConnections();
            _targetPanel.Visible = false;
            return;
        }

        var health = target.GetNodeOrNull<HealthComponent>("HealthComponent");
        bool isDead = health == null || health.IsDead || (target is DummyEnemy dummy && (dummy.IsDead || !dummy.Visible));
        if (isDead)
        {
            DisconnectTargetConnections();
            _targetPanel.Visible = false;
            return;
        }

        if (_currentTarget != target)
        {
            DisconnectTargetConnections();
            _currentTarget = target;
            _targetHealth = health;
            if (_targetHealth != null)
            {
                _targetHealth.Died += OnCurrentTargetDied;
            }
        }

        _targetVisibleTimer = 4.0;
        UpdateTargetPanelDisplay(health!);
    }

    private void UpdateTargetPanelDisplay(HealthComponent health)
    {
        if (_hero == null || _currentTarget == null)
        {
            return;
        }

        _targetPanel.Visible = true;
        _targetHealthBar.MaxValue = health.MaxHealth;
        _targetHealthBar.Value = health.CurrentHealth;

        float heroDmg = Mathf.Max(1.0f, _hero.AttackDamage);
        int hitsLeft = Mathf.CeilToInt(health.CurrentHealth / heroDmg);
        string hitWord = hitsLeft == 1 ? "hit" : "hits";

        _targetNameLabel.Text = _currentTarget is DummyEnemy ? "Training Dummy" : _currentTarget.Name.ToString();
        _targetHealthLabel.Text = $"{Mathf.CeilToInt(health.CurrentHealth)} / {Mathf.CeilToInt(health.MaxHealth)} HP  ({hitsLeft} {hitWord})";
    }

    private void ProcessTargetFrame(double delta)
    {
        if (_hero == null)
        {
            return;
        }

        if (_hero.CurrentAttackTarget != null && GodotObject.IsInstanceValid(_hero.CurrentAttackTarget))
        {
            SetCurrentTarget(_hero.CurrentAttackTarget);
        }

        if (_currentTarget == null || !GodotObject.IsInstanceValid(_currentTarget))
        {
            DisconnectTargetConnections();
            _targetPanel.Visible = false;
            return;
        }

        var health = _targetHealth != null && GodotObject.IsInstanceValid(_targetHealth)
            ? _targetHealth
            : _currentTarget.GetNodeOrNull<HealthComponent>("HealthComponent");
        bool isDead = health == null || health.IsDead || (_currentTarget is DummyEnemy dummy && (dummy.IsDead || !dummy.Visible));
        if (isDead)
        {
            DisconnectTargetConnections();
            _targetPanel.Visible = false;
            return;
        }

        if (_hero.CurrentAttackTarget != _currentTarget)
        {
            _targetVisibleTimer -= delta;
            if (_targetVisibleTimer <= 0.0)
            {
                DisconnectTargetConnections();
                _targetPanel.Visible = false;
                return;
            }
        }

        UpdateTargetPanelDisplay(health!);
    }
}
