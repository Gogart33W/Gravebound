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
    public const string OverworldSpawnMarker = "obelisk_ashgraves";

    [Export] public float ExitGraceSeconds { get; set; } = 0.6f;

    private Area3D? _exitGate;
    private float _exitGraceTimer;
    private bool _exitTriggered;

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
            DebugCombatUI.ShowGlobalBanner(
                "THE PRICE OF AMBITION",
                "The Black Shard burns in your arm. Fight upward to the shattered tower gate!",
                5.0f);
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
