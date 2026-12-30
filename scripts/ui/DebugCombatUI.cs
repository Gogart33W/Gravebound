using Godot;
using Gravebound.Actors;
using Gravebound.Combat;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class DebugCombatUI : CanvasLayer
{
    private static readonly Color SkillRmbReadyColor = new(1.0f, 0.68f, 0.30f, 1.0f);
    private static readonly Color SkillQReadyColor = new(0.45f, 0.85f, 1.0f, 1.0f);
    private static readonly Color SkillWReadyColor = new(1.0f, 0.52f, 0.25f, 1.0f);
    private static readonly Color SkillEReadyColor = new(1.0f, 0.86f, 0.38f, 1.0f);
    private static readonly Color SkillLockedColor = new(0.65f, 0.52f, 0.52f, 0.92f);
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
    private Button _journalButton = null!;
    private Button _mapButton = null!;
    private Button _menuButton = null!;
    private Button _skillRmbBtn = null!;
    private Button _skillQBtn = null!;
    private Button _skillWBtn = null!;
    private Button _skillEBtn = null!;
    private Button _lootToggleBtn = null!;
    private ColorRect _skillRmbCooldownFill = null!;
    private ColorRect _skillQCooldownFill = null!;
    private ColorRect _skillWCooldownFill = null!;
    private ColorRect _skillECooldownFill = null!;
    private Label _skillRmbStateLabel = null!;
    private Label _skillQStateLabel = null!;
    private Label _skillWStateLabel = null!;
    private Label _skillEStateLabel = null!;
    private Label _lootStateLabel = null!;

    private readonly Button[] _quickButtons = new Button[4];
    private readonly TextureRect[] _quickIcons = new TextureRect[4];
    private readonly Label[] _quickCountLabels = new Label[4];
    private readonly ColorRect[] _quickCooldownFills = new ColorRect[4];
    private Texture2D? _defaultPotionIcon;

    // Target Frame
    private PanelContainer _targetPanel = null!;
    private Label _targetNameLabel = null!;
    private ProgressBar _targetHealthBar = null!;
    private Label _targetHealthLabel = null!;

    // Boss HUD Bar
    private PanelContainer? _bossPanel;
    private Label? _bossNameLabel;
    private Label? _bossTitleLabel;
    private Label? _bossPhaseLabel;
    private ProgressBar? _bossHealthBar;
    private Label? _bossHealthLabel;

    public static DebugCombatUI? Instance { get; private set; }

    private PanelContainer? _spectatorHudPanel;
    private Button? _spectatorToggleButton;
    private Label? _spectatorSpeedLabel;
    private Label? _spectatorHintLabel;
    private Core.SpectatorCamera? _connectedSpectatorCamera;

    public bool IsBossBarVisible => _bossPanel != null && _bossPanel.Visible;
    public string BossBarNameText => _bossNameLabel?.Text ?? "";
    public string BossBarPhaseText => _bossPhaseLabel?.Text ?? "";
    public double BossBarValue => _bossHealthBar?.Value ?? 0.0;
    public double BossBarMax => _bossHealthBar?.MaxValue ?? 0.0;

    public Rect2 GetBottomHotbarRect()
    {
        var panel = GetNodeOrNull<Control>("Control/Panel");
        return (panel != null && IsInstanceValid(panel) && panel.Visible)
            ? panel.GetGlobalRect()
            : default;
    }

    public System.Collections.Generic.List<Rect2> GetHudTopExclusionRects()
    {
        var rects = new System.Collections.Generic.List<Rect2>(5);
        if (_spectatorHudPanel != null && IsInstanceValid(_spectatorHudPanel) && _spectatorHudPanel.Visible)
        {
            rects.Add(_spectatorHudPanel.GetGlobalRect());
        }
        var topRight = GetNodeOrNull<Control>("Control/TopRightBar");
        if (topRight != null && IsInstanceValid(topRight) && topRight.Visible)
        {
            rects.Add(topRight.GetGlobalRect());
        }
        if (_targetPanel != null && IsInstanceValid(_targetPanel) && _targetPanel.Visible)
        {
            rects.Add(_targetPanel.GetGlobalRect());
        }
        if (_bossPanel != null && IsInstanceValid(_bossPanel) && _bossPanel.Visible)
        {
            rects.Add(_bossPanel.GetGlobalRect());
        }
        if (_bannerPanel != null && IsInstanceValid(_bannerPanel) && _bannerPanel.Visible)
        {
            rects.Add(_bannerPanel.GetGlobalRect());
        }
        return rects;
    }

    // Banner & Death Respawn Overlay
    private PanelContainer? _bannerPanel;
    private Label? _bannerTitleLabel;
    private Label? _bannerSubtitleLabel;
    private double _bannerTimer;
    private Control? _deathOverlay;

    // Pause Overlay
    private Control _pauseOverlay = null!;
    private PanelContainer? _pausePanel;
    private Label _pauseSubtitle = null!;
    private Button _resumeButton = null!;
    private Button _saveButton = null!;
    private Button _slotsButton = null!;
    private Button? _skipPrologueBtn;
    private Button _mainMenuButton = null!;
    private Button _quitButton = null!;
    private CheckButton _fullscreenCheck = null!;
    private CheckButton _labelsCheck = null!;
    private HSlider? _masterSlider;
    private HSlider? _musicSlider;
    private HSlider? _sfxSlider;

    private CenterContainer? _pauseSlotsOverlay;
    private Label? _pauseSlotsStatusLabel;
    private VBoxContainer? _pauseSlotsList;
    private LineEdit? _pauseNewSlotEdit;
    private Button? _pauseCreateSaveBtn;
    private Button? _pauseSlotsCloseBtn;
    private string _pausePendingDeleteSlotId = "";
    private string _pausePendingOverwriteSlotId = "";

    private HeroController? _hero;
    private HealthComponent? _heroHealth;
    private ResourceComponent? _heroResource;
    private EquipmentComponent? _heroEquipment;
    private StatsComponent? _heroStats;
    private Node3D? _currentTarget;
    private HealthComponent? _targetHealth;
    private double _targetVisibleTimer;
    private double _saveBtnTimer;
    private bool _playerDiedConnected;

    private bool? _cachedLootLabelsVisible;
    private SkillButtonCache _skillRmbCache;
    private SkillButtonCache _skillQCache;
    private SkillButtonCache _skillWCache;
    private SkillButtonCache _skillECache;

    private struct SkillButtonCache
    {
        public bool Initialized;
        public bool CooldownVisible;
        public float AnchorTop;
        public string Text;
        public Color Color;
    }

    public override void _EnterTree()
    {
        Instance = this;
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

        _pausePanel = _pauseOverlay.GetNodeOrNull<PanelContainer>("CenterContainer/PausePanel");
        _pauseSubtitle = _pauseOverlay.GetNode<Label>("CenterContainer/PausePanel/VBox/PauseSubtitle");
        _resumeButton = GetNode<Button>("%ResumeButton");
        _quitButton = GetNode<Button>("%QuitButton");
        _fullscreenCheck = GetNode<CheckButton>("%FullscreenCheck");
        _labelsCheck = GetNode<CheckButton>("%LabelsCheck");

        BuildAdditionalHudAndPauseControls();
        EnsureSharedModalUIs();
        UpdatePauseSubtitle();

        _inventoryButton.Pressed += OnInventoryButtonPressed;
        _menuButton.Pressed += OnMenuButtonPressed;
        _skillRmbBtn.Pressed += OnSkillRmbButtonPressed;
        _skillQBtn.Pressed += OnSkillQButtonPressed;
        _skillWBtn.Pressed += OnSkillWButtonPressed;
        _skillEBtn.Pressed += OnSkillEButtonPressed;
        _lootToggleBtn.Pressed += OnLootToggleButtonPressed;
        _resumeButton.Pressed += OnResumeButtonPressed;
        _quitButton.Pressed += OnQuitButtonPressed;
        _fullscreenCheck.Toggled += OnFullscreenToggled;
        _labelsCheck.Toggled += OnLabelsToggled;

        if (Core.EventBus.Instance != null)
        {
            Core.EventBus.Instance.PlayerDied += OnEventPlayerDied;
            Core.EventBus.Instance.ZoneEntered += OnEventZoneEntered;
            _playerDiedConnected = true;
        }

        _targetPanel.Visible = false;
        SyncLootLabelDisplay();
        RefreshSpectatorHud();

        CallDeferred(nameof(InitHeroConnections));
    }

    private void BuildAdditionalHudAndPauseControls()
    {
        var topRightBar = GetNodeOrNull<HBoxContainer>("Control/TopRightBar");
        if (topRightBar != null)
        {
            _journalButton = new Button
            {
                Name = "JournalButton",
                Text = "Journal [L]",
                CustomMinimumSize = new Vector2(104, 34),
                FocusMode = Control.FocusModeEnum.None
            };
            _journalButton.Pressed += OnJournalButtonPressed;
            topRightBar.AddChild(_journalButton);
            topRightBar.MoveChild(_journalButton, 0);

            _mapButton = new Button
            {
                Name = "MapButton",
                Text = "Map [M]",
                CustomMinimumSize = new Vector2(92, 34),
                FocusMode = Control.FocusModeEnum.None
            };
            _mapButton.Pressed += OnMapButtonPressed;
            topRightBar.AddChild(_mapButton);
            topRightBar.MoveChild(_mapButton, 1);
        }

        var skillsHBox = GetNodeOrNull<HBoxContainer>("Control/Panel/VBox/SkillsHBox");
        if (skillsHBox != null)
        {
            (_skillRmbBtn, _skillRmbCooldownFill, _skillRmbStateLabel) = CreateSkillSlotButton(
                "SkillRmbBtn",
                "Whirlwind",
                "[RMB]",
                "20 MP • READY",
                "res://assets/ui/icons/ic_skill_whirlwind.svg",
                SkillRmbReadyColor);
            skillsHBox.AddChild(_skillRmbBtn);
            skillsHBox.MoveChild(_skillRmbBtn, 1);

            (_skillEBtn, _skillECooldownFill, _skillEStateLabel) = CreateSkillSlotButton(
                "SkillEBtn",
                "Order's Cry",
                "[E]",
                "[LOCKED] Lv 8",
                "res://assets/ui/icons/ic_skill_cry.svg",
                SkillLockedColor);
            skillsHBox.AddChild(_skillEBtn);
            skillsHBox.MoveChild(_skillEBtn, 4);
        }

        var panelVBox = GetNodeOrNull<VBoxContainer>("Control/Panel/VBox");
        if (panelVBox != null)
        {
            _defaultPotionIcon = Core.GameManager.GetOrLoadPinnedResource<Texture2D>("res://assets/ui/icons/ic_potion.svg");

            var quickbarHBox = new HBoxContainer
            {
                Name = "QuickbarHBox",
                Alignment = BoxContainer.AlignmentMode.Center
            };
            quickbarHBox.AddThemeConstantOverride("separation", 8);

            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                var btn = new Button
                {
                    Name = $"QuickSlot{i + 1}Btn",
                    CustomMinimumSize = new Vector2(118, 34),
                    ClipContents = true,
                    FocusMode = Control.FocusModeEnum.None
                };
                btn.Pressed += () => OnQuickbarButtonPressed(slotIdx);

                var cdFill = new ColorRect
                {
                    Visible = false,
                    AnchorRight = 1.0f,
                    AnchorBottom = 1.0f,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    Color = new Color(0.02f, 0.02f, 0.04f, 0.78f)
                };
                btn.AddChild(cdFill);

                var margin = new MarginContainer
                {
                    AnchorRight = 1.0f,
                    AnchorBottom = 1.0f,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                margin.AddThemeConstantOverride("margin_left", 6);
                margin.AddThemeConstantOverride("margin_right", 6);
                margin.AddThemeConstantOverride("margin_top", 3);
                margin.AddThemeConstantOverride("margin_bottom", 3);
                btn.AddChild(margin);

                var hbox = new HBoxContainer
                {
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    Alignment = BoxContainer.AlignmentMode.Center
                };
                hbox.AddThemeConstantOverride("separation", 6);
                margin.AddChild(hbox);

                var keyLbl = new Label
                {
                    Text = $"[{i + 1}]",
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                keyLbl.AddThemeFontSizeOverride("font_size", 11);
                keyLbl.AddThemeColorOverride("font_color", new Color(0.922f, 0.78f, 0.439f, 1.0f));
                hbox.AddChild(keyLbl);

                var iconRect = new TextureRect
                {
                    CustomMinimumSize = new Vector2(20, 20),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    Texture = _defaultPotionIcon
                };
                hbox.AddChild(iconRect);

                var countLbl = new Label
                {
                    Text = "x0",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                countLbl.AddThemeFontSizeOverride("font_size", 11);
                hbox.AddChild(countLbl);

                quickbarHBox.AddChild(btn);
                _quickButtons[i] = btn;
                _quickIcons[i] = iconRect;
                _quickCountLabels[i] = countLbl;
                _quickCooldownFills[i] = cdFill;
            }

            panelVBox.AddChild(quickbarHBox);
        }

        var pauseVBox = _pauseOverlay.GetNodeOrNull<VBoxContainer>("CenterContainer/PausePanel/VBox");
        if (pauseVBox != null)
        {
            _saveButton = new Button
            {
                Name = "SaveGameButton",
                Text = "Save Game",
                CustomMinimumSize = new Vector2(0, 36)
            };
            _saveButton.Pressed += OnSaveButtonPressed;
            pauseVBox.AddChild(_saveButton);
            int resumeIdx = _resumeButton.GetIndex();
            pauseVBox.MoveChild(_saveButton, resumeIdx + 1);

            _slotsButton = new Button
            {
                Name = "SlotsButton",
                Text = "Save / Load Slots",
                CustomMinimumSize = new Vector2(0, 36)
            };
            _slotsButton.Pressed += OnSlotsButtonPressed;
            pauseVBox.AddChild(_slotsButton);
            pauseVBox.MoveChild(_slotsButton, resumeIdx + 2);

            _skipPrologueBtn = new Button
            {
                Name = "SkipPrologueButton",
                Text = "Skip Prologue",
                CustomMinimumSize = new Vector2(0, 36),
                Visible = false
            };
            _skipPrologueBtn.Pressed += OnSkipProloguePressed;
            pauseVBox.AddChild(_skipPrologueBtn);
            pauseVBox.MoveChild(_skipPrologueBtn, resumeIdx + 3);

            _mainMenuButton = new Button
            {
                Name = "MainMenuButton",
                Text = "Return to Main Menu",
                CustomMinimumSize = new Vector2(0, 36)
            };
            _mainMenuButton.Pressed += OnMainMenuButtonPressed;
            pauseVBox.AddChild(_mainMenuButton);
            int quitIdx = _quitButton.GetIndex();
            pauseVBox.MoveChild(_mainMenuButton, quitIdx);
        }

        var settingsVBox = _pauseOverlay.GetNodeOrNull<VBoxContainer>("CenterContainer/PausePanel/VBox/SettingsCard/VBox");
        if (settingsVBox != null)
        {
            var audio = Core.AudioManager.Instance;
            _masterSlider = AddVolumeSliderRow(settingsVBox, "Master Vol", audio?.MasterVolume ?? 0.85f, OnMasterVolumeChanged);
            _musicSlider = AddVolumeSliderRow(settingsVBox, "Music Vol", audio?.MusicVolume ?? 0.70f, OnMusicVolumeChanged);
            _sfxSlider = AddVolumeSliderRow(settingsVBox, "SFX Vol", audio?.SfxVolume ?? 0.85f, OnSfxVolumeChanged);
        }

        BuildPauseSlotsOverlay();
        BuildBossHudPanel();
        BuildBannerAndDeathOverlay();
        BuildSpectatorHudBar();

        var rootCtrl = GetNodeOrNull<Control>("Control");
        if (rootCtrl != null)
        {
            var groundLabelsOverlay = new GroundItemLabelsOverlay
            {
                Name = "GroundItemLabelsOverlay"
            };
            rootCtrl.AddChild(groundLabelsOverlay);
            rootCtrl.MoveChild(groundLabelsOverlay, 0);
        }
    }

    private void BuildSpectatorHudBar()
    {
        var rootCtrl = GetNodeOrNull<Control>("Control");
        if (rootCtrl == null)
        {
            return;
        }

        var barStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.052f, 0.072f, 0.92f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.76f, 0.58f, 0.28f, 0.90f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusBottomLeft = 6,
            ContentMarginLeft = 12.0f,
            ContentMarginTop = 7.0f,
            ContentMarginRight = 12.0f,
            ContentMarginBottom = 7.0f
        };

        _spectatorHudPanel = new PanelContainer
        {
            Name = "SpectatorHudBar",
            Visible = false,
            Position = new Vector2(14.0f, 14.0f),
            GrowHorizontal = Control.GrowDirection.End,
            GrowVertical = Control.GrowDirection.End,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _spectatorHudPanel.AddThemeStyleboxOverride("panel", barStyle);
        rootCtrl.AddChild(_spectatorHudPanel);

        var hbox = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Begin
        };
        hbox.AddThemeConstantOverride("separation", 12);
        _spectatorHudPanel.AddChild(hbox);

        _spectatorToggleButton = new Button
        {
            Name = "SpectatorToggleButton",
            Text = "Switch to Player Mode [F9]",
            CustomMinimumSize = new Vector2(198, 32),
            FocusMode = Control.FocusModeEnum.None
        };
        _spectatorToggleButton.Pressed += OnSpectatorToggleButtonPressed;
        hbox.AddChild(_spectatorToggleButton);

        _spectatorSpeedLabel = new Label
        {
            Name = "SpectatorSpeedLabel",
            Text = "Speed: 18 m/s",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _spectatorSpeedLabel.AddThemeFontSizeOverride("font_size", 12);
        _spectatorSpeedLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.80f, 0.42f, 1.0f));
        hbox.AddChild(_spectatorSpeedLabel);

        _spectatorHintLabel = new Label
        {
            Name = "SpectatorHintLabel",
            Text = "WASD Move | E/Space Up | Q/Shift Down | RMB Look | Scroll Speed",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _spectatorHintLabel.AddThemeFontSizeOverride("font_size", 11);
        _spectatorHintLabel.AddThemeColorOverride("font_color", new Color(0.78f, 0.80f, 0.86f, 0.92f));
        hbox.AddChild(_spectatorHintLabel);
    }

    public void RefreshSpectatorHud()
    {
        bool isSession = Core.GameManager.Instance?.IsSpectatorSession == true;
        bool isSpectator = Core.GameManager.Instance?.IsSpectatorMode == true;

        if (_spectatorHudPanel != null && IsInstanceValid(_spectatorHudPanel))
        {
            _spectatorHudPanel.Visible = isSession || isSpectator;
        }

        if (_spectatorToggleButton != null && IsInstanceValid(_spectatorToggleButton))
        {
            _spectatorToggleButton.Text = isSpectator
                ? "Switch to Player Mode [F9]"
                : "Back to Spectator [F9]";
        }

        if (_spectatorSpeedLabel != null && IsInstanceValid(_spectatorSpeedLabel))
        {
            _spectatorSpeedLabel.Visible = isSpectator;
        }

        if (_spectatorHintLabel != null && IsInstanceValid(_spectatorHintLabel))
        {
            _spectatorHintLabel.Visible = isSpectator;
        }

        SyncSpectatorCameraConnection();

        var bottomPanel = GetNodeOrNull<Control>("Control/Panel");
        if (bottomPanel != null && IsInstanceValid(bottomPanel))
        {
            bottomPanel.Visible = !isSpectator;
        }

        if (isSpectator)
        {
            if (_targetPanel != null && IsInstanceValid(_targetPanel)) _targetPanel.Visible = false;
            if (_bossPanel != null && IsInstanceValid(_bossPanel)) _bossPanel.Visible = false;
            if (_deathOverlay != null && IsInstanceValid(_deathOverlay)) _deathOverlay.Visible = false;
        }

        if (_journalButton != null && IsInstanceValid(_journalButton)) _journalButton.Visible = !isSpectator;
        if (_mapButton != null && IsInstanceValid(_mapButton)) _mapButton.Visible = !isSpectator;
        if (_inventoryButton != null && IsInstanceValid(_inventoryButton)) _inventoryButton.Visible = !isSpectator;
        if (_menuButton != null && IsInstanceValid(_menuButton)) _menuButton.Visible = true;
    }

    private void SyncSpectatorCameraConnection()
    {
        var arena = GetTree()?.CurrentScene as World.TestArena;
        Core.SpectatorCamera? cam = arena?.GetSpectatorCamera();
        if (cam != _connectedSpectatorCamera)
        {
            if (_connectedSpectatorCamera != null && IsInstanceValid(_connectedSpectatorCamera))
            {
                _connectedSpectatorCamera.SpeedChanged -= OnSpectatorSpeedChanged;
            }
            _connectedSpectatorCamera = cam;
            if (_connectedSpectatorCamera != null && IsInstanceValid(_connectedSpectatorCamera))
            {
                _connectedSpectatorCamera.SpeedChanged += OnSpectatorSpeedChanged;
                OnSpectatorSpeedChanged(_connectedSpectatorCamera.CurrentSpeed);
            }
        }
        else if (_connectedSpectatorCamera != null && IsInstanceValid(_connectedSpectatorCamera))
        {
            OnSpectatorSpeedChanged(_connectedSpectatorCamera.CurrentSpeed);
        }
    }

    private void OnSpectatorSpeedChanged(float speed)
    {
        if (_spectatorSpeedLabel != null && IsInstanceValid(_spectatorSpeedLabel))
        {
            string formatted = speed < 10.0f ? $"{speed:0.#}" : $"{Mathf.RoundToInt(speed)}";
            _spectatorSpeedLabel.Text = $"Speed: {formatted} m/s";
        }
    }

    private void OnSpectatorToggleButtonPressed()
    {
        if (GetTree().Paused || IsAnyOtherModalOpen())
        {
            return;
        }

        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        if (GetTree().CurrentScene is World.TestArena arena)
        {
            arena.ToggleSpectatorMode();
        }
    }

    private void BuildPauseSlotsOverlay()
    {
        if (_pauseOverlay == null) return;

        FontFile? serifBold = Core.GameManager.GetOrLoadPinnedResource<FontFile>("res://assets/ui/fonts/LiberationSerif-Bold.ttf");

        _pauseSlotsOverlay = new CenterContainer
        {
            Name = "PauseSlotsOverlay",
            Visible = false,
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _pauseOverlay.AddChild(_pauseSlotsOverlay);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(560, 500)
        };
        _pauseSlotsOverlay.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        var title = new Label
        {
            Text = "SAVE & LOAD SLOTS",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        if (serifBold != null)
        {
            title.AddThemeFontOverride("font", serifBold);
        }
        title.AddThemeFontSizeOverride("font_size", 22);
        title.AddThemeColorOverride("font_color", new Color(0.95f, 0.80f, 0.42f));
        vbox.AddChild(title);

        vbox.AddChild(new HSeparator());

        var createRow = new HBoxContainer();
        createRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(createRow);

        _pauseNewSlotEdit = new LineEdit
        {
            PlaceholderText = "New save slot name...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 34),
            MaxLength = 32
        };
        var editNormal = new StyleBoxFlat
        {
            BgColor = new Color(0.03f, 0.032f, 0.045f, 0.96f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.48f, 0.39f, 0.24f, 0.9f),
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomRight = 4,
            CornerRadiusBottomLeft = 4,
            ContentMarginLeft = 10.0f,
            ContentMarginRight = 10.0f,
            ContentMarginTop = 6.0f,
            ContentMarginBottom = 6.0f
        };
        _pauseNewSlotEdit.AddThemeStyleboxOverride("normal", editNormal);
        _pauseNewSlotEdit.AddThemeStyleboxOverride("focus", editNormal);
        _pauseNewSlotEdit.AddThemeColorOverride("font_color", new Color(0.93f, 0.91f, 0.86f));
        createRow.AddChild(_pauseNewSlotEdit);

        _pauseCreateSaveBtn = new Button
        {
            Text = "Save New Slot",
            CustomMinimumSize = new Vector2(130, 34)
        };
        _pauseCreateSaveBtn.Pressed += OnPauseCreateSavePressed;
        createRow.AddChild(_pauseCreateSaveBtn);

        _pauseSlotsStatusLabel = new Label
        {
            Text = "Save to a slot, load a saved adventure, or delete old slots.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _pauseSlotsStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        _pauseSlotsStatusLabel.AddThemeColorOverride("font_color", new Color(0.78f, 0.80f, 0.86f));
        vbox.AddChild(_pauseSlotsStatusLabel);

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        vbox.AddChild(scroll);

        _pauseSlotsList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _pauseSlotsList.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_pauseSlotsList);

        _pauseSlotsCloseBtn = new Button
        {
            Text = "Back to Pause Menu",
            CustomMinimumSize = new Vector2(0, 36)
        };
        _pauseSlotsCloseBtn.Pressed += ClosePauseSlotsOverlay;
        vbox.AddChild(_pauseSlotsCloseBtn);
    }

    private void BuildBannerAndDeathOverlay()
    {
        var rootCtrl = GetNodeOrNull<Control>("Control");
        if (rootCtrl == null) return;

        var bannerStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.055f, 0.08f, 0.92f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            BorderColor = new Color(0.86f, 0.68f, 0.30f, 0.95f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 18.0f,
            ContentMarginRight = 18.0f,
            ContentMarginTop = 10.0f,
            ContentMarginBottom = 10.0f
        };

        _bannerPanel = new PanelContainer
        {
            Name = "HudBannerPanel",
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -310.0f,
            OffsetRight = 310.0f,
            OffsetTop = 106.0f,
            OffsetBottom = 176.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bannerPanel.AddThemeStyleboxOverride("panel", bannerStyle);

        var bannerBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        bannerBox.AddThemeConstantOverride("separation", 3);
        _bannerPanel.AddChild(bannerBox);

        _bannerTitleLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bannerTitleLabel.AddThemeFontSizeOverride("font_size", 16);
        _bannerTitleLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.84f, 0.44f, 1.0f));
        bannerBox.AddChild(_bannerTitleLabel);

        _bannerSubtitleLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bannerSubtitleLabel.AddThemeFontSizeOverride("font_size", 12);
        _bannerSubtitleLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.88f, 0.92f, 0.95f));
        bannerBox.AddChild(_bannerSubtitleLabel);

        rootCtrl.AddChild(_bannerPanel);

        _deathOverlay = new Control
        {
            Name = "DeathOverlay",
            Visible = false,
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        rootCtrl.AddChild(_deathOverlay);

        var deathBg = new ColorRect
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = new Color(0.14f, 0.02f, 0.02f, 0.62f)
        };
        _deathOverlay.AddChild(deathBg);

        var deathCenter = new CenterContainer
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _deathOverlay.AddChild(deathCenter);

        var deathCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(460, 120),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        deathCenter.AddChild(deathCard);

        var deathVBox = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        deathVBox.AddThemeConstantOverride("separation", 6);
        deathCard.AddChild(deathVBox);

        var deathTitle = new Label
        {
            Text = "YOU HAVE FALLEN — RETURNING TO LAST OBELISK...",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        deathTitle.AddThemeFontSizeOverride("font_size", 18);
        deathTitle.AddThemeColorOverride("font_color", new Color(0.95f, 0.36f, 0.28f, 1.0f));
        deathVBox.AddChild(deathTitle);

        var deathSub = new Label
        {
            Text = "Fallen — Respawning at Obelisk...",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        deathSub.AddThemeFontSizeOverride("font_size", 13);
        deathSub.AddThemeColorOverride("font_color", new Color(0.86f, 0.84f, 0.82f, 0.92f));
        deathVBox.AddChild(deathSub);
    }

    private void BuildBossHudPanel()
    {
        var rootCtrl = GetNodeOrNull<Control>("Control");
        if (rootCtrl == null)
        {
            return;
        }

        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.050f, 0.068f, 0.94f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            BorderColor = new Color(0.78f, 0.58f, 0.25f, 0.95f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 14.0f,
            ContentMarginRight = 14.0f,
            ContentMarginTop = 8.0f,
            ContentMarginBottom = 10.0f
        };

        _bossPanel = new PanelContainer
        {
            Name = "BossPanel",
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -270.0f,
            OffsetRight = 270.0f,
            OffsetTop = 12.0f,
            OffsetBottom = 94.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bossPanel.AddThemeStyleboxOverride("panel", panelStyle);

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 5);
        _bossPanel.AddChild(vbox);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(headerRow);

        var titleBox = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        titleBox.AddThemeConstantOverride("separation", 8);
        headerRow.AddChild(titleBox);

        _bossNameLabel = new Label
        {
            Name = "BossNameLabel",
            Text = "HORN",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bossNameLabel.AddThemeFontSizeOverride("font_size", 17);
        _bossNameLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.82f, 0.46f, 1.0f));
        titleBox.AddChild(_bossNameLabel);

        _bossTitleLabel = new Label
        {
            Name = "BossTitleLabel",
            Text = "Keeper of Graves",
            VerticalAlignment = VerticalAlignment.Bottom,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bossTitleLabel.AddThemeFontSizeOverride("font_size", 12);
        _bossTitleLabel.AddThemeColorOverride("font_color", new Color(0.78f, 0.75f, 0.72f, 0.92f));
        titleBox.AddChild(_bossTitleLabel);

        _bossPhaseLabel = new Label
        {
            Name = "BossPhaseLabel",
            Text = "PHASE I",
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bossPhaseLabel.AddThemeFontSizeOverride("font_size", 12);
        _bossPhaseLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.78f, 0.36f, 1.0f));
        headerRow.AddChild(_bossPhaseLabel);

        var barBg = new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.04f, 0.05f, 0.95f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.55f, 0.40f, 0.22f, 0.90f),
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4
        };

        var barFill = new StyleBoxFlat
        {
            BgColor = new Color(0.78f, 0.14f, 0.16f, 1.0f),
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3
        };

        _bossHealthBar = new ProgressBar
        {
            Name = "BossHealthBar",
            CustomMinimumSize = new Vector2(0, 22),
            ShowPercentage = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bossHealthBar.AddThemeStyleboxOverride("background", barBg);
        _bossHealthBar.AddThemeStyleboxOverride("fill", barFill);
        vbox.AddChild(_bossHealthBar);

        _bossHealthLabel = new Label
        {
            Name = "BossHealthLabel",
            Text = "950 / 950",
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bossHealthLabel.AddThemeFontSizeOverride("font_size", 12);
        _bossHealthLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.94f, 0.90f, 1.0f));
        _bossHealthLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _bossHealthLabel.AddThemeConstantOverride("outline_size", 2);
        _bossHealthBar.AddChild(_bossHealthLabel);

        rootCtrl.AddChild(_bossPanel);
    }

    private static (Button Btn, ColorRect CdFill, Label StateLabel) CreateSkillSlotButton(
        string nodeName,
        string skillTitle,
        string hotkeyText,
        string initialState,
        string iconPath,
        Color stateColor)
    {
        var btn = new Button
        {
            Name = nodeName,
            ClipContents = true,
            CustomMinimumSize = new Vector2(132, 44),
            FocusMode = Control.FocusModeEnum.None
        };

        var cdFill = new ColorRect
        {
            Visible = false,
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = new Color(0.02f, 0.02f, 0.04f, 0.78f)
        };
        btn.AddChild(cdFill);

        var margin = new MarginContainer
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        margin.AddThemeConstantOverride("margin_left", 7);
        margin.AddThemeConstantOverride("margin_top", 4);
        margin.AddThemeConstantOverride("margin_right", 7);
        margin.AddThemeConstantOverride("margin_bottom", 4);
        btn.AddChild(margin);

        var hbox = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        hbox.AddThemeConstantOverride("separation", 6);
        margin.AddChild(hbox);

        var iconRect = new TextureRect
        {
            CustomMinimumSize = new Vector2(22, 22),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        };
        iconRect.Texture = Core.GameManager.GetOrLoadPinnedResource<Texture2D>(iconPath);
        hbox.AddChild(iconRect);

        var vbox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        vbox.AddThemeConstantOverride("separation", 0);
        hbox.AddChild(vbox);

        var topRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddChild(topRow);

        var nameLbl = new Label
        {
            Text = skillTitle,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        nameLbl.AddThemeFontSizeOverride("font_size", 11);
        topRow.AddChild(nameLbl);

        var keyLbl = new Label
        {
            Text = hotkeyText,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        keyLbl.AddThemeColorOverride("font_color", new Color(0.922f, 0.78f, 0.439f, 1.0f));
        keyLbl.AddThemeFontSizeOverride("font_size", 11);
        topRow.AddChild(keyLbl);

        var stateLbl = new Label
        {
            Text = initialState,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        stateLbl.AddThemeColorOverride("font_color", stateColor);
        stateLbl.AddThemeFontSizeOverride("font_size", 10);
        vbox.AddChild(stateLbl);

        return (btn, cdFill, stateLbl);
    }

    private static HSlider AddVolumeSliderRow(VBoxContainer parent, string labelText, float initialValue, Range.ValueChangedEventHandler handler)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);

        var lbl = new Label
        {
            Text = labelText,
            CustomMinimumSize = new Vector2(90, 0)
        };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        row.AddChild(lbl);

        var slider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = initialValue,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        slider.ValueChanged += handler;
        row.AddChild(slider);

        parent.AddChild(row);
        return slider;
    }

    private void EnsureSharedModalUIs()
    {
        if (QuestJournalUI.Instance == null || !IsInstanceValid(QuestJournalUI.Instance) || QuestJournalUI.Instance.IsQueuedForDeletion())
        {
            var journal = new QuestJournalUI { Name = "QuestJournalUI" };
            AddChild(journal);
        }
        if (WorldMapUI.Instance == null || !IsInstanceValid(WorldMapUI.Instance) || WorldMapUI.Instance.IsQueuedForDeletion())
        {
            var map = new WorldMapUI { Name = "WorldMapUI" };
            AddChild(map);
        }
        if (NpcDialogUI.Instance == null || !IsInstanceValid(NpcDialogUI.Instance) || NpcDialogUI.Instance.IsQueuedForDeletion())
        {
            var dialog = new NpcDialogUI { Name = "NpcDialogUI" };
            AddChild(dialog);
        }
        if (StashUI.Instance == null || !IsInstanceValid(StashUI.Instance) || StashUI.Instance.IsQueuedForDeletion())
        {
            var stash = new StashUI { Name = "StashUI" };
            AddChild(stash);
        }
        if (ObeliskUI.Instance == null || !IsInstanceValid(ObeliskUI.Instance) || ObeliskUI.Instance.IsQueuedForDeletion())
        {
            var obelisk = new ObeliskUI { Name = "ObeliskUI" };
            AddChild(obelisk);
        }
    }

    private void OnEventZoneEntered(string _zoneId)
    {
        UpdatePauseSubtitle();
    }

    private void UpdatePauseSubtitle()
    {
        if (_pauseSubtitle == null) return;
        string zoneName = "Training Arena";
        if (!string.IsNullOrEmpty(Core.GameManager.Instance?.CurrentZoneId))
        {
            zoneName = Core.SaveSerializationHelper.GetZoneDisplayName(
                Core.GameManager.Instance.CurrentZoneId,
                Core.GameManager.Instance.CurrentZonePath);
        }
        else if (GetTree().CurrentScene is World.TestArena arena)
        {
            zoneName = arena.GetEffectiveZoneDisplayName();
        }

        if (Core.GameManager.Instance?.IsSpectatorMode == true)
        {
            _pauseSubtitle.Text = $"Gravebound — {zoneName}  |  Spectator Mode";
            return;
        }

        string slotName = Core.SaveSystem.Instance?.ActiveSlotName ?? "";
        if (string.IsNullOrWhiteSpace(slotName))
        {
            if (!string.IsNullOrWhiteSpace(Core.SaveSystem.Instance?.ActiveSlotId))
            {
                slotName = Core.SaveSystem.Instance.ActiveSlotId;
            }
            else if (Core.GameManager.Instance?.IsSpectatorSession == true)
            {
                slotName = "Spectator Session (Unsaved)";
            }
            else
            {
                slotName = "Slot 1 (Auto)";
            }
        }
        _pauseSubtitle.Text = $"Gravebound — {zoneName}  |  Slot: {slotName}";
    }

    public override void _ExitTree()
    {
        DisconnectHeroConnections();

        if (_connectedSpectatorCamera != null && IsInstanceValid(_connectedSpectatorCamera))
        {
            _connectedSpectatorCamera.SpeedChanged -= OnSpectatorSpeedChanged;
        }
        _connectedSpectatorCamera = null;

        if (Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }

        if (_playerDiedConnected && Core.EventBus.Instance != null && IsInstanceValid(Core.EventBus.Instance))
        {
            Core.EventBus.Instance.PlayerDied -= OnEventPlayerDied;
            Core.EventBus.Instance.ZoneEntered -= OnEventZoneEntered;
        }
        _playerDiedConnected = false;

        if (_spectatorToggleButton != null) _spectatorToggleButton.Pressed -= OnSpectatorToggleButtonPressed;
        if (_inventoryButton != null) _inventoryButton.Pressed -= OnInventoryButtonPressed;
        if (_journalButton != null) _journalButton.Pressed -= OnJournalButtonPressed;
        if (_mapButton != null) _mapButton.Pressed -= OnMapButtonPressed;
        if (_menuButton != null) _menuButton.Pressed -= OnMenuButtonPressed;
        if (_skillRmbBtn != null) _skillRmbBtn.Pressed -= OnSkillRmbButtonPressed;
        if (_skillQBtn != null) _skillQBtn.Pressed -= OnSkillQButtonPressed;
        if (_skillWBtn != null) _skillWBtn.Pressed -= OnSkillWButtonPressed;
        if (_skillEBtn != null) _skillEBtn.Pressed -= OnSkillEButtonPressed;
        if (_lootToggleBtn != null) _lootToggleBtn.Pressed -= OnLootToggleButtonPressed;
        if (_resumeButton != null) _resumeButton.Pressed -= OnResumeButtonPressed;
        if (_saveButton != null) _saveButton.Pressed -= OnSaveButtonPressed;
        if (_slotsButton != null) _slotsButton.Pressed -= OnSlotsButtonPressed;
        if (_skipPrologueBtn != null) _skipPrologueBtn.Pressed -= OnSkipProloguePressed;
        if (_pauseCreateSaveBtn != null) _pauseCreateSaveBtn.Pressed -= OnPauseCreateSavePressed;
        if (_pauseSlotsCloseBtn != null) _pauseSlotsCloseBtn.Pressed -= ClosePauseSlotsOverlay;
        if (_mainMenuButton != null) _mainMenuButton.Pressed -= OnMainMenuButtonPressed;
        if (_quitButton != null) _quitButton.Pressed -= OnQuitButtonPressed;
        if (_fullscreenCheck != null) _fullscreenCheck.Toggled -= OnFullscreenToggled;
        if (_labelsCheck != null) _labelsCheck.Toggled -= OnLabelsToggled;
        if (_masterSlider != null) _masterSlider.ValueChanged -= OnMasterVolumeChanged;
        if (_musicSlider != null) _musicSlider.ValueChanged -= OnMusicVolumeChanged;
        if (_sfxSlider != null) _sfxSlider.ValueChanged -= OnSfxVolumeChanged;

        SceneTree? tree = GetTree();
        if (tree != null && _pauseOverlay != null && _pauseOverlay.Visible)
        {
            tree.Paused = false;
        }

        if (Instance == this)
        {
            Instance = null;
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
        if (_heroStats != null && IsInstanceValid(_heroStats))
        {
            _heroStats.StatsChanged -= UpdateHeroStatsDisplay;
            _heroStats.XpChanged -= OnHeroXpChanged;
        }
        _hero = null;
        _heroHealth = null;
        _heroResource = null;
        _heroEquipment = null;
        _heroStats = null;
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

        _heroStats = _hero.Stats;
        if (_heroStats != null)
        {
            _heroStats.StatsChanged += UpdateHeroStatsDisplay;
            _heroStats.XpChanged += OnHeroXpChanged;
        }

        UpdateHeroStatsDisplay();
    }

    private void OnHeroXpChanged(int currentXp, int xpToNext, int level)
    {
        UpdateHeroStatsDisplay();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel") ||
            (@event is InputEventKey escKey && escKey.Pressed && !escKey.Echo &&
             (escKey.Keycode == Key.Escape || escKey.PhysicalKeycode == Key.Escape)))
        {
            if (_pauseSlotsOverlay != null && _pauseSlotsOverlay.Visible)
            {
                ClosePauseSlotsOverlay();
                GetViewport().SetInputAsHandled();
            }
            else if (_pauseOverlay.Visible)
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
            if (node != _pauseOverlay && node is CanvasItem ci && ci.IsVisibleInTree())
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
        _pausePendingDeleteSlotId = "";
        _pausePendingOverwriteSlotId = "";
        if (_pauseSlotsOverlay != null) _pauseSlotsOverlay.Visible = false;
        if (_pausePanel != null) _pausePanel.Visible = true;

        if (paused)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
            if (GetTree().CurrentScene is World.TestArena arena)
            {
                arena.GetSpectatorCamera()?.ReleaseLook();
            }

            UpdatePauseSubtitle();
            var mode = DisplayServer.WindowGetMode();
            bool isFs = mode == DisplayServer.WindowMode.Fullscreen ||
                        mode == DisplayServer.WindowMode.ExclusiveFullscreen;
            _fullscreenCheck.SetPressedNoSignal(isFs);
            _labelsCheck.SetPressedNoSignal(WorldItem.LabelsVisible);

            var audio = Core.AudioManager.Instance;
            if (audio != null)
            {
                if (_masterSlider != null) _masterSlider.SetValueNoSignal(audio.MasterVolume);
                if (_musicSlider != null) _musicSlider.SetValueNoSignal(audio.MusicVolume);
                if (_sfxSlider != null) _sfxSlider.SetValueNoSignal(audio.SfxVolume);
            }
            bool isSpectator = Core.GameManager.Instance?.IsSpectatorMode == true;
            if (_saveButton != null)
            {
                _saveButton.Text = "Save Game";
                _saveButton.Disabled = isSpectator;
                _saveButton.TooltipText = isSpectator ? "Switch to Player Mode before saving." : "";
            }
            if (_slotsButton != null)
            {
                _slotsButton.Disabled = isSpectator;
                _slotsButton.TooltipText = isSpectator ? "Switch to Player Mode before saving or loading." : "";
            }
            if (_skipPrologueBtn != null)
            {
                bool inPrologue = string.Equals(Core.GameManager.Instance?.CurrentZoneId, "prologue_tower", System.StringComparison.OrdinalIgnoreCase)
                    || GetTree().CurrentScene is World.PrologueTowerController;
                _skipPrologueBtn.Visible = inPrologue && !isSpectator;
            }
        }
    }

    private void OnSkipProloguePressed()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        SetPaused(false);
        var gm = Core.GameManager.Instance;
        if (gm == null)
        {
            return;
        }

        var hero = GetTree().GetFirstNodeInGroup("Hero") as Actors.HeroController;
        if (hero != null && IsInstanceValid(hero))
        {
            hero.CancelNavigation();
            gm.CaptureHeroState(hero);
        }

        gm.PlayCutsceneAndTransition(
            "res://assets/video/intro_fade.ogv",
            "res://scenes/world/ValgardOverworld.tscn",
            "obelisk_ashgraves",
            "res://scenes/world/ValgardOverworld.tscn",
            "obelisk_ashgraves");
    }

    private void OnInventoryButtonPressed()
    {
        if (GetTree().Paused || Core.GameManager.Instance?.IsSpectatorMode == true ||
            NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true || ObeliskUI.Instance?.IsOpen == true)
        {
            return;
        }

        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        var invUi = GetTree().Root.FindChild("InventoryUI", true, false) as InventoryUI;
        invUi?.Toggle();
    }

    private void OnJournalButtonPressed()
    {
        if (GetTree().Paused || Core.GameManager.Instance?.IsSpectatorMode == true ||
            NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true || ObeliskUI.Instance?.IsOpen == true) return;
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        QuestJournalUI.Instance?.Toggle();
    }

    private void OnMapButtonPressed()
    {
        if (GetTree().Paused || Core.GameManager.Instance?.IsSpectatorMode == true ||
            NpcDialogUI.Instance?.IsOpen == true || StashUI.Instance?.IsOpen == true || ObeliskUI.Instance?.IsOpen == true) return;
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        WorldMapUI.Instance?.Toggle();
    }

    private void OnSaveButtonPressed()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        bool ok = Core.SaveSystem.Instance?.SaveGame() == true;
        UpdatePauseSubtitle();
        if (_saveButton != null)
        {
            _saveButton.Text = ok ? "Game Saved!" : "Save Failed";
            _saveBtnTimer = 2.0;
        }
    }

    private void OnSlotsButtonPressed()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        _pausePendingDeleteSlotId = "";
        _pausePendingOverwriteSlotId = "";
        if (_pausePanel != null) _pausePanel.Visible = false;
        if (_pauseSlotsOverlay != null) _pauseSlotsOverlay.Visible = true;
        if (_pauseNewSlotEdit != null)
        {
            int nextIdx = (Core.SaveSystem.Instance?.ListSaveSlots().Count ?? 0) + 1;
            _pauseNewSlotEdit.Text = $"Graveborn {nextIdx}";
        }
        RefreshPauseSlotsList();
    }

    private void ClosePauseSlotsOverlay()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        _pausePendingDeleteSlotId = "";
        _pausePendingOverwriteSlotId = "";
        if (_pauseSlotsOverlay != null) _pauseSlotsOverlay.Visible = false;
        if (_pausePanel != null) _pausePanel.Visible = true;
        UpdatePauseSubtitle();
    }

    private void OnPauseCreateSavePressed()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        var ss = Core.SaveSystem.Instance;
        if (ss == null) return;

        string chosenName = _pauseNewSlotEdit?.Text.Trim() ?? "";
        var created = ss.CreateNewSlot(chosenName, resetGameState: false);
        bool ok = ss.SaveGame(created.SlotId);
        if (_pauseSlotsStatusLabel != null)
        {
            _pauseSlotsStatusLabel.Text = ok
                ? $"Saved progress to new slot '{created.SlotName}'."
                : "Failed to save new slot!";
        }
        UpdatePauseSubtitle();
        RefreshPauseSlotsList();
    }

    private void RefreshPauseSlotsList()
    {
        if (_pauseSlotsList == null) return;
        foreach (Node child in _pauseSlotsList.GetChildren())
        {
            child.QueueFree();
        }

        var ss = Core.SaveSystem.Instance;
        var slots = ss?.ListSaveSlots() ?? new System.Collections.Generic.List<Core.SaveSlotMetadata>();
        if (slots.Count == 0)
        {
            if (_pauseSlotsStatusLabel != null)
            {
                _pauseSlotsStatusLabel.Text = "No save slots yet. Enter a name above and click 'Save New Slot'.";
            }
            return;
        }

        foreach (var slot in slots)
        {
            bool isActive = string.Equals(ss?.ActiveSlotId, slot.SlotId, System.StringComparison.OrdinalIgnoreCase);
            var card = new PanelContainer();
            var cardStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.04f, 0.042f, 0.058f, 0.94f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                BorderColor = slot.IsCorrupt
                    ? new Color(0.75f, 0.28f, 0.24f, 0.85f)
                    : (isActive ? new Color(0.86f, 0.70f, 0.32f, 0.95f) : new Color(0.38f, 0.31f, 0.21f, 0.85f)),
                CornerRadiusTopLeft = 5,
                CornerRadiusTopRight = 5,
                CornerRadiusBottomRight = 5,
                CornerRadiusBottomLeft = 5,
                ContentMarginLeft = 10.0f,
                ContentMarginRight = 10.0f,
                ContentMarginTop = 7.0f,
                ContentMarginBottom = 7.0f
            };
            card.AddThemeStyleboxOverride("panel", cardStyle);
            _pauseSlotsList.AddChild(card);

            var hbox = new HBoxContainer();
            hbox.AddThemeConstantOverride("separation", 8);
            card.AddChild(hbox);

            var infoCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            infoCol.AddThemeConstantOverride("separation", 2);
            hbox.AddChild(infoCol);

            string activeTag = isActive ? "  [Active]" : "";
            var titleLbl = new Label
            {
                Text = slot.IsCorrupt
                    ? $"{slot.SlotName}  [Corrupted]"
                    : $"{slot.SlotName}  (Lv {slot.Level}){activeTag}"
            };
            titleLbl.AddThemeFontSizeOverride("font_size", 13);
            titleLbl.AddThemeColorOverride("font_color", slot.IsCorrupt
                ? new Color(0.95f, 0.42f, 0.36f)
                : new Color(0.95f, 0.82f, 0.44f));
            infoCol.AddChild(titleLbl);

            string detailText = slot.IsCorrupt
                ? $"File: {slot.SlotId}.json — Corrupted"
                : $"{slot.CurrentZoneDisplayName}  •  Obelisks: {slot.ActivatedObeliskCount}/4  •  Bosses: {slot.DefeatedBossCount}/2";
            var detailLbl = new Label { Text = detailText };
            detailLbl.AddThemeFontSizeOverride("font_size", 11);
            detailLbl.AddThemeColorOverride("font_color", new Color(0.82f, 0.84f, 0.88f));
            infoCol.AddChild(detailLbl);

            var btnBox = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
            btnBox.AddThemeConstantOverride("separation", 5);
            hbox.AddChild(btnBox);

            string slotId = slot.SlotId;
            bool confirmingOverwrite = string.Equals(_pausePendingOverwriteSlotId, slotId, System.StringComparison.OrdinalIgnoreCase);
            bool confirmingDelete = string.Equals(_pausePendingDeleteSlotId, slotId, System.StringComparison.OrdinalIgnoreCase);

            if (confirmingOverwrite)
            {
                var confirmSave = new Button { Text = "Confirm Save", CustomMinimumSize = new Vector2(96, 30) };
                confirmSave.Pressed += () =>
                {
                    _pausePendingOverwriteSlotId = "";
                    bool ok = ss?.SaveGame(slotId) == true;
                    if (_pauseSlotsStatusLabel != null)
                    {
                        _pauseSlotsStatusLabel.Text = ok ? $"Overwrote slot '{slot.SlotName}'." : "Save failed!";
                    }
                    UpdatePauseSubtitle();
                    RefreshPauseSlotsList();
                };
                btnBox.AddChild(confirmSave);

                var cancelSave = new Button { Text = "Cancel", CustomMinimumSize = new Vector2(62, 30) };
                cancelSave.Pressed += () =>
                {
                    _pausePendingOverwriteSlotId = "";
                    RefreshPauseSlotsList();
                };
                btnBox.AddChild(cancelSave);
            }
            else if (confirmingDelete)
            {
                var confirmDel = new Button { Text = "Confirm Del", CustomMinimumSize = new Vector2(92, 30) };
                confirmDel.AddThemeColorOverride("font_color", new Color(1.0f, 0.42f, 0.34f));
                confirmDel.Pressed += () =>
                {
                    _pausePendingDeleteSlotId = "";
                    ss?.DeleteSlot(slotId);
                    if (_pauseSlotsStatusLabel != null)
                    {
                        _pauseSlotsStatusLabel.Text = $"Deleted slot '{slot.SlotName}'.";
                    }
                    UpdatePauseSubtitle();
                    RefreshPauseSlotsList();
                };
                btnBox.AddChild(confirmDel);

                var cancelDel = new Button { Text = "Cancel", CustomMinimumSize = new Vector2(62, 30) };
                cancelDel.Pressed += () =>
                {
                    _pausePendingDeleteSlotId = "";
                    RefreshPauseSlotsList();
                };
                btnBox.AddChild(cancelDel);
            }
            else
            {
                var saveBtn = new Button { Text = "Save", CustomMinimumSize = new Vector2(58, 30) };
                saveBtn.Pressed += () =>
                {
                    if (isActive)
                    {
                        bool ok = ss?.SaveGame(slotId) == true;
                        if (_pauseSlotsStatusLabel != null)
                        {
                            _pauseSlotsStatusLabel.Text = ok ? $"Saved '{slot.SlotName}'." : "Save failed!";
                        }
                        RefreshPauseSlotsList();
                    }
                    else
                    {
                        _pausePendingOverwriteSlotId = slotId;
                        _pausePendingDeleteSlotId = "";
                        RefreshPauseSlotsList();
                    }
                };
                btnBox.AddChild(saveBtn);

                var loadBtn = new Button { Text = "Load", CustomMinimumSize = new Vector2(58, 30), Disabled = slot.IsCorrupt };
                loadBtn.Pressed += () =>
                {
                    Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
                    if (ss?.LoadSlot(slotId) != true)
                    {
                        if (_pauseSlotsStatusLabel != null)
                        {
                            _pauseSlotsStatusLabel.Text = $"Failed to load '{slot.SlotName}'.";
                        }
                        RefreshPauseSlotsList();
                    }
                };
                btnBox.AddChild(loadBtn);

                var delBtn = new Button
                {
                    Text = "Delete",
                    CustomMinimumSize = new Vector2(64, 30),
                    Disabled = isActive,
                    TooltipText = isActive ? "Cannot delete the currently active save slot." : ""
                };
                delBtn.Pressed += () =>
                {
                    _pausePendingDeleteSlotId = slotId;
                    _pausePendingOverwriteSlotId = "";
                    RefreshPauseSlotsList();
                };
                btnBox.AddChild(delBtn);
            }
        }
    }

    private static void OnMasterVolumeChanged(double val)
    {
        if (Core.AudioManager.Instance != null)
            Core.AudioManager.Instance.MasterVolume = (float)val;
    }

    private static void OnMusicVolumeChanged(double val)
    {
        if (Core.AudioManager.Instance != null)
            Core.AudioManager.Instance.MusicVolume = (float)val;
    }

    private static void OnSfxVolumeChanged(double val)
    {
        if (Core.AudioManager.Instance != null)
            Core.AudioManager.Instance.SfxVolume = (float)val;
    }

    private void OnMenuButtonPressed()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        SetPaused(!_pauseOverlay.Visible);
    }

    private void OnSkillRmbButtonPressed()
    {
        if (GetTree().Paused || IsAnyOtherModalOpen()) return;
        _hero?.CastSkillRmb();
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

    private void OnSkillEButtonPressed()
    {
        if (GetTree().Paused || IsAnyOtherModalOpen()) return;
        _hero?.CastSkillE();
    }

    private void OnQuickbarButtonPressed(int slotIndex)
    {
        if (GetTree().Paused || IsAnyOtherModalOpen()) return;
        _hero?.UseQuickbarSlot(slotIndex);
    }

    private void OnLootToggleButtonPressed()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        WorldItem.ToggleLabels(GetTree());
        SyncLootLabelDisplay();
    }

    private void OnResumeButtonPressed()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        SetPaused(false);
    }

    private void OnMainMenuButtonPressed()
    {
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        SetPaused(false);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Core.GameManager.Instance?.ExitSpectatorSession();
        const string mainMenuPath = "res://scenes/ui/MainMenu.tscn";
        if (Core.GameManager.Instance != null)
        {
            Core.GameManager.Instance.ChangeSceneDeferred(mainMenuPath);
        }
        else if (ResourceLoader.Exists(mainMenuPath))
        {
            var packed = Core.GameManager.GetOrLoadPinnedScene(mainMenuPath);
            if (packed != null)
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            }
            else
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, mainMenuPath);
            }
        }
    }

    private void OnQuitButtonPressed()
    {
        GetTree().Paused = false;
        GetTree().Quit();
    }

    public static void ShowGlobalBanner(string title, string subtitle = "", float duration = 3.5f)
    {
        if (Instance != null && IsInstanceValid(Instance))
        {
            Instance.ShowBanner(title, subtitle, duration);
        }
    }

    public void ShowBanner(string title, string subtitle = "", float duration = 3.5f)
    {
        if (_bannerPanel == null || _bannerTitleLabel == null || _bannerSubtitleLabel == null)
        {
            return;
        }

        _bannerTitleLabel.Text = title;
        _bannerSubtitleLabel.Text = subtitle;
        _bannerSubtitleLabel.Visible = !string.IsNullOrWhiteSpace(subtitle);
        _bannerPanel.Visible = true;
        _bannerTimer = Mathf.Max(0.5f, duration);
    }

    public void HideDeathOverlay()
    {
        if (_deathOverlay != null && IsInstanceValid(_deathOverlay))
        {
            _deathOverlay.Visible = false;
        }
    }

    private void OnEventPlayerDied()
    {
        if (Core.GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        if (_deathOverlay != null && IsInstanceValid(_deathOverlay))
        {
            _deathOverlay.Visible = true;
        }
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
            _armorLabel.Text = $"ARM: {_hero.TotalArmor:0}";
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

        if (_deathOverlay != null && current > 0.0f)
        {
            _deathOverlay.Visible = false;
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
        if (_saveBtnTimer > 0.0)
        {
            _saveBtnTimer -= delta;
            if (_saveBtnTimer <= 0.0 && _saveButton != null)
            {
                _saveButton.Text = "Save Game";
            }
        }

        if (_bannerTimer > 0.0)
        {
            _bannerTimer -= delta;
            if (_bannerTimer <= 0.0 && _bannerPanel != null)
            {
                _bannerPanel.Visible = false;
            }
        }

        if (GetTree().Paused)
        {
            return;
        }

        if (Core.GameManager.Instance?.IsSpectatorMode == true)
        {
            SyncSpectatorCameraConnection();
            return;
        }

        SyncLootLabelDisplay();
        ProcessBossFrame();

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
        float costRmb = _hero.SkillRmb?.ResourceCost ?? 20.0f;
        float costQ = _hero.SkillQ?.ResourceCost ?? 15.0f;
        float costW = _hero.SkillW?.ResourceCost ?? 25.0f;
        float costE = _hero.SkillE?.ResourceCost ?? 30.0f;

        UpdateSkillButton(
            _skillRmbCooldownFill,
            _skillRmbStateLabel,
            _hero.CooldownRmb,
            _hero.MaxCooldownRmb,
            currentMana >= costRmb,
            costRmb,
            _hero.IsSkillUnlocked(_hero.SkillRmb),
            _hero.SkillRmb?.RequiredLevel ?? 1,
            SkillRmbReadyColor,
            ref _skillRmbCache);

        UpdateSkillButton(
            _skillQCooldownFill,
            _skillQStateLabel,
            _hero.CooldownQ,
            _hero.MaxCooldownQ,
            currentMana >= costQ,
            costQ,
            _hero.IsSkillUnlocked(_hero.SkillQ),
            _hero.SkillQ?.RequiredLevel ?? 1,
            SkillQReadyColor,
            ref _skillQCache);

        UpdateSkillButton(
            _skillWCooldownFill,
            _skillWStateLabel,
            _hero.CooldownW,
            _hero.MaxCooldownW,
            currentMana >= costW,
            costW,
            _hero.IsSkillUnlocked(_hero.SkillW),
            _hero.SkillW?.RequiredLevel ?? 5,
            SkillWReadyColor,
            ref _skillWCache);

        UpdateSkillButton(
            _skillECooldownFill,
            _skillEStateLabel,
            _hero.CooldownE,
            _hero.MaxCooldownE,
            currentMana >= costE,
            costE,
            _hero.IsSkillUnlocked(_hero.SkillE),
            _hero.SkillE?.RequiredLevel ?? 8,
            SkillEReadyColor,
            ref _skillECache);

        UpdateQuickbarSlots();
        ProcessTargetFrame(delta);
    }

    private void UpdateQuickbarSlots()
    {
        if (_hero == null) return;

        float cd = _hero.PotionCooldown;
        float maxCd = _hero.MaxPotionCooldown;
        float cdRatio = (cd > 0.0f && maxCd > 0.001f) ? Mathf.Clamp(cd / maxCd, 0.0f, 1.0f) : 0.0f;

        for (int i = 0; i < 4; i++)
        {
            if (_quickCountLabels[i] == null) continue;

            int count = _hero.GetQuickbarSlotCount(i);
            string itemId = _hero.GetQuickbarItemId(i);
            var itemData = !string.IsNullOrEmpty(itemId) ? Core.GameManager.Instance?.ResolveItemById(itemId) : null;

            if (_quickIcons[i] != null)
            {
                _quickIcons[i].Texture = itemData?.Icon ?? _defaultPotionIcon;
                _quickIcons[i].Modulate = count > 0 ? Colors.White : new Color(0.5f, 0.5f, 0.55f, 0.55f);
            }

            _quickCountLabels[i].Text = cd > 0.0f && count > 0 ? $"{cd:F1}s" : $"x{count}";
            _quickCountLabels[i].AddThemeColorOverride(
                "font_color",
                count > 0 ? new Color(0.95f, 0.92f, 0.80f, 1.0f) : new Color(0.55f, 0.55f, 0.60f, 0.8f));

            if (_quickCooldownFills[i] != null)
            {
                _quickCooldownFills[i].Visible = cdRatio > 0.0f && count > 0;
                _quickCooldownFills[i].AnchorTop = 1.0f - cdRatio;
            }
        }
    }

    private static void UpdateSkillButton(
        ColorRect cooldownFill,
        Label stateLabel,
        float cooldown,
        float maxCooldown,
        bool hasEnoughMana,
        float manaCost,
        bool isUnlocked,
        int requiredLevel,
        Color readyColor,
        ref SkillButtonCache cache)
    {
        if (cooldownFill == null || stateLabel == null)
        {
            return;
        }

        bool cdVisible;
        float anchorTop;
        string targetText;
        Color targetColor;

        if (!isUnlocked)
        {
            cdVisible = true;
            anchorTop = 0.0f;
            targetText = $"[LOCKED] Lv {requiredLevel}";
            targetColor = SkillLockedColor;
        }
        else if (cooldown > 0.0f)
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

    private void ProcessBossFrame()
    {
        if (_bossPanel == null || _bossHealthBar == null || _bossNameLabel == null ||
            _bossTitleLabel == null || _bossPhaseLabel == null || _bossHealthLabel == null)
        {
            return;
        }

        BossController? activeBoss = null;
        HealthComponent? bossHealth = null;

        foreach (Node node in GetTree().GetNodesInGroup("Bosses"))
        {
            if (node is BossController boss && IsInstanceValid(boss) && boss.IsEngaged)
            {
                var hp = boss.GetParent()?.GetNodeOrNull<HealthComponent>("HealthComponent");
                if (hp != null && !hp.IsDead)
                {
                    activeBoss = boss;
                    bossHealth = hp;
                    break;
                }
            }
        }

        if (activeBoss == null || bossHealth == null)
        {
            _bossPanel.Visible = false;
            return;
        }

        _bossPanel.Visible = true;
        _bossNameLabel.Text = activeBoss.BossDisplayName.ToUpperInvariant();
        _bossTitleLabel.Text = activeBoss.BossTitle;

        bool phase2 = activeBoss.CurrentPhase >= 2;
        _bossPhaseLabel.Text = phase2 ? "PHASE II" : "PHASE I";
        _bossPhaseLabel.AddThemeColorOverride(
            "font_color",
            phase2 ? new Color(1.0f, 0.36f, 0.22f, 1.0f) : new Color(0.95f, 0.78f, 0.36f, 1.0f));

        _bossHealthBar.MaxValue = bossHealth.MaxHealth;
        _bossHealthBar.Value = bossHealth.CurrentHealth;
        _bossHealthLabel.Text = $"{Mathf.CeilToInt(bossHealth.CurrentHealth)} / {Mathf.CeilToInt(bossHealth.MaxHealth)} HP";
    }

    private void UpdateTargetPanelDisplay(HealthComponent health)
    {
        if (_hero == null || _currentTarget == null)
        {
            return;
        }

        bool bossBarVisible = _bossPanel != null && _bossPanel.Visible;
        if (bossBarVisible && _currentTarget.GetNodeOrNull<BossController>("BossController") != null)
        {
            _targetPanel.Visible = false;
            return;
        }

        _targetPanel.OffsetTop = bossBarVisible ? 104.0f : 14.0f;
        _targetPanel.OffsetBottom = bossBarVisible ? 172.0f : 82.0f;

        _targetPanel.Visible = true;
        _targetHealthBar.MaxValue = health.MaxHealth;
        _targetHealthBar.Value = health.CurrentHealth;

        float heroDmg = Mathf.Max(1.0f, _hero.AttackDamage);
        int hitsLeft = Mathf.CeilToInt(health.CurrentHealth / heroDmg);
        string hitWord = hitsLeft == 1 ? "hit" : "hits";

        _targetNameLabel.Text = _currentTarget is DummyEnemy dummy
            ? dummy.GetEffectiveDisplayName()
            : _currentTarget.Name.ToString();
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
