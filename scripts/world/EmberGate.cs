using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class EmberGate : Area3D, IInteractable
{
    [Export] public int RequiredShards { get; set; } = 1;
    [Export] public string RequiredBossId { get; set; } = "";
    [Export] public bool RequireAllConditions { get; set; } = false;
    [Export] public bool AutoOpenWhenUnlocked { get; set; } = false;
    [Export] public string GateId { get; set; } = "ember_gate_necropolis";
    [Export] public float InteractRange { get; set; } = 3.2f;
    [Export] public string LockedBannerTitle { get; set; } = "Ember Gate Sealed";
    [Export] public string LockedBannerFormat { get; set; } = "Sealed by the Ember Gate — Requires {0} Chalice Shard ({1}/{0})";
    [Export] public string UnlockedBannerTitle { get; set; } = "Ember Seal Shattered";
    [Export] public string UnlockedBannerSubtitle { get; set; } = "The path to Mor-Gul's sanctum lies open.";
    [Export] public string LockedLabelFormat { get; set; } = "Брама Попелу\n[Потрібен Уламок Чаші: {1}/{0}]";
    [Export] public string UnlockedReadyLabel { get; set; } = "";
    [Export] public string OpenedLabelText { get; set; } = "Браму Відчинено";

    public string InteractPrompt => IsOpened ? $"{OpenedLabelText}" : "Брама Попелу";
    public bool IsOpened { get; private set; }

    private CollisionShape3D? _barrierCollider;
    private MeshInstance3D? _sealBarrier;
    private Node3D? _metalGate;
    private OmniLight3D? _sealLight;
    private Label3D? _label;
    private bool _playerInRange;
    private float _initialMetalGateY;
    private double _lastLockedFeedbackSec = -10.0;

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
        _sealBarrier = GetNodeOrNull<MeshInstance3D>("SealBarrier");
        _metalGate = GetNodeOrNull<Node3D>("MetalGate");
        _sealLight = GetNodeOrNull<OmniLight3D>("SealLight");
        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_metalGate != null)
        {
            _initialMetalGateY = _metalGate.Position.Y;
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;

        RefreshStateFromGameManager();
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
    }

    public bool IsUnlockRequirementMet()
    {
        var gm = GameManager.Instance;
        int owned = gm?.OwnedChaliceShards ?? 0;
        bool hasShards = RequiredShards <= 0 || owned >= RequiredShards;
        bool hasBoss = string.IsNullOrEmpty(RequiredBossId) || (gm?.DefeatedBosses.Contains(RequiredBossId) == true);

        if (RequireAllConditions)
        {
            return hasShards && hasBoss;
        }
        if (!string.IsNullOrEmpty(RequiredBossId) && RequiredShards > 0)
        {
            return hasBoss || hasShards;
        }
        return hasShards && hasBoss;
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

    private void ResetToLockedState()
    {
        IsOpened = false;
        if (_barrierCollider != null)
        {
            _barrierCollider.Disabled = false;
        }
        if (_sealBarrier != null)
        {
            _sealBarrier.Visible = true;
            _sealBarrier.Scale = Vector3.One;
        }
        if (_metalGate != null)
        {
            Vector3 p = _metalGate.Position;
            p.Y = _initialMetalGateY;
            _metalGate.Position = p;
        }
        if (_sealLight != null)
        {
            _sealLight.LightColor = new Color(1.0f, 0.38f, 0.12f);
            _sealLight.LightEnergy = 3.2f;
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

        if (AutoOpenWhenUnlocked && IsUnlockRequirementMet())
        {
            Interact(hero);
            return;
        }

        UpdateLockedLabel();
        if (!IsUnlockRequirementMet())
        {
            ShowLockedBannerWithCooldown();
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

        if (!IsUnlockRequirementMet())
        {
            AudioManager.Instance?.PlaySfx("sfx_ui_click");
            ShowLockedBannerWithCooldown(force: true);
            UpdateLockedLabel();
            return;
        }

        GameManager.Instance?.MarkGateOpened(GateId, autoSave: true);
        AudioManager.Instance?.PlaySfx("sfx_obelisk");
        SetOpenedState(immediate: false);
        DebugCombatUI.ShowGlobalBanner(UnlockedBannerTitle, UnlockedBannerSubtitle, 3.5f);
    }

    private void ShowLockedBannerWithCooldown(bool force = false)
    {
        double nowSec = Time.GetTicksMsec() / 1000.0;
        if (!force && nowSec - _lastLockedFeedbackSec < 2.5)
        {
            return;
        }
        _lastLockedFeedbackSec = nowSec;
        int owned = GameManager.Instance?.OwnedChaliceShards ?? 0;
        string msg = string.Format(LockedBannerFormat, RequiredShards, owned);
        DebugCombatUI.ShowGlobalBanner(LockedBannerTitle, msg, 3.2f);
    }

    private void UpdateLockedLabel()
    {
        if (_label == null || IsOpened) return;
        int owned = GameManager.Instance?.OwnedChaliceShards ?? 0;
        bool ready = IsUnlockRequirementMet();
        _label.Text = ready && !string.IsNullOrEmpty(UnlockedReadyLabel)
            ? UnlockedReadyLabel
            : string.Format(LockedLabelFormat, RequiredShards, owned);
        _label.Modulate = ready
            ? new Color(0.45f, 1.0f, 0.72f)
            : new Color(1.0f, 0.48f, 0.25f);
    }

    private void SetOpenedState(bool immediate)
    {
        IsOpened = true;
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

        if (_label != null)
        {
            _label.Text = OpenedLabelText;
            _label.Modulate = new Color(0.55f, 0.95f, 0.75f);
        }

        if (_sealLight != null)
        {
            _sealLight.LightColor = new Color(0.45f, 0.85f, 1.0f);
            _sealLight.LightEnergy = 1.2f;
        }

        if (immediate)
        {
            if (_sealBarrier != null) _sealBarrier.Visible = false;
            if (_metalGate != null)
            {
                Vector3 p = _metalGate.Position;
                p.Y = _initialMetalGateY + 3.2f;
                _metalGate.Position = p;
            }
            return;
        }

        var tween = CreateTween();
        tween.SetParallel(true);
        if (_metalGate != null)
        {
            tween.TweenProperty(_metalGate, "position:y", _initialMetalGateY + 3.2f, 0.9f)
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
