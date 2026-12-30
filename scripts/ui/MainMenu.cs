using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Core;

namespace Gravebound.UI;

public partial class MainMenu : Control
{
    private const string FirstZonePath = "res://scenes/world/ValgardOverworld.tscn";
    private const string PrologueScenePath = "res://scenes/world/PrologueTower.tscn";
    private const string IntroCurseVideoPath = "res://assets/video/intro_curse.ogv";

    private Button _spectatorModeBtn = null!;
    private Button _continueBtn = null!;
    private Button _newGameBtn = null!;
    private Button _manageSavesBtn = null!;
    private Button _settingsBtn = null!;
    private Button _quitBtn = null!;
    private Label _statusLabel = null!;

    private PanelContainer _newGamePanel = null!;
    private LineEdit _newSlotNameEdit = null!;
    private Button _createStartBtn = null!;
    private VBoxContainer _newGameOverwriteList = null!;
    private Button _newGameCloseBtn = null!;

    private PanelContainer _slotsPanel = null!;
    private Label _slotsStatusLabel = null!;
    private VBoxContainer _slotsList = null!;
    private Button _slotsCloseBtn = null!;

    private PanelContainer _settingsPanel = null!;
    private HSlider _masterSlider = null!;
    private HSlider _musicSlider = null!;
    private HSlider _sfxSlider = null!;
    private CheckButton _fullscreenCheck = null!;
    private Button _settingsCloseBtn = null!;

    private string _pendingDeleteSlotId = "";
    private string _pendingOverwriteSlotId = "";

    public override void _Ready()
    {
        GetTree().Paused = false;
        GameManager.Instance?.ResetSessionSpawnMemory();

        _spectatorModeBtn = GetNode<Button>("%SpectatorModeButton");
        _continueBtn = GetNode<Button>("%ContinueButton");
        _newGameBtn = GetNode<Button>("%NewGameButton");
        _manageSavesBtn = GetNode<Button>("%ManageSavesButton");
        _settingsBtn = GetNode<Button>("%SettingsButton");
        _quitBtn = GetNode<Button>("%QuitButton");
        _statusLabel = GetNode<Label>("%StatusLabel");

        _newGamePanel = GetNode<PanelContainer>("%NewGamePanel");
        _newSlotNameEdit = GetNode<LineEdit>("%NewSlotNameEdit");
        _createStartBtn = GetNode<Button>("%CreateStartButton");
        _newGameOverwriteList = GetNode<VBoxContainer>("%NewGameOverwriteList");
        _newGameCloseBtn = GetNode<Button>("%NewGameCloseButton");

        _slotsPanel = GetNode<PanelContainer>("%SlotsPanel");
        _slotsStatusLabel = GetNode<Label>("%SlotsStatusLabel");
        _slotsList = GetNode<VBoxContainer>("%SlotsList");
        _slotsCloseBtn = GetNode<Button>("%SlotsCloseButton");

        _settingsPanel = GetNode<PanelContainer>("%SettingsPanel");
        _masterSlider = GetNode<HSlider>("%MasterSlider");
        _musicSlider = GetNode<HSlider>("%MusicSlider");
        _sfxSlider = GetNode<HSlider>("%SfxSlider");
        _fullscreenCheck = GetNode<CheckButton>("%FullscreenCheck");
        _settingsCloseBtn = GetNode<Button>("%SettingsCloseButton");

        ApplyLineEditStyle(_newSlotNameEdit);

        _spectatorModeBtn.Pressed += OnSpectatorModePressed;
        _continueBtn.Pressed += ContinueGame;
        _newGameBtn.Pressed += OnNewGamePressed;
        _manageSavesBtn.Pressed += OnManageSavesPressed;
        _settingsBtn.Pressed += OnSettingsPressed;
        _quitBtn.Pressed += OnQuitPressed;

        _createStartBtn.Pressed += OnCreateStartPressed;
        _newGameCloseBtn.Pressed += CloseSidePanels;
        _slotsCloseBtn.Pressed += CloseSidePanels;
        _settingsCloseBtn.Pressed += CloseSidePanels;

        _masterSlider.ValueChanged += OnMasterVolumeChanged;
        _musicSlider.ValueChanged += OnMusicVolumeChanged;
        _sfxSlider.ValueChanged += OnSfxVolumeChanged;
        _fullscreenCheck.Toggled += OnFullscreenToggled;

        CloseSidePanels();
        RefreshContinueButton();
        SyncSettingsControls();

        AudioManager.Instance?.PlayMusic("mus_hub", 0.8f);
    }

    public override void _ExitTree()
    {
        if (_spectatorModeBtn != null) _spectatorModeBtn.Pressed -= OnSpectatorModePressed;
        if (_continueBtn != null) _continueBtn.Pressed -= ContinueGame;
        if (_newGameBtn != null) _newGameBtn.Pressed -= OnNewGamePressed;
        if (_manageSavesBtn != null) _manageSavesBtn.Pressed -= OnManageSavesPressed;
        if (_settingsBtn != null) _settingsBtn.Pressed -= OnSettingsPressed;
        if (_quitBtn != null) _quitBtn.Pressed -= OnQuitPressed;
        if (_createStartBtn != null) _createStartBtn.Pressed -= OnCreateStartPressed;
        if (_newGameCloseBtn != null) _newGameCloseBtn.Pressed -= CloseSidePanels;
        if (_slotsCloseBtn != null) _slotsCloseBtn.Pressed -= CloseSidePanels;
        if (_settingsCloseBtn != null) _settingsCloseBtn.Pressed -= CloseSidePanels;
        if (_masterSlider != null) _masterSlider.ValueChanged -= OnMasterVolumeChanged;
        if (_musicSlider != null) _musicSlider.ValueChanged -= OnMusicVolumeChanged;
        if (_sfxSlider != null) _sfxSlider.ValueChanged -= OnSfxVolumeChanged;
        if (_fullscreenCheck != null) _fullscreenCheck.Toggled -= OnFullscreenToggled;
    }

    private static void ApplyLineEditStyle(LineEdit edit)
    {
        var normal = new StyleBoxFlat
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
        var focus = (StyleBoxFlat)normal.Duplicate();
        focus.BorderColor = new Color(0.92f, 0.78f, 0.44f, 1.0f);
        edit.AddThemeStyleboxOverride("normal", normal);
        edit.AddThemeStyleboxOverride("focus", focus);
        edit.AddThemeColorOverride("font_color", new Color(0.93f, 0.91f, 0.86f));
        edit.AddThemeColorOverride("font_placeholder_color", new Color(0.55f, 0.55f, 0.60f));
    }

    private static StyleBoxFlat CreateSlotCardStyle(bool isCorrupt)
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.04f, 0.042f, 0.058f, 0.94f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = isCorrupt
                ? new Color(0.75f, 0.28f, 0.24f, 0.85f)
                : new Color(0.38f, 0.31f, 0.21f, 0.85f),
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomRight = 5,
            CornerRadiusBottomLeft = 5,
            ContentMarginLeft = 12.0f,
            ContentMarginRight = 12.0f,
            ContentMarginTop = 8.0f,
            ContentMarginBottom = 8.0f
        };
    }

    public void RefreshContinueButton()
    {
        var recent = SaveSystem.Instance?.GetMostRecentValidSlot();
        bool hasSave = recent != null;
        _continueBtn.Disabled = !hasSave;
        _statusLabel.Text = hasSave
            ? $"Continue '{recent!.SlotName}'  •  Lv {recent.Level}  •  {recent.CurrentZoneDisplayName}"
            : "Begin a new journey in The Ashgraves.";
    }

    private void CloseSidePanels()
    {
        _newGamePanel.Visible = false;
        _slotsPanel.Visible = false;
        _settingsPanel.Visible = false;
        _pendingDeleteSlotId = "";
        _pendingOverwriteSlotId = "";
    }

    private void SyncSettingsControls()
    {
        var audio = AudioManager.Instance;
        if (audio != null)
        {
            _masterSlider.SetValueNoSignal(audio.MasterVolume);
            _musicSlider.SetValueNoSignal(audio.MusicVolume);
            _sfxSlider.SetValueNoSignal(audio.SfxVolume);
        }

        var mode = DisplayServer.WindowGetMode();
        bool isFs = mode == DisplayServer.WindowMode.Fullscreen ||
                    mode == DisplayServer.WindowMode.ExclusiveFullscreen;
        _fullscreenCheck.SetPressedNoSignal(isFs);
    }

    private void OnNewGamePressed()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        bool wasVisible = _newGamePanel.Visible;
        CloseSidePanels();
        if (!wasVisible)
        {
            int nextIndex = (SaveSystem.Instance?.ListSaveSlots().Count ?? 0) + 1;
            _newSlotNameEdit.Text = $"Graveborn {nextIndex}";
            RefreshOverwriteList();
            _newGamePanel.Visible = true;
        }
    }

    private void OnCreateStartPressed()
    {
        string requestedName = _newSlotNameEdit.Text.Trim();
        StartNewGameWithSlotName(requestedName);
    }

    public void StartNewGame() => StartNewGameWithSlotName(null);

    public static bool ShouldRunPrologue()
    {
        return EvaluateShouldRunPrologue(
            isHeadless: DisplayServer.GetName() == "headless",
            skipEnv: System.Environment.GetEnvironmentVariable("GRAVEBOUND_SKIP_PROLOGUE"),
            runEnv: System.Environment.GetEnvironmentVariable("GRAVEBOUND_RUN_PROLOGUE"),
            prologueExists: ResourceLoader.Exists(PrologueScenePath));
    }

    public static bool EvaluateShouldRunPrologue(bool isHeadless, string? skipEnv, string? runEnv, bool prologueExists)
    {
        if (skipEnv == "1")
        {
            return false;
        }
        if (isHeadless && runEnv != "1")
        {
            return false;
        }
        return prologueExists;
    }

    public void StartNewGameWithSlotName(string? slotName)
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        GameManager.Instance?.ResetNewGame();
        SaveSystem.Instance?.CreateNewSlot(slotName, resetGameState: false);
        TransitionToNewGameStart();
    }

    private void OverwriteSlotAndStart(string slotId, string? newSlotName)
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        GameManager.Instance?.ResetNewGame();
        SaveSystem.Instance?.CreateNewSlot(newSlotName, resetGameState: false, targetSlotId: slotId);
        TransitionToNewGameStart();
    }

    public void StartSpectatorMode() => OnSpectatorModePressed();

    private void OnSpectatorModePressed()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        SaveSystem.Instance?.ResetActiveSlot();
        GameManager.Instance?.EnterSpectatorSession();
        TransitionToFirstZone();
    }

    private void TransitionToNewGameStart()
    {
        if (!ShouldRunPrologue())
        {
            TransitionToFirstZone();
            return;
        }

        if (GameManager.Instance != null && ResourceLoader.Exists(IntroCurseVideoPath))
        {
            GameManager.Instance.PlayCutsceneAndTransition(
                IntroCurseVideoPath,
                PrologueScenePath,
                "HeroSpawn",
                PrologueScenePath,
                "HeroSpawn");
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.PendingSpawnMarker = "HeroSpawn";
            GameManager.Instance.PendingSpawnPosition = null;
            GameManager.Instance.LastRespawnZonePath = PrologueScenePath;
            GameManager.Instance.LastRespawnObeliskId = "HeroSpawn";
            GameManager.Instance.ChangeSceneDeferred(PrologueScenePath);
        }
        else if (ResourceLoader.Exists(PrologueScenePath))
        {
            var packed = GameManager.GetOrLoadPinnedScene(PrologueScenePath);
            if (packed != null)
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            }
            else
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, PrologueScenePath);
            }
        }
    }

    private void TransitionToFirstZone()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ChangeSceneDeferred(FirstZonePath);
        }
        else if (ResourceLoader.Exists(FirstZonePath))
        {
            var packed = GameManager.GetOrLoadPinnedScene(FirstZonePath);
            if (packed != null)
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            }
            else
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, FirstZonePath);
            }
        }
    }

    public void ContinueGame()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        var recent = SaveSystem.Instance?.GetMostRecentValidSlot();
        if (recent != null)
        {
            if (SaveSystem.Instance?.LoadSlot(recent.SlotId) != true)
            {
                _statusLabel.Text = "Failed to load the latest save slot!";
                RefreshContinueButton();
            }
        }
    }

    public bool LoadSaveSlot(string slotId)
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        bool ok = SaveSystem.Instance?.LoadSlot(slotId) == true;
        if (!ok)
        {
            _slotsStatusLabel.Text = $"Unable to load '{slotId}' (corrupted or missing).";
            RefreshSlotsList();
            RefreshContinueButton();
        }
        return ok;
    }

    private void OnManageSavesPressed()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        bool wasVisible = _slotsPanel.Visible;
        CloseSidePanels();
        if (!wasVisible)
        {
            RefreshSlotsList();
            _slotsPanel.Visible = true;
        }
    }

    private void RefreshOverwriteList()
    {
        foreach (Node child in _newGameOverwriteList.GetChildren())
        {
            child.QueueFree();
        }

        List<SaveSlotMetadata> slots = SaveSystem.Instance?.ListSaveSlots() ?? new List<SaveSlotMetadata>();
        if (slots.Count == 0)
        {
            var empty = new Label
            {
                Text = "No existing save slots yet.",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            empty.AddThemeFontSizeOverride("font_size", 12);
            empty.AddThemeColorOverride("font_color", new Color(0.62f, 0.62f, 0.68f));
            _newGameOverwriteList.AddChild(empty);
            return;
        }

        foreach (var slot in slots)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", CreateSlotCardStyle(slot.IsCorrupt));
            _newGameOverwriteList.AddChild(card);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            card.AddChild(row);

            var info = new Label
            {
                Text = slot.IsCorrupt
                    ? $"{slot.SlotName}  •  Corrupted Save"
                    : $"{slot.SlotName}  •  Lv {slot.Level}  •  {slot.CurrentZoneDisplayName}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center
            };
            info.AddThemeFontSizeOverride("font_size", 12);
            row.AddChild(info);

            bool confirming = string.Equals(_pendingOverwriteSlotId, slot.SlotId, StringComparison.OrdinalIgnoreCase);
            if (!confirming)
            {
                var btn = new Button
                {
                    Text = "Overwrite",
                    CustomMinimumSize = new Vector2(96, 30)
                };
                string targetId = slot.SlotId;
                btn.Pressed += () =>
                {
                    _pendingOverwriteSlotId = targetId;
                    RefreshOverwriteList();
                };
                row.AddChild(btn);
            }
            else
            {
                var confirmBtn = new Button
                {
                    Text = "Confirm",
                    CustomMinimumSize = new Vector2(82, 30)
                };
                confirmBtn.AddThemeColorOverride("font_color", new Color(1.0f, 0.45f, 0.35f));
                string targetId = slot.SlotId;
                string fallbackName = slot.SlotName;
                confirmBtn.Pressed += () =>
                {
                    string chosenName = _newSlotNameEdit.Text.Trim();
                    OverwriteSlotAndStart(targetId, string.IsNullOrEmpty(chosenName) ? fallbackName : chosenName);
                };
                row.AddChild(confirmBtn);

                var cancelBtn = new Button
                {
                    Text = "Cancel",
                    CustomMinimumSize = new Vector2(70, 30)
                };
                cancelBtn.Pressed += () =>
                {
                    _pendingOverwriteSlotId = "";
                    RefreshOverwriteList();
                };
                row.AddChild(cancelBtn);
            }
        }
    }

    public void RefreshSlotsList()
    {
        foreach (Node child in _slotsList.GetChildren())
        {
            child.QueueFree();
        }

        List<SaveSlotMetadata> slots = SaveSystem.Instance?.ListSaveSlots() ?? new List<SaveSlotMetadata>();
        if (slots.Count == 0)
        {
            _slotsStatusLabel.Text = "No saved adventures found. Use 'New Game' to create a save slot.";
            var empty = new Label
            {
                Text = "No save slots yet.",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            empty.AddThemeColorOverride("font_color", new Color(0.65f, 0.65f, 0.70f));
            _slotsList.AddChild(empty);
            return;
        }

        _slotsStatusLabel.Text = $"{slots.Count} save slot(s) found. Select a slot to Load or Delete.";

        foreach (var slot in slots)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", CreateSlotCardStyle(slot.IsCorrupt));
            _slotsList.AddChild(card);

            var hbox = new HBoxContainer();
            hbox.AddThemeConstantOverride("separation", 10);
            card.AddChild(hbox);

            var infoCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            infoCol.AddThemeConstantOverride("separation", 2);
            hbox.AddChild(infoCol);

            var titleLbl = new Label
            {
                Text = slot.IsCorrupt ? $"{slot.SlotName}  [Corrupted]" : $"{slot.SlotName}  (Lv {slot.Level})"
            };
            titleLbl.AddThemeFontSizeOverride("font_size", 14);
            titleLbl.AddThemeColorOverride("font_color", slot.IsCorrupt
                ? new Color(0.95f, 0.42f, 0.36f)
                : new Color(0.95f, 0.82f, 0.44f));
            infoCol.AddChild(titleLbl);

            string detailText = slot.IsCorrupt
                ? $"File: {slot.SlotId}.json — Invalid or incompatible schema"
                : $"{slot.CurrentZoneDisplayName}  •  Obelisks: {slot.ActivatedObeliskCount}/4  •  Bosses: {slot.DefeatedBossCount}/2";
            var detailLbl = new Label { Text = detailText };
            detailLbl.AddThemeFontSizeOverride("font_size", 11);
            detailLbl.AddThemeColorOverride("font_color", new Color(0.82f, 0.84f, 0.88f));
            infoCol.AddChild(detailLbl);

            string formattedTime = FormatTimestamp(slot.SavedAtUtc);
            if (!string.IsNullOrEmpty(formattedTime))
            {
                var timeLbl = new Label { Text = $"Saved: {formattedTime}" };
                timeLbl.AddThemeFontSizeOverride("font_size", 10);
                timeLbl.AddThemeColorOverride("font_color", new Color(0.62f, 0.64f, 0.70f));
                infoCol.AddChild(timeLbl);
            }

            var btnBox = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
            btnBox.AddThemeConstantOverride("separation", 6);
            hbox.AddChild(btnBox);

            var loadBtn = new Button
            {
                Text = "Load",
                CustomMinimumSize = new Vector2(72, 34),
                Disabled = slot.IsCorrupt
            };
            string slotId = slot.SlotId;
            loadBtn.Pressed += () => LoadSaveSlot(slotId);
            btnBox.AddChild(loadBtn);

            bool confirmingDelete = string.Equals(_pendingDeleteSlotId, slot.SlotId, StringComparison.OrdinalIgnoreCase);
            if (!confirmingDelete)
            {
                var delBtn = new Button
                {
                    Text = "Delete",
                    CustomMinimumSize = new Vector2(72, 34)
                };
                delBtn.Pressed += () =>
                {
                    _pendingDeleteSlotId = slotId;
                    RefreshSlotsList();
                };
                btnBox.AddChild(delBtn);
            }
            else
            {
                var confirmDel = new Button
                {
                    Text = "Confirm",
                    CustomMinimumSize = new Vector2(76, 34)
                };
                confirmDel.AddThemeColorOverride("font_color", new Color(1.0f, 0.42f, 0.34f));
                confirmDel.Pressed += () =>
                {
                    SaveSystem.Instance?.DeleteSlot(slotId);
                    _pendingDeleteSlotId = "";
                    _slotsStatusLabel.Text = $"Deleted slot '{slot.SlotName}'.";
                    RefreshSlotsList();
                    RefreshContinueButton();
                };
                btnBox.AddChild(confirmDel);

                var cancelDel = new Button
                {
                    Text = "Cancel",
                    CustomMinimumSize = new Vector2(68, 34)
                };
                cancelDel.Pressed += () =>
                {
                    _pendingDeleteSlotId = "";
                    RefreshSlotsList();
                };
                btnBox.AddChild(cancelDel);
            }
        }
    }

    private static string FormatTimestamp(string? utcIso)
    {
        DateTime dt = SaveSerializationHelper.ParseSavedAtUtc(utcIso);
        if (dt == DateTime.MinValue)
        {
            return "";
        }
        return dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    }

    private void OnSettingsPressed()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        bool wasVisible = _settingsPanel.Visible;
        CloseSidePanels();
        if (!wasVisible)
        {
            SyncSettingsControls();
            _settingsPanel.Visible = true;
        }
    }

    private void OnQuitPressed()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        GetTree().Quit();
    }

    private static void OnMasterVolumeChanged(double val)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.MasterVolume = (float)val;
    }

    private static void OnMusicVolumeChanged(double val)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.MusicVolume = (float)val;
    }

    private static void OnSfxVolumeChanged(double val)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SfxVolume = (float)val;
    }

    private static void OnFullscreenToggled(bool enabled)
    {
        DisplayServer.WindowSetMode(enabled
            ? DisplayServer.WindowMode.Fullscreen
            : DisplayServer.WindowMode.Windowed);
    }
}

