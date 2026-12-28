using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class ZoneEntrance : Area3D
{
    [Export(PropertyHint.File, "*.tscn")] public string TargetScenePath { get; set; } = "";
    [Export] public string TargetSpawnMarker { get; set; } = "";
    [Export] public string EntranceTitle { get; set; } = "Dungeon Entrance";
    [Export] public float GraceSeconds { get; set; } = 0.6f;
    [Export] public string RequiredDefeatedBossId { get; set; } = "";
    [Export] public int RequiredChaliceShards { get; set; } = 0;
    [Export] public bool RequireAllConditions { get; set; } = false;
    [Export] public string LockedBannerTitle { get; set; } = "Entrance Sealed";
    [Export] public string LockedBannerSubtitle { get; set; } = "Defeat Horn in The Lost Catacombs to claim the First Chalice Shard.";
    [Export] public string UnavailableBannerTitle { get; set; } = "Pass Impassable";
    [Export] public string UnavailableBannerSubtitle { get; set; } = "Rockslides choke the pass beyond — this frontier awaits a future expedition.";

    private Label3D? _label;
    private float _graceTimer;
    private float _elapsedSinceReady;
    private int _physicsTicksSinceReady;
    private bool _suppressInitialOverlap;
    private bool _transitioning;
    private double _lastLockedFeedbackSec = -10.0;

    public static bool EvaluateUnlockConditions(
        bool requireAllConditions,
        string? requiredBossId,
        bool isBossDefeated,
        int requiredShards,
        int ownedShards)
    {
        bool needBoss = !string.IsNullOrEmpty(requiredBossId);
        bool needShards = requiredShards > 0;
        if (!needBoss && !needShards)
        {
            return true;
        }

        bool bossOk = !needBoss || isBossDefeated;
        bool shardsOk = !needShards || ownedShards >= requiredShards;
        if (requireAllConditions)
        {
            return bossOk && shardsOk;
        }

        if (needBoss && needShards)
        {
            return isBossDefeated || ownedShards >= requiredShards;
        }

        return bossOk && shardsOk;
    }

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2;
        Monitoring = true;
        Monitorable = false;

        _graceTimer = Mathf.Max(0.0f, GraceSeconds);

        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_label != null && !string.IsNullOrWhiteSpace(EntranceTitle))
        {
            _label.Text = EntranceTitle;
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
    }

    public bool IsUnlocked()
    {
        if (string.IsNullOrEmpty(RequiredDefeatedBossId) && RequiredChaliceShards <= 0)
        {
            return true;
        }

        var gm = GameManager.Instance;
        if (gm == null)
        {
            return false;
        }

        bool bossDefeated = !string.IsNullOrEmpty(RequiredDefeatedBossId) && gm.IsBossDefeated(RequiredDefeatedBossId);
        return EvaluateUnlockConditions(
            RequireAllConditions,
            RequiredDefeatedBossId,
            bossDefeated,
            RequiredChaliceShards,
            gm.OwnedChaliceShards);
    }

    private void ShowLockedFeedback()
    {
        double nowSec = Time.GetTicksMsec() / 1000.0;
        if (nowSec - _lastLockedFeedbackSec < 2.5)
        {
            return;
        }
        _lastLockedFeedbackSec = nowSec;
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        DebugCombatUI.ShowGlobalBanner(LockedBannerTitle, LockedBannerSubtitle, 3.2f);
    }

    private void ShowUnavailableFeedback()
    {
        double nowSec = Time.GetTicksMsec() / 1000.0;
        if (nowSec - _lastLockedFeedbackSec < 2.5)
        {
            return;
        }
        _lastLockedFeedbackSec = nowSec;
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        DebugCombatUI.ShowGlobalBanner(UnavailableBannerTitle, UnavailableBannerSubtitle, 3.2f);
    }

    public override void _PhysicsProcess(double delta)
    {
        _elapsedSinceReady += (float)delta;
        _physicsTicksSinceReady++;
        if (_graceTimer > 0.0f)
        {
            _graceTimer -= (float)delta;
            if (_graceTimer <= 0.0f)
            {
                _graceTimer = 0.0f;
                TryTriggerFromOverlappingBodies();
            }
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_graceTimer > 0.0f)
        {
            if ((_elapsedSinceReady <= 0.05f || _physicsTicksSinceReady <= 2) && body is HeroController)
            {
                _suppressInitialOverlap = true;
            }
            return;
        }

        if (_transitioning || string.IsNullOrWhiteSpace(TargetScenePath) || GameManager.Instance?.IsSpectatorMode == true)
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

        if (!IsUnlocked())
        {
            ShowLockedFeedback();
            return;
        }

        TriggerTransition(hero);
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController)
        {
            _suppressInitialOverlap = false;
        }
    }

    private void TryTriggerFromOverlappingBodies()
    {
        if (_transitioning || _suppressInitialOverlap || string.IsNullOrWhiteSpace(TargetScenePath) || GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        foreach (Node3D body in GetOverlappingBodies())
        {
            if (body is HeroController hero && !hero.IsDead)
            {
                if (!IsUnlocked())
                {
                    ShowLockedFeedback();
                    return;
                }
                TriggerTransition(hero);
                return;
            }
        }
    }

    public void TriggerTransition(HeroController? hero = null)
    {
        if (_transitioning || string.IsNullOrWhiteSpace(TargetScenePath) || GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        if (!IsUnlocked())
        {
            ShowLockedFeedback();
            return;
        }

        if (!ResourceLoader.Exists(TargetScenePath))
        {
            ShowUnavailableFeedback();
            return;
        }

        _transitioning = true;
        AudioManager.Instance?.PlaySfx("sfx_obelisk");

        if (GameManager.Instance != null)
        {
            GameManager.Instance.TransitionToZone(TargetScenePath, TargetSpawnMarker, hero);
        }
        else
        {
            var packed = GameManager.GetOrLoadPinnedScene(TargetScenePath);
            if (packed != null)
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            }
            else
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, TargetScenePath);
            }
        }
    }
}
