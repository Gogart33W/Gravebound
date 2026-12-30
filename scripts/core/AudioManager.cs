using System.Collections.Generic;
using Godot;

namespace Gravebound.Core;

public partial class AudioManager : Node
{
    public static AudioManager? Instance { get; private set; }

    private const int SfxPoolSize = 8;

    private float _masterVolume = 0.85f;
    private float _musicVolume = 0.70f;
    private float _sfxVolume = 0.85f;
    private float _voVolume = 0.90f;

    public float MasterVolume
    {
        get => _masterVolume;
        set
        {
            _masterVolume = Mathf.Clamp(value, 0.0f, 1.0f);
            ApplyVolumes();
        }
    }

    public float MusicVolume
    {
        get => _musicVolume;
        set
        {
            _musicVolume = Mathf.Clamp(value, 0.0f, 1.0f);
            ApplyVolumes();
        }
    }

    public float SfxVolume
    {
        get => _sfxVolume;
        set
        {
            _sfxVolume = Mathf.Clamp(value, 0.0f, 1.0f);
            ApplyVolumes();
        }
    }

    public float VoVolume
    {
        get => _voVolume;
        set
        {
            _voVolume = Mathf.Clamp(value, 0.0f, 1.0f);
            ApplyVolumes();
        }
    }

    private readonly List<AudioStreamPlayer> _sfxPool = new();
    private int _nextSfxIdx;
    private AudioStreamPlayer _musicA = null!;
    private AudioStreamPlayer _musicB = null!;
    private bool _usingMusicA = true;
    private string _currentMusicPath = "";
    private AudioStreamPlayer _voPlayer = null!;
    private Tween? _musicTween;

    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        for (int i = 0; i < SfxPoolSize; i++)
        {
            var p = new AudioStreamPlayer { Name = $"SfxPlayer{i}" };
            AddChild(p);
            _sfxPool.Add(p);
        }

        _musicA = new AudioStreamPlayer { Name = "MusicPlayerA" };
        _musicB = new AudioStreamPlayer { Name = "MusicPlayerB" };
        _voPlayer = new AudioStreamPlayer { Name = "VoPlayer" };
        AddChild(_musicA);
        AddChild(_musicB);
        AddChild(_voPlayer);

        ApplyVolumes();
    }

    public override void _ExitTree()
    {
        if (_musicTween != null && IsInstanceValid(_musicTween))
        {
            _musicTween.Kill();
            _musicTween = null;
        }
        if (_musicA != null && IsInstanceValid(_musicA))
        {
            _musicA.Stop();
            _musicA.Stream = null;
        }
        if (_musicB != null && IsInstanceValid(_musicB))
        {
            _musicB.Stop();
            _musicB.Stream = null;
        }
        if (_voPlayer != null && IsInstanceValid(_voPlayer))
        {
            _voPlayer.Stop();
            _voPlayer.Stream = null;
        }
        foreach (var p in _sfxPool)
        {
            if (IsInstanceValid(p))
            {
                p.Stop();
                p.Stream = null;
            }
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void PlaySfx(string nameOrPath) => PlaySfx(nameOrPath, -12.0f);

    public void PlaySfx(string nameOrPath, float volumeDbOffset)
    {
        string path = ResolveAudioPath(nameOrPath, "sfx");
        var stream = GameManager.GetOrLoadPinnedResource<AudioStream>(path);
        if (stream == null || _sfxPool.Count == 0)
        {
            return;
        }

        var player = _sfxPool[_nextSfxIdx];
        _nextSfxIdx = (_nextSfxIdx + 1) % _sfxPool.Count;
        player.Stream = stream;
        player.VolumeDb = LinearToAdjustedDb(_sfxVolume * _masterVolume, volumeDbOffset);
        player.Play();
    }

    public void PlayMusic(string trackNameOrPath) => PlayMusic(trackNameOrPath, 1.0f);

    public void PlayMusic(string trackNameOrPath, float fadeSeconds)
    {
        string path = ResolveAudioPath(trackNameOrPath, "music");
        if (path == _currentMusicPath)
        {
            return;
        }

        var stream = GameManager.GetOrLoadPinnedResource<AudioStream>(path);
        if (stream == null)
        {
            return;
        }
        if (stream is AudioStreamOggVorbis ogg)
        {
            ogg.Loop = true;
        }

        if (_musicTween != null && IsInstanceValid(_musicTween))
        {
            _musicTween.Kill();
            _musicTween = null;
        }

        _currentMusicPath = path;
        float targetDb = LinearToAdjustedDb(_musicVolume * _masterVolume, -18.0f);

        var nextPlayer = _usingMusicA ? _musicB : _musicA;
        var prevPlayer = _usingMusicA ? _musicA : _musicB;
        _usingMusicA = !_usingMusicA;

        nextPlayer.Stream = stream;
        nextPlayer.VolumeDb = fadeSeconds > 0.05f ? -60.0f : targetDb;
        nextPlayer.Play();

        if (fadeSeconds > 0.05f)
        {
            var tween = CreateTween();
            _musicTween = tween;
            tween.SetParallel(true);
            tween.TweenProperty(nextPlayer, "volume_db", targetDb, fadeSeconds);
            if (prevPlayer.Playing)
            {
                tween.TweenProperty(prevPlayer, "volume_db", -60.0f, fadeSeconds);
                tween.Chain().TweenCallback(Callable.From(() =>
                {
                    if (IsInstanceValid(prevPlayer))
                    {
                        prevPlayer.Stop();
                    }
                }));
            }
        }
        else if (prevPlayer.Playing)
        {
            prevPlayer.Stop();
        }
    }

    public void StopMusic(float fadeSeconds = 0.35f)
    {
        _currentMusicPath = "";
        if (_musicTween != null && IsInstanceValid(_musicTween))
        {
            _musicTween.Kill();
            _musicTween = null;
        }

        if (fadeSeconds > 0.05f && IsInsideTree())
        {
            var tween = CreateTween();
            _musicTween = tween;
            tween.SetParallel(true);
            if (_musicA != null && IsInstanceValid(_musicA) && _musicA.Playing)
            {
                tween.TweenProperty(_musicA, "volume_db", -80.0f, fadeSeconds);
            }
            if (_musicB != null && IsInstanceValid(_musicB) && _musicB.Playing)
            {
                tween.TweenProperty(_musicB, "volume_db", -80.0f, fadeSeconds);
            }
            tween.Chain().TweenCallback(Callable.From(() =>
            {
                if (_musicA != null && IsInstanceValid(_musicA)) _musicA.Stop();
                if (_musicB != null && IsInstanceValid(_musicB)) _musicB.Stop();
            }));
        }
        else
        {
            if (_musicA != null && IsInstanceValid(_musicA)) _musicA.Stop();
            if (_musicB != null && IsInstanceValid(_musicB)) _musicB.Stop();
        }
    }

    public void PlayVo(string voIdOrPath)
    {
        string path = ResolveAudioPath(voIdOrPath, "vo");
        var stream = GameManager.GetOrLoadPinnedResource<AudioStream>(path);
        if (stream == null)
        {
            return;
        }

        _voPlayer.Stream = stream;
        _voPlayer.VolumeDb = LinearToAdjustedDb(_voVolume * _masterVolume, -10.0f);
        _voPlayer.Play();
    }

    private void ApplyVolumes()
    {
        if (_musicA != null && _musicA.Playing)
        {
            _musicA.VolumeDb = LinearToAdjustedDb(_musicVolume * _masterVolume, -18.0f);
        }
        if (_musicB != null && _musicB.Playing)
        {
            _musicB.VolumeDb = LinearToAdjustedDb(_musicVolume * _masterVolume, -18.0f);
        }
        if (_voPlayer != null && _voPlayer.Playing)
        {
            _voPlayer.VolumeDb = LinearToAdjustedDb(_voVolume * _masterVolume, -10.0f);
        }
    }

    private static float LinearToAdjustedDb(float linear, float baseOffsetDb)
    {
        if (linear <= 0.001f)
        {
            return -80.0f;
        }
        return Mathf.Clamp(Mathf.LinearToDb(linear) + baseOffsetDb, -80.0f, 6.0f);
    }

    private static string ResolveAudioPath(string nameOrPath, string folder)
    {
        if (string.IsNullOrWhiteSpace(nameOrPath))
        {
            return "";
        }
        if (nameOrPath.StartsWith("res://"))
        {
            return nameOrPath;
        }
        string file = nameOrPath.EndsWith(".ogg") ? nameOrPath : $"{nameOrPath}.ogg";
        return $"res://assets/audio/{folder}/{file}";
    }
}
