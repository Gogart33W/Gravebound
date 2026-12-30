using Godot;
using Gravebound.Core;

namespace Gravebound.UI;

public partial class CutscenePlayer : Control
{
    [Export] public float FadeInSeconds { get; set; } = 0.60f;
    [Export] public float FadeOutSeconds { get; set; } = 0.45f;

    private VideoStreamPlayer _videoPlayer = null!;
    private Button _skipButton = null!;
    private ColorRect _fadeOverlay = null!;
    private Tween? _fadeTween;

    private string _videoPath = "";
    private string _nextScenePath = "";
    private string _nextSpawnMarker = "";
    private string _respawnZonePath = "";
    private string _respawnObeliskId = "";
    private bool _isFinishing;
    private bool _completed;

    public override void _Ready()
    {
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;

        _videoPlayer = GetNode<VideoStreamPlayer>("%VideoStreamPlayer");
        _skipButton = GetNode<Button>("%SkipButton");
        _fadeOverlay = GetNode<ColorRect>("%FadeOverlay");

        _skipButton.Pressed += OnSkipPressed;
        _videoPlayer.Finished += OnVideoFinished;

        var gm = GameManager.Instance;
        _videoPath = gm?.PendingCutsceneVideoPath ?? "";
        _nextScenePath = gm?.PendingCutsceneNextScenePath ?? "";
        _nextSpawnMarker = gm?.PendingCutsceneNextSpawnMarker ?? "";
        _respawnZonePath = gm?.PendingCutsceneRespawnZonePath ?? "";
        _respawnObeliskId = gm?.PendingCutsceneRespawnObeliskId ?? "";
        gm?.ClearPendingCutscene();

        // Standalone inspection guard (safe for T1_BOOT_01 / T3_GLYPH_01)
        if (string.IsNullOrWhiteSpace(_nextScenePath))
        {
            _fadeOverlay.Color = new Color(0.0f, 0.0f, 0.0f, 0.0f);
            return;
        }

        // Headless fast-finish guard (keeps T4_CAMPAIGN_01 and headless probes fast unless explicitly testing playback)
        if (DisplayServer.GetName() == "headless" &&
            System.Environment.GetEnvironmentVariable("GRAVEBOUND_TEST_CUTSCENE_PLAYBACK") != "1")
        {
            CallDeferred(MethodName.CompleteTransition);
            return;
        }

        AudioManager.Instance?.StopMusic(0.35f);

        VideoStream? stream = GameManager.GetOrLoadPinnedResource<VideoStream>(_videoPath);
        if (stream == null && !string.IsNullOrWhiteSpace(_videoPath) && ResourceLoader.Exists(_videoPath))
        {
            stream = new VideoStreamTheora { File = _videoPath };
        }

        if (stream == null)
        {
            GD.PushWarning($"[CutscenePlayer] Missing or invalid cutscene stream: '{_videoPath}'");
            CallDeferred(MethodName.CompleteTransition);
            return;
        }

        _videoPlayer.Stream = stream;
        float linear = AudioManager.Instance?.MasterVolume ?? 0.85f;
        _videoPlayer.VolumeDb = linear <= 0.001f
            ? -80.0f
            : Mathf.Clamp(Mathf.LinearToDb(linear), -80.0f, 6.0f);

        _videoPlayer.Play();

        _fadeOverlay.Color = new Color(0.0f, 0.0f, 0.0f, 1.0f);
        if (FadeInSeconds > 0.01f)
        {
            _fadeTween = CreateTween();
            _fadeTween.TweenProperty(_fadeOverlay, "color:a", 0.0f, FadeInSeconds);
        }
        else
        {
            _fadeOverlay.Color = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_isFinishing || string.IsNullOrWhiteSpace(_nextScenePath))
        {
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Space || key.Keycode == Key.Escape ||
                key.PhysicalKeycode == Key.Space || key.PhysicalKeycode == Key.Escape)
            {
                BeginSkipOrFinish(isSkip: true);
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (@event.IsActionPressed("ui_cancel") || @event.IsActionPressed("ui_accept"))
        {
            BeginSkipOrFinish(isSkip: true);
            GetViewport()?.SetInputAsHandled();
        }
    }

    public void SkipCutscene() => BeginSkipOrFinish(isSkip: true);

    private void OnSkipPressed() => BeginSkipOrFinish(isSkip: true);

    private void OnVideoFinished() => BeginSkipOrFinish(isSkip: false);

    private void BeginSkipOrFinish(bool isSkip)
    {
        if (_isFinishing || string.IsNullOrWhiteSpace(_nextScenePath))
        {
            return;
        }

        _isFinishing = true;
        if (IsInstanceValid(_skipButton))
        {
            _skipButton.Disabled = true;
        }

        if (isSkip)
        {
            AudioManager.Instance?.PlaySfx("sfx_ui_click");
        }

        if (_fadeTween != null && IsInstanceValid(_fadeTween))
        {
            _fadeTween.Kill();
            _fadeTween = null;
        }

        if (FadeOutSeconds > 0.01f && IsInsideTree())
        {
            _fadeTween = CreateTween();
            _fadeTween.SetParallel(true);
            _fadeTween.TweenProperty(_fadeOverlay, "color:a", 1.0f, FadeOutSeconds);
            _fadeTween.TweenProperty(_videoPlayer, "volume_db", -40.0f, FadeOutSeconds);
            _fadeTween.Chain().TweenCallback(Callable.From(CompleteTransition));
        }
        else
        {
            CompleteTransition();
        }
    }

    private void CompleteTransition()
    {
        if (_completed)
        {
            return;
        }
        _completed = true;

        if (_videoPlayer != null && IsInstanceValid(_videoPlayer))
        {
            _videoPlayer.Stop();
            _videoPlayer.Stream = null;
        }

        var gm = GameManager.Instance;
        if (gm != null && !string.IsNullOrWhiteSpace(_nextScenePath))
        {
            if (!string.IsNullOrEmpty(_respawnZonePath))
            {
                gm.LastRespawnZonePath = _respawnZonePath;
            }
            if (!string.IsNullOrEmpty(_respawnObeliskId))
            {
                gm.LastRespawnObeliskId = _respawnObeliskId;
            }

            gm.TransitionToZone(_nextScenePath, _nextSpawnMarker, null);
        }
    }

    public override void _ExitTree()
    {
        if (_fadeTween != null && IsInstanceValid(_fadeTween))
        {
            _fadeTween.Kill();
            _fadeTween = null;
        }

        if (_videoPlayer != null && IsInstanceValid(_videoPlayer))
        {
            _videoPlayer.Finished -= OnVideoFinished;
            _videoPlayer.Stop();
            _videoPlayer.Stream = null;
        }

        if (_skipButton != null && IsInstanceValid(_skipButton))
        {
            _skipButton.Pressed -= OnSkipPressed;
        }
    }
}
