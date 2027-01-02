using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.UI;

namespace Gravebound.World;

public partial class PrologueTowerController : TestArena
{
    public const string PrologueScenePath = "res://scenes/world/PrologueTower.tscn";
    public const string IntroFadeVideoPath = "res://assets/video/intro_fade.ogv";
    public const string OverworldScenePath = "res://scenes/world/ValgardOverworld.tscn";
    public const string OverworldSpawnMarker = "HeroSpawn";

    [Export] public float ExitGraceSeconds { get; set; } = 0.6f;
    [Export] public float InitialBannerDelaySeconds { get; set; } = 0.9f;

    private Area3D? _exitGate;
    private float _exitGraceTimer;
    private bool _exitTriggered;
    private bool _shownL2Banner;
    private bool _shownL3Banner;
    private int _bannerSeq;

    public override void _Ready()
    {
        if (string.IsNullOrEmpty(ZoneId))
        {
            ZoneId = "prologue_tower";
        }
        if (string.IsNullOrEmpty(ZoneDisplayName))
        {
            ZoneDisplayName = "Black Tower Crypts";
        }

        base._Ready();

        var gm = GameManager.Instance;
        if (gm != null && !gm.IsSpectatorMode)
        {
            gm.LastRespawnZonePath = PrologueScenePath;
            gm.LastRespawnObeliskId = "HeroSpawn";
            if (DisplayServer.GetName() == "headless" || InitialBannerDelaySeconds <= 0.01f)
            {
                DebugCombatUI.ShowGlobalBanner(
                    "THE PRICE OF AMBITION",
                    "The Black Shard burns in your arm. Fight upward to the shattered tower gate!",
                    5.0f);
            }
            else
            {
                int seq = ++_bannerSeq;
                GetTree().CreateTimer(InitialBannerDelaySeconds).Timeout += () =>
                {
                    if (!IsInstanceValid(this) || !IsInsideTree() || seq != _bannerSeq || _exitTriggered)
                    {
                        return;
                    }
                    if (GameManager.Instance?.IsSpectatorMode == true)
                    {
                        return;
                    }
                    DebugCombatUI.ShowGlobalBanner(
                        "THE PRICE OF AMBITION",
                        "The Black Shard burns in your arm. Fight upward to the shattered tower gate!",
                        5.0f);
                };
            }
        }

        _exitGraceTimer = Mathf.Max(0.0f, ExitGraceSeconds);
        _exitGate = GetNodeOrNull<Area3D>("PrologueExitGate");
        if (_exitGate != null)
        {
            _exitGate.CollisionLayer = 0;
            _exitGate.CollisionMask = 2;
            _exitGate.Monitoring = true;
            _exitGate.Monitorable = false;
            _exitGate.BodyEntered += OnExitGateBodyEntered;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);

        var gm = GameManager.Instance;
        if (gm != null && !gm.IsSpectatorMode && !_exitTriggered && (!_shownL2Banner || !_shownL3Banner))
        {
            var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
            if (hero != null && IsInstanceValid(hero) && !hero.IsDead)
            {
                Vector3 pos = hero.GlobalPosition;
                if (!_shownL2Banner && pos.Y >= 2.8f && pos.Z <= -10.0f)
                {
                    _shownL2Banner = true;
                    DebugCombatUI.ShowGlobalBanner(
                        "COLLAPSED GARRISON",
                        "Stone rains into the chasm. Cut through the rubble hall or flank via the barracks catwalk.",
                        5.0f);
                }
                if (!_shownL3Banner && pos.Y >= 6.0f && pos.Z <= -38.0f)
                {
                    _shownL3Banner = true;
                    DebugCombatUI.ShowGlobalBanner(
                        "SMOKE-CHOKED BELFRY",
                        "Cold night mist spills through the shattered gate ahead. Break the last wardens!",
                        5.0f);
                }
            }
        }

        if (_exitTriggered || _exitGate == null)
        {
            return;
        }

        if (_exitGraceTimer > 0.0f)
        {
            _exitGraceTimer -= (float)delta;
            if (_exitGraceTimer <= 0.0f)
            {
                _exitGraceTimer = 0.0f;
                TryTriggerExitFromOverlappingBodies();
            }
        }
    }

    private void OnExitGateBodyEntered(Node3D body)
    {
        if (_exitTriggered || _exitGraceTimer > 0.0f)
        {
            return;
        }

        if (GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        if (body is not HeroController hero || hero.IsDead)
        {
            return;
        }

        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        TriggerExit(hero);
    }

    private void TryTriggerExitFromOverlappingBodies()
    {
        if (_exitTriggered || _exitGate == null || GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        foreach (Node3D body in _exitGate.GetOverlappingBodies())
        {
            if (body is HeroController hero && !hero.IsDead)
            {
                TriggerExit(hero);
                return;
            }
        }
    }

    public void TriggerExit(HeroController? hero = null)
    {
        if (_exitTriggered || GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        _exitTriggered = true;
        hero ??= GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        if (hero != null && IsInstanceValid(hero))
        {
            hero.CancelNavigation();
            GameManager.Instance?.CaptureHeroState(hero);
        }

        AudioManager.Instance?.PlaySfx("sfx_obelisk");

        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.PlayCutsceneAndTransition(
                IntroFadeVideoPath,
                OverworldScenePath,
                OverworldSpawnMarker,
                OverworldScenePath,
                OverworldSpawnMarker);
        }
    }

    public override void _ExitTree()
    {
        if (_exitGate != null && IsInstanceValid(_exitGate))
        {
            _exitGate.BodyEntered -= OnExitGateBodyEntered;
        }
        _exitGate = null;
        base._ExitTree();
    }
}
