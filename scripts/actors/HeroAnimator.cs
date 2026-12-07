using System;
using System.Collections.Generic;
using Godot;

namespace Gravebound.Actors;

public partial class HeroAnimator : Node
{
    public static class ClipHelper
    {
        public const string DefaultIdleAnim = "Idle_Shield";
        public const string DefaultRunAnim = "Jog_Fwd";
        public const string DefaultAttackAnim = "Sword_Regular_A";
        public const string DefaultComboAttackAnim = "Sword_Regular_B";
        public const string DefaultCleaveAnim = "Sword_Regular_C";
        public const string DefaultDashAnim = "Roll";
        public const string DefaultDeathAnim = "Death01";

        public static string StripRigPrefix(string rawName)
        {
            if (string.IsNullOrEmpty(rawName))
            {
                return string.Empty;
            }

            return rawName.StartsWith("Rig|", StringComparison.Ordinal)
                ? rawName.Substring(4)
                : rawName;
        }

        public static string RetargetTrackPath(string trackPath, out bool isRigTrack)
        {
            if (string.IsNullOrEmpty(trackPath))
            {
                isRigTrack = false;
                return string.Empty;
            }

            isRigTrack = trackPath.StartsWith("Rig/", StringComparison.Ordinal);
            return isRigTrack ? "Armature/" + trackPath.Substring(4) : trackPath;
        }

        public static bool ShouldScaleFbxPositions(bool isFbx)
        {
            return isFbx;
        }

        public static bool ShouldLoopAnimation(string cleanName, bool alreadyLooping)
        {
            if (alreadyLooping)
            {
                return true;
            }

            if (string.IsNullOrEmpty(cleanName))
            {
                return false;
            }

            string nameLower = cleanName.ToLowerInvariant();
            if (nameLower.EndsWith("_loop", StringComparison.Ordinal) ||
                nameLower.Contains("walk", StringComparison.Ordinal) ||
                nameLower.Contains("run", StringComparison.Ordinal) ||
                nameLower.Contains("jog", StringComparison.Ordinal) ||
                nameLower.Contains("sprint", StringComparison.Ordinal))
            {
                return true;
            }

            return nameLower.Contains("idle", StringComparison.Ordinal) &&
                   !nameLower.Contains("break", StringComparison.Ordinal) &&
                   !nameLower.Contains("call", StringComparison.Ordinal) &&
                   !nameLower.Contains("laytoidle", StringComparison.Ordinal);
        }
    }

    public static class AnimatorHysteresis
    {
        public const float DefaultEnterRunSpeed = 0.65f;
        public const float DefaultExitRunSpeed = 0.25f;
        public const float DefaultMinRunHoldDuration = 0.16f;
        public const float DefaultSpeedSmoothing = 18.0f;
        public const float ReferenceRunSpeed = 3.4f;
        public const float MinRunSpeedScale = 0.75f;
        public const float MaxRunSpeedScale = 1.65f;
        public const float AttackComboWindowSeconds = 1.4f;

        public static float SmoothSpeed(float currentSmoothed, float rawSpeed, float delta, float smoothing = DefaultSpeedSmoothing)
        {
            float dt = MathF.Max(0.0f, delta);
            float alpha = 1.0f - MathF.Exp(-MathF.Max(0.0f, smoothing) * dt);
            return currentSmoothed + (rawSpeed - currentSmoothed) * alpha;
        }

        public static bool NextState(
            bool currentlyRunning,
            float smoothedSpeed,
            ref float runHoldTimer,
            float delta,
            float enterRunSpeed = DefaultEnterRunSpeed,
            float exitRunSpeed = DefaultExitRunSpeed,
            float minRunHoldDuration = DefaultMinRunHoldDuration)
        {
            if (!currentlyRunning)
            {
                if (smoothedSpeed >= enterRunSpeed)
                {
                    runHoldTimer = minRunHoldDuration;
                    return true;
                }
                return false;
            }

            runHoldTimer = MathF.Max(0.0f, runHoldTimer - MathF.Max(0.0f, delta));
            if (runHoldTimer <= 0.0f && smoothedSpeed <= exitRunSpeed)
            {
                return false;
            }

            return true;
        }

        public static float ComputeRunSpeedScale(float speed)
        {
            return Math.Clamp(speed / ReferenceRunSpeed, MinRunSpeedScale, MaxRunSpeedScale);
        }

        public static int NextAttackComboStep(double nowSeconds, ref double lastAttackTimeSeconds, int currentStep)
        {
            bool withinCombo = lastAttackTimeSeconds >= 0.0 &&
                               (nowSeconds - lastAttackTimeSeconds) <= AttackComboWindowSeconds;
            lastAttackTimeSeconds = nowSeconds;
            return withinCombo ? (currentStep + 1) % 2 : 0;
        }

        public static void ResetLocomotionState(ref bool isRunning, ref float smoothedSpeed, ref float runHoldTimer)
        {
            isRunning = false;
            smoothedSpeed = 0.0f;
            runHoldTimer = 0.0f;
        }
    }

    private sealed record CachedSourceLibrary(StringName LibName, Dictionary<StringName, Animation> Animations);
    private static readonly Dictionary<string, List<CachedSourceLibrary>> SourceAnimationCache = new();

    [Export] public StringName IdleAnim { get; set; } = ClipHelper.DefaultIdleAnim;
    [Export] public StringName RunAnim { get; set; } = ClipHelper.DefaultRunAnim;
    [Export] public StringName AttackAnim { get; set; } = ClipHelper.DefaultAttackAnim;
    [Export] public float SpeedThreshold { get; set; } = 0.1f;
    [Export] public float EnterRunSpeed { get; set; } = AnimatorHysteresis.DefaultEnterRunSpeed;
    [Export] public float ExitRunSpeed { get; set; } = AnimatorHysteresis.DefaultExitRunSpeed;
    [Export] public float MinRunHoldDuration { get; set; } = AnimatorHysteresis.DefaultMinRunHoldDuration;
    [Export] public float SpeedSmoothing { get; set; } = AnimatorHysteresis.DefaultSpeedSmoothing;
    [Export] public PackedScene? AnimationSource { get; set; }
    [Export] public PackedScene? LocomotionSource { get; set; }
    [Export] public PackedScene? ArpgOverrideSource { get; set; }

    private CharacterBody3D? _hero;
    private AnimationPlayer? _animPlayer;
    private StringName _currentAnim = "";
    private bool _isPlayingOneShot;
    private bool _isRunning;
    private float _smoothedSpeed;
    private float _runHoldTimer;
    private double _lastAttackTimeSeconds = -10.0;
    private int _attackComboStep;
    private readonly HashSet<StringName> _loggedMissingAnims = new();

    public bool IsPlayingOneShot => _isPlayingOneShot;

    public override void _Ready()
    {
        _hero = GetParent<CharacterBody3D>();
        _animPlayer = GetNodeOrNull<AnimationPlayer>("AnimationPlayer")
                   ?? GetParent()?.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");

        if (_animPlayer != null)
        {
            _animPlayer.AnimationFinished += OnAnimationFinished;

            if (AnimationSource != null)
            {
                CopyAnimationsFromSource(AnimationSource);
            }

            if (LocomotionSource != null)
            {
                CopyAnimationsFromSource(LocomotionSource);
            }

            if (ArpgOverrideSource != null)
            {
                CopyAnimationsFromSource(ArpgOverrideSource);
            }
        }

        PlayAnimation(IdleAnim);
    }

    public static void ClearStaticCaches()
    {
        SourceAnimationCache.Clear();
    }

    public override void _ExitTree()
    {
        if (_animPlayer != null && IsInstanceValid(_animPlayer))
        {
            _animPlayer.AnimationFinished -= OnAnimationFinished;
        }
    }

    private void OnAnimationFinished(StringName animName)
    {
        if (_isPlayingOneShot && animName == _currentAnim)
        {
            _isPlayingOneShot = false;
            AnimatorHysteresis.ResetLocomotionState(ref _isRunning, ref _smoothedSpeed, ref _runHoldTimer);
            _currentAnim = "";
        }
    }

    public void PlayAttack()
    {
        double nowSeconds = Time.GetTicksMsec() / 1000.0;
        _attackComboStep = AnimatorHysteresis.NextAttackComboStep(nowSeconds, ref _lastAttackTimeSeconds, _attackComboStep);

        StringName clip = AttackAnim;
        if (_attackComboStep == 1 &&
            _animPlayer != null &&
            _animPlayer.HasAnimation(ClipHelper.DefaultComboAttackAnim))
        {
            clip = ClipHelper.DefaultComboAttackAnim;
        }

        PlayOneShot(clip, 0.08);
    }

    public void PlayOneShot(StringName animName, double blendTime = 0.08, float speed = 1.0f)
    {
        if (_animPlayer == null || string.IsNullOrEmpty(animName))
        {
            return;
        }

        if (_animPlayer.HasAnimation(animName))
        {
            _isPlayingOneShot = true;
            AnimatorHysteresis.ResetLocomotionState(ref _isRunning, ref _smoothedSpeed, ref _runHoldTimer);
            _currentAnim = animName;
            _animPlayer.SpeedScale = 1.0f;
            if (_animPlayer.IsPlaying() && _animPlayer.CurrentAnimation == animName)
            {
                _animPlayer.Seek(0, true);
            }
            _animPlayer.Play(animName, customBlend: blendTime, customSpeed: speed);
        }
        else if (_loggedMissingAnims.Add(animName))
        {
            GD.PrintErr($"[HeroAnimator] OneShot animation NOT found: {animName}");
        }
    }

    public void StopOneShot()
    {
        if (_isPlayingOneShot)
        {
            _isPlayingOneShot = false;
            AnimatorHysteresis.ResetLocomotionState(ref _isRunning, ref _smoothedSpeed, ref _runHoldTimer);
            _currentAnim = "";
        }
    }

    public override void _Process(double delta)
    {
        if (_hero == null || _animPlayer == null || _isPlayingOneShot)
        {
            return;
        }

        if (_hero is HeroController { IsDead: true })
        {
            return;
        }

        float dt = (float)delta;
        float rawSpeed = _hero is HeroController { IsDashing: true }
            ? 0.0f
            : new Vector2(_hero.Velocity.X, _hero.Velocity.Z).Length();
        _smoothedSpeed = AnimatorHysteresis.SmoothSpeed(_smoothedSpeed, rawSpeed, dt, SpeedSmoothing);

        float enterSpeed = EnterRunSpeed > 0.0f ? EnterRunSpeed : MathF.Max(SpeedThreshold, AnimatorHysteresis.DefaultEnterRunSpeed);
        _isRunning = AnimatorHysteresis.NextState(
            _isRunning,
            _smoothedSpeed,
            ref _runHoldTimer,
            dt,
            enterSpeed,
            ExitRunSpeed,
            MinRunHoldDuration);

        if (_isRunning)
        {
            PlayAnimation(RunAnim, 0.12);
            float targetScale = AnimatorHysteresis.ComputeRunSpeedScale(_smoothedSpeed);
            _animPlayer.SpeedScale = Mathf.Lerp(_animPlayer.SpeedScale, targetScale, Mathf.Clamp(dt * 12.0f, 0.0f, 1.0f));
        }
        else
        {
            PlayAnimation(IdleAnim, 0.15);
            _animPlayer.SpeedScale = 1.0f;
        }
    }

    private void PlayAnimation(StringName animName, double blendTime = 0.15)
    {
        if (_animPlayer == null || string.IsNullOrEmpty(animName) || _currentAnim == animName || _isPlayingOneShot)
        {
            return;
        }

        if (_animPlayer.HasAnimation(animName))
        {
            _currentAnim = animName;
            if (animName == IdleAnim)
            {
                _animPlayer.SpeedScale = 1.0f;
            }
            _animPlayer.Play(animName, customBlend: blendTime);
        }
        else if (_loggedMissingAnims.Add(animName))
        {
            GD.PrintErr($"[HeroAnimator] Animation NOT found: {animName}");
        }
    }

    private void CopyAnimationsFromSource(PackedScene sourceScene)
    {
        if (_animPlayer == null) return;

        string sourcePath = sourceScene.ResourcePath ?? string.Empty;
        if (!string.IsNullOrEmpty(sourcePath) && SourceAnimationCache.TryGetValue(sourcePath, out var cachedLibraries))
        {
            bool cacheValid = cachedLibraries.Count > 0;
            if (cacheValid)
            {
                foreach (var lib in cachedLibraries)
                {
                    foreach (var kvp in lib.Animations)
                    {
                        if (!GodotObject.IsInstanceValid(kvp.Value))
                        {
                            cacheValid = false;
                            break;
                        }
                    }
                    if (!cacheValid) break;
                }
            }

            if (cacheValid)
            {
                ApplyCachedLibraries(cachedLibraries);
                return;
            }
        }

        bool isFbx = sourcePath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        bool scaleFbxPositions = ClipHelper.ShouldScaleFbxPositions(isFbx);

        var builtLibraries = new List<CachedSourceLibrary>();
        var animInst = sourceScene.Instantiate();
        var sourcePlayer = animInst.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
        if (sourcePlayer != null)
        {
            foreach (StringName libName in sourcePlayer.GetAnimationLibraryList())
            {
                var sourceLib = sourcePlayer.GetAnimationLibrary(libName);
                var animMap = new Dictionary<StringName, Animation>();

                foreach (StringName animName in sourceLib.GetAnimationList())
                {
                    var anim = (Animation)sourceLib.GetAnimation(animName).Duplicate();
                    string cleanName = ClipHelper.StripRigPrefix(animName.ToString());
                    StringName targetAnimName = new StringName(cleanName);

                    // Retarget tracks if source uses Rig/ instead of Armature/
                    for (int t = 0; t < anim.GetTrackCount(); t++)
                    {
                        string trackPath = ClipHelper.RetargetTrackPath(anim.TrackGetPath(t).ToString(), out bool isRigTrack);
                        if (isRigTrack)
                        {
                            anim.TrackSetPath(t, new NodePath(trackPath));
                        }

                        // Fix FBX 1/100 centimeter scale bug ONLY for FBX sources!
                        // (GLTF/GLB files are already in meters; scaling them causes 100x teleportation glitches)
                        if (scaleFbxPositions && anim.TrackGetType(t) == Animation.TrackType.Position3D)
                        {
                            for (int k = 0; k < anim.TrackGetKeyCount(t); k++)
                            {
                                Vector3 pos = (Vector3)anim.TrackGetKeyValue(t, k);
                                anim.TrackSetKeyValue(t, k, pos * 100.0f);
                            }
                        }

                        // Ground root bone: prevent root motion dislocation during attacks/locomotion.
                        if (trackPath.EndsWith(":root", StringComparison.Ordinal) &&
                            anim.TrackGetType(t) == Animation.TrackType.Position3D)
                        {
                            for (int k = 0; k < anim.TrackGetKeyCount(t); k++)
                            {
                                anim.TrackSetKeyValue(t, k, Vector3.Zero);
                            }
                        }
                    }

                    if (ClipHelper.ShouldLoopAnimation(cleanName, anim.LoopMode != Animation.LoopModeEnum.None))
                    {
                        anim.LoopMode = Animation.LoopModeEnum.Linear;
                    }

                    animMap[targetAnimName] = anim;
                }

                builtLibraries.Add(new CachedSourceLibrary(libName, animMap));
            }
        }
        animInst.QueueFree();

        if (!string.IsNullOrEmpty(sourcePath) && builtLibraries.Count > 0)
        {
            SourceAnimationCache[sourcePath] = builtLibraries;
        }

        ApplyCachedLibraries(builtLibraries);
    }

    private void ApplyCachedLibraries(List<CachedSourceLibrary> libraries)
    {
        if (_animPlayer == null) return;

        foreach (var cachedLib in libraries)
        {
            AnimationLibrary targetLib;
            if (_animPlayer.HasAnimationLibrary(cachedLib.LibName))
            {
                targetLib = _animPlayer.GetAnimationLibrary(cachedLib.LibName);
            }
            else
            {
                targetLib = new AnimationLibrary();
                _animPlayer.AddAnimationLibrary(cachedLib.LibName, targetLib);
            }

            foreach (var kvp in cachedLib.Animations)
            {
                if (targetLib.HasAnimation(kvp.Key))
                {
                    targetLib.RemoveAnimation(kvp.Key);
                }
                targetLib.AddAnimation(kvp.Key, kvp.Value);
            }
        }
    }
}
