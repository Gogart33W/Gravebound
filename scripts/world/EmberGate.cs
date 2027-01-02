using System;
using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.Quests;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class EmberGate : Area3D, IInteractable
{
    private const string DefaultLockedBannerFormat = "Sealed by the Ember Gate — Requires {0} Chalice Shard ({1}/{0})";
    private const string DefaultLockedLabelFormat = "Ember Gate\n[Chalice Shard Required: {1}/{0}]";

    [Export] public int RequiredShards { get; set; } = 1;
    [Export] public string RequiredBossId { get; set; } = "";
    [Export] public string RequiredCompletedQuestId { get; set; } = "";
    [Export] public string RequiredAcceptedQuestId { get; set; } = "";
    [Export] public bool RequireAllConditions { get; set; } = false;
    [Export] public bool AutoOpenWhenUnlocked { get; set; } = false;
    [Export] public bool SilentAutoOpen { get; set; } = false;
    [Export] public string GateId { get; set; } = "ember_gate_necropolis";
    [Export] public float InteractRange { get; set; } = 3.2f;
    [Export] public string ClosedInteractPrompt { get; set; } = "Ember Gate";
    [Export] public string LockedBannerTitle { get; set; } = "Ember Gate Sealed";
    [Export] public string LockedBannerFormat { get; set; } = DefaultLockedBannerFormat;
    [Export] public string UnlockedBannerTitle { get; set; } = "Ember Seal Shattered";
    [Export] public string UnlockedBannerSubtitle { get; set; } = "The path to Mor-Gul's sanctum lies open.";
    [Export] public string LockedLabelFormat { get; set; } = DefaultLockedLabelFormat;
    [Export] public string UnlockedReadyLabel { get; set; } = "";
    [Export] public string OpenedLabelText { get; set; } = "Gate Open";
    [Export] public bool IsOneWayShortcut { get; set; } = false;
    [Export] public Vector3 OneWayUnlockLocalDir { get; set; } = new Vector3(0.0f, 0.0f, -1.0f);
    [Export] public string OneWayWrongSideSubtitle { get; set; } = "The iron bar is latched from the other side.";

    public string InteractPrompt => IsOpened
        ? $"{OpenedLabelText}"
        : (string.IsNullOrEmpty(ClosedInteractPrompt) ? "Ember Gate" : ClosedInteractPrompt);
    public bool IsOpened { get; private set; }

    private CollisionShape3D? _barrierCollider;
    private NavigationObstacle3D? _navObstacle;
    private MeshInstance3D? _sealBarrier;
    private Node3D? _portcullisBar;
    private MeshInstance3D? _lockKeystone;
    private Node3D? _metalGate;
    private OmniLight3D? _sealLight;
    private Label3D? _label;
    private bool _playerInRange;
    private bool _questsSignalConnected;
    private float _initialMetalGateY;
    private float _initialPortcullisBarY;
    private double _lastLockedFeedbackSec = -10.0;

    public static bool EvaluateUnlockConditions(
        bool requireAllConditions,
        int requiredShards,
        int ownedShards,
        string? requiredBossId,
        bool isBossDefeated,
        string? requiredCompletedQuestId,
        bool isQuestCompleted,
        string? requiredAcceptedQuestId,
        bool isQuestAccepted)
    {
        bool needShards = requiredShards > 0;
        bool needBoss = !string.IsNullOrEmpty(requiredBossId);
        bool needCompletedQuest = !string.IsNullOrEmpty(requiredCompletedQuestId);
        bool needAcceptedQuest = !string.IsNullOrEmpty(requiredAcceptedQuestId);

        bool hasShards = !needShards || ownedShards >= requiredShards;
        bool hasBoss = !needBoss || isBossDefeated;
        bool hasCompletedQuest = !needCompletedQuest || isQuestCompleted;
        bool hasAcceptedQuest = !needAcceptedQuest || isQuestAccepted;

        if (requireAllConditions)
        {
            return hasShards && hasBoss && hasCompletedQuest && hasAcceptedQuest;
        }

        int activeConditions = (needShards ? 1 : 0)
                             + (needBoss ? 1 : 0)
                             + (needCompletedQuest ? 1 : 0)
                             + (needAcceptedQuest ? 1 : 0);
        if (activeConditions <= 1)
        {
            return hasShards && hasBoss && hasCompletedQuest && hasAcceptedQuest;
        }

        return (needShards && hasShards)
            || (needBoss && hasBoss)
            || (needCompletedQuest && hasCompletedQuest)
            || (needAcceptedQuest && hasAcceptedQuest);
    }

    public static string FormatLockedText(string? format, int requiredShards, int ownedShards, string fallback)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return fallback;
        }

        if (requiredShards <= 0)
        {
            if (!format.Contains("{0}", StringComparison.Ordinal) &&
                !format.Contains("{1}", StringComparison.Ordinal))
            {
                return format;
            }

            if (string.Equals(format, DefaultLockedBannerFormat, StringComparison.Ordinal) ||
                string.Equals(format, DefaultLockedLabelFormat, StringComparison.Ordinal))
            {
                return fallback;
            }
        }

        try
        {
            return string.Format(format, Math.Max(0, requiredShards), Math.Max(0, ownedShards));
        }
        catch (FormatException)
        {
            return format;
        }
    }

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        if (!InputMap.HasAction("interact_alt"))
        {
            InputMap.AddAction("interact_alt");
            InputMap.ActionAddEvent("interact_alt", new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F });
        }

        _barrierCollider = GetNodeOrNull<CollisionShape3D>("GateBarrier/BarrierCollision");
        _navObstacle = GetNodeOrNull<NavigationObstacle3D>("GateNavObstacle")
                    ?? GetNodeOrNull<NavigationObstacle3D>("NavigationObstacle3D")
                    ?? GetNodeOrNull<NavigationObstacle3D>("GateBarrier/NavigationObstacle3D");
        _sealBarrier = GetNodeOrNull<MeshInstance3D>("SealBarrier");
        _portcullisBar = GetNodeOrNull<Node3D>("PortcullisTimberBar");
        _lockKeystone = GetNodeOrNull<MeshInstance3D>("PortcullisTimberBar/LockKeystone");
        _metalGate = GetNodeOrNull<Node3D>("MetalGate");
        _sealLight = GetNodeOrNull<OmniLight3D>("SealLight");
        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_metalGate != null)
        {
            _initialMetalGateY = _metalGate.Position.Y;
        }
        if (_portcullisBar != null)
        {
            _initialPortcullisBarY = _portcullisBar.Position.Y;
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        if (QuestManager.Instance != null && IsInstanceValid(QuestManager.Instance))
        {
            QuestManager.Instance.QuestsUpdated += OnQuestsUpdated;
            _questsSignalConnected = true;
        }

        RefreshStateFromGameManager();
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
        if (_questsSignalConnected && QuestManager.Instance != null && IsInstanceValid(QuestManager.Instance))
        {
            QuestManager.Instance.QuestsUpdated -= OnQuestsUpdated;
        }
        _questsSignalConnected = false;
    }

    public static bool EvaluateOneWaySide(Vector3 localPos, Vector3 unlockLocalDir, float threshold = 0.25f)
    {
        Vector3 dir = unlockLocalDir.LengthSquared() > 0.0001f
            ? unlockLocalDir.Normalized()
            : new Vector3(0.0f, 0.0f, -1.0f);
        return localPos.Dot(dir) > threshold;
    }

    public bool IsHeroOnUnlockSide(HeroController? hero = null)
    {
        if (!IsOneWayShortcut)
        {
            return true;
        }
        hero ??= GetTree()?.GetFirstNodeInGroup("Hero") as HeroController;
        if (hero == null || !IsInstanceValid(hero))
        {
            return false;
        }
        return EvaluateOneWaySide(ToLocal(hero.GlobalPosition), OneWayUnlockLocalDir);
    }

    public bool IsUnlockRequirementMet() => IsUnlockRequirementMetForHero(null);

    private bool IsUnlockRequirementMetForHero(HeroController? hero)
    {
        var gm = GameManager.Instance;
        var qm = QuestManager.Instance;
        int owned = gm?.OwnedChaliceShards ?? 0;
        bool bossDefeated = !string.IsNullOrEmpty(RequiredBossId) && (gm?.IsBossDefeated(RequiredBossId) == true);
        bool questCompleted = !string.IsNullOrEmpty(RequiredCompletedQuestId) && (qm?.IsQuestCompleted(RequiredCompletedQuestId) == true);
        bool questAccepted = !string.IsNullOrEmpty(RequiredAcceptedQuestId) &&
            ((qm?.IsQuestAccepted(RequiredAcceptedQuestId) == true) || (qm?.IsQuestCompleted(RequiredAcceptedQuestId) == true));

        bool baseMet = EvaluateUnlockConditions(
            RequireAllConditions,
            RequiredShards,
            owned,
            RequiredBossId,
            bossDefeated,
            RequiredCompletedQuestId,
            questCompleted,
            RequiredAcceptedQuestId,
            questAccepted);

        if (!IsOneWayShortcut)
        {
            return baseMet;
        }

        return baseMet && IsHeroOnUnlockSide(hero);
    }

    public void RefreshStateFromGameManager()
    {
        bool shouldBeOpen = GameManager.Instance?.IsGateOpened(GateId) == true;
        if (shouldBeOpen)
        {
            if (!IsOpened)
            {
                SetOpenedState(immediate: true);
            }
        }
        else
        {
            ResetToLockedState();
        }
    }

    private void OnQuestsUpdated()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsOpened)
        {
            return;
        }

        if (AutoOpenWhenUnlocked && IsUnlockRequirementMet())
        {
            if (GameManager.Instance?.IsGateOpened(GateId) == true)
            {
                SetOpenedState(immediate: true);
                return;
            }

            GameManager.Instance?.MarkGateOpened(GateId, autoSave: !SilentAutoOpen);
            if (!SilentAutoOpen)
            {
                AudioManager.Instance?.PlaySfx("sfx_obelisk");
            }
            SetOpenedState(immediate: false);
            if (!SilentAutoOpen)
            {
                DebugCombatUI.ShowGlobalBanner(UnlockedBannerTitle, UnlockedBannerSubtitle, 3.5f);
            }
            return;
        }

        UpdateLockedLabel();
    }

    private void ResetToLockedState()
    {
        IsOpened = false;
        CollisionLayer = 8;
        if (_barrierCollider != null)
        {
            _barrierCollider.Disabled = false;
        }
        if (_navObstacle != null)
        {
            _navObstacle.AvoidanceEnabled = true;
        }
        if (_sealBarrier != null)
        {
            _sealBarrier.Visible = true;
            _sealBarrier.Scale = Vector3.One;
        }
        if (_portcullisBar != null)
        {
            Vector3 bp = _portcullisBar.Position;
            bp.Y = _initialPortcullisBarY;
            _portcullisBar.Position = bp;
        }
        if (_lockKeystone != null)
        {
            _lockKeystone.Visible = true;
        }
        if (_metalGate != null)
        {
            Vector3 p = _metalGate.Position;
            p.Y = _initialMetalGateY;
            _metalGate.Position = p;
        }
        if (_sealLight != null)
        {
            _sealLight.LightColor = new Color(1.0f, 0.44f, 0.14f);
            _sealLight.LightEnergy = 1.8f;
        }
        UpdateLockedLabel();
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is not HeroController hero)
        {
            return;
        }

        _playerInRange = true;
        if (IsOpened)
        {
            return;
        }

        if (AutoOpenWhenUnlocked && IsUnlockRequirementMetForHero(hero))
        {
            Interact(hero);
            return;
        }

        UpdateLockedLabel(hero);
        if (!IsUnlockRequirementMetForHero(hero))
        {
            ShowLockedBannerWithCooldown(force: false, hero: hero);
        }
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = false;
            if (!IsOpened) UpdateLockedLabel();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        if (_playerInRange && !IsOpened && @event.IsActionPressed("interact_alt"))
        {
            var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
            if (hero != null)
            {
                Interact(hero);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public void Interact(HeroController hero)
    {
        if (IsOpened)
        {
            return;
        }

        if (!IsUnlockRequirementMetForHero(hero))
        {
            AudioManager.Instance?.PlaySfx("sfx_ui_click");
            ShowLockedBannerWithCooldown(force: true, hero: hero);
            UpdateLockedLabel(hero);
            return;
        }

        GameManager.Instance?.MarkGateOpened(GateId, autoSave: true);
        AudioManager.Instance?.PlaySfx("sfx_obelisk");
        SetOpenedState(immediate: false);
        DebugCombatUI.ShowGlobalBanner(UnlockedBannerTitle, UnlockedBannerSubtitle, 3.5f);
    }

    private void ShowLockedBannerWithCooldown(bool force = false, HeroController? hero = null)
    {
        double nowSec = Time.GetTicksMsec() / 1000.0;
        if (!force && nowSec - _lastLockedFeedbackSec < 2.5)
        {
            return;
        }
        _lastLockedFeedbackSec = nowSec;
        string msg;
        if (IsOneWayShortcut && !IsHeroOnUnlockSide(hero))
        {
            msg = string.IsNullOrWhiteSpace(OneWayWrongSideSubtitle)
                ? LockedBannerTitle
                : OneWayWrongSideSubtitle;
        }
        else
        {
            int owned = GameManager.Instance?.OwnedChaliceShards ?? 0;
            msg = FormatLockedText(LockedBannerFormat, RequiredShards, owned, LockedBannerTitle);
        }
        DebugCombatUI.ShowGlobalBanner(LockedBannerTitle, msg, 3.2f);
    }

    private void UpdateLockedLabel(HeroController? hero = null)
    {
        if (_label == null || IsOpened) return;
        int owned = GameManager.Instance?.OwnedChaliceShards ?? 0;
        bool ready = IsUnlockRequirementMetForHero(hero);
        string promptFallback = string.IsNullOrEmpty(ClosedInteractPrompt) ? "Ember Gate" : ClosedInteractPrompt;
        _label.Text = ready && !string.IsNullOrEmpty(UnlockedReadyLabel)
            ? UnlockedReadyLabel
            : FormatLockedText(LockedLabelFormat, RequiredShards, owned, promptFallback);
        _label.Modulate = ready
            ? new Color(0.45f, 1.0f, 0.72f)
            : new Color(1.0f, 0.48f, 0.25f);
    }

    private void SetOpenedState(bool immediate)
    {
        IsOpened = true;
        if (immediate)
        {
            CollisionLayer = 0;
        }
        else
        {
            SetDeferred(CollisionObject3D.PropertyName.CollisionLayer, 0u);
        }

        if (_barrierCollider != null)
        {
            if (immediate)
            {
                _barrierCollider.Disabled = true;
            }
            else
            {
                _barrierCollider.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
            }
        }

        if (_navObstacle != null)
        {
            if (immediate)
            {
                _navObstacle.AvoidanceEnabled = false;
            }
            else
            {
                _navObstacle.SetDeferred(NavigationObstacle3D.PropertyName.AvoidanceEnabled, false);
            }
        }

        if (_label != null)
        {
            _label.Text = OpenedLabelText;
            _label.Modulate = new Color(0.55f, 0.95f, 0.75f);
        }

        if (_sealLight != null)
        {
            _sealLight.LightColor = new Color(1.0f, 0.60f, 0.24f);
            _sealLight.LightEnergy = 1.0f;
        }

        if (immediate)
        {
            if (_sealBarrier != null) _sealBarrier.Visible = false;
            if (_lockKeystone != null) _lockKeystone.Visible = false;
            if (_portcullisBar != null)
            {
                Vector3 bp = _portcullisBar.Position;
                bp.Y = _initialPortcullisBarY + 3.2f;
                _portcullisBar.Position = bp;
            }
            if (_metalGate != null)
            {
                Vector3 p = _metalGate.Position;
                p.Y = _initialMetalGateY + 3.2f;
                _metalGate.Position = p;
            }
            return;
        }

        if (_lockKeystone != null) _lockKeystone.Visible = false;

        var tween = CreateTween();
        tween.SetParallel(true);
        if (_metalGate != null)
        {
            tween.TweenProperty(_metalGate, "position:y", _initialMetalGateY + 3.2f, 0.9f)
                 .SetTrans(Tween.TransitionType.Quad)
                 .SetEase(Tween.EaseType.Out);
        }
        if (_portcullisBar != null)
        {
            tween.TweenProperty(_portcullisBar, "position:y", _initialPortcullisBarY + 3.2f, 0.9f)
                 .SetTrans(Tween.TransitionType.Quad)
                 .SetEase(Tween.EaseType.Out);
        }
        if (_sealBarrier != null)
        {
            tween.TweenProperty(_sealBarrier, "scale:y", 0.02f, 0.65f);
            tween.Chain().TweenCallback(Callable.From(() =>
            {
                if (IsInstanceValid(_sealBarrier)) _sealBarrier.Visible = false;
            }));
        }
    }
}
