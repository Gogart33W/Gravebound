using Godot;
using Gravebound.Core;

namespace Gravebound.UI;

public partial class MainMenu : Control
{
    private const string FirstZonePath = "res://scenes/world/Ashgraves.tscn";

    private Button _newGameBtn = null!;
    private Button _continueBtn = null!;
    private Button _settingsBtn = null!;
    private Button _quitBtn = null!;
    private PanelContainer _settingsPanel = null!;
    private HSlider _masterSlider = null!;
    private HSlider _musicSlider = null!;
    private HSlider _sfxSlider = null!;
    private CheckButton _fullscreenCheck = null!;
    private Button _settingsCloseBtn = null!;
    private Label _statusLabel = null!;

    public override void _Ready()
    {
        GetTree().Paused = false;

        _newGameBtn = GetNode<Button>("%NewGameButton");
        _continueBtn = GetNode<Button>("%ContinueButton");
        _settingsBtn = GetNode<Button>("%SettingsButton");
        _quitBtn = GetNode<Button>("%QuitButton");
        _settingsPanel = GetNode<PanelContainer>("%SettingsPanel");
        _masterSlider = GetNode<HSlider>("%MasterSlider");
        _musicSlider = GetNode<HSlider>("%MusicSlider");
        _sfxSlider = GetNode<HSlider>("%SfxSlider");
        _fullscreenCheck = GetNode<CheckButton>("%FullscreenCheck");
        _settingsCloseBtn = GetNode<Button>("%SettingsCloseButton");
        _statusLabel = GetNode<Label>("%StatusLabel");

        _newGameBtn.Pressed += StartNewGame;
        _continueBtn.Pressed += ContinueGame;
        _settingsBtn.Pressed += OnSettingsPressed;
        _quitBtn.Pressed += OnQuitPressed;
        _settingsCloseBtn.Pressed += OnSettingsClosePressed;

        _masterSlider.ValueChanged += OnMasterVolumeChanged;
        _musicSlider.ValueChanged += OnMusicVolumeChanged;
        _sfxSlider.ValueChanged += OnSfxVolumeChanged;
        _fullscreenCheck.Toggled += OnFullscreenToggled;

        _settingsPanel.Visible = false;
        RefreshContinueButton();
        SyncSettingsControls();

        AudioManager.Instance?.PlayMusic("mus_hub", 0.8f);
    }

    public override void _ExitTree()
    {
        if (_newGameBtn != null) _newGameBtn.Pressed -= StartNewGame;
        if (_continueBtn != null) _continueBtn.Pressed -= ContinueGame;
        if (_settingsBtn != null) _settingsBtn.Pressed -= OnSettingsPressed;
        if (_quitBtn != null) _quitBtn.Pressed -= OnQuitPressed;
        if (_settingsCloseBtn != null) _settingsCloseBtn.Pressed -= OnSettingsClosePressed;
        if (_masterSlider != null) _masterSlider.ValueChanged -= OnMasterVolumeChanged;
        if (_musicSlider != null) _musicSlider.ValueChanged -= OnMusicVolumeChanged;
        if (_sfxSlider != null) _sfxSlider.ValueChanged -= OnSfxVolumeChanged;
        if (_fullscreenCheck != null) _fullscreenCheck.Toggled -= OnFullscreenToggled;
    }

    public void RefreshContinueButton()
    {
        bool hasSave = SaveSystem.Instance?.HasSaveFile() == true;
        _continueBtn.Disabled = !hasSave;
        _statusLabel.Text = hasSave
            ? "Збережену гру знайдено — можете продовжити шлях."
            : "Почніть новий шлях Могилонародженого у Попелястих Могилах.";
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

    public void StartNewGame()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        SaveSystem.Instance?.DeleteSaveFile();
        GameManager.Instance?.ResetNewGame();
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
        if (SaveSystem.Instance?.HasSaveFile() == true)
        {
            if (!SaveSystem.Instance.LoadGame())
            {
                _statusLabel.Text = "Не вдалося завантажити збереження!";
            }
        }
    }

    private void OnSettingsPressed()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        SyncSettingsControls();
        _settingsPanel.Visible = !_settingsPanel.Visible;
    }

    private void OnSettingsClosePressed()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        _settingsPanel.Visible = false;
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
